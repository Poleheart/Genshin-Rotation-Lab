namespace Rotation;

partial class MainWin {
 internal sealed record TargetLine(int Target,string Role,string Name,int Owner,int Generation,Hit First,int Last,int Count,double Total){
    public double Child {get;init;}
    public double Shield {get;init;}
    public double Other=>Child+Shield;
    public string Who=>First.Who;
    public string Skill=>First.Skill;
    public string Label=>Role+" "+Target+(Name==""?"":" · "+Name);
    public string Amount=>F(Total,1);
    public int Frame=>First.Frame;
    public string Details=>Label+(Owner>0?"　归属目标 "+Owner:"")+(Generation>0?"　第 "+Generation+" 代":"")+
      $"\n{Who}　{Skill}\n第 {Frame} 至 {Last} 帧　共 {Count} 次命中　合计 {Amount}"+(Other>0?$"\n另列　护盾吸收 {F(Shield,1)}　机关承伤 {F(Child,1)}":"")+"\n\n首次命中\n"+First.Details;
 }
 // Slots are reused for the optimizer. Group this report by the original
 // combat identity so that it keeps dead targets and overlaid summons apart.
 List<TargetLine> TargetLines(){
    var rows=new List<TargetLine>();
    foreach(var g in chart.Hits.GroupBy(h=>(h.Target,h.Actor,h.Skill))){
      var meta=result?["enemyInstances"]?[g.Key.Target.ToString(CultureInfo.InvariantCulture)];
      var role=meta?["role"].Str()??(actual?["monster"]==null&&actual?["enemyBlueprint"]==null?"木桩":"目标");
      rows.Add(new(g.Key.Target,role,meta?["name"].Str()??"",meta?["owner"].I()??0,meta?["generation"].I()??0,
        g.First(),g.Last().Frame,g.Count(),g.Sum(h=>h.Damage)){
         Child=g.Where(h=>h.Kind=="duck").Sum(h=>h.DisplayDamage),
         Shield=g.Where(h=>h.Kind=="shield").Sum(h=>h.DisplayDamage)
        });
    }
    return rows.OrderBy(x=>x.Target).ThenByDescending(x=>x.Total).ThenBy(x=>x.Frame).ToList();
 }
 IEnumerable<IEnumerable<object>> TargetRows(){
   var rows=TargetLines();bool extra=rows.Any(t=>t.Other>0);
   var labels=new object[]{"目标编号","目标类型","目标名称","所属目标","代数","队员序号","归属角色","伤害来源","首次帧","末次帧","命中次数","伤害"};
   yield return extra?labels.Concat(["机关承伤","护盾吸收"]):labels;
   foreach(var x in rows){
    var cells=new object[]{x.Target,x.Role,x.Name,x.Owner,x.Generation,x.First.Actor+1,x.Who,x.Skill,x.Frame,x.Last,x.Count,x.Total};
    yield return extra?cells.Concat([x.Child,x.Shield]):cells;
   }
 }
 UIElement DamageByTarget(){
    var table=Table(("目标","Label",179),("归属","Who",105),("伤害来源","Skill",0),("首次帧","Frame",68),("命中","Count",54),("伤害","Amount",100));
    table.Columns[5].SortMemberPath="Total";
    // Reserve scrollbar space even if the first pass has no visible rows.
    table.SizeChanged+=(_,args)=>{
      if(!args.WidthChanged)return;
      var extra=Math.Max(0,args.NewSize.Width-SystemParameters.VerticalScrollBarWidth-630);
      table.Columns[0].Width=new DataGridLength(179+Math.Min(110,.30*extra));
      table.Columns[1].Width=new DataGridLength(105+Math.Min(70,.16*extra));
      table.Columns[2].MinWidth=122;
      table.Columns[2].Width=new DataGridLength(122+extra-Math.Min(110,.30*extra)-Math.Min(70,.16*extra));
    };
    var find=Box("",130);find.ToolTip="按目标编号、敌人名称、角色或技能查找";
    var role=Pick(["全部目标","首领","增援"],0,null,96);
    var batch=InputReport();
    var split=Para("",Green);split.Margin=M(5,3);
    split.Visibility=Visibility.Collapsed;
    var summary=T("",Dim,11);
    List<TargetLine> rows=[];
    void Apply(){
      string q=find.Text.Trim();
      var list=rows.Where(r=>(role.SelectedIndex<=0||r.Role==role.SelectedItem?.ToString())&&
        (r.Label+" "+r.Who+" "+r.Skill).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
      table.ItemsSource=list;
      var total=new PreferenceTotal("单次样本　"+list.Select(x=>x.Target).Distinct().Count()+" 个目标　"+list.Sum(x=>x.Count)+" 击　合计 ",list.Sum(x=>x.Total));
      summary.Tag=total;summary.Text=total.Formatted;
      summary.ToolTip="按本次样本的实际目标编号分组。每批增援单独统计。单击跳到首次命中，双击查看明细。";
    }
    refreshTables.Add(()=>{
      rows=TargetLines();
      var selected=role.SelectedItem?.ToString();
      var choices=new[]{"全部目标","首领","增援"}.Concat(rows.Select(r=>r.Role)).Distinct().ToArray();
      role.ItemsSource=choices;role.SelectedIndex=Math.Max(0,Array.IndexOf(choices,selected));
      UpdateInputReport(batch,result?["inputBatch"]);
      split.Visibility=result?["encounter"]!=null||rows.Any(t=>t.Other>0)?Visibility.Visible:Visibility.Collapsed;
      if(result?["duckSample"] is {} duck){
        split.Text=$"本体直伤 {F(duck["direct"].D(),1)}　撞击返伤 {F(duck["feedback"].D(),1)}　机关承伤另计 {F(duck["childDamage"].D(),1)}";
        split.ToolTip="按当前回放样本统计。机关承伤不计入本体总伤，冲撞结算时只计入实际扣血。";
      }else if(rows.Any(t=>t.Shield>0)){
        split.Text=$"护盾吸收 {F(rows.Sum(t=>t.Shield),1)}　机制返伤 {F(chart.Hits.Where(h=>h.Kind=="feedback").Sum(h=>h.Damage),1)}";
        split.ToolTip="按当前回放样本统计。护盾吸收独立显示，反噬造成的实际扣血已计入伤害。";
      }
      if(result?["encounter"] is {} data){
        split.Text=EnemySummary(result)+$"    主目标每秒伤害 {F(data["primaryDPS"].D(),1)}    全场每秒伤害 {F(data["fieldDPS"].D(),1)}";
        split.ToolTip="按目标的累计实际扣血计算。返伤另列，护盾吸收和削减不计入实际扣血。下表按实际命中分组。";
      }
      Apply();
    });
    find.TextChanged+=(_,_)=>Apply();role.SelectionChanged+=(_,_)=>Apply();
    table.SelectionChanged+=(_,_)=>{if(table.SelectedItem is TargetLine l)ReportPosition(l.Frame,l.First.Index,true);};
    table.MouseDoubleClick+=(_,_)=>{if(table.SelectedItem is TargetLine l)Info("目标伤害",l.Details,l.Frame);};
    return RegisterTable(Docked(table,Col(Wrap(role,T("查找",Dim,12),find,summary),batch,split)),table,find,role);
 }
}
