namespace Rotation;

// A self-contained pair. The priority on core.begin makes the creation
// happen before the authorised lookup even when the mounts are reordered.
static class EffectExamples {
  const string Slot="bonusAtk";
  static GroupBinding Access(bool export=false)=>new(){Name="atkBonus",Slot=Slot,Unit="percent",Version=1,
    Host=export?"writer":"reader",Write=export};
  internal static BlueprintDoc Provider(){
    var d=SignalExample.Host();d.Name="两个效果 · 提供者 reader";
    var creator=d.Nodes.Single(n=>n.Id=="grant");
    d.Nodes.Single(n=>n.Id=="entry").Num=10;
    var first=d.Nodes.Single(n=>n.Id=="export");
    first.Name="精通 · 只读";first.Binding.Write=false;
    BuffClosure.Append(creator.Formula,Slot);
    BuffClosure.NameSlot(creator.Formula,"first","元素精通");
    BuffClosure.NameSlot(creator.Formula,Slot,"攻击力加成");
    d.Nodes.AddRange([
      new(){Id="p",Type="input",Name="攻击力加成",Unit="percent",Value=5,X=35,Y=410},
      new(){Id="atk",Type="buffEffect",Name="攻击力%",Stat="atk%",X=360,Y=410},
      new(){Id="reveal",Type="exposeBuff",Name="攻击力% · 读写",Binding=Access(true),X=1044,Y=197}
    ]);
    BuffClosure.Link(d,"p","value","atk","value");
    BuffClosure.Link(d,"atk","effect","grant",Slot);
    BuffClosure.Link(d,"grant","key","reveal","target");
    return d;
  }
  internal static BlueprintDoc Writer(){
    var d=new BlueprintDoc{Kind="modifier",Id=Blueprint.NewObjectId(),Name="读取效果 2 · 调用者 writer",Nodes={
      new(){Id="start",Type="listen",Name="战斗开始",Signal=SharedNodes.Native["core.begin"].Copy(),X=48,Y=48},
      new(){Id="read",Type="sharedRead",Name="读取效果 2",Binding=Access(),Text="stored",Stat="atk%",X=48,Y=245},
      new(){Id="increment",Type="input",Name="增量",Unit="percent",Value=7,X=48,Y=490},
      new(){Id="add",Type="add",Name="增加存储值",X=391,Y=436},
      new(){Id="percent",Type="asPercent",Name="比例",X=714,Y=436,Width=252},
      new(){Id="guard",Type="equipBranch",Name="核对属性",X=716,Y=48},
      new(){Id="write",Type="sharedWrite",Name="写回效果 2",Binding=Access(),X=1068,Y=48}
    }};
    BuffClosure.Link(d,"start","then","guard","in");
    BuffClosure.Link(d,"read","isStat","guard","test");
    BuffClosure.Link(d,"guard","then","write","in");
    BuffClosure.Link(d,"read","value","add","a");
    BuffClosure.Link(d,"increment","value","add","b");
    BuffClosure.Link(d,"add","sum","percent","a");
    BuffClosure.Link(d,"percent","value","write","value");
    return d;
  }
}
