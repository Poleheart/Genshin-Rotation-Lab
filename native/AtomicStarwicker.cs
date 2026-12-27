namespace Rotation;

sealed partial class AtomicActors {
  const string CraneAssist="仙力助推",CraneStar="竹星",CraneGate="竹星 · 触发间隔",CraneBoost="细想应是洞中仙",
    CraneAtk="竹星 · 闲云攻击力",CraneFlat="细想应是洞中仙 · 增伤冷却";
  static BlueprintNode CraneJump(SkillCanvas g,int frames)=>g.Cmd("skillJumpAssist",frames>0?"提升跳跃高度":"移除跳跃加成",
    CraneAssist,configure:n=>{n.Who="team";n.Duration=frames;});
  void CraneBurst(SkillCanvas root,CastData p){
    root.Resource(CraneAssist,8);root.Resource(CraneFree,8);root.Resource(CraneAtk,1000000).Real=true;
    var g=root.Cue("starwicker","召唤竹星",p.Hits[0].At,true,"field","竹星");
    var hit=ActionHit(g,"暮集竹星",p.Hits[0],"burst","爆发伤害");
    BlueprintNode Heal(int row,string name){
      var scaled=g.Op("multiply",g.Query("atk"),TalentBy(g,2,row,"治疗倍率"));
      return Healing(g,name,g.Op("add",scaled,TalentBy(g,2,row+1,"固定治疗量")),"team",Given(g));
    }
    var assist=Steps(g,CraneJump(g,960),g.Set(CraneAssist,8));
    var c6=If(g,ConsAt(g,6),"六命 · 知是留云僊",Steps(g,HaltStatus(g,CraneWindow,960),g.Set(CraneFree,8)));
    var heal=PulseTask(g,"竹星 · 每 2.5 秒治疗一次",4,150,7,Heal(3,"竹星 · 持续治疗"));heal.KeepOrder=true;
    var sample=PulseTask(g,"每半秒更新攻击力",30,30,33,g.Write(CraneAtk,g.Query("atk")));
    var stats=Steps(g,g.Write(CraneAtk,g.Query("atk")),sample);
    g.Wire(hit,Steps(g,Heal(1,"暮集竹星 · 初始治疗"),Status(g,CraneStar,960),Seq(g,c6,Seq(g,assist,Steps(g,heal,stats)))));
    var ev=Watch(root,"beforeAttack","场上角色发出下落攻击坠地冲击");
    var valid=AllTrue(root,TypeIs(root,"plungeImpact"),Property(root,ev,"isActive","source"),Has(root,CraneStar),
      Is(root,CraneAssist),root.Op("not",Has(root,CraneGate)));
    var bolt=ActionHit(root,CraneStar,Spell(2,0,"anemo",4.8,5,0,snapshot:5,kind:"none",icd:"burst"),"burst","竹星协同攻击");
    var end=If(root,Same(root,CraneAssist,0),"失去最后一层仙力助推",CraneJump(root,0));
    root.Chain(ev,root.Test(valid,"竹星在场且仍有仙力助推"),Status(root,CraneGate,3),bolt,root.Add(CraneAssist,-1),Seq(root,end,Status(root,CraneBoost,1)));
  }
  static void CraneTalents(J pkg){
    OpeningStat(pkg,"c2","preSkill","鹤唳远人间 · 提升攻击力","atk%",.2,900);
    var a=new SkillCanvas("霜翎高逐祥风势");
    a.Resource(CraneFeathers,999999);
    List<BlueprintNode> start=[],apply=[];
    for(int i=1;i<=4;i++){
      var unit=RoyalMember(a,i);
      string key="霜翎 · 队员 "+i;
      a.Resource(key,9999);
      var chance=ByTier(a,a.Get(key),"下落攻击暴击率",.04,.06,.08,.1);
      var buff=AttackBuff(a,key,"cr","plunge",chance);a.Wire(unit,buff,"objects","objects");start.Add(buff);
      var expiry=PulseTask(a,"每层独立计时 · 二十秒",1200,1200,1,a.Add(key,-1));
      expiry.ParallelCycle=true;
      a.Wire(unit,expiry,"clock","objects");
      var present=a.Op("gt",NumberOf(a,unit,"队员是否在队"),a.Const(0));
      apply.Add(If(a,present,"给队员 "+i+" 一层霜翎",Steps(a,a.Add(key,1),expiry)));
    }
    a.Wire(a.Entry("初始化各队员的下落暴击率","init"),ChainParts(a,[..start]));
    a.Wire(a.Entry("冲击波每命中一名敌人","change",variable:CraneFeathers),ChainParts(a,[..apply]));
    AddTalent(pkg,"a1",a);
    var g=new SkillCanvas(CraneBoost);
    g.Resource(CraneAtk,1000000).Real=true;
    var ev=Watch(g,"beforeHit","下落攻击命中敌人");
    var once=AllTrue(g,TypeIs(g,"plunge"),TypeIs(g,"plungeImpact"),Has(g,CraneBoost),g.Op("not",Has(g,CraneFlat)));
    var power=g.Op("min",g.Const(9000),Scale(g,g.Get(CraneAtk),2),"攻击力两倍，至多 9000");
    var amount=g.Choose(ConsAt(g,2),Scale(g,power,2),power,"二命提高一倍");
    g.Chain(ev,g.Test(once,"每 0.4 秒仅对一名敌人生效"),g.Cmd("skillHitFlat","提升单个目标的下落攻击伤害",value:amount),HaltStatus(g,CraneFlat,24));
    AddTalent(pkg,"a4",g);
  }
}
