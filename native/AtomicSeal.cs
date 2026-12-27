namespace Rotation;

sealed partial class AtomicActors {
  // Shared data defaults only. ActionHit expands them into independent nodes.
  HitData Spell(int skill,int row,string element,double radius,int hit,double poise,
    double units=1,int snapshot=0,string center="owner",string kind="blunt",string icd="none")=>
    new(element,kind,icd,"circle",center,0,snapshot,hit,0,0,0,0,radius,0,360,0,0,poise,units,
      [..AtomicGrowth.Talent(id,skill,row)],false,false,false,false);

  void SealSpells(J pkg){
    foreach(int con in new[]{3,5}){
      ActorLayout.AddCons(pkg,con);Plus(pkg,con,con==3?"skill":"burst");
    }
    var shield=new SkillCanvas("丹书金铁券");
    var ward=shield.Cmd("skillShield","以生命值上限的 45% 生成护盾","丹书金铁券",
      value:Scale(shield,shield.Query("hp"),.45,"护盾初始吸收量"),configure:n=>{
        n.Duration=900;n.FollowActive=true;n.ShieldElement="pyro";
      });
    shield.Chain(shield.Entry("施放元素爆发时","preBurst"),ward);
    ActorLayout.Definition(pkg,ActorLayout.AddCons(pkg,4))["name"]=shield.Doc.Name;Bind(pkg,"c4",shield);
    foreach(bool burst in new[]{false,true}){
      string name=Title(burst?2:1);
      var root=new SkillCanvas(name);
      SealDeclarations(root);
      if(burst){
        root.Motion(32,new(){["charge"]=47,["skill"]=55,["dash"]=33,["jump"]=32,["swap"]=46}).Timing.EnergyDelay=5;
        Brilliance(root);
      }else{
        root.Motion(29,new(){["charge"]=35,["burst"]=43,["dash"]=29,["jump"]=34,["swap"]=44}).Timing.CooldownDelay=28;
      }
      var g=root.Cue("cast",name,0,false,"seal","命中与丹火印");
      var hit=burst?Spell(2,0,"pyro",6.5,24,200,2) with{Defense=true,Factor=.01}:Spell(1,0,"pyro",3.5,32,120,center:"primary");
      var launch=ActionHit(g,name,hit,burst?"burst":"skill",burst?"元素爆发":"元素战技");
      var full=Steps(g,g.Test(FirstContact(g,launch),"首个命中目标"),g.Write(Seals,SealMax(g)),HaltStatus(g,Seals,600));
      if(!burst)full=Steps(g,g.Cmd("skillParticle","生成火元素微粒","丹书立约产球间隔",3,
        configure:n=>{n.Element="pyro";n.ICD=12;n.Hitlag=true;}),full);
      g.Wire(launch,full,"in","contact");
      Bind(pkg,burst?"burst":"skill",root,burst?58:46,burst?1200:540);
    }
  }
  void Brilliance(SkillCanvas g){
    const string window="灼灼";
    var level=Ratio(g,2,1,"灼灼重击伤害加成");
    g.Data(g.Query("rankBurst"),level,"level");
    var definition=g.N("constructMod","重击伤害加成",n=>{
      ModSignature.Select(n,ModSignature.Attack,"dmg%");n.Tags="charge";n.Modifier.Sample="live";
    });
    g.Data(new AtomicEffects(g).AsPercent(level),definition);
    var buff=g.N("bindMod","灼灼 · 重击伤害提升",n=>{
      n.Text="timer";n.Duration=900;n.Hitlag=true;n.Who="self";n.Key=window;n.ProviderScope=true;n.Allowed=[];
    });
    var slot=ModifierNodes.AddSlot(buff,"重击伤害加成");
    g.Wire(definition,buff,slot,"effect");
    var clock=g.N("skillCycle","每秒生成一枚丹火印",n=>{n.Text="replace";n.Delay=60;n.Num=60;n.Max=0;n.Duration=36000;});
    g.Chain(g.Entry("施放元素爆发","begin"),HaltStatus(g,window,901),buff,clock);
    var gain=g.Op("min",g.Op("add",g.Get(Seals),g.Const(1)),SealMax(g),"不超过丹火印上限");
    var stop=g.N("skillStopCycle","灼灼到期后停止");g.Wire(clock,stop,"slot","ref");
    g.Wire(clock,If(g,Has(g,window),"灼灼持续中",Steps(g,g.Write(Seals,gain),HaltStatus(g,Seals,600)),stop),"in","pulse");
    var remove=g.N("revokeMod","结束灼灼的重击伤害加成",n=>{n.Key=slot;n.Num=1;});
    g.Wire(buff,remove,"target","bindings");
    var clear=Steps(g,g.Test(Has(g,window),"灼灼仍在持续"),Status(g,window,0),Seq(g,stop,remove));
    g.Wire(g.Entry("烟绯退场","swap"),clear);
    var fallen=Watch(g,"fallen","队伍角色倒下");
    g.Chain(fallen,g.Test(Property(g,fallen,"isSelf"),"烟绯倒下"),clear);
  }
}
