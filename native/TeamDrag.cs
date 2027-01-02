namespace Rotation;

partial class MainWin {
 const string RoleFormat="GenshinRotationLab.TeamMember";
 sealed record RoleDrag(string Name,int From,Func<int,string> Blocked,Func<int,Task> Apply,Action<string> Notice){
  internal readonly string Ticket=Guid.NewGuid().ToString("N");
  internal bool Prompted;
 }
 RoleDrag activeRole;
 Action clearDropHint;
 event Action RosterChanged;
 // Only a random, short-lived identifier enters the Windows data object.
 // The actual build, UID and destination callback never leave the window.
 void DragSource(FrameworkElement source,Func<RoleDrag> pick){
  Point? down=null;
  object pressed=null;
  source.PreviewMouseLeftButtonDown+=(_,e)=>{
   down=null;pressed=null;
   if(e.ClickCount!=1||e.OriginalSource is not DependencyObject hit||WorkspaceParent<ScrollBar>(hit)!=null)return;
   if(source is DataGrid table){
    if(ItemsControl.ContainerFromElement(table,hit) is not DataGridRow row)return;
    pressed=row.Item;
   }
   down=e.GetPosition(source);
  };
  source.PreviewMouseLeftButtonUp+=(_,_)=>{down=null;pressed=null;};
  source.PreviewMouseMove+=(_,e)=>{
   if(down is not Point start||e.LeftButton!=MouseButtonState.Pressed||activeRole!=null)return;
   var delta=e.GetPosition(source)-start;
   if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   down=null;
   if(source is DataGrid table&&table.SelectedItem!=pressed)return;
   if(!FinishWorkspaceInput()||pick() is not {} role)return;
   e.Handled=true;
   if(source.IsMouseCaptureWithin)Mouse.Capture(null);
   var data=new DataObject();
   data.SetData(RoleFormat,role.Ticket,false);
   try{
    activeRole=role;
    var effect=DragDrop.DoDragDrop(source,data,role.From>=0?DragDropEffects.Move:DragDropEffects.Copy);
    if(effect==DragDropEffects.None&&role.Prompted)role.Notice("已取消拖动，队伍未改变。");
   }catch(System.Runtime.InteropServices.COMException){role.Notice("这次拖放未完成，请重新拖动。");}
   finally{activeRole=null;clearDropHint?.Invoke();clearDropHint=null;}
  };
 }
 void TeamTarget(FrameworkElement target,int index){
  target.AllowDrop=true;
  var background=target is Border?Border.BackgroundProperty:Control.BackgroundProperty;
  var normal=target.GetValue(background);
  bool IsRole(DragEventArgs e)=>activeRole!=null&&e.Data.GetDataPresent(RoleFormat,false)&&
   e.Data.GetData(RoleFormat,false) as string==activeRole.Ticket;
  void Restore()=>target.SetCurrentValue(background,normal);
  void Feedback(object sender,DragEventArgs e){
   if(!IsRole(e))return;
   var role=activeRole;
   var why=busy?"模拟进行中，请稍后再调整队伍。":role.Blocked(index);
   e.Handled=true;
   e.Effects=why==null?(role.From>=0?DragDropEffects.Move:DragDropEffects.Copy):DragDropEffects.None;
   if(clearDropHint!=Restore){clearDropHint?.Invoke();clearDropHint=Restore;}
   target.SetCurrentValue(background,B(why==null?"#275F53":"#673C38"));
   var label=index<Team.Count?Name(Id(index)):"空位";
   var verb=role.From>=0?"换位":index==Team.Count?"加入":label==role.Name?"更新":"替换";
   role.Prompted=why==null;
   role.Notice(why??$"松开{verb}　{role.Name}  →  {index+1} 号位 · {label}");
  }
  target.PreviewDragEnter+=Feedback;target.PreviewDragOver+=Feedback;
  target.PreviewDragLeave+=(_,e)=>{if(IsRole(e)){Restore();e.Handled=true;}};
  target.PreviewDrop+=async(_,e)=>{
   if(!IsRole(e))return;
   Feedback(target,e);Restore();
   if(e.Effects==DragDropEffects.None)return;
   var role=activeRole;
   try{await role.Apply(index);}
   catch(Exception ex){role.Notice("未调整队伍。"+ex.Message);}
  };
 }
 RoleDrag MovingMember(int source,J member){
  var revision=planRevision;
  string Why(int target)=>revision!=planRevision||Team.At(source)!=member?"队伍已变化，请重新拖动。":
   target==source?"已在这个位置。":target>=Team.Count?"请拖到另一位队员上交换位置。":null;
  Task Apply(int target){
   if(!busy&&Why(target)==null&&FinishWorkspaceInput()){
    var snapshot=plan.Copy();
    WorkSwapMembers(snapshot,source,target);
    WorkAtomic(()=>{plan=snapshot;Mark();Reload();});
    status.Text=$"已交换 {source+1}、{target+1} 号位，动作随队员移动。可撤销。";
   }
   return Task.CompletedTask;
  }
  return new(Name(Id(source)),source,Why,Apply,text=>status.Text=text);
 }
 static void FitTeamStrip(object sender,SizeChangedEventArgs e){
  if(sender is UniformGrid strip&&e.WidthChanged)SizeTeamStrip(strip);
 }
 static void SizeTeamStrip(UniformGrid strip){
  int count=strip.Children.Count;
  if(count>0)strip.Columns=strip.ActualWidth>0&&UiUnits(strip.ActualWidth)<count*78?Math.Min(2,count):count;
 }
 void FillTeamStrip(UniformGrid strip){
  var count=Math.Min(Team.Count+1,4);
  strip.SizeChanged-=FitTeamStrip;strip.SizeChanged+=FitTeamStrip;
  // Targets capture a slot number. Changing the selected inventory item
  // does not change the slot and must not tear down an in-progress hover.
  if(strip.Children.Count>count)strip.Children.RemoveRange(count,strip.Children.Count-count);
  for(int i=0;i<count;i++){
   bool add=i==Team.Count;
   if(i==strip.Children.Count){
     var text=T("",Blue,12,true);
     text.Margin=M(4,2);text.TextAlignment=TextAlignment.Center;
     var target=Block(text,Bar,3);
     target.MinHeight=30;target.Margin=M(2,2);target.CornerRadius=new CornerRadius(3);
     TeamTarget(target,i);strip.Children.Add(target);
   }
   var item=(Border)strip.Children[i];
   var label=(TextBlock)item.Child;
   label.Text=add?"＋ 添加队员":$"{i+1}  {Name(Id(i))}";
   label.Foreground=B(add?Blue:ColorOf(Id(i)));
   item.ToolTip=add?"将角色拖到这里，加入队伍":$"拖入以替换或更新 {i+1} 号位 · {Name(Id(i))}";
   System.Windows.Automation.AutomationProperties.SetName(item,item.ToolTip.ToString());
  }
  SizeTeamStrip(strip);
 }
}
