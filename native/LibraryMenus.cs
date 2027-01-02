namespace Rotation;

partial class MainWin {
 static void LibraryCell(DataGrid list,int index,string brush,string tooltip){
   var style=new Style(typeof(TextBlock));
   style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new Binding(brush)));
   style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
   style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
   style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(tooltip)));
   ((DataGridTextColumn)list.Columns[index]).ElementStyle=style;
 }
 internal sealed record LibraryCommand(string Name,Action Run,string Hint=null,Func<bool> Enabled=null,Func<string> Caption=null,Func<bool> Visible=null){
   // Several actions carry dynamic labels, availability and hints. Keep one
   // source of truth when they move between an inline bar and a menu.
   internal static LibraryCommand From(Button b)=>new(b.Content.ToString(),()=>{
     if(b.IsEnabled&&b.Visibility==Visibility.Visible)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   },b.ToolTip as string,()=>b.IsEnabled,()=>b.Content.ToString(),()=>b.Visibility==Visibility.Visible);
 }

 static DockPanel LibrarySearchBar(ComboBox filter,TextBox search,string resetHint){
   var label=T("搜索",Dim,12);
   var clear=QuietAction("清除",()=>{search.Clear();filter.SelectedIndex=0;search.Focus();},resetHint);
   var bar=Docked(search,left:Row(filter,label),right:clear);
   bar.SizeChanged+=(_,e)=>{
     if(!e.WidthChanged)return;
     double width=UiUnits(e.NewSize.Width);
     Display(label,width>=295);
     filter.Width=width<260?90:110;
   };
   return bar;
 }

 // The docked browser and the workshop use the same keyboard and dismissal
 // behavior as the workspace menus. A null entry separates command groups.
 internal WrapPanel LibraryMenus(string id,params (string title,LibraryCommand[] items)[] groups){
   var bar=Wrap();
   var buttons=new List<Button>();
   void Open(int index){
     var anchor=buttons[index];
     var body=Col();
     foreach(var item in groups[index].items){
       if(item==null){body.Children.Add(MenuSeparator());continue;}
       if(item.Visible?.Invoke()==false)continue;
       var command=MenuAction(item.Caption?.Invoke()??item.Name,()=>{HideWorkspacePopup();item.Run();},item.Enabled?.Invoke()??true);
       command.ToolTip=item.Hint??LibraryItemHelp(item.Name)??command.ToolTip;
       ToolTipService.SetShowOnDisabled(command,true);
       body.Children.Add(command);
     }
     ShowWorkspacePopup(anchor,ScrollCommands(body));
     anchor.Background=B(Line);
     var popup=areaPopup;
     popup.Closed+=(_,_)=>anchor.Background=Brushes.Transparent;
     popup.Child.PreviewKeyDown+=(_,e)=>{
       if(e.Key is not (Key.Left or Key.Right))return;
       e.Handled=true;
       Open((index+(e.Key==Key.Left?-1:1)+buttons.Count)%buttons.Count);
     };
   }
   foreach(var (title,_) in groups){
     int index=buttons.Count;
     var button=FlatTool(title,()=>Open(index),id+".menu."+title,title);
     button.ToolTip=LibraryMenuHelp(id,title)??string.Join("、",groups[index].items.Where(i=>i!=null).Select(i=>i.Name));
     button.Padding=M(8,4);
     button.Unloaded+=(_,_)=>{if(areaPopup?.PlacementTarget==button)HideWorkspacePopup();};
     button.PreviewKeyDown+=(_,e)=>{
       if(e.Key==Key.Down){e.Handled=true;Open(index);}
       else if(e.Key is Key.Left or Key.Right){
         e.Handled=true;buttons[(index+(e.Key==Key.Left?-1:1)+buttons.Count)%buttons.Count].Focus();
       }
     };
     buttons.Add(button);bar.Children.Add(button);
   }
   return bar;
 }
}
