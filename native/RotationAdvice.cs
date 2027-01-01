namespace Rotation;

partial class MainWin {
 void OpenRotationAdvice(bool video,int step=-1,string energyGoal=null){
  if(!FinishWorkspaceInput())return;
  if(plan["custom"].Yes()&&!video){status.Text="请先切换到结构化动作编辑器。";return;}
  var original=plan.Copy();long doc=planDocument,revision=planRevision;
  if(original["custom"].Yes()){
   original["custom"]=false;original["steps"]=new Arr();original["script"]="";original.AsObject().Remove("interactive");
  }
  var names=original["team"].AsArray().Select(m=>WorkActor(m)["name"].Str()).ToArray();
  bool Fresh()=>doc==planDocument&&revision==planRevision;
  if(video&&names.Length==0)VideoDesk.CaptureSlots(this,original,Fresh,true);
  else if(video)new VideoDesk(this,original,names,Fresh).View.ShowDialog();
  else{
   var desk=new AdviceDesk(this,original,names,Fresh,step);
   if(energyGoal!=null)desk.RunOnOpen(energyGoal);
   desk.View.ShowDialog();
  }
 }
 // This same transformation is used by the desktop save dialog and the MCP
 // preview command. It never edits the input or applies an unverified patch.
 internal static J AdviceCopy(J original,J summary,Arr rows,int index){
  var next=original.Copy();string suffix;
  if(summary["focus"].Str()=="damage"){
   var item=rows.At(index);
   int samples=summary["samples"].I();
   if(item?["eligible"].Yes()!=true||item["kind"].Str()!="damage"||samples is <1 or >5||
      item["wins"].I()!=samples||item["deltas"] is not Arr deltas||deltas.Count!=samples||
      summary["comparison"]?["seeds"] is not Arr seeds||seeds.Count!=samples)
    throw new InvalidDataException("请选择所有样本都有收益、没有已知冲突的候选。");
   Obj[] changes;
   if(item["changes"] is Arr pair&&pair.Count==2&&pair[0] is Obj a&&pair[1] is Obj b&&
      item["change"]==null&&item["interaction"]?["perSeed"] is Arr effects&&effects.Count==samples&&
      summary["comparison"]?["search"]?["pairs"].I()>0){
    changes=[a,b];
    // Both single controls have to exist in the same finished report.
    foreach(var part in changes)
     if(!rows.Any(r=>r?["deltas"] is Arr d&&d.Count==samples&&J.DeepEquals(r["change"],part)))
      throw new InvalidDataException("缺少组合的单项对照，请重新试排。");
   }else if(item["change"] is Obj change&&item["changes"]==null&&item["interaction"]==null)changes=[change];
   else throw new InvalidDataException("缺少完整的改动与复测结果，请重新试排。");
   var touched=new HashSet<int>();
   foreach(var part in changes){
    int step=part["step"].I(),to=part["to"].I();
    var row=step>0?next["steps"].At(step-1):null;
    if(row==null||!touched.Add(step)||row["who"].I()+1!=part["slot"].I()||row["times"].I()!=part["from"].I()||
       row["key"].Str()!=part["key"].Str()||row["key"].Str() is not ("attack" or "wait")||
       to==row["times"].I()||to<1||to>(row["key"].Str()=="attack"?50:36000))
     throw new InvalidDataException("排轴已变化或改动冲突，请重新对照。");
   }
   foreach(var part in changes)next["steps"][part["step"].I()-1]["times"]=part["to"].I();
   suffix=changes.Length==2?" · 组合试排":" · 试排";
   if(summary["conditions"] is Obj conditions){
    if(conditions["duration"]!=null)next["duration"]=conditions["duration"].Copy();
    if(conditions["zeroEnergy"].Yes()){
     next["ignore"]=false;foreach(var member in next["team"].AsArray())member["energy"]=0;
    }
   }
  }else if(summary["focus"].Str()=="encounter"&&summary["conditions"]?["waves"] is Obj waves){
   var selected=rows.At(index);
   if(selected?["kind"].Str()!="encounter"||!selected["eligible"].Yes()||selected["mode"].Str()!="legacy"||
      waves["enemyBlueprint"] is not Obj map||waves["count"].I() is <2 or >5||selected["seed"]==null)
    throw new InvalidDataException("请选择已复算的多波关卡。");
   foreach(string key in new[]{"monster","dummyAuras","dummyLayout"})next.AsObject().Remove(key);
   if(next["interactive"] is Obj input)input.Remove("placement");
   var scene=SceneGraph.FromTemplate(map,false);
   next["targets"]=waves["count"].Copy();
   scene.Enemy.Environment=EnemyLayout.Settings(next);
   next["enemyBlueprint"]=EnemyLibrary.Package(scene);
   next["enemyBehavior"]=new Obj{["mode"]="legacy"};
   next["hurtEnemy"]=0;next["iterations"]=1;next["fixedSeed"]=selected["seed"].Copy();
   if(summary["conditions"]["duration"] is J seconds)next["duration"]=seconds.Copy();
   if(summary["conditions"]["zeroEnergy"].Yes()){
    next["ignore"]=false;foreach(var member in next["team"].AsArray())member["energy"]=0;
   }
   suffix=" · "+waves["count"]+" 波试排";
  }else if(summary["focus"].Str()=="encounter"){
   var row=rows.At(index);
   var walk=row?["survival"]?["walk"];
   if(original["interactive"] is not Obj||row?["eligible"].Yes()!=true||walk?["verified"].Yes()!=true||
      !walk["eligible"].Yes()||walk["tradeoff"].Yes()||walk["mode"].Str()!=row["mode"].Str()||
      walk["seed"]==null||summary["conditions"]?["enemy"]!=null||summary["conditions"]?["waves"]!=null||
      walk["moves"] is not Arr trialMoves||trialMoves.Count!=2)
    throw new InvalidDataException("只有保留原环境、通过实战复算且未掉招的走位可另存。");
   int count=summary["samples"].I();
   if(count is <1 or >5||walk["samples"].I()!=count||walk["passed"].I()!=count||
      !walk["returned"].Yes()||!J.DeepEquals(summary["seed"],walk["seed"])||
      walk["trials"] is not Arr trials||trials.Count!=count)
    throw new InvalidDataException("缺少对应种子的走位复核记录，请重新分析。");
   var outward=trialMoves[0];var back=trialMoves[1];
   int duration=outward["duration"].I();
   if(duration is <4 or >45||duration!=back["duration"].I()||outward["at"].I()<=walk["lock"].I()||
      outward["at"].I()+duration!=walk["frame"].I()||back["at"].I()<=walk["frame"].I()||
      outward["speed"].D()!=5||back["speed"].D()!=5||outward["x"].D()!=-back["x"].D()||outward["y"].D()!=-back["y"].D())
    throw new InvalidDataException("两段移动的时间、速度或方向与走位复核不一致。");
   for(int i=0;i<count;i++){
    var t=trials[i];
    var seed=(walk["seed"].D()-1+104729d*i)%4294967295d+1;
    if(t?["seed"].D()!=seed||!t["passed"].Yes()||!t["verified"].Yes()||!t["returned"].Yes()||t["tradeoff"].Yes()||
       t["deltaLost"].D()>=0||t["deltaDps"].D()<0||t["extraContacts"].I()!=0||t["extraEffects"].I()!=0||t["heavier"].I()!=0||
       t["dropped"].I()!=0||t["delayed"].I()!=0||t["fewerHits"].I()!=0||t["offset"].D(1)>.05||
       t["outAt"].I()!=outward["at"].I()||t["backAt"].I()!=back["at"].I()||t["end"].I()!=t["backAt"].I()+duration||
       !J.DeepEquals(t["x"],outward["x"])||!J.DeepEquals(t["y"],outward["y"])||
       t["miss"].I()<t["frame"].I()||t["miss"].I()>=t["backAt"].I()||
       new[]{"lock","frame","slot","enemySlot","instance","node","start","part"}.Any(k=>t[k]==null||!J.DeepEquals(t[k],walk[k])))
     throw new InvalidDataException("走位未在所有种子下通过同段复核，不能另存。");
   }
   var movement=next["interactive"];
   if(movement["moves"]==null)movement["moves"]=new Arr();
   var moves=movement["moves"].AsArray();
   if(moves.Any(m=>m["bind"].Str().Length>0||m["at"].I()<=back["at"].I()+duration&&m["at"].I()+m["duration"].I()>=outward["at"].I()))
    throw new InvalidDataException("原移动轨已占用走位时段，请重新复算。");
   foreach(var move in trialMoves){
    if(move["kind"].Str()!="move"||move["mode"].Str()!="walk"||move["duration"].I()<1||
       movement["aims"] is Arr aims&&aims.Any(a=>a["id"].Str()==move["id"].Str())||
       moves.Any(m=>m["id"].Str()==move["id"].Str()))
     throw new InvalidDataException("走位与原移动轨道有冲突，请重新复算。");
    moves.Add(move.Copy());
   }
   if(next["enemyBehavior"]==null)next["enemyBehavior"]=new Obj();
   next["enemyBehavior"]["mode"]=walk["mode"].Copy();
   next["fixedSeed"]=walk["seed"].Copy();next["iterations"]=1;
   if(summary["conditions"]?["duration"] is J seconds)next["duration"]=seconds.Copy();
   if(summary["conditions"]?["zeroEnergy"].Yes()==true){
    next["ignore"]=false;foreach(var member in next["team"].AsArray())member["energy"]=0;
   }
   suffix=" · 侧移回位试排";
  }else if(summary["focus"].Str()=="video"&&summary["video"] is Obj video){
   if(index==3){
    var calibration=video["calibration"];
    if(calibration?["trial"] is not Obj trial||!trial["canSave"].Yes()||trial["changed"].I()!=0||
       trial["candidate"].I() is <1 or >600||calibration["basis"].Str() is not ("editor" or "reference"))
     throw new InvalidDataException("需先用另一场录像复验，并通过单步命中对照。");
    if(calibration["basis"].Str()=="editor")next=AdviceCopy(original,summary,rows,1);
    var s=next["steps"].At(trial["index"].I());
    if(s?["key"].Str()!="skill"||s["times"].I()!=1||trial["params"]==null)
     throw new InvalidDataException("试验动作已改变，请重新复核。");
    s["params"]=trial["params"].Copy();
    next["fixedSeed"]=trial["seed"].Copy();next["iterations"]=1;
    var trialTitle=next["title"].Str();
    if(trialTitle.Length>52)trialTitle=trialTitle[..(char.IsHighSurrogate(trialTitle[51])?51:52)];
    next["title"]=trialTitle+" · 二段命中试验";
    return next;
   }
   if(index==5)return FitTrialCopy(original,summary,rows);
   if(index==6)return WaitSequenceCopy(original,summary,rows);
   if(index==4){
    if(video["calibration"]?["continuation"] is not Obj hold||!hold["canSave"].Yes()||
      !hold["allExecuted"].Yes()||!hold["matched"].Yes()||hold["changed"].Yes()||hold["parameter"].Str()!="continue_hold=1"||
      hold["seed"].Str()!=summary["seed"].Str()||hold["steps"] is not Arr edits||edits.Count<3||edits.Count!=hold["closer"].I()||
      video["retimed"]?["formChanges"].I()!=0||video["inputs"].I()!=0||video["afterTimer"].I()!=0)
     throw new InvalidDataException("需要连续长按副本中所有衔接更接近实测，且全部动作与幻戏形态复算通过。");
    next=AdviceCopy(original,summary,rows,2);
    foreach(var edit in edits){
     int i=edit["step"].I()-1,slot=edit["slot"].I()-1;
     var charge=next["steps"].At(i);var previous=next["steps"].At(i-1);
     var record=rows.At(edit["event"].I()-1);
     if(charge?["key"].Str()!="charge"||previous?["key"].Str()!="skill"||record?["cue"].Str()!="phantasm"||
        record["draftStep"].I()!=i+1||charge["params"].Str()!=""||next["team"].At(slot)?["id"].Str()!="nefer"||
        charge["who"].I()!=slot||previous["who"].I()!=slot||charge["buffer"].I()!=0||
        previous["at"].I()!=edit["skill"].I()||charge["at"].I()!=edit["charge"].I())
      throw new InvalidDataException("长按试验与当前校时步骤不一致，请重新复核。");
     charge["params"]="continue_hold=1";
    }
    var copyTitle=original["title"].Str();
    if(copyTitle.Length>50)copyTitle=copyTitle[..(char.IsHighSurrogate(copyTitle[49])?49:50)];
    next["title"]=copyTitle+" · 持续长按试验";
    return next;
   }
   if(index is not (0 or 1 or 2))throw new InvalidDataException("录像草稿的 0 表示按时间，1 表示按动作顺序，2 表示校时复算，3 表示复验通过的命中试验，4 表示连续长按试验，5 表示微调起手试验，6 表示连续等球试验。");
   bool plain=index==1;string field=index switch{1=>"editor",2=>"retimed",_=>"candidate"};
   var steps=new Arr(rows.Where(r=>r[field]!=null).Select(r=>r[field].Copy()).ToArray());
   var format=index==0?video:video[field];
   if(steps.Count==0||format==null||steps.Count!=format["steps"].I()||index==0&&video["notExecuted"]==null||
      index==2&&steps.Count!=format["executed"].I())
    throw new InvalidDataException("没有完成模拟复核的录像草稿，请先核对动作和参数。");
   next["steps"]=steps;next["cycles"]=1;next["duration"]=format["duration"].I();
   if(plain)next.AsObject().Remove("interactive");
   else next["interactive"]=new Obj{["version"]=1,["initial"]=video["initialSlot"].I()-1};
   next["fixedSeed"]=summary["seed"].Copy();next["iterations"]=1;
   next["custom"]=false;next["script"]="";
   suffix=index switch{1=>" · 录像动作顺序",2=>" · 录像校时复算",_=>" · 录像时间草稿"};
   if(video["restarts"].I()>0)suffix+="·重起试验";
   if(index==2&&(format["formChanges"].I()>0||format["reviewShifts"].I()>0))suffix+="·待核对";
  }else throw new InvalidDataException("这一类诊断只提供建议。");
  var title=next["title"].Str();
  if(title.Length>52)title=title[..(char.IsHighSurrogate(title[51])?51:52)];
  next["title"]=title+suffix;
  return next;
 }
 internal static void WriteAdviceFile(string path,J src){
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,src.ToJsonString(Pretty),new UTF8Encoding(false));
   File.Move(temp,path,false);
  }catch(IOException)when(File.Exists(path)){
   throw new InvalidDataException("该文件已存在，请另取文件名。");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static bool SaveAdviceFile(Window owner,string title,J data){
  var pick=new Microsoft.Win32.SaveFileDialog{Title=title,Filter="JSON 文件 (*.json)|*.json",
   DefaultExt=".json",AddExtension=true,FileName=title+".json",OverwritePrompt=false};
  if(pick.ShowDialog(owner)!=true)return false;
  WriteAdviceFile(pick.FileName,data);return true;
 }
 static async Task<J> AdviceRun(J p,Obj settings,CancellationToken token,Action<J> onProgress)=>
   await OptimizeRequest(new Obj{["cmd"]="rotation-advice",["plan"]=p.Copy(),["settings"]=settings.Copy()},token,onProgress);

 sealed class AdviceDesk {
  internal readonly Window View;
  internal readonly TextBox Goal=Box("怎样提高这套排轴的 DPS？");
  internal readonly DataGrid Rows=Table(("步骤","Step",74),("试算内容","Action",202),("对照条件","Basis",177),
    ("结论","State",88),("依据","Detail",0));
  internal J Result;
  internal Task Last=Task.CompletedTask;
  readonly J source;
  readonly Func<bool> current;
  readonly string[] names;
  readonly TextBlock headline=Para("选择一个常用问题或输入目标，试算使用当前方案的副本。",Blue),
   result=Para(""),detail=Para(""),runStatus=Para("");
  readonly ComboBox tries=Pick(["自动试算次数","快速 · 8 次","详细 · 16 次","扩展 · 32 次","深入 · 64 次","最多 · 96 次"],0,null,125),
   seeds=Pick(["自动样本数","复测 3 组","复测 5 组","单样本"],0,null,118);
  readonly Button go,cancel,save,report,checkReserve,offline;
  readonly StackPanel settings;
  readonly ProgressBar progress=new(){Height=3,Maximum=1,Background=B(Back),Foreground=B(Green),BorderThickness=new Thickness(0)};
  CancellationTokenSource work;
  bool closed;
  internal record Item(int Index,string Step,string Action,string Basis,string State,string Detail,J Value);
  Item Selected=>Rows.SelectedItem as Item;
  internal AdviceDesk(Window owner,J p,string[] labels,Func<bool> fresh,int step=-1){
   source=p;current=fresh;names=labels;
   View=Dialog(owner,"排轴分析",Math.Min(1100,SystemParameters.WorkArea.Width-30),Math.Min(712,SystemParameters.WorkArea.Height-48));
   View.MinWidth=Math.Min(810,View.Width);View.MinHeight=Math.Min(525,View.Height);
   go=Btn("开始分析",()=>Last=Start(),true);
   cancel=Btn("停止",()=>work?.Cancel());cancel.IsEnabled=false;
   report=Btn("保存报告…",()=>Save(false));report.IsEnabled=false;
   save=Btn("另存试排…",()=>Save(true));save.IsEnabled=false;
   offline=Btn("离线复盘…",()=>{
    var snapshot=Result;
    bool Fresh()=>!closed&&work==null&&snapshot?["summary"]?["energy"]!=null&&snapshot==Result&&current();
    var note=SaveReview(View,"充能诊断",Fresh,()=>ReviewPage.Energy(snapshot),()=>ReviewPage.Energy(snapshot,true));
    if(note!=null)runStatus.Text=note;
   },false,"保存可用浏览器查看的 HTML 报告。默认只显示队员编号，可在文件类型中选择保留角色名。");
   offline.Visibility=Visibility.Collapsed;
   checkReserve=Btn("试降充能",()=>{
    if(!current()||work!=null||Result==null)return;
    int extra=ValidationCount();
    if(extra>0){
     Goal.Text=Goal.Text.Trim().TrimEnd('？','?','。','，',',')+"，另验 "+extra+" 组";
     Last=Start();return;
    }
    if(Selected?.Value is not J row||row["kind"].Str()!="energy")return;
    int slot=row["slot"].I();
    Goal.Text=slot+" 号位能少带多少充能？";
    Last=Start();
   },false,"按当前队员整条排轴复测，保持其他词条不变。不会改写装备。");
   checkReserve.Visibility=Visibility.Collapsed;checkReserve.IsEnabled=false;
   Goal.MaxLength=300;
   Goal.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&go.IsEnabled){e.Handled=true;Last=Start();}};
   void Preset(string value){Goal.Text=value;Last=Start();}
   var selectedKey=step>=0?p["steps"].At(step)?["key"].Str():null;
   string damageGoal=selectedKey switch{
    "wait"=>"第 "+(step+1)+" 步等待增减几帧会影响多少 DPS？",
    "attack"=>"第 "+(step+1)+" 步普攻次数对 DPS 有什么影响？",
    _=>"怎样提高这套排轴的 DPS？"
   };
   var title=Docked(T("排轴分析",White,18,true),right:T(p["duration"]+" 秒   /   "+string.Join("  ·  ",labels),Dim));
   settings=Col(Docked(Goal,right:go),
    Wrap(Btn("动作容错",()=>Preset("检查"+(step>=0?"第 "+(step+1)+" 步的":"")+"衔接容错")),
     Btn("逐帧容错",()=>Preset("逐帧容错"+(step>=0?"，第 "+(step+1)+" 步":"")),false,"只动该键和连同后续一起移动分别回放。显示连续通过区间、第一处失败与未测边界。"),
     Btn("DPS 损失",()=>Preset(damageGoal)),
     Btn("充能诊断",()=>Preset(selectedKey=="burst"?"第 "+(step+1)+" 步充能诊断":"谁缺充能，哪些大招没放出来？"),false,
      "核对施放前的读数、接球、冷却与后续动作。默认 3 组种子，选中队员可继续试降充能。"),
     Btn("组合试排",()=>Preset("组合试排，稳定优先，比较 DPS"),false,"从整条排轴选两步等待或普攻，分别试改后再一起复算。默认 3 组种子，按最差组收益排序。"),
     Btn("实战对照",()=>Preset("对比当前敌人的自主行为")),
     Btn("走位规避",()=>Preset("实战侧移躲避，试算回位"),false,"默认用 3 组种子核对同一走位、回位和各方向来袭，检查新增受击、掉招及 DPS。"),
     Btn("多波关卡",()=>Preset("两波木桩，每波 2 万血，间隔 30 帧，通关率")),
     Btn("录像转排轴…",()=>new VideoDesk(View,p,labels,fresh).View.ShowDialog()),tries,seeds));
   var heading=Block(Col(title,settings,Docked(runStatus,right:cancel),progress),PanelBg,9);
   var overview=new ScrollViewer{Content=Col(headline,result),MaxHeight=140,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   View.SizeChanged+=(_,_)=>overview.MaxHeight=Math.Clamp(View.ActualHeight*.25-47,72,165);
   var header=Col(heading,Block(overview,Back,10));
   Rows.SelectionChanged+=(_,_)=>Select();
   var explanation=new ScrollViewer{Content=detail,MaxHeight=104,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   View.Content=Docked(Rows,header,Block(Col(explanation,Docked(Para("选中一行查看原因。所有试算均保留原方案。"),
    right:Row(checkReserve,report,offline,save,Btn("关闭",View.Close)))),PanelBg,9));
   View.Closed+=(_,_)=>{closed=true;work?.Cancel();};
   Goal.TextChanged+=(_,_)=>Invalidate();
   tries.SelectionChanged+=(_,_)=>Invalidate();seeds.SelectionChanged+=(_,_)=>Invalidate();
   runStatus.Text="可指定步骤，如「第 17 步首枪容错」或「前 21 步第一段裁灭后会断」。";
   if(step>=0)Goal.Text=selectedKey=="burst"?"第 "+(step+1)+" 步充能诊断":selectedKey=="wait"?damageGoal:"检查第 "+(step+1)+" 步的衔接容错";
  }
  internal void RunOnOpen(string goal){
   Goal.Text=goal;
   View.Loaded+=Run;
   void Run(object sender,RoutedEventArgs args){
    View.Loaded-=Run;
    Last=Start();
   }
  }
  void Invalidate(){
   if(Result==null)return;
   Result=null;Rows.ItemsSource=null;report.IsEnabled=save.IsEnabled=false;
   checkReserve.Visibility=offline.Visibility=Visibility.Collapsed;
   checkReserve.IsEnabled=offline.IsEnabled=false;
   headline.Text="分析条件已变化，请重新试算。";detail.Text=result.Text="";
  }
  internal async Task Start(){
   if(work!=null||closed)return;
   if(!current()){runStatus.Text="方案已变化，请重新打开分析。";return;}
   if(string.IsNullOrWhiteSpace(Goal.Text)){runStatus.Text="请先输入目标。";return;}
   Invalidate();using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));work=cts;
   settings.IsEnabled=false;cancel.IsEnabled=true;progress.Value=0;runStatus.Text="正在模拟当前排轴…";headline.Text="正在读取动作与命中记录。";
   try{
    var options=new Obj{["goal"]=Goal.Text.Trim()};
    if(tries.SelectedIndex>0)options["budget"]=new[]{8,16,32,64,96}[tries.SelectedIndex-1];
    if(seeds.SelectedIndex>0)options["damageSamples"]=seeds.SelectedIndex switch{1=>3,2=>5,_=>1};
    var data=await AdviceRun(source,options,cts.Token,msg=>{
     if(closed)return;
     progress.Value=Math.Clamp(msg["done"].D()/Math.Max(1,msg["limit"].D()),0,1);
     runStatus.Text=msg["stage"].Str()+"   "+msg["done"]+" / "+msg["limit"];
    });
    cts.Token.ThrowIfCancellationRequested();
    if(!current())throw new InvalidOperationException("方案已经修改，请重新打开分析。");
    Show(data);
   }catch(Exception ex){
    runStatus.Text=cts.IsCancellationRequested?"分析已取消或超时。":ex.Message;headline.Text="未生成报告。";
   }finally{work=null;settings.IsEnabled=true;cancel.IsEnabled=false;Select();}
  }
  internal void Show(J data){
   Result=data;var s=data["summary"];var b=s["baseline"];
   var rows=data["rows"].AsArray();var scan=s["timing"];var comp=s["comparison"];
   var energy=s["energy"];
   var basis=energy?["baseDps"]??comp?["baseDps"]??b?["dps"];
   var label=s["focus"].Str() switch{"timing"=>"动作容错","damage"=>"DPS 损失","energy"=>"充能诊断","encounter"=>"实战对照",_=>"录像核对"};
   runStatus.Text=label+"   ·   参考 DPS "+basis.D().ToString("N2")+"   ·   种子 "+s["seed"]+
    (scan!=null?"   ·   "+scan["inputs"]+" 次输入   ·   "+(scan["pacing"].Str()=="measured"?"04 实测节奏":"原始节奏"):
    energy!=null?"   ·   "+s["samples"]+" 组   ·   "+energy["candidates"]+" 个充能档位"+
     (energy["validation"] is Obj validation?"   ·   另验 "+validation["tested"]+" 组":""):
    comp!=null?"   ·   "+s["samples"]+" 组   ·   "+comp["candidates"]+" 个候选":
    s["focus"].Str()=="encounter"?"   ·   "+s["samples"]+" 组":"");
   headline.Text=s["advice"].Str();
   result.Text=string.Join("  ",s["notes"].AsArray().Select(x=>x.Str()));
   Rows.ItemsSource=rows.Select((r,i)=>{
    string condition=r["kind"].Str() switch{
     "timing"=>(r["mode"].Str()=="tail"?"整段":"单键")+" "+r["shift"].I().ToString("+0;-0;0")+"F   间隔 "+r["actualGap"]+"F",
     "energy"=>r["basis"].Str(),
     "damage"=>"胜出 "+r["wins"].I()+" / "+s["samples"]+" 组",
     "encounter"=>s["encounter"]["name"].Str()+"  "+s["encounter"]["difficulty"].Str(),
     _=>"F"+r["frame"]
    };
    return new Item(i,r["changes"] is Arr pair?string.Join(" + ",pair.Select(x=>x["step"].Str())):r["step"]==null?"—":r["step"].Str()+(r["cycle"].I()>1?" · "+r["cycle"]+"轮":""),
      r["changes"] is Arr patches?string.Join(" + ",patches.Select(c=>(c["key"].Str()=="wait"?"等":"A")+c["from"]+"→"+c["to"])):r["action"].Str(),
      condition,r["status"].Str(),r["detail"].Str(),r);
   }).ToList();
   if(rows.Count>0)Rows.SelectedIndex=0;
   report.IsEnabled=true;progress.Value=1;Select();
  }
  string TimingDetail(J r){
   string text=names[r["slot"].I()-1]+"   原按键 F"+r["frame"]+" → 试按 F"+r["attempt"]+"   "+r["detail"];
   if(r["ok"]!=null)text+="    符合 "+r["ok"]+"   未出手 "+r["lost"]+"   变化 "+r["changed"]+"   命中变化 "+r["hitChanges"]+"   提示 "+r["risks"];
   if(r["trace"] is Obj t){
    string Describe(J a)=>a["action"].Str()+"  F"+a["press"]+" 按下，"+(a["start"]==null?a["state"].Str():"F"+a["start"]+" 出手")+
     (a["lastHit"]==null?"":"，归属命中 F"+a["firstHit"]+(a["firstHit"].I()==a["lastHit"].I()?"":"–"+a["lastHit"]));
    text+="\n"+string.Join("   →   ",new[]{"previous","current","next"}.Where(k=>t[k]!=null).Select(k=>Describe(t[k])));
   }
   return text;
  }
  string DamageDetail(J r){
   string text=(r["changes"] is Arr?r["action"].Str()+"    ":"")+r["detail"].Str();
   if(r["deltas"] is Arr d)text+="    各组 DPS 变化  "+string.Join(" / ",d.Select(x=>x.Str()));
   if(r["interaction"] is Obj effect)
    text+="\n单改收益 "+string.Join(" / ",effect["singleDeltas"].AsArray().Select(x=>x.Str()))+
     " DPS    各组联动差额 "+string.Join(" / ",effect["perSeed"].AsArray().Select(x=>x.Str()))+" DPS";
   if(r["firstChange"] is Obj f){
    text+="    首组最早动作差异在第 "+f["step"]+" 步";
    if(f["before"]!=null&&f["after"]!=null&&f["before"].I()!=f["after"].I())text+="  F"+f["before"]+" → F"+f["after"];
   }
   if(r["sources"]?["top"] is Arr sources&&sources.Count>0){
    string Source(J row){
     int slot=row["slot"].I();
     string label=slot>0&&slot<=names.Length?names[slot-1]:slot+" 号位";
     return label+" · "+row["name"]+"  "+row["deltaDps"].D().ToString("+#,0.##;-#,0.##;0")+
      (row["beforeHits"].D()!=row["afterHits"].D()?"（平均 "+row["beforeHits"]+" → "+row["afterHits"]+" 击）":"");
    }
    text+="\n按来源看平均 DPS 变化　"+string.Join("　",sources.Select(Source));
    if(r["sources"]["otherDps"].D()!=0)text+="　其余合计 "+r["sources"]["otherDps"];
   }
   return text;
  }
  string EnergyDetail(J r){
   var line=r["action"].Str()+"   "+r["explanation"].Str();
   if(r["observed"] is Obj observation){
    line+="\n种子 "+observation["seed"]+"   F"+observation["requested"]+" 请求"+
     (observation["frame"].I()!=observation["requested"].I()?"   F"+observation["frame"]+" 判定":"")+
     (observation["start"]!=null?"   F"+observation["start"]+" 施放":"   未施放");
   }else if(!r["trial"].Yes())line+=r["detail"].Str();
   if(r["pairs"] is Arr pairs){
    static string Deltas(Arr a)=>string.Join(" / ",a.Select(p=>p["deltaDps"].D().ToString("+#,0.##;-#,0.##;0")));
    var verify=Result?["summary"]?["energy"]?["validation"];
    if(verify?["pairs"] is not Arr extra)return line+"\n各组 DPS 变化　"+Deltas(pairs);
    line+="\n选档 "+pairs.Count+" 组 DPS 变化　"+Deltas(pairs);
    var changes=verify["changes"] as Arr;
    if(r["joint"].Yes()||r["preferred"].Yes()&&changes is {Count:1}&&changes[0]["slot"].I()==r["slot"].I()){
     line+="\n另验 "+extra.Count+" 组 DPS 变化　"+Deltas(extra);
     var issue=extra.FirstOrDefault(p=>!p["safe"].Yes())??extra.FirstOrDefault(p=>p["deltaDps"].D()<0);
     if(issue!=null)line+="\n请先看种子 "+issue["seed"]+
      (issue["first"] is J first?" 第 "+first["step"]+" 步":"")+"。逐组明细见离线复盘。";
    }else if(r["preferred"].Yes()&&changes is {Count:>1})line+="\n另验使用多人同时下调的结果，请选中合测行。";
    return line;
   }
   if(r["samples"] is not Arr probes)return line;
   string Outcome(J x)=>x["status"].Str()+(x["start"]!=null?" F"+x["start"]:"");
   if(probes.Select(Outcome).Distinct().Count()>1)
    line+="\n"+string.Join("　",probes.Select(x=>"种子 "+x["seed"]+" · "+Outcome(x)));
   return line;
  }
  int ValidationCount(){
   int available=Result?["summary"]?["energy"]?["verificationLimit"]?.I()??0;
   int count=Math.Min(available,8);
   return count>0&&Goal.Text.Trim().Length+("，另验 "+count+" 组").Length<=Goal.MaxLength?count:0;
  }
  void Select(){
   var r=Selected?.Value;
   bool canTest=work==null&&Result?["summary"]?["energy"] is Obj e&&!e["lower"].Yes()&&r?["kind"].Str()=="energy"&&
    !r["trial"].Yes()&&r["observed"]?["start"]!=null&&current();
   int extra=work==null&&current()?ValidationCount():0;
   checkReserve.IsEnabled=canTest||extra>0;
   checkReserve.Visibility=checkReserve.IsEnabled?Visibility.Visible:Visibility.Collapsed;
   if(extra>0)checkReserve.Content="另验 "+extra+" 组";
   checkReserve.ToolTip=extra>0?"按相同条件选档，再用新种子核对固定的降档值。原轴与试算逐组比较，不改装备。":
    "按当前队员整条排轴复测，保持其他词条不变。不会改写装备。";
   if(canTest)checkReserve.Content="试降"+names[r["slot"].I()-1]+"充能";
   bool energy=Result?["summary"]?["energy"]!=null;
   offline.Visibility=energy?Visibility.Visible:Visibility.Collapsed;
   offline.IsEnabled=energy&&work==null&&current();
   save.Visibility=energy?Visibility.Collapsed:Visibility.Visible;
   save.IsEnabled=work==null&&Result!=null&&r?["eligible"].Yes()==true&&current();
   detail.Text=r==null?"":r["kind"].Str() switch{
    "timing"=>TimingDetail(r),
    "damage"=>DamageDetail(r),
    "energy"=>EnergyDetail(r),
    "encounter"=>r["detail"].Str()+(r["firstContact"] is Obj h?"    首次接触  F"+h["frame"]+"  "+h["name"]:"")+
     "    角色倒下 "+r["deaths"]+" 次"+(r["mechanism"] is Obj start?"    F"+start["frame"]+"  "+start["event"]:"")+
     (r["response"] is Obj response?"    F"+response["frame"]+"  "+response["event"]:"")+
     (r["survival"]?["text"].Str() is {Length:>0} survival?"\n"+survival:""),
    _=>r["detail"].Str()
   };
  }
  async void Save(bool copy){
   if(Result==null||!current()||work!=null)return;
   try{
    var snapshot=Result;
    var selection=Selected;
    var output=copy?AdviceCopy(source,Result["summary"],Result["rows"].AsArray(),Selected?.Index??-1):Result;
    if(copy)await Bridge("check",output);
    if(!closed&&current()&&snapshot==Result&&selection==Selected&&work==null&&
     SaveAdviceFile(View,copy?"排轴试排副本":"排轴分析报告",output))runStatus.Text="已另存，原方案保留。";
   }catch(Exception e){runStatus.Text=e.Message;}
  }
 }
}
