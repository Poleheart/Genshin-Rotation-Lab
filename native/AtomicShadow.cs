namespace Rotation;

sealed partial class AtomicActors {
  // Capture the actual round elements once per reload. Unique types affect
  // conversions, while every eligible party member contributes a round.
  static readonly string[] ShadowElements=["pyro","hydro","cryo","electro"];
  static string BulletKey(int index)=>"弹仓 · 第 "+index+" 枚元素";
  static BlueprintNode ShadowPool(SkillCanvas g,bool oneEach){
    BlueprintNode all=null;
    foreach(string el in ShadowElements){
      var member=TeamOf(g,el,oneEach?1:0);
      if(all==null){all=member;continue;}
      var union=g.N("combineSet","合并可转化元素的队友",n=>n.Text="union");
      g.Wire(all,union,"left","objects");g.Wire(member,union,"right","objects");all=union;
    }
    var party=g.N("filterSet","按队伍顺序排列",n=>{n.Element="any";n.Text="player";n.Status="stable";n.Num=0;});
    g.Wire(all,party,"input","objects");return party;
  }
  static BlueprintNode ShadowPick(SkillCanvas g,BlueprintNode choices,BlueprintNode index){
    var member=g.N("sampleObject","读取选中的队友");
    g.Wire(choices,member,"objects","objects");g.Data(index,member,"index");
    return Property(g,member,"element","object");
  }
  static BlueprintNode Reload(SkillCanvas g,bool declare=true){
    if(declare)for(int i=2;i<=6;i++)g.Resource(BulletKey(i),200);
    var distinct=ShadowPool(g,true);
    var pool=ShadowPool(g,false);
    var kinds=NumberOf(g,distinct,"可用的元素种类");
    var count=NumberOf(g,pool,"可转化的子弹数量");
    BlueprintNode Roll(BlueprintNode total){
      var die=g.N("draw","抽取一名队友",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
      g.Data(g.Op("max",g.Const(0),g.Op("subtract",total,g.Const(1)),"最后一项"),die,"max");
      return die;
    }
    BlueprintNode Convert(int i){
      var die=Roll(kinds);
      return Steps(g,die,g.Write(BulletKey(i),ShadowPick(g,distinct,die)));
    }
    var c1=ConsAt(g,1);
    var enabled=g.Op("and",HasAsc(g,1),g.Op("gt",kinds,g.Const(0)),"已解锁且有可用的元素");
    var chance=g.Choose(g.Op("eq",kinds,g.Const(1)),g.Const(.333),g.Choose(g.Op("eq",kinds,g.Const(2)),g.Const(.667),g.Const(1)),"追影弹转化概率");
    var total=g.Op("add",chance,g.Choose(c1,g.Const(.333),g.Const(0)),"计算一命提升");
    var draw=DrawReal(g,"追影弹转化判定");
    var convert=Seq(g,Convert(3),If(g,c1,"一命追加转化",Convert(2)));
    var tryThird=If(g,enabled,"弹丸戏法",Steps(g,draw,If(g,g.Op("le",draw,total),"转化为焕光追影弹",convert)));
    var chain=new List<BlueprintNode>{g.Set(BulletKey(2),0),g.Set(BulletKey(3),0),tryThird};
    // Draw without replacement by swapping the chosen item with the tail.
    var first=Roll(g.Const(3));
    var second=Roll(g.Const(2));
    var three=g.Op("ge",count,g.Const(3));
    chain.Add(If(g,three,"三发可用",Steps(g,first,g.Write(BulletKey(4),ShadowPick(g,pool,first))),g.Set(BulletKey(4),0)));
    BlueprintNode At(BlueprintNode index)=>g.Choose(g.Op("and",three,g.Op("eq",first,index)),g.Const(2),index,"替换为弹仓末位");
    var two=g.Op("ge",count,g.Const(2));
    chain.Add(If(g,two,"至少两发",Steps(g,second,g.Write(BulletKey(5),ShadowPick(g,pool,At(second)))),g.Set(BulletKey(5),0)));
    var last=Roll(g.Const(1));
    var remaining=g.Choose(two,At(g.Op("subtract",g.Const(1),second)),last,"剩余的队员");
    chain.Add(If(g,g.Op("ge",count,g.Const(1)),"装填最后一枚",Steps(g,last,g.Write(BulletKey(6),ShadowPick(g,pool,remaining))),g.Set(BulletKey(6),0)));
    return chain.Aggregate((a,b)=>Seq(g,a,b,"依次装填"));
  }
  void BurningShadow(J pkg){
    TalentFlags(pkg,("c2",ShadowC2),("c4",ShadowC4),("c6",ShadowC6));SpiritDash(pkg);
    var init=new SkillCanvas("追影弹 · 初始装填");
    init.Wire(init.Entry("角色初始化","init"),Reload(init));
    AddTalent(pkg,"innate",init);
    var g=new SkillCanvas("遮影的灵弹");
    var active=Watch(g,"nightsoulBurst","队伍触发夜魂迸发");
    var choices=ShadowPool(g,true);
    var target=Members(g,"primary");
    BlueprintNode Round(string el){
      bool air=el=="anemo";
      var info=Spell(1,air?0:1,el,.1,60,0,kind:"none",center:"primary") with{Nightsoul=true,Deployable=true};
      var rate=Ratio(g,1,air?0:1,air?"追影弹倍率":"焕光追影弹倍率");g.Data(g.Query("rankSkill"),rate,"level");
      return ActionHit(g,"流焰追影弹 · "+ActorOps.AuraName(el),info,"charge","流焰追影弹",
        rate:Scale(g,rate,1.5,"相当于 150% 伤害"),candidates:target);
    }
    var count=g.N("summarize","可选的元素种类",n=>{n.Text="count";n.Key="element";});
    g.Wire(choices,count,"objects","objects");
    var roll=g.N("draw","随机选择一种元素",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=1;});
    g.Data(g.Op("subtract",count,g.Const(1),"最后一项"),roll,"max");
    var element=ShadowPick(g,choices,roll);
    BlueprintNode shoot=null;
    foreach(string el in ShadowElements){
      var check=g.N("eventElement",ActorOps.AuraName(el),n=>n.Element=el);g.Data(element,check,"elementId");
      shoot=If(g,check,"选择弹种",Round(el),shoot);
    }
    g.Wire(active,If(g,g.Op("gt",count,g.Const(0)),"存在可转化的元素",Steps(g,roll,shoot),Round("anemo")));
    AddTalent(pkg,"a4",g);
  }
}
