namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  // Keep the labels outside the disabled button template. Playback and mirror
  // panes expose exactly the same legible readout with no input hit targets.
  sealed class HudButton {
   internal readonly Grid View=new();
   internal readonly StackPanel Labels=new();
   internal readonly Button Click;
   internal readonly TextBlock Title,Metric,Status;
   internal readonly ScaleTransform Fill=new(0,1);
   readonly Border amount=new(){CornerRadius=new(2)},track=new(){CornerRadius=new(2),Background=B(Back)};
   internal HudButton(string name,Action fn,bool party=false,bool meter=false,double stackBelow=178){
    Click=Tool(name,fn);
    Click.Content=null;Click.Margin=new(0);Click.VerticalAlignment=VerticalAlignment.Stretch;
    ToolTipService.SetShowOnDisabled(Click,true);
    View.Margin=party?M(1.5,1.5):M(3,2);
    View.Children.Add(Click);
    Title=T(name,White,party?12:13,true);Title.Margin=new(0);
    Metric=T("",Dim,party?11:12,!party);Metric.Margin=new(0);
    Status=Para("");Status.Margin=new(0);
    var text=Labels;text.IsHitTestVisible=false;text.Margin=party?M(6,4):M(9,5);
    Metric.TextWrapping=TextWrapping.Wrap;Metric.TextTrimming=TextTrimming.None;
    if(party)Add(text,Title,Metric);
    else{
     Title.TextWrapping=TextWrapping.Wrap;Title.TextTrimming=TextTrimming.None;
     var top=new DockPanel();DockPanel.SetDock(Metric,Dock.Right);
     top.SizeChanged+=(_,_)=>{
      bool stacked=top.ActualWidth<stackBelow*PreferenceTheme.FontRatio;
      DockPanel.SetDock(Metric,stacked?Dock.Bottom:Dock.Right);
      Metric.MaxWidth=stacked?double.PositiveInfinity:top.ActualWidth*.60;
     };
     Add(top,Metric,Title);Add(text,top,Status);
    }
    if(meter){
     amount.RenderTransform=Fill;amount.RenderTransformOrigin=new(0,.5);
     track.Height=party?3:5;track.Margin=new(0,3,0,1);track.Child=amount;Add(text,track);
    }
    View.Children.Add(text);
   }
   internal void Show(string title,string metric,string status,string tint,string hint,bool selected,bool canEdit){
    if(Title.Text!=title)Title.Text=title;
    if(Metric.Text!=metric)Metric.Text=metric;
    if(Status.Text!=status)Status.Text=status;
    if(!Equals(Click.ToolTip,hint)){
     Click.ToolTip=hint;
     System.Windows.Automation.AutomationProperties.SetName(Click,hint.Replace('\n',' '));
    }
    Click.IsEnabled=canEdit;Current(Click,selected);
    Status.Foreground=B(tint);Metric.Foreground=B(tint);
   }
   internal void Meter(HudResources v,string color){
    Fill.ScaleX=v.Ratio;amount.Background=B(color);track.Visibility=v.Limit>0?Visibility.Visible:Visibility.Collapsed;
   }
  }
  readonly UniformGrid partyHud=new(){Columns=2,Margin=M(2,1)};
  readonly List<HudButton> members=[];
  readonly Grid compactHud=new(){Visibility=Visibility.Collapsed,Margin=new(4,0,4,3)};
  readonly TextBlock compactName=T("",White,12,true),compactSkill=T("",Green,12,true),compactBurst=T("",Blue,12,true);
  readonly ScaleTransform compactFill=new(0,1);
  readonly WrapPanel editButtons=Wrap();
  readonly TextBlock receipt=Para("");
  HudButton eButton,qButton;
  J hudParty;
  int lastFront=-1;
  ScrollViewer hudScroll;
  void SetupHud(){
   SetupNormal();
   eButton=new("元素战技",()=>SelectAction("skill"));
   qButton=new("元素爆发",()=>SelectAction("burst"),meter:true);
   var toggle=Tool("队伍与动作",()=>{leftState=first.Width.Value>0?-1:1;ArrangePane();},"展开或收起队伍与动作");
   toggle.Focusable=false;toggle.Content=null;toggle.Margin=new(0);toggle.VerticalAlignment=VerticalAlignment.Stretch;
   var row=new Grid{Margin=M(3,1),IsHitTestVisible=false};
   row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
   row.ColumnDefinitions.Add(new(){Width=new(.8,GridUnitType.Star)});
   row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
   row.ColumnDefinitions.Add(new(){Width=new(1.2,GridUnitType.Star)});
   compactName.MaxWidth=106;
   foreach(var caption in new[]{compactSkill,compactBurst}){
    caption.TextWrapping=TextWrapping.Wrap;caption.TextTrimming=TextTrimming.None;
   }
   var bar=Block(new Border{Background=B(Blue),RenderTransform=compactFill},Back);
   bar.Height=3;bar.Margin=new(5,0,5,1);
   Put(row,compactName,0);Put(row,compactNormal,0,1);Put(row,compactSkill,0,2);Put(row,Col(compactBurst,bar),0,3);
   Add(compactHud,toggle,row);
   Add(editButtons,trial,confirm,Tool("取消",CancelPreview,"取消预览    Esc"));
   hudScroll=Scroll(Col(teamInfo,partyHud,normalButton.View,eButton.View,qButton.View,body));
   receipt.Margin=M(4,1);prompt.Margin=M(4,1);
   choices.Child=Docked(hudScroll,bottom:Block(Col(receipt,prompt,editButtons),"#2B3440",4));
  }
  bool FollowHudMember(){
   int front=desk.Engine.Head["row"][0].I();
   int prior=Member;
   bool changed=hudParty!=Team;
   if(desk.Recording&&writing)Member=active;
   else if(!IsOwner||desk.Recording||desk.HistoryView||desk.ReadOnly||desk.Obsolete||
    KeyName==""&&(changed||front!=lastFront&&Member==lastFront))Member=front;
   if(Member<0||Member>=(Team as Arr)?.Count)Member=0;
   lastFront=front;hudParty=Team;
   return changed||prior!=Member;
  }
  void BuildParty(){
   int count=Team.AsArray().Count;
   if(members.Count==count)return;
   members.Clear();partyHud.Children.Clear();
   partyHud.Columns=Math.Min(2,Math.Max(1,count));
   for(int i=0;i<count;i++){
    int n=i;
    var item=new HudButton(Card(n),()=>{Member=n;KeyName="";arguments="";Pending();},true,true);
    members.Add(item);partyHud.Children.Add(item.View);
   }
  }
  void RefreshHud(){
   if(desk.Recording&&desk.Busy)return;
   var e=desk.Engine;
   if(e?.Head?["row"] is not J row)return;
   bool ignore=desk.Plan["ignore"].Yes(),canEdit=body.IsEnabled;
   var ready=e.Head["ready"];int front=row[0].I();
   var party=row[6];
   teamInfo.Text=$"前台  {Card(front)}   ·   体力 {row[1].D():0.#}";
   editButtons.Visibility=desk.Recording||desk.ReadOnly||desk.Obsolete||!IsOwner||desk.HistoryView?Visibility.Collapsed:Visibility.Visible;
   var unit=HudResources.Read(party.At(Member),ignore);
   for(int i=0;i<members.Count;i++){
    var item=members[i];
    var v=i==Member?unit:HudResources.Read(party.At(i),ignore);
    string color=v.Fallen?"#FF9785":Paint(i);
    string title=(front==i?"● ":"")+(i+1)+" "+Card(i);
    string mini=v.Fallen?"无法战斗":$"战技 {v.Charges}  ·  "+(v.Limit>0?$"{v.Value:0.#}/{v.Limit:0.#}":"无上限");
    string info=title+"\n"+(v.SkillName==""?"战技":v.SkillName)+" "+v.Stock+" · "+v.Energy;
    if(v.Fallen)info+="\n已倒下，无法战斗";
    else if(front!=i&&HudLock(ready?["swap"+i]) is {Length:>0} reason)info+="\n"+reason;
    if(canEdit)info+="\n选择操作队员，单独换人可用「切换角色」";
    item.Show(title,mini,"",v.Fallen?color:Dim,info,Member==i,canEdit);
    item.Title.Foreground=B(color);item.Meter(v,color);
   }
   bool onField=front==Member;
   string swap="swap"+Member;
   J Availability(string key)=>ready?[onField&&key!="swap"?key:swap];
   void Draw(HudButton button,bool skill){
    string key=skill?"skill":"burst",shortName=skill?"战技":"爆发";
    var hint=DescribeButton(unit,skill,Availability(key),onField);
    string title=bindings[shortName]+"  "+(skill&&unit.SkillName!=""?unit.SkillName:"元素"+shortName);
    string metric=skill?unit.Stock:unit.Energy;
    string status=hint.Label+(hint.Detail!=""?" · "+hint.Detail:"");
    if(!skill){
     if(unit.Gate!="")status+=" · "+unit.Gate;
     button.Meter(unit,unit.Fallen?Dim:hint.Color==Green?Green:Paint(Member));
    }
    var actual=w.people.GetValueOrDefault(MemberId(Member))?["actions"]?[key].Str();
    string tip=Card(Member)+"  "+title+"  "+actual+"\n"+(skill?unit.Stock:unit.Energy)+"\n"+status;
    int cd=skill?unit.NextCharge:unit.BurstCD;
    if(cd>0)tip+="\n"+(skill?"下次恢复":"爆发冷却")+"剩 "+cd+" 帧";
    button.Show(title,metric,status,hint.Color,tip,KeyName==key,canEdit&&(desk.Allowed&1)!=0&&!e.End);
   }
   Draw(eButton,true);Draw(qButton,false);
   compactName.Text=Card(Member)+"  ▸";compactName.Foreground=B(Paint(Member));
   compactSkill.Text=bindings["战技"]+"  "+unit.SkillName+unit.Stock.Replace(" ","")+"  "+eButton.Status.Text;
   compactBurst.Text=bindings["爆发"]+"  "+unit.Energy.Replace(" ","")+"  "+qButton.Status.Text;
   compactSkill.Foreground=eButton.Status.Foreground;compactBurst.Foreground=qButton.Status.Foreground;
   compactFill.ScaleX=unit.Ratio;
   RefreshReceipt(e);
   if(compactHud.Visibility==Visibility.Visible&&receipt.Text!=""&&desk.Failure==""&&!desk.Obsolete){
    banner.Text=receipt.Text;banner.ToolTip=receipt.Text;banner.Foreground=receipt.Foreground;
   }
   string selected=KeyName switch{
    "skill" when HudLock(Availability(KeyName))!=""=>eButton.Status.Text,
    "burst" when HudLock(Availability(KeyName))!=""=>qButton.Status.Text,
    ""=>"",_=>HudLock(Availability(KeyName))};
   prompt.Text=desk.Obsolete?"主方案已变更，请另存草稿后打开副本":
    !IsOwner?"跟随操作区 · 只读":desk.ReadOnly?"脚本回放 · 只读":
    desk.HistoryView?$"回看中，可返回 F{desk.High} 续录或局部重录":e.End?"已到末帧，可在「设置」延长时长":
    desk.CutUntil>0&&Next>=desk.CutUntil?"已到重录终点":(desk.Allowed&1)==0?"动作轨已锁定 · 可重录"+desk.OpenLanes:
    unit.Fallen?"无法战斗，请切换队员":selected!=""?selected:
    desk.Recording&&press>=0?"按住战技 · "+HudSeconds(Math.Max(0,desk.Frame-press))+" · 松开提交":
    !onField?$"操作 {Card(Member)} · 需先切换":
    desk.Recording?e.Head["state"].Str():$"{e.Head["state"]} · 下一次输入 F{Next}";
  }
  void RefreshReceipt(InteractiveEngine engine){
   var last=engine.Answers.LastOrDefault();
   // Do not flash the general receipt between "waiting" and "executed"
   // on every click. The live input row already shows the current queue.
   if(desk.Recording&&writing&&last?["key"].Str()=="attack"&&
     last["status"].Str() is "requested" or "queued" or "waiting" or "swap"){
    for(int i=engine.Answers.Count-2;i>=0;i--){
     var prior=engine.Answers[i];
     if(engine.Frame-prior["frame"].I()>90||prior["key"].Str()!="attack"||prior["who"].I()!=last["who"].I())break;
     if(prior["status"].Str() is "executed" or "rejected" or "expired" or "noop"){last=prior;break;}
    }
   }
   string msg="";string color=Dim;
   if(last!=null&&!desk.Obsolete){
    string status=last["status"].Str(),reason=last["reason"].Str();
    int at=last["frame"].I();
    if(engine.Frame-at<=120||status is "waiting" or "queued" or "requested"){
     string key=last["key"].Str(),name=InputTape.Title(key);
     string who=Card(last["who"].I());
     string result=key=="swap"&&status=="executed"?"已受理":status=="executed"&&key is not ("skill" or "burst")?"已执行":ReceiptLabel(status);
     int pressed=last["at"].I();
     msg=key=="attack"&&pressed>0&&pressed<at&&status is "expired" or "rejected" or "noop"
      ?$"{who} · F{pressed} 普攻 → F{at} {result}"
      :$"F{at}  {who} · {name}{result}";
     if(reason!="")msg+="  "+reason;
     color=status=="executed"?Green:status is "rejected" or "expired"?"#FF9785":Gold;
    }
   }
   receipt.Text=msg;receipt.Foreground=B(color);
   receipt.Visibility=msg==""?Visibility.Collapsed:Visibility.Visible;
  }
 }
}
