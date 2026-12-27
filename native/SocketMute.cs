using System.Windows.Shapes;

namespace Rotation;

sealed partial class BlueprintPane {
  const string MuteColor="#FC817B";
  string MuteNote(BlueprintNode node)=>NodeMute.Describe(node,p=>connected.ContainsKey(new(node.Id,p,true)));
  void ToggleMute(){
    var nodes=visibleNodes.Values.Where(n=>selected.Contains(n.Id)&&NodeMute.Can(n)).ToArray();
    if(nodes.Length==0){Tell(selected.Count==0?"请先选择节点，再按 "+Preferences.Shortcut("blueprint.mute")+"。":"接口边界和变量声明保留在组内，请选择运算、事件或执行节点。",Dim);return;}
    bool disabled=nodes.Any(n=>!n.Muted);
    string note=disabled&&nodes.Length==1?" · "+MuteNote(nodes[0]):"";
    s.Edit(()=>{foreach(var node in nodes)node.Muted=disabled;});
    Tell($"已{(disabled?"禁用":"启用")} {nodes.Length} 个节点"+note,disabled?MuteColor:Green);
  }
  void MuteOverlay(BlueprintNode node,Canvas canvas,Border box,Panel header,Panel body,double width,double height){
    if(!node.Muted)return;
    header.Background=B("#493239");body.Opacity=.56;
    var badge=T("M",MuteColor,11,true);
    badge.Margin=new Thickness(1,1,4,1);header.Children.Insert(2,Pin(badge,Dock.Left));
    box.ToolTip="已禁用   "+Preferences.Shortcut("blueprint.mute")+" 恢复\n"+MuteNote(node)+"\n"+box.ToolTip;
    var (ins,outs)=SocketInterfaces.VisiblePorts(node);
    double H(int i,int count)=>node.Collapsed?(i+1)*height/(count+1):Blueprint.HeaderH+Blueprint.PadY+Blueprint.RowH*(i+.5);
    foreach(var (output,input) in NodeMute.Routes(node,p=>connected.ContainsKey(new(node.Id,p,true)))){
      int a=Array.FindIndex(ins,p=>p.Id==input),b=Array.FindIndex(outs,p=>p.Id==output);
      if(a<0||b<0)continue;
      double left=H(a,ins.Length),right=H(b,outs.Length);
      // Leave labels and the two sockets clickable even on the compact face.
      var curve=new PathGeometry();
      var line=new PathFigure{StartPoint=new(0,left),IsClosed=false,IsFilled=false};
      double delta=node.Collapsed?3:8;
      line.Segments.Add(new BezierSegment(new(width*.23,left+delta*1.33),new(width*.77,right+delta*1.33),new(width,right),true));
      curve.Figures.Add(line);
      canvas.Children.Insert(0,new System.Windows.Shapes.Path{Data=curve,Stroke=B(MuteColor),StrokeThickness=1.65,Opacity=.94,IsHitTestVisible=false});
    }
  }
}
