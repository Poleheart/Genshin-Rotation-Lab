namespace Rotation;

// Mirror pkg/core/info/orbit_contact.go for the disconnected formula preview.
static class OrbitContact {
  internal static double? Calculate(Func<string,double?> read){
    var values=FormulaOps.All["orbitContact"].Inputs.Select(p=>read(p.Id)).ToArray();
    if(values.Any(v=>v==null))return null;
    var v=values.Select(q=>q.Value).ToArray();
    if(v.Any(x=>!double.IsFinite(x)))return -1;
    double x=v[0],y=v[1],radius=v[2],orbit=v[3],reach=v[4],bearing=v[5],start=v[10];
    var quarters=v[6..10];
    if(quarters.Any(n=>n<1||n>36000||n!=Math.Truncate(n))||start<0||start>1e9||radius<0||reach<=0||orbit<=0)return -1;
    start=Math.Ceiling(start);
    double d=double.Hypot(x,y),r=radius+reach;
    double eps=1e-12*Math.Max(orbit,r);
    if(d>=orbit+r-eps||d<=orbit-r+eps)return -1;
    if(d+orbit<=r||d==0)return start;
    var half=Math.Acos(Math.Clamp((orbit*orbit+d*d-r*r)/(2*orbit*d),-1,1))*180/Math.PI;
    var direction=Math.Atan2(y,x)*180/Math.PI-bearing;
    double Frame(double a){
      a=(a%360+360)%360;
      int q=Math.Min(3,(int)(a/90)),part=3-q;
      var prefix=quarters.Take(part).Sum();
      if(prefix>0)prefix--;
      var speed=90/quarters[part];
      if(v[11]!=0&&speed>=1)speed=Math.Truncate(speed);
      return prefix+Math.Round(quarters[part]-(a-q*90)/speed,MidpointRounding.AwayFromZero);
    }
    double enter=Frame(direction+half),leave=Frame(direction-half),period=quarters.Sum(),current=start%period;
    double center=(direction%360+360)%360;
    if(enter>leave&&center+half<360&&center-half>=0)enter=leave=Frame(center);
    if(enter<=leave&&current>=enter&&current<=leave||enter>leave&&(current>=enter||current<=leave))return start;
    return start+(enter-current+period)%period;
  }
}
