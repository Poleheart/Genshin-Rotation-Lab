namespace Rotation;

static partial class ModifierExamples {
  // A standalone, editable fragment. The test also emits a complete actor.
  internal static BlueprintDoc Attributes(bool heal){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="skill",Ability=new(),
      Name=heal?"治疗加成与受治疗加成":"面板暴击率与重击暴击率"};
    BlueprintNode Add(string type,string id,string name,int x,int y){
      var n=new BlueprintNode{Type=type,Id=id,Name=name,X=x,Y=y};
      ActorOps.Init(n);d.Nodes.Add(n);return n;
    }
    void Link(string from,string output,string to,string input)=>BuffClosure.Link(d,from,output,to,input);
    Add("skillEntry","entry","战技起手",20,8).Event="begin";
    string last="entry";
    void Provide(string id,string title,string step,double value,int x,int y){
      var node=Add("constructMod",id+"Def",title,x,y);
      ModSignature.Select(node,step,heal?"":"cr");
      if(step==ModSignature.Attack)node.Tags="charge";
      var input=Add("input",id+"Pct",title+" %",x-330,y+8);input.Value=value;input.Unit="percent";
      Link(input.Id,"value",node.Id,"value");
      var bind=Add("bindMod",id,heal?(step==ModSignature.Received?"第二名队员":"施放者"):"独立计时 400 帧",x+322,42);
      bind.Allowed=["first"];bind.Text=heal?"mount":"timer";bind.Duration=heal?0:400;
      Link(last,"then",id,"in");Link(node.Id,"effect",id,"first");last=id;
    }
    if(heal){
      Provide("outgoing","治疗加成",ModSignature.Given,20,350,254);
      Provide("incoming","受治疗加成",ModSignature.Received,30,1030,393);
      var target=Add("objects","receiver","只选第二名队员",1030,238);target.Text="member";target.Num=1;
      Link(target.Id,"objects","incoming","objects");
      var apply=Add("skillHealScaled","restore","基础治疗量 1000",1692,42);
      apply.Value=1000;apply.Who="team";apply.Key="治疗验证";
      Link(last,"then",apply.Id,"in");
    }else{
      Provide("panel","面板暴击率",ModSignature.Panel,10,350,254);
      Provide("chargeOnly","仅限重击",ModSignature.Attack,2,1030,254);
    }
    return d;
  }
}

static partial class ModifierExamples {
  internal static BlueprintDoc Flight(){
    var d=StrikeExamples.Basic();d.Name="发射时快照与实时读取";
    foreach(var q in d.Nodes.Where(q=>q.Id!="entry"))q.X+=1010;
    d.Links.RemoveAll(l=>l.From.Node=="entry");
    d.Nodes.Single(n=>n.Id=="aura").Y=790;
    var launch=d.Nodes.Single(n=>n.Id=="launch");
    var flight=StrikeNodes.Make("skillFlight","travel","飞行 20 帧",1390,966);flight.Delay=20;
    StrikeNodes.Show(launch,"flight");d.Nodes.Add(flight);
    BuffClosure.Link(d,"travel","setting","launch","flight");
    var bind=new BlueprintNode{Type="bindMod",Id="transient",Name="仅持续 6 帧",Text="timer",Duration=6,
      X=750,Y=20,Allowed=["first","live"],SlotLabels=new(){["first"]="发射时",["live"]="命中时"}};
    d.Nodes.Add(bind);
    BuffClosure.Link(d,"entry","then","transient","in");
    BuffClosure.Link(d,"transient","then","launch","in");
    foreach(var (slot,sample,y) in new[]{("first","launch",238),("live","live",618)}){
      var def=new BlueprintNode{Type="constructMod",Id="ratio_"+slot,Name=ModSignature.Samples[sample],X=362,Y=y};
      ModSignature.Select(def,ModSignature.Direct);
      def.Modifier.Sample=sample;
      var input=new BlueprintNode{Type="input",Id="value_"+slot,Name="乘区 A · 加成",Value=slot=="first"?10:20,Unit="percent",X=15,Y=y};
      d.Nodes.AddRange([def,input]);BuffClosure.Link(d,input.Id,"value",def.Id,"value");
      BuffClosure.Link(d,def.Id,"effect",bind.Id,slot);
    }
    return d;
  }
}

static partial class ModifierExamples {
  internal static BlueprintDoc Independent(){
    var d=Typed(ModSignature.Panel,"em",30);
    d.Name="印记与独立绑定";
    var grant=d.Nodes.Single(x=>x.Id=="grant");
    grant.Name=grant.Key="印记";grant.Duration=120;grant.Formula=BuffClosure.New(true);
    grant.X=790;grant.Y=50;
    var def=d.Nodes.Single(x=>x.Id=="port");
    def.X=342;def.Y=382;
    d.Nodes[0].Y=55;d.Nodes[1].Y=397;
    d.Links.RemoveAll(x=>x.To.Node=="grant");
    d.Nodes.AddRange([
      new(){Type="bindMod",Name="装备常驻",Text="mount",Id="equip",Allowed=["first","second"],X=407,Y=55},
      new(){Type="bindMod",Name="随印记",Text="buff",Id="held",Allowed=["first"],X=1140,Y=55},
      new(){Type="timer",Name="等待 60 帧",Id="delay",Delay=60,X=1140,Y=412},
      new(){Type="revokeMod",Name="只撤销第二条",Id="remove",Key="second",Num=1,X=1480,Y=412},
      new(){Type="buffQuery",Name="查询印记",Id="query",X=805,Y=463},
      new(){Type="timer",Name="等待 30 帧",Id="wait",Delay=30,X=1480,Y=670},
      new(){Type="removeBuff",Name="驱散印记",Id="dispel",X=1824,Y=670}
    ]);
    void L(string a,string port,string b,string input)=>BuffClosure.Link(d,a,port,b,input);
    string[] chain=["begin","equip","grant","held","delay","remove","wait","dispel"];
    for(int i=1;i<chain.Length;i++)L(chain[i-1],"then",chain[i],"in");
    L("port","effect","equip","first");L("port","effect","equip","second");L("port","effect","held","first");
    L("grant","created","held","target");L("equip","bindings","remove","target");
    L("grant","key","query","target");L("query","ref","dispel","target");
    return d;
  }
}

static partial class ModifierExamples {
  internal static BlueprintDoc PerHit(){
    var d=StrikeExamples.Basic(false);
    d.Name="一份定义 · 施放、攻击与命中";
    var value=new BlueprintNode{Id="ratio",Name="每份加成",Type="input",Unit="percent",Value=10,X=15,Y=170};
    var def=new BlueprintNode{Id="scale",Type="constructMod",Name="独立乘区 A",X=360,Y=170};
    ModSignature.Select(def,ModSignature.Direct);
    d.Nodes.AddRange([value,def]);
    BuffClosure.Link(d,value.Id,"value",def.Id,"value");
    d.Links.RemoveAll(l=>l.From.Node=="entry");
    var launcher=d.Nodes.Single(n=>n.Id=="launch");
    launcher.X=870;launcher.Y=335;
    d.Nodes.Single(n=>n.Id=="area").Y=422;
    d.Nodes.Single(n=>n.Id=="probe").Y=422;
    d.Nodes.Single(n=>n.Id=="damage").Y=700;
    d.Nodes.Single(n=>n.Id=="aura").Y=1020;
    foreach(var (scope,from,socket,x,y) in new[]{("cast","entry","then",895,0),("attack","launch","prepare",1300,176),("hit","launch","before",1395,580)}){
      var n=new BlueprintNode{Id="b_"+scope,Name=ModifierNodes.Owners[scope],Type="bindMod",Text=scope,Allowed=["first"],X=x,Y=y};
      d.Nodes.Add(n);
      BuffClosure.Link(d,from,socket,n.Id,"in");
      BuffClosure.Link(d,def.Id,"effect",n.Id,"first");
    }
    BuffClosure.Link(d,"b_cast","then","launch","in");
    return d;
  }
}

static partial class ModifierExamples {
  internal static BlueprintDoc Typed(string step,string stat,double amount){
    var d=RuleOffer.Demo();
    var node=d.Nodes.Single(x=>x.Id=="port");node.Type="constructMod";
    ModSignature.Select(node,step,stat);
    var value=d.Nodes.Single(x=>x.Id=="value");
    value.Unit=ModSignature.Unit(node);value.Value=amount;value.Name="修正数值";
    d.Name=node.Name=ModSignature.Steps[step]+(ModSignature.HasStat(step)?" · "+BlueprintPane.StatName(stat):"");
    return d;
  }
}

static partial class ModifierExamples {
  internal static BlueprintDoc Mounted(bool charge=false){
    var d=Typed(ModSignature.Direct,"",10);
    d.Name=charge?"同帧双目标 · 仅剩一次":"装备挂载 · 独立乘区 A";
    var grant=d.Nodes.Single(n=>n.Id=="grant");
    grant.Name="绑定到装备";grant.Type="bindMod";grant.Formula=null;grant.Text="mount";grant.Allowed=["first"];
    var source=d.Nodes.Single(n=>n.Id=="port");source.Name="乘区 A";
    if(charge){source.Offer.Limit=1;source.Offer.Policy="dealt";source.Offer.Quota="single";return d;}
    d.Nodes.AddRange([
       new(){Type="timer",Name="持续 60 帧",Id="expiry",Delay=60,X=1102,Y=10},
       new(){Type="revokeMod",Name="仅撤销装备修正",Id="withdraw",Num=1,Key="first",X=1430,Y=10}]);
    BuffClosure.Link(d,"grant","then","expiry","in");
    BuffClosure.Link(d,"expiry","then","withdraw","in");
    BuffClosure.Link(d,"grant","bindings","withdraw","target");
    return d;
  }
  internal static BlueprintDoc Layers(bool shared){
    var d=Typed(ModSignature.Panel,"em",30);
    d.Name=shared?"三层精通 · 刷新到期帧":"三层精通 · 独立计时";
    var grant=d.Nodes.Single(n=>n.Id=="grant");
    grant.Name=grant.Key="每层持续 180 帧";
    grant.Max=3;grant.Duration=180;grant.RefreshOnAdd=shared;
    grant.X=1150;grant.Y=187;
    d.Nodes.Single(n=>n.Id=="port").X=719;
    var source=d.Nodes.Single(n=>n.Id=="value");source.X=381;source.Y=365;
    d.Links.RemoveAll(x=>x.From.Node=="begin");
    string tail="begin";
    foreach(int f in new[]{60,120}){
      string id="delay"+f;
      var timer=new BlueprintNode{Id=id,Type="skillDelay",Text="owner",Num=f,Key=id,Name="等待 "+f+" 帧",X=f==60?395:737,Y=8};
      d.Nodes.Add(timer);
      BuffClosure.Link(d,tail,"then",id,"in");tail=id;
      BuffClosure.Link(d,id,"due","grant","in");
    }
    BuffClosure.Link(d,tail,"then","grant","in");
    return d;
  }
}

static partial class ObjectExamples {
  internal static BlueprintDoc Contribution(){
    var d=StrikeExamples.Basic();d.Name="三份来源 · 两个独立乘区";
    d.Links.RemoveAll(x=>x.From.Node=="entry"||x.From.Node=="aura");
    d.Nodes.RemoveAll(x=>x.Id=="aura");
    foreach(var n in d.Nodes.Where(n=>n.Id!="entry")){
      (n.X,n.Y)=n.Id switch{"launch"=>(2140,20),"damage"=>(1800,708),"probe"=>(1800,409),_=>(1445,460)};
    }
    void Ratio(string id,double pct,string port,string holder,int x,int y){
      var n=Add(d,id,"constructMod",port=="zone"?"乘区 A · 状态":"乘区 B · 领域",x,y);
      ModSignature.Select(n,ModSignature.Direct);n.Offer.Port=port;
      var value=Add(d,id+"Value","input","加成百分比",x-308,y+4);
      value.Value=pct;value.Unit="percent";
      Wire(d,value.Id,"value",id,"value");Wire(d,id,"effect",holder,"first");
    }
    var state=Add(d,"buff","createBuff","状态 180 帧",665,20);
    state.Formula=BuffClosure.New();state.Max=1;state.Duration=180;state.Key="增伤";
    Ratio("buffDef",20,"zone","buff",338,257);
    var zone=Add(d,"field","skillZone","领域 120 帧",1040,20);
    zone.Duration=120;zone.Area.Anchor="player";zone.Area.Scan=10;
    var group=Add(d,"allies","objects","只选持有者",675,360);group.Text="self";
    var circle=Add(d,"circle","skillRange","半径 8 米",675,524);circle.BoxW=8;
    Wire(d,group.Id,"objects","field","objects");Wire(d,circle.Id,"area","field","area");
    Wire(d,"entry","then","buff");Wire(d,"buff","then","field");
    var binding=Add(d,"membership","bindMod","跟随成员资格",1115,751);
    binding.Text="member";binding.Allowed=["first"];
    Wire(d,"field","enter","membership");
    Ratio("fieldDef",50,"zoneB","membership",338,822);
    var timer=Add(d,"repeat","skillCycle","每秒一次，共 4 次",1450,20);
    timer.Text="replace";timer.Duration=0;timer.Delay=1;timer.Max=4;timer.Num=60;
    Wire(d,"field","then","repeat");Wire(d,"repeat","pulse","launch");
    return d;
  }
}

partial class MainWin {
  static IEnumerable<T> LibraryControls<T>(DependencyObject root) where T:DependencyObject {
    if(root is T match)yield return match;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
      foreach(var x in LibraryControls<T>(VisualTreeHelper.GetChild(root,i)))yield return x;
  }
}
