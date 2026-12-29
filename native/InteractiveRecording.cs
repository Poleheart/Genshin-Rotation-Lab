namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  readonly DispatcherTimer timer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(6)};
  readonly Stopwatch clock=new();
  readonly HashSet<Key> held=[];
  readonly List<(int frame,int lane,Obj data)> sampled=[];
  internal readonly Dictionary<string,Key> bindings=new(){
    {"上",Key.W},{"左",Key.A},{"下",Key.S},{"右",Key.D},{"战技",Key.E},{"爆发",Key.Q},
    {"重击",Key.Z},{"跳跃",Key.J},{"瞄准",Key.R},{"冲刺",Key.LeftShift},{"录制",Key.Space}
  };
  internal int Buffer=9,Threshold=15;
  internal double Speed=1,WalkSpeed=5;
  int origin,flight,attack=-1,press=-1,active,walkSince=-1,dashUntil=-1;
  bool playing,writing,ticking,finalizing;
  double? heading;
  HunterAim.Guide? liveGuide;
  double sightCentre;
  int lockAt,pendingSlot;
  internal int LiveLock=>writing&&lockAt>desk.Frame?pendingSlot:desk.Engine?.LockedSlot??0;
  internal int ShownTarget=>Aiming!=null?Slot:LiveLock;
  internal bool MouseHeld=>attack>=0;
  int NextInput=>Math.Min(desk.MaxFrame,Math.Max(Next,flight+1));
  string KeyFile=>Path.Combine(Home,"interactive-keys.json");
  void SetupRecording(){
   timer.Tick+=async(_,_)=>await TickLive();
   play.Focusable=false;
   try{
    if(!File.Exists(KeyFile))return;
    var prefs=J.Parse(File.ReadAllText(KeyFile));
    var keys=new Dictionary<string,Key>();
    foreach(var pair in bindings){
     if(!Enum.TryParse<Key>(prefs["keys"]?[pair.Key].Str(),out var key))return;
     keys[pair.Key]=key;
    }
    if(keys.Values.Distinct().Count()==keys.Count)foreach(var pair in keys)bindings[pair.Key]=pair.Value;
    Threshold=Math.Clamp(prefs["hold"].I(15),1,240);Buffer=Math.Clamp(prefs["buffer"].I(9),0,120);
    WalkSpeed=Math.Clamp(prefs["speed"].D(5),.1,30);
   }catch{/* A local preference cannot prevent opening a plan. */}
  }
  void StoreKeys(){
   var keys=new Obj();foreach(var pair in bindings)keys[pair.Key]=pair.Value.ToString();
   Atomic(KeyFile,new Obj{{"keys",keys},{"hold",Threshold},{"buffer",Buffer},{"speed",WalkSpeed}}.ToJsonString());
  }
  internal bool HandleKey(KeyEventArgs e,ModifierKeys? modifiers=null){
   if(!IsOwner||!map.IsKeyboardFocused||Keyboard.FocusedElement is TextBoxBase or ComboBox)return false;
   KeyDownOnMap(e,modifiers);return e.Handled;
  }
  internal void KeyDownOnMap(KeyEventArgs e,ModifierKeys? modifiers=null){
   if(!IsOwner||!map.IsKeyboardFocused||e.Handled||e.Key is Key.ImeProcessed or Key.System or Key.DeadCharProcessed)return;
   var key=e.Key==Key.RightShift?Key.LeftShift:e.Key;
   var mods=modifiers??Keyboard.Modifiers;
   if(mods.HasFlag(ModifierKeys.Control)){
    if(!desk.Recording&&key is Key.Z or Key.Y){Run(()=>desk.History(key==Key.Z));e.Handled=true;}
    return;
   }
   if(mods.HasFlag(ModifierKeys.Alt))return;
   if(key==Key.Escape){if(desk.Recording)Pause();else CancelPreview();e.Handled=true;return;}
   if(key==bindings["录制"]){if(!e.IsRepeat)TogglePlay();e.Handled=true;return;}
   if((key>=Key.D1&&key<=Key.D4)||bindings.ContainsValue(key)||key is Key.Enter or Key.Right or Key.Left or Key.Home)e.Handled=true;
   else return;
   if(e.IsRepeat)return;
   if(key==Key.Home){map.Fit();return;}
   if(!desk.Recording){
    if(key==Key.Left)Go(desk.Frame-1);
    if(key==Key.Right)Run(()=>desk.Play());
    if(!Editable||desk.HistoryView)return;
    if(key==Key.Enter)ConfirmNow();
    else if(key is >=Key.D1 and <=Key.D4&&key-Key.D1<Team.AsArray().Count){Member=key-Key.D1;SelectAction("swap");}
    else if(key==bindings["战技"])SelectAction("skill");
    else if(key==bindings["爆发"])SelectAction("burst");
    else if(key==bindings["重击"])SelectAction("charge");
    else if(key==bindings["跳跃"])SelectAction("jump");
    else if(key==bindings["瞄准"])SelectAction("aim");
    else if(key==bindings["冲刺"])SelectAction("dash");
    else if(IsMotion(key)){held.Add(key);DrawWalk(VectorOfKeys()*WalkSpeed*.5);}
    return;
   }
   if(!writing||!held.Add(key))return;
   if(IsMotion(key)){Motion();return;}
   if((desk.Allowed&1)==0&&key!=bindings["冲刺"])return;
   if(key is >=Key.D1 and <=Key.D4){
    if(key-Key.D1>=Team.AsArray().Count)return;
    if(attack>=0){attack=-1;map.Cancel();}
    active=key-Key.D1;press=attack=-1;QueueKey("swap");
   }else if(key==bindings["战技"]){
    StartSkillPress();
   }else if(key==bindings["爆发"])QueueKey("burst");
   else if(key==bindings["跳跃"])QueueKey("jump");
   else if(key==bindings["瞄准"])QueueKey("aim");
   else if(key==bindings["重击"])QueueKey("charge");
   else if(key==bindings["冲刺"]){
    QueueKey("dash");dashUntil=NextInput+18;Motion();
   }
  }
  internal void KeyUpOnMap(KeyEventArgs e){
   var k=e.Key==Key.RightShift?Key.LeftShift:e.Key;
   if(!held.Remove(k))return;
   e.Handled=true;
   if(!writing)return;
   if(k==bindings["战技"]&&press>=0)EndSkillPress();
   if(IsMotion(k))Motion();
  }
  bool IsMotion(Key k)=>k==bindings["上"]||k==bindings["下"]||k==bindings["左"]||k==bindings["右"];
  Vector VectorOfKeys(){
   int Has(string k)=>held.Contains(bindings[k])?1:0;
   return new(Has("右")-Has("左"),Has("上")-Has("下"));
  }
  void QueueKey(string key){
   int at=NextInput;
   var a=Step(active,key,at,1,"",Buffer);a["press"]=at;a["release"]=at;
   Sample(0,a);
  }
  void StartSkillPress(){
   var option=ActionArguments.HoldOption(Args(active,"skill"));
   if(option==null){QueueKey("skill");return;}
   press=NextInput;
   liveGuide=option.PressFrames?HunterAim.Preview(Team.At(active)?["avatar"]):null;
   sightCentre=heading??map.Bearing;
  }
  void EndSkillPress(){
   Release("skill",press);press=-1;liveGuide=null;map.InvalidateVisual();
  }
  // While the key is down its actual duration is not yet on tape. The
  // dashed preview never submits a provisional attack or applies marks.
  internal (double radius,double bearing,double spread)? LiveSight(){
   if(!writing||press<0||liveGuide is not {} guide||(desk.Allowed&1)==0)return null;
   int age=desk.Frame-press;
   if(age<Math.Max(Threshold,guide.First))return null;
   var delta=Math.IEEERemainder((heading??map.Bearing)-sightCentre,360);
   if(guide.Limit>0)delta=Math.Clamp(delta,-guide.Limit,guide.Limit);
   return (guide.Reach(age),sightCentre+delta,guide.Width);
  }
  internal void AttackDown(){
   if(!writing)return;
   attack=NextInput;
   NormalChanged();
  }
  internal void AttackUp(){
   if(!writing||attack<0)return;
   int down=attack;attack=-1;
   Release("attack",down);
   NormalChanged();
  }
  internal Obj Paired(string key,int down,int up,int member){
   bool charged=up-down>=Threshold;
   string param="";
   if(key=="skill"&&charged){
    var opt=ActionArguments.HoldOption(Args(member,key));
    if(opt!=null){
     bool time=opt.PressFrames||opt.Key=="hold_length"||opt.Example>2||opt.Help.Contains("帧")&&opt.Max>2;
     int value=time?Math.Clamp(up-down,Math.Max(1,opt.Min??1),opt.Max??Last):1;
     param=opt.Key+"="+value;
    }
   }
   if(key=="attack"&&charged)key="charge";
   var step=Step(member,key,down,1,param,Buffer);step["press"]=down;step["release"]=up;
   return step;
  }
  void Release(string key,int down){
   var row=Paired(key,down,Math.Max(down,NextInput),active);
   Sample(0,row);
   if(row["key"].Str()=="attack")SendingNormal(row);
  }
  void Motion(){
   var v=VectorOfKeys();int at=NextInput;
   if(walkSince>=0){
    Sample(1,new Obj{{"id",NewId()},{"at",at},{"kind","stop"}});
    walkSince=-1;
   }
   if(v.LengthSquared>0){
    walkSince=at;
    bool dash=at<dashUntil;
    var g=Move(at,v,Math.Max(1,(desk.CutUntil>0?desk.CutUntil-1:desk.MaxFrame)-at+1),dash?10:WalkSpeed,dash);
    Sample(1,g);
   }
  }
  internal void TurnMouse(Vector v){
   if(!writing||v.LengthSquared<1e-6||LiveLock>0)return;
   double d=TapeCanvas.Angle(v);
   if(heading!=null){
    d=heading.Value+Math.IEEERemainder(d-heading.Value,360);
    if(Math.Abs(d-heading.Value)<.05)return;
   }
   if(press==NextInput&&liveGuide!=null)sightCentre=d;
   heading=d;PutAim(Aim(NextInput,"manual",d));
  }
  internal void PutAim(Obj aim){
   if(!writing||(desk.Allowed&4)==0)return;
   int at=NextInput;
   if(desk.CutUntil>0&&at>=desk.CutUntil)return;
   if(aim["kind"].Str() is "target" or "relative" or "auto"){
    heading=null;lockAt=at;pendingSlot=aim["kind"].Str()=="auto"?0:aim["target"].I();
   }
   aim["at"]=at;Sample(2,aim);
  }
  void Sample(int lane,Obj row){
   if((desk.Allowed&(1<<lane))==0)return;
   int frame=row["at"].I();
   if(frame<=0||desk.CutUntil>0&&frame>=desk.CutUntil)return;
   sampled.Add((frame,lane,row));
  }
  internal void TogglePlay(){
   if(!IsOwner)return;
   if(playing||desk.Recording){Pause();return;}
   if(desk.Busy||desk.Obsolete||desk.Engine==null||desk.Engine.End||finalizing)return;
   if(desk.CutUntil>0&&Next<desk.CutFrom&&!desk.HistoryView){desk.Message("请先定位到重录起点。");return;}
   if(desk.CutUntil>0&&Next>=desk.CutUntil){desk.Message("此段已录完，请在轨道菜单选择结束重录。");return;}
   if(Walk!=null||Aiming!=null||KeyName!=""){desk.Message("请先确认或取消当前的暂停预览。",true);return;}
   writing=Editable&&!desk.HistoryView;
   if(writing&&desk.Plan["cycles"].I()>1){desk.Message("请先在轨道菜单展开循环，再录制操作。",true);writing=false;return;}
   map.Focus();
   if(!map.IsKeyboardFocused){writing=false;return;}
   origin=flight=desk.Frame;active=desk.Engine.Head["row"][0].I();
   held.Clear();sampled.Clear();attack=press=walkSince=dashUntil=-1;heading=null;lockAt=pendingSlot=0;
   if(writing)desk.BeginTake(this);
   playing=desk.Recording=true;
   desk.Note=writing?"正在录制   ·   空格暂停":"只读回放   ·   空格暂停";
   clock.Restart();timer.Start();desk.Notice();
  }
  internal void Pause(){
   if(!playing)return;
   CancelUnsentNormal();
   timer.Stop();clock.Stop();playing=false;
   bool save=writing;writing=false;
   held.Clear();sampled.Clear();attack=press=-1;
   if(!IsOwner)return;
   desk.Recording=false;
   if(map.IsMouseCaptured)map.Cancel();
   finalizing=save;
   if(save&&!ticking)FinishRecording();
   if(!save)desk.Notice();
  }
  void FinishRecording(){
   if(!finalizing)return;
   finalizing=false;walkSince=-1;
   desk.EndTake(this);
  }
  internal async Task AdvanceBatch(int target){
   int end=desk.CutUntil>0?desk.CutUntil-1:desk.MaxFrame;
   int to=Math.Min(Math.Min(target,end),desk.Frame+12);
   if(to<=desk.Frame){if(to>=end)Pause();return;}
   flight=to;
   if(!writing){await desk.Play(to-desk.Frame);if(!desk.HistoryView&&!desk.ReadOnly)Pause();}
   else{
    if(walkSince>=0&&dashUntil>0&&dashUntil<=to){
     int at=Math.Clamp(dashUntil,Next,to);dashUntil=-1;walkSince=at;
     var v=VectorOfKeys();if(v.LengthSquared>0)Sample(1,Move(at,v,end-at+1,WalkSpeed));
    }
    var here=sampled.Where(a=>a.frame<=to).ToList();
    sampled.RemoveAll(a=>a.frame<=to);
    if(here.Count==0)await desk.Play(to-desk.Frame);
    else{
     var delta=new Obj();
     foreach(var pack in here.GroupBy(a=>a.lane))
      delta[Field(pack.Key)]=new Arr(pack.OrderBy(a=>a.frame).Select(a=>(J)a.data).ToArray());
     if(here.Any(a=>a.frame<=desk.Frame)){
      clock.Stop();await desk.CorrectHold(delta,to);
      if(playing)clock.Start();
     }else await desk.Send(delta,to-desk.Frame);
    }
   }
   if(desk.Failure!=""||desk.Frame>=end||desk.Engine?.End!=false||desk.Obsolete)Pause();
  }
  async Task TickLive(){
   if(!playing||ticking||desk.Busy)return;
   if(!IsOwner||!map.IsKeyboardFocused||!IsVisible){Pause();return;}
   int to=origin+(int)Math.Floor(clock.Elapsed.TotalSeconds*60*Speed);
   if(to<=desk.Frame)return;
   if(to-desk.Frame>60){
    Pause();desk.Message("显示落后超过一秒，已停在最后完成帧。没有跳过结算帧。",true);return;
   }
   ticking=true;
   try{await AdvanceBatch(to);}
   catch(Exception ex){Pause();desk.Message(ex.Message,true);}
   finally{ticking=false;if(!playing)FinishRecording();}
  }
 }
}
