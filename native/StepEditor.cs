namespace Rotation;

partial class MainWin {
 sealed class StepIndexColumn:DataGridTextColumn {
   protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
     var label=base.GenerateElement(cell,item);
     var grip=new UniformGrid{Rows=3,Columns=2,Width=8,Height=12,Margin=new Thickness(0,0,4,0),VerticalAlignment=VerticalAlignment.Center};
     for(int i=0;i<6;i++)grip.Children.Add(new Border{Background=B(Dim),CornerRadius=new CornerRadius(1),Width=2,Height=2});
     var row=Docked(label,left:grip);row.Background=Brushes.Transparent;
     row.Cursor=Cursors.SizeAll;row.ToolTip="拖到行间排序，或放到上方分区。Shift 连选，Ctrl 拖动复制，Esc 取消。";
     return row;
   }
 }
 sealed class StepActionColumn(MainWin owner,Border host):DataGridTextColumn {
   protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
     var label=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
     label.SetBinding(TextBlock.TextProperty,Binding);
     label.SetBinding(FrameworkElement.ToolTipProperty,Binding);
     var pencil=GlyphTool("\uE70F",()=>{
       if(cell.DataContext is StepRow row&&row.Step.Parent==owner.Steps)owner.EditStep(host,row.Index-1);
     },"actions.pencil","编辑本步　双击或 F2");
     pencil.MinWidth=20;pencil.MinHeight=18;pencil.IsTabStop=false;
     pencil.Margin=new Thickness(0);pencil.Padding=M(2,0);
     pencil.SetBinding(UIElement.VisibilityProperty,new Binding("IsMouseOver"){
       RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(DataGridRow),1),
       Converter=new BooleanToVisibilityConverter()});
     var field=Docked(label,right:pencil);field.Background=Brushes.Transparent;
     return field;
   }
 }
 void EditStep(Border host,int index){
   if(host.Tag is not DataGrid table||index<0||index>=Steps.Count||!FinishWorkspaceInput())return;
   HideWorkspacePopup();
   table.UnselectAll();table.SelectedIndex=index;
   table.ScrollIntoView(table.Items[index]);table.UpdateLayout();
   var anchor=(FrameworkElement)table.ItemContainerGenerator.ContainerFromIndex(index)??table;
   var label=T($"第 {index+1} 步",Blue,14,true);
   var identity=T("原动作  "+ActionBadge(index),White,13,true);
   identity.ToolTip=ActionTitle(Steps[index]);
   var context=T($"共 {Steps.Count} 步",Dim,11);
   var title=Docked(identity,left:label,right:context);
   title.Margin=M(3,2);title.Background=Brushes.Transparent;
   Popup popup=null;
   void Cancel(){
     if(popup!=null)popup.IsOpen=false;
     if(table.IsVisible)table.Focus();
   }
   void Saved(int at,bool advance){
     popup.IsOpen=false;
     var document=plan;
     var expected=Steps[at];
     var grid=host.Tag;
     FocusSteps(host,at);
     if(!advance)return;
     Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
       if(areaPopup==popup&&host.Tag==grid&&host.IsVisible&&document==plan&&at<Steps.Count&&Steps[at]==expected)
         EditStep(host,at);
     }));
   }
   var edit=ActionInput(index,Cancel,Saved);edit.Focusable=true;
   var keys=T("1–4 选队员    E / Q / A … 选动作    Esc 取消",Dim,11);keys.Margin=M(10,3);
   var head=Col(title,keys,MenuSeparator());
   var shell=Docked(edit,head);
   shell.Width=Math.Min(Math.Max(360,425*PreferenceTheme.FontRatio),SystemParameters.WorkArea.Width*.84);
   shell.MaxHeight=Math.Min(596*PreferenceTheme.FontRatio,Math.Max(250,SystemParameters.WorkArea.Height*.77));
   ShowWorkspacePopup(anchor,shell,PlacementMode.Right);
   popup=areaPopup;
   edit.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{if(popup.IsOpen)edit.Focus();}));
 }
}
