namespace Rotation;

// Ready-made graphs for the two acceptance items of stage 02. They are also
// what the regression check compiles, so the editor, compiler and engine are
// exercised on the same document.
static class BlueprintTemplates {
  // Convert old implicit stat/attack/reaction grants in a separate draft.
  // The source and any registered package keep their original identity.
  internal static IEnumerable<BlueprintNode> Permanent(BlueprintDoc source)=>
    source.Nodes.Where(n=>n.Type=="buff"&&!n.RequireExec&&!source.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="in"));
  internal static BlueprintDoc WithEquipEntries(BlueprintDoc source){
    var d=Blueprint.Parse(Blueprint.Serialize(source));
    var old=BlueprintIr.Compile(d,true);
    if(!old.Ok)throw new Exception("旧蓝图未通过编译，请先修复错误。");
    d.Id=Blueprint.NewObjectId();d.Name+=" · 显式入口";
    if(d.Gear!=null){d.Gear.Id=GearDefinition.NewId();d.Gear.Revision=1;}
    StackBindings.ImportLegacy(d);
    var targets=Permanent(d).ToList();
    if(targets.Count==0)throw new Exception("没有可转换的常驻效果。");
    double x=d.Nodes.Min(n=>n.X)-300;
    double y=double.NegativeInfinity;
    foreach(var target in targets.OrderBy(n=>n.Y)){
      y=Math.Max(y+120,target.Y);
      var entry=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="event",Name="装备生效",Event="equip",X=x,Y=y};
      target.RequireExec=true;
      d.Nodes.Add(entry);
      d.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(entry.Id,"then"),To=new(target.Id,"in")});
    }
    var check=BlueprintIr.Compile(d,true);
    if(!check.Ok||!old.Inputs.Keys.ToHashSet().SetEquals(check.Inputs.Keys))
      throw new Exception("转换预检未通过，公开输入或执行链发生变化。");
    return d;
  }

  public static BlueprintDoc Modifier() => new() {
    Id=Blueprint.NewObjectId(),Name="元素精通加成",Kind="modifier",
    Nodes={
      new(){Id="amount",Type="input",Name="元素精通",Value=80,X=60,Y=90},
      new(){Id="bonus",Type="buff",Name="提升元素精通",Key="em",Stat="em",X=380,Y=90}
    },
    Links={new(){Id="gain",From=new("amount","value"),To=new("bonus","value")}}
  };

  public static BlueprintDoc CancelOnHit(){
    var d=Modifier();
    d.Name="定时任务 · 命中后取消";
    var amount=d.Nodes[0];amount.X=680;amount.Y=45;
    var bonus=d.Nodes[1];bonus.X=1010;bonus.Y=145;bonus.RequireExec=true;
    d.Nodes.AddRange(new BlueprintNode[]{
      new(){Id="skill",Type="event",Event="skill",Name="元素战技",X=40,Y=130},
      new(){Id="wait",Type="timer",Delay=120,Name="延迟 120 帧",X=345,Y=130},
      new(){Id="hit",Type="event",Event="hit",Name="命中敌人",X=345,Y=400},
      new(){Id="pending",Type="pending",Name="检查任务",X=660,Y=565},
      new(){Id="choose",Type="equipBranch",Name="仍在等待",X=995,Y=410},
      new(){Id="cancel",Type="cancelTask",Name="取消加成",X=1300,Y=410}
    });
    void Link(string src,string port,string dst,string slot)=>d.Links.Add(new(){
      Id=Blueprint.NewLinkId(),From=new(src,port),To=new(dst,slot)});
    Link("skill","then","wait","in");Link("wait","then","bonus","in");
    Link("hit","then","choose","in");Link("pending","value","choose","test");
    Link("wait","task","pending","target");Link("wait","task","cancel","target");
    Link("choose","then","cancel","in");
    return d;
  }
  public static BlueprintDoc ReactionStacks()=>new(){
    Id=Blueprint.NewObjectId(),Kind="modifier",Name="反应叠层 · 逐层到期",
    Nodes={
      new(){Id="trigger",Type="event",Event="reaction",Who="self",Name="装备者触发反应",
        FilterReactions=true,PublicSettings=true,Allowed={"bloom","hyperbloom","burgeon","superconduct"},X=40,Y=55},
      new(){Id="gain",Type="addStack",Name="增加一层",X=430,Y=45},
      new(){Id="layers",Type="stackGroup",Name="反应增益",Key="layers",Max=2,ICD=10,Duration=30,
        Rotate=true,PublicSettings=true,X=40,Y=255},
      new(){Id="amount",Type="input",Name="每层元素精通",Value=25,X=350,Y=455},
      new(){Id="buff",Type="buff",Name="每层提升精通",Stat="em",Key="gain",RequireExec=true,X=715,Y=265}
    },Links={
      new(){Id="cast",From=new("trigger","then"),To=new("gain","in")},
      new(){Id="target",From=new("layers","reference"),To=new("gain","target")},
      new(){Id="bonus",From=new("layers","added"),To=new("buff","in")},
      new(){Id="number",From=new("amount","value"),To=new("buff","value")}
    }
  };
  public static BlueprintDoc SetThreshold(){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name="两件套 · 元素精通"};
    void N(string id,string type,string label,int x,int y,string evt="skill",double v=0)=>
      d.Nodes.Add(new(){Id=id,Type=type,Name=label,X=x,Y=y,Value=v,Event=evt});
    void L(string a,string port,string b,string slot)=>d.Links.Add(new(){
      Id=Blueprint.NewLinkId(),From=new(a,port),To=new(b,slot)});
    N("equip","event","装备生效",40,40,"equip");
    N("change","event","套装件数变化",40,155,"piecesChanged");
    N("count","pieces","穿戴件数",40,300);
    N("required","input","需要件数",40,420,v:2);
    N("enough","ge","满足件数",340,310);
    N("condition","equipBranch","套装判定",635,105);
    N("amount","input","元素精通",335,565,v:80);
    N("definition","statMod","精通加成",635,565);
    N("active","mounted","是否生效",930,345);
    N("check","equipBranch","已有加成",1230,40);
    N("apply","mount","增加精通",1520,110);
    N("remove","unmount","移除精通",1520,465);
    N("detach","event","卸下装备",1230,670,"unequip");
    L("equip","then","condition","in");L("change","then","condition","in");
    L("count","value","enough","a");L("required","value","enough","b");
    L("enough","value","condition","test");L("condition","then","check","in");
    L("active","value","check","test");L("check","else","apply","in");
    L("condition","else","remove","in");L("detach","then","remove","in");
    L("amount","value","definition","value");
    foreach(var id in new[]{"active","apply","remove"})L("definition","ref",id,"target");
    return d;
  }

  public static BlueprintDoc Edict() {
    var doc = new BlueprintDoc { Id = Blueprint.NewObjectId(), Name = "模板 · 秘星典谕", Kind = "weapon" };
    BlueprintNode N(string type, double x, double y, Action<BlueprintNode> configure = null) {
      var node = new BlueprintNode { Id = Blueprint.NewNodeId(), Type = type, X = x, Y = y };
      configure?.Invoke(node);
      doc.Nodes.Add(node);
      return node;
    }
    void L(BlueprintNode from, string port, BlueprintNode to, string target) =>
      doc.Links.Add(new BlueprintLink { Id = Blueprint.NewLinkId(), From = new(from.Id, port), To = new(to.Id, target) });

    var stack = N("stackGroup", 40, 200, n => {
      n.Key = "law"; n.Name = "炬中法度"; n.Max = 3; n.Status = "law-buff";
    });
    var skill = N("event", 40, 40, n => { n.Event = "skill"; n.Who = "active"; n.Name = "施放战技"; });
    var reset = N("resetStacks", 300, 40, n => { n.Stack = "law"; n.Name = "清空层数"; });
    var buff = N("buff", 560, 40, n => {
      n.Key = "law-buff"; n.BuffKind = "stat"; n.Stat = "em"; n.Duration = 1200; n.Hitlag = true;
      n.Name = "炬中法度 · 精通";
    });
    var refine = N("refine", 300, 200, n => { n.Num = 3; n.Name = "精炼 +3"; });
    var add = N("add", 820, 200);
    var twelve = N("constant", 560, 200, n => { n.Value = 12; n.Name = "12"; });
    var sixStack = N("multiply", 820, 320);
    var count = N("stackCount", 300, 320, n => n.Stack = "law");
    var six = N("constant", 560, 320, n => { n.Value = 6; n.Name = "6"; });
    var scale = N("multiply", 1080, 200);
    var reaction = N("event", 40, 480, n => { n.Event = "reaction"; n.Who = "any"; n.Name = "触发反应"; });
    var enough = N("condition", 300, 480, n => {
      n.Check = "stacksBelow"; n.Stack = "law"; n.Num = 3; n.Name = "层数少于 3";
    });
    var active = N("condition", 560, 480, n => {
      n.Check = "status"; n.Status = "law-buff"; n.Name = "炬中法度生效";
    });
    var addStack = N("addStack", 820, 480, n => { n.Stack = "law"; n.Name = "增加层数"; });

    // Both bonuses scale with refinement. The attack modifier reads the
    // current number of active layers at the time of each Stellar-Conduct hit.
    var cdRate = N("constant", 40, 690, n => { n.Value = 0.06; n.Name = "每阶 6%"; });
    var cdScale = N("multiply", 300, 690);
    var cd = N("buff", 560, 690, n => {
      n.Key = "cd"; n.Stat = "cd"; n.Name = "常驻暴击伤害";
    });
    var starRate = N("constant", 40, 860, n => { n.Value = 0.03; n.Name = "每阶每层 3%"; });
    var starScale = N("multiply", 300, 860);
    var starTotal = N("multiply", 560, 860);
    var star = N("buff", 820, 860, n => {
      n.Key = "stellar"; n.BuffKind = "attack"; n.Stat = "cd"; n.Tags = "stellarconduct";
      n.Status = "polestar-field"; n.Name = "辉映·星超导暴击伤害";
    });
    L(refine, "value", cdScale, "a");
    L(cdRate, "value", cdScale, "b");
    L(cdScale, "product", cd, "value");
    L(refine, "value", starScale, "a");
    L(starRate, "value", starScale, "b");
    L(starScale, "product", starTotal, "a");
    L(count, "value", starTotal, "b");
    L(starTotal, "product", star, "value");

    L(skill, "then", reset, "in");
    L(reset, "then", buff, "in");
    L(refine, "value", scale, "a");
    L(add, "sum", scale, "b");
    L(twelve, "value", add, "a");
    L(sixStack, "product", add, "b");
    L(count, "value", sixStack, "a");
    L(six, "value", sixStack, "b");
    L(scale, "product", buff, "value");
    L(reaction, "then", enough, "in");
    L(enough, "then", active, "in");
    L(active, "then", addStack, "in");
    return doc;
  }

  public static BlueprintDoc SandroneCharge() => new() {
    Id = Blueprint.NewObjectId(), Name = "模板 · 桑多涅重击", Kind = "character",
    Ability = new CharacterAbility()
  };

  public static BlueprintDoc Flower() {
    var doc = new BlueprintDoc { Id = Blueprint.NewObjectId(), Name = "模板 · 乐园遗落之花", Kind = "set" };
    BlueprintNode N(string type, double x, double y, Action<BlueprintNode> configure = null) {
      var node = new BlueprintNode { Id = Blueprint.NewNodeId(), Type = type, X = x, Y = y };
      configure?.Invoke(node);
      doc.Nodes.Add(node);
      return node;
    }
    void L(BlueprintNode from, string port, BlueprintNode to, string target) =>
      doc.Links.Add(new BlueprintLink { Id = Blueprint.NewLinkId(), From = new(from.Id, port), To = new(to.Id, target) });

    N("buff", 40, 40, n => {
      n.Key = "2pc"; n.BuffKind = "stat"; n.Stat = "em"; n.Value = 80; n.SetCount = 2; n.Name = "2 件套 精通 +80";
    });
    N("buff", 40, 180, n => {
      n.Key = "4pc"; n.BuffKind = "react"; n.Tags = "bloom,hyperbloom,burgeon";
      n.Value = 0.4; n.SetCount = 4; n.Name = "4 件套 绽放 +40%";
    });
    var stack = N("stackGroup", 40, 320, n => {
      n.Key = "flower"; n.Name = "乐园遗落之花"; n.Max = 4; n.Duration = 600; n.Rotate = true; n.ICD = 60;
    });
    var stackBuff = N("buff", 380, 320, n => {
      n.Key = "stack"; n.BuffKind = "react"; n.Tags = "bloom,hyperbloom,burgeon";
      n.Value = 0.1; n.Duration = 600; n.Hitlag = true; n.Name = "每层绽放 +10%";
    });
    N("buff", 380, 180, n => {
      n.Key = "4pc-lunar"; n.BuffKind = "react"; n.Tags = "lunarbloom";
      n.Value = 0.1; n.SetCount = 4; n.Name = "4 件套 月绽放 +10%";
    });
    var lunar = N("buff", 720, 320, n => {
      n.Key = "stack-lunar"; n.BuffKind = "react"; n.Tags = "lunarbloom";
      n.Value = 0.025; n.Duration = 600; n.Hitlag = true; n.Name = "每层月绽放 +2.5%";
    });
    L(stack, "added", stackBuff, "in");
    L(stackBuff, "then", lunar, "in");
    int y = 500;
    foreach (var (key, name) in new[] { ("bloom","绽放"), ("hyperbloom","超绽放"),
                                         ("burgeon","烈绽放"), ("lunarbloom","月绽放") }) {
      var trigger = N("event", 40, y, n => { n.Event = key; n.Name = name; });
      var gate = N("condition", 380, y, n => {
        n.Check = "setCount"; n.Num = 4; n.Name = "至少 4 件";
      });
      var add = N("addStack", 720, y, n => { n.Stack = "flower"; n.Name = "加层"; });
      L(trigger, "then", gate, "in");
      L(gate, "then", add, "in");
      y += 150;
    }
    return doc;
  }
}
