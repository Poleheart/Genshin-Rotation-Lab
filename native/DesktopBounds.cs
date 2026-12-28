namespace Rotation;

// Physical work areas belong to Windows. This only supplies a logical size
// while Windows reports no usable monitor (disconnected or headless session).
static class DesktopBounds {
 internal static Rect Usable(Rect area)=>!area.IsEmpty&&double.IsFinite(area.Left)&&double.IsFinite(area.Top)&&
  double.IsFinite(area.Width)&&double.IsFinite(area.Height)&&area.Width>0&&area.Height>0?area:new Rect(0,0,1280,720);
 internal static Rect Visible {
  get {
   try{return Usable(SystemParameters.WorkArea);}
   catch(Exception e)when(e is System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException or InvalidOperationException){
    return Usable(Rect.Empty);
   }
  }
 }
}
