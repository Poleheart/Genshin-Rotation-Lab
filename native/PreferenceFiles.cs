using System.Reflection;
namespace Rotation;

partial class MainWin {
  readonly DispatcherTimer recoveryClock=new(DispatcherPriority.Background);
  string recentFile=>Path.Combine(Home,"recent-plans.json");
  bool preserveLast;
  string lastRecovery;
  string RunCaption=>"▶   运行模拟   "+Preferences.Shortcut("run").Replace("Ctrl+Enter","Ctrl ↵");

  internal J BlankPlan(PreferenceSnapshot cfg){
    // At least one team slot is required by the model. Start with the existing
    // one-person Kaeya template, then remove every scripted action.
    var p=db["presets"][3].Copy();p["title"]="未命名排轴";p["steps"]=new Arr();
    p["custom"]=false;p["script"]="";
    foreach(string key in new[]{"duration","cycles","iterations","delay","enemy","hitlag","ignore","simulateDisplacement"})
      p[key]=JsonSerializer.SerializeToNode(cfg.Values["blank."+key]);
    int seed=cfg.Number("blank.seed");
    if(seed!=0)p["fixedSeed"]=seed;else p.AsObject().Remove("fixedSeed");
    return p;
  }
  void NewBlankPlan()=>Use(BlankPlan(Preferences.Saved));
  async Task SimulateIfReady(){
    if(!plan["custom"].Yes()&&Steps.Count==0){
      status.Text="当前排轴没有动作。请在「添加动作」中编排后运行。"+(result==null?"":"　图表仍为上次模拟的结果。");
      status.Foreground=B(Gold);return;
    }
    await Simulate();
  }
  IEnumerable<string> RecentPlans(){
    int limit=Preferences.Saved.Number("save.recent");
    if(limit==0||!File.Exists(recentFile))return [];
    try{
      var list=JsonSerializer.Deserialize<string[]>(File.ReadAllText(recentFile))??[];
      return list.Where(s=>!string.IsNullOrWhiteSpace(s)&&Path.IsPathFullyQualified(s)&&
        Path.GetExtension(s).Equals(".json",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Take(limit).ToArray();
    }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){return [];}
  }
  void RememberFile(string path){
    try{
      int limit=Preferences.Saved.Number("save.recent");
      var list=RecentPlans();if(path!=null)list=list.Prepend(Path.GetFullPath(path));
      Atomic(recentFile,JsonSerializer.Serialize(list.Distinct(StringComparer.OrdinalIgnoreCase).Take(limit).ToArray(),Pretty));
    }catch(Exception e)when(e is IOException or UnauthorizedAccessException){status.Text="最近文件记录未保存，排轴不受影响。";}
  }
  void OnPlanOpened(string path){
    RememberFile(path);
    // The workspace command bar is optional in standalone builds.
    GetType().GetMethod("MarkPlanFileClean",BindingFlags.NonPublic|BindingFlags.Instance,null,Type.EmptyTypes,null)?.Invoke(this,null);
  }
  async void OpenRecentPlan(string path){
    try{
      var p=J.Parse(await File.ReadAllTextAsync(path),documentOptions:new(){AllowDuplicateProperties=false});
      if(IsLunarisRecord(p)){
         if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("战斗记录不能超过 8 MiB。");
         ShowLunaris(p,path);return;
      }
      await Bridge("check",p);
      Use(p);OnPlanOpened(path);
    }catch(Exception e){Warn("打开方案失败。\n"+e.Message);}
  }
  static string PlanFileText(J snapshot)=>snapshot.ToJsonString(Pretty);
  void SavePlanAs(){
    var dialog=new Microsoft.Win32.SaveFileDialog{Filter="排轴方案|*.json",FileName=string.Concat(plan["title"].Str().Split(Path.GetInvalidFileNameChars()))+".json"};
    if(dialog.ShowDialog(this)!=true)return;
    try{Atomic(dialog.FileName,PlanFileText(plan));OnPlanOpened(dialog.FileName);}
    catch(Exception e)when(e is UnauthorizedAccessException or IOException){Warn("另存方案失败。\n"+e.Message);}
  }
  void RecentMenu(){
    var menu=new ContextMenu();
    foreach(string file in RecentPlans()){
      var item=new MenuItem{Header=Path.GetFileName(file),ToolTip=file};
      item.Click+=(_,_)=>OpenRecentPlan(file);menu.Items.Add(item);
    }
    if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header="没有最近文件",IsEnabled=false});
    menu.IsOpen=true;
  }
  internal static void SaveRecovery(string home,string json,int retain){
    string folder=Path.Combine(home,"recovery");
    Directory.CreateDirectory(folder);
    string filename=$"plan-{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{Guid.NewGuid():N}.json";
    Atomic(Path.Combine(folder,filename),json);
    foreach(string file in Directory.EnumerateFiles(folder,"plan-*.json")
      .Where(f=>Regex.IsMatch(Path.GetFileName(f),@"\Aplan-\d{8}-\d{6}-\d{7}-[a-f0-9]{32}\.json\z"))
      .OrderDescending(StringComparer.Ordinal).Skip(Math.Max(1,retain)))File.Delete(file);
  }
  void RecoveryTick(){
    if(plan==null||preserveLast)return;
    string json=plan.ToJsonString(Pretty);if(json==lastRecovery)return;
    try{SaveRecovery(Home,json,Preferences.Saved.Number("save.keep"));lastRecovery=json;}
    catch(Exception e)when(e is IOException or UnauthorizedAccessException){status.Text="恢复副本写入失败，请检查本机保存目录。";}
  }
  void ScheduleRecovery(){
    recoveryClock.Stop();
    int minutes=Preferences.Saved.Number("save.interval");if(minutes==0)return;
    recoveryClock.Interval=TimeSpan.FromMinutes(minutes);recoveryClock.Start();
  }
  void AttachPreferences(){
    recoveryClock.Tick+=(_,_)=>RecoveryTick();ScheduleRecovery();
    foreach(var view in new UIElement[]{side,editHost,graph,viewHost,frameBody,hits,log,sources,energy,enemy})PreferenceTheme.Watch(view as FrameworkElement);
    Preferences.Changed+=AppearanceChanged;
    Closed+=(_,_)=>{recoveryClock.Stop();Preferences.Changed-=AppearanceChanged;};
  }
  void AppearanceChanged(PreferenceSnapshot old,PreferenceSnapshot currentSettings){
    if(ParkedLimit<WorkspaceCachePolicy.Limit(old.Text(WorkspaceCachePolicy.Id)))
      TrimWorkspaceCache(changed:true);
    if(run!=null)RefreshPlanStatus();
    if(PreferenceCatalog.Keys.Any(k=>!Equals(old.Values[k.Id],currentSettings.Values[k.Id])))manualSession?.RefreshKeys();
    if(result==null)return;
    if(PreferenceCatalog.All.Any(s=>s.Group is "数值与表格" or "外观"&&!Equals(old.Values[s.Id],currentSettings.Values[s.Id]))){
      Metrics();
      if(frameBody.IsVisible)DrawFrame(frameBody);
      foreach(var panel in framePanels.Where(b=>b.IsVisible))DrawFrame(panel);
    }
  }
  void OpenPreferences(){
    var before=Preferences.Saved;
    Preferences.ReloadSaved();
    new PreferenceEditor(this).ShowDialog();
    if(before.Number("save.recent")!=Preferences.Saved.Number("save.recent"))RememberFile(null);
    if(before.Number("save.interval")!=Preferences.Saved.Number("save.interval"))ScheduleRecovery();
  }
  bool PreferenceKey(KeyEventArgs e){
    if(e.Handled||e.Key is Key.ImeProcessed or Key.DeadCharProcessed)return false;
    if(e.Key==Key.D0&&Keyboard.Modifiers==ModifierKeys.Control){
      var settings=Preferences.Current.Edit();settings["appearance.scale"]=100;
      Preferences.Preview(new(System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(settings)));
      status.Text="本次会话界面缩放已还原为 100%。在首选项中应用可保存。";return e.Handled=true;
    }
    if(PreferenceKeys.InputActive||!Preferences.Matches("preferences",e))return false;
    e.Handled=true;if(!e.IsRepeat&&plan!=null)OpenPreferences();return true;
  }
}
