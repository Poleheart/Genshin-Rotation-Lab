using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Documents;

namespace Rotation;

partial class MainWin {
  sealed class LessonOutline(FrameworkElement target):Adorner(target) {
    internal Rect? Region {get;set;}
    protected override void OnRender(DrawingContext drawing){
      var border=new Rect(AdornedElement.RenderSize);
      if(Region.HasValue)border.Intersect(Region.Value);
      if(border.IsEmpty||border.Width<6||border.Height<6)return;
      border.Inflate(-1.5,-1.5);
      drawing.DrawRoundedRectangle(null,new Pen(B(Green),2.5),border,4,4);
    }
  }

  internal sealed partial class LessonCoach {
    readonly Border practice=Block(null,Back,6);
    readonly Grid body=new();
    readonly Grid layers=new();
    readonly ScrollViewer workingArea=new(){CanContentScroll=false,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
      VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch,
      VerticalContentAlignment=VerticalAlignment.Stretch,Focusable=false};
    readonly Border sidebar=Block(null,PanelBg,10);
    readonly Border mask=Block(null,Back,15);
    readonly TextBlock heading=LessonText("",Blue,12,true),stepTitle=LessonText("",White,19,true),
      goal=LessonText(""),verdict=LessonText("",Dim,13),feedback=LessonText("",Gold,12),
      hintText=LessonText("",Blue,13),anchorStatus=LessonText("",Dim,11),miniTitle=T("",White,13,true);
    readonly TextBlock pauseFeedback=LessonText("",Gold,12);
    readonly ProgressBar progress=new(){Minimum=0,Height=4,Margin=M(5,6),Foreground=B(Green),Background=B(Line)};
    readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(300)};
    readonly StackPanel cards=Col();
    LessonOutline marker;
    AdornerLayer layer;
    FrameworkElement target;
    UIElement resumeFocus;
    ScrollViewer scroll;
    Button next,prev,skip,tryAgain,demo,hint,locate,manual,showSteps,miniNext,miniLocate;
    Border mini;
    bool collapsed,narrow,highlight;
    internal FrameworkElement ActiveTarget=>target;
    internal string CurrentMessage=>verdict.Text;
    internal bool CanNext=>next?.IsEnabled==true;
    internal bool StepsCollapsed=>collapsed;
    internal bool HasMarker=>marker!=null;
    internal bool CanSaveAxis=>Lab.Data["hasAxis"]==null||Lab.Data["hasAxis"].Yes();
    void OfferAxisCopy(Panel actions){
      if(!CanSaveAxis)return;
      var name=DemoMode?"另存演示轴…":"另存练习轴…";
      actions.Children.Add(LessonName(Btn(name,host.SavePlan),name,"copy"));
    }
    internal void Shell(){
      host.Content=null;
      progress.Maximum=course.Steps.Length;
      progress.IsHitTestVisible=false;
      Button Command(string text,string id,Action run,bool accent=false){
        var b=LessonName(Btn(text,run,accent),text,id);
        b.MinHeight=30;b.Padding=M(9,5);
        if(id is "next" or "compact.next" or "back" or "skip")b.PreviewMouseLeftButtonDown+=(_,e)=>{if(e.ClickCount>1)e.Handled=true;};
        return b;
      }
      next=Command("下一步","next",()=>Next(),true);
      prev=Command("上一步","back",()=>BackTo(Lab.Index-1));
      skip=Command("跳过","skip",()=>Next(true));
      tryAgain=Command("重试","retry",Retry);
      hint=Command("看提示","hint",HintStep);
      demo=Command("看演示","demo",()=>_=Demo());
      locate=Command("带我过去","locate",Locate);
      manual=Command("本步手册","manual",()=>host.OpenLessonManual(Lab.Step));
      manual.ToolTip="点击查看本步说明。指向源图节点、端口或诊断时按 F1，可直接查对应条目。";
      showSteps=Command("收起步骤","toggle",()=>ToggleSteps(!collapsed));
      var pointer=Ui.Check("高亮",highlight,b=>{highlight=b;RefreshMarker();});
      var back=Command("返回我的工作区","leave",Pause);
      var pause=Command("暂停  Esc","pause",Pause);
      var controls=Wrap(showSteps,pointer,pause,back);
      var headerLabel=T(course.Title,White,14,true);
      var headline=Docked(headerLabel,left:T("练习中",Green,14,true),right:controls);
      headline.SizeChanged+=(_,e)=>{
        headerLabel.Visibility=e.NewSize.Width<570?Visibility.Collapsed:Visibility.Visible;
        pointer.Visibility=e.NewSize.Width<460?Visibility.Collapsed:Visibility.Visible;
        pause.Visibility=e.NewSize.Width<365?Visibility.Collapsed:Visibility.Visible;
      };
      var top=Block(headline,Bar,5);
      miniNext=Command("下一步","compact.next",()=>{if(Finished)ToggleSteps(false);else if(DemoMode)ReturnDemo();else Next();},true);
      miniLocate=Command("定位","compact.locate",Locate);
      mini=Block(Docked(miniTitle,right:Row(miniLocate,miniNext)),Bar,4);
      scroll=Scroll(cards);
      sidebar.Child=scroll;
      sidebar.BorderBrush=B(Line);sidebar.BorderThickness=new(1,0,0,0);
      body.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
      body.ColumnDefinitions.Add(new(){Width=new(312)});
      workingArea.Content=new AdornerDecorator{Child=practice};
      workingArea.SizeChanged+=(_,e)=>{
        bool shortView=e.NewSize.Height<444,smallView=e.NewSize.Width<610;
        practice.MinWidth=smallView?610:0;
        practice.MinHeight=shortView?444:0;
        workingArea.HorizontalScrollBarVisibility=smallView?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        workingArea.VerticalScrollBarVisibility=shortView?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
      };
      Place(body,workingArea,0);
      Place(body,sidebar,1);
      var page=Docked(body,top,mini);
      layers.Children.Add(page);layers.Children.Add(mask);
      mask.Visibility=Visibility.Collapsed;
      host.Content=layers;
      layers.SizeChanged+=Resize;
      practice.GotKeyboardFocus+=(_,_)=>{
        if(narrow&&!collapsed&&!Finished&&!DemoMode)ToggleSteps(true);
      };
      SetLayout(host.ActualWidth<930||host.ActualHeight<515);
      timer.Tick+=(_,_)=>{
        if(Closed||Paused||Finished||Lab==null||reloading||!host.IsVisible)return;
        RefreshMarker();
      };
      timer.Start();
      AutomationProperties.SetLiveSetting(verdict,AutomationLiveSetting.Polite);
      AutomationProperties.SetLiveSetting(feedback,AutomationLiveSetting.Polite);
    }
    void Resize(object sender,SizeChangedEventArgs e){
      bool small=e.NewSize.Width<930||e.NewSize.Height<515;
      if(small!=narrow)SetLayout(small);
    }
    void SetLayout(bool small){
      narrow=small;
      ToggleSteps(small&&!Finished&&!DemoMode);
    }
    internal void ToggleSteps(bool off){
      collapsed=off;
      body.ColumnDefinitions[1].Width=new(off||narrow?0:312);
      Grid.SetColumn(sidebar,narrow?0:1);
      sidebar.HorizontalAlignment=narrow?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
      sidebar.Width=narrow?318:double.NaN;
      sidebar.Visibility=off?Visibility.Collapsed:Visibility.Visible;
      mini.Visibility=off?Visibility.Visible:Visibility.Collapsed;
      string title=off?"展开步骤":"收起步骤";
      showSteps.Content=title;
      AutomationProperties.SetName(showSteps,title);
      RefreshMarker();
    }
    internal void RenderCard(){
      ClearMarker();
      if(Lab==null)return;
      foreach(var el in new FrameworkElement[]{heading,progress,stepTitle,goal,verdict,anchorStatus,locate,hint,manual,hintText,demo,tryAgain,skip,prev,next,feedback}){
        if(el.Parent is Panel old)old.Children.Remove(el);
        else if(el.Parent is Decorator owner)owner.Child=null;
      }
      cards.Children.Clear();feedback.Text="";pauseFeedback.Text="";
      hintText.Visibility=Visibility.Collapsed;hintText.Text="";
      scroll.ScrollToTop();
      progress.Value=Finished?course.Steps.Length:Lab.Index+1;
      string path=course.Route+"    ·    "+(Lab.Index+1).ToString("00")+" / "+course.Steps.Length.ToString("00");
      heading.Text=DemoMode?"演示副本    /    "+path:path;
      stepTitle.Text=Lab.Step.Title;goal.Text=Lab.Step.Goal;
      var title=Col(heading,progress,stepTitle);
      cards.Children.Add(title);
      if(Finished){
        ToggleSteps(false);
        stepTitle.Text=save.Complete(course)?"本课已完成":"练习回顾";
        heading.Text=course.Route+"    /    "+course.Title;
        cards.Children.Add(LessonText("完成 "+save.Earned(course)+" / "+course.Steps.Length+" 步",Green,15,true));
        var text=course.Finish?.Invoke(Lab);
        if(!string.IsNullOrWhiteSpace(text))cards.Children.Add(LessonText(text));
        if(!save.Complete(course))cards.Children.Add(LessonText("演示和跳过的步骤未计入完成。选择下方检查点重新挑战。",Gold,12));
        for(int i=0;i<course.Steps.Length;i++){
          var step=course.Steps[i];int index=i;
          var repeat=Btn("",()=>BackTo(index));
          repeat.Content=LessonText(step.Title+"    "+save.Status(step.Id),White,12);
          repeat.HorizontalContentAlignment=HorizontalAlignment.Left;
          repeat.IsEnabled=save.Starts.ContainsKey(step.Id);
          cards.Children.Add(LessonName(repeat,step.Title+" 重新挑战"));
        }
        var done=Wrap();OfferAxisCopy(done);
        done.Children.Add(Btn("返回工作区",()=>Leave(record),true));
        cards.Children.Add(done);
        cards.Children.Add(feedback);
        miniTitle.Text=stepTitle.Text;miniLocate.Visibility=Visibility.Collapsed;
        miniNext.Content="展开回顾";miniNext.IsEnabled=true;
        return;
      }
      cards.Children.Add(goal);
      cards.Children.Add(Block(verdict,Bar,5));
      cards.Children.Add(anchorStatus);
      cards.Children.Add(Wrap(locate,hint,manual));
      cards.Children.Add(hintText);
      if(DemoMode){
        ToggleSteps(false);
        cards.Children.Add(LessonText("正在查看独立演示。返回后保留演示前的操作，完成记录不变。",Gold,12));
        cards.Children.Add(Wrap(Btn("回到我的练习",ReturnDemo,true)));
      }else{
        next.Content=Lab.Index==course.Steps.Length-1?"完成并回顾":"下一步";
        AutomationProperties.SetName(next,next.Content.ToString());
        demo.Visibility=Lab.Step.Demo==null?Visibility.Collapsed:Visibility.Visible;
        cards.Children.Add(Wrap(demo,tryAgain,skip));
        cards.Children.Add(Wrap(prev,next));
      }
      cards.Children.Add(feedback);
      cards.Children.Add(LessonText(record?"完成一步后自动保存检查点。":"进度记录已关闭，退出后不会保存。",Dim,11));
      miniLocate.Visibility=Visibility.Visible;
      miniNext.Content=DemoMode?"回到练习":next.Content;
      UpdateVerdict();
    }
    void Notice(string text){feedback.Text=text??"";pauseFeedback.Text=feedback.Text;}
    internal void UpdateVerdict(){
      if(Closed||Paused||Finished||Lab==null)return;
      var state=Check();
      verdict.Foreground=B(state.Done?Green:White);
      string label=(state.Done?"已达成    ":"")+state.Message;
      if(verdict.Text!=label){
        verdict.Text=label;
        if(AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
          UIElementAutomationPeer.FromElement(verdict)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
      }
      next.IsEnabled=!DemoMode&&state.Done&&!Busy;
      skip.IsEnabled=tryAgain.IsEnabled=demo.IsEnabled=!Busy;
      prev.IsEnabled=!Busy&&Lab.Index>0&&save.Starts.ContainsKey(course.Steps[Lab.Index-1].Id);
      miniNext.IsEnabled=DemoMode?!Busy:next.IsEnabled;
      miniTitle.Text=(Lab.Index+1)+"/"+course.Steps.Length+"   "+Lab.Step.Title+"    ·    "+verdict.Text;
      miniTitle.ToolTip=Lab.Step.Goal+"\n"+verdict.Text;
      RefreshMarker();
    }
    void ClearMarker(){
      if(marker!=null&&layer!=null)layer.Remove(marker);
      marker=null;layer=null;target=null;
    }
    static Rect? ClipToView(FrameworkElement element,Rect? requested){
      if(element?.IsVisible!=true||element.ActualWidth<=0||element.ActualHeight<=0)return Rect.Empty;
      var full=new Rect(element.RenderSize);
      var visible=requested??full;
      visible.Intersect(full);
      // A row may still be realized after the user scrolls past it.
      for(var ancestor=VisualTreeHelper.GetParent(element);ancestor is Visual;ancestor=VisualTreeHelper.GetParent(ancestor)){
        if(ancestor is not FrameworkElement container||(!container.ClipToBounds&&container is not ScrollContentPresenter))continue;
        var toLocal=element.TransformToAncestor(container).Inverse;
        if(toLocal==null)return Rect.Empty;
        visible.Intersect(toLocal.TransformBounds(new Rect(container.RenderSize)));
        if(visible.IsEmpty)return Rect.Empty;
      }
      return visible==full?null:visible;
    }
    void RefreshMarker(){
      if(Lab==null||Paused||Finished||Closed){ClearMarker();return;}
      string id=Lab.Step.Anchor??Lab.Step.Id;
      var (element,requested)=Lab.Location(id);
      bool canReveal=Lab.Step.Locate!=null||Lab.CanReveal(id)||id.StartsWith("editor.",StringComparison.Ordinal);
      locate.IsEnabled=miniLocate.IsEnabled=element!=null||canReveal;
      var bounds=ClipToView(element,requested);
      bool available=bounds?.IsEmpty!=true;
      anchorStatus.Text=available?(!element.IsEnabled?"当前控件不可用，请检查前置步骤。":""):
        canReveal?"需要展开或切换区域，可点「带我过去」。":"按步骤说明完成操作，或打开提示查找入口。";
      anchorStatus.Visibility=anchorStatus.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
      bool editing=available&&element.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBoxBase;
      var adorn=available&&highlight&&!editing?AdornerLayer.GetAdornerLayer(element):null;
      if(target==element&&layer==adorn){
        if(marker!=null&&marker.Region!=bounds){marker.Region=bounds;marker.InvalidateVisual();}
        return;
      }
      ClearMarker();
      target=element;
      if(adorn==null)return;
      layer=adorn;marker=new LessonOutline(target){IsHitTestVisible=false,Focusable=false,Region=bounds};
      layer.Add(marker);
    }
    internal void Locate(){
      if(Closed||Paused||Finished||Lab==null)return;
      var last=Lab;
      var ticket=epoch;
      if(narrow)ToggleSteps(true);
      Lab.Step.Locate?.Invoke(Lab);
      var anchor=Lab.Step.Anchor??Lab.Step.Id;
      if(!Lab.Reveal(anchor)&&Lab.Step.Locate==null&&!Lab.Anchors.ContainsKey(anchor))host.RevealLessonEditor(anchor);
      host.Dispatcher.InvokeAsync(()=>{
        if(Closed||Paused||Finished||Lab!=last||ticket!=epoch)return;
        RefreshMarker();
        var (control,rect)=Lab.Location(anchor);
        if(control?.IsVisible==true&&rect?.IsEmpty!=true){
          if(rect is {IsEmpty:false} region)control.BringIntoView(region);
          else control.BringIntoView();
          if(control.Focusable&&control.IsEnabled&&control is not TabItem)control.Focus();
        }else Notice("当前视图里没有找到目标。请恢复检查点或查看提示。");
      },DispatcherPriority.Loaded);
    }
    void ShowPause(){
      if(pauseFeedback.Parent is Panel old)old.Children.Remove(pauseFeedback);
      pauseFeedback.Text="";
      resumeFocus=Keyboard.FocusedElement as UIElement;
      var resume=Btn("继续练习",Continue,true);
      var controls=Wrap(resume,Btn("重试检查点",()=>{
          if(Busy){Notice("请等待后台检查停止后再重试。");return;}
          Continue();Retry();
        }));
      OfferAxisCopy(controls);
      var modal=Col(LessonText("已暂停",Green,18,true),LessonText(course.Title+"    /    "+Lab.Step.Title,White,14,true),
        LessonText(record?"可以保存进度，稍后从课程目录继续。已完成步骤有单独的检查点。":"进度记录已关闭。退出后不会保留本次练习。",Dim),
        controls);
      var exit=Wrap();
      if(record)exit.Children.Add(Btn("保存进度并返回",()=>Leave(true),true));
      exit.Children.Add(Btn(record?"放弃未保存改动并返回":"返回我的工作区",()=>Leave(false)));
      modal.Children.Add(exit);modal.Children.Add(pauseFeedback);
      modal.MaxWidth=560;modal.VerticalAlignment=VerticalAlignment.Center;
      mask.Child=Scroll(Block(modal,PanelBg,20));mask.Visibility=Visibility.Visible;
      if(body.Parent is Panel page)page.IsEnabled=false;
      mask.Focusable=true;
      if(!resume.Focus())mask.Focus();
    }
    internal bool Handle(KeyEventArgs e){
      if(Closed||Lab==null)return false;
      if(e.Key is Key.ImeProcessed or Key.DeadCharProcessed)return true;
      if(Mouse.Captured!=null&&!Paused&&e.Key==Key.Escape)return Lab.Workspace?.IsVisible!=true;
      if(e.Key==Key.Escape&&Keyboard.Modifiers==ModifierKeys.None){
        if(Keyboard.FocusedElement is ComboBox{IsDropDownOpen:true})return true;
        for(var node=Keyboard.FocusedElement as DependencyObject;node is Visual;node=VisualTreeHelper.GetParent(node)){
          if(node is NumericField{Editing:true})return true;
          if(node is ComboBox{IsDropDownOpen:true})return true;
        }
        if(Paused)Continue();else Pause();
        return e.Handled=true;
      }
      if(Paused)return true;
      if(e.IsRepeat&&e.Key==Key.Enter&&Keyboard.FocusedElement is Button b&&(b==next||b==prev||b==skip||b==miniNext))return e.Handled=true;
      if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.None){
        host.OpenLessonManual(Lab.Step,context:true);return e.Handled=true;
      }
      if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&Lab.RunAction!=null){
        if(!Busy)Lab.RunAction();
        return e.Handled=true;
      }
      return Lab.Workspace?.IsVisible!=true;
    }
  }
}
