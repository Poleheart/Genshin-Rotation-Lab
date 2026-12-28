namespace Rotation;

partial class MainWin {
  // The tutorial owns the exercise process and the checkpoint/demonstration
  // transaction. Each topic owns only its controls, inputs and measured results.
  partial void RegisterTopicLessons(List<LessonCourse> items){
    items.Add(TopicRotation.Course());
    items.Add(TopicGap.Course());
    items.Add(TopicCurves.Course());
    items.Add(TopicDisplacement.Course());
    items.Add(TopicBlueprint.Course());
    items.Add(TopicAttachment.Course());
    items.Add(TopicBuff.Course());
    items.Add(TopicElements.Course());
    items.Add(TopicOptimize.Course());
    items.Add(TopicRelease.Course());
    items.Add(TopicInventory.Course());
    items.Add(TopicInteractive.Course(false));
    items.Add(TopicInteractive.Course(true));
  }
  sealed record TopicGoal(string Id,string Title,string Goal,string Hint,string Manual);
  static LessonCourse Topic(string id,string name,string detail,int minutes,
      Func<LessonLab,TopicDesk> create,TopicGoal[] tasks,string[] assets=null,string unavailable=null){
    foreach(var path in assets??[]){
      if(!File.Exists(Path.Combine(Root,"examples",path))){
        unavailable??="没有随包样例 "+path+"。请从完整安装目录进入。";break;
      }
    }
    static TopicDesk Get(LessonLab lab)=>lab.ViewState as TopicDesk;
    return new("topic."+id,"专题练习",name,detail,minutes,
      tasks.Select(g=>new LessonStep(g.Id,g.Title,g.Goal,g.Hint,g.Manual,
        lab=>Get(lab)?.Evaluate(g.Id)??LessonVerdict.Wait("正在准备练习。"),
        async(lab,cancel)=>{
          cancel.ThrowIfCancellationRequested();
          var page=Get(lab)??create(lab);
          if(Get(lab)==null)page.Mount();
          await page.Demonstrate(g.Id,cancel);cancel.ThrowIfCancellationRequested();
          page.Redraw();
        },Anchor:g.Id,Locate:lab=>Get(lab)?.Locate(g.Id))).ToArray(),
      lab=>create(lab).Mount(),lab=>create(lab).Begin(),
      lab=>Get(lab)?.Summary()??create(lab).Summary(),Disabled:unavailable);
  }

  abstract partial class TopicDesk(LessonLab lab){
    protected readonly LessonLab Lab=lab;
    protected Obj State=>Lab.Data;
    protected MainWin Host=>Lab.Host;
    readonly Border root=Block(null,Back,6);
    readonly TextBlock banner=Para("");
    readonly HashSet<string> targets=[];
    protected static Obj Sample(string path)=>J.Parse(File.ReadAllText(Path.Combine(Root,"examples",path+".json"))).AsObject();
    protected static Obj ActionRow(string key,int count=1,int zone=1,int who=0,string args="")=>
      new(){["key"]=key,["times"]=count,["zone"]=zone,["who"]=who,["params"]=args};
    protected int Int(string key,int min,int max,int initial)=>Math.Clamp(State[key].I(initial),min,max);
    protected bool Flag(string key)=>State[key].Yes();
    protected static LessonVerdict Need(bool yes,string pass,string tip)=>
      yes?LessonVerdict.Pass(pass):LessonVerdict.Wait(tip);
    protected static string HintFrame(int frame)=>$"F{frame}  ·  {frame/60d:0.###} 秒";
    protected void Tell(string text,bool issue=false){banner.Text=text;banner.Foreground=B(issue?Gold:Green);}
    protected virtual void Dispose(){}
    internal virtual Task Verify(CancellationToken cancel)=>Task.CompletedTask;
    internal abstract void Begin();
    internal abstract LessonVerdict Evaluate(string step);
    internal abstract Task Demonstrate(string step,CancellationToken cancel);
    internal abstract string Summary();
    protected abstract UIElement Draw();
    internal FrameworkElement Mount(){
      Lab.ViewState=this;Lab.CloseView=Dispose;Redraw();
      var shell=Docked(root,bottom:Block(banner,Bar,3));
      shell.Background=B(Back);return shell;
    }
    internal void Redraw(){
      if(!Lab.Active)return;
      double offset=(root.Child as ScrollViewer)?.VerticalOffset??0;
      foreach(var key in targets)Lab.Target<FrameworkElement>(key,null);
      targets.Clear();root.Child=null;
      root.Child=Draw();
      if(offset>0&&root.Child is ScrollViewer scroll)scroll.ScrollToVerticalOffset(offset);
    }
    internal virtual void Locate(string id){
      if(Lab.Find(id) is not {} control)return;
      control.BringIntoView();
      if(control.Focusable&&control.IsEnabled){control.Focus();return;}
      static FrameworkElement FirstFocusable(DependencyObject owner){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(owner);i++){
          var child=VisualTreeHelper.GetChild(owner,i);
          if(child is FrameworkElement { IsVisible:true, IsEnabled:true, Focusable:true } hit&&
              hit is ButtonBase or TextBox or ComboBox or NumericField or DataGrid or Slider)return hit;
          if(FirstFocusable(child) is {} inside)return inside;
        }
        return null;
      }
      FirstFocusable(control)?.Focus();
    }
    protected static TElement Accessible<TElement>(TElement element,string label) where TElement:FrameworkElement{
      System.Windows.Automation.AutomationProperties.SetName(element,label);
      return element;
    }
    protected static Border Heading(string title,string note=null)=>Block(
      Wrap(T(title,White,14,true),Para(note??"",Dim)),Bar,4);
    protected TElement Anchor<TElement>(string id,TElement element) where TElement:FrameworkElement{
      if(element!=null&&string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(element))&&
         Lab.Course.Steps.FirstOrDefault(s=>s.Anchor==id) is {} step)Accessible(element,step.Title);
      targets.Add(id);return Lab.Target(id,element);
    }
    protected Button Command(string id,string title,Action invoke,bool primary=false,string tip=null)=>
      Anchor(id,Accessible(Btn(title,()=>{if(Lab.Active&&!Lab.Working)invoke();},primary,tip),title));
    protected Button Job(string id,string title,Func<CancellationToken,Task> action,bool primary=true,string tip=null)=>
      Command(id,title,()=>_=Run(action),primary,tip);
    internal Task LastJob=Task.CompletedTask;
    Task Run(Func<CancellationToken,Task> action){
      LastJob=Lab.Work(async cancel=>{
        root.IsEnabled=false;Tell("正在用练习副本计算…");
        try{
          await action(cancel);cancel.ThrowIfCancellationRequested();
        }catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        catch(Exception e){
          Tell("本次练习未完成　"+e.Message,true);
          
        }finally{if(Lab.Active)root.IsEnabled=true;}
      });
      return LastJob;
    }
    protected NumericField Count(string key,string label,int min,int max,int fallback,Action changed=null,double width=90){
      var field=new NumericField(Int(key,min,max,fallback).ToString(),min,max,true,v=>{
        if(!Lab.Active)return;
        State[key]=int.Parse(v,CultureInfo.InvariantCulture);changed?.Invoke();Lab.Changed();
      },width);
      return Anchor(key,Accessible(field,label));
    }
    protected CheckBox Toggle(string key,string label,Action changed=null)=>Anchor(key,
      Accessible(Check(label,Flag(key),value=>{
        if(!Lab.Active)return;
        State[key]=value;changed?.Invoke();Lab.Changed();
      }),label));
    protected ComboBox Choice(string key,string label,string[] choices,int fallback=0,Action changed=null,double width=122)=>
      Anchor(key,Accessible(Pick(choices,Int(key,0,choices.Length-1,fallback),index=>{
        if(!Lab.Active)return;
        State[key]=index;changed?.Invoke();Lab.Changed();
      },width),label));
    // Only the selected sample's brief hit list is used. No user data or
    // personal settings are read to prepare a topic.
    protected static Hit[] Hits(J result,params string[] actors)=>
      result["hits"].AsArray().Select((r,i)=>new Hit(r[0].I(),r[1].I(),actors.ElementAtOrDefault(r[1].I())??"系统",
        r[2].Str(),r[3].Str(),r[4].Str(),r[5].Yes(),r[6].I(),r[7].D(),r.At(8).Str(),i)).ToArray();
    protected static Segment[] Segments(J result)=>result["bars"].AsArray().Select(r=>
      new Segment(r[0].I(),r[1].I(),r[2].I(),r[3].Str(),r[4].Str())).ToArray();
    protected static Obj Strip(J result)=>new(){
      ["end"]=result["frames"].AsArray().Count-1,["bars"]=result["bars"].Copy(),
      ["hits"]=new Arr(result["hits"].AsArray().Select(r=>(J)new Arr(r.AsArray().Take(8).Select(v=>v.Copy()).ToArray())).ToArray())
    };
    protected static Timeline Axis(J report,string actor,string color,Action<int> seek)=>Accessible(new Timeline{
        Names=[actor],Colors=[color],Total=report["end"].I(),Bars=Segments(report),Hits=Hits(report,actor),
        Height=136,Seek=seek,DisplayMode=0
      },actor+"的战斗时间轴");
    protected static void Require(bool valid,string msg){if(!valid)throw new InvalidDataException(msg);}
  }
}
