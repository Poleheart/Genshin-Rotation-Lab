namespace Rotation;

partial class MainWin {
 static Button QuietAction(string label,Action click,string tip=null,bool emphasis=false){
   var b=Btn(label,click,false,tip??label);
   b.Margin=M(1,1);b.Padding=M(7,3);b.MinHeight=25;
   b.Background=Brushes.Transparent;b.Foreground=B(emphasis?Blue:White);
   if(emphasis)b.FontWeight=FontWeights.SemiBold;
   return b;
 }
 internal static Button MenuAction(string caption,Action act,bool enabled=true,string shortcut="",bool caution=false){
   var b=QuietAction("",act,caption);
   var line=Docked(T(caption,caution?Gold:White,13),right:T(shortcut,Dim,11));
   line.Background=Brushes.Transparent;line.Width=Math.Clamp(212*PreferenceTheme.FontRatio,181,313);
   b.Content=line;b.IsEnabled=enabled;
   System.Windows.Automation.AutomationProperties.SetName(b,caption);
   return b;
 }
 static Border LocalBar(UIElement content){
   var pad=Block(content,PanelBg);
   pad.Padding=new Thickness(5,2,5,2);
   pad.BorderThickness=new Thickness(0,0,0,1);pad.BorderBrush=B(Line);
   return pad;
 }
 UIElement TimelinePanel(Timeline timeline,UIElement controls,UIElement scrubber=null){
   var readout=timeline.AuraReadout;
   var extra=Col(readout);
   if(scrubber!=null)extra.Children.Add(scrubber);
   var plot=Scroll(timeline);
   plot.Focusable=false;
   var panel=Docked(plot,controls,extra);
   // Keep the tracks usable even on a very short split. All tools remain in View.
   void Adapt(){
     double h=UiUnits(panel.ActualHeight);
     if(h<=0)return;
     Display(scrubber,h>=193);
     Display(readout,h>=163);
     Display(controls,h>=141||controls.IsKeyboardFocusWithin);
   }
   panel.SizeChanged+=(_,_)=>Adapt();
   panel.Loaded+=(_,_)=>Adapt();
   controls.LostKeyboardFocus+=(_,_)=>Adapt();
   return panel;
 }
 UIElement TimelineControls(Timeline t,TextBlock location,CheckBox numbers,ComboBox mode=null,NumericField frame=null){
   var unit=t.UnitChoice();
   numbers.ToolTip??="在命中点旁显示或隐藏伤害数值，保留时间轴上的命中标记。";
   if(mode!=null)mode.ToolTip??="选择同时查看动作和出伤，或只显示其中一类。";
   var zoom=Row(QuietAction("−",()=>t.Magnify(.75),"缩小时间轴"),QuietAction("＋",()=>t.Magnify(1.4),"放大时间轴"));
   var fit=QuietAction("全览",t.Fit,"显示完整时间轴");
   var formats=Row();
   if(mode!=null)formats.Children.Add(mode);
   var unitLabel=T("刻度",Dim,12);
   formats.Children.Add(unitLabel);formats.Children.Add(unit);formats.Children.Add(numbers);
   var tools=Row(formats,ToolRule(5),zoom,fit);
   var position=Row();Button before=null,after=null;
   var time=Row(location);
   if(frame!=null){
     before=QuietAction("上一击",()=>Jump(-1),"跳到上一次命中的判定帧，联动当前帧详情。");
     after=QuietAction("下一击",()=>Jump(1),"跳到下一次命中的判定帧，联动当前帧详情。");
     position.Children.Add(before);
     position.Children.Add(T("F",Dim,12,true));
     frame.ToolTip="帧号　·　点击两端逐帧调整，左右拖动或点击数字输入。方向键前后移动一帧。";
     position.Children.Add(frame);
     position.Children.Add(time);
     position.Children.Add(after);
   }else position.Children.Add(time);
   var shell=Docked(new Border(),left:tools,right:position);
   shell.ClipToBounds=true;
   var bar=LocalBar(shell);
   void Adapt(){
     double w=UiUnits(shell.ActualWidth);
     if(w<=0)return;
     bool main=frame!=null;
     Display(mode,w>=412);
     Display(unitLabel,w>=(main?936:535));
     Display(unit,w>=(main?638:272));
     Display(numbers,w>=(main?855:475));
     Display(zoom,w>=(main?490:270));
     Display(fit,w>=(main?475:177));
     Display(tools.Children[1],w>=(main?475:270));
     Display(time,w>=(main?722:170));
     Display(before,w>=237);Display(after,w>=237);
     if(main){
       before.Content=w<529?"|◀":"上一击";after.Content=w<529?"▶|":"下一击";
       frame.Width=w<210?61:82;
     }
   }
   shell.Loaded+=(_,_)=>Adapt();
   shell.SizeChanged+=(_,_)=>Adapt();
   return bar;
 }
 void TimelineOptions(StackPanel list,Timeline target){
   if(!timelineTools.TryGetValue(target,out var controls))return;
   if(controls.Mode is {} mode){
     var options=Pick(mode.ItemsSource.Cast<string>(),mode.SelectedIndex,i=>{mode.SelectedIndex=i;SaveWorkspace();},134);
     list.Children.Add(Labelled("显示内容",options,94));
   }
   var units=Pick(["秒","帧","默认"],target.FrameUnit==null?2:target.UseFrames?1:0,i=>{target.FrameUnit=i==2?null:i==1;SaveWorkspace();},134);
   list.Children.Add(Labelled("刻度单位",units,94));
   var zoom=Row(QuietAction("缩小",()=>target.Magnify(.75)),QuietAction("放大",()=>target.Magnify(1.4)));
   list.Children.Add(Labelled("时间轴",zoom,94));
   if(ReferenceEquals(target,chart)){
     var frame=FrameInput();
     frame.Preview=f=>Seek((int)f);
     // A popup is not in the main document's focus traversal order.
     var back=QuietAction("上一击",()=>{Jump(-1);frame.Text=current.ToString();});
     var next=QuietAction("下一击",()=>{Jump(1);frame.Text=current.ToString();});
     list.Children.Add(Row(T("帧号",Dim,12),frame,back,next));
   }
 }
 static FrameworkElement TeamHeading(string group,Button link=null){
   var name=T(group,Dim,12,true);name.Margin=M(8,5);
   name.TextTrimming=TextTrimming.CharacterEllipsis;
   var row=Docked(name,right:link);row.Background=B(PanelBg);
   var head=Block(row,PanelBg);head.Margin=new Thickness(2,3,2,1);
   return head;
 }
 static Button TeamChoice(string name,string color,string planDetails,string note,Action open,string tip,string slot=null){
   var button=Btn("",open,false,tip);
   button.SetResourceReference(StyleProperty,"WorkbenchEntry");
   button.Padding=M(7,4);button.Margin=M(6,1);button.Background=B("#292D32");
   System.Windows.Automation.AutomationProperties.SetName(button,tip);
   var heading=T(name,color,13,true);
   heading.TextTrimming=TextTrimming.CharacterEllipsis;
   var tag=T(note,Dim,11);
   tag.Margin=M(3,0);heading.Margin=M(3,0);
   var meta=T(planDetails,Dim,11);
   meta.TextTrimming=TextTrimming.CharacterEllipsis;
   meta.Margin=new Thickness(3,2,3,0);
   var text=Col(Docked(heading,right:tag),meta);
   ((DockPanel)text.Children[0]).Background=Brushes.Transparent;
   var mark=slot==null?ToolGlyph("\uE707",color):T(slot,color,12,true);
   mark.Margin=M(0,0);mark.Width=21;mark.TextAlignment=TextAlignment.Center;
   var line=Docked(text,left:mark);
   line.Background=Brushes.Transparent;
   button.Content=line;
   return button;
 }
 void DrawRoster(StackPanel col){
   for(int i=0;i<Team.Count;i++){
     int index=i;var c=Team[i];string id=c["id"].Str();
     var name=Name(id);var weapon=WeaponLabel(c);
     var member=TeamChoice(name,ColorOf(id),$"Lv.{c["level"]}  ·  {weapon}",c["cons"]+" 命",()=>Character(index),
       $"{name}　等级 {c["level"]}　{c["cons"]} 命　{weapon}\n从练度库拖入角色以替换，拖动队员或右键可换位",(i+1).ToString());
     TeamTarget(member,index);
     DragSource(member,()=>MovingMember(index,c));
     if(Team.Count>1){
       var menu=new ContextMenu();
       for(int n=0;n<Team.Count;n++){
         int target=n;if(target==index)continue;
         var item=new MenuItem{Header=$"与 {target+1} 号位 · {Name(Id(target))} 换位"};
         item.Click+=(_,_)=>{
           if(!FinishWorkspaceInput()||Team.At(index)!=c||Team.At(target)==null)return;
           ExecuteWork(plan,"team.swap",McpObj(("slot",index),("other",target)));Mark();Reload();
         };
         menu.Items.Add(item);
       }
       member.ContextMenu=menu;
     }
     col.Children.Add(member);
   }
   if(Team.Count<4){
    var add=QuietAction("＋  添加队员",()=>Choose(Team.Count),"选择新队员，或从练度库拖入角色",true);
    TeamTarget(add,Team.Count);col.Children.Add(add);
   }
 }
}
