namespace Rotation;

// A comparison owns its input. The only write path is creating a new plan.
sealed class MacroTimingDesk {
 internal readonly Window View;
 readonly J source,action,settings;
 readonly Func<bool> current;
 readonly CancellationTokenSource closed=new();
 readonly NumericField candidate;
 readonly Button run,save;
 readonly StackPanel result=Col();
 readonly TextBlock caption=Para(""),notice=Para("");
 readonly ScrollViewer scroll;
 J paired;
 bool running;
 internal MacroTimingDesk(Window owner,J plan,J row,J options,Func<bool> current){
  source=plan.Copy();action=row.Copy();settings=options.Copy();this.current=current;
  View=Dialog(owner,"命中时序对照",Math.Min(666,SystemParameters.WorkArea.Width-26),Math.Min(608,SystemParameters.WorkArea.Height-44));
  run=Btn("重新试算",Compare);
  save=Btn("另存校准副本…",Save,true);save.IsEnabled=false;
  candidate=new NumericField("31",1,600,true,_=>Invalidate(),108);
  var close=Btn("关闭",View.Close);close.IsCancel=true;
  var top=Col(T($"第 {row["index"].I()+1} 步　第三枪 → 裁灭二段",White,16,true),
    Para("三段录像中，图标变化到首次显示伤害相隔 31–32 帧。保留默认 23 帧作对照。"),
    Wrap(T("候选命中帧",Dim),candidate,run,Btn("试 23 帧",()=>{candidate.SetValueText("23");Compare();})),
    caption);
  scroll=Scroll(result);
  var bottom=Col(notice,Docked(Para("仅另存新方案，不改原文件与按键宏。"),right:Row(close,save)));
  View.Content=Block(Docked(scroll,top,bottom),PanelBg,12);
  View.Loaded+=(_,_)=>Compare();
  View.Closed+=(_,_)=>{closed.Cancel();closed.Dispose();};
 }
 void Invalidate(){
  paired=null;save.IsEnabled=false;
  result.Children.Clear();
  caption.Text="候选值已更改，点击「重新试算」查看对照。";
  notice.Text="";
 }
 void Warn(string text,string color=Gold){
  notice.Foreground=B(color);notice.Text=text;
 }
 async void Compare(){
  if(running||!candidate.CommitWorkspaceInput())return;
  Invalidate();
  var token=closed.Token;
  running=true;run.IsEnabled=false;candidate.IsEnabled=false;
  caption.Text="正在按相同的随机种子复算两份完整排轴…";
  try{
   int value=int.Parse(candidate.Text,CultureInfo.InvariantCulture);
   if(!current())throw new InvalidDataException("排轴已变更，请关闭窗口，重新打开实测校准。");
   var request=new Obj{["action"]=action.Copy(),["candidate"]=value,["options"]=settings.Copy()};
   var check=await Bridge("macro-compare",source,request,token);
   if(token.IsCancellationRequested)return;
   if(!current()||check["candidate"].I()!=value||check["index"].I()!=action["index"].I())
    throw new InvalidDataException("原方案或选中步骤已更改，请重新打开校准。");
   if(value.ToString()!=candidate.Text){Invalidate();return;}
   Render(check);
   paired=check;save.IsEnabled=check["canSave"].Yes();
  }catch(Exception ex){if(!token.IsCancellationRequested){caption.Text="未完成试算";Warn(ex.Message);}}
  finally{running=false;if(!token.IsCancellationRequested){candidate.IsEnabled=true;run.IsEnabled=true;}}
 }
 void Render(J q){
  var l=q["before"];var r=q["after"];
  caption.Text=$"当前参数 {q["current"]} 帧　·　单次样本　·　种子 {q["seed"]}"+(q["seeded"].Yes()?"":"（仅此次对照固定）");
  scroll.ScrollToTop();
  string Frame(J v)=>v==null?"—":"F"+v;
  string Hit(J v)=>v["hit"]==null?"未命中":Frame(v["hit"])+"（+"+v["delay"]+" 帧）";
  string Next(J v)=>v["next"]==null?"—":Frame(v["next"])+"  "+v["nextLabel"];
  string diff="候选组未记录本次伤害";
  if(r["hit"]!=null){
   int d=r["hit"].I()-l["hit"].I();
   diff=d==0?"首击帧不变":$"首击{(d<0?"提前":"推迟")} {Math.Abs(d)} 帧";
  }
  var body=result.Children;
  body.Add(T(diff+(J.DeepEquals(l["next"],r["next"])&&J.DeepEquals(l["nextLabel"],r["nextLabel"])&&r["next"]!=null?"，下一招不变":""),Blue,15,true));
  var grid=new Grid{Margin=M(2,4)};
  foreach(var width in new[]{.85,1.06,1.06})grid.ColumnDefinitions.Add(new(){Width=new GridLength(width,GridUnitType.Star)});
  void Line(string label,string left,string right,bool header=false){
   int y=grid.RowDefinitions.Count;
   grid.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=29});
   string[] cells=[label,left,right];
   for(int col=0;col<3;col++){
    string text=cells[col];
    var tint=header?(col==2?Blue:White):col==0?Dim:col==2&&right!=left?Green:White;
    var block=T(text,tint,13,header);block.ToolTip=text;
    Place(grid,Block(block,y%2==0?"#30363E":PanelBg,1),col,y);
   }
  }
  Line("同一步","默认 23 帧",$"候选 {q["candidate"]} 帧",true);
  Line("动作开始",Frame(l["start"]),Frame(r["start"]));
  Line("首次伤害",Hit(l),Hit(r));
  Line("下一招",Next(l),Next(r));
  Line("完整按键",l["strokes"]+" 次",r["strokes"]+" 次");
  Line("伤害记录",l["hits"]+" 条",r["hits"]+" 条");
  Line("队伍总伤",l["damage"].D().ToString("N1"),r["damage"].D().ToString("N1"));
  Line("样本 DPS",l["dps"].D().ToString("N1"),r["dps"].D().ToString("N1"));
  body.Add(grid);
  string change=q["changed"].I()==0?$"{l["strokes"]} 次按键的键位和按下、松开时间相同":$"{q["changed"]} 处按键不同，首处为第 {q["firstDiff"]} 次";
  body.Add(Para($"{change}。总伤差 {q["damageDelta"].D():+#,##0.##;-#,##0.##;0}。",White));
  if(l["errors"].I()+r["errors"].I()>0)body.Add(Para("存在按键冲突，导出前请回预览处理。",Gold));
  if(r["next"]!=null&&r["hit"]!=null&&r["hit"].I()>=r["next"].I())
   body.Add(Para("候选首击落在下一招开始时或之后。请核实这一段能否脱手命中。",Gold));
  var study=CalibrationExamples.Get("verdict2");
  var evidence=Calibration.Analyze(study);
  var window=CalibrationFrames.Discrete(evidence.Fit);
  if(window.Bounded){
   bool fits=window.Contains(q["candidate"].I());
   body.Add(Para($"计入取帧误差后，{evidence.Tests} 段录像的共同范围为 {CalibrationFrames.Range(window)} 帧。"+
    (fits?"候选在范围内，仍需独立录像复核。":"候选超出这组录像的范围。"),fits?Dim:Gold));
  }
  body.Add(Para("只调整本步的命中帧。录像显示可能滞后，试算不能证明最早打断帧。"));
  if(!q["canSave"].Yes())Warn(q["issue"].Str());
  else Warn(q["candidate"].I()==23?"将移除本步的命中试验参数。":$"副本仅修改第 {q["index"].I()+1} 步的 verdict2_hit 参数。",Dim);
 }
 internal void WriteNew(string path){
  if(!current()||!save.IsEnabled||paired==null||!paired["canSave"].Yes()||paired["candidate"].Str()!=candidate.Text)
   throw new InvalidDataException("请基于当前排轴和候选帧重新试算。");
  if(!string.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("请使用 .json 扩展名。");
  var copy=source.Copy();
  copy["steps"][action["index"].I()]["params"]=paired["params"].Str();
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,copy.ToJsonString(Pretty),new UTF8Encoding(false));
   File.Move(tmp,path,false);
  }catch(IOException)when(File.Exists(path)){
   throw new InvalidDataException("该文件已存在，请给校准副本换个名称。");
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void Save(){
  if(!candidate.CommitWorkspaceInput()||!save.IsEnabled||paired==null)return;
  var pick=new Microsoft.Win32.SaveFileDialog{Title="另存校准副本",Filter="排轴方案 (*.json)|*.json",DefaultExt=".json",AddExtension=true,
   FileName=$"命中校准-第{action["index"].I()+1}步-{candidate.Text}帧.json",OverwritePrompt=false};
  if(pick.ShowDialog(View)!=true)return;
  try{WriteNew(pick.FileName);Warn("已保存 "+Path.GetFileName(pick.FileName),Green);}
  catch(Exception ex){Warn(ex.Message);}
 }
}
