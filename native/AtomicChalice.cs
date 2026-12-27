namespace Rotation;

sealed partial class AtomicActors {
  const string Chalice="金杯的丰馈",ChaliceChange="金杯的丰馈 · 获得次数",ChaliceBonus="翩舞永世之梦 · 迸发加成";
  static void LotusTalents(J pkg){
    TalentFlags(pkg,("c1",LotusOne));
    var g=new SkillCanvas("折旋落英之庭");
    g.Resource(LotusEnd,99999);g.Resource(ChaliceChange,99999);
    var team=new AtomicEffects(g);
    var grass=team.Population("dendro");
    var both=g.Op("add",grass,team.Population("hydro"),"水与草元素队员人数");
    var eligible=AllTrue(g,g.Op("gt",grass,g.Const(0)),g.Op("eq",both,SizeOf(g,Members(g,"team"),"队伍人数")));
    g.Chain(g.Entry("第三段舞步完成","change",variable:LotusEnd),g.Test(eligible,"队伍中只含水、草元素角色且各至少一名"),
      MemberMark(g,Chalice,1800,"team"),g.Add(ChaliceChange,1));
    var sprout=Watch(g,"dendroCore","生成草原核");
    var convert=g.Cmd("skillBountifulCore","原位转为丰穰之核",fallback:6.5,configure:n=>n.Duration=24);
    Target(g,convert,"target");
    g.Chain(sprout,g.Test(MarkOf(g,sprout,Chalice),"触发绽放的角色持有金杯的丰馈"),convert);
    var hit=Watch(g,"incoming","队员受到攻击");
    var touched=AllTrue(g,MarkOf(g,hit,Chalice,false,"target"),team.MatchElement(hit,"elementId","dendro"));
    g.Chain(hit,g.Test(touched,"受到草元素攻击"),GiveStat(g,"金杯的丰馈 · 元素精通","em",g.Const(100),600,"team"));
    AddTalent(pkg,"a1",g);

    var four=new SkillCanvas("翩舞永世之梦");
    four.Resource(ChaliceChange,99999);four.Resource(ChaliceBonus,4).Real=true;
    var excess=four.Op("max",four.Const(0),four.Op("subtract",four.Query("hp"),four.Const(30000)),"生命值上限超过三万的部分");
    var ratio=four.Op("min",Scale(four,excess,.00009,"每千点生命值提高 9%"),four.Const(4),"上限 400%");
    var bonus=four.Cmd("skillReact","提高丰穰之核迸发伤害",ChaliceBonus,value:four.Get(ChaliceBonus),
      configure:n=>{n.Who="team";n.HitTag="bountiful";n.Duration=1800;n.Hitlag=true;});
    var refresh=If(four,HasMemberMark(four,Members(four,"self"),Chalice),"仍持有金杯的丰馈",four.Write(ChaliceBonus,ratio),End(four,ChaliceBonus));
    var periodic=Slot(four,ChaliceBonus,PulseTask(four,"每半秒按生命值上限刷新加成",30,30,36000,refresh,true));
    four.Chain(four.Entry("获得金杯的丰馈","change",variable:ChaliceChange),bonus,periodic);
    AddTalent(pkg,"a4",four);

    var c2=new SkillCanvas("星天的花雨");
    var damage=Watch(c2,"damage","队员造成伤害");
    var valid=AllTrue(c2,MarkOf(c2,damage,Chalice),Property(c2,damage,"isEnemy"),
      c2.Op("gt",FieldNumber(c2,damage,"amount","实际伤害"),c2.Const(0)));
    var water=Shred(c2,"星天的花雨 · 水元素抗性","hydro",c2.Const(-.35),600);
    var dendro=Shred(c2,"星天的花雨 · 草元素抗性","dendro",c2.Const(-.35),600);
    var bloom=If(c2,TypeIs(c2,"bloom","bountiful","lunarbloom"),"绽放或月绽放",dendro);
    c2.Chain(damage,c2.Test(valid,"金杯的丰馈生效期间造成伤害"),
      If(c2,c2.N("eventElement","水元素伤害",n=>n.Element="hydro"),"按伤害类型减抗",water,bloom));
    AddTalent(pkg,"c2",c2);
    var c4=new SkillCanvas(LotusFour);
    c4.Resource(LotusFour,1);
    var value=c4.Choose(InTime(c4,LotusPower),c4.Const(.5),c4.Const(0));
    c4.Chain(c4.Entry("获得第三步命中奖励","init"),c4.Set(LotusFour,1),AttackBuff(c4,LotusPower,"dmg%","burst",value));
    AddTalent(pkg,"c4",c4);
  }
}
