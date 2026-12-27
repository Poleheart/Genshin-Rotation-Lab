namespace Rotation;

sealed partial class AtomicActors {
  static void TraitSwitch(J pkg,string slot,string name,string flag,bool exposed=true){
    if(slot.StartsWith("c"))ActorLayout.AddCons(pkg,int.Parse(slot[1..]));
    var g=new SkillCanvas(name);
    g.Resource(flag,1).Exposed=exposed;
    g.Chain(g.Entry("解锁时生效","init"),g.Set(flag,1));
    ActorLayout.Definition(pkg,slot)["name"]=name;
    Bind(pkg,slot,g);
  }
  const string JadeCost="星移势转",JadeArea="悬星尽散击云碎";
  const string JadePrevious="上次普攻招式",JadeCharge="本次重击招式",Jades="星璇",JadeFast="重击缩短前摇";
  static Func<int,int,int,string,BlueprintNode> JadeFrames(SkillCanvas g,bool charge){
    var mode=g.Get(charge?JadeCharge:JadePrevious);
    var left=g.Op("eq",mode,g.Const(0,"左手"),"本次左手");
    var right=g.Op("eq",mode,g.Const(1,"右手"),"本次右手");
    var wind=charge?Scale(g,g.Get(JadeFast),15,"连续攻击缩短前摇"):null;
    var values=new Dictionary<(int,int,int),BlueprintNode>();
    return (a,b,c,title)=>{
      if(values.TryGetValue((a,b,c),out var n))return n;
      var time=g.Choose(left,g.Const(a,"左手帧数"),g.Choose(right,g.Const(b,"右手帧数"),g.Const(c,"转身帧数")),title);
      return values[(a,b,c)]=charge?g.Op("subtract",time,wind,title+" · 实际帧数"):time;
    };
  }
  static void JadeMotion(SkillCanvas g,BlueprintNode motion,bool charge){
    g.Resource(JadePrevious,2);g.Resource(Jades,7).Exposed=true;
    g.Resource(charge?JadeCost:JadeArea,1);
    if(charge){g.Resource(JadeCharge,2,0,false);g.Resource(JadeFast,1,0,false);}
    var source=new AtomicEffects(g);
    var state=source.Actor("motionState");
    BlueprintNode State(string key)=>g.Op("eq",state,source.StateMenu(key));
    var roll=g.N("draw","从另外两招中随机选取",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    var prev=g.Get(JadePrevious);
    var option=g.Choose(g.Op("ge",roll,prev,"跳过上一招"),g.Op("add",roll,g.Const(1)),roll,"不重复上一式普攻");
    var mark=g.Entry("选择出手动作",charge?"preCharge":"preAttack");
    if(charge){
      var basic=State("normal");
      var forced=g.Choose(g.Op("eq",prev,g.Const(1)),g.Const(1,"右手后右手"),g.Const(0,"其余接左手"));
      g.Chain(mark,roll,g.Write(JadeCharge,g.Choose(basic,forced,option,"普攻后衔接重击")),
        g.Write(JadeFast,g.Choose(g.Op("or",basic,State("charge")),g.Const(1),g.Const(0),"缩短前摇")));
      var free=g.Op("and",Is(g,JadeCost),Is(g,Jades),"星移势转 · 持有星璇");
      g.Data(g.Choose(free,g.Const(0),g.Const(50),"重击体力消耗"),motion,"stamina");
    }else{
      g.Chain(mark,roll,g.Write(JadePrevious,g.Choose(State("dash"),g.Const(0,"冲刺后固定左手"),option)));
      g.Chain(g.Entry("退场清空星璇","swap"),g.Set(Jades,0));
    }
    var frames=JadeFrames(g,charge);
    if(charge){
      g.Data(frames(52,74,82,"完整动作"),motion,"length");
      g.Data(frames(32,54,61,"排队和冲刺"),motion,"queue");
      g.Data(frames(32,54,61,"接冲刺"),motion,"after_dash");
      g.Data(frames(32,54,62,"接跳跃"),motion,"after_jump");
      g.Data(frames(46,68,76,"接普通攻击"),motion,"after_attack");
      g.Data(frames(47,69,76,"接重击"),motion,"after_charge");
      g.Data(frames(48,72,77,"接元素战技"),motion,"after_skill");
      g.Data(frames(47,69,77,"接元素爆发"),motion,"after_burst");
      g.Data(frames(46,67,76,"接切换角色"),motion,"after_swap");
    }else{
      g.Data(frames(61,56,66,"完整动作"),motion,"length");
      var queue=frames(15,5,13,"排队及取消");
      foreach(string name in new[]{"queue","after_aim","after_skill","after_burst","after_jump","after_swap","after_dash"})
        g.Data(queue,motion,name);
      g.Data(frames(42,40,40,"接重击"),motion,"after_charge");
      g.Data(frames(44,41,42,"接行走"),motion,"after_walk");
    }
  }
  static BlueprintNode FirstContact(SkillCanvas g,BlueprintNode launch){
    var hit=Part(g,"skillHitRead","命中信息");
    g.Wire(launch,hit,"ref","hit");
    var first=g.N("eq","只在首个目标判定");
    g.Wire(hit,first,"a","ordinal");g.Data(g.Const(1),first,"b");return first;
  }
  static void JadeMark(SkillCanvas g,BlueprintNode launch,BlueprintNode snapshot,string tag,int index){
    if(tag is not ("normal" or "charge"))return;
    var frames=JadeFrames(g,tag=="charge");
    if(tag=="normal"){
      g.Data(frames(29,19,27,"普攻出手帧"),snapshot,"snapshot");
      if(index!=0)return;
      var next=Steps(g,g.Test(FirstContact(g,launch),"每次普攻只生成一枚"),
        g.Test(HasFront(g),"凝光在场"),g.Test(g.Op("lt",g.Get(Jades),g.Const(3)),"常规星璇未满"),g.Add(Jades,1));
      g.Wire(launch,next,"in","contact");
    }else{
      var time=index==0?frames(35,58,66,"重击出手帧"):
        g.Choose(g.Op("eq",g.Get(Jades),g.Const(7)),frames(40,58,67,"七枚星璇"),frames(45,66,74,"常规星璇"));
      g.Data(time,snapshot,"snapshot");
    }
  }
  void JadeExtras(SkillCanvas g,BlueprintNode main,HitData h){
    var gems=g.N("skillRepeat","每枚星璇独立发射",n=>n.Num=1);
    g.Data(g.Get(Jades),gems,"count");
    var hit=ActionHit(g,"星璇",h with{Width=.5,Poise=30,Units=2,Defense=true,Deployable=true,
      Rate=[..AtomicGrowth.Talent(id,0,0)]},"charge","星璇",index:1);
    g.Wire(gems,hit,"in","each");g.Chain(main,gems,g.Set(Jades,0));
  }
}
