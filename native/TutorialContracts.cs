namespace Rotation;

// Course definitions are compiled into the application. A progress file
// contains only values and stable identifiers, never delegates or file paths.
partial class MainWin {
  internal readonly record struct LessonVerdict(bool Done,string Message){
    internal static LessonVerdict Pass(string message)=>new(true,message);
    internal static LessonVerdict Wait(string message)=>new(false,message);
  }

  internal sealed record LessonStep(
    string Id,string Title,string Goal,string Hint,string Manual,
    Func<LessonLab,LessonVerdict> Check,
    Func<LessonLab,CancellationToken,Task> Demo=null,
    string Anchor=null,
    Action<LessonLab> Locate=null,
    Action<LessonLab> Enter=null);

  internal sealed record LessonCourse(
    string Id,string Route,string Title,string Summary,int Minutes,LessonStep[] Steps,
    Func<LessonLab,FrameworkElement> Build,
    Action<LessonLab> Start=null,
    Func<LessonLab,string> Finish=null,
    int Version=1,string Previous=null,string Disabled=null,
    Func<LessonLab,CancellationToken,Task> Verify=null);

  // A new lab is constructed for each restore, step retry, or demonstration.
  // Only Data and Plan are saved. All visual references and subscriptions
  // belong to this lab and are invalidated when it is disposed.
  internal sealed class LessonLab:IDisposable {
    internal MainWin Host {get;}
    internal LessonCourse Course {get;}
    internal Obj Data {get;}
    internal Obj Previous {get;}
    internal int Index {get;set;}
    internal LessonStep Step=>Course.Steps[Index];
    internal J Plan=>Host.plan;
    internal J Result=>Host.result;
    internal int Frame=>Host.current;
    internal J Catalog=>Host.db;
    internal bool IsDemo {get;set;}
    internal bool Active=>!closed;
    internal bool Working {get;private set;}
    internal long PlanRevision {get;private set;}
    internal void PlanEdited(){if(!closed){PlanRevision++;Changed();}}
    internal CancellationToken Token {get;}
    internal object ViewState {get;set;}
    internal FrameworkElement Workspace {get;set;}
    internal Action SaveView {get;set;}
    internal Action RunAction {get;set;}
    internal Action CloseView {get;set;}
    internal Action Notify {get;set;}
    internal Action<string> Feedback {get;set;}
    internal Func<string,FrameworkElement> ResolveAnchor {get;set;}
    internal event Action Entered;
    internal void EnterStep(){Step.Enter?.Invoke(this);Entered?.Invoke();}
    internal readonly Dictionary<string,FrameworkElement> Anchors=new(StringComparer.Ordinal);
    readonly Dictionary<string,Func<(FrameworkElement Element,Rect? Bounds)>> tracked=new(StringComparer.Ordinal);
    readonly Dictionary<string,Action> reveal=new(StringComparer.Ordinal);
    readonly CancellationTokenSource life=new();
    CancellationTokenSource command;
    bool closed;
    internal LessonLab(MainWin host,LessonCourse course,Obj data=null,Obj previous=null,int index=0){
      Host=host;Course=course;Data=data??new Obj();Previous=previous;Index=index;Token=life.Token;
    }
    internal T Target<T>(string id,T element) where T:FrameworkElement{
      if(element==null)Anchors.Remove(id);
      else Anchors[id]=element;
      return element;
    }
    // Bounds are in the local coordinate system of the returned element.
    // Return null for the entire control and Rect.Empty for an offscreen item.
    internal void Track(string id,Func<(FrameworkElement Element,Rect? Bounds)> find,Action show=null){
      tracked[id]=find;
      if(show!=null)reveal[id]=show;else reveal.Remove(id);
    }
    internal void TrackNode(string id,Func<BlueprintPane> pane,Func<string> node,string port=null,bool input=true){
      Track(id,()=>pane()?.LessonLocation(node(),port,input)??(null,null),()=>{
        var current=pane();
        if(current!=null&&node() is string key)current.LessonReveal(key);
      });
    }
    internal bool CanReveal(string id)=>!string.IsNullOrEmpty(id)&&reveal.ContainsKey(id);
    internal bool Reveal(string id){
      if(!reveal.TryGetValue(id,out var show))return false;
      show();return true;
    }
    internal (FrameworkElement Element,Rect? Bounds) Location(string id){
      if(string.IsNullOrEmpty(id))return (null,null);
      var fixedTarget=Anchors.GetValueOrDefault(id);
      if(tracked.TryGetValue(id,out var get))return get();
      return (fixedTarget??ResolveAnchor?.Invoke(id),null);
    }
    internal FrameworkElement Find(string id)=>Location(id).Element;
    internal void Changed(){if(!closed)Notify?.Invoke();}
    internal void Tell(string message){if(!closed)Feedback?.Invoke(message);}
    internal void SetPlan(J value){
      Token.ThrowIfCancellationRequested();
      if(Host.busy)throw new InvalidOperationException("请等待当前模拟完成或停止后再更换练习轴。");
      Host.plan=value.Copy();Host.zone=1;Host.Mark();Host.Reload();
    }
    // Runs one independent engine request, without changing the main result
    // shown in the workspace. Use the returned sample to check real behavior.
    internal async Task<J> SimulateAsync(J value,CancellationToken token=default,Obj options=null){
      using var cancel=CancellationTokenSource.CreateLinkedTokenSource(Token,token);
      cancel.Token.ThrowIfCancellationRequested();
      try{
        var data=await Bridge("run",value.Copy(),options?.Copy().AsObject()??new Obj(),cancel.Token);
        cancel.Token.ThrowIfCancellationRequested();return data;
      }catch(Exception)when(cancel.IsCancellationRequested){
        // Cancellation may close the bridge pipe before the payload is sent.
        throw new OperationCanceledException(cancel.Token);
      }
    }
    internal void CancelWork()=>command?.Cancel();
    internal async Task Work(Func<CancellationToken,Task> action){
      if(closed||Working)return;
      using var run=CancellationTokenSource.CreateLinkedTokenSource(Token);
      command=run;Working=true;Changed();
      try{await action(run.Token);}
      catch(OperationCanceledException) when(run.IsCancellationRequested){}
      catch(Exception error){Tell("练习未完成　"+error.Message);}
      finally{command=null;Working=false;Changed();}
    }
    public void Dispose(){
      if(closed)return;
      closed=true;Notify=null;Feedback=null;life.Cancel();
      try{CloseView?.Invoke();}finally{life.Dispose();Anchors.Clear();tracked.Clear();reveal.Clear();Entered=null;}
    }
  }

  partial void RegisterFirstLesson(List<LessonCourse> items);
  partial void RegisterActorLessons(List<LessonCourse> items);
  partial void RegisterTopicLessons(List<LessonCourse> items);
  internal List<LessonCourse> LessonCatalog(){
    var items=new List<LessonCourse>();
    RegisterFirstLesson(items);RegisterActorLessons(items);RegisterTopicLessons(items);
    var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static bool Valid(string id)=>Regex.IsMatch(id??"",@"\A[A-Za-z][A-Za-z0-9_.-]{0,63}\z");
    foreach(var lesson in items){
      if(!Valid(lesson.Id)||lesson.Id!=lesson.Id.ToLowerInvariant()||!ids.Add(lesson.Id)||lesson.Version<1||lesson.Minutes<1||
        string.IsNullOrWhiteSpace(lesson.Title)||string.IsNullOrWhiteSpace(lesson.Route)||
        string.IsNullOrWhiteSpace(lesson.Summary)||lesson.Previous!=null&&!Valid(lesson.Previous))
        throw new InvalidDataException("课程编号或描述无效。"+lesson.Id);
      if(!string.IsNullOrWhiteSpace(lesson.Disabled))continue;
      var steps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      if(lesson.Build==null||lesson.Steps==null||lesson.Steps.Length==0||
        lesson.Steps.Any(s=>s==null||!Valid(s.Id)||!steps.Add(s.Id)||s.Check==null||
          string.IsNullOrWhiteSpace(s.Title)||string.IsNullOrWhiteSpace(s.Goal)||string.IsNullOrWhiteSpace(s.Hint)))
        throw new InvalidDataException("课程步骤缺少操作、目标或判定。"+lesson.Id);
    }
    return items;
  }
}
