namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode EnemiesIn(SkillCanvas g,string name,double radius,string center="player",int limit=0,double y=0)=>WithinRange(g,"enemies",name,radius,center,limit,y);
  static BlueprintNode WithinRange(SkillCanvas g,string group,string name,double radius,string center="player",int limit=0,double y=0){
    var filter=g.N("filterSet",name,n=>{n.Element="any";n.Text=center;n.Status="stable";n.Num=limit;n.Overlap=false;});
    var area=g.N("skillRange","取样区域",n=>{n.Text="circle";n.BoxW=radius;n.Num=0;n.OffsetY=y;});
    g.Wire(Members(g,group),filter,"input","objects");g.Wire(area,filter,"area","area");
    return filter;
  }
  static BlueprintNode Iterate(SkillCanvas g,BlueprintNode collection,string name){
    var each=g.N("forObjects",name);g.Wire(collection,each,"objects","objects");return each;
  }
  void FrostTargets(SkillCanvas root,StepData step){
    // Choose once before the first hit. Each request reads its own tracked
    // target's current position and performs a new overlap query on contact.
    FrostDeclarations(root,true);
    var pick=step.Hits[0].At-1;
    for(int i=0;i<step.Hits.Count;i++){
      var name="重击 · 第 "+(i+1)+" 段";
      var fire=root.Group("charge"+i,name);
      ActionHit(fire,name,step.Hits[i],"charge","重击",index:i);
    }
    var group=root.Cue("select","追踪重击目标",pick,false,"charged","重击 · 选敌");
    var anchor=Iterate(group,EnemiesIn(group,"选定首个范围内敌人",5,limit:1),"以首个目标为中心");
    BlueprintNode Append(BlueprintNode left,BlueprintNode right,string label){
      var both=group.N("combineSet",label,n=>n.Text="union");
      group.Wire(left,both,"left","objects");group.Wire(right,both,"right","objects");return both;
    }
    var enemies=Append(Members(group,"current"),EnemiesIn(group,"锚点周围的敌人",4,"current"),"首个敌人优先，按编号去重");
    var objects=WithinRange(group,"enemyGadgets","范围内可选取的战斗物件",4,"current");
    var targets=Iterate(group,Append(enemies,objects,"敌人不足时补充物件"),"按顺序锁定目标");
    group.Wire(anchor,targets,"in","each");
    BlueprintNode shot=null;
    for(int i=step.Hits.Count-1;i>=0;i--){
      var timer=group.Timer(step.Hits[i].At-pick,"第 "+(i+1)+" 段斩击",group.Invoke("charge"+i),"independent");
      shot=shot==null?timer:Seq(group,timer,shot);
    }
    var fits=group.N("lt","共锁定至多五个目标");group.Wire(targets,fits,"a","index");group.Data(group.Const(5),fits,"b");
    group.Wire(targets,If(group,fits,"未超过五个目标",shot),"in","each");
  }
}
