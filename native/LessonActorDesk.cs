namespace Rotation;
using Lab=MainWin.LessonLab;
using Verdict=MainWin.LessonVerdict;

// Each instance belongs to exactly one LessonLab, including demonstrations.
// Only the serializable character, teaching choices and compact observations
// enter progress. The library and any in-flight request stay local.
sealed partial class FrostDesk {
  readonly Lab lab;
  readonly string folder=FrostDelivery.Temporary();
  ActorLibrary library;
  internal readonly Grid Root=new(){Background=B(Back)};
  readonly TextBlock notice=Para("",Dim);
  readonly Dictionary<string,FrameworkElement> controls=new(StringComparer.Ordinal);
  readonly Task prepared;
  FrostDelivery delivery;
  bool busy;
  int version;
  internal Task Ready=>prepared;
  internal Task LastAction {get;private set;}=Task.CompletedTask;
  internal IReadOnlyDictionary<string,FrameworkElement> Controls=>controls;
  internal FrostCard Card=>FrostCard.Get(lab.Step.Id);
  string Id=>lab.Step.Id;
  Obj Data=>lab.Data;
  Obj State=>Data["stage"].AsObject();
  Obj Values=>State["values"].AsObject();
  J Package=>Data["package"];
  J Hero=>Package?["actor"];
  J Queue=>Data["member"];
  Arr Axis=>State["axis"].AsArray();
  Arr Second=>State["second"].AsArray();
  string Page=>State["page"].Str();
  string Selected=>State["slot"].Str();
  string TextOf(string key,string fallback="")=>Values[key]?.Str()??fallback;
  int N(string key,int fallback=0)=>Values[key]?.I(fallback)??fallback;
  double D(string key,double fallback=0)=>Values[key]?.D(fallback)??fallback;
  internal static FrostDesk From(Lab lab)=>lab.ViewState as FrostDesk??throw new InvalidOperationException("请打开角色练习区。");

  internal static void Start(Lab lab){
    lab.Data["hasAxis"]=false;
    if(lab.Previous?["package"] is {} snapshot){
      lab.Data["package"]=snapshot.Copy();
      lab.Data["inherited"]=true;
    }
  }
  internal static string Finish(Lab lab)=>lab.Course.Id switch{
    "actor.simple"=>"你已完成第一版角色。中等课可沿用同一个角色编号和战技，也可以从参考起点独立开始。",
    "actor.medium"=>"你的计数与强化重击已经过多目标和切人验证。困难课可在副本上续做结界。",
    _=>"你的角色已通过空库验证。结课记录和可编辑角色可在最后一步自主另存，练习不会自动发布到个人库。"
  };
  internal static Verdict Check(Lab lab,FrostCard card){
    if(lab.ViewState is not FrostDesk view||view.busy||lab.Working)return Verdict.Wait("正在准备或试排，请稍候。");
    if(lab.Data["stage"] is not Obj state||state["step"].Str()!=card.Id)return Verdict.Wait("请打开本节练习。");
    if(state["pending"].Str()!="")return Verdict.Wait("参数已更改。先将本行参数应用到源图。");
    if(state["draft"]!=null||view.graphDirty)return Verdict.Wait("源图有未挂载的改动。请确认挂载或放弃改动。");
    var proof=state["proof"];
    if(proof==null)return Verdict.Wait(view.Package==null?"先创建练习角色。":"完成制作后运行本节验收。");
    if(!proof["Passed"].Yes())return Verdict.Wait(proof["Message"].Str());
    if(state["stamp"].I(-1)!=state["revision"].I())return Verdict.Wait("内容已改变，请重新验证。");
    if(card.Id=="S5"&&!state["picked"].Yes())return Verdict.Wait("在逐击表选择一次真正造成伤害的命中。");
    if(card.Id=="S6"&&!state["restored"].Yes())return Verdict.Wait("已命中 F27。请还原初版并复放。");
    if(card.NeedsFault&&!state["faultFixed"].Yes())return Verdict.Wait("主图验证通过。请进入排错练习，查找首差并完成修复。");
    if(card.Id=="M6"&&!state["chart"].Yes())return Verdict.Wait("将修复后的资源逐帧表加入曲线。");
    return Verdict.Pass(proof["Message"].Str());
  }

  internal FrostDesk(Lab context){
    lab=context;lab.ViewState=this;
    library=new ActorLibrary(Path.Combine(folder,"characters"));
    lab.SaveView=Snapshot;
    lab.Entered+=Entering;
    lab.CloseView=()=>{lab.Entered-=Entering;LeaveEditor(false);Root.PreviewKeyDown-=Keys;};
    Root.PreviewKeyDown+=Keys;
    SetStage();
    prepared=Prepare();
  }
  async Task Prepare(){
    if(Package==null&&Id[0]!='S'){
      busy=true;
      Root.Children.Add(T("正在准备上一难度的练习副本…",Dim));
      try{
        var model=Id[0]=='M'?await FrostGraphs.Simple():await FrostGraphs.Medium();
        if(!lab.Active)return;
        Data["package"]=model;State["baseline"]=model.Copy();
      }catch(Exception error){
        if(lab.Active)Message("准备练习失败　"+error.Message,Gold);
      }finally{busy=false;}
    }
    if(!lab.Active)return;
    if(State["proof"]?["Passed"].Yes()==true&&State["proof"]["Basis"].Str()!=Basis()){
      Invalidate();Message("练习对象或排轴与上次验收不同，请重新试排。",Gold);
    }
    Render();lab.Changed();
  }
  void SetStage(){
    if(Data["stage"]?["step"].Str()==Id)return;
    Data["stage"]=new Obj{["step"]=Id,["slot"]=Card.Slot,["page"]="craft",
      ["values"]=new Obj(),["axis"]=new Arr(),["second"]=new Arr(),["revision"]=0};
    if(Package!=null)State["baseline"]=Package.Copy();
    if(Id=="S6"&&Package!=null){
      State["original"]=Package.Copy();State["oldMember"]=Queue?.Copy();
      State["axis"]=Data["previousAxis"]?.Copy()??new Arr(FrostTrials.Step("skill"));
    }
    if(Id=="M3"&&Package!=null)State["counter"]=Package["sources"]?["charge"]?.Copy();
    notice.Text="";delivery=null;
  }
  void Entering(){
    if(!lab.Active)return;
    if(Data["stage"]?["step"].Str()!=Id){
      version++;
      LeaveEditor(false);SetStage();
      if(!busy)Render();
    }
  }
  void Snapshot(){
    if(!lab.Active)return;
    SaveEditor();
  }
  string Basis()=>ReleaseCodec.Digest(new Obj{
    ["step"]=Id,["actor"]=Package==null?"":ReleaseCodec.Digest(Package),
    ["member"]=Id is "S5" or "S6"&&Queue!=null?ReleaseCodec.Digest(Queue):"",
    ["axis"]=Axis.Copy(),["second"]=Second.Copy(),["cause"]=TextOf("cause")
  });
  void Invalidate(){
    Data["hasAxis"]=false;
    version++;
    State["revision"]=State["revision"].I()+1;
    State.Remove("proof");State.Remove("stamp");State.Remove("picked");
    State.Remove("fault");State.Remove("variant");State.Remove("damaged");State.Remove("faultFixed");State.Remove("found");State.Remove("chart");
    State.Remove("restored");State.Remove("late");
    delivery=null;
  }
  void Field(string key,J value,string operation){
    if(J.DeepEquals(Values[key],value))return;
    Values[key]=value;
    if(operation!=""){
      Invalidate();
      if(operation!="axis")State["pending"]=string.Join(",",State["pending"].Str().Split(',',StringSplitOptions.RemoveEmptyEntries).Append(operation).Distinct());
    }
    lab.Changed();
  }
  void Message(string text,string color=Dim){
    notice.Text=text;
    notice.Foreground=B(color);
    if(lab.Active)lab.Tell(text);
  }
  void Show(string page,string slot=null){
    if(busy)return;
    if(!LeaveEditor(true))return;
    if(slot!=null)State["slot"]=slot;
    State["page"]=page;Render();lab.Changed();
  }
  internal void Locate(){
    if(busy)return;
    if(State["draft"]!=null||graphDirty)Show("graph",State["draftSlot"].Str()==""?Selected:State["draftSlot"].Str());
    else if(Id=="S5"&&State["proof"]?["Passed"].Yes()==true&&!State["picked"].Yes())Show("result");
    else if(Id=="M6"&&State["faultFixed"].Yes())Show("result");
    else if(Card.NeedsFault&&State["proof"]?["Passed"].Yes()==true)Show("fault");
    else Show("craft");
    lab.Find(Id)?.BringIntoView();
  }
  internal bool Shortcut(Key key,ModifierKeys keys){
    if(busy)return false;
    if(key==Key.J&&keys==ModifierKeys.Shift&&Page=="fault"){JumpFailure();return true;}
    if(key==Key.F5&&keys==ModifierKeys.None&&Page!="graph"){Request("run");return true;}
    return false;
  }
  void Keys(object sender,KeyEventArgs e){
    if(e.Handled||busy)return;
    if(Shortcut(e.Key,Keyboard.Modifiers))e.Handled=true;
    else if(Page=="graph"&&editor!=null)editor.HandleKey(e);
  }
  void Request(string command){
    if(busy||!lab.Active||lab.Working)return;
    LastAction=lab.Work(async ct=>{
      await prepared;
      if(!lab.Active)return;
      await Execute(command,ct);
    });
  }
  async Task Execute(string cmd,CancellationToken ct){
    if(busy||!lab.Active)return;
    busy=true;
    Root.IsEnabled=false;
    var stage=State;
    try{
      ct.ThrowIfCancellationRequested();
      if(cmd=="run"){
        if(!LeaveEditor(true))return;
        if(State["pending"].Str()!="")throw new InvalidDataException("先应用改变过的参数，再试排。");
        if(State["draft"]!=null)throw new InvalidDataException("请先确认挂载源图或放弃改动。");
        await Validate(ct);
      }else if(cmd is "fault" or "variant")await Reproduce(ct,cmd=="variant");
      else if(cmd=="correct"||cmd=="wrong")await ResolveFault(cmd=="correct",ct);
      else if(cmd=="restore")await Restore(ct);
      else if(cmd=="mount")await ConfirmEditor(ct);
      else if(cmd=="archive")await Archive(ct);
      else{
        if(!LeaveEditor(true))return;
        if(cmd!="discard"&&State["draft"]!=null)throw new InvalidDataException("还有未挂载的源图。请先确认挂载或放弃改动。");
        await Modify(cmd,ct);
      }
    }catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    catch(Exception e){
      if(!lab.Active)return;
      Message("需要调整　"+e.Message,Gold);
      if(lab.IsDemo)throw;
    }finally{
      busy=false;
      if(lab.Active&&ReferenceEquals(stage,State)){
        Root.IsEnabled=true;
        if(editor==null)Render();
        lab.Changed();
      }
    }
  }
}
