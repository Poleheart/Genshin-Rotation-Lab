namespace Rotation;

partial class MainWin {
 // A checkpoint stores observations, never a running engine or a path into the
 // player's custom library. Every trial is driven by the normal live endpoint.
 sealed class TopicInteractive(LessonLab lab,bool probes):TopicDesk(lab){
  const string Dual="交互排轴/01 双桩走位与定向",Miss="交互排轴/05 漏掉第 4 台",All="交互排轴/04 四台机关逐个击破";
  const string Intro="doc/交互排轴/1",Replay="doc/交互排轴/3",Mechanics="doc/交互排轴/4";
  internal static LessonCourse Course(bool scene)=>scene?
   Topic("probes","穆什特希尔与四台机关","对照漏击和逐台破盾，找到最后一台并修正两次战技。",6,l=>new TopicInteractive(l,true),[
    new("spawn","等到镇压力场","推进到第 1500 帧，找到本体和四台机关。","注意本体占用 1 号槽。四台机关从槽 2 开始。",Mechanics),
    new("miss","找出漏掉的一台","运行漏击样例。核对第 2419 帧仍有护盾的机关，在图上选中它。","左侧机关的护盾仍有 6 单位。可以点击下方的机关按钮。",Mechanics),
    new("fix","补上转向和两次战技","保留前三台的动作。把第 2309 帧转向对准漏掉的机关，补上迪奥娜和丽莎的元素战技。","选择机关 4 后点「补入两次战技」。核对本体在第 2419 帧的状态。",Mechanics),
    new("compare","检查同一击打到哪里","重放修正前后两段，比较第 2780 帧霜袭对本体生命与护盾的影响。","看盾量和本体伤害两列。仅看总伤害无法区分两条路径。",Mechanics)
   ],[Miss+".json",All+".json"]):
   Topic("steer","双桩走位与定向","走到左侧，选中右桩释放霜袭，再只改第 31 帧的方向。",4,l=>new TopicInteractive(l,false),[
    new("walk","走到横坐标 −2","选择向左，按 4 米每秒走 30 帧，确认落点。","60 帧是 1 秒。输入 30 帧后点「执行行走」。",Intro),
    new("aim","转身对准右桩","点图上的右桩或下方的 2 号按钮，检查预览线。","确认横坐标 −2 后选右桩。此时还没有伤害。",Intro),
    new("cast","在第 31 帧施放霜袭","点「施放战技」，推进到下次命中。","确认上一步选中 2 号。第 31 帧起手和第 59 帧命中分开显示。",Intro),
    new("redirect","只替换转向","点左桩，保留移动与施法，重录方向。","选中 1 号后点「仅重录方向」。比较两条命中记录。",Replay)
   ],[Dual+".json"]);
  int Selected=>Int("picked",0,probes?4:2,0);
  int Frames=>Int("frames",1,60,20);
  int Way=>Int("way",0,1,0);
  Obj Draft(){
   var p=Sample(probes?Miss:Dual);
   if(!probes){
    var walking=p["interactive"]["moves"][0];
    walking["duration"]=Frames;walking["x"]=Way==0?1:-1;
    p["interactive"]["aims"][0]["target"]=Math.Max(1,Selected);
   }
   return p;
  }
  Obj Fix(){
   var p=Draft();var src=Sample(All);
   var rotate=src["interactive"]["aims"].AsArray().Single(a=>a["at"].I()==2309).Copy();
   rotate["target"]=Selected+1;
   static void Insert(Arr list,J item){
    int k=0;while(k<list.Count&&list[k]["at"].I()<item["at"].I())k++;
    list.Insert(k,item.Copy());
   }
   Insert(p["interactive"]["aims"].AsArray(),rotate);
   foreach(var a in src["steps"].AsArray().Where(a=>a["at"].I() is 2310 or 2385))Insert(p["steps"].AsArray(),a);
   return p;
  }
  internal override void Begin(){
   State["picked"]=0;
   Lab.SetPlan(Sample(probes?Miss:Dual));
  }
  bool Walked=>Way==1&&Frames==30&&State["walk"] is J w&&At(w,30)&&Math.Abs(w["x"].D()+2)<1e-6;
  static bool At(J snap,int frame)=>snap?["frame"].I()==frame;
  bool Struck(string key,int which)=>State[key] is J t&&At(t,59)&&t["who"].I()==which&&t["amount"].D()>0&&t["cast"].I()==31;
  static bool Waiting(J observation,int count)=>observation?["objects"] is Arr a&&a.Count==4&&a.Count(u=>u["shield"].D()>0)==count;
  bool Missing=>Waiting(State["miss"],1)&&State["miss"]["objects"][3]["shield"].D()==6&&Selected==4;
  bool Fixed=>Missing&&At(State["fix"],2419)&&Waiting(State["fix"],0)&&State["fix"]["state"].Str()=="瘫痪";
  bool Compared=>Fixed&&State["before"] is J b&&At(b,2780)&&b["shield"].D()==16&&b["who"].I()==1&&b["amount"].D()==0
     &&State["after"] is J a&&At(a,2780)&&a["shield"].D()==0&&a["amount"].D()>0&&a["who"].I()==1;
  internal override LessonVerdict Evaluate(string id)=>id switch{
   "walk"=>Need(Walked,"第 30 帧到达横坐标 −2。","向左行走 30 帧，再执行行走。"),
   "aim"=>Need(Walked&&Selected==2,"已锁定 2 号木桩。","先到达横坐标 −2，再点右侧的 2 号。"),
   "cast"=>Need(Walked&&Struck("cast",2),"第 59 帧命中右桩。","对准 2 号，点施放战技。"),
   "redirect"=>Need(Walked&&Selected==1&&Struck("cast",2)&&Struck("redirect",1),"两次都在第 59 帧命中，受击对象从 2 变为 1。","保留右桩的命中记录，选左桩，仅重录方向。"),
   "spawn"=>Need(At(State["spawn"],1500)&&Waiting(State["spawn"],4),"四台机关已出现。","推进到镇压力场。"),
   "miss"=>Need(Missing,"机关 4 还有 6 单位盾。","运行漏击样例，选中唯一剩下盾量的机关。"),
   "fix"=>Need(Fixed,"最后一台在第 2419 帧被击破。","向左转到机关 4，补入两次战技并重算。"),
   "compare"=>Need(Compared,"同一击在漏击时只削盾，修正后打到本体。","补齐四台后，对照第 2780 帧霜袭的落点。"),
   _=>throw new ArgumentOutOfRangeException(nameof(id))
  };
  internal override string Summary()=>probes?Compared?"击破最后一台后，霜袭对本体造成 "+State["after"]["amount"].D().ToString("N1")+" 点伤害。":"分别查看生命与盾量。"
     :Struck("redirect",1)?"只改转向即可改变受击对象，命中仍发生在第 59 帧。":"检查起手帧和接触帧。";
  static async Task<Obj> RunTo(J p,int frame,CancellationToken ct){
   ct.ThrowIfCancellationRequested();
   using var engine=new InteractiveEngine();
   await engine.Open(p).WaitAsync(ct);
   ct.ThrowIfCancellationRequested();
   await engine.SeekTo(frame).WaitAsync(ct);
   ct.ThrowIfCancellationRequested();
   var head=engine.Head;
   var pose=head["bodies"].AsArray().First(x=>x["kind"].Str()=="player")["steps"][0];
   var enemies=head["row"][7].AsArray();
   var hit=engine.Hits.LastOrDefault(h=>h[0].I()==frame);
   var objects=new Arr();
   foreach(var row in enemies.Where(t=>t.At(9)!=null).Skip(1))
    objects.Add(new Obj{["x"]=row[13].D(),["y"]=row[14].D(),["shield"]=row[3].D(),["active"]=row[11].Yes()});
   if(objects.Count==0&&p["interactive"]["placement"] is Arr a)
    foreach(var item in a)objects.Add(item.Copy());
   return new Obj{
    ["frame"]=engine.Frame,["x"]=pose["x"].D(),["y"]=pose["y"].D(),["dx"]=pose["dx"].D(),["dy"]=pose["dy"].D(),
    ["cast"]=engine.Executed.GetValueOrDefault("cast"),["who"]=hit?[5].I()??0,["amount"]=hit?[6].D()??0,
    ["shield"]=enemies[0].At(3).D(),["state"]=enemies[0].At(4).Str(),["objects"]=objects
   };
  }
  void ClearFrom(params string[] keys){foreach(var k in keys)State.Remove(k);}
  void Select(int index){
   if(Lab.Working||!Lab.Active)return;
   if(Selected!=index){
    if(probes)ClearFrom("fix","before","after");
    else ClearFrom("redirect");
    State["picked"]=index;
   }
   Redraw();Lab.Changed();
  }
  async Task RunSample(string id,CancellationToken ct){
   if(!probes&&id!="walk"&&(!Walked||Selected==0)){
    Tell(!Walked?"先向左走 30 帧。":"请先选一根木桩。",true);return;
   }
   if(probes&&id is "fix" or "compare"&&(State["miss"]==null||Selected==0)){
    Tell("先运行漏击，再选中要补的机关。",true);return;
   }
   var draft=id is "fix" or "compare"?Fix():Draft();
   if(id=="redirect"&&!Struck("cast",2)){Tell("先对准右桩施放霜袭。",true);return;}
   if(id=="compare"&&!Fixed){Tell("先补齐机关，并核对瘫痪帧。",true);return;}
   int frame=id switch{"spawn"=>1500,"miss" or "fix"=>2419,"compare"=>2780,"walk"=>Frames,_=>59};
   if(id=="walk"){
    draft["steps"]=new Arr();draft["interactive"]["aims"]=new Arr();
   }
   Obj before=id=="compare"?await RunTo(Draft(),frame,ct):null;
   var observation=await RunTo(draft,frame,ct);
   ct.ThrowIfCancellationRequested();
   switch(id){
    case "walk":ClearFrom("cast","redirect","picked");break;
    case "cast":ClearFrom("redirect");break;
    case "spawn":ClearFrom("miss","fix","before","after","picked");break;
    case "miss":ClearFrom("fix","before","after","picked");break;
    case "fix":ClearFrom("before","after");break;
   }
   if(before!=null)State["before"]=before;
   State[id=="compare"?"after":id]=observation;
   Lab.SetPlan(draft);Redraw();Lab.Changed();
  }
  internal override async Task Demonstrate(string step,CancellationToken ct){
   if(!probes){
    if(step=="walk"||!Walked){
     State["frames"]=30;State["way"]=1;await RunSample("walk",ct);
    }
    if(step=="walk")return;
    State["picked"]=2;
    if(step=="aim")return;
    if(step=="cast"||!Struck("cast",2))await RunSample("cast",ct);
    if(step=="redirect"){State["picked"]=1;await RunSample(step,ct);}
    return;
   }
   if(step=="spawn"||State["spawn"]==null)await RunSample("spawn",ct);
   if(step=="spawn")return;
   if(step=="miss"||!Missing)await RunSample("miss",ct);
   State["picked"]=4;
   if(step=="miss")return;
   if(step=="fix"||!Fixed)await RunSample("fix",ct);
   if(step=="compare")await RunSample(step,ct);
  }
  internal override async Task Verify(CancellationToken ct){
   if(probes){
    State["picked"]=1;await RunSample("fix",ct);
    Require(!Fixed&&!Compared,"误选已击破的机关不应记录瘫痪。");
   }else{
    State["way"]=0;await RunSample("walk",ct);
    Require(!Walked&&!Struck("cast",2),"右移不应产生左移的证明。");
   }
  }
  protected override UIElement Draw(){
   var sample=probes?(State["fix"]??State["miss"]??State["spawn"]):(State["redirect"]??State["cast"]??State["walk"]);
   var controls=Col();
   void Row(params UIElement[] items)=>controls.Children.Add(Wrap(items));
   Button RunStep(string key,string text)=>Job(key,text,ct=>RunSample(key,ct),Lab.Step.Id==key);
   if(probes){
    controls.Children.Add(Heading("穆什特希尔","按实际命中结算  ·  训练布置"));
    Row(RunStep("spawn","推进到镇压力场"),RunStep("miss","运行漏击样例"));
   }else{
    controls.Children.Add(Heading("凯亚  ·  元素战技","第 31 帧施放霜袭"));
    void Changed(){
     bool wasVisible=State["walk"]!=null||Selected>0;
     ClearFrom("walk","cast","redirect","picked");
     if(wasVisible)Host.Dispatcher.InvokeAsync(()=>{if(Lab.Active&&Lab.ViewState==this)Redraw();},DispatcherPriority.Background);
     Tell("走位已更改，请重新执行行走。",true);
    }
    Row(Choice("way","行走方向",["向右","向左"],0,Changed,88),Count("frames","行走帧数",1,60,20,Changed,84),
     T("帧",Dim),RunStep("walk","执行行走"));
   }
   var board=new LessonField(probes,sample,Selected,Select){Height=probes?236:206,Margin=M(3,6)};
   controls.Children.Add(Accessible(board,"点击选择目标，亦可使用下方按钮。"));
   var choices=Wrap();
   for(int i=1;i<=(probes?4:2);i++){
    int pick=i;
    string title=probes?"机关 "+i:i==1?"左桩  1":"右桩  2";
    if(probes&&sample?["objects"].At(i-1) is J u)title+=u["active"].Yes()?"   盾 "+u["shield"]:"   已击破";
    choices.Children.Add(Command("pick."+i,(Selected==i?"✓  ":"")+title,()=>Select(pick),Selected==i));
   }
   controls.Children.Add(Anchor(probes?"choices":"aim",choices));
   if(probes){
    Row(RunStep("fix","补入两次战技"),RunStep("compare","对照 F2780"));
    if(State["miss"] is J a)Row(T("原轴   F2419",Dim),T(a["state"].Str(),Gold),T("剩余护盾  "+a["objects"].AsArray().Sum(o=>o["shield"].D())));
    if(State["fix"] is J b)Row(T("修正   F2419",Dim),T(b["state"].Str(),Green),T("剩余护盾  "+b["objects"].AsArray().Sum(o=>o["shield"].D())));
    foreach(string tag in new[]{"before","after"}){
     if(State[tag] is not J s)continue;
     Row(T((tag=="before"?"原轴":"修正")+"   F2780",Dim),T("本体护盾  "+s["shield"],Blue),
       T("霜袭伤害  "+s["amount"].D().ToString("N1"),s["amount"].D()>0?Green:White));
    }
   }else{
    Row(RunStep("cast","施放战技"),RunStep("redirect","仅重录方向"));
    foreach(string tag in new[]{"cast","redirect"}){
     if(State[tag] is not J s)continue;
     Row(T(tag=="cast"?"原轴":"重录",Dim),T($"F{s["cast"]}  起手    →    F{s["frame"]}  命中 {s["who"]} 号",White),
       T("伤害  "+s["amount"].D().ToString("N1"),Green));
    }
   }
   var mark=Evaluate(Lab.Step.Id);
   Tell(mark.Message,!mark.Done);
   return Scroll(controls);
  }

  sealed class LessonField(bool probes,J sample,int selected,Action<int> choose):TapeCanvas(null) {
   readonly Dictionary<int,Point> spots=[];
   protected override void OnMouseDown(MouseButtonEventArgs e){
    if(e.ChangedButton!=MouseButton.Left)return;
    var p=e.GetPosition(this);
    foreach(var item in spots){
     if((item.Value-p).Length>23)continue;
     e.Handled=true;choose(item.Key);return;
    }
   }
   protected override void OnRender(DrawingContext ctx){
    double w=ActualWidth,h=ActualHeight;
    spots.Clear();
    ctx.DrawRectangle(B("#161D25"),null,new Rect(0,0,w,h));
    if(w<60||h<80)return;
    double scale=probes?Math.Min(w/12,(h-40)/10):Math.Min(w/13,(h-54)/7);
    Point Screen(double x,double y)=>new(w/2+x*scale,h/2+((probes?0:2)-y)*scale);
    Point centre=Screen(0,0);
    var grid=PenFor("#34414F",1,100);
    for(int a=-20;a<=20;a++){
     Point v=Screen(2*a,2*a);
     ctx.DrawLine(grid,new(v.X,0),new(v.X,h));ctx.DrawLine(grid,new(0,v.Y),new(w,v.Y));
    }
    if(probes&&sample==null){
     Ink(ctx,"推进到第 1500 帧查看场上机关",w/2,h/2,White,13,true,true,w-14);return;
    }
    double x=sample?["x"].D()??0,y=sample?["y"].D()??0;
    Point player=Screen(x,y);
    for(int k=1;k<=(probes?4:2);k++){
     var o=sample?["objects"].At(k-1);
     spots[k]=o==null?Screen(k==1?-4:4,4):Screen(o["x"].D(),o["y"].D());
    }
    ctx.DrawLine(PenFor(Green,2),centre,player);
    if(spots.TryGetValue(selected,out var aim))ctx.DrawLine(PenFor(Blue,1.8,255,true),player,aim);
    if(sample!=null){
     var d=new Vector(sample["dx"].D(),-sample["dy"].D());
     var n=new Vector(-d.Y,d.X);
     if(d.Length>.5)PathLine(ctx,[player+d*23,player+d*9-n*6,player+d*9+n*6],null,B(Green));
    }
    ctx.DrawEllipse(B(Green),PenFor("#D8F4EF",1),player,7,7);
    foreach(var item in spots){
     int k=item.Key;var pos=item.Value;
     bool gone=probes&&sample?["objects"].At(k-1)?["active"].Yes()!=true;
     string color=gone?Dim:selected==k?Blue:"#F2AB80";
     if(k==selected)ctx.DrawEllipse(null,PenFor(Blue,1.5),pos,20,20);
     ctx.DrawEllipse(Tint(color,gone?24:65),PenFor(color,1.3),pos,14,14);
     Ink(ctx,k.ToString(),pos.X,pos.Y,color,12,true,true);
    }
    Ink(ctx,"F"+(sample?["frame"].I()??0),12,16,White,12,true);
    Ink(ctx,probes?"机关编号 1–4   ·   本体在图外上方":$"角色坐标    {x:0.##}，{y:0.##} 米",12,h-14,Dim,11,false,false,w-24);
   }
  }
 }
}
