namespace Rotation;

sealed partial class AtomicActors {
  const string TalismanICD="度厄真符 · 治疗间隔",FrostCharge="起死回骸 · 剩余次数";
  static BlueprintNode ApplyFortune(SkillCanvas g,int frames){
    var lower=g.Cmd("skillEnemyAtk","真符期间攻击力降低 20%",FrostC4,-.2,configure:n=>{n.Duration=frames;n.Hitlag=true;});
    Target(g,lower,"current");
    return Steps(g,MarkFor(g,FrostSeal,frames),If(g,Is(g,FrostC4),FrostC4,lower));
  }
  const string FrostFallen="起死回骸 · 有队友倒下";
  static void ReviveFortune(SkillCanvas root){
    const string locked="起死回骸 · 复苏冷却剩余半程",used="起死回骸 · 本次已复苏";
    root.Resource(locked,2);root.Resource(used,1);root.Resource(FrostFallen,1);
    var g=root.Cue("rescue","六命 · 复苏倒下的队员",0,false,"rescue","复苏");
    var each=Iterate(g,Members(g,"others"),"逐个检查其他队员");
    var down=g.Op("le",Property(g,each,"currentHP","object"),g.Const(0),"已倒下");
    var revive=g.Cmd("skillRevive","恢复生命值上限的 50%",value:Scale(g,Property(g,each,"maxHP","object"),.5));
    Target(g,revive,"current");
    g.Wire(each,If(g,down,"队员无法战斗",Steps(g,revive,g.Set(used,1))),"in","each");
    var timer=PulseTask(g,"每七分半解除一半冷却",27000,27000,2,g.Add(locked,-1));
    var lockCD=If(g,Is(g,used),"有队员复苏时才开始冷却",Steps(g,g.Set(locked,2),timer));
    var ready=AllTrue(g,Is(g,FrostC6),Is(g,FrostFallen),g.Op("not",Is(g,locked)));
    g.Chain(g.Test(ready,"起死回骸 · 复苏可用"),g.Set(FrostFallen,0),g.Set(used,0),each,lockCD);
  }
  void TalismanBurst(SkillCanvas root,CastData p){
    root.Resource(FrostCharge,4);FlagInputs(root,FrostC6);TalismanHealing(root);ReviveFortune(root);
    var g=root.Cue("seal","度厄真符 · 附加与爆发",0,false,"hits","仙法 · 救苦度厄");
    var mark=ActionHit(g,"附加度厄真符",p.Hits[0],"untyped","附符");
    g.Respond(mark,"contact",ApplyFortune(g,900));
    var hit=ActionHit(g,"仙法 · 救苦度厄",p.Hits[1],"burst","元素爆发");
    var stellar=Spell(2,0,"cryo",7,82,0,units:0,snapshot:82,kind:"none") with{IgnoreDefense=1};
    var follow=ActionHit(g,"救苦度厄",stellar,"untyped","星超导");
    StrikeNodes.Show(follow,"reaction");
    g.Wire(Part(g,"skillReaction","直接星超导",n=>n.Num=1),follow,"reaction","setting");
    var ready=If(g,AllTrue(g,DreamRevealed(g),Is(g,FrostC6)),"六命 · 起死回骸",Steps(g,HaltStatus(g,FrostC6,720),g.Set(FrostCharge,4)));
    g.Chain(mark,hit,Seq(g,If(g,FrostLight(g,1),"施放时位于极星辉域",follow),ready));
  }
  void TalismanTraits(J pkg){
    HeraldAssist(pkg);
    TalentFlags(pkg,("c1",FrostC1));
    var a=new SkillCanvas("延命妙法");
    var react=Watch(a,"reaction","场上角色触发元素反应");
    var grant=a.Cmd("skillHealBonus","受治疗加成提高 20%",a.Doc.Name,.2,configure:n=>{n.Duration=480;n.Hitlag=true;});
    Target(a,grant,"source");
    a.Chain(react,a.Test(AllTrue(a,Has(a,FrostCharm),Property(a,react,"isActive","source"))),grant);
    AddTalent(pkg,"a1",a);

    var g=new SkillCanvas("玉签偶开");FlagInputs(g,FrostC4);
    const string interval="玉签偶开 · 附符冷却";
    var ev=Watch(g,"beforeHit","普攻与重击命中前");
    var light=FrostLight(g);
    var roll=DrawReal(g,"独立抽取附符概率");
    var cd=HaltStatus(g,interval,1800);
    g.Data(g.Choose(light,g.Const(900),g.Const(1800)),cd,"duration");
    var each=Iterate(g,Members(g,"target"),"检查当前目标的真符");
    var left=EnemyValue(g,"gameStatusLeft",FrostSeal,"度厄真符剩余帧");
    var mark=If(g,g.Op("lt",left,g.Const(360)),"已有真符不缩短",Seq(g,ApplyFortune(g,360),cd));
    g.Wire(each,mark,"in","each");
    var ready=AllTrue(g,OwnSource(g,ev),TypeIs(g,"normal","charge"),g.Op("not",Has(g,interval)));
    g.Chain(ev,g.Test(ready),roll,g.Test(g.Op("le",roll,g.Choose(light,g.Const(1),g.Const(.5))),"玉签偶开"),each);
    AddTalent(pkg,"a4",g);

    var two=new SkillCanvas("冰寒蚀骨");
    var actor=new AtomicEffects(two);
    var stat=GiveStat(two,"星辉领域内提高攻击力","atk%",two.Choose(FrostLight(two),two.Const(.5),two.Const(0)));
    two.Wire(two.Entry("谕示 · 冰寒蚀骨","init"),stat);
    var cold=two.Op("or",actor.Aura("cryo"),actor.Enemy("frozen"),"冰附着或冻结");
    var before=Watch(two,"beforeHit","攻击受冰元素影响的敌人");
    var bonus=two.Cmd("skillHitStat","普攻与重击伤害提高 15%",value:two.Const(.15),configure:n=>n.Stat="dmg%");
    two.Chain(before,two.Test(AllTrue(two,OwnSource(two,before),TypeIs(two,"normal","charge"),cold)),bonus);
    AddTalent(pkg,"c2",two);
    TalentFlags(pkg,("c4",FrostC4));
    var six=new SkillCanvas(FrostC6);
    six.Resource(FrostCharge,4);FlagInputs(six,FrostC6,FrostFallen);
    var fallen=Watch(six,"fallen","其他角色倒下");
    six.Chain(fallen,six.Test(six.Op("not",Property(six,fallen,"isSelf","target")),"其他队员"),six.Set(FrostFallen,1));
    six.Wire(six.Entry("解锁起死回骸","init"),six.Set(FrostC6,1));
    var damage=Watch(six,"beforeHit","其他场上角色造成星反应伤害");
    var spend=AllTrue(six,Has(six,FrostC6),Is(six,FrostCharge),six.Op("not",OwnSource(six,damage)),
      Property(six,damage,"isActive","source"),TypeIs(six,"stellarconduct","stellarswirl"));
    six.Chain(damage,six.Test(spend),six.Add(FrostCharge,-1),six.Cmd("skillHitFlat","每次附加七七攻击力的 600%",value:Scale(six,six.Query("atk"),6)));
    AddTalent(pkg,"c6",six);
  }
  void TalismanHealing(SkillCanvas g){
    FlagInputs(g,FrostC4);
    var ev=Watch(g,"damage","命中带有度厄真符的敌人");
    var each=Iterate(g,Members(g,"target"),"各敌人独立计时");
    var per=g.Op("multiply",g.Query("atk"),TalentBy(g,2,1,"回复倍率"));
    var healing=Healing(g,"度厄真符 · 治疗伤害来源",g.Op("add",per,TalentBy(g,2,2,"基础回复量")),"self");
    Target(g,healing,"source");
    var cd=MarkFor(g,TalismanICD,60);cd.Hitlag=false;
    var lowest=g.N("filterSet","生命值比例最低的队员",n=>{n.Text="player";n.Status="lowRatio";n.Num=1;n.Element="any";});
    Target(g,lowest,"team","input");
    var amount=Scale(g,g.Query("atk"),1.8);
    var extra=Healing(g,"天威压众 · 救治队员",amount,"self");g.Wire(lowest,extra,"objects","objects");
    var p=new AtomicEffects(g);
    var self=g.Op("le",p.Actor("hpRatio"),p.Team("min","hpRatio","最低生命值比例"));
    var heal=If(g,self,"生命比例相同时优先七七",Healing(g,"天威压众 · 治疗自身",amount,"self"),extra);
    var assist=If(g,AllTrue(g,DreamRevealed(g),Is(g,FrostC4)),"四命且解锁谕示",heal);
    var ready=AllTrue(g,TargetMark(g,FrostSeal),g.Op("not",TargetMark(g,TalismanICD)));
    g.Wire(each,If(g,ready,"度厄真符生效",Steps(g,healing,cd,assist)),"in","each");
    g.Wire(ev,each);
  }
}
