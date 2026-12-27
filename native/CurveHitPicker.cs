namespace Rotation;
partial class MainWin {
 sealed partial class CurvePane {
   internal int queryActor=-1,queryTarget,queryStart,queryWindow=1;
   internal bool queryContact;
   internal string queryFilter="";
   internal CurveItem[] HitChoices(){
     var items=new List<CurveItem>();
     void Entry(int index,string op){
       var q=new StrikeQuery(queryActor,queryTarget,queryFilter.Trim(),queryContact,queryWindow,queryStart,index,op);
       var item=q.Describe();book.Describe(item);items.Add(item);
     }
     foreach(int i in StrikeQuery.Columns){
       Entry(i,"sum");Entry(i,"avg");Entry(i,"peak");
       if(i==6)foreach(string op in new[]{"count","crit","first","last"})Entry(i,op);
     }
     return items.ToArray();
   }
   bool foldFilters,filterActive;
   readonly Border hitFields=new();
   readonly TextBlock hitSummary=T("",Dim,11);
   Button hitButton;
   IEnumerable<(string Kind,string Name,int Count)> Suggestions(){
     var rows=book.Hits.Where(h=>(queryActor<0||queryActor==h.Actor)&&(queryTarget==0||queryTarget==h.Slot)).ToArray();
     string[] groups=["伤害来源","元素反应","元素"];
     for(int i=0;i<groups.Length;i++)foreach(var entry in rows.GroupBy(h=>h.Labels[i]).Where(g=>g.Key is not ("" or "—" or "-" or "无")).OrderByDescending(g=>g.Count()))
       yield return (groups[i],entry.Key,entry.Count());
   }
   Popup PickFilter(Button target,TextBox filter){
     var options=Suggestions().ToList();
     var pop=new Popup{StaysOpen=false,PlacementTarget=target,Placement=PlacementMode.Bottom,AllowsTransparency=true};
     var list=new CurveRows();var find=Box();
     var last=Chip("关闭",()=>pop.IsOpen=false);
     void Show(){
       var rows=new List<CurveRow>();
       foreach(var group in options.Where(o=>o.Name.Contains(find.Text,StringComparison.OrdinalIgnoreCase)).GroupBy(o=>o.Kind)){
         rows.Add(new(_=>Block(T(group.Key,Blue,12,true),Back,2)));
         foreach(var item in group)rows.Add(new(_=>{
           var entry=Docked(T(item.Name,White,12),right:T(item.Count+" 次",Dim,11));
           entry.Background=Brushes.Transparent;entry.Height=28;entry.Cursor=Cursors.Hand;
           entry.MouseLeftButtonUp+=(_,e)=>{
             pop.IsOpen=false;filter.Text=item.Name;e.Handled=true;
           };
           return entry;
         }));
       }
       if(rows.Count==0)rows.Add(new(_=>Para(options.Count==0?"本次所选来源没有命中记录。":"没有匹配的记录。")));
       list.Load(rows);
     }
     find.TextChanged+=(_,_)=>Show();Show();
     var box=Docked(list,Docked(find,left:T("查找",Dim,12),right:last));
     box.Width=310;box.Height=Math.Clamp(48+options.Count*29+81,140,344);
     box.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){pop.IsOpen=false;e.Handled=true;}};
     pop.Child=Block(box,Back,3);pop.Opened+=(_,_)=>find.Focus();pop.IsOpen=true;return pop;
   }
   void AdjustFilters(double height){
     // On a short split the query row can be folded. Keep the fields
     // scrollable independently so even 25 enemy slots leave room for data.
     bool tight=height<320;
     pickerNote.Visibility=tight?Visibility.Collapsed:Visibility.Visible;
     pickerTools.Visibility=tight&&filterActive&&!foldFilters?Visibility.Collapsed:Visibility.Visible;
     if(!filterActive||hitButton==null)return;
     hitFields.MaxHeight=Math.Max(31,height-(tight?136:225));
     hitFields.Visibility=foldFilters?Visibility.Collapsed:Visibility.Visible;
     hitButton.Content=foldFilters?"展开筛选":"收起";
     string time=queryWindow==1?"当帧":queryWindow==0?"累计":$"近 {queryWindow} 帧";
     hitSummary.Text=book.Owner(queryActor)+" · "+(queryTarget==0?"全部敌人":"敌人 "+queryTarget)+" · "+
       (queryContact?"命中":"结算")+" · "+time+(queryStart==0?"":" · F"+queryStart+" 起")+
       (queryFilter.Length>0?" · "+queryFilter:"");
     hitSummary.ToolTip=hitSummary.Text;
   }
   UIElement HitPicker(){
     filterActive=true;
     hitSummary.Margin=M(6,3);
     hitButton=Chip("",()=>{foldFilters=!foldFilters;AdjustFilters(ActualHeight);});
     if(hitSummary.Parent is Panel old)old.Children.Remove(hitSummary);
     if(hitFields.Parent is Panel previous)previous.Children.Remove(hitFields);
     var summary=Docked(hitSummary,right:hitButton);
     summary.Background=B("#20252B");summary.Cursor=Cursors.Hand;
     summary.MouseLeftButtonDown+=(_,e)=>{foldFilters=!foldFilters;AdjustFilters(ActualHeight);e.Handled=true;};
     var panel=new StackPanel{Margin=M(4,2)};
     void Line(string title,UIElement value){
       var name=T(title,Dim,11);name.Width=33;name.Margin=M(3,2);panel.Children.Add(Docked(value,left:name));
     }
     void Set(Action action){action();ListChoices(false);}
     var actors=Wrap(Chip("全队",()=>Set(()=>queryActor=-1),queryActor<0));
     for(int i=0;i<book.Names.Length;i++){
       int j=i;
       var b=Chip(book.Names[i],()=>Set(()=>queryActor=j),j==queryActor);
       b.Foreground=B(book.Colors[i]);b.Padding=M(4,3);actors.Children.Add(b);
     }
     Line("来源",actors);
     if(book.Targets>1){
       var enemies=Wrap(Chip("全部",()=>Set(()=>queryTarget=0),queryTarget==0));
       for(int i=1;i<=book.Targets;i++){
         int j=i;enemies.Children.Add(Chip("敌人 "+i,()=>Set(()=>queryTarget=j),j==queryTarget));
       }
       Line("目标",enemies);
     }
     var filter=Box(queryFilter,double.NaN,x=>{queryFilter=x;ListChoices(false,true);AdjustFilters(ActualHeight);});
     System.Windows.Automation.AutomationProperties.SetName(filter,"筛选逐击");
     var tip=T("技能、元素或反应",Dim,11);tip.Margin=M(10,1);tip.IsHitTestVisible=false;
     var g=new Grid();g.Children.Add(filter);g.Children.Add(tip);
     void Tip()=>tip.Visibility=filter.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
     filter.TextChanged+=(_,_)=>Tip();Tip();
     Button pick=null;
     pick=Chip("从记录选",()=>PickFilter(pick,filter),false,"从已命中的技能、反应和元素中选择");
     Line("筛选",Docked(g,right:Row(pick,Chip("×",()=>filter.Clear()))));
     Line("时间",Wrap(
       Chip("结算帧",()=>Set(()=>queryContact=false),!queryContact,"伤害写入统计的帧"),
       Chip("命中帧",()=>Set(()=>queryContact=true),queryContact,"攻击接触目标的帧")));
     Line("窗口",Wrap(
       Chip("当帧",()=>Set(()=>queryWindow=1),queryWindow==1),
       Chip("累计",()=>Set(()=>queryWindow=0),queryWindow==0),
       Chip("近 1 秒",()=>Set(()=>queryWindow=60),queryWindow==60),
       new NumericField(queryWindow.ToString(),0,MaxPlanFrames,true,x=>Set(()=>queryWindow=int.Parse(x)),67),
       T("帧",Dim,11)));
     Line("起始",Wrap(
       new NumericField(queryStart.ToString(),0,book.End,true,x=>Set(()=>queryStart=int.Parse(x)),72),
       Chip("用当前帧",()=>Set(()=>queryStart=plot.Current)),
       Chip("重置",()=>Set(()=>{queryActor=-1;queryTarget=queryStart=0;queryContact=false;queryWindow=1;queryFilter="";}))));
     panel.Children.Add(Rule());
     hitFields.Child=Scroll(panel);AdjustFilters(ActualHeight);
     return Col(summary,hitFields);
   }
 }
}
