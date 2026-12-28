namespace Rotation;

// Only describes the engine check. No collision or target decision is repeated.
sealed record FieldMeasure(int F,int Tested,int? Order,int? Primary,bool Locked,int? From,int? Until,
 int? Retry,string Detail,Point? Eye,Point Center,double Radius,double? Facing,string Source,string Height){
 internal double? Distance=>Eye is Point p?(Center-p).Length:null;
 internal double? Edge=>Distance is double d?Math.Max(0,d-Radius):null;
 internal double? Delta{
  get{
   if(Eye is not Point p||Facing is not double angle||(Center-p).Length<1e-9)return null;
   var v=Center-p;
   return Math.IEEERemainder(FieldScene.Bearing(v.X,v.Y)-angle,360);
  }
 }
 internal string Direction=>Delta is not double d?"—":Math.Abs(d)<.005?"正前方":Math.Abs(Math.Abs(d)-180)<.005?"正后方":(d>0?"右 ":"左 ")+$"{Math.Abs(d):0.##}°";
 internal string DistanceText=>Distance.HasValue?$"中心 {Distance:0.##} m   边缘 {Edge:0.##} m":"没有位置记录";
 internal string Explain(){
  var s=$"F{F}   {Source}\n{DistanceText}   半径 {Radius:0.##} m   {Direction}\n候选 #{Tested}";
  if(Order!=null)s+="   送入结算 #"+Order;
  if(Primary>0)s+="   主目标 #"+Primary;
  if(Locked)s+="   已锁定";
  if(From!=null)s+=$"\n窗口 F{From} – F{Until}";
  if(!string.IsNullOrWhiteSpace(Detail))s+="\n"+Detail;
  if(Retry>0)s+=$"   剩余 {Math.Max(0,Retry.Value-F)} 帧";
  return s+"\n"+Height;
 }
 internal object Export()=>new{
  frame=F,candidate=Tested,order=Order,primary=Primary,locked=Locked,windowStart=From,windowLast=Until,
  retry=Retry,reason=Detail,originX=Eye?.X,originY=Eye?.Y,targetX=Center.X,targetY=Center.Y,
  radius=Radius,centerDistance=Distance,edgeDistance=Edge,facing=Facing,relativeAngle=Delta,source=Source,height=Height
 };
}

sealed partial class FieldScene {
 internal FieldMeasure Measure(FieldAttack a,FieldTest q){
  var sel=a.Selection;
  var origin=a.Observer;
  int f=a.F;
  var target=q.Center;
  double radius=q.R;
  int? first=null,last=null;
  var picked=sel?.Checks?.FirstOrDefault(c=>c.Key==q.Key);
  var c=picked??q;
  int tested=1+Array.IndexOf(picked==null?a.Checks:sel.Checks,c);
  bool locked=picked?.State=="picked"||a.Shape?.Kind=="target"&&a.Shape.Key==q.Key;
  int? order=c.State=="picked"&&c.Rank>0?c.Rank:null;
  if(order==null&&q.Landed)order=1+Array.IndexOf(a.Checks.Where(t=>t.Landed).ToArray(),q);
  if(!Array.Exists(a.Checks,x=>ReferenceEquals(x,q))&&picked!=null){
   f=sel.F;origin=sel.Observer;
  }
  FieldPose pose=origin??Alive(f).FirstOrDefault(x=>x.Kind=="player")?.At(f);
  var source=origin!=null?"判定时的前台位置":"帧末前台位置近似";
  Point? eye=pose?.Center;
  double? facing=pose!=null&&(pose.DX!=0||pose.DY!=0)?Bearing(pose.DX,pose.DY):null;
  int? primary=origin?.PrimaryKey;
  if(primary==null)primary=Alive(f).FirstOrDefault(t=>t.Kind=="enemy"&&t.At(f).Primary)?.Key;
  if(sel?.Sweep is {} sw){
   first=sw.Start;last=sw.Until>sw.Start?sw.Until-1:a.F;
   if(c.Contact is {} touch){
    eye=sw.Origin(touch.Part);facing=touch.Angle;target=touch.Position;radius=c.R;
    source=sw.Swept?"扫动接触时的射线起点":"采样时的射线起点";
   }else{eye=new(sw.X,sw.Y);facing=sw.To;source="扫动采样点";}
  }else if(sel?.View is {} cone){
   first=cone.Start;last=cone.End;
   if(cone.Seen.FirstOrDefault(x=>x.Key==q.Key) is {} pin){
    f=pin.F;eye=pin.Origin;target=pin.Position;facing=pin.Bearing;source="首次入框的取景位置";locked=true;
   }
  }else if(sel!=null&&a.Locked){
   first=sel.F;last=a.F;
  }
  string height=q.State=="height"?"高度判定未通过":Track(q.Id,f)?.Height is >0 and var y?$"最低触达 {y:0.##} m，按遭遇规则近似":"平面判定，未独立核实高度差";
  return new(f,tested,order,primary,locked,first,last,c.Retry>0?c.Retry:null,
   c.Detail??(c.State=="duplicate"?"同一束不重复命中":q.Label),eye,target,radius,facing,source,height);
 }
}
