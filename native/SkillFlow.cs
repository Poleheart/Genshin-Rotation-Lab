namespace Rotation;

static class SkillFlow {
  internal static readonly Dictionary<string,string> Titles=new(){
    ["skillParam"]="动作参数",["skillClock"]="读取时钟与输入",["skillConsume"]="尝试消耗资源",["skillTransition"]="转换动作状态",
    ["skillCons"]="读取命之座",["skillActive"]="角色在场",["skillHeld"]="指定长按帧数",
    ["skillAfterHit"]="本击结算后执行",
    ["skillRepeat"]="重复执行",["skillHitRate"]="追加本击倍率",["skillHitTaken"]="修改本次受伤",["skillHitIgnore"]="追加本击无视防御",["skillHitFlat"]="追加本击基础伤害",["skillHitStat"]="追加本击快照属性",["skillMitigate"]="减免本次损失",["skillSurvive"]="致命保护",["skillControlGuard"]="抵抗控制",
    ["skillSequence"]="顺序执行",["skillTest"]="条件过滤",["skillDecide"]="布尔分支",["skillWrite"]="写入变量",
    ["skillDelay"]="延时执行",["skillEnd"]="立即结束施放",["skillPowerRules"]="功率过载条件"
  };
  internal static readonly string[] Scopes=["cast","owner","skill","recast","character","independent","independentCharacter","independentEnemy","contact","ownerCharacter"];
  internal static readonly string[] ScopeLabels=["本次施放","角色","角色 · 战技提前结算","直到重施 · 战斗帧","直到重施 · 角色帧","独立 · 战斗帧","独立 · 角色帧","独立 · 命中敌人帧","独立 · 接触检测帧","角色 · 可撤销 · 角色帧"];

  internal static (PortDef[] In,PortDef[] Out) Ports(string type){
    var exec=new PortDef("in","执行",PortType.Exec);
    var next=new PortDef("then","继续",PortType.Exec);
    var test=new PortDef("test","条件",PortType.Boolean,true);
    return type switch{
      "skillConsume"=>([exec],[new("then","成功",PortType.Exec),new("else","不足",PortType.Exec)]),
      "skillTransition"=>([exec],[]),
      "skillClock" or "skillParam"=>([],[new("value","值",PortType.Number)]),
      "skillCons"=>([],[new("value","命座层数",PortType.Number)]),
      "skillActive" or "skillHeld"=>([],[new("value","结果",PortType.Boolean)]),
      "skillRepeat"=>([exec,new("count","次数",PortType.Number)],[new("each","每次",PortType.Exec),next,new("value","本次序号",PortType.Number)]),
      "skillHitStat"=>([exec,new("value","属性增量",PortType.Number)],[new("then","已追加",PortType.Exec),new("else","无有效命中",PortType.Exec)]),
      "skillHitTaken"=>([exec,new("value","受到伤害变化",PortType.Number)],[new("then","已修改",PortType.Exec),new("else","无有效受击",PortType.Exec)]),
      "skillHitIgnore"=>([exec,new("value","无视防御比例",PortType.Number)],[new("then","已追加",PortType.Exec),new("else","无有效命中",PortType.Exec)]),
      "skillHitRate"=>([exec,new("value","倍率增量",PortType.Number)],[new("then","已追加",PortType.Exec),new("else","无有效命中",PortType.Exec)]),
      "skillAfterHit"=>([exec],[new("then","结算后",PortType.Exec),new("else","无有效命中",PortType.Exec)]),
      "skillHitFlat"=>([exec,new("value","基础伤害附加值",PortType.Number)],[new("then","已追加",PortType.Exec),new("else","无有效命中",PortType.Exec)]),
      "skillMitigate"=>([exec,new("value","减免比例",PortType.Number)],[next]),
      "skillSurvive"=>([exec,new("value","保护后生命值",PortType.Number),new("capacity","代偿上限",PortType.Number),new("payer","代偿召唤物",PortType.ObjectSlot),new("rate","代偿倍率",PortType.Number),new("grace","救援期限帧",PortType.Number)],
        [new("then","保护结算后",PortType.Exec),new("else","未触发",PortType.Exec),new("paid","实际代偿",PortType.Number)]),
      "skillControlGuard"=>([exec,new("slot","依附对象",PortType.ObjectSlot,true)],[next]),
      "skillSequence"=>([exec],[new("first","先执行",PortType.Exec),new("then","再执行",PortType.Exec)]),
      "skillTest"=>([exec,test],[next]),
      "skillDecide"=>([exec,test],[new("then","是",PortType.Exec),new("else","否",PortType.Exec)]),
      "skillWrite"=>([exec,new("value","新值",PortType.Number,true)],[next]),
      "skillDelay"=>([exec,new("landing","锁定落点",PortType.ObjectSet)],[next,new("due","到时执行",PortType.Exec)]),
      "skillEnd"=>([exec],[]),
      "skillPowerRules"=>([new("enter","进入",PortType.Boolean,true),new("leave","退出",PortType.Boolean,true)],[]),
      _=>throw new ArgumentException(type)
    };
  }

  // All operations remain editable through the timeline and group editors.
  internal static BlueprintDoc ControlExample(){
    var d=new BlueprintDoc{Kind="skill",Id=Blueprint.NewObjectId(),Name="时间轴 · 节点组控制",Ability=new()};
    d.Nodes.Add(new(){Id="wake",Name="开始后 50 帧",Type="skillEntry",Event="start",Num=50,X=30,Y=70});
    d.Nodes.Add(new(){Id="resume",Name="恢复时间轴",Type="skillTimeline",Text="resume",X=320,Y=70});
    BuffClosure.Link(d,"wake","then","resume","in");
    void Command(string op,string name,int value=0){
      var g=new BlueprintGroup{Id=op,Name=name};
      if(op=="pause"){
        g.Nodes.Add(new(){Id="count",Name="记一次",Type="skillAdd",Stack="shots",Value=1,X=20,Y=40});
        g.Links.Add(new(){Id="link",From=new("count","then"),To=new("control-"+op,"in")});
      }
      g.Nodes.Add(new(){Id="control-"+op,Name=name,Type="skillTimeline",Text=op,Value=value,X=310,Y=40});
      d.Groups.Add(g);
    }
    Command("pause","计数并暂停");Command("jump","跳至第 100 帧",100);Command("stop","停止时间轴");
    d.Tracks.Add(new(){Id="flow",Kind="heat",Name="组控制",Events={
      new(){Id="hold",Name="暂停",Frame=60,Group="pause"},
      new(){Id="seek",Name="跳转",Frame=65,Group="jump"},
      new(){Id="finish",Name="终止",Frame=116,Group="stop"}}});
    d.Tracks.Add(new(){Id="markers",Kind="heat",Name="本轮射线计数",Events={
      new(){Id="same",Name="同帧 +2",Frame=60,Stack="shots",Value=2},
      new(){Id="skip",Name="跳过 +40",Frame=66,Stack="shots",Value=40},
      new(){Id="land",Name="落点 +4",Frame=100,Stack="shots",Value=4},
      new(){Id="past",Name="停止后 +20",Frame=116,Stack="shots",Value=20}}});
    d.Tracks.Add(new(){Id="loop",Kind="period",Name="循环至 10",Events={
      new(){Id="repeat",Name="每 4 帧 +1",Phase="period",Frame=100,Duration=80,Interval=4,
        Stack="shots",Value=1,UntilVar="shots",UntilValue=10}}});
    return d;
  }
}
