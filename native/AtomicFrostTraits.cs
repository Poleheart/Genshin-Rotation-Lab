namespace Rotation;

sealed partial class AtomicActors {
  const string IceAttack="冰元素普通攻击与重击命中",IceCharge="霰步游重击命中",
    IceReturn="寒天宣命祝词",IceStorm="三重雪关扉",IceDef="盈缺流返";
  static void FrostDeclarations(SkillCanvas g,bool charged){
    g.Resource(IceAttack,99999);
    if(charged)g.Resource(IceCharge,99999);
  }
  static void FrostOnHit(SkillCanvas g,BlueprintNode launch,bool charged){
    var snapshot=Part(g,"skillAttackRead","实际使用的攻击数据");
    g.Wire(launch,snapshot,"ref","attack");
    var ice=g.N("eventElement","实际为冰元素伤害",n=>n.Element="cryo");
    g.Wire(snapshot,ice,"elementId","elementId");
    var first=If(g,ice,"普通攻击或重击造成冰元素伤害",g.Add(IceAttack,1));
    g.Wire(launch,charged?Seq(g,first,g.Add(IceCharge,1),"依次判定一命和六命"):first,"in","contact");
  }
  static void AddTalent(J pkg,string slot,SkillCanvas g){
    if(slot.StartsWith('c'))ActorLayout.AddCons(pkg,int.Parse(slot[1..]));
    ActorLayout.Definition(pkg,slot)["name"]=g.Doc.Name;
    Bind(pkg,slot,g);
  }
  static BlueprintNode DrawReal(SkillCanvas g,string name)=>
    g.N("draw",name,n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
  static void FrostTraits(J pkg){
    var a1=new SkillCanvas("天罪国罪镇词");
    BlueprintNode Bonus(string tag,string title)=>a1.Cmd("skillAttackMod",title,title,.3,configure:n=>{
      n.Duration=360;n.Hitlag=true;n.Stat="dmg%";n.HitTag=tag;
    });
    a1.Chain(a1.Entry("施放冰华","preSkill"),Bonus("normal","普通攻击伤害加成"),Bonus("charge","重击伤害加成"));
    AddTalent(pkg,"a1",a1);
    TraitSwitch(pkg,"a4",IceReturn,IceReturn);
    const string gate="霜杀墨染樱 · 触发间隔";
    var c1=new SkillCanvas("霜杀墨染樱");
    c1.Resource(IceAttack,99999);
    var roll=DrawReal(c1,"每次符合条件的命中独立判定");
    c1.Chain(c1.Entry("冰元素普攻或重击命中","change",variable:IceAttack),
      c1.Test(c1.Op("not",Has(c1,gate)),"冷却完毕"),roll,c1.Test(c1.Op("ge",roll,c1.Const(.5)),"一半概率触发"),
      c1.Cmd("skillReduce","缩短神里流·冰华冷却","skill",18),HaltStatus(c1,gate,6));
    AddTalent(pkg,"c1",c1);
    TraitSwitch(pkg,"c2",IceStorm,IceStorm);
    ActorLayout.AddCons(pkg,3);Plus(pkg,3,"burst");
    TraitSwitch(pkg,"c4",IceDef,IceDef);
    ActorLayout.AddCons(pkg,5);Plus(pkg,5,"skill");
    var c6=new SkillCanvas("间水月");
    const string ready="薄冰舞踏 · 重击强化",cooling="薄冰舞踏 · 冷却中";
    c6.Resource(ready,1);c6.Resource(IceCharge,99999);
    var boost=c6.Cmd("skillAttackMod","重击伤害加成","薄冰舞踏",value:Scale(c6,c6.Get(ready),2.98,"重击强化幅度"),
      configure:n=>{n.Duration=0;n.Stat="dmg%";n.HitTag="charge";});
    c6.Chain(c6.Entry("获得薄冰舞踏","init"),c6.Set(ready,1),boost);
    var restore=Steps(c6,c6.Set(ready,1),Status(c6,cooling,0));
    var consume=Steps(c6,c6.Set(ready,0),c6.Timer(600,"十秒后恢复薄冰舞踏",restore,"independentCharacter"));
    c6.Chain(c6.Entry("重击命中","change",variable:IceCharge),c6.Test(c6.Op("not",Has(c6,cooling)),"首次命中"),
      HaltStatus(c6,cooling,631),c6.Timer(30,"半秒后移除强化",consume,"independentCharacter"));
    AddTalent(pkg,"c6",c6);
  }
}
