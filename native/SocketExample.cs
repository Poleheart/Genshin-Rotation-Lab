namespace Rotation;

// The starter graph and the interactive checks share the same fixture. The
// complete template builds its ports using the editor's own declarations.
static class SocketExample {
  internal static BlueprintDoc Basis(){
    var d=Blueprint.Example();
    d.Name="倍率与加数";
    void Set(string id,string name,int x,int y,double value=0){
      var t=d.Nodes.Single(n=>n.Id==id);t.Name=name;t.Value=value;t.X=x;t.Y=y;
    }
    Set("n_atk","基础值",42,117,10);
    Set("n_ratio","倍率",42,242,200);
    Set("n_mul","基础值 × 倍率",331,120);
    Set("n_fixed","加数",331,374,5);
    Set("n_add","加上固定值",633,284);
    Set("n_out","总值",944,120);
    SocketInterfaces.Prepare(d);
    return d;
  }
  internal static BlueprintDoc Start(BlueprintDoc formula,string product){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name="双输出 · 创建时捕获",
      Nodes={
        new(){Id="begin",Type="listen",Name="战斗开始",Signal=SharedNodes.Native["core.begin"].Copy(),X=396,Y=30},
        new(){Id="calc",Type="formulaGroup",Formula=formula,Name="倍率与加数",X=36,Y=215},
        new(){Id="atk",Type="buffEffect",Name="攻击力",Stat="atk",X=396,Y=178},
        new(){Id="em",Type="buffEffect",Name="元素精通",Stat="em",X=396,Y=295},
        new(){Id="grant",Type="createBuff",Name="属性加成",Key="dual",Formula=BuffClosure.New(),Duration=60,Max=1,X=743,Y=158,Width=234},
        new(){Id="bonus",Type="constant",Name="额外精通",Value=10,X=396,Y=414}
      }};
    BuffClosure.Link(d,"begin","then","grant","in");
    BuffClosure.Link(d,"calc",product,"atk","value");
    BuffClosure.Link(d,"calc","value","em","value");
    BuffClosure.Link(d,"atk","effect","grant","first");
    return d;
  }
  internal static BlueprintNode Add()=>new(){Id="plus",Type="add",Name="叠加捕获值",X=499,Y=258};
  internal static BlueprintDoc Pair(){
    var d=Basis();
    var result=SocketInterfaces.Declare(d,"output",PortType.Number,"乘积",SocketInterfaces.Panel(d,false));
    BuffClosure.Link(d,"n_mul","product",result.Id,"value");
    SocketInterfaces.Reorder(d,result,-1);
    return d;
  }
  internal static BlueprintDoc Complete(){
    var f=Pair();
    var d=Start(f,FormulaOps.Results(f).First().key);
    var grant=d.Nodes.Single(n=>n.Id=="grant");
    var slot=SocketInterfaces.Extend(d,grant,true,PortType.BuffEffect).PortId;
    var arg=SocketInterfaces.Extend(d,grant,true,PortType.Number,"额外精通").PortId;
    BuffClosure.Link(d,"em","effect","grant",slot);
    BuffClosure.Link(d,"bonus","value","grant",arg);
    var inner=grant.Formula;
    inner.Nodes.Add(Add());
    BuffClosure.NameSlot(inner,"first","攻击力");BuffClosure.NameSlot(inner,slot,"精通");
    inner.Links.RemoveAll(l=>l.To.Port==slot);
    BuffClosure.Link(inner,"context","stored."+slot,"plus","a");
    BuffClosure.Link(inner,arg[4..],"value","plus","b");
    BuffClosure.Link(inner,"plus","sum","result",slot);
    return d;
  }
}
