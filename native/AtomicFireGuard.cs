namespace Rotation;

sealed partial class AtomicActors {
  const string FireGuard="烈烧佑命护盾",GuardStack="烈烧佑命 · 叠加模式",GuardAmount="护盾吸收量快照",
    GuardReq="刷新烈烧佑命护盾",GuardBoost="甲衣交叠",GuardC1="同袍的义理",
    GuardC2="大铠持续时间延长",GuardC4="爆发回复元素能量",GuardA4="真红炽火",GuardBurst="炽火之大铠",GuardGate="炽火崩破间隔";
  static void GuardInputs(SkillCanvas g){
    g.Resource(GuardReq,999999);g.Resource(GuardStack,1);
  }
  static BlueprintNode GuardRequest(SkillCanvas g,bool stack)=>Steps(g,g.Set(GuardStack,stack?1:0),g.Add(GuardReq,1));
  void GuardTraits(J pkg){
    TalentFlags(pkg,("a4",GuardA4),("c2",GuardC2),("c4",GuardC4));
    var one=new SkillCanvas(GuardC1);
    var contact=Watch(one,"incoming","队伍受到攻击，计入护盾抵挡的命中");
    var protectedAlly=AllTrue(one,Property(one,contact,"isActive","target"),one.Op("not",Property(one,contact,"isSelf","target")),
      one.Op("gt",one.Query("shieldHP",FireGuard),one.Const(0)),one.Op("not",Has(one,GuardC1)));
    one.Chain(contact,one.Test(protectedAlly,"持有本人的烈烧佑命护盾且受击者为其他场上角色"),
      HaltStatus(one,GuardC1,1200),one.Cmd("skillReduce","战技冷却缩短三秒","skill",180),one.Cmd("skillReduce","爆发冷却缩短三秒","burst",180));
    AddTalent(pkg,"c1",one);
    // Route both sources through one node so refreshing replaces the same
    // shield type. Do not stack a second independent shield on the player.
    var g=new SkillCanvas(FireGuard);GuardInputs(g);
    g.Resource(GuardAmount,999999).Real=true;
    BlueprintNode Amount(int track,int i,string name)=>g.Op("add",
      g.Op("multiply",g.Query("hp"),TalentBy(g,track,i,name+" · 生命比例")),TalentBy(g,track,i+1,name+" · 固定值"),name);
    var current=g.Query("shieldHP",FireGuard,"原有护盾的剩余吸收量");
    var skill=g.Op("add",current,Amount(1,0,"战技护盾量"),"战技叠加剩余吸收量");
    var added=g.Op("add",current,Amount(2,1,"协同护盾量"),"协同命中时叠加");
    var next=g.Choose(Is(g,GuardStack),added,skill,"协同或战技刷新");
    var total=g.Op("min",next,Amount(1,2,"护盾叠加上限"),"限制总吸收量");
    var shield=g.Cmd("skillShield",FireGuard,FireGuard,value:g.Get(GuardAmount),configure:n=>{n.Duration=480;n.FollowActive=true;n.ShieldElement="pyro";});
    g.Chain(g.Entry("生成或刷新护盾","change",variable:GuardReq),g.Write(GuardAmount,total),g.Timer(1,"下一帧生成",shield,"independent"));
    g.Observe(FireGuard+" · 当前吸收量",current);
    AddTalent(pkg,"innate",g);
    var a=new SkillCanvas(GuardBoost);GuardInputs(a);a.Resource(GuardBoost,5);
    var active=a.Op("and",Has(a,GuardBoost),a.Op("gt",a.Query("shieldHP",FireGuard),a.Const(0)),"持有烈烧佑命护盾且甲衣交叠仍在持续");
    var stacks=a.Choose(active,a.Op("add",a.Get(GuardBoost),a.Const(1)),a.Const(1),"护盾破碎或加成失效后重新计层");
    var gate=GuardBoost+" · 触发间隔";
    a.Chain(a.Entry("刷新护盾","change",variable:GuardReq),a.Test(a.Op("not",Has(a,gate)),"间隔已过"),
      a.Write(GuardBoost,a.Op("min",stacks,a.Const(5))),HaltStatus(a,gate,18),HaltStatus(a,GuardBoost,360));
    a.Wire(Watch(a,"swapIn","切换前台后清空层数"),a.Set(GuardBoost,0));
    var bonus=a.N("constructMod","每层提升 5% 护盾强效",n=>{ModSignature.Select(n,ModSignature.Shield);n.Modifier.Sample="live";});
    a.Observe("甲衣交叠 · 护盾强效层数",a.Choose(active,a.Get(GuardBoost),a.Const(0)));
    a.Data(active,bonus,"gate");a.Data(new AtomicEffects(a).AsPercent(Scale(a,a.Get(GuardBoost),.05)),bonus);
    var bind=a.N("bindMod","随角色挂载",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    a.Wire(bonus,bind,ModifierNodes.AddSlot(bind,"护盾强效"),"effect");a.Wire(a.Entry("初始化","init"),bind);
    AddTalent(pkg,"a1",a);
    var six=new SkillCanvas("炽烧的至心");GuardInputs(six);
    BlueprintNode Boost(string tag)=>AttackBuff(six,"炽烧的至心 · "+ModSignature.TagLabels[tag],"dmg%",tag,six.Const(.15),360,"team");
    six.Chain(six.Entry("取得或刷新护盾","change",variable:GuardReq),Boost("normal"),Boost("charge"),Boost("plunge"));
    AddTalent(pkg,"c6",six);
  }
  void GuardCast(SkillCanvas g,BlueprintNode m,bool burst,CastData p){
    GuardInputs(g);
    var first=ActionHit(g,burst?"真红炽火之大铠":"烈烧佑命之侍护",p.Hits[0],burst?"burst":"skill",burst?"大铠":"侍护");
    var start=g.Entry("施放"+Title(burst?2:1),"begin");
    if(!burst){
      SpellParticle(g,first,0,"pyro");
      var aura=g.Cmd("skillSelfAura","自身附着火元素",FireGuard,1,configure:n=>{n.Element="pyro";n.Duration=30;n.Who="active";});
      g.Chain(start,first,g.Timer(9,"护盾与自身附着",Steps(g,aura,GuardRequest(g,false)),"independent"));
      return;
    }
    FlagInputs(g,GuardA4,GuardC2,GuardC4);
    var active=HaltStatus(g,GuardBurst,900);
    g.Data(g.Choose(Is(g,GuardC2),g.Const(1080),g.Const(900),"二命 · 持续延长三秒"),active,"duration");
    var refund=g.Timer(8,"扣能后返还",g.Cmd("skillEnergy",GuardC4,GuardC4,15),"independent");
    g.Chain(start,first,active,If(g,Is(g,GuardC4),"四命",refund));
    var wave=g.Group("collapse","炽火崩破 · 协同与护盾");
    var h=p.Hits[0] with{Shape="box",ICD="burst",Units=1,Width=4.5,Length=8,Delay=11,Snapshot=0,Rate=[]};
    var flat=wave.Choose(Is(wave,GuardA4),Scale(wave,wave.Query("hp"),.022,"生命值上限的 2.2%"),wave.Const(0));
    var hit=ActionHit(wave,"炽火崩破",h,"burst","协同",flat:flat,rate:TalentBy(wave,2,0,"炽火崩破伤害倍率"));
    FirstResponse(wave,hit,GuardRequest(wave,true));
    wave.Chain(hit,HaltStatus(wave,GuardGate,60));
    FollowNormals(g,GuardBurst,"supportA","collapse",GuardGate);
  }
}
