namespace Rotation;

partial class MainWin {
 static string SearchKey(string text)=>string.Concat((text??"").Normalize(NormalizationForm.FormKC)
   .ToLowerInvariant().Where(c=>!char.IsWhiteSpace(c)&&c!='+'&&c!='·'&&c!='…'));
 IEnumerable<WorkCommand> SearchWorkspaceCommands(string query,Area area,bool keysOnly=false){
   static int Priority(int index)=>index<0?int.MaxValue:index;
   var words=query.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Select(SearchKey).ToArray();
   string full=SearchKey(query);
   return CommandList(area).Where(c=>!keysOnly||c.Keys!="")
     .Where(c=>{var source=SearchKey(c.Path+c.Scope+c.Aliases+c.Id+c.Keys);return words.All(word=>source.Contains(word));})
     .OrderBy(c=>full==""?0:SearchKey(c.Title)==full||SearchKey(c.Id)==full?0:SearchKey(c.Title).Contains(full)?1:2)
     .ThenBy(c=>Priority(workspaceBook.Favorites.IndexOf(c.Id)))
     .ThenByDescending(c=>CommandFrequency(c.Id))
     .ThenBy(c=>Priority(Array.IndexOf(frequentCommands,c.Id)));
 }
 void FindWorkspaceCommand(Area area,bool keysOnly=false){
   string current=area?.Kind??"当前工作区";
   var dialog=DirectoryWindow(keysOnly?"快捷键与操作":"查找命令");
   var input=Box();input.ToolTip="按操作、菜单、快捷键或命令编号查找";
   var count=T("",Dim,12);
   var list=new ListBox{Background=B(Back),BorderThickness=new Thickness(0),Foreground=B(White),
      HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=M(0,0)};
   ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
   var note=Para("");note.MinHeight=24;
   var close=Btn("取消",dialog.Close);close.IsCancel=true;
   WorkCommand selected=null;
   var execute=Btn("执行",Run,true);
   Button pin=null;
   pin=Btn("固定到常用栏",TogglePin);
   void Run(){
     if(selected?.Enabled!=true)return;
     dialog.DialogResult=true;
   }
   void TogglePin(){
     if(selected==null)return;
     PinCommand(selected.Id);Render(selected.Id);
   }
   void Select(){
     selected=(list.SelectedItem as ListBoxItem)?.Tag as WorkCommand;
     pin.IsEnabled=selected!=null;
     pin.Content=selected!=null&&workspaceBook.Favorites.Contains(selected.Id)?"取消固定":"固定到常用栏";
     execute.IsEnabled=selected?.Enabled==true;
     note.Text=selected==null?"没有匹配项。试试“回位”“忽略能量”“分卷”或 Shift+A。":
       !selected.Enabled?selected.Reason:selected.Scope+"　·　"+selected.Id;
     note.Foreground=B(selected?.Enabled==true?Dim:Gold);
   }
   void Render(string prior=null){
     list.Items.Clear();
     foreach(var cmd in SearchWorkspaceCommands(input.Text,area,keysOnly)){
       var name=T((workspaceBook.Favorites.Contains(cmd.Id)?"★  ":"")+cmd.Title,cmd.Enabled?White:Dim,14,true);
       var path=T(cmd.Menu+"　›　"+cmd.Scope+(cmd.Enabled?"":"　·　"+cmd.Reason),cmd.Enabled?Dim:Gold,12);
       var content=Docked(Col(name,path),right:T(cmd.Keys,Blue,12,true));
       content.Background=Brushes.Transparent;
       var item=new ListBoxItem{Content=content,Tag=cmd,ToolTip=cmd.Tip,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=M(7,4)};
       System.Windows.Automation.AutomationProperties.SetName(item,cmd.Tip);
       item.MouseDoubleClick+=(_,e)=>{e.Handled=true;if(item.IsSelected)Run();};
       list.Items.Add(item);
       if(cmd.Id==prior)list.SelectedItem=item;
     }
     count.Text=list.Items.Count+" 条";
     if(list.SelectedIndex<0&&list.Items.Count>0)list.SelectedIndex=0;
     if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
     Select();
   }
   list.SelectionChanged+=(_,_)=>Select();
   input.TextChanged+=(_,_)=>Render();
   dialog.PreviewKeyDown+=(_,e)=>{
     if(e.Key==Key.Enter&&Keyboard.FocusedElement is not Button){Run();e.Handled=true;}
     else if(e.Key is Key.Down or Key.Up&&list.Items.Count>0){
       list.SelectedIndex=Math.Clamp(list.SelectedIndex+(e.Key==Key.Down?1:-1),0,list.Items.Count-1);
       list.ScrollIntoView(list.SelectedItem);e.Handled=true;
     }
   };
   var head=Col(Docked(T((keysOnly?"快捷键":"查找命令")+"　/　"+current,White,16,true),right:count),input);
   var foot=Docked(note,right:Row(pin,close,execute));
   dialog.Content=Block(Docked(list,head,foot),PanelBg,13);
   Render();dialog.Loaded+=(_,_)=>input.Focus();
   if(dialog.ShowDialog()==true&&selected!=null)DispatchWorkspaceCommand(selected.Id,area);
 }
}
