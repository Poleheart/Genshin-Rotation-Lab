namespace Rotation;

// The same collection is consumed by a hit request and an event payload.
// These are authorable documents. None of the names are tested by the engine.
static class SignalExample {
 static SignalSchema Topic()=>new(){Id="frost.pulse",Name="霜印脉冲",Fields=[new(),new(){Id="caster",Unit="object"}]};
 static BlueprintNode Add(BlueprintDoc d,string id,string type,string label,int x,int y){
  BlueprintNode n=new(){Id=id,Type=type,Name=label,X=x,Y=y};
  SkillImpact.Init(n);
  d.Nodes.Add(n);return n;
 }
 static void Link(BlueprintDoc d,string from,string a,string to,string b)=>BuffClosure.Link(d,from,a,to,b);
 internal static BlueprintDoc Cast(){
  BlueprintDoc d=new(){Name="霜印 · 集合快照与广播",Id=Blueprint.NewObjectId(),Kind="skill",Ability=new()};
  Add(d,"cast","skillEntry","施放开始",22,30).Event="begin";
  Add(d,"enemies","objects","场上敌人",20,195).Text="enemies";
  Add(d,"area","skillRange","半径 8 米",20,328);
  var select=Add(d,"filter","filterSet","取最近的两名",332,195);
  select.Num=2;select.Status="distance";
  Add(d,"frozen","snapshotSet","命中候选快照",645,30);
  Add(d,"total","summarize","候选数量",970,254);
  Add(d,"team","objects","全队",646,375);
  Add(d,"owner","objects","施放者",332,535).Text="self";
  Add(d,"current","sampleObject","采样第一个对象",647,535);
  Add(d,"send","publish","发布 · 霜印脉冲",1300,30).Signal=Topic();
  Add(d,"contact","skillProbe","判定选中目标",1300,308);
  var hit=Add(d,"hit","skillDamage","冰 · 战技伤害",1300,464);
  hit.HitTag="skill";hit.Text="霜印 · 脉冲";hit.Value=1;
  Add(d,"submit","skillSubmit","提交一次",1620,32);
  void L(string a,string b,string c,string e)=>Link(d,a,b,c,e);
  L("cast","then","frozen","in");L("enemies","objects","filter","input");L("area","area","filter","area");
  L("filter","objects","frozen","input");L("frozen","objects","total","objects");L("frozen","then","send","in");
  L("owner","objects","current","objects");L("current","object","send","field.caster");L("total","value","send","field.amount");
  L("team","objects","send","objects");L("send","then","submit","in");L("contact","probe","submit","probe");
  L("frozen","objects","contact","objects");L("hit","damage","submit","damage");
  return d;
 }
 internal static BlueprintDoc Listener(){
  BlueprintDoc d=new(){Name="霜印 · 监听并授予全队",Id=Blueprint.NewObjectId(),Kind="modifier"};
  Add(d,"entry","listen","霜印脉冲",24,30).Signal=Topic();
  Add(d,"active","objects","场上角色",24,330).Text="active";
  Add(d,"includes","containsObject","施放者在场",362,170);
  Add(d,"guard","equipBranch","仅前台施放",684,30);
  Add(d,"members","objects","效果授予全队",1001,280);
  Add(d,"amount","input","每个目标 · 元素精通",350,507).Value=10;
  Add(d,"multiply","multiply","目标数 × 每份精通",685,411);
  Add(d,"effect","buffEffect","元素精通",1001,444).Stat="em";
  var buff=Add(d,"grant","createBuff","精通 · 120 帧",1320,33);
  buff.Key="霜印";buff.Duration=120;buff.Max=1;buff.Formula=BuffClosure.New();
  void L(string a,string b,string c,string e)=>Link(d,a,b,c,e);
  L("entry","then","guard","in");L("entry","field.caster","includes","object");L("active","objects","includes","objects");L("includes","value","guard","test");
  L("guard","then","grant","in");L("entry","field.amount","multiply","a");L("amount","value","multiply","b");
  L("multiply","product","effect","value");L("effect","effect","grant","first");L("members","objects","grant","objects");
  return d;
 }
 internal static BlueprintDoc Host(){
  BlueprintDoc d=new(){Name="共享端口 · 提供者",Id=Blueprint.NewObjectId(),Kind="modifier"};
  Add(d,"entry","listen","战斗开始",35,35).Signal=SharedNodes.Native["core.begin"].Copy();
  Add(d,"amount","input","初始精通",35,260).Value=5;
  Add(d,"effect","buffEffect","元素精通",360,260).Stat="em";
  var buff=Add(d,"grant","createBuff","常驻",702,35);
  buff.Key="储存";buff.Duration=0;buff.Max=1;buff.Formula=BuffClosure.New();
  Add(d,"export","exposeBuff","公开给 writer",1044,35).Binding=new(){Host="writer",Slot="first",Write=true};
  Link(d,"entry","then","grant","in");Link(d,"amount","value","effect","value");
  Link(d,"effect","effect","grant","first");Link(d,"grant","key","export","target");return d;
 }
 internal static BlueprintDoc Client(){
  BlueprintDoc d=new(){Name="共享端口 · 调用者",Id=Blueprint.NewObjectId(),Kind="modifier"};
  Add(d,"entry","listen","霜印脉冲",35,35).Signal=Topic();
  Add(d,"initial","sharedRead","读取存储值",35,331).Binding=new(){Host="reader",Slot="first"};
  Add(d,"amount","input","增量",35,465).Value=7;
  Add(d,"add","add","增加存储值",365,330);
  Add(d,"write","sharedWrite","写入公开端口",720,35).Binding=new(){Host="reader",Slot="first"};
  Link(d,"entry","then","write","in");Link(d,"initial","value","add","a");
  Link(d,"amount","value","add","b");Link(d,"add","sum","write","value");return d;
 }
 // A finite feedback loop, not a recursive call. Only this modifier's
 // endpoint receives its own message, and the timer captures that message.
 internal static BlueprintDoc Countdown(){
   BlueprintDoc d=new(){Name="有限回发 · 每 30 帧衰减",Id=Blueprint.NewObjectId(),Kind="modifier"};
   var e=new SignalSchema{Id="sample.countdown",Scope="group",Name="下一轮",Fields=[new(){Id="rounds"}]};
   Add(d,"begin","listen","战斗开始",28,24).Signal=SharedNodes.Native["core.begin"].Copy();
   Add(d,"rounds","input","起始轮数",28,215).Value=3;
   Add(d,"upper","constant","最多 16 轮",28,344).Value=16;
   Add(d,"cap","min","限制上限",356,223);
   Add(d,"count","floor","向下取整",678,222);
   Add(d,"number","toNumber","取整后的轮数",1008,222);
   Add(d,"start","publish","发布第一轮",1348,24).Signal=e.Copy();
   Add(d,"receive","listen","收到剩余轮数",28,539).Signal=e.Copy();
   Add(d,"zero","constant","终止值",28,819).Value=0;
   Add(d,"more","gt","还有下一轮",352,678);
   Add(d,"guard","equipBranch","到零停止",683,528);
   Add(d,"unit","input","每轮元素精通",28,1010).Value=10;
   Add(d,"multiply","multiply","剩余轮数 × 精通",354,935);
   Add(d,"effect","buffEffect","元素精通",680,937).Stat="em";
   var grant=Add(d,"grant","createBuff","本轮持续 30 帧",1016,528);
   grant.Key="本轮";grant.Duration=30;grant.Max=1;grant.Formula=BuffClosure.New();
   Add(d,"wait","timer","等 30 帧",1348,530).Delay=30;
   Add(d,"one","constant","每轮减 1",680,1132).Value=1;
   Add(d,"next","subtract","剩余轮数减一",1021,1049);
   Add(d,"post","publish","回发到本组",1675,528).Signal=e.Copy();
   void L(string a,string b,string c,string f)=>Link(d,a,b,c,f);
   L("begin","then","start","in");L("rounds","value","cap","a");L("upper","value","cap","b");
   L("cap","value","count","a");L("count","value","number","a");L("number","value","start","field.rounds");
   L("receive","then","guard","in");L("receive","field.rounds","more","a");L("zero","value","more","b");
   L("more","value","guard","test");L("guard","then","grant","in");L("receive","field.rounds","multiply","a");
   L("unit","value","multiply","b");L("multiply","product","effect","value");L("effect","effect","grant","first");
   L("grant","then","wait","in");L("wait","then","post","in");L("receive","field.rounds","next","a");
   L("one","value","next","b");L("next","value","post","field.rounds");
   return d;
 }
 internal static BlueprintDoc Temporary(){
  var d=Listener();d.Name="霜印 · 限时订阅与采样";
  var first=d.Nodes[0];first.PerCast=true;
  Add(d,"begin","listen","战斗开始",365,762).Signal=SharedNodes.Native["core.begin"].Copy();
  var start=Add(d,"subscription","startListener","监听 60 帧",687,731);start.Duration=60;
  Link(d,"begin","then","subscription","in");Link(d,"entry","listener","subscription","listener");
  var roll=Add(d,"roll","draw","按权重抽取",686,269);roll.Text="weight";roll.Table=[0,1,0];
  var values=Add(d,"table","values","加成表",336,482);values.Table=[3,30,90];
  d.Links.RemoveAll(l=>l.From.Node=="amount"||l.To.Node=="grant"&&l.To.Port=="in");
  d.Nodes.RemoveAll(n=>n.Id=="amount");
  Link(d,"guard","then","roll","in");Link(d,"roll","then","grant","in");
  Link(d,"roll","value","table","index");Link(d,"table","value","multiply","b");
  return d;
 }
}
