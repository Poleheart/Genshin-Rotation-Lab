namespace Rotation;
partial class MainWin {
 sealed class AddPanel:Border {
   public Action Refresh,PickReturn;
   public Func<GuideFocus> Guide;
   public Action<J,int> Prepare;
   public WrapPanel Member,Skill,Section,Place,Combo;
   public NumericField Count;
   public TextBox Parameters;
   public StackPanel ArgumentHints;
   public Button Submit,SubmitNext;
 }
 IEnumerable<AddPanel> AddPanels()=>workspace.Leaves().Select(a=>a.Live?.Content).OfType<AddPanel>();
 void OpenActionInput(Border source,int before=-1){
   var owner=workspace.Leaves().First(a=>a.Live?.Content==source);
   var dest=workspace.Leaves().FirstOrDefault(a=>a.Live?.Content is AddPanel);
   if(dest==null){
     DivideArea(owner,source.ActualWidth>=455||source.ActualWidth>source.ActualHeight*1.25,"添加动作");
     dest=owner.B;
     if(dest==null)return;
   }else if(maximized!=null){maximized=null;DrawWorkspace();}
   RevealArea(dest);
   ((AddPanel)dest.Live.Content).Prepare(before>=0?Steps[before]:null,zone);
 }
 AddPanel ActionInput(int index=-1,Action cancel=null,Action<int,bool> saved=null){
   bool edit=index>=0;
   var pane=new AddPanel{Background=B(PanelBg),Padding=new Thickness(6)};
   var currentStep=edit?Steps[index]:null;
   var original=currentStep?.ToJsonString();
   J next=edit&&index+1<Steps.Count?Steps[index+1]:null;
   J anchor=null;
   string member=Id(currentStep?["who"].I()??0),key=currentStep?["key"].Str()??"skill";
   int section=edit?Zone(currentStep):zone;
   var area=pane.Section=Wrap();
   var position=pane.Place=Wrap();
   var who=pane.Member=Wrap();
   var skill=pane.Skill=Wrap();
   void FitKeys(){
     // Keep attack keys together, and avoid a final line with only "T".
     int preferred=(skill.Children.Count+1)/2;
     if(skill.ActualWidth<=0||preferred==0)return;
     double w=skill.ActualWidth;
     int cols=w>=preferred*44?preferred:w>=4*44?4:w>=3*44?3:w>=2*44?2:1;
     skill.ItemWidth=Math.Min(64,Math.Floor(w/cols));
   }
   skill.SizeChanged+=(_,_)=>FitKeys();
   var skillName=Para("",White);
   var combo=pane.Combo=Wrap();
   bool dashAfter=currentStep?["dashAfter"].Yes()??false;
   bool lateDash=currentStep?["lateDash"].Yes()??false;
   var count=pane.Count=new NumericField(currentStep?["times"].Str()??"1",1,key is "wait" or "returnpos"?MaxPlanFrames:50);
   var param=pane.Parameters=Box(currentStep?["params"].Str()??"");
   var suggestions=pane.ArgumentHints=Col();
   List<ActionArgument> arguments=[];
   pane.Guide=()=>Handbook.ForAction(member,key,(edit?"编辑动作":"添加动作")+"  /  "+skillName.Text,arguments);
   J shownAvatar=null,shownCard=null;
   int shownCons=-1;
   var info=Para("",Dim);var note=Para("",Green);
   var timing=T("次数",Dim,12);
   var form=Col();
   void Line(string title,FrameworkElement value){
     var label=T(title,Dim,12);label.Width=32;
     form.Children.Add(Docked(value,left:label));
   }
   Line("分区",area);
   var location=Para("",Blue);
   if(edit)form.Children.Add(location);
   if(!edit)Line("位置",position);
   Line("队员",who);Line("动作",skill);Line("",skillName);form.Children.Add(combo);
   timing.Width=44;
   form.Children.Add(Docked(count,left:timing));Line("参数",param);form.Children.Add(info);form.Children.Add(suggestions);
   var travel=Wrap();
   foreach(var arg in ActionArguments.Movement){
     var b=Choice(arg.Sample,false,()=>{
       param.Text=ActionArguments.Insert(param.Text,arg,arg.Example,ActionArguments.Movement);
       param.CaretIndex=param.Text.Length;note.Text="";param.Focus();
     },arg.Help);
     travel.Children.Add(b);
   }
   var motionHints=new Expander{Header=T("战斗移动距离",Dim,12),Margin=M(0,3),
     Content=Col(travel,Para("单位为米。movement 是实测距离，base_movement 会计算移速加成。两者只记录路程，填写后优先于该动作的自动计程。用「回位」走回技能位移前的位置，用步行的 orbit 参数绕桩。",Dim))};
   form.Children.Add(motionHints);
   param.ToolTip="可选，多个参数用英文逗号分隔";
   J draftPlan=plan;
   string[] roster=[];
   var submit=pane.Submit=Btn(edit?"应用":"＋ 添加动作",()=>Apply(false),true);
   var again=pane.SubmitNext=Btn("应用并下一步",()=>Apply(true),false,"应用后继续编辑原列表中的下一步　Ctrl + Enter");
   var bottom=Col(note);
   if(edit){
     submit.ToolTip="应用本步修改　Enter";
     var discard=QuietAction("取消",cancel,"放弃本步修改　Esc");
     bottom.Children.Add(MainWin.MenuSeparator());
     bottom.Children.Add(Docked(new Border(),left:discard,right:Row(again,submit)));
     note.TextWrapping=TextWrapping.Wrap;
     note.MaxHeight=72;
     pane.PreviewMouseDown+=(_,e)=>{
       if(!count.Editing||WorkspaceParent<NumericField>(e.OriginalSource as DependencyObject)==count)return;
       if(!count.CommitWorkspaceInput()){
         e.Handled=true;note.Foreground=B("#FF9882");note.Text=$"请输入 1 至 {count.Maximum} 之间的整数。";
       }
     };
     pane.PreviewKeyDown+=(_,e)=>{
       if(e.Handled||e.Key is Key.ImeProcessed or Key.DeadCharProcessed)return;
       if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){
         e.Handled=true;if(!e.IsRepeat)Apply(again.IsEnabled);return;
       }
       if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None&&
          (e.OriginalSource==param||e.OriginalSource==pane||e.OriginalSource==count)){
         e.Handled=true;if(!e.IsRepeat)Apply(false);return;
       }
       if(Keyboard.FocusedElement is TextBoxBase or NumericField{Interacting:true}||Keyboard.Modifiers!=ModifierKeys.None||e.IsRepeat)return;
       if(e.Key>=Key.D1&&e.Key<=Key.D4&&Keyboard.FocusedElement is not NumericField){
         int i=e.Key-Key.D1;
         if(i<roster.Length){e.Handled=true;((Button)who.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
       }else if(e.Key>=Key.A&&e.Key<=Key.Z){
         var pick=skill.Children.OfType<Button>().FirstOrDefault(b=>b.IsEnabled&&b.Content as string==e.Key.ToString());
         if(pick!=null){e.Handled=true;pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
       }
     };
   }else bottom.Children.Add(submit);
   var content=Docked(Scroll(form),bottom:bottom);

   Button Choice(string text,bool active,Action choose,string tip=null){
     var b=Btn(text,choose,active,tip);
     b.MinWidth=27;b.Padding=M(6,4);b.FontSize=12;b.Margin=M(2,2);
     return b;
   }
   void UpdatePosition(){
     area.Children.Clear();position.Children.Clear();
     for(int i=0;i<Areas.Length;i++){
       int z=i;
       area.Children.Add(Choice(Areas[z],z==section,()=>{section=z;anchor=null;note.Text="";UpdatePosition();}));
     }
     if(edit){
       location.Text=section==Zone(currentStep)?"":"应用后移到"+Areas[section]+"末尾";
       Display(location,location.Text.Length>0);
       return;
     }
     if(anchor!=null&&(!Steps.Contains(anchor)||Zone(anchor)!=section))anchor=null;
     int end=InsertAt(section),start=end-Steps.Count(s=>Zone(s)==section);
     bool empty=start==end;
     var last=Choice("区末",anchor==null,()=>{anchor=null;note.Text="";UpdatePosition();},"添加到"+Areas[section]+"末尾");
     var prior=Choice("步前",anchor!=null,()=>{
       int i=stepsGrid?.SelectedIndex??-1;
       anchor=Steps[i>=start&&i<end?i:start];note.Text="";UpdatePosition();
     },"在指定步之前插入");
     prior.IsEnabled=!empty;
     var number=new NumericField((anchor==null?Math.Max(start+1,end):Steps.IndexOf(anchor)+1).ToString(),start+1,Math.Max(start+1,end),true,v=>{
       anchor=Steps[int.Parse(v)-1];note.Text="";UpdatePosition();
     },72){IsEnabled=!empty,ToolTip="目标步号，调节后自动切换到步前"};
     position.Children.Add(last);position.Children.Add(prior);position.Children.Add(number);
   }
   void Members(){
     who.Children.Clear();
     foreach(var id in roster){
       var b=Choice(Name(id),id==member,()=>{
         if(member==id)return;
         member=id;
         if(!edit||people[id]["actions"][key]==null||ActorLibrary.MissingAction(Team[Array.IndexOf(roster,id)]["avatar"],key))key="skill";
         Members();ShowKey(true);
       });
       b.Foreground=B(ColorOf(id));b.FontWeight=FontWeights.SemiBold;
       if(member==id){b.Background=B("#315174");b.Content=Row(T("✓",White,11,true),T(Name(id),ColorOf(id),12,true));b.Padding=M(1,0);}
       who.Children.Add(b);
     }
   }
   void ShowHints(){
     suggestions.Children.Clear();
     string basic="可选，多个参数用英文逗号分隔";
     if(arguments.Count==0){
       param.ToolTip=basic;
       if(shownAvatar?["moves"]!=null&&key is not ("wait" or "returnpos")&&info.Text=="")
         suggestions.Children.Add(Para("当前动作没有声明可选参数，可留空。",Dim));
       return;
     }
     param.ToolTip=basic+"\n"+string.Join("\n",arguments.Select(x=>x.Sample+" · "+x.Help));
     suggestions.Children.Add(T("参数提示  ·  点击填入",Blue,12,true));
     bool icicles=member=="kaeya"&&key=="burst"&&shownAvatar?["moves"]==null;
     var contactOptions=Wrap();
     if(icicles){
       suggestions.Children.Add(Para("冰棱接触帧从爆发起手计算。点选后修改帧数，填 0 表示未命中。悬停可查看可调范围。",Dim));
       suggestions.Children.Add(contactOptions);
     }
     foreach(var arg in arguments){
       void Insert(int value){
         param.Text=ActionArguments.Insert(param.Text,arg,value,arguments);
         param.CaretIndex=param.Text.Length;note.Text="";param.Focus();
       }
       if(MenuCatalog.Find(arg.MenuId) is {} menu){
         var options=Wrap();
         for(int i=0;i<menu.Keys.Length;i++){
           int v=i;
           var b=Choice(menu.Labels[i],false,()=>Insert(v),arg.Key+"="+v);
           b.Tag=arg.Key+"="+v;options.Children.Add(b);
         }
         suggestions.Children.Add(Para(arg.Key+" · "+arg.Help));
         suggestions.Children.Add(options);
       }else{
         var b=Choice(arg.Sample,false,()=>Insert(arg.Example),arg.Help);
         b.Tag=arg.Sample;b.MaxWidth=140;b.VerticalAlignment=VerticalAlignment.Top;
         if(icicles)contactOptions.Children.Add(b);
         else if(arg.Key=="slide_cm"&&arguments.Any(x=>x.MenuId==MenuCatalog.SlideDirection)){
           var still=Choice("原地",false,()=>Insert(0),"slide_cm=0 · 本次施放不移步");still.Tag="slide_cm=0";
           suggestions.Children.Add(Wrap(b,still));suggestions.Children.Add(Para(arg.Help,Dim));
         }
         else suggestions.Children.Add(Docked(Para(arg.Help),left:b));
       }
     }
   }
   string previousMember=member,previousAction=key;
   var variants=new Dictionary<(string,string),(string args,string amount,bool dash,bool late)>();
   void ShowKey(bool reset){
     note.Text="";
     var selected=Team[Array.IndexOf(roster,member)];
     var actor=shownAvatar=selected["avatar"];shownCard=people[member];shownCons=selected["cons"].I();
     if(ActorLibrary.MissingAction(actor,key)&&!edit)key=ActorLibrary.MissingAction(actor,"attack")?"wait":"attack";
     submit.IsEnabled=!ActorLibrary.MissingAction(actor,key);
     again.IsEnabled=submit.IsEnabled&&next!=null;
     bool timed=key is "wait" or "returnpos";
     count.Maximum=timed?MaxPlanFrames:50;
     if(reset){
       bool wasTimed=previousAction is "wait" or "returnpos";
       if(edit)variants[(previousMember,previousAction)]=(param.Text,count.Text,dashAfter,lateDash);
       lateDash=dashAfter=false;
       param.Clear();
       if(!edit||timed||wasTimed)count.Text=key switch{"wait"=>"30","returnpos"=>"60",_=>"1"};
       if(edit&&variants.TryGetValue((member,key),out var savedVariant)){
         param.Text=savedVariant.args;count.Text=savedVariant.amount;
         dashAfter=savedVariant.dash;lateDash=savedVariant.late;
       }
     }
     previousMember=member;previousAction=key;
     timing.Text=key switch{"wait"=>"等待帧","returnpos"=>"回位帧",_=>"次数"};
     arguments=timed?[]:actor?["moves"]==null?ActionArguments.Native(shownCard,member,key,shownCons):ActionArguments.Read(actor,key);
     var hints=(shownCard["params"][key] as Arr??new Arr()).Select(n=>n.Str()).ToList();
     if(member=="neuvillette"&&key=="charge")hints.Add("转圈 spin=1");
     combo.Children.Clear();
     if(member=="sandrone"&&key=="charge")hints.Add("冷凝射线 beams=1～"+(Team[Array.IndexOf(roster,member)]["cons"].I()>=1?6:3)+" 或持续帧数 frames=180，二选一");
     if(member=="nefer"&&key=="charge"){
       combo.Children.Add(Choice("重击",!dashAfter,()=>{dashAfter=false;ShowKey(false);}));
       combo.Children.Add(Choice("提前闪避",dashAfter&&!lateDash,()=>{dashAfter=true;lateDash=false;ShowKey(false);},"幻戏自身一段后冲刺，保留虚影"));
       combo.Children.Add(Choice("二段后闪避",dashAfter&&lateDash,()=>{dashAfter=lateDash=true;ShowKey(false);},"等自身第二段命中再冲刺，组内预输入下一次重击"));
       hints.Clear();
       hints.Add("影舞剩余次数足够时，自动等草露，最多蛇行 150 帧。hold=0 立即释放，hold=60 最多等 60 帧。");
       if(dashAfter)hints.Insert(0,(lateDash?"自身二段后闪避":"自身一段后闪避")+"，3 次即 ZD ZD ZD。");
     }
     if(key=="wait")hints.Add("60 帧为 1 秒");
     if(actor?["moves"] is Obj moves&&moves.Pairs().Any(x=>x.Value["pending"].Yes()))hints.Add("灰色动作待搭建，可在角色工坊挂载技能图。");
     if(actor?["moves"]==null){
       if(member!="nefer"&&(arguments.Count>0||shownCard["argumentKeys"]?[key]!=null))hints.Clear();
       if(member=="anastasya"&&key=="burst")hints.Add("慈爱下切到后台封存自己，荣耀下封存队友。枪击可加快解封。");
       if(member=="danica"&&key=="burst")hints.Add("辉映·星超导下，首尾两击追加星超导伤害。御前护卫提升全队攻击力，清扫者补满心意。");
     }
     if(key=="returnpos"){
       hints.Clear();
       hints.Add("用指定帧数直线走回连续强制位移前的起点。切人保留起点，途中照常判定命中与领域。60 帧为 1 秒。");
       hints.Add("关闭强制位移、没有待返回的起点或已在起点时跳过。");
     }
     info.Text=string.Join("   ",hints);
     info.Visibility=hints.Count>0?Visibility.Visible:Visibility.Collapsed;
     ShowHints();
     skill.Children.Clear();
     var actions=people[member]["actions"];
     foreach(var item in actions.Pairs().OrderBy(pair=>pair.Key is "dash" or "jump" or "walk" or "returnpos" or "swap" or "wait"?1:0)){
       var k=item.Key;
       var b=Choice(db["actions"][k][0].Str(),key==k,()=>{if(k!=key){key=k;ShowKey(true);}},item.Value.Str());
       if(ActorLibrary.MissingAction(actor,k)){
         b.IsEnabled=false;ToolTipService.SetShowOnDisabled(b,true);b.ToolTip="待搭建 · 请先在角色工坊补齐该动作";
       }
       skill.Children.Add(b);
     }
     FitKeys();
     if(edit&&pane.IsVisible)pane.Focus();
     skillName.Text=actions[key].Str();
     param.IsEnabled=!timed;
     motionHints.Visibility=param.IsEnabled?Visibility.Visible:Visibility.Collapsed;
   }
   void Refresh(){
     if(plan["custom"].Yes()){
       pane.Child=Col(Para("高级脚本已替代动作编排。"),Btn("编辑或退出脚本模式",Script));return;
     }
     if(pane.Child!=content)pane.Child=content;
     if(draftPlan!=plan){draftPlan=plan;anchor=null;section=zone;}
     var ids=Team.Select(c=>c["id"].Str()).ToArray();
     if(!ids.SequenceEqual(roster)){
       roster=ids;
       if(!ids.Contains(member)){member=ids[0];key="skill";}
       Members();ShowKey(!edit);
     }else{
       var current=Team[Array.IndexOf(roster,member)];
       if(shownAvatar!=current["avatar"]||shownCard!=people[member]||shownCons!=current["cons"].I())ShowKey(false);
     }
     UpdatePosition();note.Text="";
   }
   void Apply(bool advance){
     if(plan["custom"].Yes())return;
     void Error(string s){note.Foreground=B("#FF9882");note.Text=s;}
     if(!pane.Submit.IsEnabled){Error("请先选择可用的动作。");return;}
     if(edit&&(draftPlan!=plan||currentStep.Parent!=Steps||Steps.IndexOf(currentStep)!=index||original!=currentStep.ToJsonString())){
       Error("原动作已变化，请重新打开编辑。");return;
     }
     if(!count.CommitWorkspaceInput()){Error("请检查次数或帧数。");return;}
     if(!edit&&Steps.Count>=MaxActionSteps){Error($"本方案已达到 {MaxActionSteps} 步。");return;}
     string args=key is "wait" or "returnpos"?"":param.Text.Trim().Replace('，',',');
     if(args.Length>=400||args!=""&&!Regex.IsMatch(args,@"\A[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+(?:,[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+)*\z")){
       Error("参数格式示例   hold=1");return;
     }
     if(ActionArguments.Problem(args,arguments) is {} problem){Error(problem);return;}
     var z=section;
     int at=edit&&Zone(currentStep)==z?index:anchor==null?-1:Steps.IndexOf(anchor);
     var s=new Obj{{"who",Array.IndexOf(roster,member)},{"key",key},{"times",int.Parse(count.Text)},{"params",args},{"zone",z}};
     if(member=="nefer"&&key=="charge"&&dashAfter){
       if(lateDash&&args.Split(',').Any(a=>a.StartsWith("early_cancel=")&&a!="early_cancel=0")){Error("二段后闪避与提前取消冲突，请移除 early_cancel。");return;}
       s["dashAfter"]=true;if(lateDash)s["lateDash"]=true;
     }
     if(edit){
       // Validate a private draft before touching the plan. Replacing a row in
       // place keeps the original insertion anchor used by an open Add panel.
       bool sameZone=Zone(currentStep)==z;
       bool changed=!sameZone||currentStep["who"].I()!=s["who"].I()||currentStep["key"].Str()!=key||
         currentStep["times"].I()!=s["times"].I()||currentStep["params"].Str()!=args||
         currentStep["dashAfter"].Yes()!=s["dashAfter"].Yes()||currentStep["lateDash"].Yes()!=s["lateDash"].Yes();
       if(changed){
         if(!sameZone){Steps.RemoveAt(index);at=InsertAt(z);}
         var dst=currentStep.AsObject();
         dst.Remove("dashAfter");dst.Remove("lateDash");
         foreach(var (k,value) in s)dst[k]=value.Copy();
         if(!sameZone)Steps.Insert(at,dst);
         zone=z;CommitStep(at);
       }
       int after=advance&&next!=null?Steps.IndexOf(next):-1;
       saved?.Invoke(after>=0?after:at,after>=0);
       return;
     }
     if(at<0)at=InsertAt(z);
     Steps.Insert(at,s);zone=z;CommitStep(at);
     string amount=key is "wait" or "returnpos"?count.Text+" 帧":"× "+count.Text;
     note.Foreground=B(Green);note.Text=$"已添加第 {at+1} 步   {Name(member)}   {(s["dashAfter"].Yes()?"重击接闪避":db["actions"][key][0].Str())} {amount}";
   }
   pane.Refresh=Refresh;
   pane.PickReturn=()=>{key="returnpos";ShowKey(true);};
   pane.Prepare=(target,z)=>{
     section=target==null?z:Zone(target);anchor=target;
     if(target!=null&&member!=Id(target["who"].I())){
       member=Id(target["who"].I());key="skill";Members();ShowKey(true);
     }
     UpdatePosition();note.Foreground=B(Blue);note.Text=anchor==null?Areas[section]+"末尾":"插入第 "+(Steps.IndexOf(anchor)+1)+" 步之前";
     submit.Focus();
   };
   Refresh();return pane;
 }
}
