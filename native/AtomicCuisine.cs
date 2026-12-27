namespace Rotation;

sealed partial class AtomicActors {
  // Hand-authored graphs are expanded once when a copy is created. Helpers
  // below wire regular variables, attack filters and event listeners.
  const string Cuisine="低温烹饪",ColdDishes="冷盘",ColdCharges="冷盘份数",ColdCrit="全队冰元素暴击伤害",
    ColdLimit="康复食疗回能次数",ColdRoll="本次治疗暴击",ColdCount="特级冻霜芭菲次数",ColdTravel="芭菲飞行帧数",
    ColdA1="康复食疗",ColdA4="灵感浸入调味",ColdC1="队伍仅有水冰元素",ColdC4="治疗可以暴击";
  static BlueprintNode ColdTeam(SkillCanvas g){
    var p=new AtomicEffects(g);
    return g.Op("add",p.Population("hydro"),p.Population("cryo"),"队伍内水、冰元素角色总数");
  }
  static void Chilled(SkillCanvas g,BlueprintNode shot){
    var count=ColdTeam(g);
    var shred=g.Choose(g.Op("ge",count,g.Const(4)),g.Const(-.55),Scale(g,count,-.05),"四人 55%，其他每人 5%");
    var apply=Steps(g,Shred(g,ColdA4+" · 水","hydro",shred,720,"current"),Shred(g,ColdA4+" · 冰","cryo",shred,720,"current"));
    g.Respond(shot,"contact",If(g,Is(g,ColdA4),"命中后分别调整该目标的抗性",apply));
  }
  static void ColdVars(SkillCanvas g){
    foreach(string key in new[]{ColdA1,ColdA4,ColdC1,ColdC4,ColdRoll})g.Resource(key,1);
    g.Resource(ColdCharges,5);g.Resource(ColdCount,6);g.Resource(ColdLimit,7);g.Resource(ColdTravel,3600);
  }
  void CuisineTraits(J pkg){
    TraitSwitch(pkg,"a1",ColdA1,ColdA1);TraitSwitch(pkg,"a4",ColdA4,ColdA4);
    TraitSwitch(pkg,"c4",ColdC4,ColdC4);
    var one=new SkillCanvas(ColdCrit);
    ColdVars(one);
    var all=AllTrue(one,HasAsc(one),one.Op("eq",ColdTeam(one),Count(one,"team")));
    one.Chain(one.Entry("检查队伍元素","init"),one.Test(all,"队员全部为水或冰元素"),one.Set(ColdC1,1));
    foreach(bool special in new[]{false,true}){
      var contact=Watch(one,special?"beforeReaction":"beforeHit",special?"星烁反应贡献结算前":"冰元素伤害结算前");
      var match=special?TypeIs(one,"stellar"):one.Op("and",
        one.N("eventElement","冰元素伤害",n=>n.Element="cryo"),TypeIs(one,"attackModified"));
      var ready=MarkOf(one,contact,ColdCrit,left:!special);
      if(!special)ready=one.Op("gt",ready,one.Const(0));
      one.Chain(contact,one.Test(AllTrue(one,ready,match)),one.Cmd("skillHitStat","本击暴伤提高",fallback:.6,configure:n=>n.Stat="cd"));
    }
    AddTalent(pkg,"c1",one);
    var two=new SkillCanvas("冷盘 · 其他场上角色");
    ColdVars(two);
    var ev=Watch(two,"beforeHit","逐次结算符合条件的冰元素伤害");
    var active=AllTrue(two,Property(two,ev,"isActive","source"),two.Op("not",OwnSource(two,ev)),
      two.N("eventElement","冰元素伤害",n=>n.Element="cryo"),TypeIs(two,"normal","charge","plunge","skill","hold","burst"));
    var amount=Scale(two,two.Query("atk"),2.4,"爱可菲当前攻击力转化");
    two.Chain(ev,two.Test(AllTrue(two,active,Is(two,ColdCharges),Has(two,ColdDishes))),
      two.Add(ColdCharges,-1),two.Cmd("skillHitFlat","消耗冷盘增加本击基础伤害",value:amount));
    AddTalent(pkg,"c2",two);
    var six=new SkillCanvas("特级冻霜芭菲");
    ColdVars(six);
    const string cooldown="特级冻霜芭菲触发间隔";
    var hit=Watch(six,"beforeHit","前台普攻、重击或下落命中");
    var valid=AllTrue(six,Property(six,hit,"isActive","source"),TypeIs(six,"normal","charge","plunge"),
      Has(six,Cuisine),Is(six,ColdCount),six.Op("not",Has(six,cooldown)));
    var h=Spell(1,0,"cryo",4,5,0,icd:"pair",kind:"none",center:"primary") with{IcdTag="ElementalArt",IcdGroup="EscoffierSkill"};
    var shot=ActionHit(six,"特级冻霜芭菲",h,"skill","冻霜芭菲",flightFrames:six.Get(ColdTravel),rate:six.Const(5));
    Chilled(six,shot);
    six.Chain(hit,six.Test(valid),HaltStatus(six,cooldown,30),six.Add(ColdCount,-1),shot);
    AddTalent(pkg,"c6",six);
  }
  void CuisineShots(SkillCanvas root,CastData p){
    const string gate="流涌之刃 · 触发间隔";
    var intro=root.Cue("initial","低温烹饪 · 初始伤害",0,false,"hits","战技攻击");
    var first=ActionHit(intro,"低温烹饪",p.Hits[0],"skill","战技初始伤害");
    Chilled(intro,first);
    FirstResponse(intro,first,intro.Cmd("skillParticle","产生四枚冰元素微粒",Cuisine+" · 产球间隔",4,configure:n=>{n.Element="cryo";n.ICD=12;}));
    var blade=root.Cue("blade","始基力 · 荒性",0,false,"hits","战技攻击");
    var strike=ActionHit(blade,"流涌之刃",p.Hits[1],"skill","流涌之刃");
    Chilled(blade,strike);
    var fire=Steps(blade,blade.Test(blade.Op("not",Has(blade,gate)),"荒性攻击就绪"),HaltStatus(blade,gate,600),strike);
    blade.Timer(p.Hits[1].At,"按角色时间触发流涌之刃",fire,"independentCharacter");
    var serve=root.Group("parfait","冻霜芭菲 · 单次攻击");
    var shot=ActionHit(serve,"冻霜芭菲",p.Hits[2],"skill","冻霜芭菲",flightFrames:serve.Get(ColdTravel));
    Chilled(serve,shot);
    // Preserve alternating 59 and 58 frame spacings without accumulating drift.
    // Each cycle replaces its own future launches, never an already flying hit.
    var room=root.Cue("kitchen","机关 · 跟随模式",0,false,"kitchen","低温烹饪机关");
    int period=p.Hits[4].At-p.Hits[2].At,servings=p.Hits.Count-2;
    BlueprintNode Cycle(int offset,int count){
      var node=PulseTask(room,offset==0?"第 1、3、5… 次":"第 2、4、6… 次",p.Hits[2+offset].At,period,count,room.Invoke("parfait"));
      node.KeepOrder=true;
      return node;
    }
    room.Chain(Cycle(0,(servings+1)/2),Cycle(1,servings/2));
  }
  void CuisineStart(SkillCanvas g,bool burst,CastData p){
    ColdVars(g);
    var buff=If(g,Is(g,ColdC1),"一命 · 仅冰水队",MemberMark(g,ColdCrit,900,"team"));
    if(!burst){
      var flight=Param(g,"travel","飞行帧数","从攻击发出到命中的飞行帧数",5);
      var start=Steps(g,g.Write(ColdTravel,flight),Status(g,Cuisine,p.Hits[^1].At),g.Set(ColdCount,6),
        g.Set(ColdCharges,5),HaltStatus(g,ColdDishes,900),buff);
      g.Wire(g.Entry("开始低温烹饪","begin"),start);
      CuisineShots(g,p);
      return;
    }
    var cut=g.Cue("cut","花刀技法",p.Hits[0].At,true,"hits","爆发命中");
    Chilled(cut,ActionHit(cut,"花刀技法",p.Hits[0],"burst","元素爆发"));
    g.Chain(g.Entry("开始花刀技法","begin"),g.Set(ColdLimit,7),buff);
    var initial=g.Cue("heal","首次治疗全队",97,true,"treat","治疗");
    var baseHealth=initial.Op("multiply",initial.Query("atk"),TalentBy(initial,2,0,"治疗攻击力倍率"));
    Healing(initial,"花刀技法",initial.Op("add",baseHealth,TalentBy(initial,2,1,"治疗固定值")),"team");
    var tick=g.Group("tick","康复食疗 · 单次判定");
    var random=DrawReal(tick,"治疗暴击抽样");
    var crit=tick.Op("le",random,new AtomicEffects(tick).Actor("stat","cr"),"按当前暴击率判定");
    var replenish=Steps(tick,tick.Set(ColdRoll,1),tick.Add(ColdLimit,-1),tick.Cmd("skillEnergy","治疗暴击回复能量",ColdA1,2,configure:n=>n.Who="self"));
    var check=Steps(tick,random,If(tick,crit,"暴击时提高治疗并回能",replenish));
    var roll=If(tick,AllTrue(tick,Is(tick,ColdC4),Is(tick,ColdLimit)),"四命 · 至多成功七次",check);
    var rate=tick.Op("add",tick.Const(1.3824),tick.Get(ColdRoll),"治疗攻击力倍率");
    var heal=Healing(tick,ColdA1,tick.Op("multiply",tick.Query("atk"),rate),"active");
    ChainParts(tick,tick.Set(ColdRoll,0),roll,heal);
    for(int i=0;i<15;i++){
      var phase=g.Cue("treat"+i,"康复食疗 · 第 "+(i+1)+" 次",157+(int)Math.Ceiling(58.5*i),true,"treat","治疗");
      var eligible=i<9?Is(phase,ColdA1):AllTrue(phase,Is(phase,ColdA1),Is(phase,ColdC4));
      If(phase,eligible,"突破一解锁，四命追加六次",phase.Invoke("tick"));
    }
  }
}
