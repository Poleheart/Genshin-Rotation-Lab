namespace Rotation;

partial class MainWin {
 sealed class HitLens {
   readonly MainWin w;readonly TextBox query;readonly DataGrid grid;readonly Action update;
   readonly Button choose,star;readonly bool primary;
   internal readonly FrameworkElement Tools;
   internal HitSelection Choice {get;private set;}=HitSelection.All;
   internal HitSelection Current=>Choice with{Query=LogQuery(query.Text)};
   internal int Count {get;private set;}
   internal double Sum {get;private set;}
   bool applying;
   internal HitLens(MainWin owner,DataGrid grid,TextBox search,Action update,bool primary=false){
     w=owner;this.grid=grid;query=search;this.update=update;this.primary=primary;
     query.MaxLength=256;
     choose=QuietAction("筛选",Open,"按角色、技能、反应、目标、元素或暴击筛选");
     star=QuietAction("☆",Bookmarks,"收藏本次筛选和显示列，或打开收藏");
     choose.Tag="hits.filter";star.Tag="hits.bookmarks";
     Tools=Row(choose,star);
     RefreshLabel();
   }
   void RefreshLabel(){
     bool narrow=w.ActualWidth<1000;
     int n=Choice.Count;
     choose.Content=n==0?"筛选":narrow?"筛 "+n:"筛选 "+n;
     choose.Foreground=B(n==0?White:Green);
     choose.ToolTip=n==0?"按角色、技能、反应、目标、元素或暴击筛选":string.Join("  ·  ",Choice.Labels(w.HitActorTitle));
     star.Content=w.workspaceBook?.HitViews?.Any(v=>v.Conditions==Current)==true?"★":"☆";
     star.Foreground=B(star.Content.ToString()=="★"?Gold:White);
   }
   internal void PickActor(int index){
     if(applying||index<0||index>w.hitActorIds.Length)return;
     Choice=Choice with{ActorId=index==0?"":w.hitActorIds[index-1]};
     RefreshLabel();
   }
   internal void Rebind(){
     if(!primary)return;
     var prior=w.changing;w.changing=true;
     try{
       var items=new List<string>{"全部角色"};items.AddRange(w.chart.Names);
       int index=Choice.ActorId==""?0:Array.IndexOf(w.hitActorIds,Choice.ActorId)+1;
       if(index==0&&Choice.ActorId!=""){index=items.Count;items.Add("未入队");}
       w.actorFilter.ItemsSource=items;w.actorFilter.SelectedIndex=index;
     }finally{w.changing=prior;}
   }
   internal void Apply(HitSelection value){
     if(value?.Valid!=true)throw new InvalidDataException("逐击筛选条件无效。");
     applying=true;
     try{
       Choice=value with{Query=""};
       Rebind();
       if(query.Text!=value.Query)query.Text=value.Query;
     }finally{applying=false;}
     RefreshLabel();update();
   }
   internal void Refresh(TextBlock info){
     if(applying)return;
     var selection=Current;
     var items=w.chart.Hits.Where(h=>selection.Matches(h,w.hitActorIds)).ToList();
     grid.ItemsSource=items;Count=items.Count;Sum=items.Sum(h=>h.Damage);
     var total=new PreferenceTotal(Count+" / "+w.chart.Hits.Length+" 击   ·   合计 ",Sum);
     info.Tag=total;info.Text=total.Formatted;
     var labels=string.Join(" · ",selection.Labels(w.HitActorTitle));
     info.ToolTip="单次样本  "+total.Formatted+(labels==""?"":"\n"+labels);
     if(Count==0&&selection.Count>0){info.Tag=null;info.Text="没有符合条件的命中，点「筛选」调整或清除。";}
     info.Foreground=B(Count==0&&selection.Count>0?Gold:Dim);
     RefreshLabel();
   }
   internal FrameworkElement Standalone(TextBlock total){
     var clear=QuietAction("清除",()=>Apply(HitSelection.All),"清除全部逐击筛选");
     var left=T("查找",Dim,12);
     query.Width=double.NaN;query.MinWidth=24;
     var row=Docked(query,left:left,right:Row(Tools,clear));
     row.SizeChanged+=(_,e)=>{
       bool small=UiUnits(e.NewSize.Width)<288;
       Display(left,!small);clear.Content=small?"×":"清除";
     };
     total.TextWrapping=TextWrapping.Wrap;total.Margin=M(8,2);
     return Col(row,total);
   }
   internal void Open(){
     var filter=Current;
     var panel=Col(T("筛选逐击伤害",Blue,15,true));
     panel.Width=334;
     var count=Para("",Dim);var all=w.chart.Hits;
     void Preview(){
       var matches=all.Where(h=>filter.Matches(h,w.hitActorIds)).ToList();
       count.Text=matches.Count+" / "+all.Length+" 击   ·   合计 "+PreferenceTables.Damage(matches.Sum(h=>h.Damage),1);
       count.Foreground=B(matches.Count==0?Gold:Green);
     }
     void Select(string text,string tag,string value,IEnumerable<string> range,Action<string> onChange,Func<string,string> label=null){
       var keys=new[]{""}.Concat(range.Where(k=>!string.IsNullOrEmpty(k)).Distinct()).ToList();
       bool absent=!keys.Contains(value);
       if(absent)keys.Add(value);
       string Name(string s)=>s==""?"全部":(absent&&value==s?"当前无匹配 · ":"")+(label?.Invoke(s)??s);
       var pick=KeyPick(keys.Select(k=>(k,Name(k))),value,k=>{onChange(k);Preview();});
       pick.Tag="hit."+tag;pick.ToolTip=text;pick.IsTextSearchEnabled=true;
       var title=T(text,Dim,13);title.Width=68;
       panel.Children.Add(Docked(pick,left:title));
     }
     Select("角色","actor",filter.ActorId,w.hitActorIds,k=>filter=filter with{ActorId=k},w.HitActorTitle);
     Select("伤害来源","skill",filter.Skill,all.Select(h=>h.Skill),k=>filter=filter with{Skill=k});
     Select("反应","reaction",filter.Reaction,all.Select(h=>HitSelection.ReactionName(h.Reaction)),k=>filter=filter with{Reaction=k});
     Select("目标","target",filter.Target?.ToString()??"",all.Select(h=>h.Target).Distinct().Order().Select(n=>n.ToString()),
       k=>filter=filter with{Target=k==""?null:int.Parse(k)},k=>w.HitTargetTitle(int.Parse(k)));
     Select("元素","element",filter.Element,all.Select(h=>h.Element),k=>filter=filter with{Element=k});
     Select("暴击","critical",filter.Critical is {} c?c?"暴击":"未暴击":"",["暴击","未暴击"],
       k=>filter=filter with{Critical=k==""?null:k=="暴击"});
     var text=Box(filter.Query);text.ToolTip="搜索名称或伤害来源";text.MaxLength=256;
     text.TextChanged+=(_,_)=>{filter=filter with{Query=LogQuery(text.Text)};Preview();};
     var key=T("关键字",Dim,13);key.Width=68;
     panel.Children.Add(Docked(text,left:key));panel.Children.Add(count);
     void Finish(HitSelection value){w.HideWorkspacePopup();Apply(value);w.SaveWorkspace();}
     var ok=Btn("应用筛选",()=>Finish(filter),true);
     ok.Tag="hits.apply";
     panel.Children.Add(Docked(new Border(),right:Row(Btn("清除全部",()=>Finish(HitSelection.All)),ok)));
     panel.PreviewKeyDown+=(_,e)=>{
       if(e.Key!=Key.Enter||Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})return;
       e.Handled=true;Finish(filter);
     };
     Preview();w.ShowWorkspacePopup(choose,ScrollCommands(panel));
   }
   internal HitBookmark Save(string value){
     string name=CleanTabName(value,"");var items=w.workspaceBook.HitViews;
     if(string.IsNullOrWhiteSpace(name))throw new InvalidOperationException("请给收藏取一个名称。");
     if(items.Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("已有同名收藏，请换一个名称。");
     if(items.Count>=32)throw new InvalidOperationException("已收藏 32 份视图，可先移除一份。");
     var bookmark=new HitBookmark(name,Current,ReadTableView(new(grid)).Columns);
     if(!ValidHitBookmark(bookmark))throw new InvalidOperationException("收藏的筛选条件无效。");
     items.Add(bookmark);RefreshLabel();w.SaveWorkspace();return bookmark;
   }
   internal void Recall(HitBookmark item){
     w.ApplyTableView(new(grid),new(){Columns=item.Columns},false);
     Apply(item.Conditions);w.SaveWorkspace();
   }
   internal void Bookmarks(){
     var title=string.Join(" · ",Current.Labels(w.HitActorTitle));
     var text=Box(CleanTabName(title,"全部逐击"));text.MaxLength=40;text.Tag="hits.name";
     var note=Para(w.workspaceReadOnly?"当前使用临时布局，收藏仅保留到本次关闭。":"保留筛选和显示列，跟随新样本计算。",Dim);
     var panel=Col(T("收藏逐击视图",Gold,15,true));
     panel.Width=324;
     var body=Col();
     void Refresh(){
       body.Children.Clear();
       foreach(var item in w.workspaceBook.HitViews){
         var open=Btn(item.Name,()=>{w.HideWorkspacePopup();Recall(item);},false,
           string.Join(" · ",item.Conditions.Labels(w.HitActorTitle)));
         open.HorizontalContentAlignment=HorizontalAlignment.Left;
         var remove=QuietAction("移除",()=>{w.workspaceBook.HitViews.Remove(item);Refresh();w.SaveWorkspace();},"从本机收藏中移除");
         body.Children.Add(Docked(open,right:remove));
       }
       RefreshLabel();
     }
     var add=Btn("收藏",()=>{
       try{Save(text.Text);Refresh();note.Text="已收藏，可在任意逐击表中打开。";note.Foreground=B(Green);}
       catch(InvalidOperationException e){note.Text=e.Message;note.Foreground=B(Gold);}
     },true);
     add.Tag="hits.add";
     panel.Children.Add(Docked(text,right:add));panel.Children.Add(note);panel.Children.Add(body);Refresh();
     w.ShowWorkspacePopup(star,ScrollCommands(panel));text.SelectAll();
   }
 }
}
