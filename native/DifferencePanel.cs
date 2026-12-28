namespace Rotation;

partial class MainWin {
 sealed class DifferencePanel:Border{
   readonly MainWin w;
   readonly Button record,clear,jump,export;
   readonly TextBlock score=Para("",Green),conditions=Para("",Dim),details=Para("",Dim),notice=Para("",Gold);
   readonly ComboBox mode=Pick(ReportPair.Labels,0,null,127);
   readonly TextBox find=Box("",120);
   readonly DataGrid list=Table(("分组","Desc",0),("命中","Hits",90),("基准","AmountA",102),("当前","AmountB",102),("变化","Gain",105),
     ("幅度","Change",84),("首次变化","At",85));
   ReportPair pair;
   List<ResultShift> rows=[];
   long prior=-1,report=-1;
   string grouping;
   internal DifferencePanel(MainWin owner){
     w=owner;
     record=Btn("记录基准",()=>w.RecordBaseline(false),true,"保留当前显示的单次样本，再调整动作、配装或参数并运行模拟。");
     record.Tag="compare.record";
     clear=QuietAction("清除基准",()=>w.RecordBaseline(true),"清除本次会话保留的基准");clear.Tag="compare.clear";
     jump=QuietAction("首次变化",()=>{
       if(pair?.Change.First is int frame)w.Seek(frame);
     },"跳到首个不同的命中帧，保留两边原来的出伤时刻。");jump.Tag="compare.first";
     export=QuietAction("导出复盘",Save,"保存所有分组的离线对照，不受下方筛选限制。默认使用匿名编号，可在文件类型中选择保留名称。");
     export.Tag="compare.export";
     mode.Tag="compare.group";find.ToolTip="按分组名称查找";find.MaxLength=100;
     list.Tag="compare.rows";list.Columns[0].MinWidth=151;
     foreach(var (index,path) in new[]{(1,"AfterCount"),(2,"Before"),(3,"After"),(4,"Difference"),(5,"Rate"),(6,"First")})
       list.Columns[index].SortMemberPath=path;
     mode.SelectionChanged+=(_,_)=>ShowData();find.TextChanged+=(_,_)=>Filter();
     list.SelectionChanged+=(_,_)=>details.Text=list.SelectedItem is ResultShift selected?selected.Details:"单击查看首个变化，双击定位当前样本的命中。";
     list.MouseDoubleClick+=(_,_)=>{
       if(list.SelectedItem is not ResultShift selected||report!=w.reportRevision)return;
       if(selected.Candidate is {} hit)w.ReportPosition(hit.Frame,hit.Index,true);
       else if(selected.First.HasValue)w.Seek(selected.First.Value);
     };
     var controls=Wrap(record,clear,jump,export,mode,T("查找",Dim,12),find);
     score.FontSize=15;score.FontWeight=FontWeights.SemiBold;
     conditions.FontSize=12;details.FontSize=12;notice.FontSize=12;
     var footer=Scroll(details);footer.MaxHeight=88;
     var head=Col(controls,score,conditions,notice);
     var top=Scroll(head);top.MaxHeight=197;
     SizeChanged+=(_,e)=>{top.MaxHeight=Math.Clamp(e.NewSize.Height*.46,64,210);footer.MaxHeight=Math.Clamp(e.NewSize.Height*.20,26,88);};
     Child=Docked(list,top,footer);w.RegisterTable(this,list,find,mode);w.refreshTables.Add(ShowData);ShowData();
   }
   bool Fresh=>pair!=null&&w.baselineRevision==prior&&w.reportRevision==report&&w.result!=null&&!w.dirty&&!w.busy&&
    w.reportedDocument==w.planDocument;
   internal string Render(bool named=false)=>Fresh?ReviewPage.Difference(pair,named):
     throw new InvalidDataException("方案或结果已经变化，请先模拟和记录基准。");
   void Save(){
    var seen=pair;
    var message=SaveReview(Window.GetWindow(this)??w,"基准与当前结果",()=>Fresh&&seen==pair,()=>Render(),()=>Render(true));
    if(message!=null)w.status.Text=message;
   }
   void Filter(){
     string q=find.Text.Trim();
     list.ItemsSource=q==""?rows:rows.Where(x=>x.Label.Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
     details.Text=pair==null?"基准保留到关闭程序，切换布局时仍可使用。":list.Items.Count==0?"没有符合筛选条件的分组。":"单击查看首个变化，双击定位当前样本的命中。";
   }
   internal void ShowData(){
     bool ready=w.result!=null&&w.actual!=null;
     var baseline=w.baselineSample;
     record.IsEnabled=ready;
     record.Content=baseline==null?"记录基准":"用当前替换基准";
     clear.IsEnabled=baseline!=null;Display(clear,baseline!=null);
     Display(export,ready&&baseline!=null);
     if(!ready||baseline==null){
       pair=null;rows=[];grouping=null;prior=-1;
       score.Text=!ready?"请先模拟一次排轴。":"先记下这次结果，再改一个动作试试。";
       conditions.Text="点「记录基准」，调整动作或装备，再运行模拟。这里会按角色、伤害来源、反应或目标列出变化。";
       Display(jump,false);Display(notice,false);Filter();return;
     }
     string group=ReportPair.Modes[Math.Max(0,mode.SelectedIndex)];
     if(pair==null||prior!=w.baselineRevision||report!=w.reportRevision){
       prior=w.baselineRevision;report=w.reportRevision;pair=new(baseline,w.ShownSample());grouping=null;
     }
     // InstallReport binds the panel before it clears busy/dirty. Check both again on save.
     export.IsEnabled=w.reportedDocument==w.planDocument;
     if(grouping!=group){rows=pair.Rows(group);grouping=group;}
     var a=pair.A;var b=pair.B;
     static string Diff(double d)=>(d>0?"+":"")+PreferenceTables.Damage(d,1);
     static string Dps(double d)=>PreferenceTables.Damage(d,1);
     double delta=b.Dps-a.Dps;
     score.Text=$"样本秒伤   {Dps(a.Dps)} → {Dps(b.Dps)}     {Diff(delta)}"+
       (a.Dps==0?"":$"  ({delta/a.Dps:+0.00%;-0.00%;0.00%})")+
       $"    ·    命中 {a.Hits.Length} → {b.Hits.Length}";
     score.Foreground=B(delta<0?Gold:Green);
     conditions.Text=(a.Info==b.Info?"两次均为   "+a.Info:"基准   "+a.Info+"\n当前   "+b.Info)+
       (a.Iterations>1||b.Iterations>1?$"\n整批平均秒伤   {Dps(a.BatchDps)} → {Dps(b.BatchDps)}   ·   下表按单次样本统计":"");
     var warnings=pair.Warnings.ToList();
     if(a.Document!=b.Document)warnings.Add("基准来自另一份排轴");
     if(a.Revision==b.Revision)warnings.Insert(0,"已记录。调整方案后再运行模拟");
     if(pair.Change.First is int frame){jump.Content="首个变化 F"+frame;Display(jump,true);}
     else{Display(jump,false);if(a.Revision!=b.Revision)warnings.Add("逐击完全一致");}
     notice.Text=string.Join("   ·   ",warnings);Display(notice,warnings.Count>0);
     Filter();
   }
 }
}
