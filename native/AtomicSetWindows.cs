namespace Rotation;

sealed partial class AtomicEffects {
  internal void Tenacity(){
    const string cd="命中触发间隔";
    var start=TimerStatus(cd,30);
    g.Wire(Own("damage",false,All(Tag("skill","hold"),Ready(cd))),start);
    var party=Timed(start,"全队攻击力",180,ModSignature.Panel,"atk%",Percent(20,"攻击力"),target:"team");
    ReplaceShared(party,"tom-4pc");
    var shield=Timed(party,"队伍护盾强效",180,ModSignature.Shield,"",Percent(30,"护盾强效"));
    shield.Hitlag=false;
    ReplaceShared(shield,"tom-4pc-shield");
  }
  internal void Galleries(){
    const string burst="爆发增益暂停",normal="普攻增益暂停";
    var na=Tag("normal");var q=Tag("burst");
    var empty=Op("eq",Actor("energy"),g.Const(0),"元素能量为零");
    var gate=Op("or",All(na,Ready(normal)),All(q,Ready(burst)),"本次攻击可以享受增益");
    Define(ModSignature.Attack,"dmg%",Percent(60,"伤害加成"),All(empty,gate));
    g.Wire(Own("damage",false,na),TimerStatus(burst,360));
    g.Wire(Own("damage",false,q),TimerStatus(normal,360));
  }
  internal void Scholar(){
    const string cd="回能间隔";
    var all=g.N("objects","全队",n=>n.Text="team");
    var loop=g.N("forObjects","逐一检查武器类型");
    g.Wire(all,loop,"objects","objects");
    g.Chain(Own("particle",true,Ready(cd)),TimerStatus(cd,180),loop);
    var weapon=FromEvent("weapon","当前队员武器",null,"current");
    var valid=g.N("equipBranch","弓或法器");
    g.Wire(loop,valid,"in","each");g.Data(WeaponIn(weapon,"BOW","CATALYST"),valid,"test");
    var restore=g.Cmd("skillEnergy","为当前队员回能","学士",value:Number(3,"回能点数"));
    g.Wire(g.N("objects","当前队员",n=>n.Text="current"),restore,"objects","objects");g.Wire(valid,restore);
  }
  internal void LongNight(){
    var twice=Number(2,"战技与重击层数");
    var once=Number(1,"下落攻击层数");
    BlueprintNode EventLayers(string title,BlueprintNode count,params string[] tags){
      string cd=title+"间隔";
      var repeat=g.N("skillRepeat","逐层创建 · "+title,n=>n.Num=1);
      g.Data(count,repeat,"count");
      g.Chain(Own("damage",true,All(Tag(tags),Ready(cd))),TimerStatus(cd,60),repeat);
      return repeat;
    }
    var def=Definition(ModSignature.Attack,"dmg%",Percent(15,"每层下落攻击增伤"),Tag("plunge"),false);
    var buff=Grant("下落攻击强化",360,5,("下落攻击增伤",def));
    foreach(var trigger in new[]{EventLayers("战技",twice,"skill","hold"),EventLayers("重击",twice,"charge"),EventLayers("下落攻击",once,"plunge")})
      g.Wire(trigger,buff,"in","each");
  }
  internal void Vermillion(){
    const string state="潜光",cd="生命损失间隔";
    var group=g.N("stackGroup","潜光强化",n=>{n.Key="light";n.Max=4;});
    var count=StackAccess(group,"stackCount","强化层数");
    var active=Op("gt",g.Query("status",state,"潜光剩余帧"),g.Const(0),"潜光生效中");
    var bonus=Op("multiply",Percent(10,"每层攻击力"),count,"叠层攻击力");
    var total=Op("add",Percent(8,"起始攻击力"),bonus,"攻击力加成");
    Define(ModSignature.Panel,"atk%",AsPercent(total),active,true);
    g.Chain(Own("burst",true),StackAccess(group,"resetStacks","重新施放清层"),TimerStatus(state,960));
    var room=Op("lt",count,g.Const(4),"未满层");
    var gate=All(active,All(room,Ready(cd)));
    var add=StackAccess(group,"addStack","生命值降低时获得一层");
    g.Wire(Own("drain",true,gate),add);
    g.Wire(Own("hurt",true,gate),add);
    g.Wire(add,TimerStatus(cd,48));
    g.Chain(Own("swapOut"),TimerStatus(state,0),StackAccess(group,"resetStacks","退场清层"));
  }
  internal void Reverie(){
    const string time="上次燃烧",cd="层数变化间隔",key="未竟的遐思";
    g.Resource(key,5,5,false);
    var layer=g.Get(key);
    var per=Op("multiply",layer,Percent(10,"每层伤害加成"),"总伤害加成");
    Define(ModSignature.Panel,"dmg%",AsPercent(per),null,true);
    var repeat=Repeating(30,"每半秒检查燃烧");
    var query=g.N("filterSet","周围的敌人",n=>{n.Text="player";n.Overlap=true;n.Status="stable";n.Element="any";});
    g.Wire(g.N("objects","存活敌人",n=>n.Text="enemies"),query,"input","objects");
    g.Wire(g.N("skillRange","检查范围",n=>{n.Text="circle";n.BoxW=8;}),query,"area","area");
    var sum=g.N("summarize","燃烧中的敌人数量",n=>{n.Text="sum";n.Key="burning";});
    g.Wire(query,sum,"objects","objects");
    var check=g.N("equipBranch","附近有敌人燃烧");
    g.Data(Op("gt",sum,g.Const(0),"检测到燃烧"),check,"test");
    g.Wire(repeat,check,"in","pulse");
    var wait=TimerStatus(time,360);wait.Hitlag=false;
    g.Wire(check,wait);
    var room=Op("lt",layer,g.Const(5),"尚可增加");
    var up=g.Add(key,1);
    g.Wire(Test(wait,All(room,Ready(cd)),"可以增层"),up);
    var down=g.N("equipBranch","超过六秒无燃烧且有剩余层数");
    g.Wire(check,down,"in","else");
    var remaining=Op("gt",layer,g.Const(0),"尚有层数");
    g.Data(All(remaining,All(Ready(time),Ready(cd))),down,"test");
    var first=TimerStatus(time,359);first.Hitlag=false;
    g.Wire(Listen("begin"),first);
    var reduce=g.Add(key,-1);
    var pause=TimerStatus(cd,60);pause.Hitlag=false;
    g.Chain(down,reduce,pause);g.Wire(up,pause);
    g.Observe("当前伤害加成层数",layer);
  }
}
