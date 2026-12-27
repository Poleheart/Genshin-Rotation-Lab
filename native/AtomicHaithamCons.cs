namespace Rotation;

sealed partial class AtomicActors {
  static void MirrorCons(J pkg){
    void InstallTrait(int level,SkillCanvas g){
      string key=ActorLayout.AddCons(pkg,level);
      ActorLayout.Definition(pkg,key)["name"]=g.Doc.Name;
      Bind(pkg,key,g);
    }
    var c2=new SkillCanvas("辩章");c2.Resource(Request,3);
    var event2=c2.Entry("每次生成琢光镜","change",variable:Request);
    var count=c2.Clock("difference");
    var loop=c2.N("skillRepeat","每一枚独立计时",n=>n.Num=1);c2.Data(count,loop,"count");
    c2.Chain(event2,c2.Test(c2.Op("gt",count,c2.Const(0)),"按实际生成数量计算"),loop);
    var p2=new AtomicEffects(c2);
    p2.Timed(loop,"辩章 · 元素精通",480,ModSignature.Panel,"em",p2.AsAmount(c2.Const(50,"每层元素精通")),count:4,output:"each");
    InstallTrait(2,c2);

    var c4=new SkillCanvas("义贯");
    var p4=new AtomicEffects(c4);
    foreach(bool spent in new[]{true,false}){
      string key=spent?Spent:Returned;c4.Resource(key,3);
      var trigger=c4.Entry(key+"变化","change",variable:key);
      var value=c4.Clock("difference");
      var gate=c4.Test(c4.Op("gt",value,c4.Const(0)),"数量大于 0");c4.Wire(trigger,gate);
      string title=spent?"义贯 · 其他队员精通":"义贯 · 草元素伤害加成";
      var amount=spent?p4.AsAmount(Scale(c4,value,30,"每枚为其他队员增加精通")):
        p4.AsPercent(Scale(c4,value,.1,"每枚增加草元素伤害"));
      p4.Timed(gate,title,900,ModSignature.Panel,spent?"em":"dendro%",amount,target:spent?"others":"self");
    }
    InstallTrait(4,c4);

    var c6=new SkillCanvas("正理");
    const string window="正理 · 暴击提升";
    c6.Resource(OverLimit,3);c6.Resource(FullReturn,3);
    BlueprintNode Improve(string stat,string name,double value)=>
      c6.Cmd("skillStat",name,"正理 · "+name,value:c6.Choose(InTime(c6,window),c6.Const(value,name),c6.Const(0)),configure:n=>n.Stat=stat);
    c6.Chain(c6.Entry("第六命生效","init"),c6.Set(FullReturn,3),Improve("cr","暴击率",.1),Improve("cd","暴击伤害",.7));
    var excess=c6.Clock("difference");
    var extend=c6.Cmd("skillExtend","延长正理",window,configure:n=>n.Duration=360);
    var refresh=If(c6,Has(c6,window),"正理已生效",extend,HaltStatus(c6,window,360));
    c6.Chain(c6.Entry("琢光镜溢出","change",variable:OverLimit),c6.Test(c6.Op("gt",excess,c6.Const(0)),"只处理新增溢出"),
      Repeat(c6,excess,refresh,"每枚多余的琢光镜延长持续时间"));
    InstallTrait(6,c6);
  }
}
