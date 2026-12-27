namespace Rotation;

// Author all five execution chains independently from the legacy skillHit graph.
// Resource inputs use the engine's existing 1/10 power unit.
static class ChargeRebuild {
  internal static BlueprintDoc Create(){
    var d=new BlueprintDoc{Kind="skill",Id=Blueprint.NewObjectId(),Name="桑多涅重击 · 分离命中",Ability=new()};
    BlueprintNode N(string type,string name,int col,int y){
      var n=new BlueprintNode{Id=Blueprint.NewNodeId(),Type=type,Name=name,X=40+285*col,Y=y};
      SkillImpact.Init(n);
      d.Nodes.Add(n);
      return n;
    }
    void Wire(BlueprintNode a,BlueprintNode b,string input="in",string output="then")=>
      BuffClosure.Link(d,a.Id,output,b.Id,input);
    int column=0;
    foreach(var (key,name,max) in new[]{("decode","解算功率 ×10",1000),("fagio","当前模式",2),("shots","本轮射线",64),("casting","施放中",1)}){
      var v=N("skillVar",name,column++,30);v.Key=key;v.Max=max;
    }
    BlueprintNode Read(string key,string label,int col,int y){
      var node=N("varGet",label,col,y);node.Stack=key;return node;
    }
    BlueprintNode K(int value,string name,int col,int y){
      var node=N("constant",name,col,y);node.Value=value;return node;
    }
    void Data(BlueprintNode source,BlueprintNode target,string port="value")=>
      Wire(source,target,port,source.Type=="add"?"sum":"value");
    BlueprintNode Compare(string op,string label,int col,int y,BlueprintNode a,BlueprintNode b){
      var node=N(op,label,col,y);Data(a,node,"a");Data(b,node,"b");return node;
    }
    var policy=N("skillPowerRules","功率过载条件",7,95);
    var power=Read("decode","解算功率",5,125);
    Data(Compare("ge","进入过载",6,30,power,K(995,"进入阈值",5,25)),policy,"enter");
    Data(Compare("le","退出过载",6,195,power,K(500,"退出阈值",5,230)),policy,"leave");

    BlueprintNode Entry(int y,int delay,int every,string name,bool overdrive=false,bool global=false){
      var start=N("skillEntry",name,0,y);start.Event=global?"global":"start";start.Num=delay;
      var guard=N("skillTest",global?"空闲":overdrive?"过载":"解码中",2,y);
      Wire(start,guard);
      var mode=Compare("eq","当前模式匹配",1,y+115,Read("fagio","当前模式",0,y+110),
        K(global?0:overdrive?2:1,"目标模式",0,y+210));
      if(global){
        var idle=Compare("eq","未在施放",1,y+345,Read("casting","施放中",0,y+320),K(0,"空闲",0,y+420));
        mode=Compare("and","同时满足",2,y+250,mode,idle);
      }
      Data(mode,guard,"test");
      var period=N("skillPeriod",every==0?"扫射间隔序列":$"每 {every} 帧",3,y);
      period.Num=every;period.Overdrive=overdrive;
      if(every==0)period.Text=string.Join(",",d.Ability.SweepIntervals);
      Wire(guard,period);
      return period;
    }
    BlueprintNode Delta(BlueprintNode prior,int y,string name,int normal,int alternate,bool cooling=false){
      var write=N("skillWrite",name,9,y);write.Stack="decode";Wire(prior,write);
      var select=N("select",cooling?"在场 / 后台":"按命座取值",6,y+220);
      var test=cooling?N("skillActive","角色在场",5,y+150):
        Compare("ge","至少一命",5,y+155,N("skillCons","命之座",4,y+160),K(1,"一命",4,y+255));
      Data(test,select,"test");
      Data(K(normal,cooling?"在场":"零命",5,y+285),select,cooling?"yes":"no");
      Data(K(alternate,cooling?"后台":"一命",5,y+385),select,cooling?"no":"yes");
      var sum=Compare("add","当前功率 + 变化量",7,y+130,Read("decode","当前功率",6,y+100),select);
      var clamp=N("clamp","功率范围",8,y+120);
      Data(sum,clamp,"a");Data(K(0,"下限",7,y+265),clamp,"b");Data(K(1000,"上限",7,y+365),clamp,"c");
      Data(clamp,write);
      return write;
    }
    BlueprintNode Contact(BlueprintNode period,int y,string name,string source,bool beam=false,int delay=0,bool overdrive=false){
      double length=SandroneBlueprint.ShotLength(beam,overdrive);
      var area=N("skillRange",$"矩形 {SandroneBlueprint.ShotWidth} × {length}",2,y+125);
      area.Text="box";area.BoxW=SandroneBlueprint.ShotWidth;area.BoxL=length;area.OffsetY=SandroneBlueprint.ShotOffsetY;
      var probe=N("skillProbe","范围内敌人",3,y+125);Wire(area,probe,"area","area");
      // The range now includes shape, dimensions, offsets and target limit.
      // Lay out the contact rows from the visible socket counts.
      int Below(params BlueprintNode[] row)=>(int)Math.Ceiling(row.Max(n=>n.Y+Blueprint.NodeHeight(n)))+18;
      int valueRow=Below(area,probe);
      var table=N("talent",name+"倍率",2,valueRow);table.Table=new(beam?d.Ability.BeamMult:d.Ability.SweepMult);
      var damage=N("skillDamage",name,3,valueRow);
      damage.Text=source;damage.Delay=delay;damage.Beam=beam;damage.Element="cryo";damage.HitTag="charge";damage.Value=0;
      Wire(table,damage,"value","value");
      var aura=N("skillAura",beam?"射线附着":"扫射附着",3,Below(damage));
      aura.Key=beam?"beam":"sweep";aura.ICD=beam?150:84;aura.TimerOnly=!beam;
      var hit=N("skillSubmit",name,4,y);
      Wire(period,hit);Wire(probe,hit,"probe","probe");Wire(damage,hit,"damage","damage");Wire(aura,hit,"aura","aura");
      return hit;
    }
    Delta(Entry(385,30,30,"常驻冷却",global:true),385,"降温",-25,-75,true);
    Delta(Entry(975,12,12,"升温起点"),975,"升温",32,16);
    const int y=1530;
    var beam=Contact(Entry(y,60,60,"射线起点"),y,"冷凝射线","Condensed Beam",true);
    var gain=Delta(beam,y,"射线功率",170,85);
    var shots=N("skillWrite","累计射线",10,y);shots.Stack="shots";Wire(gain,shots);
    Data(Compare("add","射线数 + 1",9,y+190,Read("shots","已发射线",8,y+280),K(1,"本次射线",8,y+380)),shots);
    var last=N("skillTest","到达末束",11,y);Wire(shots,last);
    Data(Compare("ge","已达束数上限",10,y+310,Read("shots","更新后束数",9,y+340),
      Read("maxBeams","本轮上限",9,y+440)),last,"test");

    var order=N("skillSequence","末束结算",12,y);Wire(last,order);
    var below=N("skillTest","尚未补满",13,y-220);Wire(order,below,"in","first");
    Data(Compare("lt","低于上限",12,y-245,Read("decode","当前功率",11,y-345),K(1000,"上限",11,y-235)),below,"test");
    var timer=N("skillDelay","延时补满",14,y-220);timer.Text="skill";timer.Key="power";timer.Num=15;Wire(below,timer);
    var cap=N("skillWrite","补满解算功率",15,y-145);cap.Stack="decode";Wire(timer,cap,"in","due");
    Data(K(1000,"补满值",14,y-65),cap);
    var held=N("skillDecide","保持长按",13,y+75);Wire(order,held);
    Data(N("skillHeld","指定长按帧数",12,y+180),held,"test");
    var delay=N("skillDelay","收尾延迟",14,y+155);delay.Text="cast";delay.Num=1;Wire(held,delay,"in","else");
    Wire(delay,N("skillEnd","结束重击",15,y+245),"in","due");
    int NextBand()=>(int)Math.Ceiling(d.Nodes.Max(n=>n.Y+Blueprint.NodeHeight(n)))+60;
    int sweep=NextBand();
    Contact(Entry(sweep,0,0,"扫射起点"),sweep,"扫射","Sweeping Fire");
    int drive=NextBand();
    Contact(Entry(drive,0,24,"过载起点",overdrive:true),drive,"过载扫射","Power Overdrive",delay:10,overdrive:true);
    return d;
  }
}
