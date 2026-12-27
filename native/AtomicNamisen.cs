namespace Rotation;

sealed partial class AtomicActors {
  const string Kanka="泷廻鉴花",Namisen="浪闪",Boundless="无源之流 · 瞬水剑待触发",ShunOrb="瞬水剑产球间隔";
  static void KyoukaVars(SkillCanvas g){g.Resource(Namisen,5);g.Resource(Boundless,1);}
  static BlueprintNode MaxNamisen(SkillCanvas g)=>g.Choose(ConsAt(g,2),g.Const(5),g.Const(4),"浪闪层数上限");
  static BlueprintNode ShunsuikenMotion(SkillCanvas g,StepData step,int i){
    KyoukaVars(g);
    var mode=Has(g,Kanka);
    var alt=new TimingForm(23,5,new(){["aim"]=5,["burst"]=5,["dash"]=5,["jump"]=5,["skill"]=5,["swap"]=5});
    var m=FormMotion(g,mode,new(step.Length,step.Queue,step.Frames),alt,true);
    if(i==0)g.Data(g.Choose(mode,g.Const(17),g.Const(15),"剑雨的协同延迟"),m,"supportA");
    if(i==2)g.Data(g.Choose(mode,g.Const(1),g.Const(0),"瞬水剑第三段后回到第一段"),m,"nextNormal");
    return m;
  }
  void Shunsuiken(SkillCanvas g,int i,BlueprintNode ordinary,HitData normal){
    var h=Spell(1,i+1,"hydro",8,5,0,kind:"slash",icd:"normal") with{Shape="box",Length=7,Factor=.01,Halt=1.8};
    var layer=g.Op("multiply",g.Query("hp"),TalentBy(g,1,4,"每层生命值上限倍率"),"每层附加伤害");
    var damage=g.Op("multiply",layer,g.Get(Namisen),"出手时的浪闪附加伤害");
    var hit=ActionHit(g,"瞬水剑 · 第 "+(i+1)+" 段",h,"normal","瞬水剑",flat:damage,rate:TalentBy(g,1,i+1,"战技等级 · 瞬水剑"));
    var chance=DrawReal(g,"首次有效命中抽取微粒数");
    var total=g.Choose(g.Op("lt",chance,g.Const(.5)),g.Const(2),g.Const(1),"一至两枚水元素微粒");
    var particle=g.Cmd("skillParticle","瞬水剑 · 产球",ShunOrb,value:total,configure:n=>n.Element="hydro");
    var draw=If(g,g.Op("not",Has(g,ShunOrb)),"产球间隔已过",Steps(g,HaltStatus(g,ShunOrb,114),chance,particle));
    var gain=If(g,g.Op("lt",g.Get(Namisen),MaxNamisen(g)),"命中叠加浪闪",g.Add(Namisen,1));
    BlueprintNode Cut(int frame)=>ActionHit(g,"无源之流 · 第 "+(frame==20?1:2)+" 击",
      h with{ICD="none",Delay=frame,Snapshot=frame,Deployable=true,Rate=[]},"normal","无源之流",rate:g.Const(4.5,"六命追加倍率"));
    var extra=If(g,g.Op("and",Is(g,Boundless),HasFront(g)),"六命 · 在场时首次命中",
      Steps(g,g.Set(Boundless,0),Cut(20),Cut(22)));
    g.Respond(hit,"contact",Seq(g,draw,Seq(g,gain,extra)));
    var fallback=g.Timer(normal.At,"普通攻击出手",ordinary,"independentCharacter");
    If(g,Has(g,Kanka),"选择瞬水剑或常态动作",hit,fallback);
  }
  void MirrorFlowers(J pkg){
    foreach(int level in new[]{3,5}){ActorLayout.AddCons(pkg,level);Plus(pkg,level,level==3?"skill":"burst");}
    var root=new SkillCanvas(Title(1));
    KyoukaVars(root);
    root.Chain(root.Entry("初始化抗打断","init"),StancePoise(root,Kanka));
    root.Motion(21,new());
    SkillSlide(root,21,200,"水影");
    var g=root.Cue("mirror","泷廻鉴花与水影",0,false,"mirror","元素战技");
    const string slot="水影";
    var delay=Param(g,"illusion_delay","水影破裂延迟","0 自动探测。填 35 至 360 可指定从施放到破裂的帧数。");
    var cm=Param(g,"illusion_range_cm","水影探测半径（厘米）","自动模式检查敌人中心，默认暂取 350 厘米。伤害范围独立。",350);
    var range=g.Op("divide",g.Op("max",g.Const(1),g.Op("min",cm,g.Const(1000))),g.Const(100),"厘米转米");
    var host=Slot(g,slot,g.N("skillHost",slot,n=>{n.Duration=361;n.Text="replace";n.ParallelCycle=true;}));
    g.Data(range,host,"searchRadius");
    var area=g.N("skillRange","水影感应范围",n=>{n.Text="circle";n.BoxW=3.5;});
    g.Data(range,area,"width");
    var near=g.N("filterSet","水影附近的敌人",n=>{n.Element="any";n.Text="object";n.Status="stable";n.Overlap=false;});
    g.Wire(Members(g,"enemies"),near,"input","objects");g.Wire(area,near,"area","area");
    var enemy=g.Op("gt",NumberOf(g,near,"附近敌人数"),g.Const(0));
    var illusion=ActionHit(g,"水影破裂",Spell(1,0,"hydro",3.5,0,0,kind:"none",icd:"skill") with{Center="object"},"skill","水影破裂");
    var full=If(g,HasAsc(g,1),"清泷绕峰 · 破裂时获得满层",g.Write(Namisen,MaxNamisen(g)));
    var pop=Steps(g,illusion,Seq(g,full,End(g,slot),"水影破裂后离场"));
    var clock=g.N("skillCycle","水影形成后每帧探测",n=>{n.Text="replace";n.Num=1;n.Delay=35;n.Max=326;n.Duration=0;n.ParallelCycle=true;});
    g.Wire(host,clock,"host","ref");g.Wire(host,clock,"in","created");
    g.Data(g.Op("min",g.Const(360),g.Op("max",g.Const(35),delay),"首次检测帧"),clock,"first");
    var limit=g.N("ge","水影已达六秒");g.Wire(clock,limit,"a","elapsed");g.Data(g.Const(360),limit,"b");
    var fixedTime=g.Op("gt",delay,g.Const(0),"手填破裂时间");
    var due=g.Op("or",fixedTime,g.Op("or",limit,enemy),"到期或附近存在敌人");
    g.Wire(clock,If(g,due,"触发破裂",pop),"in","pulse");
    var stacks=g.Choose(HasAsc(g,1),g.Const(2),g.Const(0),"清泷绕峰 · 初始浪闪");
    var unlock=g.Choose(ConsAt(g,6),g.Const(1),g.Const(0),"六命 · 准备追加攻击");
    g.Chain(g.Write(Namisen,stacks),g.Write(Boundless,unlock),HaltStatus(g,Kanka,360),host);
    root.Chain(root.Entry("退场清除形态与层数","swap"),Status(root,Kanka,0),root.Set(Namisen,0),root.Set(Boundless,0));
    Bind(pkg,"skill",root,21,720);
    NamisenTalents(pkg);
    Suiyuu(pkg);
  }
}
