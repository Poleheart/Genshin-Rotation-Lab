namespace Rotation;

partial class MainWin {
 Obj macroSettings=new();
 void OpenActionMacro(int[] rows,bool preferRows){
  if(!FinishWorkspaceInput())return;
  if(plan["custom"].Yes()){status.Text="请切换到动作编辑器后再导出按键宏。";return;}
  RecordCommandUse("tools.macro");
  long rev=planRevision;
  var p=plan.Copy();
  var names=p["team"].AsArray().Select(m=>WorkActor(m)["name"].Str()).ToArray();
  var sample=rev==decisionRevision&&result?["why"]?["actions"] is Arr?result:null;
  var desk=new ActionMacroDesk(this,p,sample,names,rows,preferRows,macroSettings,()=>planRevision==rev);
  desk.DialogBox.ShowDialog();
  macroSettings=desk.Settings();
 }
}

// Only a read-only sample can become a tape. No callbacks into the editor
// are used during preview, and a new revision invalidates a pending export.
sealed class ActionMacroDesk {
 internal readonly Window DialogBox;
 readonly J plan,data;
 readonly string[] names;
 readonly Func<bool> current;
 readonly Obj options;
 readonly CancellationTokenSource closed=new();
 readonly DataGrid list=Table(("步骤","Step",52),("队员","Who",96),("动作","Action",0),("施放","Frame",59),("试按","Attempt",59),("结果","Verdict",65),("按键","Key",82),("按下 ms","Down",78),("按住 ms","Length",78),("松开 ms","Up",78));
 readonly TextBlock summary=T("读取施放记录…",Blue,15,true),lead=T("",Dim,12);
 readonly TextBlock message=Para(""),selection=Para(""),note=Para("");
 readonly TextBox title=Box("排轴练习");
 readonly StackPanel inputs=Col(),mapping=Col(),issues=Col(),side=Col();
 readonly Button save,reset,keys,timing,alerts,probe,observe;
 readonly StackPanel measurements=Col();
 readonly StackPanel trialLog=Col(),royal=Col();
 readonly TextBlock pacingHint=Para(""),bufferSummary=Para("");
 readonly NumericField nudge;
 Action<bool> SetPacing;
 J trial;
 readonly MacroRuler ruler=new();
 readonly CheckBox confirm;
 readonly ComboBox driver=Pick(["雷蛇 Synapse 4　·　XML","按键时序表　·　CSV"]);
 readonly NumericField duration;
 readonly bool hasSelection;
 readonly int[] selected;
 readonly Border settings=new();
 readonly ScrollViewer details;
 J tape,preview;
 int stamp;
 bool busy,editing;
 record Entry(string Step,string Who,string Action,string Frame,string Attempt,string Verdict,string Key,int Down,int Length,int Up,J Raw);
 internal Obj Settings(){
  var copy=(Obj)options.Copy();
  foreach(string k in new[]{"selection","scope","cycle","adjust","nudge"})copy.Remove(k);
  return copy;
 }
 string Name(int a)=>a>=0&&a<names.Length?names[a]:"队员 "+(a+1);
 internal ActionMacroDesk(Window owner,J p,J sample,string[] labels,int[] rows,bool prefer,J initial,Func<bool> current){
  plan=p;data=sample;names=labels;selected=rows;this.current=current;
  hasSelection=rows.Length>0;
  options=(Obj)initial.Copy();options["scope"]=prefer&&hasSelection?"selected":"all";
  options["selection"]=new Arr(rows.Select(i=>(J)i).ToArray());
  options["adjust"]=new Obj();options["nudge"]=new Obj();
  DialogBox=Dialog(owner,"导出按键宏",Math.Min(1180,SystemParameters.WorkArea.Width-26),Math.Min(724,SystemParameters.WorkArea.Height-44));
  DialogBox.MinWidth=Math.Min(824,DialogBox.Width);DialogBox.MinHeight=Math.Min(482,DialogBox.Height);
  var dismiss=Btn("关闭",DialogBox.Close);
  dismiss.IsCancel=true;
  save=Btn("保存 XML…",Save,true);
  save.IsEnabled=false;
  driver.SelectionChanged+=(_,_)=>{save.Content=driver.SelectedIndex==0?"保存 XML…":"保存 CSV…";title.IsEnabled=driver.SelectedIndex==0;Enable();};
  title.MaxLength=60;title.TextChanged+=(_,_)=>Enable();
  confirm=Check("我已核对以上提示",false,_=>Enable());confirm.Visibility=Visibility.Collapsed;
  duration=new NumericField("0",0,600000,true,v=>{
   if(!editing&&list.SelectedItem is Entry e&&int.TryParse(v,out int hold)){
    string k=e.Raw["index"].Str();
    if(hold==0)options["adjust"].AsObject().Remove(k);else options["adjust"][k]=hold;
    Update();
   }
  },106);
  duration.ToolTip="毫秒。0 使用动作默认值。应用于同一步的每次重复，自动切人和追加冲刺单独点按。";
  nudge=new NumericField("0",-120,600,true,v=>{
   if(editing||list.SelectedItem is not Entry e||!int.TryParse(v,out int n))return;
   string k=e.Raw["ordinal"].Str();
   if(n==0)options["nudge"].AsObject().Remove(k);else options["nudge"][k]=n;
   Update();
  },94);
  nudge.ToolTip="只改这一次按键与上一键的间隔。正数延后，负数提前，后面的按键跟随平移。1 帧约 16.67 毫秒。";
  probe=Btn("无预输入试按",Probe,false,"在离线模拟里逐键尝试一次。不排队、不补切人、不发送真实按键。");
  probe.IsEnabled=false;
  list.SelectionChanged+=(_,_)=>ShowStroke();
  reset=Btn("还原",()=>{
   if(list.SelectedItem is not Entry e)return;
   if(duration.IsEnabled)options["adjust"].AsObject().Remove(e.Raw["index"].Str());
   options["nudge"].AsObject().Remove(e.Raw["ordinal"].Str());Update();
  });
  var adjust=Block(Col(Docked(selection,right:Wrap(T("本键偏移 帧",Dim,12),nudge,T("本步按住 ms",Dim,12),duration,reset)),note),PanelBg,5);
  ruler.Choose=Jump;
  var previewPane=Docked(list,Col(Docked(summary,right:Row(lead,probe)),new Border{Height=1,Background=B(Line)},ruler),adjust);
  keys=Btn("键位",()=>ShowSection(mapping));
  timing=Btn("时间与范围",()=>ShowSection(inputs));
  alerts=Btn("提示",()=>ShowSection(issues));
  observe=Btn("实测校准",()=>ShowSection(measurements));
  details=Scroll(settings);
  var nav=Col(Labelled("格式",driver,42),Labelled("宏名",title,42),Wrap(timing,keys,alerts,observe));
  side.Children.Add(nav);
  var left=Block(Docked(details,side),PanelBg,8);
  var middle=Split(true,left,Block(previewPane,PanelBg,7),308,252,420);
  message.Cursor=Cursors.Hand;message.ToolTip="查看可定位的导出提示";
  message.MouseLeftButtonUp+=(_,_)=>ShowSection(issues);
  var bottom=Block(Docked(Col(message,confirm),right:Row(dismiss,save)),PanelBg,6);
  DialogBox.Content=Docked(middle,bottom:bottom);
  DialogBox.Loaded+=async (_,_)=>await Prepare();
  DialogBox.Closed+=(_,_)=>{closed.Cancel();closed.Dispose();};
  Content();
  ShowSection(inputs);
 }
 static TextBlock Group(string name){var t=T(name,Blue,13,true);t.Margin=new(5,14,4,5);return t;}
 void ShowSection(StackPanel panel){
  settings.Child=panel;details.ScrollToTop();
  timing.Background=B(panel==inputs?"#396AA3":"#363A41");
  keys.Background=B(panel==mapping?"#396AA3":"#363A41");
  alerts.Background=B(panel==issues?"#396AA3":"#363A41");
  observe.Background=B(panel==measurements?"#396AA3":"#363A41");
  if(panel==measurements)Measurements();
 }
 void Content(){
  var ranges=new List<(string,string)>{("all","全部动作")};
  if(hasSelection)ranges.Add(("selected","所选 "+selected.Length+" 步"));
  ranges.AddRange([("open","起手区"),("loop","循环区"),("end","收尾区")]);
  inputs.Children.Add(Group("动作范围"));
  var scope=KeyPick(ranges,options["scope"].Str(),v=>{options["scope"]=v;Update();});
  inputs.Children.Add(scope);
  int cycles=plan["cycles"].I(1);
  if(cycles>1){
   var cycle=Pick(Enumerable.Range(0,cycles+1).Select(n=>n==0?"全部轮次":"第 "+n+" 轮"),0,i=>{options["cycle"]=i;Update();});
   inputs.Children.Add(Labelled("循环区",cycle,78));
  }
  inputs.Children.Add(Check("保留轴首至首次按键的等待",options["keepLead"].Yes(),on=>{options["keepLead"]=on;Update();}));
  inputs.Children.Add(Group("衔接方案"));
  var profiles=Col();
  inputs.Children.Add(profiles);
  var fields=new Dictionary<string,NumericField>();
  void ExplainPacing(){
   bool measured=options["pacing"].Str()=="measured";
   if(fields.TryGetValue("tap",out var tap)&&options["tap"]==null)tap.Text=measured?"55":"45";
   if(fields.TryGetValue("pre",out var pre)&&options["pre"]==null)pre.Text=measured?"300":"0";
   pacingHint.Text=options["pacing"].Str() switch{
    "measured"=>"04 起手已实测。爆发后第三枪接闪避 24 帧，首次裁灭距 Q 至少 378 帧。三段接普攻至少 44、47、108 帧，不压缩原动作。后续循环需实机复核。",
    "short"=>"切人后至少 15 帧，能量刚满的 Q 留 1 帧。适合先查短间隔。",
    "relaxed"=>"切人后至少 20 帧，技能后留 4 帧。女皇第三枪接闪避至少 24 帧。用于试按，可能超时。",
    _=>"保留本次模拟的施放间隔。实机可能不接收提前按键。"};
  }
  SetPacing=matched=>{
   var modes=new List<(string,string)>{("original","按原时序"),("short","轻留量"),("relaxed","宽留量")};
   if(matched)modes.Add(("measured","女皇 · 04 实测起手"));
   else if(options["pacing"].Str()=="measured")options.Remove("pacing");
   profiles.Children.Clear();
   profiles.Children.Add(KeyPick(modes,options["pacing"]?.Str()??"original",v=>{
    options["pacing"]=v;ExplainPacing();Update();
   }));
   ExplainPacing();
  };
  inputs.Children.Add(pacingHint);inputs.Children.Add(bufferSummary);
  royal.Visibility=Visibility.Collapsed;inputs.Children.Add(royal);
  inputs.Children.Add(Group("额外衔接　·　帧"));
  void Field(string key,string label,int def,int lo,int hi){
   var field=new NumericField(options[key].I(def).ToString(),lo,hi,true,t=>{
    options[key]=int.Parse(t,CultureInfo.InvariantCulture);Update();
   });
   fields[key]=field;
   inputs.Children.Add(Labelled(label,field,116));
  }
  royal.Children.Add(Group("女皇最短间隔　·　帧"));
  royal.Children.Add(Para("只补不足的帧数。0 跟随方案，最后再加下方的额外衔接和单键偏移。"));
  foreach(var (key,label) in new[]{("lanceDash","第三枪 → 闪避"),("firstAfterQ","Q → 首次裁灭"),("firstNormal","一段 → 普攻"),
   ("secondSkill","二段 → 三段"),("secondOther","二段 → 其他"),("thirdNext","三段 → 接招")}){
   var field=new NumericField(options[key].I().ToString(),0,key=="firstAfterQ"?840:240,true,t=>{
    options[key]=int.Parse(t,CultureInfo.InvariantCulture);Update();
   });
   royal.Children.Add(Labelled(label,field,126));
  }
  Field("skillGap","战技 E 之后",0,0,120);
  Field("burstGap","爆发 Q 之后",0,0,120);
  Field("swapGap","切人之后",0,0,120);
  inputs.Children.Add(Para("没有预输入时，可先增加 3 帧（50 ms）再试按。点表中一行可单独改这一键。"));
  inputs.Children.Add(Group("时序　·　毫秒"));
  inputs.Children.Add(Check("保留按住时长，顺延后续按键",options["keepHolds"].Yes(),on=>{options["keepHolds"]=on;Update();}));
  inputs.Children.Add(Para("默认优先保持下一次按下时刻。启用后按整帧让出松键时间，后续按键也会推迟。"));
  Field("pre","开始前等待",0,0,60000);
  Field("speed","速度 %",100,25,200);
  Field("tap","点按",45,1,2000);
  Field("hold","长按战技",500,1,30000);
  Field("charge","重击",350,1,30000);
  Field("aim","蓄力瞄准",1000,1,30000);
  inputs.Children.Add(Para("按实际施放帧换算。等待和冷却保留在按键间隔中。点选右侧动作可单独改按住时长。"));
  inputs.Children.Add(Group("在电脑上导入"));
  inputs.Children.Add(Para("Synapse 4 → 宏 → 导入。选择保存的 XML 核对顺序和延时。CSV 仅用于查阅。"));
  inputs.Children.Add(Para("本工具只保存文件。使用前请核对目标软件的规则。"));
 }
 void Bindings(bool force=false){
  if(mapping.Children.Count>0&&!force)return;
  mapping.Children.Clear();
  var all=preview["codebook"].AsArray().Select(k=>(k["id"].Str(),k["label"].Str())).ToArray();
  mapping.Children.Add(Group("输入映射"));
  foreach(var item in preview["bindings"].AsArray()){
   string id=item["id"].Str();
   if(id.StartsWith("swap")&&id[4]-'0'>names.Length)continue;
   var key=KeyPick(all,item["button"].Str(),v=>{options["bind"]??=new Obj();options["bind"][id]=v;Update();});
   var label=id.StartsWith("swap")?id[4]+"  "+Name(id[4]-'1'):item["label"].Str();
   mapping.Children.Add(Labelled(label,key,107));
  }
  mapping.Children.Add(Btn("还原默认键位",()=>{options.Remove("bind");mapping.Children.Clear();Update();}));
  mapping.Children.Add(Para("键位和通用时长在本次应用会话内沿用。按步设置仅用于当前导出。"));
 }
 void Jump(int index){
  if(index<0||index>=list.Items.Count)return;
  list.SelectedIndex=index;
  list.ScrollIntoView(list.SelectedItem);
 }
 void AddIssue(string text,string color){
  var item=Para(text,color);
  issues.Children.Add(item);
  var m=Regex.Match(text,@"^第\s*(\d+)\s*步");
  if(!m.Success||!int.TryParse(m.Groups[1].Value,out var step))return;
  int i=0;
  foreach(Entry row in list.Items){
   if(row.Raw["index"].I()+1==step){
    item.Cursor=Cursors.Hand;
    item.ToolTip="定位第 "+step+" 步";
    item.MouseLeftButtonUp+=(_,_)=>Jump(i);
    return;
   }
   i++;
  }
 }
 void ShowStroke(){
  editing=true;
  var e=list.SelectedItem as Entry;var item=e?.Raw;
  duration.IsEnabled=e!=null&&!item["auto"].Yes()&&!item["after"].Yes();
  ruler.Update(preview,list.SelectedIndex);
  nudge.IsEnabled=e!=null;
  nudge.Text=e==null?"0":item["fine"].I().ToString();
  reset.IsEnabled=e!=null&&(item["fine"].I()!=0||duration.IsEnabled&&options["adjust"]?[item["index"].Str()]!=null);
  duration.Text=e==null?"0":item["requested"].I(e.Length).ToString();
  selection.Text=e==null?"选择一条按键查看时间和来源。":$"第 {e.Step} 步 · {e.Who} · {e.Action}　{item["gesture"]}";
  note.Text=e==null?"":$"{e.Frame}　{e.Key} 按下 {e.Down} ms，松开 {e.Up} ms。"+item["note"].Str();
  if(e!=null){
   int i=list.SelectedIndex;
   var result=trial?["rows"].At(i);
   if(item["risk"].Str().Length>0)note.Text+="　"+item["risk"];
   if(item["timing"].Str().Length>0)note.Text+="　"+item["timing"];
   if(result!=null&&(result["expectedHits"].I()>0||result["hits"].I()>0))
    note.Text+=$"　关联命中 {result["expectedHits"]} → {result["hits"]}";
   if(result?["why"].Str().Length>0)note.Text+="　"+result["why"].Str();
   note.Text+=$"　原请求 F{item["request"]} → 施放 {e.Frame}　试按 {e.Attempt}";
   int gap=i>0?e.Down-((Entry)list.Items[i-1]).Up:e.Down;
   note.Text+="　"+(i==0?$"开头等待 {gap} ms":gap>=0?$"距上一键松开 {gap} ms":$"与上一键重叠 {-gap} ms");
   if(i==list.Items.Count-1&&preview["tail"].I()>0)note.Text+="　末尾等待 "+preview["tail"].I()+" ms";
  }
  editing=false;
  if(settings.Child==measurements)Measurements();
 }
 void Measurements(){
  var box=measurements.Children;
  box.Clear();
  if(list.SelectedItem is not Entry row){box.Add(Para("先选择要核对的按键。"));return;}
  var s=row.Raw;int i=list.SelectedIndex;
  var following=i+1<list.Items.Count?list.Items[i+1] as Entry:null;
  var frames=s["contacts"]?["frames"].AsArray();
  bool royalSecond=s["timingTrial"].Str() is "verdict2" or "repeated";
  if(!royalSecond){
   var ready=list.Items.OfType<Entry>().FirstOrDefault(v=>v.Raw["timingTrial"].Str()=="verdict2");
   if(ready!=null)box.Add(Btn($"定位第 {ready.Step} 步 · 裁灭二段",()=>{Jump(list.Items.IndexOf(ready));details.ScrollToTop();},true));
  }
  string Title(Entry e)=>e.Raw["lance"].I()>0?$"枪击 {e.Raw["lance"]}":e.Raw["label"].Str();
  void Record(CalibrationStudy study)=>new CalibrationDesk(DialogBox,study).View.ShowDialog();
  box.Add(Group($"第 {row.Step} 步　{row.Who}"));
  box.Add(Para($"{row.Action}　{row.Frame} 出手"));
  box.Add(Group("命中时机"));
  if(frames?.Count>0){
   int first=frames[0].I(),last=frames[^1].I();
   box.Add(Para($"出手到首次关联伤害　{first} 帧",White));
   if(first!=last)box.Add(Para($"出手到末次关联伤害　{last} 帧",White));
   var observed=trial?["rows"].At(i)?["contacts"]?["frames"].AsArray();
   if(observed?.Count>0)box.Add(Para($"无预输入试按　首击 {observed[0]} 帧　末击 {observed[^1]} 帧"));
   void MeasureHit(string which,int offset)=>Record(new CalibrationStudy{
    Subject=Title(row)+" · "+which,Metric="frames",Reference=offset,
    AnchorEvent="本招动作开始 → "+which+"首次出现",
    Condition="同一目标距离、攻速和停顿设置。选定同一种出伤信号，排除其他来源的伤害。"});
   var hitButtons=Wrap(Btn("测首击",()=>MeasureHit("首击",first)));
   if(first!=last)hitButtons.Children.Add(Btn("测末击",()=>MeasureHit("末击",last)));
   box.Add(hitButtons);
   if(royalSecond){
    box.Add(Para("第三枪接二段，录像图标到出伤记录约 31–32 帧。直接连按 E 尚未核对。"));
    bool repeated=s["timingTrial"].Str()=="repeated";
    var revision=stamp;
    var compare=Btn("对照试算…",()=>new MacroTimingDesk(DialogBox,plan,s,options,
       ()=>current()&&revision==stamp&&ReferenceEquals(list.SelectedItem,row)).View.ShowDialog(),true);
    compare.IsEnabled=!repeated;
    box.Add(Wrap(compare,Btn("对照 3 段录像",()=>Record(CalibrationExamples.Get("verdict2") with{Reference=first}))));
    box.Add(Para(repeated?"这一步重复执行。请先将本次二段拆成只执行一次的独立步骤。":"默认 23 帧与候选值分别复算，核对后可以另存副本。"));
   }
  }else box.Add(Para("这次出手没有关联伤害记录。"));
  if(following!=null){
   var next=following.Raw;
   int gap=next["frame"].I()-s["frame"].I();
   int ms=following.Down-row.Down;
   int keys=next["tryAt"].I()-s["tryAt"].I();
   box.Add(Group("接招间隔"));
   box.Add(Para($"下一键　{following.Who} · {following.Action}"));
   box.Add(Para($"模拟出手相隔　{gap} 帧\n导出按下相隔　{keys} 帧（{ms} ms）",White));
   box.Add(Para("模拟间隔含等待、状态和冷却。导出间隔另计补帧及手调。"));
   box.Add(Btn("测最早接招",()=>Record(new CalibrationStudy{
    Subject=Title(row)+" → "+Title(following),Metric="transition",Reference=gap,
    AnchorEvent="前招起始 → 下一键按下，另记是否出手",
    Condition="对照值取两次模拟出手的间隔。排除其他等待后，分别用一次成功和一次失败约束接招帧。"})));
  }
  box.Add(Para("核对结果可另存。不会直接改动排轴。"));
 }
 internal static Obj Snapshot(J report){
  var why=report["why"];
  var actions=new Arr();
  foreach(var a in why["actions"].AsArray()){
   var item=new Obj();
   foreach(string k in new[]{"seq","index","start","state","id","key","actor","cycle","repeat","auto","after","cancelled","label","reason","requested","ready","hits","interrupted"})
    if(a[k]!=null)item[k]=a[k].Copy();
   if(a["key"].Str()=="burst"&&a["start"].I()>0){
    var f=a["start"].I();var actor=a["actor"].I();
    foreach(var (field,index) in new[]{("powerBefore",f-1),("powerOnPress",f)})
     if(report["frames"].At(index).At(7).At(actor) is Arr meter)
      item[field]=new Arr(null,null,meter.At(2)?.Copy(),meter.At(3)?.Copy());
   }
   if((a["key"].Str() is "attack" or "burst" or "skill")&&a["start"]!=null&&report["frames"].At(a["start"].I())?.At(1) is J title)
    item["motion"]=title.Str();
   actions.Add(item);
  }
  var contacts=new Arr();
  foreach(var hit in why["contacts"].AsArray()){
   if(hit["kind"].Str()!="damage"||hit["request"].I()<=0)continue;
   contacts.Add(new Obj{["kind"]="damage",["frame"]=hit["frame"].I(),["actor"]=hit["actor"].I(),["request"]=hit["request"].I()});
  }
  return new Obj{
   ["why"]=new Obj{["contacts"]=contacts,["aligned"]=why["aligned"].Yes(),["actions"]=actions,["end"]=why["end"].I()},
   ["initial"]=report["frames"]?[0]?[0].I()??0,
   ["inputs"]=new Arr((report["inputs"] as Arr??[]).Where(v=>v["status"].Str()=="swap").Select(v=>v.Copy()).ToArray())};
 }
 async Task Prepare(){
  var token=closed.Token;
  try{
   lead.Text=data==null?"单独试算 1 次":"当前回放样本";
   var q=new Obj();
   if(data!=null)q["report"]=Snapshot(data);
   tape=await Bridge("macro-source",plan,q,token);
   if(!token.IsCancellationRequested){
    SetPacing(tape["measured04"].Yes());
    royal.Visibility=tape["rows"].AsArray().Any(r=>r["stage"]!=null||r["lance"]!=null)?Visibility.Visible:Visibility.Collapsed;
    Update();
   }
  }catch(Exception ex){if(!token.IsCancellationRequested)Error(ex.Message);}
 }
 void Error(string text){
  preview=null;summary.Text="暂时无法导出";list.ItemsSource=null;
  message.Text=text;message.Foreground=B("#FF9789");save.IsEnabled=false;
 }
 static Obj Request(J tape,J options)=>new(){["tape"]=tape.Copy(),["options"]=options.Copy()};
 internal static Task<J> Export(J tape,J options,string name,bool csv,bool agree,CancellationToken token=default){
  var req=Request(tape,options);
  req["save"]=new Obj{["format"]=csv?"timing":"synapse4",["name"]=name,["confirm"]=agree,["id"]=Guid.NewGuid().ToString("D")};
  return Bridge("macro",null,req,token);
 }
 void Enable(){
  probe.IsEnabled=preview!=null&&!busy&&current()&&preview["errors"].AsArray().Count==0;
  save.IsEnabled=preview!=null&&!busy&&current()&&preview["errors"].AsArray().Count==0&&
   (driver.SelectedIndex==1||!string.IsNullOrWhiteSpace(title.Text))&&
   (!TrialIssue&&preview["warnings"].AsArray().Count==0||confirm.IsChecked==true);
 }
 async void Update(){
  if(tape==null||closed.IsCancellationRequested)return;
  var revision=++stamp;var token=closed.Token;
  preview=null;trial=null;trialLog.Children.Clear();probe.IsEnabled=false;save.IsEnabled=false;confirm.IsChecked=false;
  try{
   await Task.Delay(105,token);
   if(revision!=stamp||token.IsCancellationRequested)return;
   var result=await Bridge("macro",null,Request(tape,options),token);
   if(revision!=stamp||token.IsCancellationRequested)return;
   if(!current()){Error("动作已变化，请重新打开导出窗口。");return;}
   preview=result;
   BindRows(result);
   Bindings();
   int manual=result["manual"].I(),absent=result["absent"].I();
   var errors=result["errors"].AsArray();var warnings=result["warnings"].AsArray();
   int actor=result["initial"].I();
   summary.Text=$"{list.Items.Count} 次按键　{result["total"].I()/1000d:0.000} 秒"+(list.Items.Count>0?$"　起始前台 {actor+1}  {Name(actor)}":"");
   bufferSummary.Text=$"补帧 {result["padded"]} 处　当帧充满 {result["edgeCount"]} 次"+
    (result["risks"].I()>0?$"　实机留意 {result["risks"]} 处":"")+
    (result["beyond"].I()>0?$"　超时 {result["beyond"]} 键":"");
   bufferSummary.Foreground=B(result["beyond"].I()+result["risks"].I()>0?Gold:Dim);
   issues.Children.Clear();issues.Children.Add(trialLog);issues.Children.Add(Group("核对本次导出"));
   issues.Children.Add(Para($"需要手动完成 {manual} 次　未执行 {absent} 次"));
   if(result["audit"] is Obj audit){
    int cuts=audit["clipped"].I(),pads=audit["preserved"].I();
    if(cuts>0||pads>0){
     bufferSummary.Text+=cuts>0?$"　缩短 {cuts} 键":$"　保留时长顺延 {audit["addedFrames"]} 帧";
     bufferSummary.Foreground=B(Gold);
    }
    issues.Children.Add(Para($"开始前等待 {audit["pre"]} ms　末尾等待 {audit["tailMs"]} ms　总长 {audit["totalMs"]} ms"));
    if(audit["roundingMs"]!=null)
     issues.Children.Add(Para($"按 {audit["speed"]}% 速度换算，末键调整 {audit["lastDeltaMs"]} ms，最大取整误差 {F(audit["roundingMs"].D(),3)} ms。"));
    if(audit["overrunMs"].I()>0)
     issues.Children.Add(Para($"文件末尾比原模拟终点晚 {audit["overrunMs"]} ms，含松键时间。",Gold));
    if(cuts>0){
     issues.Children.Add(Para($"缩短了 {cuts} 次按住，共 {audit["removedMs"]} ms。若影响长按判定，可在「时间与范围」勾选保留按住时长。",Gold));
    }
    if(pads+cuts>0){
     int index=0;
     foreach(var sample in result["strokes"].AsArray()){
      int pos=index++;
      if(sample["clippedMs"]==null&&sample["holdPad"]==null)continue;
      var action=sample["clippedMs"]!=null?$"按住 {sample["requested"]} → {sample["up"].I()-sample["down"].I()} ms":$"顺延 {sample["holdPad"]} 帧";
      issues.Children.Add(Btn($"第 {sample["index"].I()+1} 步　{sample["key"]}　{action}",()=>Jump(pos)));
      if(issues.Children.Count>=17){issues.Children.Add(Para("其余改动可在右侧逐键查看。"));break;}
     }
    }
    if(audit["omitted"] is Arr skipped&&skipped.Count>0){
     issues.Children.Add(Para("需手动操作的步骤只保留时间，不生成按键。",Gold));
     foreach(var miss in skipped.Take(6))issues.Children.Add(Para($"第 {miss["index"].I()+1} 步　F{miss["frame"]}　{miss["reason"]}"));
    }
   }
   alerts.ToolTip=$"{errors.Count} 处冲突　{warnings.Count} 条提示";
   foreach(var s in errors)AddIssue(s.Str(),"#FF9789");
   foreach(var s in warnings)AddIssue(s.Str(),Gold);
   string text=errors.Count>0?errors[0].Str():warnings.Count>0?$"有 {warnings.Count} 条提示　"+warnings[0].Str():"按下与松开已配对。可先保存按键时序表，核对实际间隔。";
   confirm.Visibility=warnings.Count>0&&errors.Count==0?Visibility.Visible:Visibility.Collapsed;
   message.Text=text;message.Foreground=B(errors.Count>0?"#FF9789":warnings.Count>0?Gold:Dim);
   message.ToolTip="单击查看全部提示";message.Cursor=Cursors.Hand;
   if(errors.Count+warnings.Count==0)issues.Children.Add(Para("键位没有重叠。接招情况请查看试按结果。",Green));
   Enable();
  }catch(Exception ex){if(!token.IsCancellationRequested&&revision==stamp)Error(ex.Message);}
 }
 static string Verdict(J stroke,J result){
  if(result!=null&&result["state"].Str()!="已出手")return result["state"].Str();
  if(stroke["risk"].Str().Length>0)return "偏早";
  return result?["hitChange"].Yes()==true?"命中变":result?["state"].Str()??"—";
 }
 void BindRows(J result){
  var prev=list.SelectedItem as Entry;
  var entries=result["strokes"].AsArray().Select((s,i)=>new Entry(
   (s["index"].I()+1).ToString()+(s["cycle"].I()>1?"/"+s["cycle"]:""),
   Name(s["actor"].I()),s["label"].Str()+(s["repeat"].I()>1&&s["stage"]==null?" · "+s["repeat"]:""),"F"+s["frame"],
   "F"+s["tryAt"],Verdict(s,trial?["rows"].At(i)),
   s["key"].Str(),s["down"].I(),s["up"].I()-s["down"].I(),s["up"].I(),s)).ToList();
  list.ItemsSource=entries;
  int index=prev==null?-1:entries.FindIndex(v=>v.Raw["ordinal"].I()==prev.Raw["ordinal"].I());
  if(entries.Count>0)Jump(index<0?0:index);
  ShowStroke();
 }
 bool TrialIssue=>trial!=null&&(trial["lost"].I()+trial["changed"].I()+trial["prefixFailed"].I()+trial["risks"].I()>0);
 async void Probe(){
  if(!probe.IsEnabled||busy||preview==null||!current())return;
  var token=closed.Token;int revision=stamp;
  busy=true;Enable();
  probe.Content="试按中…";
  try{
   var tested=await Bridge("macro-probe",plan,Request(tape,options),token);
   if(token.IsCancellationRequested||revision!=stamp||!current())return;
   trial=tested;
   BindRows(preview);
   trialLog.Children.Clear();
   trialLog.Children.Add(Group("无预输入试按"));
   var header=$"出手 {trial["passed"].I()}　丢失 {trial["lost"].I()}　变化 {trial["changed"].I()}";
   if(trial["risks"].I()>0)header+=$"　实机留意 {trial["risks"]} 处";
   trialLog.Children.Add(Para(header,TrialIssue?Gold:Green));
   if(trial["differentHits"].I()>0)trialLog.Children.Add(Para($"另有 {trial["differentHits"]} 次已出手，但关联命中次数不同。可在按键行中核对。",Gold));
   if(trial["prefix"].I()>0)trialLog.Children.Add(Para($"选区前按原时序恢复 {trial["prefix"]} 次按键，其中 {trial["prefixFailed"]} 次不符。"));
   trialLog.Children.Add(Para("每次只在按下帧尝试一次。只检验模拟器能否接招，不发送按键，不验证实机延迟、按住手势或瞄准。"));
   if(trial["ignored"].Yes())trialLog.Children.Add(Para("走位、转向和锁定轨道未带入本次试按。",Gold));
   if(trial["unseeded"].Yes())trialLog.Children.Add(Para("未指定种子，试按使用 "+trial["seed"]+"，战况可能变化。",Gold));
   int first=-1,n=0;
   foreach(var r in trial["rows"].AsArray()){
    if(r["state"].Str()=="已出手"&&r["risk"].Str().Length==0){n++;continue;}
    int i=n++;
    if(first<0)first=i;
    if(trialLog.Children.Count>=50)continue;
    var where=r["zone"].I()==1?$"第 {r["cycle"]} 轮 · ":"";
    var block=Para($"{where}第 {r["index"].I()+1} 步 · {r["label"]}  F{r["at"]}\n{r["state"]}　{r["why"]} {r["risk"]}",Gold);
    block.Cursor=Cursors.Hand;block.ToolTip="跳转到对应按键";
    block.MouseLeftButtonUp+=(_,_)=>Jump(i);
    trialLog.Children.Add(block);
   }
   if(n>0&&trialLog.Children.Count>=50)trialLog.Children.Add(Para("其余结果可点选按键行查看。"));
   if(first>=0)Jump(first);
   message.Text="无预输入试按　"+header+(TrialIssue?"　点提示定位":"　仅核对模拟接招");
   message.Foreground=B(TrialIssue?Gold:Green);
   if(TrialIssue){confirm.Visibility=Visibility.Visible;confirm.IsChecked=false;}
   ShowSection(issues);
  }catch(Exception ex){
   if(!token.IsCancellationRequested&&revision==stamp){message.Text="无法试按　"+ex.Message;message.Foreground=B(Gold);}
  }finally{
   busy=false;
   if(!token.IsCancellationRequested){probe.Content="无预输入试按";Enable();}
  }
 }
 async void Save(){
  if(!save.IsEnabled||busy||!current()||preview==null)return;
  bool csv=driver.SelectedIndex==1;
  string ext=csv?".csv":".xml";
  string name=title.Text.Trim();
  string safeName=Regex.Replace(name,"["+Regex.Escape(new string(Path.GetInvalidFileNameChars()))+"]","_").Trim(' ','.');
  var pick=new Microsoft.Win32.SaveFileDialog{Title=csv?"导出按键时序表":"导出到雷蛇 Synapse 4",FileName=(safeName==""?"排轴练习":safeName)+ext,
    Filter=csv?"按键时序表 (*.csv)|*.csv":"雷蛇 Synapse 4 宏 (*.xml)|*.xml",DefaultExt=ext,AddExtension=true,OverwritePrompt=true};
  if(pick.ShowDialog(DialogBox)!=true)return;
  if(!string.Equals(Path.GetExtension(pick.FileName),ext,StringComparison.OrdinalIgnoreCase)){
   message.Text="请使用 "+ext+" 扩展名。";message.Foreground=B(Gold);return;
  }
  var token=closed.Token;
  busy=true;Enable();
  try{
   var expected=preview;var revision=stamp;
   var saved=await Export(tape,options,name,csv,confirm.IsChecked==true,token);
   if(token.IsCancellationRequested||revision!=stamp)return;
   if(!current()||!J.DeepEquals(saved["strokes"],expected["strokes"])||!J.DeepEquals(saved["audit"],expected["audit"])||
     saved["verified"]?["format"].Str()!=(csv?"timing":"synapse4")||
     saved["verified"]?["events"].I()!=expected["audit"]["events"].I()||
     saved["verified"]?["totalMs"].I()!=expected["total"].I())
    throw new InvalidDataException("文件与预览不一致，请重新核对后再导出。");
   var text=saved["file"].Str();
   if(text.Length==0)throw new InvalidDataException("没有生成有效内容。");
   Atomic(pick.FileName,text);
   message.Text="已核对按键和时长，已保存 "+Path.GetFileName(pick.FileName)+(csv?"":"　·　在 Synapse 4 的「宏」中选择「导入」。");
   message.Foreground=B(Green);
  }catch(Exception ex){if(!token.IsCancellationRequested){message.Text=ex.Message;message.Foreground=B(Gold);}}
  finally{busy=false;if(!token.IsCancellationRequested)Enable();}
 }
}
