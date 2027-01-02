namespace Rotation;

partial class MainWin {
 sealed partial class BattlefieldPane:Grid {
   readonly MainWin w;
   internal readonly BattlefieldSettings settings;
   internal readonly BattleMap map;
   internal readonly BattlefieldStrip strip=new();
   readonly Grid viewport=new(){ClipToBounds=true};
   readonly Border header=new(){Background=B("#262B32")},footer=new(){Background=B("#242A31")};
   readonly Border inspector=new(){Background=B("#20262E"),BorderBrush=B(Line),BorderThickness=new(1,0,0,0)};
   readonly TextBlock stamp=T("",Green,12,true),time=T("",Dim,12),position=T("",Dim,11),count=T("",Dim,11);
   readonly NumericField frame;
   readonly Button play,follow,ruler,details,prev,next,fit,layers;
   readonly ComboBox speed;
   // A 16 ms Windows timer can be rounded up to two system ticks. Sample
   // more often and only redraw on a change of simulation frame.
   readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(8)};
   readonly Stopwatch clock=new();
   int startFrame;
   bool driving;
   internal bool Playing=>timer.IsEnabled;
   static readonly double[] Rates=[.125,.25,.5,1,2,4];
   FieldScene scene;
   const string ActiveBg="#335D82",Idle="#303740";
   static Button Tool(string title,Action act,string tip=null){
     var b=Btn(title,act,false,tip);
     b.Background=B(Idle);b.MinHeight=25;b.MinWidth=26;b.Padding=M(7,3);b.Margin=M(1,1);b.FontSize=12;
     return b;
   }
   static void Light(Button b,bool on){b.Background=B(on?ActiveBg:Idle);b.Foreground=B(on?White:"#D3DBE5");}
   static void Place(Grid grid,UIElement child,int row,int col=0,int span=1){
     SetRow(child,row);SetColumn(child,col);SetColumnSpan(child,span);grid.Children.Add(child);
   }
   internal BattlefieldPane(MainWin owner,BattlefieldSettings options){
     w=owner;settings=options;ClipToBounds=true;Background=B("#171D25");
     if(!Rates.Contains(options.Speed))options.Speed=1;
     if(options.Hold is not (0 or 6 or 12 or 24 or 60))options.Hold=12;
     map=new(options){Changed=Refresh,Pause=Pause,Save=Save,Inspect=Inspect,
       Readout=s=>position.Text=string.IsNullOrEmpty(s)?PointerHelp:s};
     strip.Jump=Go;
     frame=new("0",0,0,true,s=>Go(int.Parse(s)),80){Preview=n=>Go((int)n),Accepted=()=>map.Focus()};
     frame.PreviewMouseDown+=(_,_)=>Pause();
     play=Tool("▶",TogglePlay,"播放 / 暂停    空格");
     play.MinWidth=36;play.FontSize=14;
     speed=Pick(Rates.Select(v=>v.ToString("0.###")+"×"),Array.IndexOf(Rates,settings.Speed),i=>{
       settings.Speed=Rates[i];startFrame=map.Frame;if(Playing)clock.Restart();Save();
     },78);
     speed.FontSize=12;speed.ToolTip="回放速度，1× 每秒 60 个模拟帧";
     prev=Tool("上一判定",()=>Step(-1),"上一次攻击判定，包括未命中    ↑");
     next=Tool("下一判定",()=>Step(1),"下一次攻击判定，包括未命中    ↓");
     fit=Tool("全览",map.Fit,"适配全程对象位置    Home");
     follow=Tool("跟随",()=>map.SetFollow(!settings.Follow),"让前台角色保持在画面中心    F");
     ruler=Tool("测距",()=>map.SetMeasure(!map.Measuring),"在图中拖动测距，吸附对象中心。Alt 自由测量，Esc 清除    M");
     details=Tool("详情",ToggleInfo,"查看对象、领域和攻击判定    N");
     layers=Tool("图层 ▾",OpenLayers,"选择绘制内容和判定保留帧数");
     enigmaButton=Tool("元虚 ▾",OpenEnigmas,"查看萍末的元虚数量，定位生成与显化。圆环标记蓝图的主目标判定中心。");
     position.Text=PointerHelp;
     position.ToolTip="滚轮以鼠标位置缩放，中键或右键拖动平移。单击选择，重复单击轮选重叠对象。双击命中的对象查看伤害。按住 Shift 单击空地选取重叠的领域。";
     RowDefinitions.Add(new(){Height=GridLength.Auto});
     RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
     RowDefinitions.Add(new(){Height=GridLength.Auto});
     RowDefinitions.Add(new(){Height=GridLength.Auto});
     viewport.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
     viewport.ColumnDefinitions.Add(new(){Width=new(0)});
     Place(this,header,0);Place(this,viewport,1);Place(this,strip,2);Place(this,footer,3);
     Place(viewport,map,0);Place(viewport,inspector,0,1);
     BuildBars();BuildInspector();
     SizeChanged+=(_,_)=>ArrangeBar();
     Loaded+=(_,_)=>ArrangeBar();
     Unloaded+=(_,_)=>Pause();
     IsVisibleChanged+=(_,_)=>{if(!IsVisible)Pause();};
     timer.Tick+=(_,_)=>Advance(clock.Elapsed.TotalSeconds);
   }
   string PointerHelp=>map.Measuring?"拖动测距  ·  Alt 自由测量":"滚轮缩放  ·  拖动平移  ·  单击选取";
   void Save()=>w.SaveWorkspace();
   void ToggleInfo(){
     settings.Inspector=inspector.Visibility!=Visibility.Visible;
     ArrangeBar();Save();
   }
   void ArrangeBar(){
     double width=ActualWidth;
     bool info=settings.Inspector??width>=850;
     bool overlay=width<620;
     info&=width>=215&&ActualHeight>=180;
     inspector.Visibility=info?Visibility.Visible:Visibility.Collapsed;
     viewport.ColumnDefinitions[1].Width=new(info&&!overlay?Math.Clamp(width*.28,256,313):0);
     SetColumn(inspector,overlay?0:1);
     inspector.HorizontalAlignment=overlay?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
     inspector.Width=overlay?Math.Min(280,width):double.NaN;
     foreach(var (el,min) in responsive)
       el.Visibility=width>=min?Visibility.Visible:Visibility.Collapsed;
     header.Visibility=ActualHeight>=155?Visibility.Visible:Visibility.Collapsed;
     strip.Visibility=ActualHeight>=114?Visibility.Visible:Visibility.Collapsed;
     Refresh();
   }
   readonly List<(FrameworkElement el,double min)> responsive=[];
   void BuildBars(){
     var bar=Row();var controls=Row();
     void Add(StackPanel panel,FrameworkElement el,double min=0){
       panel.Children.Add(el);responsive.Add((el,min));
     }
     Add(bar,fit,147);Add(bar,follow,229);Add(bar,ruler,292);Add(bar,layers,109);Add(bar,details,215);
     Add(bar,Tool("适配范围",map.FitArea,"显示当前全部对象、领域和攻击范围    A"),473);
     Add(bar,Tool("布置…",()=>{Pause();w.EditFieldLayout();},"布置训练木桩或调整遭遇部件"),412);
     bar.Children.Add(enigmaButton);enigmaButton.Visibility=Visibility.Collapsed;
     Add(bar,count,786);
     var head=Docked(position,left:bar);head.Background=Brushes.Transparent;
     header.Child=head;header.Padding=M(3,2);
     Add(controls,prev,335);
     Add(controls,Tool("‹",()=>Go(map.Frame-1),"上一帧    ←"),235);
     Add(controls,play);
     Add(controls,Tool("›",()=>Go(map.Frame+1),"下一帧    →"),235);
     Add(controls,next,335);Add(controls,speed,425);
     Add(controls,T("帧",Dim,11),170);Add(controls,frame);Add(controls,stamp,564);
     var foot=Docked(time,left:controls);foot.Background=Brushes.Transparent;
     footer.Child=foot;footer.Padding=M(3,1);
     time.HorizontalAlignment=HorizontalAlignment.Right;
     position.HorizontalAlignment=HorizontalAlignment.Right;
   }

   internal void ShowResult(J data,int f,bool seek){
     if(scene?.Report!=data){
       Pause();scene=w.SceneFor(data);frame.Maximum=scene.End;
       stamp.ToolTip=$"时间轴样本 {scene.Sample} · 种子 {scene.Seed}\n共 {scene.Attacks.Length} 次判定，{scene.Tracks.Length} 条对象轨迹";
       ResetInspector();
     }else if(seek&&!driving)Pause();
     frame.Text=f.ToString();
     map.SetScene(scene,f);strip.Show(scene,f);
     Refresh();
   }
   internal void Refresh(){
     Light(follow,settings.Follow);Light(ruler,map.Measuring);Light(details,inspector.Visibility==Visibility.Visible);
     if(scene==null)return;
     int f=map.Frame;
     RefreshEnigmas();
     prev.IsEnabled=scene.Next(f,-1)>=0;next.IsEnabled=scene.Next(f,1)>=0;
     bool tail=map.Attack!=null&&map.Attack.F!=f;
     stamp.Text=$"/ {scene.End}   {f/60d:0.000} s";
     time.Text=scene.Cut is int cut?$"空间记录截至 F{cut-1}":scene.Invalid>0?$"已忽略 {scene.Invalid} 个无效位置":
       ActualWidth<564?(tail?"余迹 F"+map.Attack.F:$"{f/60d:0.000} s"):$"样本 {scene.Sample}   ·   {(tail?"余迹 F"+map.Attack.F:scene.At(f).Length+" 次判定")}";
     time.Foreground=B(scene.Cut!=null||scene.Invalid>0||tail?Gold:Dim);
     count.Text=map.VisibleObjects.Count(o=>o.Kind=="enemy")+" 敌人   "+map.VisibleObjects.Count(o=>o.Kind is not ("player" or "enemy"))+" 物件";
     if(!map.IsMouseOver)position.Text=PointerHelp;
     if(inspector.Visibility==Visibility.Visible)UpdateInspector();
   }
   internal void Go(int f){
     Pause();if(scene==null)return;
     w.Seek(Math.Clamp(f,0,scene.End));
   }
   internal void Step(int dir){
     Pause();if(scene==null)return;
     int f=scene.Next(map.Frame,dir);
     if(f>=0)Go(f);
   }
   internal void TogglePlay(){
     if(Playing||scene==null||scene.End==0){Pause();return;}
     if(map.Frame>=scene.End)Go(0);
     foreach(var area in w.workspace.Leaves())if(area.Live?.Content is BattlefieldPane other)other.Pause();
     startFrame=map.Frame;
     map.Focus();clock.Restart();timer.Start();
     play.Content="Ⅱ";Light(play,true);
   }
   // Use elapsed time. WPF can coalesce redraws when a timeline and several
   // large tables share the screen. Frame stepping stays exact when paused.
   internal void Advance(double seconds){
     if(!Playing)return;
     if(!IsVisible||w.busy||!ReferenceEquals(scene.Report,w.result)){Pause();return;}
     int f=Math.Min(scene.End,startFrame+(int)Math.Floor(seconds*60*settings.Speed));
     if(f>map.Frame){
       driving=true;
       try{w.Seek(f);}finally{driving=false;}
     }
     if(f>=scene.End)Pause();
   }
   internal void Pause(){
     if(!Playing)return;
     timer.Stop();clock.Reset();Light(play,false);play.Content="▶";
   }
   void Inspect(Hit h){Pause();w.InspectHit(h);}
   internal bool HandleKey(KeyEventArgs e){
     if(e.Handled||Keyboard.Modifiers!=ModifierKeys.None||Keyboard.FocusedElement is TextBoxBase or ComboBox)return false;
     if(Keyboard.FocusedElement is NumericField&&e.Key is Key.Left or Key.Right)return false;
     switch(e.Key){
       case Key.Space:TogglePlay();break;
       case Key.Up:Step(-1);break;
       case Key.Down:Step(1);break;
       case Key.Home:map.Fit();break;
       case Key.A:map.FitArea();break;
       case Key.F:map.SetFollow(!settings.Follow);break;
       case Key.M:map.SetMeasure(!map.Measuring);break;
       case Key.S:ToggleSolo();break;
       case Key.PageUp:Cycle(-1);break;
       case Key.PageDown:Cycle(1);break;
       case Key.N:if(!e.IsRepeat)ToggleInfo();break;
       case Key.Escape:Pause();map.Clear();break;
       default:return false;
     }
     e.Handled=true;return true;
   }
   internal void ToggleSolo(){settings.Solo=!settings.Solo;ChangeLayers();}
   internal void Cycle(int direction){
     Pause();
     if(map.Batch.Length<2)return;
     int n=map.Batch.Length;
     map.FocusAttack(map.Batch[(Array.IndexOf(map.Batch,map.Attack)+direction+n)%n]);
   }
   internal void ChangeLayers(){
     if(scene!=null)map.SetScene(scene,map.Frame);
     Save();Refresh();
   }
   void OpenLayers(){
     var popup=new ContextMenu{PlacementTarget=layers,Placement=PlacementMode.Bottom};
     void Option(string title,bool on,Action<bool> put){
       var item=new MenuItem{Header=title,IsCheckable=true,IsChecked=on,StaysOpenOnClick=true};
       item.Click+=(_,_)=>{put(item.IsChecked);ChangeLayers();};popup.Items.Add(item);
     }
     Option("网格与坐标轴",settings.Grid,x=>settings.Grid=x);
     Option("碰撞体",settings.Bodies,x=>settings.Bodies=x);
     Option("角色与敌人朝向",settings.Facing,x=>settings.Facing=x);
     Option("名称",settings.Names,x=>settings.Names=x);
     Option("元素附着",settings.Aura,x=>settings.Aura=x);
     Option("移动轨迹 · 最近 90 帧",settings.Trails,x=>settings.Trails=x);
     popup.Items.Add(new Separator());
     Option("召唤物、元虚、草原核与岩造物",settings.Objects,x=>settings.Objects=x);
     Option("领域与索敌范围",settings.Fields,x=>settings.Fields=x);
     Option("敌人行动、预警与危险区域",settings.Threats,x=>settings.Threats=x);
     Option("攻击判定",settings.Attacks,x=>settings.Attacks=x);
     Option("只看选中的判定    S",settings.Solo,x=>settings.Solo=x);
     Option("命中数值与反应",settings.Damage,x=>settings.Damage=x);
     var history=new MenuItem{Header="判定保留时间"};
     foreach(int hold in new[]{0,6,12,24,60}){
       var item=new MenuItem{Header=hold==0?"仅当前帧":$"保留 {hold} 帧",IsCheckable=true,IsChecked=settings.Hold==hold};
       item.Click+=(_,_)=>{settings.Hold=hold;ChangeLayers();};
       history.Items.Add(item);
     }
     popup.Items.Add(history);
     void Command(string name,Action run){
       var item=new MenuItem{Header=name};item.Click+=(_,_)=>run();popup.Items.Add(item);
     }
     popup.Items.Add(new Separator());
     Command("布置木桩或遭遇部件…",()=>{Pause();w.EditFieldLayout();});
     Command("适配当前范围    A",map.FitArea);
     Command("测距    M",()=>map.SetMeasure(!map.Measuring));
     Command("导出本帧 JSON",()=>{Pause();w.ExportFrame();});
     Command("图例与快捷键",()=>{
       Pause();
       w.Info("二维战场 · 图例与快捷键",
         "前台角色用箭头表示，敌人按目标编号显示。轮廓圆是引擎的碰撞体，绿色虚线标出领域，召唤物的虚线表示作用范围。\n\n"+
         "青色点线表示已记录的瞄准指示区，元素色实线表示当帧攻击范围，四角标记是命中时的位置。点击「逐目标判定」查看中心距、边缘距离及去重原因。未命中也会留下判定记录。标为「余迹 F…」的图形来自更早的一帧，可在「图层 → 判定保留时间」切换为「仅当前帧」。\n\n"+
         "空格播放或暂停，← → 逐帧，Shift 加左右键跨一秒。↑ ↓ 在判定间跳转，拖动底部时间轴时按住 Shift 吸附。\n\n"+
         "滚轮缩放，拖动画面平移。Home 全览，A 适配范围，F 跟随前台，N 展开详情。M 拖动测距，Alt 取消吸附，Esc 清除。\n\n"+
         "单击对象或名称查看详情。重复单击轮选，Shift 单击范围空白处优先选领域。双击命中对象查看逐击伤害。PageUp / PageDown 切换同帧判定，S 只看选中判定。");
     });
     popup.IsOpen=true;
   }
 }
}
