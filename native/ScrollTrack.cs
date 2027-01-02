namespace Rotation;

// Set the minimum in Track's own geometry. A MinHeight on the Thumb alone
// enlarges its drawing but leaves drag distances and hit testing out of sync.
public sealed class ScrollTrack:Track {
 internal const double MinimumGrip=28;
 double previous;
 protected override Size ArrangeOverride(Size size){
   double length=Orientation==Orientation.Vertical?size.Height:size.Width;
   // Keep some travel even when the entire pane is shorter than the grip.
   double minimum=Math.Min(MinimumGrip,Math.Max(length-8,length*.65));
   if(minimum!=previous){
     previous=minimum;
     // WPF divides the corresponding scroll button metric by two.
     Resources[SystemParameters.VerticalScrollBarButtonHeightKey]=minimum*2;
     Resources[SystemParameters.HorizontalScrollBarButtonWidthKey]=minimum*2;
   }
   return base.ArrangeOverride(size);
 }
}
