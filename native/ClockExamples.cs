namespace Rotation;

static partial class ObjectExamples {
  internal static BlueprintDoc ClockGroup(bool field){
    var d=Doc(field?"05B.1 · 领域与成员授予":"05B.1 · 召唤物与间隔序列");
    Add(d,"entry","skillEntry","战技起手",10,15).Event="begin";
    var call=ObjectGroups.Make(field,new(555,55),"clock");
    call.Id="create";ObjectGroups.Install(d,call);d.Nodes.Add(call);
    string S(string id)=>"socket.clock_"+id;
    Wire(d,"entry","then","create");
    Add(d,"slot","skillSlot",field?"领域槽":"召唤物槽",10,140).Key="tide";
    Wire(d,"slot","slot","create",S("slot"));
    call.Overrides["clock_duration"]=field?180:105;
    var timer=d.Groups[0].Nodes.Single(v=>v.Type=="skillCycle");
    if(field){
      Add(d,"candidates","objects","场上角色",10,268).Text="active";
      var shape=Add(d,"shape","menuValue","形状",-672,463);
      MenuCatalog.Configure(shape,MenuCatalog.Shape,"circle");
      var radius=Add(d,"radius","menuSelect","按形状取值",-345,596);
      MenuCatalog.Configure(radius,MenuCatalog.Shape);radius.Name="范围尺寸（米）";
      radius.Overrides=new(){{"circle",8},{"box",4},{"fan",10}};
      var area=Add(d,"area","skillRange","以创建点为中心",12,487);
      area.BoxL=7;area.Value=90;
      Wire(d,"shape","menu","area","shape");
      Wire(d,"shape","menu","radius","menu");
      Add(d,"shapeNumber","skillReadout","形状序号",-342,825);
      Wire(d,"shape","value","shapeNumber","value");
      Wire(d,"radius","value","area","width");
      Wire(d,"candidates","objects","create",S("objects"));Wire(d,"area","area","create",S("area"));
      var grant=Add(d,"grant","skillFieldGrant","圈内精通",836,40);
      grant.Text="stat";grant.Stat="em";grant.Key="圈内精通";grant.Value=100;
      Wire(d,"create",S("enter"),"grant");
      Add(d,"read","skillFieldRead","读取成员数",836,278);
      Add(d,"display","skillReadout","圈内人数",1184,540);
      Wire(d,"create",S("ref"),"read","slot");Wire(d,"read","members","display","value");
    }else{
      timer.Table=[15,25];
      Add(d,"first","input","首次延迟（帧）",10,294).Value=15;
      Wire(d,"first","value","create","arg.clock_first");
      Strike(d,"create",S("pulse"),"潮汐脉冲","hydro","skill",814,15);
      d.Nodes.First(x=>x.Id=="mult").Y=479;
      d.Nodes.First(x=>x.Id=="damage").Y=479;
      Add(d,"read","skillCycleRead","周期状态",388,465);
      Add(d,"display","skillReadout","脉冲次数",814,721);
      Wire(d,"create",S("cycle"),"read","slot");Wire(d,"read","ticks","display","value");
    }
    GroupInterface.Sync(d);
    return d;
  }
  internal static BlueprintDoc ShapeParameter(){
    var d=ClockGroup(true);
    d.Name="05B.1 · 从排轴选择领域形状";
    var n=d.Nodes.Single(n=>n.Id=="shape");
    n.Type="skillParam";n.Key="shape";n.Text="param";n.MenuId=MenuCatalog.Shape;
    n.ParameterHint="选择领域形状，尺寸随选项切换";
    return d;
  }
  internal static BlueprintDoc SelfAura(){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="weapon",Name="召唤物退场 · 圈内角色附着"};
    Add(d,"burst","listen","施放元素爆发",10,20).Signal=SharedNodes.Native["core.burst"].Copy();
    var clock=Add(d,"cycle","skillCycle","每 90 帧创建一次",360,20);
    clock.Duration=300;clock.Num=90;clock.Max=60;
    var field=ObjectGroups.Make(true,new(940,90),"zone");
    field.Id="field";ObjectGroups.Install(d,field);d.Nodes.Add(field);
    field.Overrides["zone_duration"]=120;
    field.Overrides["zone_interval"]=120;
    Add(d,"active","objects","场上角色",360,515).Text="active";
    Add(d,"area","skillRange","自爆范围",360,680).BoxW=2;
    Add(d,"summon","skillHost","等待退场",1178,50).Duration=60;
    Add(d,"members","skillMembers","爆炸时的圈内角色",1178,444);
    Add(d,"apply","skillSelfAura","退场时附着",1550,140);
    var drain=Add(d,"loss","skillDrain","按 M 关闭扣血",1930,354);
    drain.Who="active";drain.Value=1000;drain.Key="召唤物退场";
    Wire(d,"burst","then","cycle");
    Wire(d,"cycle","pulse","field");
    Wire(d,"active","objects","field","socket.zone_objects");
    Wire(d,"area","area","field","socket.zone_area");
    Wire(d,"field","then","summon");
    Wire(d,"field","socket.zone_ref","members","slot");
    Wire(d,"summon","finish","apply");
    Wire(d,"members","objects","apply","objects");
    Wire(d,"apply","then","loss");
    Wire(d,"members","objects","loss","objects");
    Add(d,"readAura","skillRead","场上角色 · 冰元素附着量",1178,680).Text="selfAura.cryo";
    Add(d,"watch","skillReadout","场上角色冰元素量 U",1550,680);
    Wire(d,"readAura","value","watch","value");
    GroupInterface.Sync(d);
    return d;
  }
  internal static BlueprintDoc Timer(){
    var d=Doc("05B.1 · 逐次加速");
    Add(d,"entry","skillEntry","战技起手",10,10).Event="begin";
    var timer=Add(d,"timer","skillCycle","逐次加速",745,10);timer.Max=6;timer.Duration=0;timer.Delay=15;
    Wire(d,"entry","then","timer");
    Add(d,"step","constant","每次减少 3 帧",10,280).Value=-3;
    Add(d,"speed","multiply","次数 × 递减量",350,140);
    var gap=Add(d,"base","skillParam","起始间隔帧",10,430);
    gap.Value=30;gap.Key="gap";gap.ParameterHint="基础间隔帧数，每次触发后减少 3 帧";
    Add(d,"delay","add","下次间隔",350,390);
    Wire(d,"timer","ticks","speed","a");Wire(d,"step","value","speed","b");
    Wire(d,"speed","product","delay","a");Wire(d,"base","value","delay","b");
    Wire(d,"delay","sum","timer","interval");
    Strike(d,"timer","pulse","周期伤害","hydro","skill",1100,12);
    d.Nodes.First(x=>x.Id=="mult").Y=488;
    d.Nodes.First(x=>x.Id=="damage").Y=488;
    return d;
  }
}
