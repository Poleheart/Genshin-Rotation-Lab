namespace Rotation;

partial class MainWin {
 UIElement ActionListView(Border host,DataGrid grid){
   var surface=new Grid{ClipToBounds=true};
   int[] Selection()=>SelectedSteps(grid);
   void WithSteps(Action<int[]> perform){
     int[] rows=Selection();
     if(rows.Length>0&&host.Tag==grid&&FinishWorkspaceInput())perform(rows);
   }
   void Edit()=>WithSteps(rows=>EditStep(host,rows[0]));
   void Insert()=>WithSteps(rows=>OpenActionInput(host,rows[0]));
   void Copy()=>WithSteps(rows=>{
     var target=new StepTarget(rows[^1]+1,Zone(Steps[rows[^1]]));
     if(Steps.Count+rows.Length>MaxActionSteps){status.Text=$"最多 {MaxActionSteps} 步，无法复制。";return;}
     // A multi-section copy cannot be reinserted with interleaved zones.
     // The menu and preview both state the receiving section explicitly.
     ApplyStepPlacement(host,rows,target,true);
   });
   void Shift(int direction)=>WithSteps(rows=>{
     int i=direction<0?rows[0]-1:rows[^1]+1;
     if(i<0||i>=Steps.Count)return;
     ApplyStepPlacement(host,rows,new(direction<0?i:i+1,Zone(Steps[i])),false);
   });
   void Transfer()=>WithSteps(rows=>ApplyStepPlacement(host,rows,new(InsertAt(zone),zone),false));
   void Remove()=>WithSteps(rows=>{
     ExecuteWork(plan,"rotation.remove",McpObj(("rows",WorkRowList(rows))));
     CommitSteps(host,Math.Min(rows[0],Steps.Count-1));
   });
   void Loop(){
     var rows=Selection();
     if(rows.Length>1)LoopRange(rows.First(),rows.Last());
     else LoopRange();
   }
   void Clear(){
     if(MessageBox.Show("清空本方案的动作？可撤销。","动作",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
     ExecuteWork(plan,"rotation.clear",new Obj());CommitStep(-1);
   }
   var zones=Row();var labels=new List<(Button choice,string name,string detail)>();
   for(int j=0;j<Areas.Length;j++){
     int z=j,count=Steps.Count(x=>Zone(x)==j);
     string name=Areas[j],detail=name+" "+count+(z==1?" ×"+plan["cycles"]:"");
     var choose=QuietAction(detail,()=>{
       if(zone==z||!FinishWorkspaceInput())return;
       var selected=Selection();zone=z;Editor(grid.SelectedIndex);
       if(host.Tag is DataGrid fresh)foreach(var i in selected)
         if(!fresh.SelectedItems.Contains(fresh.Items[i]))fresh.SelectedItems.Add(fresh.Items[i]);
     },detail+"　·　选择新增动作的分区，或拖动已有动作到这里");
     WorkspaceControl(choose,"actions.zone."+z,name);
     choose.Background=z==zone?B("#344960"):Brushes.Transparent;
     choose.Foreground=B(z==zone?White:Dim);
     if(z==zone)choose.FontWeight=FontWeights.SemiBold;
     choose.Padding=M(6,3);
     labels.Add((choose,name,detail));zones.Children.Add(choose);
   }
   var loop=QuietAction("划定循环区",Loop,"多选后以首尾两步预填循环区");
   var analyze=FlatTool("排轴分析",()=>OpenRotationAdvice(false),"actions.analysis","检查动作容错、DPS 损失与实战影响");
   analyze.IsEnabled=Steps.Count>0;
   var video=FlatTool("录像转排轴",()=>OpenRotationAdvice(true),"actions.video","从战斗录像识别队伍与动作，先预览再带入");
   var add=FlatTool("＋ 添加动作",()=>OpenActionInput(host),"actions.add","在"+Areas[zone]+"添加动作");
   add.Background=B("#365D88");add.Foreground=B(White);add.FontWeight=FontWeights.SemiBold;
   var hint=T("双击编辑　拖动排序　Shift 选段　Shift+D 复制",Dim,11);
   var order=T("",Dim,11);
   var edit=WorkspaceControl(QuietAction("编辑",Edit,"编辑选中动作　Enter / F2",true),"actions.edit","编辑选中动作");
   var insert=QuietAction("插入",Insert,"在选中动作前插入　Insert");
   var copy=QuietAction("复制",Copy,"复制到下方　Shift + D");
   var up=GlyphTool("\uE74A",()=>Shift(-1),"actions.up","上移　Alt + ↑");
   var down=GlyphTool("\uE74B",()=>Shift(1),"actions.down","下移　Alt + ↓");
   var transfer=QuietAction("移入"+Areas[zone],Transfer,"移到"+Areas[zone]+"末尾");
   var trash=GlyphTool("\uE74D",Remove,"actions.delete","删除选中动作　Delete");
   trash.Content=ToolGlyph("\uE74D","#FFA795");
   Button more=null;
   more=GlyphTool("\uE712",()=>OpenActions(null),"actions.more","排轴分析、录像转排轴、导出按键宏、特殊手法、划定循环区");
   var tools=Docked(new Border(),left:zones,right:Row(video,analyze,loop,add,more));
   tools.ClipToBounds=true;
   var history=Row(ToolRule(4),up,down);
   var selectionTools=Row(edit,insert,copy,history,transfer,ToolRule(5),trash);
   var footer=Docked(order,right:Row(hint,selectionTools));footer.MinHeight=28;footer.Margin=M(4,1);
   var dragging=T("",Blue,12,true);dragging.Visibility=Visibility.Collapsed;
   var lower=new Grid{MinHeight=30};
   lower.Children.Add(footer);lower.Children.Add(dragging);
   var panel=Docked(grid,LocalBar(tools),lower);
   surface.Children.Add(panel);
   void Options(StackPanel rows,string label,Action command,bool enabled=true,string key="",bool caution=false){
     rows.Children.Add(MenuAction(label,()=>{HideWorkspacePopup();command();},enabled,key,caution));
   }
   void OpenActions(FrameworkElement row){
     int[] selected=Selection();
     var list=Col();
     if(selected.Length>0){
       bool many=selected.Length>1;
       if(!many)Options(list,"编辑第 "+(selected[0]+1)+" 步",Edit,true,"Enter");
       else list.Children.Add(T("已选 "+selected.Length+" 步",Blue,12,true));
       Options(list,"在此前插入动作",Insert,true,"Insert");
       Options(list,many?"复制到选区后 · "+Areas[Zone(Steps[selected[^1]])]:"复制到下一行",Copy,copy.IsEnabled,"Shift + D");
       Options(list,"上移",()=>Shift(-1),up.IsEnabled,"Alt + ↑");
       Options(list,"下移",()=>Shift(1),down.IsEnabled,"Alt + ↓");
       Options(list,"移入"+Areas[zone],Transfer,transfer.IsEnabled);
       list.Children.Add(MenuSeparator());
     }
     Options(list,selected.Length>1?"按选区首尾划定循环…":"划定循环区…",Loop,Steps.Count>0);
     if(selected.Length<=1&&GapAt(selected.Length==1?selected[0]:-1) is J gap)
      Options(list,"试排空档…",()=>OpenGapDesk(this,gap),true);
     if(!InLesson){
      Options(list,"排轴分析…",()=>OpenRotationAdvice(false,row!=null&&selected.Length==1?selected[0]:-1),Steps.Count>0);
      Options(list,"录像转排轴…",()=>OpenRotationAdvice(true),true);
     }
     Options(list,"查看动作与逐击判定…",()=>InspectDecisions(step:selected.Length==1&&planRevision==decisionRevision?selected[0]:-1),result?["why"]!=null);
     if(!InLesson)Options(list,"导出按键宏…",()=>OpenActionMacro(selected,row!=null||selected.Length>1),Steps.Count>0);
     if(grid.Tag is ActionColumnLayout columns)Options(list,"自动调整列宽",columns.Reset);
     Options(list,"特殊手法…",Tech);
     if(row==null&&!InLesson)Options(list,"练习 · 冷却空档能补几下？",()=>OpenTutorials("topic.gap"));
     list.Children.Add(MenuSeparator());
     if(selected.Length>0)Options(list,selected.Length>1?"删除选中动作":"删除这一步",Remove,true,"Delete",true);
     Options(list,"清空动作…",Clear,Steps.Count>0,"",true);
     ShowWorkspacePopup(row??more,ScrollCommands(list));
   }
   void Update(){
     double w=UiUnits(tools.ActualWidth);
     if(w<=0||host.Tag!=grid||Steps.Count!=grid.Items.Count)return;
     var selected=Selection();
     bool any=selected.Length>0,many=selected.Length>1;
     foreach(var (b,name,detail) in labels){
       b.Content=w>=340?detail:name[..1];
       b.Padding=M(w<340?5:7,3);
     }
     add.Content=w>=298?"＋ 添加动作":"＋";
     // Counts vary with the plan. Never clip the add button or the menu to fit
     // an optional tool next to a long loop label.
     double Need(FrameworkElement item){
       item.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));return item.DesiredSize.Width;
     }
     double free=tools.ActualWidth-Need(add)-Need(more)-Need(zones)-4;
     if(free<0){
       foreach(var (b,name,_) in labels)b.Content=w<340?name[..1]:name;
       free=tools.ActualWidth-Need(add)-Need(more)-Need(zones)-4;
     }
     if(free<0){add.Content="＋";free=tools.ActualWidth-Need(add)-Need(more)-Need(zones)-4;}
     void Offer(Button item,bool available){
       Display(item,available);
       if(!available)return;
       var width=Need(item);
       if(width>free)Display(item,false);else free-=width;
     }
     Offer(loop,w>=418);
     Offer(analyze,w>=395&&!InLesson);
     Offer(video,w>=518&&!InLesson);
     hint.Text=w<365?"双击编辑　拖动排序":"双击编辑　拖动排序　Shift 选段　Shift+D 复制";
     Display(hint,!any&&w>=250);Display(selectionTools,any);
     Display(edit,!many);Display(insert,w>=300);Display(history,w>=260);Display(transfer,w>=436);
     Display(order,!any||w>=(many?291:352));
     order.Text=!any?$"共 {Steps.Count} 步":many?$"已选 {selected.Length} 步":$"第 {selected[0]+1} 步";
     up.IsEnabled=any&&selected[0]>0;down.IsEnabled=any&&selected[^1]+1<Steps.Count;
     copy.IsEnabled=Steps.Count+selected.Length<=MaxActionSteps;
     if(any){
       copy.ToolTip=copy.IsEnabled?$"复制到第 {selected[^1]+1} 步后，归入{Areas[Zone(Steps[selected[^1]])]}　Shift + D":$"复制后会超过 {MaxActionSteps} 步上限";
       ToolTipService.SetShowOnDisabled(copy,true);
     }
     transfer.IsEnabled=any&&PlaceSteps(selected,new(InsertAt(zone),zone),false).Allowed;
   }
   grid.PreviewMouseRightButtonDown+=(_,e)=>{
     if(FromCount(e.OriginalSource)||ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is not DataGridRow row)return;
     if(!row.IsSelected)grid.SelectedIndex=row.GetIndex();
     e.Handled=true;
   };
   grid.MouseRightButtonUp+=(_,e)=>{
     if(FromCount(e.OriginalSource)||ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is not DataGridRow row)return;
     e.Handled=true;OpenActions(row);
   };
   grid.PreviewKeyDown+=(_,e)=>{
     if(e.Handled||FromCount(e.OriginalSource)||WorkspaceParent<ButtonBase>(e.OriginalSource as DependencyObject)!=null)return;
     var key=e.Key==Key.System?e.SystemKey:e.Key;
     var mods=Keyboard.Modifiers;
     Action act=(key,mods) switch{
       (Key.Apps,ModifierKeys.None)=>()=>OpenActions(null),
       (Key.D,ModifierKeys.Shift or ModifierKeys.Control)=>Copy,
       (Key.Up,ModifierKeys.Alt)=>()=>Shift(-1),
       (Key.Down,ModifierKeys.Alt)=>()=>Shift(1),
       (Key.Insert,ModifierKeys.None)=>Insert,
       (Key.F2 or Key.Enter,ModifierKeys.None) when grid.SelectedItems.Count==1=>Edit,
       (Key.Delete,ModifierKeys.None)=>Remove,
       _=>null
     };
     if(act==null)return;
     e.Handled=true;if(!e.IsRepeat||mods==ModifierKeys.Alt)act();
   };
   grid.SelectionChanged+=(_,_)=>Update();
   tools.SizeChanged+=(_,_)=>Update();
   tools.Loaded+=(_,_)=>Update();
   _=new StepDrag(this,host,grid,surface,labels.Select(pair=>pair.choice).ToArray(),message=>{
     Display(footer,message==null);Display(dragging,message!=null);dragging.Text=message??"";
   });
   return surface;
 }
}
