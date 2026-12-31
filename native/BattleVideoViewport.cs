using Frame=Rotation.BattleVideoReader.Frame;
namespace Rotation;

// Some screen recorders centre the unchanged game inside a taller or wider
// canvas. Accept only symmetric, near-black mattes around a 16:9 viewport.
// Require the ordinary HUD landmarks before trusting the rectangle. The
// recording and all preview frames stay at their original resolution.
internal sealed class BattleVideoViewport {
 readonly Frame view=new();
 int width,height,x,y,confirmed;
 internal int ContentWidth=>confirmed>=3?width-2*x:0;
 internal int ContentHeight=>confirmed>=3?height-2*y:0;

 static bool Black(Frame f,bool column,int pos){
  // Use only the middle of the edge. A streamer overlay at the top right,
  // a timer across the top or numbers down the left cannot set the bounds.
  int span=column?f.Height:f.Width;
  for(int i=0;i<=12;i++){
   int cross=(int)((long)span*(42+i*3)/120);
   var (r,g,b)=column?f.Color(pos,cross):f.Color(cross,pos);
   if(Math.Max(r,Math.Max(g,b))>26)return false;
  }
  return true;
 }
 static int Depth(Frame f,bool column,int limit){
  int last=(column?f.Width:f.Height)-1;
  bool Border(int at)=>Black(f,column,at)&&Black(f,column,last-at);
  if(limit<4||!Border(0))return 0;
  // The two edges must turn into active picture at the same depth.
  for(int i=4;i<=limit+4;i+=4){
   if(Border(i))continue;
   for(int j=i-3;j<=i;j++){
    if(Border(j))continue;
    if(j<4||j>limit||Black(f,column,j)||Black(f,column,last-j))return -1;
    return j;
   }
  }
  return -1;
 }
 static bool Present(Frame f,bool column,int inset){
  if(inset==0)return true;
  int last=(column?f.Width:f.Height)-1;
  bool Both(int edge)=>Black(f,column,edge)&&Black(f,column,last-edge);
  return Both(0)&&Both(inset/2)&&Both(inset-1);
 }
 internal Frame Locate(Frame f,int size){
  if(f.Width<640||f.Height<360)return f;
  // Bursts can turn the active picture nearly black. Once confirmed,
  // keep the HUD at its measured coordinates through a flash or a fade.
  // Re-evaluate when either border vanishes or the canvas changes.
  if(confirmed>=3&&width==f.Width&&height==f.Height&&Present(f,true,x)&&Present(f,false,y)){
   view.Center(f,x,y);
   return view;
  }
  if(confirmed>=3)confirmed=0;
  int dx=Depth(f,true,(f.Width-640)/2);
  if(dx<0)return f;
  int dy=Depth(f,false,(f.Height-360)/2);
  if(dy<0||dx==0&&dy==0)return f;
  if(Math.Abs((f.Width-2*dx)*9-(f.Height-2*dy)*16)>18)return f;
  view.Center(f,dx,dy);
  bool known=width==f.Width&&height==f.Height&&dx==x&&dy==y;
  if(!known||confirmed<3){
   var hud=BattleVideoHud.Observe(view,size);
   if(!hud.Hud||hud.Slot==0)return f;
   if(!known){
    width=f.Width;height=f.Height;x=dx;y=dy;confirmed=0;
   }
   confirmed++;
  }
  return view;
 }
}
