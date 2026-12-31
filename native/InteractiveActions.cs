namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  string MemberId(int i)=>Team?.At(i)?["id"].Str()??"";
  internal string Card(int i)=>w.people?.GetValueOrDefault(MemberId(i))?["name"].Str()??Team?.At(i)?["avatar"]?["name"].Str()??("队员 "+(i+1));
  internal string Paint(int i)=>w.people?.ContainsKey(MemberId(i))==true?w.ColorOf(MemberId(i)):Green;
  List<ActionArgument> Args(int i,string k){
   string name=MemberId(i);var t=Team.At(i);
   if(k is "wait" or "returnpos" or "swap"||name=="")return [];
   return t["avatar"]?["moves"]!=null?ActionArguments.Read(t["avatar"],k):
      ActionArguments.Native(w.people.GetValueOrDefault(name),name,k,t["cons"].I());
  }
  void ResetPreview(){
   KeyName="";arguments="";repeats=1;Walk=Aiming=null;Slot=0;if(IsOwner)desk.Preview=null;
   if(map!=null)map.Cancel();
  }
  internal void CancelPreview(){
   ResetPreview();Refresh(true);desk.Message("已取消预览，未推进模拟。");map.Focus();
  }
  internal void DrawWalk(Vector d){
   int steps=Math.Clamp((int)Math.Round(d.Length*60/WalkSpeed),1,Math.Max(1,Remaining));
   Walk=Move(Next,d,steps,WalkSpeed);Pending();
  }
  internal void SetDirection(double angle){
   Slot=0;Aiming=Aim(Next,"manual",angle);Pending();
  }
  internal void SelectTarget(int slot){
   if(!Editable||slot>0&&Defeated(slot))return;
   Slot=slot;
   Aiming=Aim(Next,slot>0?"target":"auto",slot:slot);
   if(desk.Recording){PutAim(Aiming);Aiming=null;Slot=0;}
   else Pending();
  }
  void Pending(){
   desk.Preview=null;Refresh(true);map.Focus();
  }
  internal void SelectAction(string k){
   if(!Editable||desk.HistoryView||desk.Recording||desk.Engine.End)return;
   if((desk.Allowed&1)==0){desk.Message("动作轨已锁定 · 可重录"+desk.OpenLanes);return;}
   if(KeyName!=k){arguments="";repeats=k switch{"returnpos"=>60,"wait"=>30,_=>1};}
   KeyName=k;Pending();
  }
  internal Obj Delta(){
   var d=new Obj();
   if(KeyName!=""){
    string args=arguments.Replace(" ","").Replace('，',',');
    if(args!=""&&!Regex.IsMatch(args,@"\A[a-zA-Z_][a-zA-Z_0-9]*=-?\d+(?:,[a-zA-Z_][a-zA-Z_0-9]*=-?\d+)*\z"))
     throw new ArgumentException("请按 hold=1 或 beams=1 的格式填写动作参数。");
    if(ActionArguments.Problem(args,Args(Member,KeyName)) is string error)throw new ArgumentException(error);
    d["steps"]=new Arr(Step(Member,KeyName,Next,repeats,args));
   }
   if(Aiming!=null){Aiming["at"]=Next;d["aims"]=new Arr(Aiming.Copy());}
   if(Walk!=null){
    Walk["at"]=Next;
    if(Walk["mode"].Str()=="dash"&&KeyName!="dash")throw new ArgumentException("冲刺路径需同时选择冲刺动作。");
    d["moves"]=new Arr(Walk.Copy());
   }
   return d;
  }
  internal void PreviewNow()=>Run(()=>desk.PreviewAction(Delta()));
  internal async Task ConfirmAction(){
   bool cast=KeyName!="";
   if(!cast&&Aiming==null&&Walk==null)return;
   int frames=cast?Math.Min(1800,Remaining):Math.Max(1,Walk?["duration"].I()??(Aiming?["duration"].I()??0)+1);
   if(Walk?["duration"].I()>Remaining&&desk.CutUntil==0)throw new ArgumentException("行走将超过末帧，最多可行走 "+Remaining+" 帧。");
   var data=Delta();
   if(KeyName=="attack")SendingNormal(data["steps"][0]);
   await desk.Send(data,frames,cast?"cast":"",cast);
   if(desk.Failure==""){ResetPreview();Refresh(true);map.Focus();}
  }
  internal void ConfirmNow()=>Run(ConfirmAction);
  void BuildChoices(){
   if(desk.Plan==null)return;
   body.Children.Clear();
   BuildParty();
   var actions=Wrap();
   for(int i=0;i<InputTape.Keys.Length;i++){
    string k=InputTape.Keys[i],name=Titles[i];
    if(k is "attack" or "skill" or "burst")continue;
    var card=w.people.GetValueOrDefault(MemberId(Member));
    var actual=card?["actions"]?[k].Str()??"";
    string key=w.db["actions"]?[k]?[0].Str()??"";
    var b=Tool(k is "swap" or "wait" or "returnpos"?name:key,()=>SelectAction(k),name+(actual==""?"":"   "+actual));
    Current(b,k==KeyName);actions.Children.Add(b);
   }
   Add(body,actions);
   if(KeyName!=""){
    bool timed=KeyName is "wait" or "returnpos";
    var title=w.people.GetValueOrDefault(MemberId(Member))?["actions"]?[KeyName].Str();
    Add(body,Words(string.IsNullOrEmpty(title)?InputTape.Title(KeyName):title,Paint(Member)));
    if(KeyName!="swap")Add(body,Labelled(timed?"持续帧":"次数",NumberOf(repeats,1,timed?Last:50,n=>repeats=(int)n),68));
    if(!timed&&KeyName!="swap"){
     var box=Box(arguments,changed:t=>{arguments=t;desk.Preview=null;map.InvalidateVisual();});
     box.ToolTip="与添加动作共用参数，空白使用角色默认值";
     Add(body,Labelled("参数",box,68));
     var args=Args(Member,KeyName);
     var hints=Wrap();
     foreach(var a in args){
      var b=Tool(a.Sample,()=>box.Text=ActionArguments.Insert(box.Text,a,a.Example,args),a.Help);
      b.FontSize=11;hints.Children.Add(b);
     }
     if(args.Count>0){
      var options=new Expander{Header="参数提示  ·  "+args.Count,Content=hints,IsExpanded=args.Count<=4,Margin=M(6,3)};
      Add(body,options);
     }
    }
   }
   Add(body,Section("走位与朝向"),Wrap(Tool("行走",()=>DrawWalk(new(0,2.5))),Tool("定向",()=>SetDirection(0)),Tool("自动",()=>SelectTarget(0))));
   if(Walk!=null){
    double a=TapeCanvas.Angle(new(Walk["x"].D(),Walk["y"].D()));
    Add(body,Labelled("走向 °",NumberOf(a,-360,360,n=>{var v=TapeCanvas.Dir(n);Walk["x"]=v.X;Walk["y"]=v.Y;map.InvalidateVisual();},false),73),
      Labelled("行走帧",NumberOf(Walk["duration"].I(),1,Last,n=>{Walk["duration"]=(int)n;map.InvalidateVisual();}),73),
      Labelled("米 / 秒",NumberOf(Walk["speed"].D(),.01,30,n=>{Walk["speed"]=n;map.InvalidateVisual();},false),73),
      Check("配合冲刺",Walk["mode"].Str()=="dash",v=>{Walk["mode"]=v?"dash":"walk";Walk["speed"]=v?10:WalkSpeed;if(v)SelectAction("dash");else Pending();}));
   }
   if(Aiming!=null)Add(body,AimControls(Aiming));
   else if(Walk==null)Add(body,Words("在画布单击定向，拖线行走，右键选目标。"));
  }
  StackPanel AimControls(J g){
   var list=Col();
   void Draw(){
    list.Children.Clear();string mode=g["kind"].Str();
    var pool=Targets().ToArray();
    var options=Enumerable.Range(0,Modes.Length).Where(i=>pool.Length>0||Modes[i]==mode||Modes[i] is "auto" or "manual").ToArray();
    Add(list,Labelled("取向",Pick(options.Select(i=>AimTitles[i]),Math.Max(0,Array.FindIndex(options,i=>Modes[i]==mode)),index=>{
     int i=options[index];
     g["kind"]=Modes[i];if(Modes[i]=="target"){g["angle"]=0;g["turn"]=0;g["duration"]=0;}
     if(Modes[i] is "target" or "relative"){
      if(pool.Length>0&&!pool.Any(t=>t.slot==g["target"].I())){
       g["target"]=pool[0].slot;
       g["instance"]=0;
      }
      Slot=g["target"].I();
     }else Slot=0;
     Draw();map.InvalidateVisual();
    }),58));
    if(mode is "target" or "relative"){
     if(pool.Length==0)Add(list,Words("暂无可锁定的目标。可使用手动定向。",Gold));
     else Add(list,Labelled("目标",Pick(pool.Select(t=>TargetName(t.slot,t.body)),Array.FindIndex(pool,v=>v.slot==g["target"].I()),i=>{
      var t=pool[i];g["target"]=Slot=t.slot;g["instance"]=0;Draw();map.InvalidateVisual();
     }),58),
      Labelled("失效",Pick(LossTitles,Math.Max(0,Array.IndexOf(OnLoss,g["loss"].Str())),i=>g["loss"]=OnLoss[i]),58));
     var b=pool.FirstOrDefault(t=>t.slot==g["target"].I()).body;
     int key=Instance(b);
     if(key!=0)Add(list,Check("仅锁定当前实例  #"+key,g["instance"].I()>0,v=>g["instance"]=v?key:0));
    }
    if(mode is "manual" or "relative"){
     Add(list,Labelled("方向 °",NumberOf(g["angle"].D(),-360000,360000,n=>{g["angle"]=n;map.InvalidateVisual();},false),73),
      Labelled("转角 °",NumberOf(g["turn"].D(),-36000,36000,n=>g["turn"]=n,false),73),
      Labelled("用时帧",NumberOf(g["duration"].I(),0,Last,n=>g["duration"]=(int)n),73));
    }
    if(mode is "manual" or "relative" or "target"){
     var speed=Labelled("上限 °/帧",NumberOf(g["limit"].D(),0,3600,n=>g["limit"]=n,false),73);
     speed.ToolTip="每帧最多转过的角度，同帧多条定向共用。0 表示不限速。\n例如上限为 3°/帧，转过 90° 至少需要 30 帧（0.5 秒）。\n用时结束后仍会继续追向目标，直到转到或收到新的定向。";
     Add(list,speed,Words("0 不限速。同一帧内累计转角。"));
    }
   }
   Draw();return list;
  }
  internal static int Instance(J b)=>b?["instance"].I(int.TryParse(b?["id"].Str()?.TrimStart('t'),out var i)?i:0)??0;
  J checkedTeam;string sightWarning="";
  void SightReadout(StackPanel info,J sight){
   if(checkedTeam!=Team){
    checkedTeam=Team;sightWarning="";
    foreach(var actor in Team.AsArray()){
     if(actor?["avatar"] is not J avatar)continue;
     var who=avatar["effectIdentity"].Str();
     var key=who=="nahida"&&sight["mark"].Str()!=""?"skill":who=="chasca"&&sight["volley"].Yes()?"aim":null;
     if(key!=null&&avatar["moves"]?[key]?["graph"]?.ToJsonString().Contains("\"scan\"")!=true){
      sightWarning+="「"+avatar["name"].Str()+"」的旧副本缺少取景节点。请在角色工坊重新创建副本，或为原图接线。";
     }
    }
   }
   Add(info,Words(sightWarning==""?"取景与击发 · 实验参数待校准":sightWarning,Gold));
  }
  TextBlock timeReadout;
  void RefreshClock(InteractiveEngine e){
   if(timeReadout!=null&&e?.Head?["row"] is J row)
    timeReadout.Text=$"F{e.Frame}    {e.Frame/60d:0.0000} 秒\n累计伤害  {row[5].D():N1}";
  }
  void RefreshReadout(){
   var e=desk.Engine;
   if(e?.Head?["row"] is not J row)return;
   if(ActualWidth<2)return;
   timeReadout=Words("",White);
   RefreshClock(e);
   var info=Col(Section("当前帧"),timeReadout);
   if(row[6] is Arr party){
     var down=Enumerable.Range(0,party.Count).Where(i=>party[i].At(15)?["无法战斗"].I()==1).ToList();
     if(down.Count>0)Add(info,Words(string.Join("、",down.Select(i=>Card(i)))+" · 无法战斗"+(down.Count==party.Count?"，无人可上场":down.Contains(row[0].I())?"，请切换队员":""),Gold));
   }
   if(desk.Plan["interactive"]?["sweep"]?["mode"].Str() is "sample" or "swept")Add(info,Words("实验扫动 · 取样参数待实测",Gold));
   if(desk.Plan["interactive"]?["sight"] is J sight)SightReadout(info,sight);
   if(row.At(7).At(0).At(18) is Obj scene&&scene["scene"]!=null){
    bool manual=desk.Plan["enemyBlueprint"]?["rehearsal"]?["manual"].Yes()??false;
    Add(info,Section(manual?"人工指定 · 演练":"按实际命中"),Words($"{scene["state"]}   第 {scene["wave"]} 轮",Green));
    if(scene["clocks"] is Obj clocks&&clocks.Count>0)Add(info,Words(string.Join("   ",clocks.Where(c=>c.Value.I()>0).OrderBy(c=>c.Value.I()).Take(3).Select(c=>c.Key+" "+c.Value+" 帧"))));
    if(scene["links"] is Obj links)foreach(var (_,link) in links)if(link["open"].Yes())Add(info,Words("开放 · "+link["name"],Gold));
   }
   AddNormalReadout(info);
   var targets=Targets(includeDefeated:true).ToArray();
   int alive=targets.Count(t=>!Defeated(t.slot));
   Add(info,Section(alive==0?"目标  ·  暂无可锁定目标":alive==targets.Length?"目标  ·  点选锁定":$"目标  ·  可锁定 {alive} / {targets.Length}"));
   foreach(var (slot,b) in targets){
    if(Defeated(slot)){
     Add(info,Words(TargetName(slot,b)+"   ·   已击破",Dim));
     continue;
    }
    var position=TapeCanvas.Pos(TapeCanvas.Body(b));int number=slot;
    var pick=Tool($"{TargetName(slot,b)}   距前台 {(position-map.Player).Length:0.0} m",()=>SelectTarget(number),$"实例 {Instance(b)}  ·  X {position.X:0.##}   Y {position.Y:0.##}");
    pick.IsEnabled=Editable;pick.HorizontalContentAlignment=HorizontalAlignment.Left;
    Current(pick,ShownTarget==slot||ShownTarget==0&&TapeCanvas.Body(b)["primary"].Yes());
    Add(info,pick);
    var target=EnemyAt(slot);
    if(EncounterReadout.Special(target)){
     pick.ToolTip=pick.ToolTip+"\n"+EncounterReadout.Details(target,false);
     if(EncounterReadout.Anchor(target)){
      var s=target[18];
      Add(info,Words($"{target[4]}   生命 {F(target[2].D())}",Blue));
      if(s["shieldMax"].D()>0)Add(info,Words($"蓝盾 {F(s["shield"].D())}   待反噬 {F(target[8].D())}",Gold));
      if(s["stunned"].I()>0)Add(info,Words($"雷击麻痹剩余 {s["stunned"]} 帧",Gold));
      else if(s["stun"].D()>0)Add(info,Words($"麻痹积累 {s["stun"].D():0.##} / {s["stunMax"]}"));
     }else if(slot==1)Add(info,Words($"{target[4]}   本体 {F(target[2].D())}   撞击 {F(target[18]["feedback"].D())}",Blue));
    }else if(target.At(18) is Obj meta){
     string ceiling=meta["height"].D()>0?"   触达 ≥ "+meta["height"].D().ToString("0.##")+" m":"";
     pick.ToolTip=pick.ToolTip+$"\n第 {meta["generation"]} 次登场{ceiling}\n生命值 {EnemyAt(slot)[2].D():N1} / {EnemyAt(slot)[12].D():N1}";
     if(ShownTarget==slot)Add(info,Words($"实例 #{Instance(b)}   第 {meta["generation"]} 次{ceiling}"));
    }
    if(FieldIntent.Read(TapeCanvas.Body(b)) is {} intent){
     Add(info,Words(intent.Label(e.Frame),intent.Tint));
     if(intent.Reason!="")Add(info,Words(intent.Reason));
    }
    string status=TargetState(slot);
    if(status!="")Add(info,Words(status,Green));
   }
   if(desk.Plan["enemyBehavior"]?["mode"].Str() is "fixed" or "auto"||e.EnemyActions.Count>0){
    var next=Tool("下次敌方行动",()=>Run(()=>desk.Play(Math.Max(Remaining,1),"enemy")),"前进至敌人起手、锁定、判定或收招的帧");
    next.IsEnabled=IsOwner&&!e.End&&!desk.Recording&&Remaining>0;
    Add(info,Section("敌人行动"),next);
    if(e.EnemyDecisions.LastOrDefault() is {} decision)
      Add(info,Tool($"选招 F{decision["frame"].I()}　"+EnemyChoice.Title(decision),()=>EnemyChoice.Detail(w,decision,Card).ShowDialog(),EnemyChoice.Short(decision,Card)));
    foreach(var a in e.EnemyActions.TakeLast(3).Reverse()){
     Add(info,Link(a["frame"].I(),$"#{a["slot"]}  {a["name"]} · {a["state"]}"+(a["focus"].Str()!=""?" · 瞄准 "+a["focus"]:""),FieldIntent.Color(a["state"].Str())));
     if(a["state"].Str()=="生命流失")Add(info,Words("流失者　"+Card(a["actor"].I())));
     string rxText=EnemyActions.ContactLabel(a);
     if(rxText!="")Add(info,Words(rxText,Gold));
     if(a["absorbed"].D()>0||a["lost"].D()>0)Add(info,Words($"护盾吸收 {a["absorbed"].D():N0}   生命损失 {a["lost"].D():N0}"));
    }
   }
   Add(info,Section("最近判定"));
   foreach(var a in e.Shots.TakeLast(2).Reverse()){
    bool hostile=a["hostile"].Yes();
    Add(info,Link(a["f"].I(),(hostile?"敌方 · ":"")+a["name"].Str(),hostile?"#FF9966":Blue));
    string checks=string.Join("   ",(a["selection"]?["checks"] as Arr??a["checks"] as Arr??new Arr()).Where(n=>n["kind"].Str()=="enemy").Select(n=>$"#{n["key"]} {TapeCanvas.Why(n["state"].Str())}"));
    if(checks!="")Add(info,Words(checks));
   }
   if(e.Shots.Count==0)Add(info,Words("尚无攻击判定"));
   if(e.Head["inputCounts"] is J stats){
    Add(info,Section("本次录制 · 输入"),Words($"已执行 {stats["executed"]}   未执行 {stats["rejected"]}   过期 {stats["expired"]}   无需重复 {stats["noop"]}"));
    if(stats["later"].I()>0)Add(info,Words("时限外预约 "+stats["later"]+" 条"));
    if(stats["waiting"].I()+stats["unstarted"].I()>0)Add(info,Words($"仍在等待 {stats["waiting"]}   尚未开始 {stats["unstarted"]}\n末帧只结算已有动作。可延长模拟时长。",Gold));
   }
   if(e.Answers.Count>0){
    Add(info,Section("最近输入回执"));
    foreach(var ans in e.Answers.TakeLast(3).Reverse()){
     string label=ReceiptLabel(ans["status"].Str());
     Add(info,Link(ans["frame"].I(),label+" · "+InputTape.Title(ans["key"].Str()),White));
     if(ans["reason"].Str()!="")Add(info,Words(ans["reason"].Str(),Gold));
    }
   }
   Add(info,Section("逐击记录"));
   foreach(var h in e.Hits.TakeLast(6).Reverse()){
    var line=Link(h[0].I(),ContactLine(h),h.At(8)?["kind"].Str() switch{"duck" or "shield"=>Blue,"feedback"=>Gold,_=>Green});
    var dealer=h[1].I(-1);string who=dealer>=0&&dealer<Team.AsArray().Count?Card(dealer)+" · ":"";
    line.ToolTip=$"{who}{h[2]}　计入总伤 {F(h[6].D(),1)}";Add(info,line);
   }
   if(e.Markers.Count>0){
    Add(info,Section("事件与受阻原因"));
    foreach(var m in e.Markers.TakeLast(6).Reverse())Add(info,Link(m["frame"].I(),(m["instance"].I()>0?"#"+m["instance"]+"  ":m["slot"].I()>0?"目标 "+m["slot"]+"  ":"")+m["text"],m["kind"].Str() is "blocked" or "interrupted" or "pause" or "interval" or "duplicate" or "refused" or "height"?Gold:Dim));
   }
   double offset=(details.Child as ScrollViewer)?.VerticalOffset??0;
   var view=Scroll(info);details.Child=view;view.ScrollToVerticalOffset(offset);
  }
  Button Link(int f,string text,string color){
   var b=Tool($"F{f}   {text}",()=>Go(f),$"{text}\n定位至 F{f}");b.Foreground=B(color);b.Background=Brushes.Transparent;
   b.HorizontalContentAlignment=HorizontalAlignment.Left;b.FontSize=11;b.Padding=M(5,2);b.MinHeight=21;
   return b;
  }
 }
}
