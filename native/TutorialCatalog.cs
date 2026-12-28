using System.Reflection;
using System.Windows.Automation;

namespace Rotation;

partial class MainWin {
  Window lessonDirectory;
  Process lessonProcess;
  bool showLessonWelcome;
  // Each route must point to a practice that actually uses this editor.
  internal static string EditorLesson(string title)=>title switch{
    "队伍与环境" or "逐帧" or "逐击伤害" or "战斗日志" or "综合分析" or "出伤时间轴" or "战斗时间轴"=>"intro",
    "动作编辑器" or "添加动作"=>"topic.loop",
    "交互排轴"=>"topic.steer",
    "圣遗物优化" or "参数反演"=>"topic.optimize",
    "数据曲线" or "能量与等待"=>"topic.curves",
    "二维战场" or "目标伤害"=>"topic.movement",
    "反应记录" or "元素与反应"=>"topic.elements",
    "蓝图编辑器" or "逐帧调试"=>"topic.blueprint",
    "技能时间轴"=>"actor.simple",
    "结果对照"=>"topic.icd",
    "模组管理器"=>"topic.release",
    "练度与背包"=>"topic.inventory",
    "战斗规则"=>"topic.buff",
    _=>null
  };
  static bool LessonEntry(string title)=>!InLesson&&EditorLesson(title)!=null;
  internal void LearnEditor(string title){
    if(EditorLesson(title) is {} course)OpenTutorials(course);
  }
  void OfferTutorials(){
    if(showLessonWelcome&&!InLesson&&lessonShelf.Options().Welcome)
      Dispatcher.InvokeAsync(()=>{if(IsLoaded&&OwnedWindows.Count==0)LessonMenu("intro",true);},DispatcherPriority.ContextIdle);
  }
  internal void OpenTutorials()=>OpenTutorials("");
  internal void OpenTutorials(string course){
    if(InLesson){lessonCoach?.Pause();return;}
    if(lessonDirectory!=null){lessonDirectory.Activate();return;}
    var ready=GetType().GetMethod("FinishWorkspaceInput",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
    if(ready?.Invoke(this,null) is false)return;
    if(Keyboard.FocusedElement is FrameworkElement focus){
      if(Validation.GetHasError(focus)){focus.BringIntoView();return;}
      for(DependencyObject e=focus;e is Visual;e=VisualTreeHelper.GetParent(e))
        if(e is NumericField field&&field.Editing&&!field.CommitInput())return;
    }
    LessonMenu(course,false);
  }

  internal static T LessonName<T>(T control,string name,string id=null)where T:FrameworkElement{
    AutomationProperties.SetName(control,name);
    if(!string.IsNullOrEmpty(id))AutomationProperties.SetAutomationId(control,"tutorial."+id);
    return control;
  }
  static TextBlock LessonText(string text,string color=White,double size=13,bool bold=false){
    var t=T(text,color,size,bold);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;
    t.LineHeight=Math.Ceiling(size*1.62);return t;
  }

  void LessonMenu(string selected,bool welcome){
    var list=LessonCatalog();
    if(list.Count==0){Warn("当前版本还没有可用课程。");return;}
    var prefs=lessonShelf.Options();
    var recommended=prefs.Record&&!welcome&&string.IsNullOrEmpty(selected)?lessonShelf.Recommend(list):null;
    var chosen=list.FirstOrDefault(x=>x.Id==selected)??recommended??list[0];
    string route=chosen.Route;
    var d=lessonDirectory=Dialog(this,welcome?"欢迎使用排轴工作台":"交互教程  /  独立练习",Math.Min(944,Math.Max(530,ActualWidth-42)),Math.Min(702,Math.Max(380,ActualHeight-56)));
    d.MinWidth=380;d.MinHeight=288;
    var note=LessonText("练习仅使用随包样例。原工作台可以保持打开，未保存的排轴不会被覆盖。",Dim,12);
    var heading=LessonText(welcome?"用 6 秒找到一次命中":"交互教程",White,22,true);
    var tabs=Wrap();var courses=Col();var info=Col();
    var live=LessonText(!string.IsNullOrEmpty(selected)&&chosen.Id!=selected?
      "本版本未提供该课。可以先学习下列课程。":"",Gold,12);
    var content=Col();
    void Options(){
      try{lessonShelf.SetOptions(prefs);}
      catch(Exception e)when(LessonShelf.Recoverable(e)){live.Text="本次设置暂未保存。"+e.Message;}
    }
    void CloseMenu(){prefs.Welcome=false;Options();d.Close();}
    void Begin(string mode){
      if(!string.IsNullOrEmpty(chosen.Disabled)){live.Text=chosen.Disabled;return;}
      if(lessonProcess is {HasExited:false}){live.Text="已打开一个练习窗口。请先从那里返回工作区。";return;}
      if(mode!="resume"&&prefs.Record){
        var old=lessonShelf.Read(chosen,out var message);
        if((old!=null||message.Length>0)&&
           MessageBox.Show(d,"重新练习并保存后会替换这一课的旧进度。其他课程和工作台方案不受影响。","重新开始",
             MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
      }
      try{
        var request=new LessonRequest(chosen.Id,mode,prefs.Record);
        var opened=Process.Start(LessonStart(request))??throw new IOException("未能启动练习窗口。");
        lessonProcess=opened;
        CloseMenu();
        _=ReturnFromLesson(opened);
      }catch(Exception e)when(LessonShelf.Recoverable(e)||e is System.ComponentModel.Win32Exception){
        live.Text="练习窗口无法启动。"+e.Message;
      }
    }
    void ShowInfo(){
      info.Children.Clear();
      var course=chosen;
      string issue="";
      var saved=!prefs.Record||course.Disabled!=null?null:lessonShelf.Read(course,out issue);
      if(course==recommended&&prefs.Record)info.Children.Add(LessonText(saved==null?"已完成先修课  ·  推荐继续":"最近的练习",Green,12,true));
      info.Children.Add(LessonText(course.Title,White,18,true));
      info.Children.Add(LessonText(course.Summary,Dim));
      info.Children.Add(LessonText($"约 {course.Minutes} 分钟   ·   {course.Steps?.Length??0} 步   ·   课程版本 {course.Version}",Blue,12));
      if(course.Disabled!=null){info.Children.Add(LessonText(course.Disabled,Gold));return;}
      if(issue.Length>0)info.Children.Add(LessonText(issue,Gold,12));
      if(saved!=null){
        int pos=saved.Position(course);
        info.Children.Add(LessonText((saved.Complete(course)?"已完成":"上次练到")+"　"+course.Steps[pos].Title+
          "    "+saved.Updated.ToLocalTime().ToString("M 月 d 日 HH:mm"),Green));
      }
      var start=Wrap();
      if(saved!=null)start.Children.Add(LessonName(Btn("继续练习",()=>Begin("resume"),true),"继续练习","continue"));
      if(prefs.Record&&course.Previous is string key&&list.FirstOrDefault(x=>x.Id==key) is {Disabled:null} before&&
         lessonShelf.Read(before,out _) is {Finished:true} previous&&previous.Complete(before))
        start.Children.Add(Btn("从我的上一版继续",()=>Begin("previous"),saved==null));
      string newName=welcome&&course.Id=="intro"?"跟着做一次排轴":saved==null?"开始练习":"从头练习";
      start.Children.Add(LessonName(Btn(newName,()=>Begin("new"),saved==null),newName,"start"));
      info.Children.Add(start);
      info.Children.Add(LessonText("学习步骤",Green,13,true));
      int n=0;
      foreach(var step in course.Steps){
        string mark=saved?.Marks.GetValueOrDefault(step.Id);
        var text=LessonText((++n).ToString("00")+"    "+step.Title,White);
        var label=T(saved?.Status(step.Id)??"待练习",mark is "done" or "hint"?Green:Dim,11);
        var row=Docked(text,right:label);row.ToolTip=step.Goal;
        info.Children.Add(row);
      }
      if(!prefs.Record)info.Children.Add(LessonText("本次只在内存中练习，不会读取、覆盖或删除原有课程进度。",Gold,12));
    }
    void Fill(){
      tabs.Children.Clear();courses.Children.Clear();
      foreach(string item in list.Select(x=>x.Route).Distinct()){
        var b=Btn(item,()=>{route=item;chosen=list.First(x=>x.Route==item);Fill();},route==item);
        tabs.Children.Add(LessonName(b,item));
      }
      foreach(var item in list.Where(x=>x.Route==route)){
        var card=Btn("",()=>{chosen=item;Fill();},chosen==item);
        card.Content=Col(LessonText(item.Title,White,13,true),
          LessonText(item.Disabled==null?item.Minutes+" 分钟    "+item.Steps.Length+" 步":"暂不可用",item.Disabled==null?White:Gold,11));
        card.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        card.Margin=M(1,3);
        courses.Children.Add(LessonName(card,item.Title,"course."+item.Id));
      }
      ShowInfo();
    }
    var recording=Check("在本机保留学习进度",prefs.Record,b=>{prefs.Record=b;Options();ShowInfo();});
    var highlight=Check("高亮操作位置",prefs.Highlight,b=>{prefs.Highlight=b;Options();});
    var footer=Wrap(recording,highlight);
    if(welcome)footer.Children.Add(Btn("从已有方案开始",()=>{CloseMenu();LoadPlan();}));
    footer.Children.Add(Btn(welcome?"以后再说":"返回工作台",CloseMenu));
    Fill();
    var main=Scroll(content);
    void Adapt(bool narrow){
      if(content.Tag is bool b&&b==narrow)return;
      content.Tag=narrow;
      // The layout is re-used at narrow widths, with a single reading column.
      if(courses.Parent is Panel a)a.Children.Remove(courses);
      if(info.Parent is Panel c)c.Children.Remove(info);
      content.Children.Clear();
      if(narrow){content.Children.Add(courses);content.Children.Add(info);}
      else{
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=new(34,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new(66,GridUnitType.Star)});
        Place(grid,courses,0);Place(grid,info,1);content.Children.Add(grid);
      }
      info.Margin=narrow?new Thickness(0,12,0,0):new Thickness(18,0,0,0);
    }
    d.Content=Block(Docked(main,Col(heading,note,tabs),Col(live,footer)),PanelBg,15);
    Adapt(d.Width<660);d.SizeChanged+=(_,_)=>Adapt(d.ActualWidth<660);
    d.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){CloseMenu();e.Handled=true;}};
    d.Closed+=(_,_)=>lessonDirectory=null;
    d.Show();
  }
  static ProcessStartInfo LessonStart(LessonRequest request){
    string exe=Environment.ProcessPath??throw new InvalidOperationException("找不到应用程序。");
    var info=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Root};
    if(string.Equals(Path.GetFileNameWithoutExtension(exe),"dotnet",StringComparison.OrdinalIgnoreCase))
      info.ArgumentList.Add(typeof(MainWin).Assembly.Location);
    request.AddTo(info);
    return info;
  }
  async Task ReturnFromLesson(Process child){
    try{
      await child.WaitForExitAsync();
      if(IsLoaded&&child.ExitCode!=0){
        status.Text="练习已退出，原工作台未被替换。可在交互教程中继续上一个检查点。";status.Foreground=B(Gold);
      }
    }catch(InvalidOperationException){}
    finally{if(lessonProcess==child)lessonProcess=null;child.Dispose();}
  }
}
