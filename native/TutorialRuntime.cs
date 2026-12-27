using System.Reflection;

namespace Rotation;

partial class MainWin {
  bool LessonLayoutValid(Area layout)=>ValidArea(layout);
  LessonCoach lessonCoach;
  async Task BeginLesson(){
    var list=LessonCatalog();
    var course=list.FirstOrDefault(x=>x.Id==lessonLaunch.Id);
    if(course==null||course.Disabled!=null){
      Environment.ExitCode=2;
      LessonFailure(course?.Disabled??"当前版本没有这门课程。");return;
    }
    try{
      var options=lessonShelf.Options();
      var record=lessonLaunch.Record&&options.Record;
      if(record&&lessonLaunch.Mode=="resume"){
        var initial=lessonShelf.Read(course,out var issue);
        if(initial==null)throw new InvalidDataException(issue.Length>0?issue:"未找到这门课的练习进度。");
        await Bridge("check",initial.Live.Plan);
      }
      if(record&&lessonLaunch.Mode=="previous"&&!list.Any(c=>c.Id==course.Previous))
        throw new InvalidDataException("未找到先修课程。");
      var original=(FrameworkElement)Content;Content=null;
      MinWidth=650;MinHeight=424;
      Title="练习中  /  "+course.Title+"  ·  原神排轴";
      lessonCoach=new LessonCoach(this,original,course,lessonShelf,record,options.Highlight);
      lessonCoach.Start(lessonLaunch.Mode,list);
    }catch(Exception ex){
      
      lessonCoach?.Dispose();lessonCoach=null;
      LessonFailure("练习暂时无法打开。可能已有窗口在使用进度，或练习文件与当前版本不匹配。\n"+ex.Message);
    }
  }
  void LessonFailure(string message){
    Content=Block(Col(LessonText("交互教程",Green,20,true),LessonText(message),Btn("返回我的工作区",Close)),Back,24);
  }
  void OpenLessonManual(LessonStep step,bool context=false){
    var target=context?LessonContext(lessonCoach?.Lab?.Workspace,Mouse.DirectlyOver as DependencyObject,Keyboard.FocusedElement as DependencyObject):null;
    if(target==null&&step.Manual!=null)target=new(step.Manual,Title:"交互教程  /  "+step.Title);
    if(target!=null)ShowGuide(target,true,this);
    else Info("这一步怎么做  /  "+step.Title,step.Goal+"\n\n"+step.Hint);
  }
  FrameworkElement LessonAnchor(string id){
    if(id==null)return null;
    var locate=typeof(MainWin).GetMethod("WorkspaceAnchor",BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(string)],null);
    var control=locate?.Invoke(this,[id]) as FrameworkElement;
    return control??workspace?.Leaves().FirstOrDefault(x=>x.Kind==id)?.Panel;
  }
  void RevealLessonEditor(string id){
    if(id==null)return;
    var reveal=typeof(MainWin).GetMethod("RevealWorkspaceEditor",BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(string)],null);
    reveal?.Invoke(this,[id]);
  }
  internal sealed partial class LessonCoach:IDisposable {
    readonly MainWin host;
    readonly LessonCourse course;
    readonly LessonShelf shelf;
    readonly bool record;
    readonly FrameworkElement original;
    readonly J seed;
    Obj previous;
    FileStream lease;
    LessonSave save;
    internal LessonLab Lab {get;private set;}
    internal LessonSave Progress=>save;
    internal bool Paused {get;private set;}
    internal bool Finished=>save?.Finished==true;
    internal bool Exiting {get;private set;}
    internal bool Busy=>host.busy||Lab?.Working==true;
    internal bool DemoMode=>Lab?.IsDemo==true;
    internal bool Closed {get;private set;}
    LessonPoint restoreDemo;
    Border workspaceSlot;
    bool reloading;
    long epoch;
    internal LessonCoach(MainWin host,FrameworkElement original,LessonCourse course,LessonShelf shelf,bool record,bool highlight){
      this.host=host;this.course=course;this.shelf=shelf;this.record=record;this.original=original;
      this.highlight=highlight;
      seed=host.plan.Copy();
    }
    internal void Start(string mode,List<LessonCourse> list){
      if(record)lease=shelf.Acquire(course);
      string warning="";
      if(record&&mode=="resume"){
        save=shelf.Read(course,out warning);
        if(save==null)throw new InvalidDataException(warning.Length==0?"此前练习进度已不可用。":warning);
      }else{
        save=LessonSave.Empty(course);
        if(record&&mode=="previous"&&list.FirstOrDefault(x=>x.Id==course.Previous) is {} prior){
          var priorSave=shelf.Read(prior,out warning);
          if(priorSave==null||!priorSave.Complete(prior))throw new InvalidDataException("请先完成上一级，或直接选择本级起点。");
          previous=priorSave.Live.Data.Copy().AsObject();
        }
      }
      Shell();
      Restore(save.Live);
      if(warning.Length>0)Notice(warning);
    }
    LessonPoint Capture(){
      Lab.SaveView?.Invoke();
      // Step 1 is captured before WPF has raised Loaded. A mounted editor
      // has a logical parent already, even when hidden by a narrow layout.
      string layout=Lab.Workspace?.Parent!=null&&host.workspace!=null?JsonSerializer.Serialize(host.workspace):null;
      return new(Lab.Step.Id,Lab.Data.Copy().AsObject(),host.plan.Copy(),host.current,layout);
    }
    void Restore(LessonPoint point,bool demo=false){
      reloading=true;epoch++;
      try{
        ClearMarker();
        Lab?.Dispose();Lab=null;
        if(workspaceSlot!=null)workspaceSlot.Child=null;
        workspaceSlot=new Border{Child=original};
        practice.Child=null;
        if(point?.Layout is string json){
          try{
            var layout=JsonSerializer.Deserialize<Area>(json);
            if(host.LessonLayoutValid(layout)){host.workspace=layout;host.maximized=null;host.DrawWorkspace();}
          }catch(Exception error)when(error is JsonException or ArgumentException or InvalidDataException){
            Notice("原练习布局有误，继续使用当前布局。");
          }
        }
        host.plan=(point?.Plan??seed).Copy();
        host.undo.Clear();host.redo.Clear();host.previous=null;host.zone=1;
        host.result=host.actual=null;host.dirty=false;host.current=point?.Frame??0;
        host.chart.Hits=[];host.chart.Bars=[];host.chart.Stars=[];host.chart.Seeds=[];host.events=[];
        host.hits.ItemsSource=null;host.log.ItemsSource=null;
        host.Reload();
        var index=Math.Max(0,Array.FindIndex(course.Steps,s=>s.Id==point?.Step));
        var lab=Lab=new LessonLab(host,course,point?.Data.Copy().AsObject(),previous?.Copy().AsObject(),index){
          IsDemo=demo,Workspace=workspaceSlot,Notify=QueueCheck,Feedback=Notice,ResolveAnchor=host.LessonAnchor
        };
        if(point==null)course.Start?.Invoke(lab);
        practice.Child=course.Build(lab)??throw new InvalidDataException("课程没有可操作的界面。");
        if(!Finished)lab.EnterStep();
        if(!demo&&!save.Starts.ContainsKey(lab.Step.Id))save.Starts[lab.Step.Id]=Capture();
        RenderCard();
      }finally{reloading=false;}
      QueueCheck();
    }
    internal bool Keep(){
      if(!record||Closed)return true;
      try{
        save.Live=DemoMode?restoreDemo.ClonePoint():Capture();
        shelf.StoreProgress(save,course);
        return true;
      }catch(Exception ex)when(LessonShelf.Recoverable(ex)){
        Notice("本次练习未保存。"+ex.Message);
        return false;
      }
    }
    internal bool Next(bool skip=false){
      if(Closed||Busy||reloading||Paused||DemoMode||Finished)return false;
      LessonVerdict check=Check();
      if(!skip&&!check.Done){UpdateVerdict();return false;}
      string id=Lab.Step.Id;
      save.Mark(id,skip?"skip":"done");
      if(Lab.Index+1==course.Steps.Length){
        save.Finished=true;
      }else{
        Lab.Index++;epoch++;Lab.EnterStep();
        save.Starts[Lab.Step.Id]=Capture();
      }
      RenderCard();Keep();return true;
    }
    internal void BackTo(int index){
      if(Closed||Paused||Busy||index<0||index>=course.Steps.Length)return;
      if(!save.Starts.TryGetValue(course.Steps[index].Id,out var prior))return;
      restoreDemo=null;save.Invalidate(course,index);Paused=false;mask.Visibility=Visibility.Collapsed;
      Restore(prior);
      Notice("已返回「"+Lab.Step.Title+"」的检查点。");
      Keep();
    }
    internal void Retry(){
      if(DemoMode){ReturnDemo();return;}
      BackTo(Lab.Index);
    }
    internal void HintStep(){
      if(Closed||Finished||Paused)return;
      if(!DemoMode)save.Mark(Lab.Step.Id,"seen");
      hintText.Text=Lab.Step.Hint;hintText.Visibility=Visibility.Visible;
      UpdateVerdict();
    }
    internal async Task Demo(){
      if(Closed||Finished||Paused||DemoMode||Busy||Lab.Step.Demo==null)return;
      restoreDemo=Capture();
      save.Mark(Lab.Step.Id,"demo");
      var step=Lab.Step;
      try{
        Restore(restoreDemo,true);
        var actor=Lab;
        await actor.Work(ct=>step.Demo(actor,ct));
        if(actor!=Lab||Closed)return;
        UpdateVerdict();Keep();
      }catch(Exception ex){
        
        if(!Closed&&Lab!=null)Notice("演示未完成。"+ex.Message+" 可返回自己的练习继续。");
      }
    }
    internal void ReturnDemo(){
      if(Closed||!DemoMode||Busy||restoreDemo==null)return;
      Restore(restoreDemo);restoreDemo=null;Keep();
      Notice("已回到演示前的练习。可以自己操作或跳过这一步。");
    }
    internal LessonVerdict Check(){
      if(Busy)return LessonVerdict.Wait("正在检查本次练习，请等待完成…");
      try{return Lab.Step.Check(Lab);}
      catch(Exception ex){
        
        return LessonVerdict.Wait("暂时无法检查当前内容。"+ex.Message);
      }
    }
    bool checkPosted;
    void QueueCheck(){
      if(Closed||Paused||checkPosted||reloading)return;
      long ticket=epoch;
      checkPosted=true;
      host.Dispatcher.InvokeAsync(()=>{
        checkPosted=false;
        if(ticket!=epoch){QueueCheck();return;}
        if(!Closed&&!Paused&&Lab!=null)UpdateVerdict();
      },DispatcherPriority.ContextIdle);
    }
    internal void Pause(){
      if(Closed||Paused)return;
      Paused=true;Lab?.CancelWork();host.cancellation?.Cancel();
      ClearMarker();ShowPause();
    }
    internal void Continue(){
      if(Closed||!Paused)return;
      Paused=false;mask.Visibility=Visibility.Collapsed;
      if(body.Parent is Panel page)page.IsEnabled=true;
      RenderCard();QueueCheck();
      var resume=resumeFocus;resumeFocus=null;
      if(resume?.IsVisible==true&&resume.IsEnabled&&resume.Focusable&&layers.IsAncestorOf(resume))
        resume.Focus();
    }
    internal bool Leave(bool keep){
      if(Closed)return false;
      if(keep&&Busy){Notice("请等待后台检查停止后再保存。");return false;}
      if(keep&&!Keep())return false;
      Exiting=true;host.Close();return true;
    }
    public void Dispose(){
      if(Closed)return;
      Closed=true;epoch++;timer.Stop();
      layers.SizeChanged-=Resize;
      ClearMarker();
      try{Lab?.Dispose();}
      finally{
        if(workspaceSlot!=null)workspaceSlot.Child=null;
        lease?.Dispose();lease=null;
      }
    }
  }
}
