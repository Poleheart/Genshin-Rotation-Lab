using System.Text.Json.Serialization;

namespace Rotation;

partial class MainWin {
 const int WorkspaceVersion=1,MaxWorkspaceLeaves=40;
 internal const int MaxWorkspaceTabs=40;
 const long WorkspaceSizeLimit=8*1024*1024;
 const string LayoutFormat="genshin-rotation/workspaces";
 string WorkspaceFile=>Path.Combine(Home,"workspaces.json");
 string LegacyLayoutFile=>Path.Combine(Home,"workspace.json");

 sealed class WorkspaceTab {
   public string Id {get;set;}=WorkspaceId();
   public string Name {get;set;}
   public string Source {get;set;}
   public Area Root {get;set;}
   // Non-factory layouts can reset to their original imported or migrated tree.
   public Area Original {get;set;}
   internal List<Area> Back=[],Forward=[];
   internal WeakReference<FrameworkElement> Focus;
   internal Area CompactLeaf;
   internal Area LeftFold,RightFold;
   internal long PlanVersion,ReportVersion;
   internal WorkspaceTab Copy(string name,bool keepId=false)=>new(){
     Id=keepId?Id:WorkspaceId(),Name=name,Source=Source,Root=CloneTree(Root),Original=CloneTree(Original)
   };
 }
 sealed class WorkspaceBook {
   public string Format {get;set;}=LayoutFormat;
   public int Version {get;set;}=WorkspaceVersion;
   public string Active {get;set;}
   public List<WorkspaceTab> Tabs {get;set;}=[];
   public List<WorkspaceTab> Closed {get;set;}=[];
   public List<WorkspaceTab> Templates {get;set;}=[];
   public List<string> Favorites {get;set;}=[];
   public Dictionary<string,int> CommandUses {get;set;}=[];
   [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
   public bool FixedCommandOrder {get;set;}
   public List<HitBookmark> HitViews {get;set;}=[];
   public List<WorkspaceTab> Startup {get;set;}=[];
   public string StartAt {get;set;}
 }
 WorkspaceBook workspaceBook;
 WorkspaceTab currentTab;
 Area workspace {get=>currentTab?.Root;set=>currentTab.Root=value;}
 Area maximized;
 bool workspaceReadOnly,workspaceSaving,workspaceLoading;
 string workspaceNotice="";
 string lastWorkspaceText;
 bool primaryValid;
 static readonly JsonSerializerOptions WorkspaceJson=new(Pretty){DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull};
 static Area CloneTree(Area value)=>value==null?null:JsonSerializer.Deserialize<Area>(JsonSerializer.Serialize(value,WorkspaceJson));
 static bool ValidArea(Area root){
   int count=0;
   bool Check(Area a,int depth){
     if(a==null||depth>16||!double.IsFinite(a.Ratio))return false;
     if(a.A==null)return a.B==null&&a.Editor is {Length:>0 and <=128} id&&!id.Any(char.IsControl)&&
       (a.Curves?.Lines?.Count??0)<=512&&++count<=MaxWorkspaceLeaves;
     return a.Kind==null&&a.Ratio>0&&a.Ratio<1&&Check(a.A,depth+1)&&Check(a.B,depth+1);
   }
   return Check(root,0);
 }
 static string CleanTabName(string name,string fallback){
   var label=string.Concat((name??"").Where(c=>!char.IsControl(c))).Trim();
   return label.Length>0?string.Concat(label.EnumerateRunes().Take(40)):fallback;
 }
 static string UniqueTabName(IEnumerable<WorkspaceTab> existing,string name){
   var used=existing.Select(t=>t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
   string first=CleanTabName(name,"工作区");
   if(!used.Contains(first))return first;
   var prefix=string.Concat(first.EnumerateRunes().Take(34));
   for(int i=2;;i++)if(!used.Contains(prefix+" "+i))return prefix+" "+i;
 }
 WorkspaceTab FromTemplate(LayoutTemplate t)=>new(){Source=t.Id,Name=t.Name,Root=t.Create()};
 Area DefaultFor(WorkspaceTab tab)=>CloneTree(tab.Original)??WorkspaceTemplates().FirstOrDefault(t=>t.Id==tab.Source)?.Create()??DefaultAreas();

 static Obj ReadLayoutJson(string file){
   using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(stream.Length>WorkspaceSizeLimit)throw new InvalidDataException("布局文件超过 8 MiB。");
   using var reader=new StreamReader(stream,Encoding.UTF8,true);
   return J.Parse(reader.ReadToEnd()) as Obj??throw new InvalidDataException("布局不是有效的对象。");
 }
 // Chinese names are only understood when reading the old, single-tree file.
 Area ReadLegacyLayout(){
   var json=ReadLayoutJson(LegacyLayoutFile);
   void ConvertArea(Obj node){
     if(node["Kind"] is {} kind){
       string name=kind.GetValue<string>();
       node["Editor"]=EditorId(name)??name;
     }else node.Remove("Editor");
     node.Remove("Kind");
     if(node["A"] is Obj a)ConvertArea(a);
     if(node["B"] is Obj b)ConvertArea(b);
   }
   ConvertArea(json);
   var tree=json.Deserialize<Area>();
   if(!ValidArea(tree))throw new InvalidDataException("旧分区树无效。");
   return tree;
 }
 static bool LayoutError(Exception e)=>e is IOException or UnauthorizedAccessException or InvalidDataException or
   JsonException or FormatException or ArgumentException or InvalidOperationException or OverflowException;
 sealed class FutureLayoutException():Exception("布局来自较新版本。此次使用临时布局，不会改写原文件。");

 // Deserialize one tab at a time. A bad leaf cannot take down another tab.
 WorkspaceBook ParseWorkspaceBook(Obj data,out int repaired,bool imported=false){
   if(data["Format"].Str()!=LayoutFormat||data["Version"].I()<1)
     throw new InvalidDataException("请选择由工作区导出的布局文件。");
   if(data["Version"].I()>WorkspaceVersion)throw new FutureLayoutException();
   if(data["Tabs"] is not Arr {Count:>0 and <=MaxWorkspaceTabs})throw new InvalidDataException("工作区数量无效。");
   var ids=new HashSet<string>();int repairs=0;
   List<WorkspaceTab> Read(string field){
     List<WorkspaceTab> result=[];
     if(data[field] is not Arr rows)return result;
     foreach(var raw in rows.Take(MaxWorkspaceTabs)){
       var entry=raw as Obj;
       string source=entry?["Source"].Str()??"";
       if(source.Length>128||source.Any(char.IsControl))source="";
       var preset=WorkspaceTemplates().FirstOrDefault(t=>t.Id==source);
       string id=entry?["Id"].Str()??"";
       if(!Guid.TryParseExact(id,"N",out _)||!ids.Add(id)){id=WorkspaceId();ids.Add(id);}
       string name=UniqueTabName(result,entry?["Name"].Str()??preset?.Name);
       var tab=new WorkspaceTab{Id=id,Name=name,Source=source};
       Area Decode(string key){
         try{
           var tree=entry?[key]?.Deserialize<Area>();
           if(ValidArea(tree))return tree;
         }catch(Exception e)when(LayoutError(e)){}
         return null;
       }
       tab.Original=Decode("Original");tab.Root=Decode("Root");
       if(tab.Root==null){
         if(imported)throw new InvalidDataException($"「{name}」含有无效分区，不会导入。");
         repairs++;tab.Root=DefaultFor(tab);
       }
       result.Add(tab);
     }
     return result;
   }
   var book=new WorkspaceBook{Tabs=Read("Tabs"),Active=data["Active"].Str()};
   if(!imported){
     book.Closed=Read("Closed");book.Templates=Read("Templates");
     ids.Clear(); // The startup snapshot intentionally shares ids with the live tabs.
     book.Startup=Read("Startup");book.StartAt=data["StartAt"].Str();
     if(data["HitViews"] is Arr saved)
       foreach(var raw in saved.Take(32))try{
         var item=raw?.Deserialize<HitBookmark>(WorkspaceJson);
         if(ValidHitBookmark(item)&&!book.HitViews.Any(v=>v.Name.Equals(item.Name,StringComparison.OrdinalIgnoreCase)))book.HitViews.Add(item);
         else repairs++;
       }catch(Exception ex)when(LayoutError(ex)){repairs++;}
     if(data["Favorites"] is Arr commands)
       book.Favorites=commands.Select(c=>c.Str()).Where(x=>x.Length is >0 and <=80).Distinct().Take(12).ToList();
     book.FixedCommandOrder=data["FixedCommandOrder"]?.GetValueKind()==JsonValueKind.True;
     if(data["CommandUses"] is Obj uses)
       foreach(var id in frequentCommands)
         if(uses[id] is JsonValue v&&v.TryGetValue<int>(out var n)&&n is >0 and <=1000)
           book.CommandUses[id]=n;
   }
   if(!book.Tabs.Any(t=>t.Id==book.Active))book.Active=book.Tabs[0].Id;
   repaired=repairs;
   return book;
 }
 WorkspaceBook LoadWorkspaceBook(){
   primaryValid=false;lastWorkspaceText=null;workspaceReadOnly=TemporaryWorkspace;
   workspaceNotice=workspaceReadOnly?"正在临时使用默认布局，本次调整不会写入本机。":"";
   if(!workspaceReadOnly)foreach(var path in new[]{WorkspaceFile,WorkspaceFile+".bak"}){
     if(!File.Exists(path))continue;
     try{
       var loaded=ParseWorkspaceBook(ReadLayoutJson(path),out int repairs);
       primaryValid=path==WorkspaceFile&&repairs==0;
       if(path!=WorkspaceFile)workspaceNotice="主布局不可用，已从上一个有效版本恢复。";
       if(repairs>0)workspaceNotice+=$"已单独恢复 {repairs} 个无效工作区，其余布局保持不变。";
       if(loaded.Startup.Count!=0){
         var saved=loaded.Startup.FirstOrDefault(t=>t.Id==loaded.StartAt)??loaded.Startup[0];
         loaded.Tabs=loaded.Startup.Select(t=>t.Copy(t.Name,true)).ToList();
         loaded.Closed.RemoveAll(t=>loaded.Tabs.Any(open=>open.Id==t.Id));
         loaded.Active=loaded.Tabs[loaded.Startup.IndexOf(saved)].Id;
       }
       return loaded;
     }catch(FutureLayoutException e){workspaceNotice=e.Message;workspaceReadOnly=true;break;}
     catch(Exception e)when(LayoutError(e)){workspaceNotice="布局读取失败，使用默认布局。"+e.Message;}
   }
   var book=new WorkspaceBook{Tabs=WorkspaceTemplates().Take(5).Select(FromTemplate).ToList()};
   if(!workspaceReadOnly&&File.Exists(LegacyLayoutFile)){
     try{
       var original=ReadLegacyLayout();
       book.Tabs.Insert(0,new(){Name="我的布局",Root=original,Source="legacy",Original=CloneTree(original)});
       workspaceNotice="上次的工作区已保留为「我的布局」。";
     }catch(Exception e)when(LayoutError(e)){workspaceNotice="旧布局无法读取，已保留原文件。"+e.Message;}
   }
   book.Active=book.Tabs[0].Id;
   return book;
 }
 void InitWorkspace(){
   workspaceLoading=true;
   try{
     switchSave?.Stop();ResetWorkspaceCache();
     maximized=null;
     workspaceBook=LoadWorkspaceBook();
     currentTab=workspaceBook.Tabs.Single(t=>t.Id==workspaceBook.Active);
     DrawWorkspace();
   }finally{workspaceLoading=false;}
   RefreshWorkspaceStrip();
   if(!primaryValid&&!workspaceReadOnly)SaveWorkspace();
   if(workspaceNotice!=""){status.Text=workspaceNotice;status.ToolTip=workspaceNotice;}
 }
 // Merge successive tab activations. Explicit saves, structural edits and
 // closing the window still synchronously flush the latest selection.
 DispatcherTimer switchSave;
 void SaveAfterSwitch(){
   if(switchSave==null){
     switchSave=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(220)};
     switchSave.Tick+=(_,_)=>SaveWorkspace();
   }
   switchSave.Stop();switchSave.Start();
 }
 void SaveWorkspace(){
   switchSave?.Stop();
   if(workspace==null||workspaceLoading||workspaceSaving||workspaceReadOnly||TemporaryWorkspace)return;
   workspaceSaving=true;
   try{
     CaptureWorkspaceState();
     var text=JsonSerializer.Serialize(workspaceBook,WorkspaceJson);
     if(text==lastWorkspaceText&&File.Exists(WorkspaceFile))return;
     if(Encoding.UTF8.GetByteCount(text)>WorkspaceSizeLimit)throw new InvalidDataException("布局容量超过 8 MiB，请移除不再使用的模板。");
     string tmp=WorkspaceFile+"."+WorkspaceId()+".tmp";
     Directory.CreateDirectory(Home);
     try{
       File.WriteAllText(tmp,text,new UTF8Encoding(false));
       if(File.Exists(WorkspaceFile)){
         // Rotate only a validated primary. Preserve a damaged source separately.
         string backup=primaryValid?WorkspaceFile+".bak":WorkspaceFile+"."+WorkspaceId()+".invalid";
         File.Replace(tmp,WorkspaceFile,backup);
       }else File.Move(tmp,WorkspaceFile);
       lastWorkspaceText=text;primaryValid=true;
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }catch(Exception e)when(LayoutError(e)){
     workspaceNotice="无法保存工作区布局。"+e.Message;status.Text=workspaceNotice;status.ToolTip=workspaceNotice;
   }finally{workspaceSaving=false;}
 }
 partial void RefreshWorkspaceStrip();
 partial void CaptureWorkspaceState();

 // History is owned by each tab. Split nodes are copied, while unchanged
 // leaves keep the same editor, selection and draft.
 Area priorLayout{
   get=>currentTab?.Back.LastOrDefault();
   set{
     if(currentTab==null)return;
     currentTab.Forward.Clear();
     if(value==null)currentTab.Back.Clear();
     else{currentTab.Back.Add(value);if(currentTab.Back.Count>16)currentTab.Back.RemoveAt(0);}
   }
 }
 void UndoDock()=>MoveLayout(true);
 void RedoDock()=>MoveLayout(false);
 void MoveLayout(bool back){
   var from=back?currentTab.Back:currentTab.Forward;
   var to=back?currentTab.Forward:currentTab.Back;
   if(from.Count==0||!LeavingDraft(workspace.Leaves().Except(from[^1].Leaves())))return;
   to.Add(CopySplits(workspace));
   workspace=from[^1];from.RemoveAt(from.Count-1);maximized=null;
   ArrangeAreas();
 }
 void ResetWorkspace(){
   if(!LeavingDraft(workspace.Leaves()))return;
   priorLayout=CopySplits(workspace);workspace=DefaultFor(currentTab);maximized=null;ArrangeAreas();
 }
}
