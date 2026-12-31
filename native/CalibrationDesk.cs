namespace Rotation;

sealed partial class CalibrationDesk {
 internal readonly Window View;
 internal CalibrationStudy Study {get;private set;}
 readonly Action<CalibrationStudy> accept;
 readonly double? bound;
 readonly CalibrationPlot plot=new();
 CalibrationResult analysis;
 readonly DataGrid table=Table(("用途","Kind",66),("片段与录像帧","Source",203),("相对帧","Event",87),
   ("读数","Value",80),("允许区间","Interval",153),("对照","Check",74),("产球 / 拾取","Drops",138),("备注","Note",0));
 readonly TextBlock status=T("",Green,15,true),message=Para(""),detail=Para(""),head=Para(""),notice=Para("",Gold);
 readonly TextBlock name=T("",White,17,true),values=T("",Blue,14,true);
 readonly Button edit,remove,attach;
 readonly ComboBox recipes;
 sealed record Entry(Observation Obs,ClipCheck Result,bool Input,int Index){
  public string Kind=>Result.Kind;
  public string Source=>Input?$"{Obs.Clip}    {Obs.Anchor} → {Obs.Press}":Result.Source;
  public string Event=>Input?$"F{Obs.Frame}":Result.Event;
  public string Value=>Result.Value;
  public string Interval=>Result.Interval;
  public string Check=>Result.Check;
  public string Drops=>Input?(Obs.Hit==true?"已出手":"未出手"):Result.Drops;
  public string Note=>Result.Note;
 }
 bool dirty;
 internal CalibrationDesk(Window owner,CalibrationStudy study,Action<CalibrationStudy> apply=null,double? current=null){
  View=Dialog(owner,"实测校准   /   录像与模拟参数",1110,700);View.MinWidth=764;View.MinHeight=520;
  accept=apply;bound=current;
  var choices=CalibrationExamples.All;
  recipes=Pick(choices.Select(x=>x.Title).Prepend("选择实测预设…"),0,null,264);
  var load=Btn("载入预设",()=>Protect(()=>{if(recipes.SelectedIndex>0&&Discard())Load(CalibrationExamples.Get(choices[recipes.SelectedIndex-1].Id),false);}));
  load.IsEnabled=false;
  recipes.SelectionChanged+=(_,_)=>load.IsEnabled=recipes.SelectedIndex>0;
  var start=Wrap(recipes,load,
   Btn("新建",()=>{if(Discard())EditInfo(true);}),Btn("打开记录…",Open),Btn("另存记录…",Save),Btn("导出明细…",Export));
  var side=Wrap(Btn("测量条件…",()=>EditInfo(false)),Btn("＋ 添加观测",()=>EditRow(null),true),
   edit=Btn("编辑",()=>EditRow(Current())),Btn("复制为下一条",()=>CopyNext()),remove=Btn("移除",Remove));
  var top=Col(Block(start,Bar,5),Block(Col(name,head),Back,10),side);
  var footer=Docked(notice,right:Wrap(attach=Btn("附到参数依据",Attach,true),Btn("关闭",View.Close)));
  if(apply==null)attach.Visibility=Visibility.Collapsed;
  var help=Para("视频帧号从 0 开始。测量组限定可能的取值，另一段独立录像只作复核。校准不改动技能参数。");
  var info=Scroll(Col(status,values,message,detail,help));info.MaxHeight=205;
  var body=Docked(table,bottom:plot);
  View.SizeChanged+=(_,_)=>plot.Height=View.ActualHeight>640?132:0;
  View.Content=Block(Docked(body,top:top,bottom:Col(Block(info,Back,10),Block(footer,Bar,5))),PanelBg,8);
  table.SelectionChanged+=(_,_)=>Select();
  table.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject el&&ItemsControl.ContainerFromElement(table,el) is DataGridRow)EditRow(Current());};
  View.Closing+=(_,e)=>{if(dirty&&!Discard())e.Cancel=true;};
  Load(study,false);
 }
 bool Discard()=>!dirty||MessageBox.Show(View,"离开会丢弃未保存的校准修改。继续吗？","实测校准",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
 void Protect(Action action){
  try{notice.Text="";action();}catch(Exception ex){notice.Text=ex.Message;}
 }
 internal void Load(CalibrationStudy study,bool changed,int index=0){
  var report=analysis=Calibration.Analyze(study,bound);
  int preset=Array.FindIndex(CalibrationExamples.All,x=>x.Title==study.Subject);
  recipes.SelectedIndex=preset+1;
  Study=study;dirty=changed;notice.Text="";
  View.Title=(dirty?"* ":"")+"实测校准   /   "+(study.Subject.Length>0?study.Subject:"未命名");
  name.Text=(study.Subject.Length>0?study.Subject:"新校准")+"    ·    "+Calibration.Metrics[study.Metric];
  var fields=new[]{Calibration.Phases[study.Phase],study.Version=="待核实"&&study.Phase=="unknown"?null:study.Version,study.Level!=null?"Lv."+study.Level:null,study.Constellation!=null?"命之座 "+study.Constellation:null,study.Gear,study.Panel};
  head.Text=string.Join("    ",fields.Where(x=>!string.IsNullOrWhiteSpace(x)))+"\n"+study.AnchorEvent+"    "+study.Condition;
  status.Text=report.State+"     "+(bound!=null?"当前节点":"对照值")+" "+Measurement.N(report.Reference)+" "+report.Unit;
  status.Foreground=B(report.Disagrees||report.State=="证据冲突"?"#FF9589":report.Confirmed||report.State=="复核相符"?Green:Gold);
  values.Text=$"测量  {report.Fit.Display}   × {report.Tests}        独立复核  {report.Verify.Display}   × {report.Reviews}";
  var frames=CalibrationFrames.Hint(study,report);
  message.Text=frames.Length==0?report.Message:frames+"\n"+report.Message;
  bool input=study.Metric=="transition";
  table.Columns[1].Header=input?"起手 → 按下 · 录像帧":"片段与录像帧";
  table.Columns[2].Header=input?"核对帧":"相对帧";
  table.Columns[3].Header=input?"按下间隔":"读数";
  table.Columns[4].Header=input?"接招边界":"允许区间";
  table.Columns[6].Header=input?"按键结果":"产球 / 拾取";
  var rows=report.Rows.Select((r,i)=>new Entry(study.Samples[i],r,input,i)).ToArray();
  table.ItemsSource=rows;
  table.SelectedItem=rows.ElementAtOrDefault(Math.Max(0,Math.Min(index,rows.Length-1)));
  if(table.SelectedItem!=null)table.ScrollIntoView(table.SelectedItem);
  attach.IsEnabled=study.Phase!="demo"&&report.Rows.Length>0;
  Select();
 }
 int? Current()=>(table.SelectedItem as Entry)?.Index;
 void Select(){
  int? idx=Current();edit.IsEnabled=remove.IsEnabled=idx!=null;
  plot.Set(analysis,(table.SelectedItem as Entry)?.Result);
  if(idx==null){detail.Text=Calibration.Hint(Study.Metric);return;}
  var q=Study.Samples[idx.Value];var row=((Entry)table.SelectedItem).Result;
  var timing=Study.Metric=="transition"?$"起手 F{q.Anchor} → 按下 F{q.Press}    核对 F{q.Frame}":$"录像 F{q.Anchor} → F{q.Frame}    换算 {row.Event} 帧";
  detail.Text=$"{q.Clip}    {q.Fps:0.#####} fps    {timing}"+
   (row.PressAt is double press?"    输入 "+Measurement.N(press)+" 帧":"")+
   (q.Hit is bool hit?(hit?"    已触发":"    未触发"):"")+
   (row.Usable?"":"    仅记录，不纳入接招区间")+
   (q.X!=null?$"    ({q.X}, {q.Y}) m    半径 {q.Radius} m":"")+
   (q.Note.Length>0?"\n"+q.Note:"");
 }
 void CopyNext(){
  if(Current() is not int idx){EditRow(null);return;}
  var q=Study.Samples[idx];int end=q.Frame;
  EditRow(null,q with{Anchor=end,Frame=end+Math.Max(1,q.Frame-q.Anchor),Press=null,Isolated=false,Hit=Study.Metric=="transition"?null:q.Hit,Pickup=null,Note=""});
 }
 void Remove(){
  if(Current() is not int idx)return;
  var next=Study.Samples.ToList();next.RemoveAt(idx);
  Load(Study with{Samples=next.ToArray()},true,idx);
 }
 void Attach(){
  Protect(()=>{
   if(accept==null||!attach.IsEnabled)return;
   accept(bound==null?Study:Study with{Reference=bound});dirty=false;View.Close();
  });
 }
 void Open(){
  Protect(()=>{
   var file=new Microsoft.Win32.OpenFileDialog{Title="打开匿名校准记录",Filter="校准记录|*.calibration.json|JSON|*.json"};
   if(file.ShowDialog(View)!=true)return;
   if(new FileInfo(file.FileName).Length>512*1024)throw new InvalidDataException("记录请保持在 512 KB 以内。");
   var study=Calibration.Parse(J.Parse(File.ReadAllText(file.FileName)));
   if(Discard())Load(study,false);
  });
 }
 static string Data(object o)=>JsonSerializer.Serialize(o,new JsonSerializerOptions(Pretty){PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
 void Save(){
  Protect(()=>{
   var file=new Microsoft.Win32.SaveFileDialog{Title="另存匿名校准记录",Filter="校准记录|*.calibration.json",DefaultExt=".calibration.json",FileName="测量与复核.calibration.json"};
   if(file.ShowDialog(View)!=true)return;
   Atomic(file.FileName,Data(bound==null?Study:Study with{Reference=bound}));
   dirty=false;View.Title=View.Title.TrimStart('*',' ');notice.Text="已保存匿名记录，不含原始录像。";
  });
 }
 void Export(){
  Protect(()=>{
   var file=new Microsoft.Win32.SaveFileDialog{Title="导出校准计算明细",Filter="JSON|*.json",FileName="校准计算结果.json"};
   if(file.ShowDialog(View)!=true)return;
   Atomic(file.FileName,Data(new{format="rotation/calibration-report",schema=1,study=Study,analysis=Calibration.Analyze(Study,bound)}));
   notice.Text="已导出逐次计算明细。需要继续编辑时请另存记录。";
  });
 }
}
