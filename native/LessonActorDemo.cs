namespace Rotation;

// The teaching copy drives the same parameter application, compilation,
// registration and scenario checks as the hand-operated workspace.
sealed partial class FrostDesk {
  internal sealed record Example(string Command,Obj Fields);
  internal static Example[] Examples(string id){
    static Example Form(string cmd,params (string Field,J Value)[] values){
      var data=new Obj();foreach(var pair in values)data[pair.Field]=pair.Value;
      return new(cmd,data);
    }
    return id switch{
      "S1"=>[Form("create"),Form("profile",("name",FrostGraphs.FrostName),("element","cryo"),("weapon","CATALYST"),
        ("asc","cr"),("charges",2),("atk",287),("cost",60))],
      "S2"=>[Form("cast",("target","skill"),("ability","凝霜"),("length",60),("offset",20))],
      "S3"=>[Form("scope",("radius",8),("probe","area"))],
      "S4"=>[Form("request",("ratio",180),("growth",10),("tag","skill"),("damage","cryo"),("units",1))],
      "S5"=>[Form("register"),Form("enlist")],
      "S6"=>[Form("shift",("offset",26)),Form("register"),Form("enlist")],
      "M1"=>Enumerable.Range(1,3).Select(i=>Form("a"+i,("a"+i+".offset",6+i*3),("a"+i+".ratio",70+i*10))).ToArray(),
      "M2"=>[Form("stock",("cap",3),("gain",2),("scope","shared"),("callback","complete")),Form("spend",("spendTiming","complete"))],
      "M3"=>[Form("branch",("extra",150),("snapshot","start"),("spendTiming","complete"))],
      "M4"=>[Form("c1",("permanent",60)),Form("boost",("limited",30),("life",90))],
      "M5"=>[Form("publish",("rate",180),("rate.unit","percent"),("rate.hint","1 级倍率，180 表示 180%。"),
        ("gain",2),("gain.unit","integer"),("gain.hint","每次有效命中获得的霜印数。"),
        ("extra",150),("extra.unit","percent"),("extra.hint","强化倍率，150 表示普通重击的 1.5 倍。"))],
      "M6"=>[],
      "D1"=>[Form("low",("low.offset",22),("low.ratio",120)),Form("high",("high.offset",35),("high.ratio",160)),
        Form("roster",("count",6)),Form("burst",("cost",60),("cd",720))],
      "D2"=>[Form("zone",("life",300),("radius",6),("anchor",0))],
      "D3"=>[Form("pulse",("first",30),("gap",60),("rate",100))],
      "D4"=>[Form("share",("em",80),("stack","sum"))],
      "D5"=>[Form("forms",("form",150),("cancel",20))],
      "D6"=>[Form("passive",("a1",1),("a4",100),("c2",1),("c3",3),("c4",8),("c5",3),("c6",80),("delay",12))],
      "D7"=>[Form("group",("radius",6),("first",30),("gap",60),("rate",100))],
      "D8"=>[Form("title",("roleTitle",FrostGraphs.FrostName),("label","凝霜结界"))],
      _=>throw new InvalidOperationException("没有当前步骤的示范。")
    };
  }
  internal async Task Demonstrate(CancellationToken ct){
    if(!lab.IsDemo)throw new InvalidOperationException("只能在独立的演示副本执行。");
    await prepared;
    if(!lab.Active)return;
    LeaveEditor(false);
    if(State["baseline"]!=null)Data["package"]=State["baseline"].Copy();
    if(Id=="S1")Data.Remove("package");
    if(Id=="S6"&&State["oldMember"]!=null)Data["member"]=State["oldMember"].Copy();
    Data.Remove("stage");SetStage();
    foreach(var example in Examples(Id)){
      ct.ThrowIfCancellationRequested();
      foreach(var (key,value) in example.Fields)Values[key]=value.Copy();
      await Execute(example.Command,ct);
    }
    if(Id=="S5")Axis.Add(FrostTrials.Step("skill"));
    if(Id=="M6")foreach(var item in FrostTrials.Axis())Axis.Add(item);
    if(Id=="D8"){
      foreach(var item in FrostTrials.Training())Axis.Add(item);
      foreach(var item in FrostTrials.Validation())Second.Add(item);
      Values["cause"]="结界到期后 F331 仍有脉冲。让周期依附结界，并用 F301 至 F331 检查清理。";
    }
    await Execute("run",ct);
    if(Id=="S5")State["picked"]=true;
    if(Id=="S6")await Execute("restore",ct);
    if(Card.NeedsFault){
      await Execute("fault",ct);
      JumpFailure();await Execute("correct",ct);
      if(Id=="M6")State["chart"]=true;
    }
    if(!lab.Active)return;
    State["page"]="result";
    Render();
    Message("这是独立演示。"+Card.Wire+" 返回练习后可用自己的方案完成。",Blue);
  }
}
