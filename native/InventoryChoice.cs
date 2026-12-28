using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 // 仅限定搜索中的可选实例。占用、预留、跨队互斥仍由试配引擎统一核对。
 sealed class InventoryChoice:Window {
  static readonly string[] Slots=["花","羽","沙","杯","冠","武器"];
  readonly MainWin win;
  readonly Dictionary<int,List<InventoryLine>> choices=new();
  readonly ComboBox slot=Pick(Slots,0,null,84);
  readonly TextBox query=Box("",176),detail=TextArea(90,true);
  readonly TextBlock summary=Para("",Gold);
  readonly Button set,clear;
  internal readonly DataGrid TableView=Table(("物品","Name",0),("数值","Value",154),("装备者","Who",88),("状态","Status",73));
  internal Dictionary<int,string> Chosen{get;}
  internal bool Accepted{get;private set;}
  internal InventoryChoice(MainWin main,Window owner,InventorySnapshot snapshot,string actor,Dictionary<int,string> current,IReadOnlySet<string> eligible=null){
    win=main;Owner=owner;Chosen=new(current);
    Title="限定试配装备  /  "+win.Name(actor);
    FontFamily=owner.FontFamily;FontSize=13;Background=B(PanelBg);Foreground=B(White);UseLayoutRounding=true;
    MinWidth=508;MinHeight=360;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
    Width=Math.Min(985,DesktopBounds.Visible.Width);Height=Math.Min(645,DesktopBounds.Visible.Height);
    var weaponType=win.people.GetValueOrDefault(actor)?["type"].Str();
    for(int i=0;i<6;i++)choices[i]=[];
    foreach(var x in snapshot.Items){
      if(eligible!=null&&!eligible.Contains(x["id"].Str()))continue;
      if(x["missing"].Yes()||x["omit"].Yes()||x["usable"]?.Yes()==false)continue;
      if(x["kind"].Str()=="artifacts")choices[x["slot"].I()].Add(new InventoryLine(win,x));
      if(x["kind"].Str()=="weapons"&&x["type"].Str()==weaponType)choices[5].Add(new InventoryLine(win,x));
    }
    slot.SelectedIndex=Enumerable.Range(0,6).FirstOrDefault(i=>choices[i].Count>0);
    set=Btn("指定选中件",Choose,true);clear=Btn("此部位不限",()=>{Chosen.Remove(slot.SelectedIndex);Change();});
    if(eligible!=null){
      slot.IsEnabled=false;
      Title="从筛选后的空闲装备指定一件  /  "+win.Name(actor);
      clear.Content="取消指定";
    }
    TableView.Columns[1].SortMemberPath="Rank";
    TableView.SelectionChanged+=(_,_)=>Describe();
    query.TextChanged+=(_,_)=>Filter();
    slot.SelectionChanged+=(_,_)=>Filter();
    var header=Block(Col(Wrap(T("部位"),slot,T("名称、词条或编号"),query,set,clear),summary),Bar,6);
    var buttons=Wrap(Btn("采用并返回",Accept,true));
    if(eligible==null)buttons.Children.Add(Btn("全部不限",()=>{Chosen.Clear();Change();}));
    buttons.Children.Add(Btn("取消",Close));
    var footer=Block(Col(Para(eligible==null?"只限制本次搜索。借用、预留、禁止拆借和队友占用仍须通过试配检查。":
      "仅列出本部位符合筛选条件的空闲实物。先点「指定选中件」，再点「采用并返回」。原背包保持不变。"),buttons),Bar,6);
    Content=Fit(Docked(Split(true,TableView,detail,.66,455,224),header,footer),750,415);
    Filter();
  }
  void Filter(){
    var words=query.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    var hits=choices[slot.SelectedIndex].Where(line=>words.All(w=>line.Search.Contains(w,StringComparison.OrdinalIgnoreCase))).ToList();
    TableView.ItemsSource=hits;
    TableView.SelectedItem=hits.FirstOrDefault(x=>x.Id==Chosen.GetValueOrDefault(slot.SelectedIndex))??hits.FirstOrDefault();
    if(TableView.SelectedItem!=null)TableView.ScrollIntoView(TableView.SelectedItem);
    Describe();Change();
  }
  void Describe(){
    var line=TableView.SelectedItem as InventoryLine;
    set.IsEnabled=line!=null;
    detail.Text=line==null?"此部位没有符合条件的库存。":win.InventoryDetail(line.Item);
    detail.ScrollToHome();
  }
  internal void Choose(){
    if(TableView.SelectedItem is not InventoryLine line)return;
    Chosen[slot.SelectedIndex]=line.Id;Change();
  }
  void Change(){
    clear.IsEnabled=Chosen.ContainsKey(slot.SelectedIndex);
    summary.Text=Chosen.Count==0?"未指定实例，所选部位将从可用背包中搜索。":"已指定　"+string.Join("　",Chosen.OrderBy(x=>x.Key).Select(x=>Slots[x.Key]+" #"+x.Value[..8]));
  }
  internal void Accept(){Accepted=true;Close();}
 }
}
