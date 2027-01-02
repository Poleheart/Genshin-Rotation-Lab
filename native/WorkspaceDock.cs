namespace Rotation;

partial class MainWin {
 // A proposal is a new split tree. Leaves keep their editor instances. No
 // panel changes parent until the user accepts the indicated destination.
 static Area Exchange(Area a,Area from,Area to){
   if(a==from)return to;
   if(a==to)return from;
   return a.A==null?a:new(a.Across,a.Ratio,Exchange(a.A,from,to),Exchange(a.B,from,to));
 }
 static Area ReplaceLeaf(Area a,Area item,Area replacement){
   if(a==item)return replacement;
   if(a.A==null)return a;
   var first=ReplaceLeaf(a.A,item,replacement);var second=ReplaceLeaf(a.B,item,replacement);
   if(first==null||second==null)return first??second;
   return new(a.Across,a.Ratio,first,second);
 }
 static (Rect A,Rect B) Bisect(Rect r,bool axis,double fraction){
   double left=Math.Max(0,(LengthOf(r,axis)-SplitGap)*fraction);
   double right=Math.Max(0,LengthOf(r,axis)-SplitGap-left);
   return axis?(new Rect(r.X,r.Y,left,r.Height),new Rect(r.Right-right,r.Y,right,r.Height)):
     (new Rect(r.X,r.Y,r.Width,left),new Rect(r.X,r.Bottom-right,r.Width,right));
 }
 static Rect Region(Area root,Area leaf,Rect rect){
   if(root==leaf)return rect;
   if(root.A==null)return Rect.Empty;
   double n=LengthOf(rect,root.Across)-SplitGap;
   double lo=Minimum(root.A,root.Across),hi=n-Minimum(root.B,root.Across);
   double ratio=n>0&&hi>=lo?Math.Clamp(n*root.Ratio,lo,hi)/n:root.Ratio;
   var (a,b)=Bisect(rect,root.Across,ratio);
   var first=Region(root.A,leaf,a);
   return first.IsEmpty?Region(root.B,leaf,b):first;
 }
 static bool Adjacent(Rect a,Rect b){
   static bool Touch(double d)=>Math.Abs(d-SplitGap)<2;
   return ((Touch(b.Left-a.Right)||Touch(a.Left-b.Right))&&Math.Min(a.Bottom,b.Bottom)>Math.Max(a.Top,b.Top))
     ||((Touch(b.Top-a.Bottom)||Touch(a.Top-b.Bottom))&&Math.Min(a.Right,b.Right)>Math.Max(a.Left,b.Left));
 }
 // Two panels that share an entire side can be in different subtrees.
 // Reconstruct a guillotine partition when the neighbouring cuts permit it.
 static Area Repartition(Dictionary<Area,Rect> tiles,bool preferred){
   if(tiles.Count==1)return tiles.First().Key;
   var full=tiles.Values.Aggregate(Rect.Union);
   foreach(var axis in new[]{preferred,!preferred}){
     var sorted=tiles.OrderBy(t=>OriginOf(t.Value,axis)).ToArray();
     double end=double.NegativeInfinity;
     for(int i=1;i<sorted.Length;i++){
       var r=sorted[i-1].Value;
       end=Math.Max(end,OriginOf(r,axis)+LengthOf(r,axis));
       if(Math.Abs(OriginOf(sorted[i].Value,axis)-end-SplitGap)>2)continue;
       var a=Repartition(sorted[..i].ToDictionary(),axis);
       var b=Repartition(sorted[i..].ToDictionary(),axis);
       if(a!=null&&b!=null){
         var ratio=(end-OriginOf(full,axis))/(LengthOf(full,axis)-SplitGap);
         return new(axis,ratio,a,b);
       }
       // A complete cut is independent of any perpendicular complete cut.
       break;
     }
   }
   return null;
 }
 Area Joined(Area source,Area target){
   var a=BoundsOf(source.Panel);var b=BoundsOf(target.Panel);
   var larger=Rect.Union(a,b);
   var keep=ReplaceLeaf(workspace,target,null);
   var move=ReplaceLeaf(ReplaceLeaf(workspace,source,null),target,source);
   double Overlap(Area option){
     var rect=Region(option,source,WorkspaceRect);
     var union=Rect.Intersect(larger,rect);
     return union.IsEmpty?0:union.Width*union.Height;
   }
   var best=Overlap(keep)>Overlap(move)?keep:move;
   if(Overlap(best)>=(larger.Width-1)*(larger.Height-1))return best;
   if(!OuterFolded(true)&&!OuterFolded(false)&&((Math.Abs(a.Y-b.Y)<1.1&&Math.Abs(a.Bottom-b.Bottom)<1.1)||
      (Math.Abs(a.X-b.X)<1.1&&Math.Abs(a.Right-b.Right)<1.1))){
     var tiles=workspace.Leaves().Where(x=>x!=target).ToDictionary(x=>x,x=>x==source?larger:BoundsOf(x.Panel));
     var aligned=Repartition(tiles,workspace.Across);
     if(aligned!=null&&ValidArea(aligned))return aligned;
   }
   return best;
 }
 void DockPreview(DockDrag d,ModifierKeys keys){
   if(!WorkspaceRect.Contains(d.Last)||(!d.Menu&&(d.Last-d.Start).Length<8))return;
   var target=workspace.Leaves().FirstOrDefault(a=>a.Panel?.IsVisible==true&&BoundsOf(a.Panel).Contains(d.Last));
   var source=d.Source;
   if(d.Menu)target??=source;
   if(target==null)return;
   var box=BoundsOf(target.Panel);
   var origin=BoundsOf(source.Panel);
   bool copy=keys.HasFlag(ModifierKeys.Shift);
   bool snap=keys.HasFlag(ModifierKeys.Control);
   void Propose(Area tree,string label){
     if(!ValidArea(tree)||!Fits(tree)){ShowGuide(d,"区域过小，松开取消");return;}
     d.Proposal=tree;ShowGuide(d,label);
   }
   if(d.Menu||target==source){
     if(d.Swap)return;
     bool axis=d.ForceAxis??(Math.Abs(d.Last.X-d.Start.X)>=Math.Abs(d.Last.Y-d.Start.Y));
     d.Across=axis;
     double usable=LengthOf(box,axis)-SplitGap;
     if(usable<2*MinArea){ShowGuide(d,"空间不足，Tab 换向");return;}
     double first=Along(d.Last,axis)-OriginOf(box,axis)-SplitGap*.5;
     if(snap)first=SnapTo(first,usable);
     first=Math.Clamp(first,MinArea,usable-MinArea);
     double ratio=first/usable;
     bool last=d.Menu||(axis?d.Right:d.Bottom);
     var clone=NewView(target);
     var split=last?new Area(axis,ratio,target,clone):new Area(axis,ratio,clone,target);
     var rects=Bisect(box,axis,ratio);
     Shade(last?rects.B:rects.A);
     GuideLine(box,OriginOf(box,axis)+first+SplitGap*.5,axis);
     Propose(ReplaceLeaf(workspace,target,split),
       (axis?"左右":"上下")+$"拆分   {first:0} / {usable-first:0}   ·   Tab 换向");
     return;
   }
   if(d.Swap){
     Shade(origin);Shade(box);
     Propose(Exchange(workspace,source,target),$"交换   {source.Kind}  ↔  {target.Kind}");return;
   }
   var x=(d.Last.X-box.Left)/box.Width;var y=(d.Last.Y-box.Top)/box.Height;
   double dx=Math.Min(x,1-x),dy=Math.Min(y,1-y);
   bool horizontal=dx<=dy;
   bool latter=horizontal?x>.5:y>.5;
   bool adjacent=Adjacent(origin,box);
   bool shared=horizontal?(latter?origin.Left>=box.Right:origin.Right<=box.Left)
     :(latter?origin.Top>=box.Bottom:origin.Bottom<=box.Top);
   var dropped=copy?NewView(source):source;
   if((Math.Min(dx,dy)<.21&&!(adjacent&&shared&&!copy))||copy){
     var root=copy?workspace:ReplaceLeaf(workspace,source,null);
     var dest=Region(root,target,WorkspaceRect);
     double span=LengthOf(dest,horizontal)-SplitGap;
     if(span<2*MinArea){ShowGuide(d,"停靠位置过小");return;}
     double n=copy&&Math.Min(dx,dy)>=.21?.5:1d/3;
     double ratio=Math.Clamp(latter?1-n:n,MinArea/span,1-MinArea/span);
     if(!copy)Shade(origin,"#33788190");
     var rects=Bisect(dest,horizontal,ratio);Shade(latter?rects.B:rects.A);
     var fork=latter?new Area(horizontal,ratio,target,dropped):new Area(horizontal,ratio,dropped,target);
     string side=horizontal?(latter?"右":"左"):(latter?"下":"上");
     Propose(ReplaceLeaf(root,target,fork),(copy?"复制":"停靠")+$"到{side}侧   {source.Kind}");
     return;
   }
   var joined=adjacent?Joined(source,target):ReplaceLeaf(ReplaceLeaf(workspace,source,null),target,source);
   var area=Region(joined,source,WorkspaceRect);
   Shade(origin,"#2249809B");Shade(box,"#334B89BA");Shade(area,"#1967B3EE");
   Propose(joined,(adjacent?"合并":"替换")+$"   保留 {source.Kind}   ·   关闭 {target.Kind}");
 }
 bool Fits(Area root)=>Minimum(root,true)<=rootGrid.ActualWidth+1&&Minimum(root,false)<=rootGrid.ActualHeight+1;
 void EdgeMenu(AreaEdge edge,Point p){
   if(areaPopup!=null)areaPopup.IsOpen=false;
   Area Nearest(Area group)=>group.Leaves().Where(a=>a.Panel?.IsVisible==true).MinBy(a=>{
     var r=BoundsOf(a.Panel);
     return Math.Abs(p.X-Math.Clamp(p.X,r.Left,r.Right))+Math.Abs(p.Y-Math.Clamp(p.Y,r.Top,r.Bottom));
   });
   var a=Nearest(edge.Node.A);var b=Nearest(edge.Node.B);
   var popup=new Popup{PlacementTarget=rootGrid,Placement=PlacementMode.Relative,HorizontalOffset=p.X,VerticalOffset=p.Y,
     StaysOpen=false,AllowsTransparency=true};
   var items=Col(T("区域选项",Dim,12,true));
   void Item(string label,Action action){
     var button=Btn(label,()=>{
       popup.IsOpen=false;
       Dispatcher.BeginInvoke(DispatcherPriority.Input,action);
     });
     button.Padding=M(9,4);button.Background=B("#282D34");items.Children.Add(button);
   }
   void Accept(Area next){
     if(!ValidArea(next)||!Fits(next)||!LeavingDraft(workspace.Leaves().Except(next.Leaves())))return;
     priorLayout=workspace;workspace=next;ArrangeAreas();
   }
   void SplitAt(bool axis)=>BeginDock(new(){Menu=true,Source=a,Start=p,ForceAxis=axis});
   Item("左右拆分…",()=>SplitAt(true));Item("上下拆分…",()=>SplitAt(false));
   if(LessonEntry(a.Kind))Item("学习 · "+a.Kind,()=>DispatchWorkspaceCommand("help.learn",a));
   if(a.Kind!=b.Kind&&LessonEntry(b.Kind))Item("学习 · "+b.Kind,()=>DispatchWorkspaceCommand("help.learn",b));
   Item("交换两侧区域",()=>Accept(Exchange(workspace,a,b)));
   if(Adjacent(BoundsOf(a.Panel),BoundsOf(b.Panel))){
     Item("合并，保留"+(edge.Node.Across?"左":"上")+"侧 · "+a.Kind,()=>Accept(Joined(a,b)));
     Item("合并，保留"+(edge.Node.Across?"右":"下")+"侧 · "+b.Kind,()=>Accept(Joined(b,a)));
   }
   if(priorLayout!=null)Item("撤销上次布局调整",UndoDock);
   popup.Child=Block(items,"#202327",4);areaPopup=popup;popup.IsOpen=true;
 }
}
