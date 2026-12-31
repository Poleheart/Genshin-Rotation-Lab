namespace Rotation;

partial class MainWin {
 // Frame numbers and contacts come from the executing actor. A receipt by
 // itself cannot tell us the combo step, whether a swing hit, or why it ended.
 internal readonly record struct NormalSwing(int Frame,int Index,int Max,int Hits,int Targets,int HitFrame,int MissFrame,
    string End,int EndFrame,string ResetBy,int ResetFrame,int FirstHitFrame,int HitsAtEnd,bool NoTarget=false){
  internal static NormalSwing? Read(J s)=>s?["frame"]==null?null:new NormalSwing(
    s["frame"].I(),s["index"].I(),s["max"].I(),s["hits"].I(),s["targets"].I(),
    s["hitFrame"].I(-1),s["missFrame"].I(-1),s["end"].Str(),s["endFrame"].I(-1),
    s["resetBy"].Str(),s["resetFrame"].I(-1),s["firstHitFrame"].I(-1),
    s["hitsAtEnd"].I(s["firstHitFrame"]!=null&&s["end"]!=null?0:-1),s["noTarget"].Yes());
  internal int Latest=>Math.Max(Math.Max(Frame,Math.Max(HitFrame,MissFrame)),Math.Max(EndFrame,ResetFrame));
  internal bool Interrupted=>End!=""&&End!="complete"&&End!="attack";
  // End and impact may share a frame. Prefer the counter captured when the
  // action ended. Older replies only have the first or most recent hit frame.
  internal int LateHits=>EndFrame<0||Hits==0?0:HitsAtEnd>=0?Math.Max(0,Hits-HitsAtEnd):
    FirstHitFrame>EndFrame||HitFrame>EndFrame&&FirstHitFrame<0?Hits:HitFrame>EndFrame?1:0;
  internal bool Connected=>Hits>LateHits;
  internal string Stamp=>Index>0?$"A{Index}":"A";
  internal string Verdict=>Interrupted?(End=="fallen"?"中断":Connected?"收招":Hits>0?"断后命中":"打断"):
     Hits>0?"命中":MissFrame>=0?(NoTarget?"无目标":"落空"):End==""?"出手":"已出手";
  // One short cue beside the actor. A projectile may arrive after its owner's
  // animation ended, so keep the interruption attached to the hit.
  internal string Cue=>ResetFrame>Math.Max(EndFrame,Math.Max(HitFrame,MissFrame))?"连段重置":
    Interrupted?(End=="fallen"?Finish:!Connected&&Hits>0?"打断后命中":Connected?"命中后收招":Finish):
    Hits>0?"命中":MissFrame>=0?(NoTarget?"无目标":"落空"):End=="complete"?"已收招":"出手";
  internal string Step=>Index>0?$"第 {Index} 段":"普攻";
  internal string Contact=>Hits>0?(LateHits==Hits?"后续":"")+$"命中 {Hits} 次"+(Targets>1?$" · {Targets} 个目标":""):
    MissFrame>=0?(NoTarget?"落空 · 暂无目标":"落空"):"暂无命中";
  internal string BriefContact=>Hits>0?(LateHits==Hits?"后续":"")+"命中×"+Hits:Contact;
  internal string Finish=>End switch{
   ""=>"", "complete"=>"已收招","attack"=>"接续普攻","fallen"=>"倒下中断",
   _=>Cause(End)+(Connected?"收招":"打断")
  };
  static string Cause(string key)=>key switch{
   "dash"=>"冲刺","jump"=>"跳跃","walk"=>"行走","swap"=>"切人","skill"=>"战技","burst"=>"爆发",
   "charge"=>"重击","aim"=>"瞄准","plunge"=>"下落攻击","timeout"=>"超时","stance"=>"形态切换","recording"=>"录像假设","fallen"=>"倒下",_=>"其他动作"
  };
  internal string Chain(int next){
   if(ResetFrame>=0)return ResetBy=="timeout"?"超时重置":ResetBy==End||ResetBy==""?"连段重置":Cause(ResetBy)+"重置";
   if(next==1&&Max>1&&Index==Max&&(End=="complete"||End=="attack"||Interrupted&&Connected&&End!="fallen"))return "本轮完成";
   if(End==""||End=="attack"||End=="fallen"||End=="complete")return "";
   if(next>1)return "连段保留";
   return "";
  }
  internal string Result(int next)=>Combine(Finish,Chain(next));
  internal string Timing(int next){
   if(EndFrame>=0&&ResetFrame>EndFrame)return $"F{EndFrame}  {Finish} · F{ResetFrame} {Chain(next)}";
   string finish=Result(next);
   return EndFrame>=0?"F"+EndFrame+"  "+finish:finish;
  }
  internal string Trace(int next){
   string info=$"F{Frame}  {Step}出手 · {Contact}";
   if(Hits>0&&HitFrame>=0)info+=$"（最近 F{HitFrame}）";
   else if(Hits==0&&MissFrame>=0)info+=$"（F{MissFrame}）";
   if(EndFrame>=0)info+=$"\nF{EndFrame}  {Finish}";
   if(ResetFrame>=0)info+=$"\nF{ResetFrame}  {Chain(next)}";
   else if(Chain(next)!="")info+=" · "+Chain(next);
   return info;
  }
  internal string Tint=>Interrupted?Connected?Gold:"#FF9785":Hits>0?Green:MissFrame>=0?Gold:Blue;
  internal static string Combine(string left,string right)=>left==""?right:right==""?left:left+" · "+right;
 }
 readonly record struct NormalRibbon(string Tag,string Detail,string Short,string Tiny,string Tint,
   string Contact="",string BriefContact="",NormalSwing? ActorCue=null);

 sealed partial class InteractivePane {
  HudButton normalButton;
  readonly TextBlock compactNormal=T("",Blue,12,true);
  readonly TextBlock normalDetail=T("",Dim,12,true);
  readonly TextBlock normalPending=T("",Dim,12,true);
  readonly UniformGrid segments=new(){Rows=1,Height=5,Margin=new(0,4,0,1)};
  int litSegment;
  void SetupNormal(){
   normalButton=new("普通攻击",()=>SelectAction("attack"),stackBelow:146);
   normalDetail.Margin=new(0);normalDetail.TextWrapping=TextWrapping.Wrap;normalDetail.TextTrimming=TextTrimming.None;
   normalPending.Margin=new(0,2,0,0);normalPending.MinHeight=18;normalPending.TextWrapping=TextWrapping.NoWrap;
   normalPending.TextTrimming=TextTrimming.CharacterEllipsis;
   Add(normalButton.Labels,normalDetail,segments,normalPending);
  }
  void SetSegments(int max,NormalSwing? last){
   int length=max is >=2 and <=8?max:0;
   segments.Visibility=length==0?Visibility.Collapsed:Visibility.Visible;
   if(segments.Children.Count!=length){
    segments.Children.Clear();
    for(int i=0;i<length;i++)segments.Children.Add(new Border{CornerRadius=new(2),Margin=new(1,0,1,0)});
   }
   litSegment=last is {} a&&a.ResetFrame<0&&a.End!="fallen"&&a.Max==length&&a.Index<=length?a.Index:0;
   for(int i=0;i<length;i++){
    string color=litSegment==i+1?last.Value.Hits>0?Green:Blue:i<litSegment?"#497783":Back;
    ((Border)segments.Children[i]).Background=B(color);
   }
  }
  internal NormalRibbon? NormalLine;
  (InteractiveEngine session,string id,int actor,int at,bool live)? sendingNormal;
  (InteractiveEngine session,int actor,int frame,string why)? cancelledNormal;
  int shownNormal=-1;
  static J NormalData(InteractiveEngine engine,int who)=>engine?.Head?["row"].At(6).At(who).At(17)?["normal"];
  static string JoinNormal(string left,string right)=>NormalSwing.Combine(left,right);

  // Press and release are local until a reply arrives. The recording can be
  // rewound to the press frame, so never derive contact from the release time.
  void SendingNormal(J row){
   sendingNormal=(desk.Engine,row["sid"].Str(),row["who"].I(),row["at"].I(),writing);
  }
  void CancelUnsentNormal(){
   if(!writing)return;
   var click=sampled.LastOrDefault(s=>s.lane==0&&s.data["key"].Str()=="attack").data;
   if(attack>=0||click!=null)cancelledNormal=(desk.Engine,click?["who"].I()??active,desk.Frame,
     click==null?"暂停前未松开":"暂停前尚未提交");
  }
  void NormalChanged(){
   RefreshNormal();
   map.InvalidateVisual();
  }
  (int actor,string label,string why,string color)? NormalInput(InteractiveEngine e){
   var last=e.NormalAnswer;
   if(sendingNormal is {} sent){
    if(sent.session!=e||sent.live&&!writing||desk.Failure!=""||e.RequestedNormals.Contains(sent.id))sendingNormal=null;
   }
   if(IsOwner&&writing&&attack>=0){
    if((desk.Allowed&1)==0)return (active,"未发送","动作轨已锁定",Gold);
    return NextInput-attack>=Threshold?(active,"长按","松开重击",Gold):(active,"已按下","松开普攻",Blue);
   }
   if(IsOwner&&sendingNormal is {} p){
    if((desk.Allowed&1)==0)return (p.actor,"未发送","动作轨已锁定",Gold);
    if(desk.CutUntil>0&&p.at>=desk.CutUntil||p.at>=desk.MaxFrame)return (p.actor,"未出手","已到录制末帧",Gold);
    return (p.actor,e.Frame>=p.at?"排队中":"已送出","等待回执",Gold);
   }
   if(IsOwner&&KeyName=="attack"&&Editable&&!desk.HistoryView&&!desk.Recording)
    return (Member,"已选普攻","确认后提交",Blue);
   if(cancelledNormal is {} cancelled){
    if(cancelled.session==e&&cancelled.frame==e.Frame&&!desk.Recording&&IsOwner)
     return (cancelled.actor,"未发送",cancelled.why,Gold);
    cancelledNormal=null;
   }
   // A second press can already be recorded while the first animation
   // prevents the engine from even requesting it. Reproduce that interval
   // when seeking backwards, without inventing an execution or refusal.
   if(!desk.ReadOnly&&desk.Plan["steps"] is Arr steps){
    for(int i=steps.Count-1;i>=0;i--){
     var entry=steps[i];int scheduled=entry["at"].I();
     if(scheduled<=0||scheduled>e.Frame||entry["key"].Str()!="attack")continue;
     if(!e.RequestedNormals.Contains(entry["sid"].Str()))
      return (entry["who"].I(),scheduled>=desk.MaxFrame?"未出手":"排队中",scheduled>=desk.MaxFrame?"已到录制末帧":"等待回执",Gold);
     break;
    }
   }
   if(last==null)return null;
   int actor=last["who"].I(),at=last["frame"].I();
   string reason=last["reason"].Str(),status=last["status"].Str();
   if(at>e.Frame)return null;
   if(status is "requested" or "queued" or "waiting" or "swap")
    return (actor,status=="requested"?"已送出":"排队中",reason==""?"等待出手":reason,Gold);
   if(e.Frame-at>120)return null;
   if(status is "rejected" or "expired" or "noop"){
    string message=status=="expired"?"已过期":status=="noop"?"已忽略":"已拒绝";
    return (actor,message+" · 未出手",reason,"#FF9785");
   }
   if(status=="executed"&&NormalData(e,actor)==null)return (actor,$"F{at} 已出手","",Green);
   return null;
  }
  static string PreviousNormal(NormalSwing? previous,NormalSwing action,int now){
   if(previous is not {} prior||now-prior.Latest>90||action.Interrupted)return "";
   if(prior.Interrupted||prior.ResetFrame>=0)
    return JoinNormal($"上次 {prior.Step} {prior.BriefContact}",prior.Result(action.Index));
   if(prior.Hits>0&&prior.HitFrame>action.Frame)
    return $"上次 {prior.Step} · {prior.Contact}";
   return "";
  }

  void RefreshNormal(){
   var e=desk.Engine;
   if(e?.Head?["row"].At(6) is not Arr party)return;
   var activeInput=NormalInput(e);
   int front=e.Head["row"][0].I();
   int actor=front,recent=-1;
   // Preserve the interrupted actor across a swap. Do not ascribe their
   // delayed projectile or hit count to the new on-field character.
   for(int i=0;i<party.Count;i++){
    if(NormalSwing.Read(NormalData(e,i)?["last"]) is not {} swing)continue;
    if(swing.Latest>recent){recent=swing.Latest;actor=i;}
   }
   if(activeInput is {} request)actor=request.actor;
   shownNormal=actor;
   if(recent<0&&activeInput==null&&e.SkippedNormals.LastOrDefault() is {} decline)shownNormal=decline["who"].I();
   var normal=NormalData(e,Member);
   int next=normal?["next"].I()??0,max=normal?["max"].I()??0,total=normal?["count"].I()??0;
   var last=NormalSwing.Read(normal?["last"]);
   var previous=NormalSwing.Read(normal?["previous"]);
   string metric=next>0?$"下次第 {next} 段":"";
   string status="",note="",tint=Blue,noteColor=Dim;
   bool fallen=party.At(Member).At(15)?["无法战斗"].I()==1;
   if(fallen)metric="无法战斗";
   int recovery=normal?["recovery"].I()??0;
   string block=HudLock(e.Head["ready"]?["attack"]);
   string lockText=fallen?"无法战斗":Member!=front?"需先切换":recovery>0?$"动作恢复还需 {recovery} 帧":block;
   if(last is {} action){
    if(action.End==""&&action.Index==action.Max&&action.Max>1&&next==1&&!fallen)metric="末段 · 下次第 1 段";
    status=$"F{action.Frame}  {action.Step}出手 · {action.Contact}";
    note=action.Timing(next);
    if(note=="")note=lockText;
    if(action.LateHits>0&&action.Connected)note+=$" · 后续 {action.LateHits} 次";
    if(PreviousNormal(previous,action,e.Frame) is {Length:>0} history)note=history;
    tint=action.Hits>0?Green:action.Tint;
    noteColor=action.Interrupted?action.Tint:Dim;
   }else{
    status=lockText!=""?lockText:desk.Recording&&writing?"点按鼠标左键":"录制时点按鼠标左键";
    tint=lockText!=""?Gold:Dim;
   }
   // Input acknowledgement has its own line. A down/up pair must never
   // replace or recolor the last real swing, including its interruption.
   var pending=activeInput is {} inputState&&inputState.actor==Member?activeInput:null;
   string inputText=pending is {} reply?JoinNormal(reply.label,reply.why):"";
   // When tapping repeatedly, pending down/up/queued receipts belong in one
   // quiet slot. They cannot preempt a confirmed hit or failed action.
   bool queueInProgress=desk.Recording&&writing&&last!=null&&pending is {} inputPhase&&
    inputPhase.label is "已按下" or "已送出" or "排队中"&&
    e.NormalAnswer is {} answer&&answer["who"].I()==Member&&answer["status"].Str() is "queued" or "waiting" or "swap";
   if(queueInProgress)inputText="排队中 · 等待出手";
   normalPending.Text=inputText;
   normalPending.ToolTip=inputText==""?null:inputText;
   normalPending.Foreground=B(queueInProgress?Gold:pending?.color??Dim);
   normalPending.Visibility=inputText!=""?Visibility.Visible:desk.Recording&&writing?Visibility.Hidden:Visibility.Collapsed;
   string hint=Card(Member)+" · 普通攻击"+(max>0?$"（{max} 段）":"")+(normal!=null?$" · 共出手 {total} 次":"");
   if(last is {} current)hint+="\n"+current.Trace(next);
   if(previous is {} before)hint+="\n上一次  "+before.Trace(last?.Index??0);
   if(lockText!="")hint+="\n"+lockText;
   hint+="\n录制时点按鼠标左键普攻，长按重击。暂停时点选后按 Enter 确认。";
   if(inputText!="")hint+="\n本次输入  "+inputText;
   string keyLabel=desk.Recording&&writing?"左键":"A";
   normalButton.Show(keyLabel+(total>0?$"  普攻 ×{total}":"  普攻"),metric,status,tint,hint,KeyName=="attack",body.IsEnabled&&(desk.Allowed&1)!=0&&!e.End);
   normalDetail.Text=note;normalDetail.Foreground=B(noteColor);
   normalDetail.TextWrapping=desk.Recording?TextWrapping.NoWrap:TextWrapping.Wrap;
   normalDetail.TextTrimming=desk.Recording?TextTrimming.CharacterEllipsis:TextTrimming.None;
   normalDetail.ToolTip=note;
   normalDetail.Visibility=note!=""?Visibility.Visible:desk.Recording&&writing?Visibility.Hidden:Visibility.Collapsed;
   SetSegments(max,last);
   compactNormal.Text=last==null&&pending is {} compact?"A  "+compact.label:
    last is {} cast?"A  "+cast.Step+" "+(cast.Interrupted?cast.Finish:cast.BriefContact):
    next>0?"A  "+metric:"A  普攻";
   compactNormal.Foreground=B(tint);
   NormalLine=null;
   var owner=NormalData(e,actor);
   var actual=NormalSwing.Read(owner?["last"]);
   string name=actor==front?"":Card(actor)+" ";
   if(activeInput is {} input&&(actual is not {} accepted||e.Frame-accepted.Latest>180)){
    string detail=JoinNormal(input.label,input.why);
    if(actual is {} prior)detail+="    上次 "+JoinNormal(prior.Step+" "+prior.BriefContact,prior.Finish);
    NormalLine=new(name+"普攻",detail,JoinNormal(input.label,input.why),input.label,input.color);
   }else if(actual is {} move&&(move.End==""||e.Frame-move.Latest<=180)){
    int upcoming=owner["next"].I();
    string result=move.Result(upcoming);
    string step=move.Index>0?"普攻 "+move.Step:"普攻";
    string detail=JoinNormal($"F{move.Frame} 出手 · "+move.Contact,result);
    if(move.LateHits>0){
     string tail=move.Connected?$"{move.Contact}（后续 {move.LateHits} 次）":move.Contact;
     detail=JoinNormal(JoinNormal($"F{move.Frame} 出手",result),tail);
    }
    if(upcoming>0&&move.End!="fallen")detail+=$" · 下次第 {upcoming} 段";
    if(PreviousNormal(NormalSwing.Read(owner["previous"]),move,e.Frame) is {Length:>0} history)detail+="    "+history;
    string concise=move.LateHits>0?JoinNormal(result,move.BriefContact):JoinNormal(move.BriefContact,result==""?"已出手":result);
    string tiny=JoinNormal(move.BriefContact,move.Interrupted?move.Finish:"");
    NormalLine=new(name+step,detail,concise,tiny,move.Tint,move.Hits>0?move.Contact:"",move.Hits>0?move.BriefContact:"",actor==front?move:null);
   }
  }
  int reviewMode=-1,reviewOffset;
  const int ReviewPage=8;
  static bool ReviewMatch(NormalSwing s,int mode)=>mode switch{
   1=>s.Interrupted&&(!s.Connected||s.End=="fallen"),
   2=>s.ResetFrame>=0,
   3=>s.MissFrame>=0&&s.Hits==0,
   _=>true
  };
  void ReviewNormals(int mode,int offset=0){
   Pause();reviewMode=mode;reviewOffset=offset;
   if(mode>=0&&last.Width.Value<=0){rightState=1;ArrangePane();}
   RefreshReadout();
   (details.Child as ScrollViewer)?.ScrollToHome();
  }
  void ShowHistory(StackPanel info){
   var all=desk.Engine.NormalHistory;
   var rows=all.Where(p=>ReviewMatch(p.Value,reviewMode)).OrderByDescending(p=>p.Value.Frame).ToArray();
   var skipped=desk.Engine.SkippedNormals;
   bool declined=reviewMode==4;
   int n=declined?skipped.Count:rows.Length;
   reviewOffset=Math.Clamp(reviewOffset,0,Math.Max(0,(n-1)/ReviewPage*ReviewPage));
   Add(info,Docked(Section($"全队普攻 · 出手 {all.Count} 次"),right:Tool("返回",()=>ReviewNormals(-1))));
   var filters=Wrap();
   string[] names=["出手","打断","重置","落空","未出手"];
   for(int i=0;i<names.Length;i++){
    int mode=i;
    var filter=Tool(names[i],()=>ReviewNormals(mode));
    filter.Padding=M(6,2);Current(filter,i==reviewMode);Add(filters,filter);
   }
   Add(info,filters);
   if(n==0){Add(info,Words($"当前帧之前没有符合「{names[reviewMode]}」的普攻。"));return;}
   if(declined){
    foreach(var ans in skipped.AsEnumerable().Reverse().Skip(reviewOffset).Take(ReviewPage)){
     int at=ans["at"].I(),end=ans["frame"].I();
     string status=ans["status"].Str();
     var jump=Link(end,Card(ans["who"].I())+" · "+ReceiptLabel(status),status=="expired"?Gold:"#FF9785");
     string message=ans["reason"].Str();
     if(message=="")message="本次输入没有执行";
     Add(info,jump,Words(at>0?$"F{at} 输入 · {message}":message));
    }
   }else foreach(var (key,s) in rows.Skip(reviewOffset).Take(ReviewPage)){
    string status=s.Interrupted?s.Finish:s.End=="attack"?"接续普攻":s.Finish;
    if(s.ResetFrame>=0)status=NormalSwing.Combine(status,s.Chain(0));
    var hit=Link(s.Frame,Card(key.who)+" · "+s.Stamp+"  "+s.BriefContact,s.Tint);
    hit.ToolTip=s.Trace(0)+"\n单击回看起手";Add(info,hit);
    if(status!=""){
     var line=Words(status,s.Interrupted?s.Tint:Dim);line.Margin=new(10,0,4,4);line.FontSize=11;
     Add(info,line);
    }
   }
   if(n>ReviewPage){
    var newer=Tool("较新",()=>ReviewNormals(reviewMode,reviewOffset-ReviewPage));
    var older=Tool("更早",()=>ReviewNormals(reviewMode,reviewOffset+ReviewPage));
    newer.IsEnabled=reviewOffset>0;older.IsEnabled=reviewOffset+ReviewPage<n;
    Add(info,Wrap(newer,Words($"{reviewOffset+1}–{Math.Min(reviewOffset+ReviewPage,n)} / {n}"),older));
   }
  }
  TextBlock normalReadoutHeader;
  (int actor,NormalSwing? last,NormalSwing? previous) shownSwings;
  (int,NormalSwing?,NormalSwing?) CurrentSwings(){
   var n=NormalData(desk.Engine,shownNormal);
   return (shownNormal,NormalSwing.Read(n?["last"]),NormalSwing.Read(n?["previous"]));
  }
  string NormalSummary(){
   int skipped=desk.Engine.SkippedPerActor.GetValueOrDefault(shownNormal);
   int count=NormalData(desk.Engine,shownNormal)?["count"].I()??0;
   return skipped==0?$"{Card(shownNormal)} · 普攻出手 {count} 次":
    $"{Card(shownNormal)} · 出手 {count} · 未出手 {skipped}";
  }
  void AddNormalReadout(StackPanel info){
   normalReadoutHeader=null;
   shownSwings=CurrentSwings();
   if(desk.Recording||desk.Engine.NormalHistory.Count==0&&desk.Engine.SkippedNormals.Count==0)reviewMode=-1;
   if(reviewMode>=0){ShowHistory(info);return;}
   var n=NormalData(desk.Engine,shownNormal);
   int skipped=desk.Engine.SkippedPerActor.GetValueOrDefault(shownNormal);
   var actual=NormalSwing.Read(n?["last"]);
   if(actual==null&&skipped==0)return;
   var header=normalReadoutHeader=Section(NormalSummary());
   if(desk.Engine.NormalHistory.Count>0||desk.Engine.SkippedNormals.Count>0)
    Add(info,Docked(header,right:Tool("记录",()=>ReviewNormals(actual==null?4:0),"查看实际出手、打断、重置、落空和未出手原因")));
   else Add(info,header);
   if(actual is not {} move)return;
   void History(NormalSwing swing,int next,bool previous=false){
    int impact=swing.Hits>0?swing.HitFrame:swing.MissFrame;
    var first=Link(swing.Frame,(previous?"上次  ":"")+swing.Step+"出手"+(impact<0?" · "+swing.Contact:""),Blue);
    first.ToolTip=swing.Trace(next);Add(info,first);
    var log=new List<(int frame,int order,string text,string color)>(4);
    if(swing.FirstHitFrame>=0&&swing.FirstHitFrame<impact)
     log.Add((swing.FirstHitFrame,swing.Connected?0:2,"首次命中",Green));
    if(impact>=0)log.Add((impact,swing.LateHits==0?0:2,swing.Contact,swing.Hits>0?Green:Gold));
    if(swing.EndFrame>=0)log.Add((swing.EndFrame,1,
     swing.ResetFrame>swing.EndFrame?swing.Finish:swing.Result(next),swing.Interrupted?swing.Tint:Dim));
    if(swing.ResetFrame>swing.EndFrame)log.Add((swing.ResetFrame,3,swing.Chain(next),Gold));
    foreach(var v in log.OrderBy(v=>v.frame).ThenBy(v=>v.order))Add(info,Link(v.frame,v.text,v.color));
   }
   History(move,n["next"].I());
   if(NormalSwing.Read(n["previous"]) is {} previous)History(previous,move.Index,true);
  }
 }
 sealed partial class InputMap {
  internal Rect NormalBar {get;private set;}
  internal Rect CueBox {get;private set;}
  internal string CueText {get;private set;}="";
  void DrawActorCue(DrawingContext dc,Point hero,int frame,Rect bounds){
   // Let damage, telegraphs and aiming markers claim space first. A cue must
   // remain adjacent to its owner, even in a short split pane.
   if(!ShowFeedback||pane.NormalLine?.ActorCue is not {} move||!bounds.Contains(hero))return;
   int age=frame-move.Latest;
   if(age<0||age>=90)return;
   var caption=move.Cue;
   string color=caption=="连段重置"?Gold:move.Tint;
   double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   double size=Math.Min(16,PreferenceTheme.TypeSize(14));
   FormattedText Label(string s,string tint)=>new(s,CultureInfo.InvariantCulture,
    FlowDirection.LeftToRight,heavy,size,B(tint),dpi);
   var tag=Label(move.Stamp,Floor);
   var text=Label(caption,color);
   double prefix=tag.Width+14,w=prefix+text.Width+20,h=Math.Ceiling(Math.Max(tag.Height,text.Height))+8;
   var rect=new Rect(hero.X-w*.5,hero.Y+42,w,h);
   foreach(var pos in new[]{rect.Location,new Point(rect.X,hero.Y-42-h),
      new Point(hero.X+42,hero.Y-h*.5),new Point(hero.X-42-w,hero.Y-h*.5)}){
    rect.Location=pos;
    if(!bounds.Contains(rect)||reserved.Any(r=>r.IntersectsWith(rect)))continue;
    CueBox=rect;CueText=tag.Text+" "+text.Text;
    reserved.Add(rect);
    dc.PushOpacity(Math.Min(1,(90-age)/12d));
    dc.DrawRoundedRectangle(Tint(Floor,246),PenFor(color,1,180),rect,6,6);
    dc.DrawRoundedRectangle(B(color),null,new Rect(rect.X,rect.Y,prefix,h),5,5);
    dc.DrawText(tag,new Point(rect.X+7,rect.Y+(h-tag.Height)*.5));
    dc.DrawText(text,new Point(rect.X+prefix+10,rect.Y+(h-text.Height)*.5));
    dc.Pop();return;
   }
  }
  internal string NormalText {get;private set;}="";
  void DrawNormal(DrawingContext dc,double width,double height){
   NormalText="";
   if(pane.NormalLine is not {} v||width<114||height<60)return;
   // Use the map's existing ruler gutter. It is already excluded from
   // warning and damage label placement, even in a short split pane.
   double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   double font=Math.Min(15,PreferenceTheme.TypeSize(width<390?11.5:13.5));
   FormattedText Text(string text,string color)=>new(text,CultureInfo.InvariantCulture,
     FlowDirection.LeftToRight,heavy,font,B(color),dpi);
   double left=6,right=6,edge=6;
   var band=new Rect(left,height-32,width-12,27);
   foreach(var r in reserved.Where(r=>r.IntersectsWith(band)).OrderBy(r=>r.Left)){
    if(r.Left-4-edge>right-left){left=edge;right=r.Left-4;}
    edge=Math.Max(edge,r.Right+4);
   }
   if(width-6-edge>right-left){left=edge;right=width-6;}
   if(right-left<105)return;
   string tag=v.Tag;
   var title=Text(tag,White);
   double usable=right-left-title.Width-35;
   var body=Text(v.Detail,v.Tint);
   if(body.Width>usable)body=Text(v.Short,v.Tint);
   if(body.Width>usable){
    tag=tag.Replace("第 ","").Replace(" 段","段");
    title=Text(tag,White);usable=right-left-title.Width-35;
   }
   if(body.Width>usable)body=Text(v.Tiny,v.Tint);
   if(usable<45)return;
   foreach(string contact in new[]{v.Contact,v.BriefContact}){
    if(contact.Length==0)continue;
    int start=body.Text.IndexOf(contact,StringComparison.Ordinal);
    if(start>=0){body.SetForegroundBrush(B(Green),start,contact.Length);break;}
   }
   body.MaxTextWidth=usable;body.MaxLineCount=1;body.Trimming=TextTrimming.CharacterEllipsis;
   var w=title.Width+body.Width+33;
   var rect=new Rect((left+right-w)*.5,band.Top,w,band.Height);
   NormalBar=rect;NormalText=tag+"  "+body.Text;
   dc.DrawRoundedRectangle(Tint(Floor,245),PenFor(v.Tint,1,154),rect,5,5);
   var badge=new Rect(rect.X+1,rect.Y+1,title.Width+17,rect.Height-2);
   dc.DrawRoundedRectangle(Tint(v.Tint,45),null,badge,4,4);
   dc.DrawText(title,new Point(rect.Left+9,rect.Top+(rect.Height-title.Height)*.5));
   dc.DrawText(body,new Point(badge.Right+7,rect.Top+(rect.Height-body.Height)*.5));
  }
 }
}
