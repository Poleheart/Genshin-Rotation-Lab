namespace Rotation;

// The two maps consume the engine's snapshot. Replaying an earlier frame
// must never derive the aim or target from the final position.
sealed class FieldIntent {
 public string State {get;set;}
 public string Focus {get;set;}
 public string Reason {get;set;}
 public string Node {get;set;}
 public string Move {get;set;}
 public int Start {get;set;}
 public int Lock {get;set;}
 public int Strike {get;set;}
 public int End {get;set;}
 public int Part {get;set;}
 public double X {get;set;}
 public double Y {get;set;}
 public double Inner {get;set;}
 internal bool Timed=>!string.IsNullOrEmpty(Move)&&Part>0;
 internal bool Zone=>State=="持续区域";
 internal string Tint=>Color(State);
 internal static string Color(string state)=>state switch{
  "瞄准" or "起手"=>"#FFD06D","已锁定" or "锁定" or "持续区域"=>"#FF9966",
  "命中" or "生命流失" or "仅判定" or "判定中" or "已判定"=>"#FF756D",
  "规避" or "落空" or "中断" or "护盾吸收"=>"#67DCBC",_=>"#A9BECE"};
 internal string Label(int f){
  string aiming=string.IsNullOrEmpty(Focus)?"":" · 瞄准 "+Focus;
  if(!Timed)return State+aiming;
  string when=State switch{
   "瞄准" when f<Lock=>$"{Lock-f} 帧后锁定",
   "瞄准" or "已锁定" when f<Strike=>$"已锁定 · {Strike-f} 帧后判定",
   "持续区域"=>Strike==f?"本帧判定":$"{Math.Max(0,Strike-f)} 帧后判定",
   _=>State};
  return Move+(Part>1?$" · 第 {Part} {(Zone?"跳":"段")}":"")+"　"+when+aiming;
 }
 internal static FieldIntent Read(J body){
  if(body?["intent"] is not J x)return null;
  return new(){State=x["state"].Str(),Focus=x["focus"].Str(),Reason=x["reason"].Str(),Move=x["move"].Str(),Node=x["node"].Str(),Start=x["start"].I(),
   Lock=x["lock"].I(),Strike=x["strike"].I(),End=x["end"].I(),Part=x["part"].I(),X=x["x"].D(),Y=x["y"].D(),Inner=x["inner"].D()};
 }
 // Even-odd fill ensures the centre of a moving ring remains visibly safe.
 internal static Geometry Band(Point centre,double outer,double inner){
  GeometryGroup band=new(){FillRule=FillRule.EvenOdd};
  band.Children.Add(new EllipseGeometry(centre,outer,outer));
  band.Children.Add(new EllipseGeometry(centre,inner,inner));
  band.Freeze();return band;
 }
}
