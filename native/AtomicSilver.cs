namespace Rotation;

sealed partial class AtomicActors {
  const string SilverA="瑰银 · 甲",SilverB="瑰银 · 乙",SilverNext="下一枚瑰银槽位",SilverWindow="炼成瑰银时限",
    SolarBless="阳华 · 全队增伤",SilverBless="瑰银 · 魔导增伤",SolarWisdom="瓶中人的天慧 · 触发",
    SilverJump="瑰银 · 坠地冲击",SilverEnhance="无垢之土 · 强化生灭之花",SolarArchive="阳华 · 施放面板存档";

  static BlueprintNode PlacedObjectExists(SkillCanvas g,string key)=>
    g.Op("not",HatFlag(g,ReadHat(g,key),"alive",key+"已结束"),title:key+"在场");
  static BlueprintNode AnySilver(SkillCanvas g)=>g.Op("or",PlacedObjectExists(g,SilverA),PlacedObjectExists(g,SilverB),"场上存在瑰银");
  static BlueprintNode NearPlacedObject(SkillCanvas g,string key,double radius,string set)=>
    AllTrue(g,PlacedObjectExists(g,key),g.Op("gt",NumberOf(g,NearbyMembers(g,key,radius,set),key+"附近的对象数"),g.Const(0)));
  static BlueprintNode IsotomaTarget(SkillCanvas g){
    var a=SolarAlive(g);
    var main=AllTrue(g,a,g.Op("gt",NumberOf(g,SolarTargets(g,"target"),"阳华范围内的目标"),g.Const(0)));
    // Only the latest surviving silver can take over, even if the other is closer.
    var preferA=g.Op("or",g.Op("not",PlacedObjectExists(g,SilverB)),AllTrue(g,Is(g,SilverNext),PlacedObjectExists(g,SilverA)));
    var other=g.Op("or",AllTrue(g,preferA,NearPlacedObject(g,SilverA,10,"target")),AllTrue(g,g.Op("not",preferA),NearPlacedObject(g,SilverB,10,"target")),"由最近炼成的瑰银接替");
    return g.Op("or",main,AllTrue(g,g.Op("not",a),g.Op("gt",new AtomicEffects(g).Actor("hpRatio"),g.Const(0)),other));
  }
  static BlueprintNode AlchemyContact(SkillCanvas g){
    var target=g.N("eventData","本次战技命中的敌人",n=>n.Text="current");
    BlueprintNode Place(string key,int next){
      var create=Slot(g,key,g.N("skillHost","炼成"+key,n=>{n.Duration=600;n.Text="replace";}));
      var move=Slot(g,key,g.N("skillRelocate","置于命中位置",n=>n.Shared=true));
      g.Data(Property(g,target,"x","value"),move,"offsetX");g.Data(Property(g,target,"y","value"),move,"offsetY");
      return Steps(g,create,move,g.Set(SilverNext,next));
    }
    var a=PlacedObjectExists(g,SilverA);var b=PlacedObjectExists(g,SilverB);
    var preferA=g.Op("or",AllTrue(g,g.Op("not",a),b),AllTrue(g,g.Op("not",Is(g,SilverNext)),g.Op("or",g.Op("not",a),b)));
    var spawn=If(g,preferA,"优先补空位，满额替换较早一枚",Place(SilverA,1),Place(SilverB,0));
    return If(g,Has(g,SilverWindow),"战技施放后 20 秒内",Seq(g,spawn,HaltStatus(g,SilverBless,1200)));
  }
  static BlueprintNode SilverBonus(SkillCanvas g)=>g.Choose(Has(g,SilverEnhance),
    Scale(g,g.Query("def"),2.5),g.Const(0),"六命 · 仅提高生灭之花伤害");
  static BlueprintNode BreakSilver(SkillCanvas g){
    var enhanced=Steps(g,HaltStatus(g,SilverEnhance,1200),g.Set(SolarStacks,4),HaltStatus(g,SolarTwo,1800));
    return If(g,AllTrue(g,Is(g,SolarSix),AstralWitch(g),AnySilver(g)),"六命 · 摧毁全部瑰银并视为清除四层",
      ChainParts(g,End(g,SilverA),End(g,SilverB),enhanced));
  }

  void AlchemyCounters(SkillCanvas g){
    g.Resource(SolarWisdom,999999);
    g.Chain(g.Entry("释放元素爆发或后台消耗四层","change",variable:SolarWisdom),g.Test(HasAsc(g),"突破四阶"),
      GiveStat(g,"瓶中人的天慧","em",g.Const(125),600,"team"));
    var c=g.Group("blossoms","显生之宙 · 后台清除四层");
    var full=AllTrue(c,Is(c,SolarTwo),AstralWitch(c),Has(c,SolarTwo),c.Op("ge",c.Get(SolarStacks),c.Const(4)),
      c.Op("not",new AtomicEffects(c).Actor("isActive")));
    c.Chain(c.Test(full,"已完成课业且后台持有四层生灭计数"),c.Set(SolarStacks,0),Status(c,SolarTwo,0),c.Add(SolarWisdom,1),
      Steps(c,Enumerable.Range(0,3).Select(i=>{
        var h=Spell(2,0,"geo",3,70+i*5,30,center:"owner",icd:"pair") with{Scaling="def",IcdTag="ElementalBurst",IcdGroup="Default"};
        return ActionHit(c,"显生之宙 · 生灭之花 "+(i+1),h,"burst","生灭之花",rate:c.Const(3,"防御力倍率"),flat:SilverBonus(c));
      }).ToArray()));
    g.Wire(g.Entry("切至后台时检查四层","swap"),g.Invoke("blossoms"));
  }

  static void AlchemyTraits(SkillCanvas g){
    g.Wire(g.Entry("题外之题","init"),If(g,AstralWitch(g),"完成课业",g.Cmd("skillEnable","魔导角色","hexerei")));
    var ev=Watch(g,"beforeHit","阳华与瑰银的伤害提升");
    var team=g.Choose(Has(g,SolarBless),g.Const(.00004),g.Const(0),"全队每千防御力提升 4%");
    var magic=g.Choose(AllTrue(g,Has(g,SilverBless),Property(g,ev,"hexerei","source")),g.Const(.0001),g.Const(0),"魔导角色每千防御力额外提升 10%");
    var def=g.Op("min",new AtomicEffects(g).Actor("def"),g.Const(3000),"防御力结算上限");
    var value=g.Op("multiply",def,g.Op("add",team,magic));
    g.Chain(ev,g.Test(TypeIs(g,"normal","charge","plunge","skill","hold","burst"),"常规攻击、战技与爆发"),
      g.Cmd("skillHitStat","魔导秘仪 · 按伤害来源结算",value:value,configure:n=>n.Stat="dmg%"));
    var start=Watch(g,"actionStart","前台角色起跳");
    var jump=g.Op("eq",FieldNumber(g,start,"kind","动作"),g.Const(9,"跳跃"));
    BlueprintNode Mark(int frames){
      var m=MemberMark(g,SilverJump,frames,"source");m.Hitlag=false;return m;
    }
    BlueprintNode Lift(string key){
      var height=g.Cmd("skillJumpAssist","提升本次跳跃高度",SilverJump,configure:n=>n.Duration=2);
      Target(g,height,"source");
      return Steps(g,End(g,key),height,Mark(180));
    }
    g.Chain(start,g.Test(AllTrue(g,jump,Is(g,SolarFour)),"四命 · 近距离起跳"),
      If(g,NearPlacedObject(g,SilverA,3,"active"),"消耗瑰银甲",Lift(SilverA),
        If(g,NearPlacedObject(g,SilverB,3,"active"),"消耗瑰银乙",Lift(SilverB))));
    var impact=Watch(g,"beforeHit","下落攻击坠地冲击");
    g.Chain(impact,g.Test(AllTrue(g,TypeIs(g,"plungeImpact"),MarkOf(g,impact,SilverJump)),"借助瑰银起跳"),
      g.Cmd("skillHitStat","坠地冲击伤害提高 30%",fallback:.3,configure:n=>n.Stat="dmg%"));
    var land=Watch(g,"damage","坠地造成伤害");
    var done=AllTrue(g,TypeIs(g,"plungeImpact"),g.Op("gt",FieldNumber(g,land,"amount","实际伤害"),g.Const(0)),
      g.Op("gt",MarkOf(g,land,SilverJump,true),g.Const(6)));
    g.Chain(land,g.Test(done,"坠地后保留 6 帧"),Mark(6));
  }
}
