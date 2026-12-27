namespace Rotation;

sealed partial class AtomicActors {
  const string Oriole="夜莺之歌",OrioleA1="队友岩伤强化",OrioleA4="夜莺之歌 · 水岩协同",OrioleC2="夜莺之歌 · 消耗计数",OrioleC6="队友强化提高",
    OriolePledge="执灯之誓 · 触发编号",OrioleCrit="执灯之誓",OrioleQuills="夜莺之歌 · 剩余次数",OrioleStart="夜莺之歌 · 施放编号",OrioleExtra="夜莺之歌 · 已计入岩造物",OrioleWard="巡守 · 防御力";
  static void OrioleVars(SkillCanvas g){
    foreach(string key in new[]{OrioleA1,OrioleA4,OrioleC6})g.Resource(key,1);
    g.Resource(OriolePledge,999999);g.Resource(OrioleStart,999999);g.Resource(OrioleExtra,3);g.Resource(OrioleQuills,36);g.Resource(OrioleC2,7);
  }
  static BlueprintNode OrioleLit(SkillCanvas g)=>AllTrue(g,InTime(g,Oriole),Is(g,OrioleQuills));
  BlueprintNode OrioleFlat(SkillCanvas g,int track,int row){
    var def=g.Op("multiply",g.Query("def"),TalentBy(g,track,row,"防御力倍率"));
    var em=g.Op("multiply",g.Query("em"),TalentBy(g,track,row+1,"精通倍率"));
    return g.Op("add",def,em,"防御力与精通之和");
  }
  void OrioleTraits(J pkg){
    TraitSwitch(pkg,"a4",OrioleA4,OrioleA4);TraitSwitch(pkg,"c6",OrioleC6,OrioleC6);
    var a=new SkillCanvas(OrioleA1);
    OrioleVars(a);
    a.Chain(a.Entry("解锁突破一","init"),a.Set(OrioleA1,1));
    // Both casts refresh the same timed contribution on each recipient.
    var grant=a.Entry("刷新执灯之誓","change",variable:OriolePledge);
    var bonus=GiveStat(a,"满辉 · 执灯之誓", "em",a.Choose(Is(a,OrioleC6),a.Const(80),a.Const(50)),1200);
    Target(a,bonus,"others");
    a.Chain(grant,MemberMark(a,OrioleCrit,1200,"others"),If(a,FullMoon(a),"月兆 · 满辉",bonus));
    foreach(bool special in new[]{false,true}){
      var strike=Watch(a,special?"beforeReaction":"beforeHit",special?"月结晶各贡献者判定前":"队友岩元素伤害结算前");
      var valid=AllTrue(a,a.Op("gt",MarkOf(a,strike,OrioleCrit,true),a.Const(0),"执灯之誓仍有剩余帧"),a.N("eventElement","岩元素",n=>n.Element="geo"));
      if(!special)valid=a.Op("and",valid,TypeIs(a,"attackModified"),"排除已计算暴击的反应总伤害");
      BlueprintNode Raise(string key,string name,double baseValue,double full)=>a.Cmd("skillHitStat",name,value:a.Choose(Is(a,OrioleC6),a.Const(full),a.Const(baseValue)),configure:n=>n.Stat=key);
      a.Chain(strike,a.Test(valid,"实际贡献角色持有执灯之誓"),Raise("cr","暴击率",.05,.1),Raise("cd","暴击伤害",.1,.3));
    }
    AddTalent(pkg,"a1",a);
    var one=new SkillCanvas("结晶时回复能量");
    const string key="结晶回能间隔";
    var reaction=Watch(one,"reaction","触发结晶或月结晶");
    var own=AllTrue(one,OwnSource(one,reaction),new AtomicEffects(one).Actor("isActive"),one.Op("not",Has(one,key)));
    var eventKey=one.Op("or",one.N("eventKey","结晶",n=>n.Key="crystallize"),one.N("eventKey","月结晶",n=>n.Key="lunarcrystallize"));
    one.Chain(reaction,one.Test(own),one.Test(eventKey),HaltStatus(one,key,900),one.Cmd("skillEnergy","一命 · 回复元素能量",key,12));
    AddTalent(pkg,"c1",one);
    var second=new SkillCanvas("每消耗七次夜莺之歌追加攻击");
    OrioleVars(second);
    var mark=second.Entry("消耗夜莺之歌","change",variable:OrioleC2);
    var h=Spell(2,0,"geo",.1,50,75,snapshot:50,center:"primary") with{Single=true};
    var amount=second.Op("add",Scale(second,second.Query("em"),4),Scale(second,second.Query("def"),2));
    var shot=ActionHit(second,"夜莺之歌 · 二命追加",h,"burst","追加攻击",rate:second.Const(0),flat:amount);
    second.Chain(mark,second.Test(second.Op("ge",second.Get(OrioleC2),second.Const(7))),second.Set(OrioleC2,0),shot);
    AddTalent(pkg,"c2",second);
    var defense=new SkillCanvas(OrioleWard);
    OrioleVars(defense);
    var change=defense.Entry("开启夜莺之歌","change",variable:OrioleStart);
    var pulse=ActiveBuff(defense,OrioleWard,"def",defense.Const(200),66);
    var start=Slot(defense,OrioleWard,PulseTask(defense,"每秒检查场上角色",0,60,21,If(defense,OrioleLit(defense),"歌声仍在",pulse),true));
    defense.Chain(change,start);
    AddTalent(pkg,"c4",defense);
  }
  static BlueprintNode SongExtra(SkillCanvas g,bool lunar){
    var team=new AtomicEffects(g);
    var n=g.Op("add",team.Population("geo"),team.Population("hydro"),"水、岩角色人数");
    var more=g.Choose(g.Op("ge",n,g.Const(3)),g.Const(lunar?1.6:.24),Scale(g,n,lunar?.48:.07),"按一至三名角色换算");
    return g.Choose(Is(g,OrioleA4),more,g.Const(0),"突破四 · 提高精通转化倍率");
  }
  void SongListener(SkillCanvas g){
    OrioleVars(g);
    g.Observe("夜莺之歌 · 可用层数",g.Choose(OrioleLit(g),g.Get(OrioleQuills),g.Const(0)));
    g.Observe("夜莺之歌 · 追加层数",g.Choose(OrioleLit(g),Scale(g,g.Get(OrioleExtra),5),g.Const(0)));
    g.Observe("魇夜的莺歌 · 剩余帧",g.Op("max",g.Query("status",Oriole),g.Const(0)));
    var put=Watch(g,"constructSpawn","岩造物创建后");
    var distance=ReadField(g,put,"distance","距前台位置");
    var close=AllTrue(g,g.Op("ge",distance,g.Const(0)),g.Op("le",distance,g.Const(30)));
    g.Chain(put,g.Test(AllTrue(g,OrioleLit(g),close,g.Op("lt",g.Get(OrioleExtra),g.Const(3)))),g.Add(OrioleExtra,1),g.Add(OrioleQuills,5));
    var before=Watch(g,"beforeHit","在场角色造成岩伤时使用夜莺之歌");
    var geo=g.N("eventElement","岩元素",n=>n.Element="geo");
    var basic=TypeIs(g,"normal","charge","plunge","skill","hold","burst");
    var lunar=TypeIs(g,"directlunarcrystallize");
    var ok=AllTrue(g,geo,OrioleLit(g),Property(g,before,"isActive","source"),g.Op("or",basic,lunar));
    var direct=g.Op("add",TalentBy(g,2,3,"月结晶倍率"),SongExtra(g,true));
    var normal=g.Op("add",TalentBy(g,2,2,"岩元素伤害倍率"),SongExtra(g,false));
    var amount=g.Op("multiply",g.Choose(lunar,direct,normal),g.Query("em"),"实时元素精通转化");
    var apply=g.Cmd("skillHitFlat","夜莺之歌 · 提高本击基础伤害",value:amount);
    g.Chain(before,g.Test(ok),apply,g.Add(OrioleQuills,-1),g.Add(OrioleC2,1),
      If(g,g.Op("not",Is(g,OrioleQuills)),"次数耗尽",Status(g,Oriole,0)));
  }
  void OrioleCast(SkillCanvas root,BlueprintNode motion,bool burst,CastData p){
    OrioleVars(root);
    var party=root.Group("party","突破一 · 提高其他队员暴击与精通");
    party.Chain(party.Test(Is(party,OrioleA1)),party.Add(OriolePledge,1));
    if(burst){
      root.Wire(root.Entry("开启爆发","begin"),root.Invoke("party"));
      var g=root.Cue("song","夜莺之歌与爆发首击",48,false,"hits","发射");
      var first=ActionHit(g,"夜莺之歌",p.Hits[0],"burst","元素爆发",flat:OrioleFlat(g,2,0));
      var structures=WithinRange(g,"constructs","附近的岩造物",30,limit:3);
      var total=g.Op("add",g.Const(21),Scale(g,g.Get(OrioleExtra),5),"每个岩造物补充五次");
      g.Chain(HaltStatus(g,Oriole,1200),g.Set(OrioleC2,0),g.Write(OrioleExtra,NumberOf(g,structures,"计入的岩造物个数")),
        g.Write(OrioleQuills,total),first,g.Add(OrioleStart,1));
      return;
    }
    var hold=HeldCast(root);
    void Pick(string name,int tap,int held)=>root.Data(root.Choose(hold,root.Const(held),root.Const(tap)),motion,name);
    Pick("length",47,58);Pick("queue",36,49);Pick("cooldownDelay",24,33);
    foreach(var (key,n) in p.Frames)Pick("after_"+key,n,key is "jump" or "swap"?49:50);
    foreach(bool longPress in new[]{false,true}){
      var g=root.Group(longPress?"hold":"tap",longPress?"长按战技":"点按战技");
      var h=longPress?p.Hits[0] with{Length=35,Poise=100}:p.Hits[0];
      var shot=ActionHit(g,longPress?"长按战技":"点按战技",h,"skill","战技",flat:OrioleFlat(g,1,longPress?2:0));
      DrawParticles(g,shot,"geo",4,.5,30);
    }
    var aid=root.Timer(24,"突破天赋生效",root.Invoke("party"),"independent");
    var launch=root.Timer(27,"战技命中",If(root,hold,"长按或点按",root.Invoke("hold"),root.Invoke("tap")),"independentCharacter");
    root.Data(root.Choose(hold,root.Const(33),root.Const(24)),aid,"delay");
    root.Data(root.Choose(hold,root.Const(36),root.Const(27)),launch,"delay");
    root.Chain(root.Entry("发起战技","begin"),aid,launch);
  }
}
