namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials {
  sealed class SlotFilter {
   internal int Slot;
   internal string[] Sets,Mains;
   internal string Id;
   internal ComboBox Set,Main,Level;
   internal TextBlock Title,Details;
   internal Button Select,Unpin;
   internal Expander Fold;
   internal Obj Rule(int skipPin){
    var spec=new Obj{{"slot",Slot}};
    if(Set.SelectedIndex>0)spec["set"]=Sets[Set.SelectedIndex-1];
    if(Main.SelectedIndex>0)spec["main"]=Mains[Main.SelectedIndex-1];
    if(Level.SelectedIndex>0)spec["minLevel"]=Level.SelectedIndex;
    if(!string.IsNullOrEmpty(Id)&&skipPin!=Slot)spec["itemId"]=Id;
    return spec;
   }
   internal void Clear(){Set.SelectedIndex=Main.SelectedIndex=Level.SelectedIndex=0;Id=null;}
  }
  readonly List<SlotFilter> filters=[];
  GapTrial gapRange;
  TextBlock poolCount;
  bool adjusting;
  Arr GapRules(int skipPin=-1)=>McpArr(filters.Select(f=>f.Rule(skipPin)).Where(o=>o.Count>1));
  void ChangeGapFilters(Action change){
   adjusting=true;
   try{change();}finally{adjusting=false;}
   RefreshGapRange();
  }
  static void DisplayGapCounts(ComboBox field,IEnumerable<string> names,IEnumerable<int> counts){
   var labels=names.Zip(counts,(name,count)=>name+"　· "+count+" 件").ToArray();
   if(field.Items.Cast<string>().SequenceEqual(labels))return;
   var current=field.SelectedIndex;
   field.ItemsSource=labels;
   field.SelectedIndex=current;
  }
  void RefreshGapRange(){
   if(adjusting)return;
   InvalidateResult();
   gapRange=gaps.Narrow(GapRules());
   adjusting=true;
   try{UpdateGapLabels();}finally{adjusting=false;}
  }
  void UpdateGapLabels(){
   foreach(var f in filters){
    int slot=f.Slot,remain=gapRange.Available[slot].Count,max=gaps.Available[slot].Count;
    var count=gapRange.CountsFor(slot);
    DisplayGapCounts(f.Set,new[]{"不限套装"}.Concat(f.Sets.Select(k=>win.db["sets"][k].Str())),
      new[]{count.AnySet}.Concat(f.Sets.Select(s=>count.Sets[s])));
    DisplayGapCounts(f.Main,new[]{"不限主词条"}.Concat(f.Mains.Select(k=>win.db["stats"][k].Str())),
      new[]{count.AnyMain}.Concat(f.Mains.Select(m=>count.Mains[m])));
    DisplayGapCounts(f.Level,Enumerable.Range(0,21).Select(i=>i==0?"不限等级":"+"+i+" 及以上"),count.AtLeast);
    f.Title.Text=EquippedParts[slot]+$"　{remain} / {max} 件";
    f.Title.Foreground=B(remain==0?Gold:f.Rule(-1).Count>1?Green:White);
    var selected=f.Id!=null;
    f.Select.Content=selected?"改选一件…":"指定一件…";
    f.Select.IsEnabled=remain!=0||selected&&gaps.Narrow(GapRules(slot)).Available[slot].Count>0;
    f.Unpin.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
    var parts=new List<string>();
    if(selected){
     var x=gaps.Eligible[f.Id];
     parts.Add(x["name"].Str()+" +"+x["level"]+"  #"+f.Id[..Math.Min(8,f.Id.Length)]);
    }
    if(f.Set.SelectedIndex>0)parts.Add(win.db["sets"][f.Sets[f.Set.SelectedIndex-1]].Str());
    if(f.Main.SelectedIndex>0)parts.Add(win.db["stats"][f.Mains[f.Main.SelectedIndex-1]].Str());
    if(f.Level.SelectedIndex>0)parts.Add("≥ +"+f.Level.SelectedIndex);
    if(selected&&remain==0)parts.Add("指定件与当前条件冲突");
    f.Details.Text=string.Join(" · ",parts);
    f.Details.Visibility=parts.Count==0?Visibility.Collapsed:Visibility.Visible;
    f.Details.Foreground=B(remain==0?Gold:Dim);
   }
   var warning=gapRange.Blocked;
   run.IsEnabled=running==null&&warning==null;
   poolCount.Foreground=B(warning==null?Blue:Gold);
   if(warning!=null){poolCount.Text=warning;return;}
   var total=gapRange.Combinations;
   var note=!int.TryParse(budget.Text,out int n)||n<1||n>512?"候选上限应为 1 至 512":
    n>=total?(AllParts?"可全部比较":"预算可覆盖全部组合"):"本次最多比较 "+n+(AllParts?" 件":" 种");
   poolCount.Text="可选 "+total.ToString("N0",CultureInfo.InvariantCulture)+(AllParts?" 件　":" 种组合　")+note;
  }
  InventoryChoice GapPicker(SlotFilter f){
   var eligible=gaps.Narrow(GapRules(f.Slot)).Available[f.Slot].ToHashSet();
   var chosen=new Dictionary<int,string>();
   if(f.Id!=null&&eligible.Contains(f.Id))chosen.Add(f.Slot,f.Id);
   return new InventoryChoice(win,this,snapshot,gaps.Entry.Id,chosen,eligible);
  }
  void ChooseGap(SlotFilter f){
   var picker=GapPicker(f);picker.ShowDialog();
   if(!picker.Accepted)return;
   f.Id=picker.Chosen.GetValueOrDefault(f.Slot);
   RefreshGapRange();
  }
  void AddGapFilters(StackPanel rows){
   poolCount=Para("",Blue);
   var all=Btn("全部不限",()=>ChangeGapFilters(()=>filters.ForEach(f=>f.Clear())),false,"清除本次的套装、主词条、等级和指定实物。");
   var max=Btn("只看 +20",()=>ChangeGapFilters(()=>filters.ForEach(f=>f.Level.SelectedIndex=20)),false,
     "把所有可试部位的最低强化等级设为 20，保留其他筛选条件。");
   all.Tag="gap-reset";max.Tag="gap-max";
   rows.Children.Add(Wrap(max,all));rows.Children.Add(poolCount);
   foreach(int slot in gaps.Slots){
    if(gaps.Locked(slot)){
     rows.Children.Add(Para(EquippedParts[slot]+"　原件禁借，已保留。",Dim));
     continue;
    }
    var gear=gaps.Available[slot].Select(id=>gaps.Eligible[id]).ToArray();
    var sets=gear.Select(x=>x["key"].Str()).Distinct().OrderBy(k=>win.db["sets"][k].Str()).ToArray();
    var mains=gear.Select(x=>x["main"].Str()).Distinct().OrderBy(k=>win.db["stats"][k].Str()).ToArray();
    var f=new SlotFilter{Slot=slot,Sets=sets,Mains=mains,Title=T("",White,13,true),Details=Para(""),
      Set=Pick(new[]{"不限套装"}.Concat(sets.Select(k=>win.db["sets"][k].Str()))),
      Main=Pick(new[]{"不限主词条"}.Concat(mains.Select(k=>win.db["stats"][k].Str()))),
      Level=Pick(Enumerable.Range(0,21).Select(i=>i==0?"不限等级":"+"+i+" 及以上"))};
    filters.Add(f);
    f.Set.Tag="gap-set-"+slot;f.Main.Tag="gap-main-"+slot;f.Level.Tag="gap-level-"+slot;
    f.Main.ToolTip="切换主词条后可用的件数，其他条件保持不变。";
    f.Level.ToolTip="只更改最低等级时，可以选择多少件。";
    f.Select=Btn("",()=>ChooseGap(f));f.Select.Tag="gap-pin-"+slot;
    f.Unpin=Btn("取消指定",()=>{f.Id=null;RefreshGapRange();});f.Unpin.Tag="gap-unpin-"+slot;
    var clear=Btn("清空本栏",()=>ChangeGapFilters(f.Clear));clear.Tag="gap-clear-"+slot;
    f.Set.ToolTip="只更改这一个部位的套装时可以选多少件。套装效果按最终配装判定。";
    foreach(var field in new[]{f.Set,f.Main,f.Level})field.SelectionChanged+=(_,_)=>RefreshGapRange();
    f.Fold=new Expander{Header=f.Title,Tag="gap-fold-"+slot,IsExpanded=!AllParts&&filters.Count==1,Foreground=B(Blue),Margin=M(0,2),
      HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=Col(
       Labelled("套装",f.Set,69),Labelled("主词条",f.Main,69),Labelled("等级",f.Level,69),
       Wrap(f.Select,f.Unpin,clear))};
    if(AllParts)((StackPanel)f.Fold.Content).Children.Insert(0,Para("原件　"+OriginalLabel(slot),Dim));
    rows.Children.Add(Col(f.Fold,f.Details));
   }
   budget.TextChanged+=(_,_)=>RefreshGapRange();
   RefreshGapRange();
  }
 }
}
