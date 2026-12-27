namespace Rotation;

static class ClosureExamples {
  static BlueprintDoc Base(string name,string stat,int frames,int count){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name=name,
      Nodes={
        new(){Id="hit",Name="持有者命中",Type="event",Event="hit",X=40,Y=70},
        new(){Id="amount",Name="每份加成",Type="input",Unit="percent",Value=30,X=40,Y=245},
        new(){Id="effect",Name="暴击伤害",Type="buffEffect",Stat=stat,X=355,Y=245},
        new(){Id="create",Name="双击编辑",Type="createBuff",Key="暴击伤害",Formula=BuffClosure.New(),Duration=frames,Max=count,X=670,Y=70}
      }};
    BuffClosure.Link(d,"effect","effect","create","first");
    return d;
  }
  public static BlueprintDoc Decay(){
    var d=Base("独立衰减","cd",300,5);
    BuffClosure.Link(d,"hit","then","create","in");
    BuffClosure.Link(d,"amount","value","effect","value");
    var body=d.Nodes[3].Formula;
    body.Links.Clear();
    body.Nodes.AddRange([
      new(){Id="one",Type="constant",Name="初始比例",Value=1,X=50,Y=435},
      new(){Id="remain",Type="subtract",Name="剩余比例",X=350,Y=260},
      new(){Id="scale",Type="multiply",Name="实时加成",X=645,Y=75}
    ]);
    BuffClosure.Link(body,"one","value","remain","a");
    BuffClosure.Link(body,"context","progress","remain","b");
    BuffClosure.Link(body,"remain","value","scale","b");
    BuffClosure.Link(body,"context","stored.first","scale","a");
    BuffClosure.Link(body,"scale","product","result","first");
    return d;
  }
  public static BlueprintDoc Flower(){
    var d=Base("花海甘露之光 · 四件套效果","dmg%",300,5);
    d.Nodes[0].Event="externalDrain";d.Nodes[0].Name="受到外部伤害";
    d.Nodes[1].Value=8;
    d.Nodes[2].Name="战技与爆发";d.Nodes[2].BuffKind="attack";d.Nodes[2].Tags="skill,burst";
    d.Nodes[3].Key="独立增伤";
    d.Nodes.AddRange([
      new(){Id="baseAmount",Type="input",Unit="percent",Value=10,Name="基础增伤",X=40,Y=440},
      new(){Id="baseEffect",Type="buffEffect",Stat="dmg%",Name="战技与爆发",BuffKind="attack",Tags="skill,burst",X=355,Y=440},
      new(){Id="start",Name="装备生效",Type="event",Event="equip",X=345,Y=600},
      new(){Id="base",Name="常驻",Type="createBuff",Key="常驻增伤",Formula=BuffClosure.New(),Max=1,X=670,Y=440}
    ]);
    BuffClosure.Link(d,"hit","then","create","in");
    BuffClosure.Link(d,"amount","value","effect","value");
    BuffClosure.Link(d,"start","then","base","in");
    BuffClosure.Link(d,"baseAmount","value","baseEffect","value");
    BuffClosure.Link(d,"baseEffect","effect","base","first");
    return d;
  }
  public static BlueprintDoc Four(){
    var d=Base("四层清空后保留暴击伤害","cd",60,1);
    var input=d.Nodes[1];input.Value=100;input.X=365;input.Y=485;input.Name="每层暴击伤害";
    d.Nodes[2].X=1000;d.Nodes[2].Y=410;
    d.Nodes[3].X=1310;d.Nodes[3].Y=70;
    d.Nodes.AddRange([
      new(){Id="stack",Name="命中计数",Type="stackGroup",Key="hits",Max=4,Duration=600,X=40,Y=220},
      new(){Id="add",Name="获得一层",Type="addStack",X=360,Y=70},
      new(){Id="guard",Name="至少四层",Type="condition",Num=4,X=695,Y=76},
      new(){Id="amount4",Name="按层数计算",Type="multiply",X=685,Y=410},
      new(){Id="reset",Name="消耗全部",Type="resetStacks",X=1640,Y=70}
    ]);
    void L(string a,string b,string c,string e)=>BuffClosure.Link(d,a,b,c,e);
    L("hit","then","add","in");L("stack","added","guard","in");
    foreach(string n in new[]{"add","guard","reset"})L("stack","reference",n,"target");
    L("guard","then","create","in");L("create","then","reset","in");
    L("stack","count","amount4","a");L("amount","value","amount4","b");L("amount4","product","effect","value");
    return d;
  }
}
