namespace Rotation;

sealed partial class AtomicActors {
  const int WaterClass=1;
  static string WaterSlot(int index)=>"源水之滴 · "+(index<6?"战技 ":"爆发 ")+(index%6+1);
  static BlueprintNode Disk(SkillCanvas g,string name,double min,double max)=>
    g.N("draw",name,n=>{n.Text="combatDisk";n.BoxW=min;n.BoxL=max;});
  static BlueprintNode SpawnWater(SkillCanvas g,int index,BlueprintNode point,BlueprintNode x,BlueprintNode y,int stride=3,Func<int,string> slotName=null){
    string Name(int slot)=>slotName?.Invoke(slot)??WaterSlot(slot);
    var shiftX=g.Op("add",point,x,"生成横偏移");
    var shiftY=g.N("add","生成纵偏移");g.Wire(point,shiftY,"a","y");g.Data(y,shiftY,"b");
    BlueprintNode Host(int slot){
      var name=Name(slot);
      var host=Slot(g,name,g.N("skillHost",name,n=>{n.Duration=878;n.Text="replace";n.ObjectClass=WaterClass;n.ShareClass=true;n.ScenePickup=true;}));
      g.Data(shiftX,host,"offsetX");g.Data(shiftY,host,"offsetY");
      return host;
    }
    if(slotName==null&&index>=6)return Steps(g,point,Host(index));
    var space=HatFlag(g,ReadHat(g,Name(index)),"alive","上一轮已消失");
    return Steps(g,point,If(g,space,"保留尚未到期的源水之滴",Host(index),Host(index+stride)));
  }
  static BlueprintNode InWaterRange(SkillCanvas g,int radius,bool victim){
    var filter=g.N("filterSet","检查 "+radius+" 米范围",n=>{n.Element="any";n.Text="player";n.Status="stable";});
    var area=g.N("skillRange","圆形范围",n=>{n.Text="circle";n.BoxW=radius;n.Num=0;});
    var targets=victim?Members(g,"current"):Members(g,"enemies");
    g.Wire(targets,filter,"input","objects");g.Wire(area,filter,"area","area");
    var count=g.N("summarize","命中范围内人数",n=>{n.Text="count";n.Key="element";});
    g.Wire(filter,count,"objects","objects");
    return g.Op("gt",count,g.Const(0),"目标在 "+radius+" 米内");
  }
  static void SkillWater(SkillCanvas g,BlueprintNode hit){
    var near=InWaterRange(g,5,true);var mid=InWaterRange(g,10,true);
    BlueprintNode Pick(double a,double b,double c,string label)=>g.Choose(near,g.Const(a),g.Choose(mid,g.Const(b),g.Const(c)),label);
    var tasks=new List<BlueprintNode>();
    for(int i=0;i<3;i++){
      var point=Disk(g,"第 "+(i+1)+" 枚的散布范围",.5,1.5);
      var x=Pick(i-1,2*(i-1),3*(i-1),"基准横偏移");
      var y=i==1?Pick(3.8,8,11,"中央落点"):Pick(3,7,10,"外侧落点");
      g.Data(i==1?Pick(.5,3.5,2,"内半径"):Pick(.5,1,2,"内半径"),point,"min");
      g.Data(i==1?Pick(1.5,4,4,"外半径"):Pick(1.5,2.5,3,"外半径"),point,"max");
      tasks.Add(SpawnWater(g,i,point,x,y));
    }
    FirstResponse(g,hit,Seq(g,tasks[0],Seq(g,tasks[1],tasks[2],"第二、三枚"),"依次生成三枚"));
  }
  void Waterfall(SkillCanvas root,HitData h,int i){
    (double x,double y)[][] drops=[[(0,7),(-1,7.5),(.8,6.5)],[(-3.5,7.5),(-2.5,6)],[(3.3,6)]];
    var delayed=h.At>=135;
    var g=root.Cue("water"+i,i==0?"涌潮":"水瀑 · 第 "+i+" 道",delayed?0:h.At,true,"water","源水之滴与水瀑");
    BlueprintNode sequence=null;
    int k=6+(i==0?0:i==1?3:5);
    foreach(var (x,y) in drops[i]){
      var point=Disk(g,"落点范围",.5,i==0?2:1.2);
      var move=SpawnWater(g,k++,point,g.Const(x),g.Const(y));
      sequence=sequence==null?move:Seq(g,sequence,move,"依次生成源水之滴");
    }
    BlueprintNode attack;
    if(i==0)attack=ActionHit(g,Title(2),h,"burst","涌潮");
    else{
      var point=Disk(g,"主目标附近随机落点",0,1.5);
      var fall=ActionHit(g,"水瀑",h,"burst","水瀑",offset:point,shiftX:i==1?1.5:-1.5);
      var fallback=ActionHit(g,"水瀑 · 无近处敌人",h with{Center="owner",X=i==1?-3:4,Y=i==1?7.5:6},"burst","水瀑");
      attack=If(g,InWaterRange(g,10,false),"选择水瀑位置",Steps(g,point,fall),fallback);
    }
    var work=Seq(g,sequence,attack,"先生成源水之滴，再造成伤害");
    if(delayed)g.Timer(h.At,"水瀑延时",work,"independentCharacter");
  }
}
