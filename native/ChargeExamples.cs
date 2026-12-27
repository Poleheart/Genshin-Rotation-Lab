namespace Rotation;

// These templates use the same nodes and serialization as a user graph.
// The engine publishes the original application time and keeps action timing.
static class ChargeExamples {
 internal static BlueprintDoc Quill()=>Build(true);
 internal static BlueprintDoc Banner()=>Build(false);
 static BlueprintDoc Build(bool ice){
   var id=ice?"shenhe.quill":"yunjin.banner";
   var d=new BlueprintDoc{Kind="modifier",Id=Blueprint.NewObjectId(),Name=ice?"申鹤 · 冰翎（按次）":"云堇 · 飞云旗阵（按次）"};
   BlueprintNode N(string k,string t,string name,int i,int y){
     var n=new BlueprintNode{Id=k,Type=t,Name=name,X=36+i*340,Y=36+y};
     d.Nodes.Add(n);return n;
   }
   void L(string a,string output,string b,string input)=>BuffClosure.Link(d,a,output,b,input);
   void V(string from,string to,string input="value")=>L(from,"value",to,input);
   void Join(string k,string op,string title,int x,int y,string a,string b){
      N(k,op,title,x,y);V(a,k,"a");V(b,k,"b");
   }
   void Tag(string name,string key,string title,int y)=>N(name,"eventTag",title,0,y).HitTag=key;
   void Stat(string k,string field,string name,int y){
      var n=N(k,"property",name,2,y);n.Text=field;L("provider","object",k,"object");
   }
   // Trigger and recipients are separate. The source test prevents one
   // provider from responding to a different character's activation.
   N("event","listen","授予按次效果",0,0).Signal=SharedNodes.Native["core.effectGrant"].Copy();
   N("mine","property","来源是持有者",1,0).Text="isSelf";
   L("event","source","mine","object");
   N("key","eventKey",ice?"冰翎":"飞云旗阵",1,140).Key=id;
   Join("own","and","本角色的授予",2,80,"mine","key");
   N("eligible","equipBranch","检查授予来源",3,0);
   L("event","then","eligible","in");V("own","eligible","test");
   if(ice){
      N("mode","equipBranch","长按或点按",4,0);
      L("eligible","then","mode","in");L("event","field.hold","mode","test");
   }
   N("team","objects","选择受益角色",6,0).Text="team";
   N("self","objects","提供者",0,345).Text="self";
   N("provider","sampleObject","采样持有者",1,345);
   L("self","objects","provider","objects");
   Stat("stat",ice?"atk":"def",ice?"实时攻击力":"实时防御力",325);
   Stat("level",ice?"skill":"burst",ice?"战技等级索引":"爆发等级索引",475);
   var values=N("table","values","天赋倍率表",3,475);values.Text="index";
   values.Table=ice?
    [.45656,.490802,.525044,.5707,.604942,.639184,.68484,.730496,.776152,.821808,.867464,.91312,.97019,1.02726,1.08433]:
    [.3216,.34572,.36984,.402,.42612,.45024,.4824,.51456,.54672,.57888,.61104,.6432,.6834,.7236,.7638];
   V("level","table","index");
   N("amount","multiply",ice?"冰翎附加值":"飞云旗阵附加值",5,330);
   V("stat","amount","a");
   if(ice){
     V("table","amount","b");
     Tag("normal","normal","普通攻击",735);
     Tag("charge","charge","重击",865);
     Join("nOrC","or","普攻或重击",1,780,"normal","charge");
     Stat("cons","cons","申鹤命之座",635);
     N("threshold","constant","六命",2,778).Value=6;
     Join("c6","ge","已解锁六命",3,660,"cons","threshold");
     Join("exempt","and","六命免扣",5,690,"nOrC","c6");
     Tag("skill","skill","元素战技",1020);
     Tag("hold","hold","长按战技",1150);
     Join("either","or","两种战技",1,1065,"skill","hold");
     Tag("burst","burst","元素爆发",1280);
     Tag("plunge","plunge","下落攻击",1410);
     Join("rest","or","爆发或下落",1,1320,"burst","plunge");
     Join("other","or","其余允许类型",2,1180,"either","rest");
     Join("any","or","冰翎适用类型",3,1000,"nOrC","other");
     N("cryo","eventElement","冰元素伤害",3,1200).Element="cryo";
     Join("gate","and","冰翎适用命中",5,1040,"any","cryo");
   }else{
     Stat("asc","asc","云堇突破阶段",730);
     N("a4","constant","突破阶段四",2,880).Value=4;
     Join("unlocked","ge","固有天赋生效",3,755,"asc","a4");
     N("party","objects","统计队伍",0,1075).Text="team";
     var types=N("types","summarize","元素类型数",1,1075);types.Text="distinct";types.Key="element";
     L("party","objects","types","objects");
     var passive=N("passive","values","莫从恒蹊",2,1075);passive.Text="index";
     double each=.025;passive.Table=[0,each,2*each,3*each,.115];V("types","passive","index");
     N("zero","constant","未解锁",2,1240).Value=0;
     N("bonus","select","固有天赋倍率",3,1010);
     V("unlocked","bonus","test");V("passive","bonus","yes");V("zero","bonus","no");
     Join("factor","add","合计倍率",4,510,"table","bonus");
     L("factor","sum","amount","b");
     N("gate","eventTag","仅普通攻击",5,660).HitTag="normal";
   }

   void Grant(string k,string label,string outlet,int y,int limit,int duration){
      var provider=N("port"+k,"ruleEffect",label+" · "+limit+" 次",6,y);
      provider.Offer=new(){Native=id,Quota="uses",Limit=limit,Policy="hit",Unit="amount",Port="extra"};
      L("amount","product",provider.Id,"value");V("gate",provider.Id,"gate");
      if(ice)V("exempt",provider.Id,"free");
      var node=N(k,"createBuff",label+" · "+duration+" 帧",7,y);
      node.Key=k;node.Hitlag=true;node.IncludeEnd=true;node.Exclusive="active";node.Duration=duration;node.Max=1;
      node.Formula=BuffClosure.New();
      node.Formula.Links.Clear();
      BuffClosure.Link(node.Formula,"context","live.first","result","first");
      L(ice?"mode":"eligible",outlet,k,"in");
      L("team","objects",k,"objects");L(provider.Id,"effect",k,"first");
   }
   if(ice){Grant("held","长按冰翎","then",210,7,900);Grant("press","点按冰翎","else",635,5,600);}
   else Grant("banner","飞云旗阵","then",265,30,720);
   return d;
 }
}
