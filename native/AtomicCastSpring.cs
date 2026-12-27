namespace Rotation;

sealed partial class AtomicActors {
  const string SpringSong="唤春角笛",SpringCrit="唤春角笛 · 冰水暴击伤害";
  void SpringSkill(SkillCanvas root,CastData p){
    const string life="治疗前生命值上限",layers="生命值上限提升层数";
    root.Resource(life,1000000).Real=true;
    root.Resource(layers,12);root.Resource(SpringStart,99999);
    var protect=StancePoise(root,SpringMode,70,InTime(root,SpringMode));protect.Who="active";
    root.Chain(root.Entry("登记遥久之歌的前台抗打断","init"),protect);
    root.Observe("遥久之歌剩余帧",root.Query("status",SpringMode));
    root.Observe("黑与白的双音剩余帧",root.Query("status",SpringCrit));
    root.Observe("流荡风旋引爆后剩余帧",root.Query("status",SpringLast));
    root.Observe("柔波摇漾的低诉层数",root.Op("min",root.Get(layers),root.Const(3)));
    var g=root.Cue("spring","号角攻击与治疗",0,false,"field","持续效果");
    BlueprintNode Fire(int i){
      var hit=ActionHit(g,i==0?root.Doc.Name:SpringSong,p.Hits[i],"skill","元素战技");
      SpellParticle(g,hit,i,"hydro");
      SpellCallback(g,hit,false,i);
      return hit;
    }
    var duration=g.Choose(ConsAt(g,2),g.Const(1582),g.Const(1042),"二命延长九秒");
    var water=GiveStat(g,"六命 · 提高水元素伤害","hydro%",g.Const(.6),1582,"team");
    var ice=GiveStat(g,"六命 · 提高冰元素伤害","cryo%",g.Const(.6),1582,"team");
    ice.Hitlag=water.Hitlag=false;
    var rise=g.Cmd("skillElevation","六命 · 星扩散擢升","星扩散",.25,configure:n=>{n.Who="team";n.HitTag="stellarswirl";n.Duration=1582;});
    var reaction=g.Cmd("skillElevation","六命 · 星扩散成员贡献擢升","星扩散贡献",.25,configure:n=>{n.Who="team";n.HitTag="reactionstellarswirl";n.Duration=1582;});
    var active=If(g,ConsAt(g,6),"六命",Steps(g,water,ice,rise,reaction));
    var crit=Status(g,SpringCrit,300);
    var attack=PulseTask(g,"每 176 帧攻击",p.Hits[1].At,176,0,Steps(g,Fire(1),If(g,ConsAt(g,2),"二命",crit)));
    g.Data(duration,attack,"duration");
    var before=g.Write(life,g.Query("hp"));
    var low=g.Op("lt",new AtomicEffects(g).ActiveStat("hpRatio","场上角色生命值比例"),g.Const(.4),"低于 40%");
    var bonus=g.Choose(g.Op("and",ConsAt(g,4),low),g.Const(.5),g.Const(0),"低生命值额外治疗加成");
    var hp=GiveStat(g,"四命 · 提高生命值上限","hp%",Scale(g,g.Op("min",g.Get(layers),g.Const(3)),.2),360);
    var raise=Steps(g,g.Add(layers,1),g.Timer(360,"本层独立到期",g.Add(layers,-1),"independentCharacter"),hp);
    var plus=If(g,AllTrue(g,ConsAt(g,4),g.Op("not",low)),"四命 · 本次提高生命值上限",raise);
    var baseHeal=g.Op("multiply",g.Get(life),Ratio(g,1,1,"治疗倍率"),"治疗前的生命值上限折算");
    var heal=Healing(g,"为场上角色治疗",g.Op("add",baseHeal,Ratio(g,1,2,"固定回复")),"active",g.Op("add",Given(g),bonus));
    var boost=GiveStat(g,"一命 · 全队攻击力提升","atk",Scale(g,g.Query("hp"),.008),300,"team");
    var pulse=PulseTask(g,"每 88 帧治疗",139,88,0,Steps(g,before,Seq(g,plus,Steps(g,heal,If(g,ConsAt(g,1),"一命",boost)))));
    g.Data(duration,pulse,"duration");
    var start=Status(g,SpringMode,1042);g.Data(duration,start,"duration");
    g.Chain(start,g.Add(SpringStart,1),Fire(0),attack,pulse,active);
  }
}
