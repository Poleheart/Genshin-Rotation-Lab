namespace Rotation;

sealed partial class AtomicActors {
  const string Breastplate="护心铠",Sweeping="大扫除 · 岩剑",MaidDone="本击已经治疗",MaidCount="干净利落 · 累计命中",MaidQuick="干净利落",MaidChance="支援就交给我吧",
    MaidBlast="之后会扫干净的",MaidSweep="要一尘不染才行";
  static void MaidVars(SkillCanvas g){
    FlagInputs(g,MaidQuick,MaidChance,MaidBlast,MaidSweep);
    g.Resource(MaidCount,4).Exposed=false;g.Resource(MaidDone,1,0,false,true);
  }
  static void MaidTraits(J pkg){
    TalentFlags(pkg,("a4",MaidQuick),("c1",MaidChance),("c4",MaidBlast),("c6",MaidSweep));
    var g=new SkillCanvas("全心全意");
    const string icd="全心全意 · 冷却";
    var own=new AtomicEffects(g);
    var gate=AllTrue(g,g.Op("not",own.Actor("isActive")),g.Op("lt",own.ActiveStat("hpRatio","前台生命比例"),g.Const(.3)),g.Op("not",Has(g,icd)));
    var shield=g.Cmd("skillShield","保护当前队友",g.Doc.Name,value:Scale(g,g.Query("def"),4),configure:n=>{n.Who="active";n.Duration=1200;n.ShieldElement="geo";});
    var grant=Steps(g,g.Test(gate,"后台且前台生命低于三成"),Status(g,icd,3600),shield);
    foreach(var key in new[]{"hurt","drain"}){
      var ev=Watch(g,key,key=="hurt"?"受击扣血":"生命损耗");
      g.Chain(ev,g.Test(Property(g,ev,"isActive","source"),"前台角色损失生命"),grant);
    }
    AddTalent(pkg,"a1",g);
    var two=new SkillCanvas("旋风女仆");
    var cost=two.N("constructMod","重击体力减免",n=>{ModSignature.Select(n,ModSignature.Stamina);n.Modifier.Sample="live";n.Tags="charge";});
    two.Data(new AtomicEffects(two).Percent(-20,"重击消耗降低"),cost);
    var bind=two.N("bindMod","重击体力修正",n=>{n.Text="mount";n.Who="self";n.Allowed=[];});
    two.Wire(cost,bind,ModifierNodes.AddSlot(bind,"重击体力消耗"),"effect");
    two.Chain(two.Entry("旋风女仆","init"),bind,AttackBuff(two,"旋风女仆","dmg%","charge",two.Const(.15)));
    AddTalent(pkg,"c2",two);
  }
  void MaidEnd(SkillCanvas root){
    var g=root.Group("explode","护心铠 · 四命爆炸");
    var h=Spell(1,0,"geo",4,0,100,2,icd:"pair") with{Factor=.01,Halt=9,Defense=true,IcdTag="ElementalArt",IcdGroup="Default"};
    var hit=ActionHit(g,MaidBlast,h,"skill","护盾破裂",rate:g.Const(4,"攻击力倍率"));
    g.Wire(g.Test(Is(g,MaidBlast),"四命"),hit);
    var end=Watch(root,"shieldBreak","护盾破碎或到期");
    root.Chain(end,root.Test(OwnSource(root,end)),root.Test(root.N("eventKey",Breastplate,n=>n.Key=Breastplate)),root.Invoke("explode"));
  }
  void MaidHeal(SkillCanvas g,BlueprintNode hit,bool melee){
    var chance=g.Choose(AllTrue(g,Is(g,MaidChance),InTime(g,Sweeping)),g.Const(1),TalentBy(g,1,4,"治疗概率"),"一命 · 岩剑期间必定治疗");
    var draw=DrawReal(g,"护心铠 · 逐敌判定至首次治疗");
    var snap=Part(g,"skillAttackRead","本次命中的快照");g.Wire(hit,snap,"ref","attack");
    var part=g.N("multiply","本次攻击的防御力转为治疗量");g.Wire(snap,part,"a","def");g.Data(TalentBy(g,1,2,"防御力倍率"),part,"b");
    var amount=g.Op("add",part,TalentBy(g,1,3,"治疗固定值"));
    var heal=Steps(g,g.Test(g.Op("not",Is(g,MaidDone)),"本击尚未治疗"),g.Test(g.Op("gt",g.Query("shieldHP",Breastplate),g.Const(0)),"护心铠存在"),
      draw,g.Test(g.Op("lt",draw,chance),"触发治疗"),g.Set(MaidDone,1),Healing(g,Breastplate,amount,"team"));
    g.Respond(hit,"contact",Seq(g,If(g,FirstContact(g,hit),"新的一击",g.Set(MaidDone,0)),heal));
    if(!melee)return;
    var cool=Steps(g,g.Test(AllTrue(g,Is(g,MaidQuick),g.Op("not",Has(g,"干净利落 · 计数间隔"))),"六帧至多计数一次"),
      Status(g,"干净利落 · 计数间隔",5),g.Add(MaidCount,1),g.Test(Same(g,MaidCount,4),"第四次命中"),g.Set(MaidCount,0),
      g.Test(g.Op("gt",g.Query("skillCD"),g.Const(0))),g.Cmd("skillReduce","护心铠冷却减少一秒","skill",60));
    FirstResponse(g,hit,cool);
  }
  void MaidBlow(SkillCanvas root,SkillCanvas g,HitData data,int i,bool charge=false){
    if(!charge||i==0)MaidVars(root);
    BlueprintNode Strike(bool geo){
      var h=data;
      if(geo){
        var size=charge?i==0?5:5.5:i==3?3.3:5.2;
        h=h with{Element="geo",Width=size,Length=!charge&&i==3?6.2:h.Length,ICD="none",Halt=!charge&&i==2?6:h.Halt,
          Poise=charge?h.Poise:new double[]{132.25,122.82,143.865,189.75}[i]};
      }
      var hit=ActionHit(g,geo?"大扫除 · 岩剑":"西风剑术 · 女仆",h,charge?"charge":"normal",charge?"重击":"普攻");
      MaidHeal(g,hit,true);return hit;
    }
    If(g,InTime(g,Sweeping),"大扫除期间改变范围、削韧和附着",Strike(true),Strike(false));
  }
}
