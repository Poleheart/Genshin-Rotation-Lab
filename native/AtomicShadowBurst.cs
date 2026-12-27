namespace Rotation;

sealed partial class AtomicActors {
  const string ShadowC2="枪口 · 灼烧的轻烟",ShadowC4="星火 · 瞬息的击发",ShadowC6="相决 · 斗争的荣光",ShadowStar="索魂命袭 · 已追加伤害";
  static string SpiritSlot(int i)=>"索魂弹 · 第 "+(i+1)+" 枚";
  // Element identifiers returned by an object are not menu ordinals. Compare
  // the semantic value before choosing the corresponding attack element.
  static BlueprintNode ShellElement(SkillCanvas g,BlueprintNode value){
    var result=g.Const(4,"风元素");
    foreach(string el in ShadowElements){
      var match=g.N("eventElement",ActorOps.AuraName(el),n=>n.Element=el);g.Data(value,match,"elementId");
      result=g.Choose(match,g.Const(Array.IndexOf(SkillImpact.Elements,el),ActorOps.AuraName(el)),result,"读取弹种");
    }
    return result;
  }
  static BlueprintNode RoundTarget(SkillCanvas g,BlueprintNode list,int serial,BlueprintNode launch){
    var count=NumberOf(g,list,"存活目标数");
    var idx=g.Op("modulo",g.Const(serial,"发射次序"),g.Op("max",g.Const(1),count),"轮换索敌");
    var each=Iterate(g,list,"检查范围内目标");
    var test=g.N("eq","本发锁定目标");
    g.Wire(each,test,"a","index");g.Data(idx,test,"b");
    g.Wire(each,If(g,test,"发射至本次选定目标",launch),"in","each");
    return each;
  }
  static void ShuffleSpirits(SkillCanvas root){
    var g=root.Group("shuffle","每人转化两发 · 打乱顺序");
    var pool=ShadowPool(g,false);
    var count=NumberOf(g,pool,"可转化队友数");
    var length=Scale(g,count,2);
    var seq=new List<BlueprintNode>();
    for(int i=0;i<6;i++){
      var slot=SpiritSlot(i);
      root.Resource(slot,200,0,false,true);
      var pos=g.Op("modulo",g.Const(i),g.Op("max",count,g.Const(1)));
      seq.Add(If(g,g.Op("lt",g.Const(i),length),"每名队友对应两枚",
        g.Write(slot,ShadowPick(g,pool,pos)),g.Set(slot,0)));
    }
    const string save="洗牌 · 临时弹位";
    root.Resource(save,200,0,false,true);
    for(int i=5;i>0;i--){
      var swap=root.Group("swap"+i,"打乱前 "+(i+1)+" 枚");
      var draw=swap.N("draw","从剩余位置中抽取一个",n=>{n.Text="combatShuffle";n.BoxW=0;n.BoxL=i;});
      var tail=SpiritSlot(i);
      var values=new List<BlueprintNode>{draw,swap.Write(save,swap.Get(tail))};
      for(int j=0;j<i;j++){
        var k=SpiritSlot(j);
        values.Add(If(swap,swap.Op("eq",draw,swap.Const(j)),"与第 "+(j+1)+" 枚交换",
          Steps(swap,swap.Write(tail,swap.Get(k)),swap.Write(k,swap.Get(save)))));
      }
      ChainParts(swap,[..values]);
      seq.Add(If(g,g.Op("gt",length,g.Const(i)),"参与洗牌",g.Invoke("swap"+i)));
    }
    ChainParts(g,[..seq]);
  }
  BlueprintNode ShellBlast(SkillCanvas g,BlueprintNode el,string title){
    var h=Spell(1,1,"pyro",5,1,0,kind:"none",center:"primary") with{Nightsoul=true};
    return ActionHit(g,title,h,"charge","追加范围伤害",rate:g.Const(4,"攻击力的 400%"),elementChoice:el);
  }
  void SpiritBurst(SkillCanvas root,BlueprintNode m,CastData p){
    FlagInputs(root,ShadowC4);root.Resource(ShadowStar,1,0,false,true);
    SpiritRecovery(root,m,"burst",p.Length,p.Queue,p.Frames,new(){["attack"]=106,["skill"]=104,["dash"]=103},111,102);
    ShuffleSpirits(root);
    var g=root.Cue("begin",Title(2),0,false,"burst","索魂命袭");
    var first=ActionHit(g,"裂风索魂弹",p.Hits[0],"burst","裂风索魂弹");
    var flow=new List<BlueprintNode>{first,g.Invoke("shuffle")};
    var air=root.Cue("fall","未处于夜魂加持时可下落",102,true,"fall","落地窗口");
    If(air,air.Op("not",Night(air)),"爆发落地",HaltStatus(air,SpiritFall,26));
    for(int i=0;i<6;i++){
      var round=root.Group("shell"+i,"索魂弹 · 第 "+(i+1)+" 枚");
      var list=EnemiesIn(round,"命中范围内的敌人",6,"primary");list.Overlap=true;
      var h=p.Hits[i+1] with{Center="current"};
      var raw=round.Get(SpiritSlot(i));var converted=Is(round,SpiritSlot(i));
      var el=ShellElement(round,raw);
      var rate=round.Choose(converted,TalentBy(round,2,2,"溢光索魂弹"),TalentBy(round,2,1,"索魂弹"));
      var hit=ActionHit(round,"索魂弹",h,"burst","索魂弹",rate:rate,candidates:Members(round,"current"),elementChoice:el,keepCallbacks:true);
      var extra=Steps(round,round.Test(Same(round,ShadowStar,0),"每轮只追加一次范围伤害"),
        round.Set(ShadowStar,1),ShellBlast(round,el,ShadowC4));
      FirstResponse(round,hit,Steps(round,round.Test(AllTrue(round,Is(round,ShadowC4),converted),"四命 · 溢光索魂弹命中"),
        round.Cmd("skillEnergy","每枚恢复 1.5 点",ShadowC4,1.5),extra));
      RoundTarget(round,list,i,hit);
      flow.Add(g.Invoke("shell"+i));
    }
    g.Chain([..flow]);
  }
}
