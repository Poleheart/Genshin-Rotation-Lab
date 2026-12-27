namespace Rotation;

sealed partial class AtomicActors {
  const string Rising="本次为长按战技下落",Refund="爆发待返还镜数",Spent="爆发消耗镜数",
    Returned="爆发返还镜数",FullReturn="爆发固定返还";
  static BlueprintNode Shortened(SkillCanvas g){
    var param=Param(g,"short","缩短下落","长按战技后接低空下落时，填 1 缩短下落动作和命中延迟");
    return g.Op("gt",param,g.Const(0),"快速下落");
  }
  static void RisingMotion(SkillCanvas g,BlueprintNode motion,StepData step){
    var skill=g.Op("gt",g.Query("priorAction","skill","上一动作是元素战技"),g.Const(0));
    var held=g.Op("eq",g.Query("priorArg","hold","前一动作的长按参数"),g.Const(1));
    var air=g.Op("and",skill,held,"接在长按战技后");
    g.Data(air,motion,"airPass");
    g.Resource(Rising,1,0,false,true);
    g.Chain(g.Entry("记录本次下落来源","begin"),g.Write(Rising,g.Choose(air,g.Const(1),g.Const(0))));
    var delta=g.Choose(g.Op("and",air,Shortened(g)),g.Const(20,"缩短帧数"),g.Const(0),"实际缩短帧数");
    void Shift(string port,int frame)=>g.Data(g.Op("subtract",g.Const(frame),delta,"衔接帧"),motion,port);
    Shift("length",step.Length);Shift("queue",step.Queue);
    foreach(var (k,v) in step.Frames)Shift("after_"+k,v);
  }
  void RisingLand(SkillCanvas g,HitData h,BlueprintNode regular){
    BlueprintNode Strike(int frame)=>ActionHit(g,"长按战技 · 坠地冲击",
      h with{Element="dendro",Snapshot=frame,Delay=frame},"plunge","战技下落");
    var plunging=If(g,Shortened(g),"按下落方式选择",Strike(18),Strike(38));
    If(g,Is(g,Rising),"通过战技腾空",plunging,regular);
  }

  static BlueprintNode Holding(SkillCanvas g)=>g.Op("eq",
    Param(g,"hold","长按战技","0 点按，1 长按。长按后可以直接接低空下落攻击。"),g.Const(1),"长按");
  void MirrorSkill(J pkg){
    var g=new SkillCanvas(Title(1));
    g.Resource(Mirrors,3);g.Resource(Request,3);
    var key=g.Motion(27,new(){["attack"]=27,["skill"]=28,["burst"]=28,["dash"]=33,["jump"]=33,
      ["swap"]=36,["low_plunge"]=44,["walk"]=44});
    var hold=Holding(g);
    void Frame(string port,int tap,int pressed)=>g.Data(g.Choose(hold,g.Const(pressed,"长按帧数"),g.Const(tap,"点按帧数")),key,port);
    Frame("length",44,87);Frame("queue",27,35);Frame("cooldownDelay",15,23);
    var alt=new Dictionary<string,int>{{"attack",86},{"low_plunge",35},{"skill",80},{"walk",86},{"swap",85}};
    foreach(var (k,v) in key.Timing.Cancel)Frame("after_"+k,v,alt.GetValueOrDefault(k,87));
    var acquire=g.Group("generate","战技生成琢光镜");
    acquire.Write(Request,acquire.Choose(Is(acquire,Mirrors),acquire.Const(1,"已有琢光镜"),acquire.Const(2,"没有琢光镜")));
    var action=g.Cue("rush","突进攻击",0,false,"rush","突进");
    foreach(bool held in new[]{false,true}){
      string name=held?"长按":"点按";
      var part=g.Group(held?"held":"tap",name+" · 突进攻击");
      int mark=held?28:19;
      var timer=part.Timer(held?23:15,name+"后生成琢光镜",part.Invoke("generate"),"recast");
      var launch=MirrorCast(part,false,name+" · 突进攻击",held?2:1,2.25,mark,part.Const(mark,"突进命中帧"));
      var step=Rush(part,15,.4,held?8:0,angle:held?AimAngle(part):null);
      Seq(part,step,Steps(part,timer,launch));
    }
    If(action,Holding(action),"战技施放方式",action.Invoke("held"),action.Invoke("tap"));
    MotionPoise(g,"skill",100);
    Bind(pkg,"skill",g,44,1080);
  }
  void MirrorBurst(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Motion(87,new(){["attack"]=88,["skill"]=89,["dash"]=89,["walk"]=89,["swap"]=87}).Timing.EnergyDelay=6;
    foreach(var key in new[]{Mirrors,Request,Spent,Refund,Returned,FullReturn})root.Resource(key,3);
    root.Resource(DamageEM,1);
    var g=root.Cue("cast","生成殊境与消耗琢光镜",0,false,"burst","殊境");
    var count=g.Op("add",g.Const(4,"初始次数"),Scale(g,g.Get(Mirrors),2,"每枚新增两次"),"光幕次数");
    var loop=g.N("skillRepeat","逐击安排殊境伤害",n=>n.Num=4);
    g.Data(count,loop,"count");
    var delay=g.Op("add",g.Const(94,"首次命中帧"),Scale(g,g.Op("subtract",loop,g.Const(1)),21,"每击间隔"),"本击命中帧");
    var hit=MirrorCast(g,true,"殊境 · 光幕",7.1,6.8,67,delay);
    g.Wire(loop,hit,"in","each");
    var restored=g.Choose(Is(g,FullReturn),g.Get(FullReturn),g.Op("subtract",g.Const(3),g.Get(Mirrors),"三枚减去消耗数量"),"爆发返还镜数");
    var ready=root.Group("refund","返还琢光镜与第四命加成");
    ready.Chain(ready.Test(HasFront(ready),"艾尔海森仍在场"),ready.Write(Request,ready.Get(Refund)),
      ready.Write(Returned,ready.Get(Refund)),ready.Set(Returned,0));
    g.Chain(loop,g.Write(Refund,restored),g.Write(Spent,g.Get(Mirrors)),g.Set(Spent,0),g.Set(Mirrors,0),
      g.Timer(184,"返还琢光镜",g.Invoke("refund"),"character"));
    Bind(pkg,"burst",root,91,1080);
  }
  BlueprintNode MirrorCast(SkillCanvas g,bool burst,string name,double offset,double width,int mark,BlueprintNode delay){
    var area=g.N("skillRange",name+"范围",n=>{n.Text="circle";n.BoxW=width;n.OffsetY=offset;});
    var probe=Part(g,"skillProbe","判定命中");g.Wire(area,probe,"area","area");
    if(!burst)g.Wire(Part(g,"skillCenter","突进结束后的位置",n=>n.Text="ownerImpact"),probe,"center","setting");
    var d=Part(g,"skillDamage",name,n=>{n.Text=name;n.HitTag=burst?"burst":"skill";n.Element="dendro";});
    var atk=Ratio(g,burst?2:1,0,"攻击力倍率");var em=Ratio(g,burst?2:1,1,"元素精通倍率");
    var rank=g.Query(burst?"rankBurst":"rankSkill");
    g.Data(rank,atk,"level");g.Data(rank,em,"level");
    g.Data(atk,d);g.Data(g.Op("multiply",em,g.Query("em"),"元素精通附加值"),d,"flat");
    var aura=Part(g,"skillAura","草元素附着",n=>{n.Shared=true;n.Value=1;});
    if(burst)g.Wire(Part(g,"skillICD","元素爆发附着组",n=>n.HitTag="burst"),aura,"icd","setting");
    var launch=Part(g,"skillLaunch",name);g.Wire(d,launch,"damage","damage");
    g.Wire(probe,launch,"probe","probe");g.Wire(aura,launch,"aura","aura");
    if(burst)g.Wire(launch,g.Cmd("skillHitStat","殊境命中前按当前精通追加增伤",value:MirrorBonus(g),configure:n=>n.Stat="dmg%"),"in","before");
    void Apply(string port,BlueprintNode node){StrikeNodes.Show(launch,port);g.Wire(node,launch,port,"setting");}
    Apply("snapshot",Part(g,"skillSnapshot","取样帧",n=>n.Delay=mark));
    var flight=Part(g,"skillFlight","命中延迟",n=>{n.Text="delay";n.Delay=burst?94:mark;});
    g.Data(delay,flight,"delay");Apply("flight",flight);
    if(!burst)Apply("halt",Part(g,"skillHalt","突进命中停顿",n=>{n.Value=2.4;n.OffsetY=.01;n.Shared=true;}));
    return launch;
  }
}
