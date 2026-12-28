using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class EquippedWindow {
  internal GapTrial TryGap(bool solo,int? replace=null,bool allParts=false){
   CheckFresh();
   var current=FocusedRow?.Build;
   var gap=win.PrepareGaps(snapshot,current,source,solo,replace,allParts);
   WorkRequire(gap.Blocked==null,gap.Blocked,"gap_unavailable");
   return gap;
  }
  void ShowGaps(bool solo,int? replace=null,bool allParts=false){
   try{
    var gap=TryGap(solo,replace,allParts);
    var trial=new InventoryTrials(win,this,snapshot,gap:gap);
    trial.ShowDialog();
    CheckFresh();
   }catch(Exception e){Tell(e.Message,Gold);}
   Busy();
  }
  void OfferGaps(EquippedBuild found){
   if(found.GapBaseline==null)return;
   var panel=Col();
   card.Children.Add(Block(panel,Bar,6));
   var actions=Wrap(T("试补缺件",Blue,13,true));
   panel.Children.Add(actions);
   var notes=new List<string>();
   GapTrial shown=null;
   void Offer(bool solo){
    try{
     var gap=win.PrepareGaps(snapshot,found,source,solo);
     shown??=gap;
     if(gap.Blocked==null)actions.Children.Add(Btn(gap.Scope+"…",()=>ShowGaps(solo),false,
      solo?"单独测试一次普通攻击，不改变当前队伍":"固定其他队员和动作，只比较缺件补齐前后"));
    }catch(McpException e){notes.Add(e.Message);}
   }
   if(source["team"].AsArray().Any(x=>x["id"].Str()==found.Id))Offer(false);
   Offer(true);
   if(shown!=null){
    panel.Children.Add(Para("空闲可选　"+shown.Counts,White));
    if(shown.Blocked!=null)notes.Add(shown.Blocked);
    panel.Children.Add(Para("缺件可能是漏扫。试算先按空位计算，再从空闲装备中试补，不更改已装备记录。",Dim));
   }
   foreach(string reason in notes.Distinct())panel.Children.Add(Para(reason,Gold));
  }
 }
 sealed partial class InventoryTrials {
  readonly GapTrial gaps;
  Action<bool> showGapPane;
  FrameworkElement GapLayout(FrameworkElement header,FrameworkElement results){
   // Keep the same controls and selection when a narrow window changes panes.
   var grid=Split(true,settings,results,354,308,518);
   var splitter=grid.Children[1];
   var cols=grid.ColumnDefinitions;
   var controls=Btn("筛选条件",()=>showGapPane(false));controls.Tag="gap-show-settings";
   var candidates=Btn("候选与复算",()=>showGapPane(true));candidates.Tag="gap-show-results";
   var nav=Block(Wrap(controls,candidates),Back,3);nav.Visibility=Visibility.Collapsed;
   var body=Docked(grid,Col(header,nav));
   bool narrow=false,showResults=false;
   var first=cols[0].Width;var last=cols[2].Width;
   void Adapt(){
    var w=body.ActualWidth;
    if(w<=0)return;
    bool next=w<882;
    if(next&&!narrow){first=cols[0].Width;last=cols[2].Width;}
    bool restore=narrow&&!next;
    narrow=next;
    nav.Visibility=narrow?Visibility.Visible:Visibility.Collapsed;
    splitter.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
    controls.Background=B(!showResults?"#30506B":Bar);candidates.Background=B(showResults?"#30506B":Bar);
    settings.Visibility=(!narrow||!showResults)?Visibility.Visible:Visibility.Collapsed;
    results.Visibility=(!narrow||showResults)?Visibility.Visible:Visibility.Collapsed;
    cols[0].MinWidth=narrow?0:308;cols[2].MinWidth=narrow?0:518;
    cols[1].Width=new(narrow?0:5);
    if(narrow){
     cols[0].Width=showResults?new(0):new(1,GridUnitType.Star);
     cols[2].Width=showResults?new(1,GridUnitType.Star):new(0);
    }else{
     if(restore){cols[0].Width=first;cols[2].Width=last;}
     if(cols[0].Width.IsAbsolute&&cols[0].Width.Value>w-523)cols[0].Width=new(w-523);
    }
   }
   showGapPane=value=>{showResults=value;Adapt();};
   body.SizeChanged+=(_,_)=>Adapt();
   return body;
  }
  string Baseline=>gaps==null?"原轴":Swapping?"原装":"空位基准";
  string GapRowLabel(J row){
   return string.Join("　",row["swaps"].AsArray().OrderBy(s=>s["slot"].I()).Select(s=>{
    var a=byId[s["id"].Str()];
    string label=new[]{"花","羽","沙","杯","冠"}[s["slot"].I()];
    if(Swapping)label=(AllParts?label+" · ":"")+a["name"].Str()+" +"+a["level"].I();
    return label+" · "+win.InventStat(a["main"].Str(),a["value"]);
   }));
  }
  static string GapStats(J st){
   var exact=st["combinations"].Str();
   if(decimal.TryParse(exact,NumberStyles.None,CultureInfo.InvariantCulture,out decimal total))exact=total.ToString("N0",CultureInfo.InvariantCulture);
   if(st["parts"] is Arr)return $"实算 {st["assessed"]} / {exact} 件　"+(st["complete"].Yes()?"已全部比较":"仅比较部分，可能遗漏更优项")+"　点部位查看首选";
   var breadth=string.Join("　",st["vacancies"].AsArray().Where(x=>x["mainTotal"].I()>1)
    .Select(x=>EquippedParts[x["slot"].I()]+" "+x["mainTried"]+"/"+x["mainTotal"]));
   return $"共 {exact} 种组合　实算 {st["assessed"]} 种　上限 {st["budget"]}　"+(st["complete"].Yes()?"已全部比较":"仅比较部分组合，可能还有更优搭配")+
    (breadth.Length>0?"\n已试主词条　"+breadth:"");
  }
  Obj GapSettings(long chosenSeed){
   var input=new Obj{{"seed",chosenSeed},{"budget",Integer(budget,"候选预算")},{"samples",Integer(samples,"样本数")},
     {"limits",new Arr(teamLimits[0].Read(0,goal.SelectedIndex==3))},{"stable",stable.IsChecked==true},
     {"goal",new[]{"dps","total","wait","window"}[goal.SelectedIndex]}};
   gapRange=gaps.Narrow(GapRules());
   gapRange.Configure(input);
   return input;
  }
  FrameworkElement GapInputs(J p){
   var metric=new TeamMetricFields(win,p);teamLimits.Add(metric);UpdateTeams();
   goal.SelectedIndex=gaps.Solo?1:0;budget.Text=AllParts?"128":"24";
   stable.IsChecked=false;
   if(gaps.Solo)stable.Visibility=Visibility.Collapsed;
   else if(p["ignore"].Yes())stable.IsEnabled=false;
   goal.SelectionChanged+=(_,_)=>{if(goal.SelectedIndex==3)metric.Panel.IsExpanded=true;};
   list.Columns[3].Header=Swapping?"对原装":"对空位";list.Columns[6].Header=AllParts?"部位、套装和主词条":Swapping?"候选套装和主词条":"试补部位和主词条";
   list.Columns[4].Visibility=list.Columns[5].Visibility=Visibility.Collapsed;
   group.Visibility=Visibility.Collapsed;
   status.Text=AllParts?"每次只换一个部位，各部位按顺序轮流试。原装单独计算。":Swapping?"仅换"+gaps.Names+"。原件单独计算，不占候选名额。":"确认缺件后开始试配。每一项候选都使用同一份扫描结果，只试补缺少的部位。";
   var scope=gaps.Solo?"单人对一名木桩使用一次普通攻击，统计 8 秒内的伤害。结果仅供本次比较。":
     "沿用队伍和动作，所选角色使用扫描到的练度、武器和已穿戴的圣遗物。其他队员保持不变。";
   var rows=Col(T(gaps.Entry.Title+"　·　"+gaps.Scope,White,15,true),Para(scope),
     T(AllParts?"原装 · 每次只换一件":Swapping?"原件 · "+gaps.Names:Baseline,Gold,14,true),Para(AllParts?"各部位与同一套原装比较，收益不能相加。可展开部位查看原件及筛选条件。":Swapping?OriginalLabel():"缺件处属性为零，不计套装效果。如果实际穿戴了装备，请先核对有无漏扫。"),
     T("可用的空闲圣遗物",Green,14,true));
   AddGapFilters(rows);
   var controls=Col(rows,Para("只用明确空闲的库存。排除已预留、禁借、忽略和无法结算的物品。"),
    T("试算条件",White,14,true),Wrap(goal,stable),Wrap(T("候选上限"),budget,T("样本"),samples),
    Wrap(T("固定种子"),seed),metric.Panel,
    Para("所有候选与"+Baseline+"共用种子和时长。候选过多时只试算一部分，可提高上限。"));
   return TrialControls(controls);
  }
 }
}
