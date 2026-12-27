namespace Rotation;

// A drag previews the value locally and commits one change on release.
sealed class NumericField:Grid {
 readonly TextBlock display=T("",White,13);
 readonly TextBlock minus=T("◀",Dim,9),plus=T("▶",Dim,9);
 readonly TextBox input=Box();
 readonly Action<string> changed;
 readonly bool integer,optional;
 readonly double minimum,step,speed;
 public double Maximum;
 public Func<double> DefaultValue;
 public Action<double> Preview;
 public Action Accepted;
 public Action Typed;
 string value;
 public string Text {get=>value;set{this.value=value;display.Text=value;}}
 public bool Editing=>input.Visibility==Visibility.Visible;
 internal bool Interacting=>held||Editing;
 bool held,dragging,doubleClick;
 double down,last,delta,origin;
 double Initial()=>double.TryParse(value,CultureInfo.InvariantCulture,out var n)?n:DefaultValue?.Invoke()??0;
 string Format(double n)=>Math.Clamp(integer?Math.Round(n,MidpointRounding.AwayFromZero):n,minimum,Maximum).ToString(integer?"0":n!=0&&Math.Abs(n)<1e-9?"G9":"0.#########",CultureInfo.InvariantCulture);
 public NumericField(string initial,double min,double max,bool whole=true,Action<string> onChange=null,double width=double.NaN,bool allowEmpty=false,double dragScale=1){
   minimum=min;Maximum=max;integer=whole;step=whole?1:.1;speed=dragScale;optional=allowEmpty;changed=onChange;
   Text=initial;Width=width;MinHeight=27;MinWidth=57;Margin=M(3,2);Focusable=true;Cursor=Cursors.SizeWE;
   Background=B("#3D424A");ToolTip="左右拖动调值，Shift 精调，Ctrl 吸附整档。点两侧微调，点中间输入。Enter 确认，Esc 取消。";
   display.HorizontalAlignment=HorizontalAlignment.Stretch;display.TextAlignment=TextAlignment.Center;display.Margin=M(14,2);
   minus.HorizontalAlignment=HorizontalAlignment.Left;plus.HorizontalAlignment=HorizontalAlignment.Right;
   minus.Cursor=plus.Cursor=Cursors.Hand;
   input.TextAlignment=TextAlignment.Center;input.Margin=M(0,0);input.Visibility=Visibility.Collapsed;input.Cursor=Cursors.IBeam;input.IsTabStop=false;
   foreach(var el in new UIElement[]{display,minus,plus,input})Children.Add(el);
   MouseEnter+=(_,_)=>Background=B("#505760");
   MouseLeave+=(_,_)=>Background=B("#3D424A");
   PreviewMouseLeftButtonDown+=(_,e)=>{
     if(Editing)return;
     Focus();doubleClick=e.ClickCount>1;Begin(e.GetPosition(this).X);CaptureMouse();e.Handled=true;
   };
   MouseMove+=(_,e)=>{if(held)Drag(e.GetPosition(this).X,Keyboard.Modifiers);};
   PreviewMouseLeftButtonUp+=(_,e)=>{
     if(!held)return;
     var x=e.GetPosition(this).X;Drag(x,Keyboard.Modifiers);Finish(x,ActualWidth,doubleClick);e.Handled=true;
   };
   LostMouseCapture+=(_,_)=>{if(held)Cancel();};
   PreviewMouseRightButtonDown+=(_,e)=>{if(held){Cancel();e.Handled=true;}};
   input.LostKeyboardFocus+=(_,_)=>{if(Editing)CommitInput();};
   PreviewKeyDown+=(_,e)=>{
     if(e.Key==Key.Escape&&(Editing||held)){Cancel();Focus();e.Handled=true;return;}
     if(held)return;
     if(Editing){
       if(e.Key==Key.Enter){bool valid=CommitInput();Focus();if(valid)Accepted?.Invoke();e.Handled=true;}
       return;
     }
     if(e.Key==Key.Enter||e.Key==Key.F2){StartInput();e.Handled=true;}
     if(e.Key is Key.Left or Key.Down or Key.Right or Key.Up){
       SetValueText(Format(Initial()+(e.Key is Key.Left or Key.Down?-step:step)));e.Handled=true;
     }
   };
   PreviewTextInput+=(_,e)=>{if(!Editing&&!held&&e.Text.Length>0&&"0123456789.-".Contains(e.Text)){StartInput();input.Text=e.Text;input.CaretIndex=e.Text.Length;e.Handled=true;}};
 }
 internal NumericField Compact(){
   MinHeight=18;Height=20;Margin=new Thickness(0);
   display.FontSize=input.FontSize=11;display.Margin=new Thickness(13,0,13,0);
   input.MinHeight=18;input.Padding=new Thickness(2,0,2,0);input.VerticalContentAlignment=VerticalAlignment.Center;
   minus.FontSize=plus.FontSize=8;minus.Margin=plus.Margin=new Thickness(2,0,2,0);
   return this;
 }
 public void SetValueText(string s){
   if(value==s){display.Text=value;return;}
   Text=s;changed?.Invoke(s);
 }
 internal void Begin(double x){down=last=x;held=true;dragging=false;origin=Initial();delta=0;}
 internal void Drag(double x,ModifierKeys modifiers){
   if(!held||!dragging&&Math.Abs(x-down)<4)return;
   dragging=true;
   var slow=modifiers.HasFlag(ModifierKeys.Shift);
   double factor=(slow?(speed>1?1:.1)*Preferences.Current.Number("input.fine")/10d:speed)*Preferences.Current.Number("input.speed")/100d;
   delta+=((x-last)/6)*step*factor;last=x;
   var grid=modifiers.HasFlag(ModifierKeys.Control)?step*10*factor:integer?1:slow?.01:.1;
   var v=origin+delta;
   if(modifiers.HasFlag(ModifierKeys.Control))v=Math.Round(v/grid)*grid;
   else v=origin+Math.Round(delta/grid)*grid;
   var next=Format(v);
   if(next!=display.Text){display.Text=next;Preview?.Invoke(double.Parse(next,CultureInfo.InvariantCulture));}
 }
 internal void Finish(double x,double width,bool twice=false){
   if(!held)return;
   held=false;if(IsMouseCaptured)ReleaseMouseCapture();
   if(dragging){SetValueText(display.Text);return;}
   if(x<16||x>width-16){SetValueText(Format(origin+(x<16?-step:step)));return;}
   if(twice||Preferences.Current.Flag("input.click"))StartInput();
 }
 internal void StartInput(){
   input.Visibility=Visibility.Visible;input.Text=Text;input.Focus();input.SelectAll();
 }
 internal void Cancel(){
   if(held&&dragging)Preview?.Invoke(origin);
   held=false;if(IsMouseCaptured)ReleaseMouseCapture();display.Text=value;input.Visibility=Visibility.Collapsed;
 }
 // Changing workspaces must not dismiss an invalid or unfinished value.
 internal bool CommitWorkspaceInput(){
   if(!Editing)return !held;
   var raw=input.Text.Trim();
   if(!(optional&&raw=="")&&(!double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)
       ||!double.IsFinite(n)||integer&&Math.Truncate(n)!=n||n<minimum||n>Maximum)){
     input.Focus();input.SelectAll();return false;
   }
   return CommitInput();
 }
 public bool CommitInput(){
   if(!Editing)return true;
   var raw=input.Text.Trim();input.Visibility=Visibility.Collapsed;
   if(optional&&raw==""){SetValueText("");return true;}
   if(!double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||integer&&Math.Truncate(n)!=n){
     display.Text=value;System.Media.SystemSounds.Beep.Play();return false;
   }
   SetValueText(Format(n));Typed?.Invoke();return true;
 }
}
