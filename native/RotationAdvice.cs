namespace Rotation;

partial class MainWin {
 void OpenRotationAdvice(bool video,int step=-1){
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
  else new AdviceDesk(this,original,names,Fresh,step).View.ShowDialog();
 }
 // This same transformation is used by the desktop save dialog and the MCP
 // preview command. It never edits the input or applies an unverified patch.
 internal static J AdviceCopy(J original,J summary,Arr rows,int index){
  var next=original.Copy();string suffix;
  if(summary["focus"].Str()=="damage"){
   var item=rows.At(index);
   if(item?["eligible"].Yes()!=true||item["change"] is not Obj change)throw new InvalidDataException("请选择复算有收益、没有已知冲突的候选。");
   var row=next["steps"].At(change["step"].I()-1);
   if(row==null||row["who"].I()+1!=change["slot"].I()||row["times"].I()!=change["from"].I()||
    row["key"].Str()!=change["key"].Str()||row["key"].Str() is not ("attack" or "wait"))
    throw new InvalidDataException("排轴已变化，请重新对照。");
   row["times"]=change["to"].I();suffix=" · 试排";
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
   var movement=next["interactive"];
   if(movement["moves"]==null)movement["moves"]=new Arr();
   var moves=movement["moves"].AsArray();
   foreach(var move in trialMoves){
    if(move["kind"].Str()!="move"||move["mode"].Str()!="walk"||move["duration"].I()<1||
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
   if(index is not (0 or 1 or 2))throw new InvalidDataException("录像草稿的 0 表示按时间，1 表示按动作顺序，2 表示校时复算，3 表示复验通过的命中试验，4 表示连续长按试验。");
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
  readonly ComboBox tries=Pick(["快速 · 8 次","详细 · 16 次","扩展 · 32 次"],0,null,125),
   seeds=Pick(["自动样本数","复测 3 组","复测 5 组","单样本"],0,null,118);
  readonly Button go,cancel,save,report;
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
     Btn("DPS 损失",()=>Preset(damageGoal)),
     Btn("实战对照",()=>Preset("对比当前敌人的自主行为")),
     Btn("走位规避",()=>Preset("实战侧移躲避，试算回位"),false,"交互排轴可按相同来袭比较步行躲避与回位，检查掉招和 DPS。"),
     Btn("多波关卡",()=>Preset("两波木桩，每波 2 万血，间隔 30 帧，通关率")),
     Btn("录像转排轴…",()=>new VideoDesk(View,p,labels,fresh).View.ShowDialog()),tries,seeds));
   var heading=Block(Col(title,settings,Docked(runStatus,right:cancel),progress),PanelBg,9);
   var header=Col(heading,Block(Col(headline,result),Back,10));
   Rows.SelectionChanged+=(_,_)=>Select();
   var explanation=new ScrollViewer{Content=detail,MaxHeight=104,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   View.Content=Docked(Rows,header,Block(Col(explanation,Docked(Para("选中一行查看原因。所有试算均保留原方案。"),
    right:Row(report,save,Btn("关闭",View.Close)))),PanelBg,9));
   View.Closed+=(_,_)=>{closed=true;work?.Cancel();};
   Goal.TextChanged+=(_,_)=>Invalidate();
   tries.SelectionChanged+=(_,_)=>Invalidate();seeds.SelectionChanged+=(_,_)=>Invalidate();
   runStatus.Text="可指定步骤，如「第 17 步首枪容错」或「前 21 步第一段裁灭后会断」。";
   if(step>=0)Goal.Text=selectedKey=="wait"?damageGoal:"检查第 "+(step+1)+" 步的衔接容错";
  }
  void Invalidate(){
   if(Result==null)return;
   Result=null;Rows.ItemsSource=null;report.IsEnabled=save.IsEnabled=false;
   headline.Text="分析条件已变化，请重新试算。";detail.Text=result.Text="";
  }
  internal async Task Start(){
   if(work!=null||closed)return;
   if(!current()){runStatus.Text="方案已变化，请重新打开分析。";return;}
   if(string.IsNullOrWhiteSpace(Goal.Text)){runStatus.Text="请先输入目标。";return;}
   Invalidate();using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));work=cts;
   settings.IsEnabled=false;cancel.IsEnabled=true;progress.Value=0;runStatus.Text="正在模拟当前排轴…";headline.Text="正在读取动作与命中记录。";
   try{
    var options=new Obj{["goal"]=Goal.Text.Trim(),["budget"]=new[]{8,16,32}[tries.SelectedIndex]};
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
   var basis=comp!=null?comp["baseDps"]:b?["dps"];
   var label=s["focus"].Str() switch{"timing"=>"动作容错","damage"=>"DPS 损失","encounter"=>"实战对照",_=>"录像核对"};
   runStatus.Text=label+"   ·   参考 DPS "+basis.D().ToString("N2")+"   ·   种子 "+s["seed"]+
    (scan!=null?"   ·   "+scan["inputs"]+" 次输入   ·   "+(scan["pacing"].Str()=="measured"?"04 实测节奏":"原始节奏"):
    comp!=null?"   ·   "+s["samples"]+" 组   ·   "+comp["candidates"]+" 个候选":
    s["focus"].Str()=="encounter"?"   ·   "+s["samples"]+" 组":"");
   headline.Text=s["advice"].Str();
   result.Text=string.Join("  ",s["notes"].AsArray().Select(x=>x.Str()));
   Rows.ItemsSource=rows.Select((r,i)=>{
    string condition=r["kind"].Str() switch{
     "timing"=>(r["mode"].Str()=="tail"?"整段":"单键")+" "+r["shift"].I().ToString("+0;-0;0")+"F   间隔 "+r["gap"]+"F",
     "damage"=>"胜出 "+r["wins"].I()+" / "+s["samples"]+" 组",
     "encounter"=>s["encounter"]["name"].Str()+"  "+s["encounter"]["difficulty"].Str(),
     _=>"F"+r["frame"]
    };
    return new Item(i,r["step"]==null?"—":r["step"].Str()+(r["cycle"].I()>1?" · "+r["cycle"]+"轮":""),
      r["action"].Str(),condition,r["status"].Str(),r["detail"].Str(),r);
   }).ToList();
   if(rows.Count>0)Rows.SelectedIndex=0;
   report.IsEnabled=true;progress.Value=1;Select();
  }
  string DamageDetail(J r){
   string text=r["detail"].Str();
   if(r["deltas"] is Arr d)text+="    各组 DPS 变化  "+string.Join(" / ",d.Select(x=>x.Str()));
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
  void Select(){
   var r=Selected?.Value;
   save.IsEnabled=work==null&&Result!=null&&r?["eligible"].Yes()==true&&current();
   detail.Text=r==null?"":r["kind"].Str() switch{
    "timing"=>"F"+r["frame"]+"  ·  "+names[r["slot"].I()-1]+"  ·  "+(r["ok"]!=null?"符合 "+r["ok"]+"   未出手 "+r["lost"]+
     "   变化 "+r["changed"]+"   命中变化 "+r["hitChanges"]+"   提示 "+r["risks"]+"    ":"")+r["detail"],
    "damage"=>DamageDetail(r),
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
