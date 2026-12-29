namespace Rotation;

// Both battle maps reserve screen space for the player and targets. Moving a
// caption within this space must never change the telegraph or hit geometry.
static class MapCaptions {
 internal static bool Place(Point p,double offset,Size size,Rect bounds,List<Rect> busy,out Rect box,out Point? leader){
  double w=size.Width,h=size.Height,step=Math.Max(offset,20);
  leader=null;box=Rect.Empty;
  if(!bounds.Contains(p))return false;
  for(int level=0;level<6;level++){
   double dy=level*Math.Max(25,h+4);
   for(int slot=0;slot<(level==0?4:6);slot++){
    Point pt=slot switch{
      0=>new(p.X-w/2,p.Y-step-dy-h),
      1=>new(p.X-w/2,p.Y+step+dy),
      2=>new(p.X+step,p.Y-h/2+dy),
      3=>new(p.X-step-w,p.Y-h/2+dy),
      4=>new(p.X+step,p.Y-h/2-dy),
      _=>new(p.X-step-w,p.Y-h/2-dy)
    };
    Rect r=new(pt,size);
    if(!bounds.Contains(r))continue;
    bool overlaps=false;
    foreach(var used in busy)if(used.IntersectsWith(r)){overlaps=true;break;}
    if(overlaps)continue;
    if(level>0||slot>=2)leader=new Point(Math.Clamp(p.X,r.Left,r.Right),Math.Clamp(p.Y,r.Top,r.Bottom));
    box=r;r.Inflate(2,2);busy.Add(r);
    return true;
   }
  }
  return false;
 }
}
