namespace Rotation;

partial class MainWin {
 sealed partial class InventoryImport {
  string expandToken="";
  Dictionary<string,J> originalById;
  void AddMatchChoices(InventoryLine row,Arr candidates,TextBlock scanned,WrapPanel choices){
   originalById??=original.Items.ToDictionary(x=>x["id"].Str());
   string Candidate(J x){
     var item=new InventoryLine(win,x);
     var hints=new List<string>{item.Who};
     if(x["pinned"].Yes())hints.Add("禁借");
     if(x["reserve"].Str()!="")hints.Add("预留 "+x["reserve"].Str());
     if(x["missing"].Yes())hints.Add("未找到");
     if(x["lock"].Yes())hints.Add("已锁定");
     if(item.Type=="artifacts"&&x["unactivated"] is Arr pending&&pending.Count>0)
       hints.Add("未激活 "+string.Join("、",pending.Select(v=>win.InventStat(v[0].Str(),v[1]))));
     else hints.Add(item.Value);
     hints.Add(item.Id[..Math.Min(8,item.Id.Length)]);
     return string.Join(" · ",hints);
   }
   var all=candidates.Select(k=>{
     string id=k.Str();var x=originalById[id];var label=Candidate(x);
     return (id,x,label,search:label+" "+id);
   }).ToArray();
   var shown=all;
   var pick=Pick(all.Select(x=>x.label));
   pick.Tag="inventory-old-candidates";
   var count=T("",Blue,12,true);
   var previous=Para("");
   var link=Btn("关联所选旧件",async()=>{
      if(pick.SelectedIndex>=0&&pick.SelectedIndex<shown.Length)await Decide(row,"link:"+shown[pick.SelectedIndex].id);
   },true);
   void ShowCandidate(){
     count.Text=$"可能对应的旧件  ·  {shown.Length} 件";
     link.IsEnabled=pick.SelectedIndex>=0;pick.IsEnabled=shown.Length>0;
     if(!link.IsEnabled){
       pick.ToolTip=null;previous.Text="没有符合条件的旧件。";return;
     }
     var candidate=shown[pick.SelectedIndex];
     previous.Text=win.InventoryDetail(candidate.x);pick.ToolTip=candidate.label;
   }
   pick.SelectionChanged+=(_,_)=>ShowCandidate();ShowCandidate();
   actions.Children.Add(count);
   if(row.Preview["moreCandidates"].Yes()){
     actions.Children.Add(Btn("展开全部候选",async()=>{
       if(running!=null)return;
       expandToken=row.Token;await Prepare(row.Token);
     },false,"只为选中行读取更多候选，可按装备者、预留队伍或本地编号筛选。"));
   }else if(all.Length>8){
     var query=Box();query.Tag="inventory-old-filter";
     query.ToolTip="按装备者、禁借、锁定、预留队伍、未激活词条或本地编号筛选，用空格分隔。";
     var none=Para("没有符合条件的旧件。请清空或调整筛选条件。",Gold);
     none.Visibility=Visibility.Collapsed;
     query.TextChanged+=(_,_)=>{
       var terms=query.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
       shown=terms.Length==0?all:all.Where(o=>terms.All(t=>o.search.Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray();
       pick.ItemsSource=shown.Select(x=>x.label).ToArray();
       pick.SelectedIndex=shown.Length>0?0:-1;none.Visibility=shown.Length==0?Visibility.Visible:Visibility.Collapsed;
       ShowCandidate();
     };
     actions.Children.Add(Col(T("筛选旧件 · 装备者、标记、词条或编号",Dim,12),query,none));
   }
   actions.Children.Add(pick);actions.Children.Add(Wrap(link));
   actions.Children.Add(choices);
   actions.Children.Add(Col(T("本次扫描",Blue,12,true),scanned,T("所选旧件",Blue,12,true),previous));
  }
 }
}
