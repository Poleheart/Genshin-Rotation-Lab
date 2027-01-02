namespace Rotation;

partial class MainWin {
 // Size against distinct participants, not just rows currently realized by
 // virtualization. The action column takes the remainder, including rounding.
 internal sealed class ActionColumnLayout {
   readonly DataGrid table;
   readonly string[] members;
   readonly Dictionary<string,string> initials;
   internal string ShortName(string name)=>initials.GetValueOrDefault(name);
   double nameWidth,measuredFont;
   bool manual,dragging;
   internal ActionColumnLayout(DataGrid grid,DataGrid previous,IEnumerable<string> names,IEnumerable<string> roster=null){
     table=grid;members=names.Distinct().ToArray();initials=StepInitials(roster?.Concat(members)??members);
     if(previous?.Tag is ActionColumnLayout {manual:true}){
       manual=true;
       for(int i=0;i<grid.Columns.Count;i++)
         PreferenceTables.ApplyWidth(grid,grid.Columns[i],PreferenceTables.OriginalWidth(previous,previous.Columns[i]));
     }
     grid.Tag=this;
     grid.Loaded+=(_,_)=>Fit();
     grid.SizeChanged+=(_,_)=>Fit();
     grid.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,e)=>{
       if(e.ViewportWidthChange!=0)Fit();
     }),true);
     grid.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,e)=>{
       dragging=WorkspaceParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject)!=null;
     }),true);
     grid.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,e)=>{
       if(dragging&&!e.Canceled&&Math.Abs(e.HorizontalChange)>0.1)manual=true;
       dragging=false;
     }),true);
   }
   internal void Reset(){
     manual=false;
     table.Columns[3].Width=new DataGridLength(1,DataGridLengthUnitType.Star);
     Fit();
   }
   internal void Fit(){
     if(table.Tag!=this||!table.IsLoaded||manual||dragging||table.ActualWidth<=0)return;
     double width=table.ActualWidth;
     if(Scroller(table)?.ComputedVerticalScrollBarVisibility==Visibility.Visible)width-=SystemParameters.VerticalScrollBarWidth;
     if(measuredFont!=table.FontSize){
       measuredFont=table.FontSize;
       var label=new TextBlock{FontFamily=table.FontFamily,FontSize=measuredFont};
       nameWidth=0;
       foreach(var name in members){
         label.Inlines.Clear();
         BattleColors.AddName(label.Inlines,name,true);
         label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
         nameWidth=Math.Max(nameWidth,Math.Ceiling(label.DesiredSize.Width)+16);
       }
     }
     double font=Math.Max(1,measuredFont/13),scale=Preferences.Current.Number("table.width")/100d;
     double unit=Math.Max(font,scale);
     double index=Math.Ceiling(Math.Max(40,25+8*font*Math.Max(2,table.Items.Count.ToString().Length)));
     double zone=Math.Ceiling(13+39*font),count=Math.Ceiling(73*font),verdict=Math.Ceiling(58*font);
     if(width<367*font)zone=Math.Ceiling(16+13*font);
     if(width<335*font)verdict=Math.Ceiling(54*font);
     double room=width-index-zone-count-verdict-1;
     // Give reclaimed space to actions instead of leaving a mostly empty
     // character column or showing just half of a version suffix.
     double who=nameWidth+115*font<=room?Math.Clamp(nameWidth,58,220*unit):Math.Ceiling(44*font);
     double spare=Math.Max(0,room-who-135*font);
     double Extra(double cap,double share)=>Math.Max(0,Math.Min(cap,Math.Floor(spare*share)));
     index+=Extra(47*unit-index,.05);zone+=Extra(60*unit-zone,.06);
     count+=Extra(91*unit-count,.12);verdict+=Extra(106*unit-verdict,.23);
     if(who>=nameWidth)who+=Extra(90*unit-who,.1);
     void Set(int i,double pixels){
       var column=table.Columns[i];
       if(!column.Width.IsAbsolute||Math.Abs(column.Width.Value-pixels)>.1)
         PreferenceTables.ApplyWidth(table,column,new DataGridLength(pixels/scale));
     }
     Set(0,index);Set(1,zone);Set(2,who);Set(4,verdict);Set(5,count);
     table.Columns[1].Header=zone<40*font?"区":"区域";
     table.Columns[4].Header=verdict<72*font?"判定":"动作判定";
     table.Columns[5].Header=count<80*font?"次 / 帧":"次数 / 帧";
   }
 }
}
