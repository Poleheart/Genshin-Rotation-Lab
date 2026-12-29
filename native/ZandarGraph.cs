namespace Rotation;

static partial class EnemyGraph {
 // Authoring helpers only. All switches, thresholds, costs and attacks are
 // ordinary enemy nodes in the published document.
 internal static BlueprintDoc LogicTrial(){
   var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Name="来古士 · 改编",Kind="enemy"};
   const string buds="本轮生成",exits="有效退场",power="毁灭强化";
   const string titan="titan",tide="tide";
   int y=40;
   BlueprintNode N(string id,string type,string title,int col,int dy=0,double? value=null){
     var n=new BlueprintNode{Id=id,Name=title,Type=type,X=28+col*308,Y=y+dy};
     Init(n);n.Name=title;if(value!=null)n.Value=value.Value;
     d.Nodes.Add(n);return n;
   }
   void Wire(BlueprintNode a,BlueprintNode b,string output="then",string input="in")=>
     d.Links.Add(new(){Id="l_"+d.Links.Count,From=new(a.Id,output),To=new(b.Id,input)});
   void Chain(params BlueprintNode[] seq){for(int i=1;i<seq.Length;i++)Wire(seq[i-1],seq[i]);}
   BlueprintNode At(string id,string type,string title,int form,int first=0,int interval=0,string tag=""){
     var n=N(id,type,title,0);n.Num=form;n.Value=first;n.Delay=interval;n.Key=tag;return n;
   }
   BlueprintNode Form(string id,int col,int form)=>N(id,"enemyForm",form==1?"演化形态":"论证形态",col,0,form);
   BlueprintNode Cell(string id,string name,int col,int dy=0,string type="enemyCounter",int val=0){
     var n=N(id,type,name,col,dy,val);n.Key=name;return n;
   }
   BlueprintNode Wave(string id,int col,bool initial){
     var n=N(id,"enemySpawn",initial?"泰坦眷属":"黑潮造物",col,0,initial?22000:16500);
     n.Key=initial?titan:tide;n.Num=initial?2:4;n.Max=4;n.OffsetX=1.3;n.OffsetY=0;return n;
   }
   void Advance(string id,string type,string title,string tag,bool birth){
     string key=birth?buds:exits;
     var root=At(id,type,title,birth?1:2,tag:tag);
     var add=Cell(id+"Add",key,1,0,"enemyAdd",1);
     var test=N(id+"Check","enemyRequire","达到阈值",3);
     Chain(root,add,test,Form(id+"Next",4,birth?2:1));
     var threshold=N(id+"Test","ge","计数达到阈值",2,154);
     Wire(Cell(id+"Count",key,1,154),threshold,"value","a");
     Wire(Cell(id+"Target",birth?"生成阈值":"退场阈值",1,265),threshold,"value","b");
     Wire(threshold,test,"value","value");
     y+=410;
   }
   void Mark(string id,int stage,int first){
     var entry=At(id,"enemyClock","二律背反 · 周期",stage,first,240);
     var grant=N(id+"Grant","enemyPermit","二律背反",1,0,120);
     grant.Num=stage;grant.Flat=.50;Wire(entry,grant);y+=242;
   }
   N("profile","enemyProfile","生命值上限",0,0,3000000);
   y+=150;
   // All causes of a transition share one threshold, including allied summons.
   var births=Cell("setBirths","生成阈值",1,0,"enemySet",4);
   var losses=Cell("setExits","退场阈值",2,0,"enemySet",10);
   Chain(N("start","enemyStart","战斗开始",0),births,losses,Form("init",3,1));
   Wire(N("bornLimit","input","演化 · 生成阈值",0,166,4),births,"value","value");
   Wire(N("killLimit","input","论证 · 退场阈值",1,166,10),losses,"value","value");y+=330;
   Chain(At("evolution","enemyEnter","演化 · 重新计数",1),N("clearA","enemyWithdraw","清空旧增援",1),
     Cell("resetA",buds,2,0,"enemySet"),Cell("resetPower",power,3,0,"enemySet"));y+=183;
   Chain(At("attempt","enemyClock","演化 · 召集眷属",1,120,180),Wave("titans",1,true));y+=290;
   Mark("markA",1,60);
   Advance("born","enemyArrival","泰坦眷属登场",titan,true);
   Advance("memory","enemyMemoryBorn","忆灵登场","",true);
   Chain(At("deduction","enemyEnter","论证 · 转化增援",2),N("clearB","enemyWithdraw","撤回眷属",1),
     Cell("resetB",exits,2,0,"enemySet"),Wave("creatures",3,false));y+=290;
   Chain(At("maintain","enemyClock","论证 · 补齐空位",2,1,1),Wave("renew",1,false));y+=290;
   foreach(int frame in new[]{60,90}){
     string id="tide"+frame;
     Chain(At(id,"enemyUnitClock","黑潮 · 第 "+(frame==60?1:2)+" 击",2,frame,180,tide),
       N(id+"Hit","enemyStrike","黑潮 · 连击",1,0,350));y+=245;
   }
   Mark("markB",2,30);
   Chain(At("growth","enemyClock","毁灭论证",2,120,120),Cell("empower",power,1,0,"enemyAdd",1));y+=235;
   Advance("kill","enemyDefeat","黑潮造物被击败",tide,false);
   Advance("vanish","enemyMemoryEnd","忆灵正常退场","",false);
   Advance("fall","enemyFall","队员倒下","",false);
   var depart=At("depart","enemyDepart","论证 · 返回前",2);
   var split=N("solve","enemySplit","求解 · 第一因之果",3);
   var control=N("bind","enemyControl","纠缠",4,0,45);
   Chain(depart,split,control);
   var count=Cell("stacks",power,0,207);
   var bonus=N("perStack","multiply","每层追加",1,207);
   Wire(count,bonus,"value","a");
   Wire(N("extra","input","每层追加值",0,340,1500),bonus,"value","b");
   var sum=N("total","add","本次总量",2,206);
   Wire(bonus,sum,"product","a");Wire(N("base","input","基础总量",1,390,6000),sum,"value","b");
   Wire(sum,split,"sum","value");Wire(Cell("locks",power,3,305),control,"value","count");y+=530;
   var change=At("switch","enemyChange","化形公式",0);
   var taken=N("taken","enemyTaken","受到伤害提高",3);Wire(change,taken);
   var rate=N("raise","add","同区相加",2,170);
   Wire(N("state","enemyRead","当前修正",0,180),rate,"taken","a");
   Wire(N("mult","input","每次提高",1,365,.50),rate,"value","b");Wire(rate,taken,"sum","value");
   EnemyArrangement.Generate(d.Nodes);
   return d;
 }
}
