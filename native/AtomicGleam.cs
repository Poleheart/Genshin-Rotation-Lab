namespace Rotation;

sealed partial class AtomicActors {
  void FrostGleam(J pkg){
    HymnTalent(pkg);
    var a=new SkillCanvas("月兆 · 初辉与满辉");
    BlueprintNode Crit(string key,string label,double raise)=>a.Cmd("skillAttackMod",label,label,raise,configure:n=>{
      n.Stat=key;n.Duration=0;n.HitTag="lunarbloom";n.Who="team";
    });
    var grant=Steps(a,Crit("cr","满辉 · 月绽放暴击率",.1),Crit("cd","满辉 · 月绽放暴击伤害",.2));
    a.Chain(a.Entry("角色初始化","init"),a.Test(FullMoon(a),"满辉"),grant);
    var hit=Watch(a,"beforeHit","初辉 · 绽放系列结算前");
    var tag=TypeIs(a,"bloom","hyperbloom","burgeon");
    var wanted=a.Op("subtract",a.Const(1),FieldNumber(a,hit,"snapshotCD","当前暴击伤害"),"将本击暴击伤害设为 100%");
    var crit=a.Cmd("skillHitStat","提高暴击率",fallback:.15,configure:n=>n.Stat="cr");
    var cd=a.Cmd("skillHitStat","调整暴击伤害",value:wanted,configure:n=>n.Stat="cd");
    a.Chain(hit,a.Test(a.Op("not",FullMoon(a)),"初辉"),a.Test(Has(a,HymnWindow),"处于反应暴击窗口"),a.Test(tag,"绽放、超绽放、烈绽放"),crit,cd);
    AddTalent(pkg,"a1",a);

    var leaf=new SkillCanvas("元素精通提高战技伤害");
    const string em="突破四阶 · 战技伤害加成";
    leaf.Resource(em,1).Real=true;
    var factor=leaf.Op("min",leaf.Const(.32),Scale(leaf,leaf.Query("em"),.004),"上限 32%");
    BlueprintNode Attack(string key,string title)=>leaf.Cmd("skillAttackMod",title,title,value:leaf.Get(em),configure:n=>{n.Stat="dmg%";n.HitTag=key;});
    leaf.Chain(leaf.Entry("角色初始化","init"),leaf.Write(em,factor),Attack("skill","战技伤害加成"),Attack("hold","长按战技伤害加成"));
    AddTalent(pkg,"a4",leaf);
    var c=new SkillCanvas("一命 · 月绽放后治疗");
    c.Resource(SnowC1,1);
    c.Chain(c.Entry("角色初始化","init"),c.Set(SnowC1,1));
    const string pause="一命 · 治疗间隔",store="一命 · 恢复量";
    c.Resource(store,1000000).Real=true;
    var trigger=Watch(c,"reaction","队伍触发反应");
    var recent=c.Op("and",Has(c,SongHeal),c.Op("not",Has(c,pause)));
    var heal=c.Cmd("skillHealScaled","回复场上角色生命值","月绽放 · 一命",value:c.Get(store),configure:n=>n.Who="active");
    c.Chain(trigger,c.Test(c.N("eventKey","月绽放",n=>n.Key="lunarbloom")),c.Test(recent,"满足治疗条件"),
      HaltStatus(c,pause,114),c.Write(store,Scale(c,c.Query("em"),5,"触发时精通的 500%")),c.Timer(5,"五帧后治疗",heal,"independent"));
    AddTalent(pkg,"c1",c);
    foreach(bool last in new[]{false,true}){
      var p=new SkillCanvas(last?"六命 · 霜林圣域追击与月绽放擢升":"二命 · 祷歌与月绽放加成");
      var key=last?SnowC6:SnowC2;
      p.Resource(key,1);
      var buff=p.Cmd(last?"skillElevation":"skillReact",last?"月绽放伤害擢升":"月绽放伤害加成",key,last?.25:.4,
        configure:n=>{n.Who="team";n.HitTag="lunarbloom";n.Duration=0;});
      p.Chain(p.Entry("角色初始化","init"),p.Set(key,1),p.Test(FullMoon(p),"满辉"),buff);
      AddTalent(pkg,last?"c6":"c2",p);
    }
    TraitSwitch(pkg,"c4","四命 · 霜林圣域恢复能量",SnowC4);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    SanctuarySkill(pkg);HymnBurst(pkg);SpiritCharge(pkg);
  }
}
