namespace Rotation;

sealed partial class BlueprintPane {
  // Node and socket visuals can be replaced at any draw. Resolve by stable
  // ID and clip to the live canvas rather than caching layer coordinates.
  internal (FrameworkElement Element,Rect? Bounds) LessonLocation(string node,string port,bool input){
    if(string.IsNullOrEmpty(node)||viewport.ActualWidth<=0)return (null,null);
    string visible=CanvasId(node);
    FrameworkElement element=port==null?nodeBox.GetValueOrDefault(visible):sockets.GetValueOrDefault(new(node,port,input))?.Dot;
    if(element==null&&visible!=node&&port!=null)
      element=sockets.GetValueOrDefault(new(visible,port,input))?.Dot;
    if(element?.IsVisible!=true||!viewport.IsAncestorOf(element))return (viewport,Rect.Empty);
    var box=element.TransformToAncestor(viewport).TransformBounds(new Rect(element.RenderSize));
    box.Inflate(port==null?3:7,port==null?3:7);
    box.Intersect(new Rect(viewport.RenderSize));
    return (viewport,box);
  }
  internal void LessonReveal(string id){
    if(!visibleNodes.TryGetValue(CanvasId(id),out var node))return;
    if(viewport.ActualWidth>0&&viewport.ActualHeight>0){
      double limit=Math.Min((viewport.ActualWidth-36)/Blueprint.NodeWidth(node),
        (viewport.ActualHeight-36)/Blueprint.NodeHeight(node));
      if(scale.ScaleX>limit)SetZoom(Math.Max(.1,limit));
    }
    SelectNode(id);
  }
}
