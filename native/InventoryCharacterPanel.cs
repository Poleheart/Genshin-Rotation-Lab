namespace Rotation;

partial class MainWin {
 sealed partial class InventoryShelf {
  static readonly (string Key,string Label,int Frame,bool Percent)[] Attributes=[
   ("hp","生命值上限",1,false),("atk","攻击力",8,false),("def","防御力",9,false),
   ("cr","暴击率",12,true),("cd","暴击伤害",13,true),("em","元素精通",10,false),("er","充能效率",11,true)
  ];
  readonly Dictionary<string,double[]> panelCache=new();
  CancellationTokenSource panelRequest;
  void CancelPanel()=>panelRequest?.Cancel();
  static double[] ReadAttributes(J data){
   if(data is not (Arr or Obj))return null;
   var values=Attributes.Select(a=>(data is Arr?data.At(a.Frame):data[a.Key]).D(double.NaN)).ToArray();
   return values.All(double.IsFinite)&&values[0]>0&&values[1]>0&&values[2]>0?values:null;
  }
  void CharacterPanel(J member,J recorded,bool incomplete,string issue=null){
   var source=T("",Dim,11);
   var top=Wrap(T("角色面板",White,13,true),source);
   var loading=Para("正在计算单人开场属性…");
   var box=Col(top,loading);
   var card=Block(box,Back,4);
   card.Margin=M(2,6);
   card.CornerRadius=new CornerRadius(4);
   System.Windows.Automation.AutomationProperties.SetName(card,"角色面板");
   details.Children.Add(card);
   void Paint(double[] stats,bool synced){
    source.Text=synced?"展柜记录":incomplete?"单人估算":"单人开场";
    card.ToolTip=synced?"公开展柜返回的面板，按上次同步时的数值显示。":
     "仅使用所选角色的等级、武器和圣遗物，以单人满生命开场计算。含开场生效的被动，不含当前队友、共鸣或临时增益。";
    box.Children.Remove(loading);
    var pairs=new UniformGrid{Columns=1};
    for(int i=0;i<Attributes.Length;i++){
     var a=Attributes[i];
     var label=T(a.Label,Dim,12);
     var value=T(F(stats[i],2)+(a.Percent?"%":""),i==0?Green:White,i==0?16:12,true);
     label.Margin=M(3,3);value.Margin=M(3,3);value.TextAlignment=TextAlignment.Right;
     var row=new DockPanel();
     DockPanel.SetDock(label,Dock.Left);
     row.Children.Add(label);row.Children.Add(value);
     row.ToolTip=(a.Key=="er"?"元素充能效率":a.Label)+"  "+value.Text;
     if(i==0)box.Children.Add(row);
     else pairs.Children.Add(row);
    }
    // Allow a single column in narrow panes, including enlarged text themes.
    pairs.SizeChanged+=(_,_)=>{
     double width=pairs.ActualWidth;
     double required=pairs.Children.Cast<DockPanel>().Max(row=>row.Children.Cast<TextBlock>().Sum(b=>{
      b.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));return b.DesiredSize.Width;
     }));
     int columns=width>=2*(required+13)?2:1;
     if(columns==pairs.Columns)return;
     pairs.Columns=columns;
     for(int i=0;i<pairs.Children.Count;i++){
      var row=(DockPanel)pairs.Children[i];
      row.Margin=columns==1?new Thickness():i%2==0?new Thickness(0,0,9,0):new Thickness(9,0,0,0);
     }
    };
    box.Children.Add(pairs);
    if(!synced&&incomplete)box.Children.Add(Para("配装有缺件或未识别项，请核对下方记录。",Gold));
   }
   if(ReadAttributes(recorded) is {} observed){Paint(observed,true);return;}
   if(member==null){
    loading.Text="暂不能计算。"+(issue??"请先导入已装备的武器和圣遗物。");
    return;
   }
   var key=member.ToJsonString();
   if(panelCache.TryGetValue(key,out var known)){Paint(known,false);return;}
   _=Compute();
   async Task Compute(){
    using var request=panelRequest=new CancellationTokenSource();
    var token=request.Token;
    try{
     // Rapid keyboard selection should only start a process for the last row.
     await Task.Delay(110,token);
     if(!IsLoaded||!details.Children.Contains(card))return;
     var sample=win.db["presets"][3].Copy();
     var c=member.Copy();c["hp"]=100;c["energy"]=-1;
     sample["team"]=new Arr(c);
     sample["steps"]=new Arr(new Obj{{"who",0},{"key","wait"},{"times",59},{"params",""},{"zone",1}});
     sample["iterations"]=1;sample["duration"]=1;sample["fixedSeed"]=1;
     var report=await Bridge("run",sample,new Obj{{"spatial",false},{"decisions",false}},token);
     if(token.IsCancellationRequested||!IsLoaded||!details.Children.Contains(card))return;
     var stats=ReadAttributes(report["frames"].At(0).At(7).At(0));
     if(stats==null)throw new InvalidDataException("引擎没有返回开场属性。");
     if(panelCache.Count>=128)panelCache.Clear();
     panelCache[key]=stats;
     Paint(stats,false);
    }catch(Exception e){
     if(token.IsCancellationRequested)return;
     loading.Foreground=B(Gold);
     loading.Text="面板计算失败，请核对配装或刷新重试。";loading.ToolTip=e.Message;
    }finally{if(panelRequest==request)panelRequest=null;}
   }
  }
 }
}
