namespace Rotation;

// A valid PNG header does not imply that a
// compositor supplied a visible frame. Reject transparent and flat surfaces.
static class CheckImage {
 internal static bool HasContent(BitmapSource source,int palette=16){
  if(source==null||source.PixelWidth<2||source.PixelHeight<2)return false;
  var bmp=source.Format==PixelFormats.Pbgra32?source:new FormatConvertedBitmap(source,PixelFormats.Pbgra32,null,0);
  int w=bmp.PixelWidth,h=bmp.PixelHeight;
  int[] row=new int[w];
  var colors=new HashSet<int>();
  int opaque=0,required=Math.Max(32,(int)Math.Min((long)w*h/120,3000));
  for(int y=0;y<h;y++){
   bmp.CopyPixels(new Int32Rect(0,y,w,1),row,w*4,0);
   foreach(int color in row){
    if((uint)color<0x80000000)continue;
    opaque++;
    if(colors.Count<palette)colors.Add(color);
    if(colors.Count>=palette&&opaque>=required)return true;
   }
  }
  return false;
 }
 internal static RenderTargetBitmap Render(FrameworkElement view,bool viaBrush){
  view.UpdateLayout();
  int w=(int)Math.Ceiling(view.ActualWidth),h=(int)Math.Ceiling(view.ActualHeight);
  if(w<2||h<2)return null;
  var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
  if(!viaBrush){image.Render(view);return image;}
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){
   var brush=new VisualBrush(view){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect((Point)VisualTreeHelper.GetOffset(view),view.RenderSize),Stretch=Stretch.Fill};
   dc.DrawRectangle(brush,null,new Rect(view.RenderSize));
  }
  image.Render(visual);
  return image;
 }
 internal static bool Write(FrameworkElement view,string name,BitmapSource first=null){
  var bitmap=first??Render(view,true);
  bool fallback=!HasContent(bitmap);
  if(fallback){
   var client=(view as Window)?.Content as FrameworkElement??view;
   bitmap=Render(client,true);
   if(!HasContent(bitmap))bitmap=Render(client,false);
   if(!HasContent(bitmap))throw new InvalidOperationException("检查图像没有可见内容。"+name);
  }
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
  using var file=File.Create(name+".png");png.Save(file);
  return fallback;
 }
}
