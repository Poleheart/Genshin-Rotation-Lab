namespace Rotation;

// Store stable built-in IDs only. Editor excerpts, imported text, document
// names, search text and targets on the clipboard are never serialized.
sealed class GuideBookmarks {
  readonly string file;
  internal readonly HashSet<string> Favorites=new(StringComparer.Ordinal);
  internal readonly List<string> Recent=[];
  internal bool History {get;private set;}
  internal string Alert {get;private set;}="";
  internal GuideBookmarks(string root){
    file=Path.Combine(root,"handbook.json");
    try{
      if(!File.Exists(file))return;
      if(new FileInfo(file).Length>512*1024)throw new InvalidDataException();
      var v=J.Parse(File.ReadAllText(file));
      if(v?["format"].I()!=1)throw new InvalidDataException();
      History=v["history"].Yes();
      if(v["favorites"] is Arr saved)Favorites.UnionWith(saved.Select(x=>x.Str()).Where(x=>x.Length<=240));
      if(History&&v["recent"] is Arr recent)Recent.AddRange(recent.Select(x=>x.Str()).Where(x=>x.Length<=240).Distinct().Take(30));
    }catch(Exception ex) when(ex is JsonException or IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException){
      Alert="无法读取本机手册偏好，已按空白列表打开。";
    }
  }
  internal void Save(HandbookIndex index){
    Favorites.RemoveWhere(s=>!index.ById.ContainsKey(s));
    Recent.RemoveAll(s=>!index.ById.ContainsKey(s));
    var state=new {format=1,history=History,favorites=Favorites.Order(StringComparer.Ordinal),recent=Recent};
    try{Atomic(file,JsonSerializer.Serialize(state,Pretty));Alert="";}
    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Alert="手册偏好写入失败，本次更改仍保留在当前窗口。";}
  }
  internal void KeepHistory(HandbookIndex ix,bool on){
    History=on;if(!on)Recent.Clear();Save(ix);
  }
  internal void Record(HandbookIndex ix,string id){
    if(!History||!ix.ById.ContainsKey(id)||Recent.FirstOrDefault()==id)return;
    Recent.Remove(id);Recent.Insert(0,id);
    if(Recent.Count>30)Recent.RemoveRange(30,Recent.Count-30);
    Save(ix);
  }
  internal void Star(HandbookIndex ix,string id){
    if(!ix.ById.ContainsKey(id))return;
    if(!Favorites.Add(id))Favorites.Remove(id);
    Save(ix);
  }
}

sealed class GuideSession(MainWin owner,J seed) {
  internal readonly MainWin Owner=owner;
  internal readonly GuideBookmarks Marks=new(Home);
  internal readonly string Build=Handbook.BuildName();
  internal GuideFocus Latest {get;private set;}=new("faq/flow");
  internal void PointTo(GuideFocus f){if(f!=null&&!string.IsNullOrWhiteSpace(f.Id))Latest=f;}
  Task<HandbookIndex> load;
  internal int KeyRevision {get;private set;}
  internal event Action KeymapChanged;
  internal void RefreshKeys(){
    load=null;KeyRevision++;KeymapChanged?.Invoke();
  }
  internal Task<HandbookIndex> Load(){
    if(load==null||load.IsFaulted||load.IsCanceled){
      var commands=Owner.CurrentGuideCommands().Concat(Owner.CourseGuidePages()).ToArray();
      load=Task.Run(()=>HandbookIndex.Open(seed,commands,Root));
    }
    return load;
  }
}

// Workspaces and lessons are optional companion worktrees. Availability and
// command labels come from the host, never from an imported blueprint.
partial class MainWin {
  J manualSeed;
  GuideSession manualSession;
  Window manualWindow;
  GuideReader manualReader;
  internal GuideSession ManualSession=>manualSession??=new(this,manualSeed);
  internal IEnumerable<GuidePage> CurrentGuideCommands(){
    foreach(var c in WorkspaceCommands()){
      if(string.IsNullOrWhiteSpace(c.Id)||string.IsNullOrWhiteSpace(c.Title))continue;
      var page=new GuidePage("cmd/"+c.Id,c.Title,"操作命令","从「"+c.Path+"」打开。",c.Id+" "+c.Keys,"本机命令目录")
        .Add("当前入口",c.Path).Add("当前快捷键",string.IsNullOrWhiteSpace(c.Keys)?"未绑定":c.Keys);
      if(PreferenceCatalog.ById.TryGetValue("key."+c.Id,out var key))
        page.Add("默认快捷键",key.Show(key.Default)).Add("调整键位","编辑 → 首选项 → 快捷键。请按「"+key.Name+"」查找并核对作用范围。");
      page.Add("使用条件",c.Reason);
      yield return page;
    }
    foreach(var field in PreferenceCatalog.All){
      var card=new GuidePage("pref/"+field.Id,field.Name,"首选项","编辑 → 首选项 → "+field.Group+"。"+field.Scope+"。",
        field.Id+" "+field.Aliases+" "+field.Group,"设置目录  /  本机");
      card.Add("默认值",field.Show(field.Default));
      if(field.Kind==PreferenceKind.Key){
        string id=field.Id[4..];string current=Preferences.Shortcut(id);
        card.Add("当前快捷键",current.Length>0?current:"未绑定");
      }
      if(field.Kind==PreferenceKind.Number)card.Add("范围",field.Min+" 至 "+field.Max+field.Unit);
      if(field.Choices!=null)card.Add("选项",string.Join("  ·  ",field.Choices));
      card.Add("配置导出",field.Portable?"可随个人界面设置导出。":"仅保存在本机。");
      yield return card with{Related=["cmd/preferences","doc/首选项与项目声明/0"]};
    }
  }
  internal UIElement CreateManualPane()=>new GuideReader(ManualSession);
  internal void OpenManual()=>ShowGuide(ContextGuide(),false);
  internal void ShowGuide(GuideFocus at,bool separate=false,Window source=null){
    if(manualSeed==null){Help();return;}
    var session=ManualSession;
    session.PointTo(at);
    if(!separate&&!InLesson&&(source==null||source==this)){
      var target=OpenEditorWorkspace("使用手册",a=>a.Live?.Content is not GuideReader {Pinned:true});
      if(target?.Live?.Content is GuideReader reader)reader.Visit(session.Latest);
      return;
    }
    bool reuse=manualWindow?.IsVisible==true&&!manualReader.Pinned;
    if(!reuse){
      var view=new GuideReader(session,true);
      Window host=source?.IsVisible==true?source:this;
      var screen=DesktopBounds.Visible;
      var win=Dialog(host,"使用手册  ·  排轴工作台",Math.Min(screen.Width*.69,1110),Math.Min(screen.Height*.89,865));
      win.MinWidth=Math.Min(342,screen.Width);win.MinHeight=Math.Min(310,screen.Height);
      win.WindowStartupLocation=WindowStartupLocation.Manual;
      win.ShowActivated=false;
      var offset=manualWindow?.IsVisible==true?40:0;
      var rect=host.WindowState==WindowState.Maximized?screen:new Rect(host.Left,host.Top,host.ActualWidth,host.ActualHeight);
      win.Left=Math.Max(screen.Left,Math.Min(screen.Right,rect.Right)-win.Width-14-offset);
      win.Top=Math.Max(screen.Top,Math.Min(screen.Bottom-win.Height,rect.Top+52+offset));
      win.Content=view;
      win.Closed+=(_,_)=>{if(manualWindow==win){manualWindow=null;manualReader=null;}};
      manualWindow=win;manualReader=view;win.Show();
    }
    manualReader.Visit(session.Latest);
  }
  internal void ManualFallback()=>Help();
}
