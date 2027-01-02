namespace Rotation;

partial class MainWin {
 // Workspace areas share the active document. A null session is a real
 // empty state, including when there are saved files in the library.
 BlueprintSession blueprints;
 string BlueprintFolder=>Path.Combine(Home,"blueprints");
 readonly List<(TextBlock title,string kind)> blueprintHeaders=[];
 void UpdateBlueprintHeaders(){
   if(blueprints==null)return;
   foreach(var (title,kind) in blueprintHeaders){
     title.Text=kind+"   ·   "+(blueprints.Dirty?"* ":"")+blueprints.Doc.Name;
     title.ToolTip=blueprints.RecoveryError??(blueprints.Doc.Name+(blueprints.Dirty?"   ·   未保存":"")+"\nT 收放左侧栏，N 收放右侧栏。Ctrl + S 保存蓝图。");
     title.Foreground=B(blueprints.RecoveryError==null?White:Gold);
   }
   if(blueprints.RecoveryError!=null)status.Text=blueprints.RecoveryError;
 }
 Button BlueprintCloseButton(TextBlock title,string kind){
   blueprintHeaders.Add((title,kind));UpdateBlueprintHeaders();
   var button=GlyphTool("\uE711",()=>CloseBlueprint(),"blueprint.close","关闭当前蓝图");
   button.ToolTip="关闭当前蓝图和关联时间轴。有未保存的修改时会先询问。";
   button.Padding=M(4,2);button.MinHeight=21;button.MinWidth=22;
   return button;
 }
 internal bool MayReplaceBlueprint(BlueprintSession current){
   if(current==null||current!=blueprints)return true;
   return FinishWorkspaceInput()&&ConfirmWorkspaceDrafts(workspaceBook.Tabs.SelectMany(t=>t.Root.Leaves()).ToHashSet(),false,true);
 }
 bool SetBlueprintDocument(BlueprintSession next){
   if(!MayReplaceBlueprint(blueprints))return false;
   if(blueprints!=null){
     blueprints.SaveStateChanged-=UpdateBlueprintHeaders;
     blueprints.RemoveCheckpoint();
   }
   blueprints=next;
   ForgetBlueprintLayouts();
   if(next!=null){next.UseExplicitSave();next.SaveStateChanged+=UpdateBlueprintHeaders;}
   // A hidden tab or an undone split must not resurrect a closed graph.
   foreach(var tab in workspaceBook.Tabs)
     foreach(var layout in tab.Back.Concat(tab.Forward).Append(tab.Root))
       foreach(var area in layout.Leaves().Where(a=>a.Kind is "蓝图编辑器" or "技能时间轴"))
         area.Live=null;
   DrawWorkspace();
   return true;
 }
 internal void CloseBlueprint(){
   if(blueprints!=null&&SetBlueprintDocument(null))status.Text="已关闭蓝图。";
 }
 internal bool StartBlueprint(BlueprintDoc doc){
   if(string.IsNullOrEmpty(doc.Id)||File.Exists(Path.Combine(BlueprintFolder,doc.Id+Blueprint.Ext)))doc.Id=Blueprint.NewObjectId();
   return SetBlueprintDocument(new BlueprintSession(BlueprintFolder,doc));
 }
 internal void NewBlueprint(bool skill){
   var doc=new BlueprintDoc{Id=Blueprint.NewObjectId(),Created=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")};
   if(skill){doc.Kind="skill";doc.Name="新建技能";doc.Ability=new();}
   try{StartBlueprint(doc);}catch(Exception e){status.Text="新建蓝图失败。"+e.Message;}
 }
 internal bool OpenBlueprintFile(string path,bool recovery=false){
   try{
     if(!recovery&&string.Equals(blueprints?.File,path,StringComparison.OrdinalIgnoreCase)&&File.Exists(path)){
       status.Text="该蓝图已打开。";return true;
     }
     var candidate=new BlueprintSession(BlueprintFolder,new BlueprintDoc{Id=Blueprint.NewObjectId()});
     candidate.Load(path);
     if(recovery){
       candidate.DetachDraft();
       candidate.Doc.Name+=" · 恢复副本";
     }
     if(!SetBlueprintDocument(candidate))return false;
     status.Text="已打开 "+candidate.Doc.Name;
     if(StrikeMigration.Has(candidate.Doc))
       Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
         if(blueprints==candidate)workspace.Leaves().Select(a=>a.Live?.Content).OfType<BlueprintPane>().FirstOrDefault(p=>p.IsVisible)?.PreviewStrikes();
       }));
     return true;
   }catch(Exception e){status.Text="无法打开蓝图。"+e.Message;return false;}
 }
 internal void BlueprintOpenMenu(Button anchor){
   var menu=Col();
   void Entry(string title,Action open,string hint=null){
     var b=MenuAction(title,()=>{HideWorkspacePopup();open();});
     if(hint!=null)b.ToolTip=hint;
     menu.Children.Add(b);
   }
   void Files(string folder,string label,bool recover){
     if(!Directory.Exists(folder))return;
     int count=0;
     foreach(var path in Directory.EnumerateFiles(folder,"*"+Blueprint.Ext).OrderByDescending(File.GetLastWriteTimeUtc)){
       if(recover&&path==blueprints?.RecoveryFile)continue;
       string title;
       try{title=Blueprint.Parse(File.ReadAllText(path)).Name;}catch{continue;}
       if(count==0){menu.Children.Add(MenuSeparator());menu.Children.Add(T(label,Dim,11,true));}
       Entry(title,()=>OpenBlueprintFile(path,recover),Path.GetFileName(path)+"   ·   "+File.GetLastWriteTime(path).ToString("g"));
       if(++count>=20)break;
     }
   }
   try{
     Directory.CreateDirectory(BlueprintFolder);
     Entry("从文件打开…",()=>{
       var dialog=new Microsoft.Win32.OpenFileDialog{Filter="蓝图文件|*.json|从备份恢复为副本|*.bak",InitialDirectory=BlueprintFolder};
       if(dialog.ShowDialog(this)==true)OpenBlueprintFile(dialog.FileName);
     });
     if(blueprints?.File is {} current&&File.Exists(current+".v1.bak"))
       Entry("从 v1 原件恢复为副本",()=>OpenBlueprintFile(current+".v1.bak"));
     Files(Path.Combine(BlueprintFolder,"recovery"),"未保存的恢复副本",true);
     Files(Path.Combine(BlueprintFolder,"retained"),"退出时保留的草稿",true);
     Files(BlueprintFolder,"最近保存",false);
     ShowWorkspacePopup(anchor,ScrollCommands(menu));
   }catch(Exception e){status.Text="无法读取蓝图目录。"+e.Message;}
 }
 internal void BlueprintTemplateMenu(Button anchor){
   var menu=Col();
   BlueprintPane.Templates((name,make)=>{
     var button=MenuAction(name,()=>{
       HideWorkspacePopup();
       try{
         var doc=make();
         if(!name.Contains("旧图"))doc=StrikeMigration.Template(doc);
         StartBlueprint(doc);
       }catch(Exception ex){status.Text="模板打开失败。"+ex.Message;}
     });
     menu.Children.Add(button);
   });
   ShowWorkspacePopup(anchor,ScrollCommands(menu));
 }
 UIElement BlueprintStart(bool timeline){
   Button open=null,templates=null;
   var title=T(timeline?"未打开技能蓝图":"未打开蓝图",White,16,true);
   title.HorizontalAlignment=HorizontalAlignment.Center;
   var choices=Wrap();
   choices.HorizontalAlignment=HorizontalAlignment.Center;
   if(!timeline)choices.Children.Add(StripButton("新建蓝图",()=>NewBlueprint(false),"blueprint.new","新建空白行为蓝图",true));
   choices.Children.Add(StripButton("新建技能",()=>NewBlueprint(true),"blueprint.skill","新建带时间轴的技能蓝图",timeline));
   choices.Children.Add(open=StripButton("打开 ▾",()=>BlueprintOpenMenu(open),"blueprint.open","从文件、最近保存或恢复副本打开蓝图"));
   if(!timeline)choices.Children.Add(templates=StripButton("从模板新建 ▾",()=>BlueprintTemplateMenu(templates),"blueprint.templates","浏览蓝图模板"));
   var body=Col(title,choices);body.VerticalAlignment=VerticalAlignment.Center;
   body.HorizontalAlignment=HorizontalAlignment.Center;body.Margin=M(8,5);
   return Block(body,Back);
 }
}
