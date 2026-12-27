namespace Rotation;

partial class MainWin {
  sealed partial class ReleaseDesk {
    void ShowRepair(ReleaseRepair repair){
      incoming=null;
      string part=repair.Volume<0?"":"第 "+(repair.Volume+1)+" 卷   ·   ";
      var usable=repair.Remaining?["roots"]?.AsArray().Count??0;
      var lines=new List<string>{"原始节点和连线保留在原文件中。以下对象及引用它们的入口未运行。",""};
      lines.AddRange(repair.Blocked);
      lines.AddRange(repair.Nodes.Select(x=>x.Path+"   ·   "+x.Node["name"]+"   ("+x.Type+")"));
      lines.Add("");
      if(repair.Volume>=0)lines.Add("可另选未受影响的分卷重新预检。");
      if(usable>0)lines.Add("可以只预检"+(repair.Volume>=0?"本卷":"包内")+"的其余入口。此操作不载入示例排轴。");
      Present("待修复节点",part+repair.Nodes.Count+" 个未知节点    ·    未写入模组库",lines,true);
      actions.Children.Add(Btn("查看占位节点",()=>RepairView(repair).ShowDialog()));
      if(usable>0)actions.Children.Add(TaskButton((repair.Volume>=0?"仅预检本卷其余 ":"仅预检其余 ")+usable+" 项",async ()=>{
        incoming=await Prepare(progress=>ReleaseCodec.Open(Home,repair.Remaining,w.db,progress));
        incoming.Original=repair.Original;
        await PreviewImport();
      },true));
      Hint("请先检查节点类型与连线。待修复的对象不会被导入。",true);
    }
    internal Window RepairView(ReleaseRepair repair){
      var window=Dialog(View,"待修复节点   /   只读",Math.Min(View.Width-24,960),Math.Min(View.Height-32,640));
      var detail=Box();
      detail.IsReadOnly=true;detail.AcceptsReturn=true;
      detail.VerticalContentAlignment=VerticalAlignment.Top;
      detail.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
      detail.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
      detail.Background=B(Back);detail.Padding=M(12,9);detail.BorderThickness=new Thickness(0);
      var path=Para("",Dim);var card=new Border{VerticalAlignment=VerticalAlignment.Top};
      void Select(int position){
        var item=repair.Nodes[position];
        path.Text=item.Path;
        var node=item.Node;
        var layout=Col(Block(Col(T("◇   "+node["name"],White,15,true),Para(item.Type,Gold)),Bar,12),
          Block(Col(Para("固定编号   "+node["id"],Dim),T("原始连线   "+item.Wires.Count,Blue,13,true)),PanelBg,10));
        if(item.Wires.Count==0)layout.Children.Add(Block(Para("无连线"),PanelBg,10));
        foreach(string wire in item.Wires)layout.Children.Add(Block(Para(wire,White),PanelBg,8));
        card.Child=Block(layout,Gold,1);
        detail.Text=node.ToJsonString(Pretty);detail.ScrollToHome();
      }
      var list=Pick(repair.Nodes.Select((x,i)=>(i+1)+"    "+x.Node["name"]+"    /    "+x.Type),0,Select);
      var left=Block(Docked(Scroll(card),top:Block(Col(T("占位节点",Gold,14,true),list,path),PanelBg,10)),PanelBg,8);
      var right=Block(Docked(detail,top:Block(T("原始数据    JSON",Blue,13,true),Bar,10)),PanelBg,8);
      var footer=Docked(Para("当前工作台无法执行此节点，原文件保留全部字段和连接。"),right:Btn("关闭",window.Close));
      window.Content=Block(Docked(Split(true,left,right,.45,239,239),bottom:Block(footer,Bar,10)),Back,1);
      Select(0);return window;
    }
  }
}
