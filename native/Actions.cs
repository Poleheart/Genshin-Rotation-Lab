namespace Rotation;
partial class MainWin {
 string[] Areas=["起手","循环区","收尾"];
 DataGrid stepsGrid;
 sealed record StepRow(int Index,string Zone,string Who,string Action,J Step);
 sealed class StepCountColumn(MainWin owner):DataGridTextColumn {
   protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
     NumericField n=null;
     n=new NumericField("1",1,50,true,v=>{
       if(n.DataContext is not StepRow row||row.Step.Parent!=owner.Steps)return;
       owner.ExecuteWork(owner.plan,"rotation.count",McpObj(("index",owner.Steps.IndexOf(row.Step)),("times",int.Parse(v))));owner.Mark();
       foreach(var panel in owner.actionPanels.Append(owner.editHost))
         if(panel.Tag is DataGrid grid)
           foreach(var other in grid.Items.OfType<StepRow>().Where(r=>r.Step==row.Step))
             if(grid.Columns.Last().GetCellContent(other) is NumericField copy&&copy!=n)copy.Text=v;
     });
     n.MinHeight=22;n.Margin=M(0,0);
     void Bind(object data){
       if(data is not StepRow row)return;
       string key=row.Step["key"].Str();
       n.Cancel();n.Maximum=WorkMaximum(key);n.Text=row.Step["times"].Str();
       n.ToolTip=(key switch{"returnpos"=>"回位帧数","wait"=>"等待帧数",_=>"执行次数"})+"  1 – "+n.Maximum+"   左右拖动、点两端或点击数字输入";
     }
     n.DataContextChanged+=(_,e)=>Bind(e.NewValue);Bind(item);return n;
   }
 }
 static bool FromCount(object source){
   for(var p=source as DependencyObject;p is Visual;p=VisualTreeHelper.GetParent(p)){
     if(p is NumericField)return true;if(p is DataGridCell cell)return cell.Column is StepCountColumn;
     if(p is DataGrid)break;
   }
   return false;
 }
 int Zone(J s)=>s["zone"].I(1);
 int InsertAt(int z)=>InsertAt(Steps,z);
 int InsertAt(Arr steps,int z){int i=0;while(i<steps.Count&&Zone(steps[i])<=z)i++;return i;}
 string Id(int i)=>Team[i]["id"].Str();
 void CommitStep(int select){Mark();Editor(select);}
 void Editor(int selected=-1){
   foreach(var h in actionPanels) DrawEditor(h,selected);
   DrawEditor(editHost,selected);
   foreach(var pane in AddPanels())pane.Refresh();
 }
 void DrawEditor(Border editHost,int selected){
  if(plan["custom"].Yes()){editHost.Tag=null;editHost.Child=Col(T("已启用高级脚本"),Btn("编辑或退出脚本模式",Script),Para(plan["script"].Str()));return;}
  var previous=editHost.Tag as DataGrid;
  var grid=stepsGrid=Table();editHost.Tag=grid;
  grid.SelectionMode=DataGridSelectionMode.Extended;
  grid.SelectionUnit=DataGridSelectionUnit.FullRow;
  grid.Columns.Add(new StepIndexColumn{Header="序",Width=47,MinWidth=40,Binding=new Binding("Index")});
  grid.Columns.Add(new StepLabelColumn(false){Header="区域",Width=55,MinWidth=29,Binding=new Binding("Zone")});
  grid.Columns.Add(new StepLabelColumn(true){Header="队员",Width=84,MinWidth=43,Binding=new Binding("Who")});
  grid.Columns.Add(new StepActionColumn(this,editHost){Header="动作",Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=60,Binding=new Binding("Action")});
  grid.Columns.Add(new VerdictColumn(this){Header="动作判定",Width=106,MinWidth=46});
  grid.Columns.Add(new StepCountColumn(this){Header="次数 / 帧",Width=91,MinWidth=72});
  grid.Columns[0].CanUserReorder=false;grid.Columns[0].CanUserResize=false;
  foreach(var c in grid.Columns)c.CanUserSort=false;
  grid.ItemsSource=Steps.Select((s,i)=>new StepRow(i+1,Areas[Zone(s)],s["key"].Str()=="wait"?"—":Name(Id(s["who"].I())),ActionTitle(s),s)).ToList();
  _=new ActionColumnLayout(grid,previous,grid.Items.Cast<StepRow>().Select(r=>r.Who),Team.Select(t=>Name(t["id"].Str())));
  KeepStepScroll(previous,grid);
  if(selected>=0&&selected<Steps.Count){grid.SelectedIndex=selected;grid.ScrollIntoView(grid.SelectedItem);}
  editHost.Child=ActionListView(editHost,grid);
 }
 void LoopRange()=>LoopRange(-1,-1);
 void LoopRange(int from,int to){
   if(Steps.Count==0){Warn("先添加需要循环的动作。");return;}
   var d=Dialog(this,"划定循环区",510,357);
   var labels=Steps.Select((s,i)=>(i+1)+"   "+Name(Id(s["who"].I()))+"   "+db["actions"][s["key"].Str()][1]+"  ×"+s["times"]).ToArray();
   int first=Array.FindIndex(Steps.ToArray(),s=>Zone(s)==1),last=Array.FindLastIndex(Steps.ToArray(),s=>Zone(s)==1);
   if(from>=0&&to>=from&&to<Steps.Count){first=from;last=to;}
   var start=Pick(labels,Math.Max(0,first));var end=Pick(labels,last<0?Steps.Count-1:last);var count=new NumericField(plan["cycles"].Str(),1,200);var time=new NumericField(plan["duration"].Str(),1,MaxPlanSeconds,false);
   void Accept(){
     if(start.SelectedIndex>end.SelectedIndex||!int.TryParse(count.Text,out var n)||n<1||n>200||!double.TryParse(time.Text,out var secs)||!double.IsFinite(secs)||secs<1||secs>MaxPlanSeconds){Warn("检查首尾步号、次数（1 – 200）和时长（1 – "+MaxPlanSeconds+" 秒）。");return;}
     ExecuteWork(plan,"rotation.loop",McpObj(("first",start.SelectedIndex),("last",end.SelectedIndex),("duration",secs),("cycles",n)));
     zone=1;Mark();Reload();d.Close();
   }
   d.Content=Block(Col(Para("首步前是起手，末步后是收尾，都只执行一次。循环区包含首尾两步。",Blue),Labelled("循环首步",start),Labelled("循环末步",end),Labelled("总循环次数",count),Labelled("限时 / 秒",time),Para("到达限时后停止模拟。若能量不足或冷却未结束，动作会等待。"),Btn("应用循环区",Accept,true)),PanelBg,14);d.ShowDialog();
 }
 void Tech(){
  var d=Dialog(this,"特殊手法  /  插入到"+Areas[zone],680,630);var list=Col();
  foreach(var (t,i) in db["techniques"].AsArray().Select((v,i)=>(v,i)).OrderByDescending(a=>Team.Any(c=>c["id"].Str()==a.v[0].Str()))){
    string id=t[0].Str();
    async void Insert(bool demo){
     var p=plan.Copy();
     if(demo){
      p=db["presets"][3].Copy();p["team"]=new Arr((Team.FirstOrDefault(c=>c["id"].Str()==id)??people[id]["default"]).Copy());
      p["duration"]=15;p["title"]=Name(id)+" · "+t[1];p["steps"]=new Arr();
      if(id=="bennett")p["team"].AsArray().Add(people["xiangling"]["default"].Copy());
      if(id=="neuvillette"){p["targets"]=5;p["radius"]=1;p["distance"]=3;}
     }
     try{
      var additions=(await Bridge("tech",p,new Obj{{"index",i}})).AsArray();
      if(demo){if(i==1||i==4)p["steps"].AsArray().Add(new Obj{{"who",0},{"key",i==1?"skill":"burst"},{"times",1},{"params",""}});
       foreach(var s in additions)p["steps"].AsArray().Add(s.Copy());d.Close();Use(p);}
      else{if(Steps.Count+additions.Count>MaxActionSteps){Warn($"最多 {MaxActionSteps} 步，无法插入整套手法。");return;}int at=InsertAt(zone);foreach(var s in additions){var step=s.Copy();step["zone"]=zone;Steps.Insert(at++,step);}d.Close();CommitStep(at-1);}
     }catch(Exception e){Warn(e.Message);}
    }
    list.Children.Add(Block(Col(Wrap(T(Name(id)+"  ·  "+t[1],ColorOf(id),14,true),T(t[2].Str()),Btn("插入",()=>Insert(false),true),Btn("独立试跑",()=>Insert(true))),Para(t[3].Str())),PanelBg,8));
  }d.Content=Scroll(list);d.ShowDialog();
 }
 void Script(){
  var d=Dialog(this,"高级脚本",720,630);bool active=plan["custom"].Yes();var input=Box(plan["script"].Str());input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.VerticalContentAlignment=VerticalAlignment.Top;input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  d.Content=Docked(input,Col(Check("用脚本替代动作编排",active,b=>active=b),Para("开启后，循环次数作用于整个脚本。关闭即可回到分区编辑。")),Btn("应用",()=>{plan["custom"]=active;plan["script"]=input.Text;Mark();Editor();d.Close();},true));d.ShowDialog();
 }
}
