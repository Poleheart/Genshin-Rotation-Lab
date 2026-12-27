namespace Rotation;

partial class MainWin {
  abstract partial class TopicDesk {
    // Only the sockets involved in the exercise are drawn. Both labels and
    // allowed directions come from the real graph, not from a stored picture.
    protected sealed record Wire(BlueprintNode Left,string Out,BlueprintNode Right,string In,List<BlueprintLink> Links){
      public bool Connected=>Links.Any(Matches);
      bool Matches(BlueprintLink l)=>l.From.Node==Left.Id&&l.From.Port==Out&&l.To.Node==Right.Id&&l.To.Port==In;
      public void Set(bool value){
        if(!value){Links.RemoveAll(Matches);return;}
        var send=Blueprint.Ports(Left).Out.Single(x=>x.Id==Out);
        var receive=Blueprint.Ports(Right).In.Single(x=>x.Id==In);
        Require(send.Type==PortType.Exec&&receive.Type==send.Type,"两个端口必须都是执行端口。");
        if(!Connected)Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(Left.Id,Out),To=new(Right.Id,In)});
      }
    }
    protected FrameworkElement LinkPanel(Wire wire,Action<bool> edit,bool sourceSelected=false,
          string leftNote="",string rightNote="",Action selectRight=null){
      var output=Blueprint.Ports(wire.Left).Out.Single(x=>x.Id==wire.Out);
      var input=Blueprint.Ports(wire.Right).In.Single(x=>x.Id==wire.In);
      Require(output.Type==PortType.Exec&&input.Type==PortType.Exec,"缺少执行端口。");
      bool pending=false;
      Button origin=null,destination=null;
      void Connect(){
        pending=false;
        if(!wire.Connected)edit(true);
        else Tell("两端已经相连。点中间的断开按钮可以重新练习。");
      }
      origin=Command("from",output.Label+"   ●",()=>{
        if(wire.Connected){Tell("当前执行线已接好。要试着重新连接，可以先断开。");return;}
        pending=!pending;
        origin.Foreground=B(pending?Green:Gold);
        origin.Content=pending?"连接中…   ●":output.Label+"   ●";
        if(pending){Tell("现在点右侧「"+input.Label+"」，也可以直接从左侧拖到右侧端口。");destination.Focus();}
        else Tell("已取消本次连线。");
      },false,"选中后点右侧执行端口，或按住鼠标拖至右侧端口。");
      destination=Command("to","●   "+input.Label,()=>{
        if(pending)Connect();
        else Tell(wire.Connected?"已连接。":"请先点左侧「"+output.Label+"」或从它拖线。",!wire.Connected);
      });
      origin.PreviewMouseLeftButtonUp+=(_,e)=>{
        if(!Lab.Active||Lab.Working||!origin.IsMouseCaptured||wire.Connected)return;
        if(!new Rect(destination.RenderSize).Contains(e.GetPosition(destination)))return;
        origin.ReleaseMouseCapture();e.Handled=true;Connect();
      };
      origin.Foreground=destination.Foreground=B(Gold);
      origin.HorizontalAlignment=HorizontalAlignment.Right;
      destination.HorizontalAlignment=HorizontalAlignment.Left;
      var left=Block(Col(Header(T(wire.Left.Name,White,13,true)),origin,T(leftNote,Dim,12)),PanelBg,3);
      var note=selectRight==null?(FrameworkElement)T(wire.Right.Name,White,13,true):
        Command("select",wire.Right.Name+(wire.Right.Muted?"　已禁用":""),selectRight,!wire.Right.Muted,"选中后按 M 禁用或启用");
      Border Header(UIElement label){var h=Block(label,Bar,2);h.MinHeight=34;return h;}
      var right=Block(Col(Header(note),destination,T(rightNote,wire.Right.Muted?Gold:Dim,12)),PanelBg,3);
      left.BorderThickness=right.BorderThickness=new Thickness(1);
      left.BorderBrush=B(sourceSelected?Green:Bar);
      right.BorderBrush=B(wire.Right.Muted?Gold:Bar);
      var grid=new Grid{Margin=new Thickness(2,5,2,5)};
      foreach(int i in new[]{2,1,2})grid.ColumnDefinitions.Add(new(){Width=new GridLength(i,GridUnitType.Star)});
      void Add(int index,FrameworkElement child){Grid.SetColumn(child,index);grid.Children.Add(child);}
      Add(0,left);Add(2,right);
      var line=Block(null,wire.Connected?Gold:Bar);
      line.Height=2;line.VerticalAlignment=VerticalAlignment.Top;
      if(!wire.Connected)line.Visibility=Visibility.Hidden;
      line.Loaded+=(_,_)=>{
        var pt=origin.TranslatePoint(new Point(0,origin.ActualHeight/2),grid);
        line.Margin=new Thickness(0,Math.Max(0,pt.Y-1),0,0);
      };
      var middle=new Grid();
      middle.Children.Add(line);
      var disconnect=Command("cut","断开",()=>edit(false),false,"断开这条执行线");
      disconnect.IsEnabled=wire.Connected;
      disconnect.VerticalAlignment=VerticalAlignment.Bottom;
      disconnect.HorizontalAlignment=HorizontalAlignment.Center;
      middle.Children.Add(disconnect);Add(1,middle);
      return grid;
    }
    protected static string PracticeFolder(string section)=>Path.Combine(Home,"topic-lessons",section,Guid.NewGuid().ToString("N"));
    protected async Task<J> Trace(J plan,CancellationToken ct,int end=360){
      using var cancel=CancellationTokenSource.CreateLinkedTokenSource(ct,Lab.Token);
      cancel.Token.ThrowIfCancellationRequested();
      var result=await Bridge("debug",plan,new Obj{["debug"]=new Obj{
        ["actor"]=0,["start"]=0,["end"]=Math.Min(end,(int)Math.Floor(plan["duration"].D()*60)),["sample"]=1
      }},cancel.Token);
      cancel.Token.ThrowIfCancellationRequested();
      Require(result["trace"]?["dropped"].I()==0,"调试记录不完整，请缩小统计区间后重试。");
      return result;
    }
  }
}
