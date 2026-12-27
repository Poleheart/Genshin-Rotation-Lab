namespace Rotation;

static partial class ObjectExamples {
  // A field has two separate sets of connections. Blueprints decide which
  // targets may enter, and what to grant to each member on entry.
  static void Area(BlueprintDoc d,string prefix,string title,int x,int y,string anchor,int duration,
      double radius,double value,bool bound=false){
    string Id(string k)=>prefix+"."+k;
    var field=Add(d,prefix,"skillField",title,x,y);
    field.Duration=duration;field.Area.Anchor=anchor;field.Area.Bind=bound;
    ObjectSlot(d,Id("slot"),"area."+prefix,"领域槽 "+prefix,x-322,y+35,prefix,Id("members"));
    Add(d,Id("objects"),"objects","全部敌人",x-322,y+151).Text="enemies";
    Add(d,Id("range"),"skillRange","半径 "+Blueprint.Fmt(radius)+" 米",x-322,y+267).BoxW=radius;
    Wire(d,Id("objects"),"objects",prefix,"objects");
    Wire(d,Id("range"),"area",prefix,"area");
    var grant=Add(d,Id("grant"),"skillFieldGrant",bound?"元素抗性降低":"直伤易伤 "+prefix,x+340,y+52);
    grant.Key=bound?"遗世冥域减抗":"直伤易伤";
    if(bound){grant.Text="resist";grant.Element="elemental";}
    grant.Value=value;
    var input=Add(d,Id("value"),"input",bound?"减抗幅度":"同组易伤 "+prefix,x+10,y+310);
    input.Value=value*100;input.Unit="percent";
    Wire(d,prefix,"enter",Id("grant"));
    Wire(d,Id("value"),"value",Id("grant"),"value");
    Add(d,Id("members"),"skillMembers",prefix+" · 领域成员",x-322,y+417);
    Add(d,Id("count"),"summarize","成员计数",x+10,y+460).Text="count";
    Add(d,Id("readout"),"skillReadout",prefix+" · 圈内人数",x+340,y+460);
    Wire(d,Id("members"),"objects",Id("count"),"objects");
    Wire(d,Id("count"),"value",Id("readout"),"value");
  }

  internal static BlueprintDoc Overlap(){
    var d=Doc("05B · 双领域与双目标");
    Add(d,"entry","skillEntry","战技起手",12,50).Event="begin";
    // Separate owner tasks keep their original deadlines after switching.
    string last="entry";
    foreach(var (frame,x) in new[]{(60,345),(100,670),(120,995),(160,1320)}){
      var task=Add(d,"f"+frame,"skillDelay","第 "+frame+" 帧",x,50);
      task.Text="owner";task.Key="sample."+frame;task.Num=frame;
      Wire(d,last,"then",task.Id);last=task.Id;
    }
    Area(d,"A","A · 固定范围",1320,250,"origin",120,5.2,.1);
    Area(d,"B","B · 跟随主目标",345,250,"primary",100,1.5,.2);
    Wire(d,last,"then","A");
    Wire(d,"f60","due","B");
    var move=Add(d,"move","skillMove","甲离开 A",1000,945);
    move.OffsetX=-6;move.OffsetY=2.4;
    Add(d,"pair","objects","两名敌人",346,953).Text="enemies";
    Add(d,"first","filterSet","只取第一个目标",670,938).Num=1;
    Wire(d,"pair","objects","first","input");
    Wire(d,"first","objects","move","objects");
    Wire(d,"f100","due","move");
    Add(d,"probe","skillProbe","分别命中甲和乙",667,1140);
    Wire(d,"pair","objects","probe","objects");
    var damage=Add(d,"damage","skillDamage","物理直伤",998,1160);
    damage.Text="双领域 · 对照命中";damage.HitTag="skill";damage.Element="physical";damage.Value=1;
    var launch=Add(d,"launch","skillLaunch","对照命中",1340,940);
    launch.Launch.Units=0;
    Wire(d,"probe","probe","launch","probe");Wire(d,"damage","damage","launch","damage");
    foreach(string key in new[]{"A","B","move","f120","f160"})
      Wire(d,key,key.StartsWith("f")?"due":"then","launch");
    return d;
  }

  internal static BlueprintDoc Sanctuary(){
    var d=Realm(true);
    d.Name="05B · 遗世冥域与领域减抗";
    void Place(string id,int x,int y){
      var n=d.Nodes.Single(n=>n.Id==id);
      n.X=x;n.Y=y;
    }
    Place("field",10,145);
    Place("pet",10,740);
    Place("info",330,210);
    Place("left",650,705);
    Place("dragon",1610,10);
    Place("stop",330,815);
    Place("release",1610,685);
    Place("area",972,920);
    Place("mult",972,1080);
    Place("probe",1290,920);
    Place("damage",1290,1080);
    Place("launch",1610,884);
    d.Links.RemoveAll(l=>l.From.Node=="realm"&&l.From.Port=="begin");
    Area(d,"R","遗世冥域 · 减抗范围",942,12,"player",540,6,-.2,true);
    Place("R.slot",620,105);
    Place("R.objects",620,224);
    Place("R.range",620,337);
    Place("R.members",620,472);
    Place("R.grant",1282,181);
    Wire(d,"realm","begin","R");Wire(d,"R","then","dragon");
    return d;
  }

  internal static async Task<J> FieldActor(bool sanctuary){
    if(sanctuary){
      var pkg=await Actor("dragon");
      pkg["actor"]["name"]="遐蝶 · 境界与减抗验证";
      ActorLibrary.Bind(pkg,"burst",Sanctuary());
      return pkg;
    }
    var sample=await ActorLibrary.New();
    var a=sample["actor"];
    a["name"]="双领域 · 范围验证";a["el"]="hydro";a["type"]="SWORD_ONE_HAND";
    foreach(var (key,m) in a["moves"].Pairs())m["element"]=key is "skill" or "burst"?"hydro":"physical";
    a["moves"]["skill"]["name"]="双领域对照";a["moves"]["skill"]["cd"]=240;
    ActorLibrary.Bind(sample,"skill",Overlap());
    return sample;
  }
}
