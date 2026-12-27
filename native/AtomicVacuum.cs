namespace Rotation;

sealed partial class AtomicActors {
  // Build plain selection, algebra and motion nodes. The only write is one
  // bounded displacement. An editor may replace any part of the speed law.
  readonly record struct VacuumForce(BlueprintNode Strength,BlueprintNode Decay,BlueprintNode Reverse,BlueprintNode Allowed,BlueprintNode Inner=null);
  static BlueprintNode Vacuum(SkillCanvas g,string title,int first,BlueprintNode frames,
    BlueprintNode x,BlueprintNode y,double radius,BlueprintNode inner,
    Func<BlueprintNode,BlueprintNode,VacuumForce> force,bool gadgets=true,BlueprintNode tick=null,bool reverse=false,bool stormEye=false){
    var clock=g.N("skillCycle",title,n=>{n.Text="replace";n.Num=1;n.Delay=first;n.Max=60;n.Duration=0;});
    g.Data(frames,clock,"count");
    var ordinal=g.N("add","第几次牵引");g.Wire(clock,ordinal,"a","ticks");g.Data(g.Const(0),ordinal,"b");
    var candidates=Members(g,"enemies");
    if(gadgets){
      var all=g.N("combineSet","敌人与可牵引物体",n=>n.Text="union");
      g.Wire(candidates,all,"left","objects");Target(g,all,"gadgets","right");candidates=all;
    }
    var rad=g.Const(radius,"牵引半径（米）");
    var area=g.N("skillRange","以牵引中心为圆心",n=>{n.Text="circle";n.BoxW=radius;n.Num=0;});
    g.Data(rad,area,"width");g.Data(x,area,"offsetX");g.Data(y,area,"offsetY");
    var inside=g.N("filterSet","筛选范围内的对象",n=>{n.Text="fixed";n.Status="stable";n.Element="any";n.Overlap=false;});
    g.Wire(candidates,inside,"input","objects");g.Wire(area,inside,"area","area");
    var each=Iterate(g,inside,"按目标重量与距离分别结算");
    var w=Property(g,each,stormEye?"vortexWeight":"pullWeight","object");
    var f=force(w,ordinal);
    inner=f.Inner??inner;
    BlueprintNode Square(BlueprintNode n)=>g.Op("multiply",n,n);
    var dx=g.Op("subtract",Property(g,each,"x","object"),x);
    var dy=g.Op("subtract",Property(g,each,"y","object"),y);
    var dist=g.Op("sqrt",g.Op("add",Square(dx),Square(dy)),null,"距风眼中心（米）");
    var able=g.Op("gt",w,g.Const(0),"排除固定目标");
    if(f.Allowed!=null)able=g.Op("and",able,f.Allowed,"满足重量与时间限制");
    var can=g.Op("and",able,g.Op("gt",dist,inner),"在停止半径以外");
    var m=g.Op("max",g.Const(50),g.Op("subtract",w,g.Const(14)),"有效重量");
    var u=g.Op("divide",dist,rad,"归一化距离");
    if(reverse)u=g.Op("subtract",g.Const(1),u,"由内向外增强");
    else if(f.Reverse!=null)u=g.Choose(f.Reverse,g.Op("subtract",g.Const(1),u),u,"反向衰减");
    var atten=g.Op("pow",g.Const(Math.E),Scale(g,g.Op("multiply",u,f.Decay),-.5),"距离衰减系数");
    var velocity=g.Op("divide",Scale(g,g.Op("multiply",atten,f.Strength),5000),Square(m),"每秒牵引距离");
    var step=g.Op("min",g.Op("subtract",dist,inner),g.Op("divide",velocity,g.Const(60,"每秒战斗帧数")),"到内圈停止");
    var move=g.N("skillPull","向风眼移动一步");
    Target(g,move,"current");g.Data(x,move,"x");g.Data(y,move,"y");g.Data(step,move);
    g.Wire(each,If(g,can,"目标可被牵引",move),"in","each");g.Wire(clock,tick==null?each:Seq(g,tick,each),"in","pulse");
    return clock;
  }
  static BlueprintNode FacingPoint(SkillCanvas g,string axis,double distance){
    var e=new AtomicEffects(g);
    return g.Op("add",e.ActiveStat(axis,SharedNodes.Properties[axis]),Scale(g,e.ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]),distance),"角色前方的"+SharedNodes.Properties[axis]);
  }
  static BlueprintNode WindCoordinate(SkillCanvas g,BlueprintNode objects,string axis){
    var q=g.N("summarize","读取"+SharedNodes.Properties[axis],n=>{n.Text="max";n.Key=axis;});
    g.Wire(objects,q,"objects","objects");return q;
  }
  // Skill variables clamp at zero. Storing the positive and negative parts
  // separately keeps the exact coordinate even on the edge of a hit area.
  static void CastAnchor(SkillCanvas root,string key,bool perCast=true,bool shared=false){
    foreach(var axis in new[]{"X","Y","−X","−Y"})root.Resource(key+axis,10000,0,shared,perCast).Real=true;
  }
  static BlueprintNode CastPoint(SkillCanvas g,string key,string axis)=>
    g.Op("subtract",g.Get(key+axis),g.Get(key+"−"+axis),"施放时的 "+axis);
  static BlueprintNode StoreCastPoint(SkillCanvas g,string key,BlueprintNode x,BlueprintNode y){
    BlueprintNode Save(string axis,BlueprintNode value)=>Steps(g,
      g.Write(key+axis,g.Op("max",value,g.Const(0))),
      g.Write(key+"−"+axis,g.Op("max",Scale(g,value,-1),g.Const(0))));
    return Seq(g,Save("X",x),Save("Y",y));
  }
}
