namespace Rotation;

partial class MainWin {
 enum StudyMode { Damage,Pair,Timing,Window,Energy,Reserve,Encounter,Walk,Waves }
 // The editor keeps step numbers and team slots separate from their labels.
 // All step and slot numbers passed to rotation-advice are one-based.
 sealed partial class AdviceForm {
   static readonly (string Name,string[] Tasks)[] Groups=[
     ("伤害",["DPS 损失","组合试排"]),("容错",["动作容错","逐帧容错"]),
     ("充能",["充能诊断","试降充能"]),("实战",["实战对照","走位规避","多波关卡"])
   ];
   static readonly string[] Hints=[
     "逐项调整等待帧数或普攻次数，比较总伤和 DPS。",
     "先测两步各自的改动，再一起试算，检查两项收益能否同时实现。",
     "把按键提前或推迟 1 帧、3 帧，检查掉招和命中变化。",
     "逐帧试按，找出最早和最晚能接上的时间。未测的帧不计入安全区间。",
     "检查爆发出手前的能量、接球和冷却，区分缺能、冷却和未请求。",
     "保持其他词条不变，试算充能能下调多少，检查后续爆发是否推迟。",
     "对比当前敌人的行动、受击、控制和伤害。使用训练目标时只统计演练结果。",
     "在交互排轴中插入侧移和回位，检查是否避开同一击、是否掉招。",
     "用多波木桩试算通关率、击破时间和剩余生命。"
   ];
   readonly J source;
   readonly Arr steps;
   readonly string[] names;
   readonly MainWin owner;
   readonly Action changed;
   readonly Button[] tabs=new Button[Groups.Length];
   readonly int[] lastModes=new int[Groups.Length];
   readonly WrapPanel primary=Wrap(),options=Wrap();
   readonly Button more;
   internal readonly WrapPanel Families=Wrap();
   readonly TextBlock explanation=Para("");
   readonly int[] lastScope=new int[Groups.Length];
   readonly int[] lastEnd=new int[Groups.Length],lastCycle=new int[Groups.Length],lastRepeat=new int[Groups.Length];
   readonly Dictionary<ComboBox,int[]> keys=new();
   bool updating,expanded;
   int group;
   internal readonly StackPanel View;
   internal StudyMode Mode {get;private set;}
   internal string Error {get;private set;}
   internal string Caption=>Groups[group].Tasks[task.SelectedIndex];
   internal int Step=>Math.Max(0,Value(scope));
   bool Damage=>group==0;
   bool Timing=>group==1;
   bool Energy=>group==2;
   bool Encounter=>group==3;
   bool Pair=>Mode==StudyMode.Pair;
   bool Waves=>Mode==StudyMode.Waves;

   static ComboBox Choice(string label,double width,params string[] items){
     var box=Pick(items,0,null,width);
     box.Tag="analysis."+label;
     System.Windows.Automation.AutomationProperties.SetName(box,label);
     box.ToolTip=label;
     return box;
   }
   readonly ComboBox task=Choice("分析项目",111),
    scope=Choice("分析范围",219),partner=Choice("搭配步骤",208),
    changes=Choice("可调整动作",123,"等待与普攻","只改等待","只改普攻"),
    priority=Choice("候选排序",112,"稳定优先","平均值优先"),
    metric=Choice("伤害目标",105,"不设目标","目标 DPS","目标总伤"),
    shift=Choice("移动方式",124,"单键和整段","只移单键","移动整段"),
    pacing=Choice("输入节奏",118,"自动节奏","原始节奏","紧凑节奏","宽松节奏","04 实测节奏"),
    emphasis=Choice("优先检查",154,"自动找风险","普攻衔接","冲刺衔接","切人衔接","第一段裁灭后普攻","第二段裁灭后普攻","第三段裁灭后普攻"),
    end=Choice("检查到哪一步",142),cycle=Choice("循环轮次",108),repeat=Choice("动作次数",112),
    opponent=Choice("对照敌人",187),tier=Choice("敌人难度",112),
    waves=Choice("木桩波数",94,"2 波","3 波","4 波","5 波"),
    tries=Choice("试算次数上限",138,"自动试算次数","快速 · 8 次","详细 · 16 次","扩展 · 32 次","深入 · 64 次","最多 · 96 次"),
    seeds=Choice("复测样本数",122,"自动样本数","复测 3 组","复测 5 组","单样本");
   readonly CheckBox zero,customDuration,third;
   readonly NumericField threshold,radius,hp,gap,drops,duration;
   int Value(ComboBox box)=>keys.TryGetValue(box,out var ids)&&(uint)box.SelectedIndex<(uint)ids.Length?ids[box.SelectedIndex]:0;
   void Items(ComboBox box,IEnumerable<(int Id,string Name)> values,int selected=0){
     var rows=values.ToArray();
     keys[box]=rows.Select(i=>i.Id).ToArray();
     box.ItemsSource=rows.Select(i=>i.Name).ToArray();
     box.SelectedIndex=Math.Max(0,Array.IndexOf(keys[box],selected));
   }
   static StackPanel Field(string title,FrameworkElement box,string suffix=""){
     var body=Row(T(title,Dim,12),box);
     if(suffix.Length!=0)body.Children.Add(T(suffix,Dim,12));
     body.Margin=new Thickness(4,0,3,0);return body;
   }
   static void Hint(FrameworkElement el,string text){
     el.ToolTip=text;System.Windows.Automation.AutomationProperties.SetHelpText(el,text);
   }
   internal AdviceForm(MainWin owner,J source,string[] names,int at,Action video,Action changed){
     this.owner=owner;this.source=source;this.names=names;this.changed=changed;steps=source["steps"].AsArray();
     NumericField NumberFor(string name,int value,int min,int max,int width,int scale=1){
       var f=new NumericField(value.ToString(),min,max,true,_=>Update(),width,dragScale:scale);
       f.Tag="analysis."+name;
       System.Windows.Automation.AutomationProperties.SetName(f,name);return f;
     }
     zero=Check("零能量开局",false,_=>Update());
     customDuration=Check("指定时长",false,_=>Update());
     third=Check("保留第三枪",false,_=>Update());
     threshold=NumberFor("伤害目标值",300000,1,999999999,116,1000);
     radius=NumberFor("前后各试帧数",2,1,60,74);
     hp=NumberFor("每波生命值",20000,1,999999999,114,1000);
     gap=NumberFor("换波间隔帧数",30,1,3600000,78);
     drops=NumberFor("击破产球",0,0,100,72);
     duration=NumberFor("试算时长",Math.Clamp((int)Math.Round(source["duration"].D()),5,600),5,600,82);
     Hint(scope,"只列当前项目能分析的步骤。步号与动作编辑器一致。");
     Hint(partner,"从其余步骤中挑选另一项，或让程序从全部可用步骤自动配对。");
     Hint(shift,"单键只改当前输入。整段会把后续动作一起移动。");
     Hint(third,"按原步骤、轮次和次数保护第三枪，不尝试减少普攻次数。");
     Hint(zero,"仅在试算副本把全队初始能量设为零，并检查爆发所需能量。");
     Hint(customDuration,"只改变试算副本的时长。关闭时沿用原排轴的精确时长。");
     Hint(tries,"最多比较多少次改动。选择自动时由分析项目和逐帧范围决定。");
     Hint(seeds,"用相同种子对比原轴和候选。复测多组可以减少随机波动的影响。");
     var families=Families;
     for(int i=0;i<Groups.Length;i++){
       int index=i;
       var tab=tabs[i]=Btn(Groups[i].Name,()=>ChooseGroup(index),false,string.Join("、",Groups[i].Tasks));
       tab.Padding=M(10,4);tab.Tag="analysis."+Groups[i].Name;
       families.Children.Add(tab);
     }
     more=Btn("试算设置 ▾",()=>{expanded=!expanded;ShowOptions();},false,"展开时长、起始能量、试算次数和当前项目的其他条件。");
     more.Padding=M(7,4);
     var recording=Btn("录像转排轴",video,false,"打开录像工作区，按画面或按键识别动作。");
     recording.Padding=M(7,4);recording.Background=Brushes.Transparent;recording.Foreground=B(Blue);
     families.Children.Add(more);families.Children.Add(recording);
     Items(opponent,new[]{(0,"使用当前敌人")}.Concat(owner.db["monsters"].AsArray()
       .Select((m,i)=>(i+1,m["name"].Str())).Where(m=>m.Item2.Length>2)));
     primary.Children.Add(task);
     primary.Children.Add(changes);primary.Children.Add(scope);primary.Children.Add(partner);
     primary.Children.Add(shift);primary.Children.Add(Field("前后各",radius,"帧"));
     primary.Children.Add(cycle);primary.Children.Add(repeat);
     primary.Children.Add(opponent);primary.Children.Add(tier);primary.Children.Add(waves);
     primary.Children.Add(Field("每波生命",hp));primary.Children.Add(Field("间隔",gap,"帧"));
     options.Children.Add(priority);options.Children.Add(metric);options.Children.Add(threshold);options.Children.Add(third);
     options.Children.Add(end);options.Children.Add(pacing);options.Children.Add(emphasis);
     options.Children.Add(Field("击破产球",drops));
     options.Children.Add(tries);options.Children.Add(seeds);options.Children.Add(zero);
     options.Children.Add(customDuration);options.Children.Add(Field("",duration,"秒"));
     foreach(var box in new[]{task,changes,scope,partner,priority,metric,shift,pacing,emphasis,end,cycle,repeat,opponent,tier,waves,tries,seeds})
       box.SelectionChanged+=(_,_)=>{
         if(updating||box.SelectedIndex<0)return;
         if(box==task){SetMode((StudyMode)(group*2+box.SelectedIndex),lastScope[group]);return;}
         if(box==scope)lastScope[group]=Value(scope);
         if(box==end)lastEnd[group]=Value(end);
         if(box==cycle)lastCycle[group]=Value(cycle);
         if(box==repeat)lastRepeat[group]=Value(repeat);
         Update(box);
       };
     View=Col(primary,options,explanation);
     explanation.Margin=new Thickness(5,3,4,2);
     SetMode(DefaultMode(at),at>=0&&at<steps.Count?at+1:0,false);
   }
   internal StudyMode DefaultMode(int at){
     var initial=at>=0&&at<steps.Count?steps[at]["key"].Str():"";
     return initial switch{
       "burst"=>StudyMode.Energy,"wait" or "attack"=>StudyMode.Damage,
       ""=>steps.Any(s=>s["key"].Str() is "wait" or "attack")?StudyMode.Damage:StudyMode.Timing,
       _=>StudyMode.Timing
     };
   }
   void ChooseGroup(int index){
     if(index!=group)SetMode((StudyMode)(index*2+lastModes[index]),lastScope[index]);
   }
   internal void SetMode(StudyMode mode,int selected=0,bool notify=true){
     updating=true;
     Mode=mode;group=Math.Min(3,(int)mode/2);
     lastModes[group]=(int)mode-2*group;
     task.ItemsSource=Groups[group].Tasks;task.SelectedIndex=lastModes[group];
     for(int i=0;i<tabs.Length;i++){
       var tab=tabs[i];
       tab.Background=B(i==group?"#396AA3":"#363A41");
       tab.FontWeight=i==group?FontWeights.SemiBold:FontWeights.Normal;
       System.Windows.Automation.AutomationProperties.SetItemStatus(tab,i==group?"当前分类":"");
     }
     updating=false;
     lastScope[group]=selected;
     Update(task,notify);
   }
   IEnumerable<(int Id,string Name)> StepChoices(){
     for(int i=0;i<steps.Count;i++){
       var s=steps[i];string key=s["key"].Str();
       if(Damage&&!(key=="wait"&&changes.SelectedIndex!=2||key=="attack"&&changes.SelectedIndex!=1))continue;
       if(Energy&&key!="burst"||Timing&&key is "wait" or "returnpos")continue;
       string actor=names.ElementAtOrDefault(s["who"].I())??"队员";
       string action=key switch{
         "wait"=>"等待 "+s["times"]+" 帧","attack"=>"普攻 ×"+s["times"],
         "burst"=>"元素爆发","skill" when s["params"].Str().Contains("hold=1")=>"长按 E",
         "skill" when s["params"].Str().Contains("special=1")=>"特殊 E",
         _=>owner.db["actions"]?[key]?[1].Str()??key
       };
       if(key is not ("wait" or "attack")&&s["times"].I()>1)action+=" ×"+s["times"];
       yield return (i+1,"第 "+(i+1)+" 步   "+(key=="wait"?"":actor+" · ")+action);
     }
   }
   void LoadScope(){
     var list=new List<(int,string)>{(0,Pair?"自动配对":Energy?"全队":Timing?"自动寻找衔接":"整条排轴")};
     if(Energy)list.AddRange(names.Select((name,i)=>(-i-1,(i+1)+" 号位   "+name)));
     if(!Encounter)list.AddRange(StepChoices());
     Items(scope,list,lastScope[group]);
     lastScope[group]=Value(scope);
   }
   void LoadSteps(){
     if(Pair&&Step>0){
       var others=StepChoices().Where(s=>s.Id!=Step).ToArray();
       int previous=Value(partner);
       Items(partner,others.Length>0?others:[(0,"没有其他候选")],previous);
     }
     var action=Step>0?steps[Step-1]:null;
     int cycles=Math.Max(1,source["cycles"].I());
     int count=Math.Clamp(action?["times"].I()??1,1,50);
     bool loop=action==null||(action["zone"]?.I()??1)==1;
     if(Timing||Energy){
       Items(cycle,new[]{(0,"全部轮次")}.Concat(Enumerable.Range(1,loop?cycles:0).Select(i=>(i,"第 "+i+" 轮"))),lastCycle[group]);
       var repetitions=Enumerable.Range(1,count).Select(i=>(i,"第 "+i+" 次"));
       Items(repeat,Timing?repetitions:repetitions.Prepend((0,"全部次数")),lastRepeat[group]);
       lastCycle[group]=Value(cycle);lastRepeat[group]=Value(repeat);
     }
     if(Timing||Damage){
       int first=Math.Max(1,Step);
       if(Pair&&Step>0)first=Math.Max(first,Value(partner));
       // A prefix cannot enter a repeating section in the timing probe.
       var range=Enumerable.Range(1,steps.Count)
         .TakeWhile(i=>!Timing||cycles==1||(steps[i-1]["zone"]?.I()??1)!=1)
         .Where(i=>i>=first).Select(i=>(i,"只看前 "+i+" 步"));
       Items(end,new[]{(0,"不限制末步")}.Concat(range),lastEnd[group]);
       lastEnd[group]=Value(end);
     }
   }
   void LoadDifficulty(){
     int id=Value(opponent)>0?Value(opponent)-1:source["monster"]?["id"]?.I()??-1;
     var modes=id>=0?owner.db["monsters"].At(id)?["modes"]:null;
     var tiers=new[]{"N5","N6","W9"}.Where(k=>modes?[k]!=null);
     tier.ItemsSource=new[]{Value(opponent)>0?"默认难度":"当前难度"}.Concat(tiers).ToArray();
     tier.SelectedIndex=0;
   }
   void ShowOptions(){
     Display(options,expanded);
     more.Content="试算设置"+(HasCustomOptions?" ·":"")+(expanded?" ▴":" ▾");
   }
   bool HasCustomOptions=>zero.IsChecked==true||customDuration.IsChecked==true||tries.SelectedIndex>0||
     !Timing&&seeds.SelectedIndex>0||Damage&&(third.IsChecked==true||metric.SelectedIndex>0||Pair&&priority.SelectedIndex>0)||
     (Timing||Damage)&&Value(end)>0||Timing&&(pacing.SelectedIndex>0||Step==0&&emphasis.SelectedIndex>0)||
     Waves&&drops.Text!="0";
   bool ByCycle=>(Timing||Energy)&&source["cycles"].I()>1&&cycle.Items.Count>1;
   bool ByRepeat=>(Timing||Energy)&&Step>0&&repeat.Items.Count>(Timing?1:2);
   static void WithLabel(FrameworkElement box,bool on)=>Display((UIElement)box.Parent,on);
   void Update(ComboBox sender=null,bool notify=true){
     if(updating)return;
     updating=true;
     try{
       if(sender==task||sender==changes)LoadScope();
       if(sender==task||sender==changes||sender==scope||sender==partner)LoadSteps();
       if(sender==opponent||tier.Items.Count==0)LoadDifficulty();
       Display(changes,Damage);Display(scope,!Encounter);
       Display(partner,Pair&&Step>0);
       Display(shift,Timing);WithLabel(radius,Mode==StudyMode.Window);
       Display(cycle,ByCycle);Display(repeat,ByRepeat);
       Display(opponent,Encounter&&!Waves);Display(tier,Encounter&&!Waves&&tier.Items.Count>1);
       Display(waves,Waves);WithLabel(hp,Waves);WithLabel(gap,Waves);WithLabel(drops,Waves);
       Display(priority,Pair);Display(third,Damage);
       Display(metric,Damage);Display(threshold,Damage&&metric.SelectedIndex>0);
       Display(end,(Timing||Damage)&&end.Items.Count>1);
       Display(pacing,Timing);Display(emphasis,Timing&&Step==0);
       Display(seeds,!Timing);WithLabel(duration,customDuration.IsChecked==true);
       ShowOptions();
       Error=Problem();
       var warning=Error!=null;
       explanation.Text=Error??Hints[(int)Mode];
       explanation.Foreground=B(warning?Gold:Dim);
       explanation.ToolTip=explanation.Text;
     }finally{updating=false;}
     if(notify)changed();
   }
   string Problem(){
     if(Damage){
       int count=keys[scope].Length-1;
       if(count==0)return changes.SelectedIndex switch{
         1=>"没有等待步骤。请选择「等待与普攻」或添加等待。",
         2=>"没有普攻步骤。请选择「等待与普攻」或添加普攻。",
         _=>"当前排轴没有等待或普攻。请添加动作，或选择其他分析项目。"
       };
       if(Pair&&(count<2||Step>0&&(Value(partner)==0||Value(partner)==Step)))
         return "组合试排需要两个不同步骤。请扩大可调整范围，或选择「DPS 损失」。";
       if(Value(end)>0&&keys[scope].Count(n=>n>0&&n<=Value(end))<(Pair?2:1))return "末步之前没有足够的候选，请在「试算设置」中扩大范围。";
     }
     if(Timing&&scope.Items.Count<=1)return "当前排轴没有可试按的动作，等待步骤没有独立按键。";
     if(Energy&&!steps.Any(s=>s["key"].Str()=="burst"&&(Value(scope)>=0||s["who"].I()==-Value(scope)-1)))
       return "所选范围没有元素爆发。请切换队员或在排轴中添加爆发动作。";
     if(Mode==StudyMode.Walk&&source["interactive"] is not Obj)return "走位规避需要交互排轴。可先选「实战对照」查看受击情况。";
     return null;
   }
   internal Obj Request(int verification=0){
     if(Error!=null)throw new InvalidOperationException(Error);
     // Use the same explicit focus and row selectors as the engine API.
     // Its optional goal clauses below come from fixed choices, never user text.
     var result=new Obj{["focus"]=Damage?"damage":Timing?"timing":Energy?"energy":"encounter"};
     var terms=new List<string>{Caption};
     if(!Encounter&&Step>0){
       if(Pair)terms.Add("第 "+Step+"、"+Value(partner)+" 步");
       else{result["step"]=Step;terms.Add("第 "+Step+" 步");}
     }
     if((Timing||Damage)&&Value(end)>0){result["endStep"]=Value(end);terms.Add("前 "+Value(end)+" 步");}
     if(ByCycle&&Value(cycle)>0)result["cycle"]=Value(cycle);
     if(ByRepeat&&Value(repeat)>0)result["repeat"]=Value(repeat);
     if(Damage){
       if(Pair&&priority.SelectedIndex==0)terms.Add("稳定优先");
       if(changes.SelectedIndex>0)terms.Add(changes.SelectedItem.ToString());
       if(third.IsChecked==true)terms.Add("保留第三枪");
       if(metric.SelectedIndex>0)terms.Add((metric.SelectedIndex==1?"DPS":"总伤害")+"达到 "+threshold.Text);
     }else if(Timing){
       result["shiftMode"]=new[]{"both","single","tail"}[shift.SelectedIndex];
       result["pacing"]=new[]{"auto","original","short","relaxed","measured"}[pacing.SelectedIndex];
       if(Mode==StudyMode.Window)terms.Add("前后 "+radius.Text+" 帧");
       if(Step==0&&emphasis.SelectedIndex>0)terms.Add(emphasis.SelectedItem.ToString());
     }else if(Energy){
       if(Value(scope)<0){result["slot"]=-Value(scope);terms.Add((-Value(scope))+" 号位");}
       if(verification>0)terms.Add("另验 "+verification+" 组");
     }else if(Waves){
       terms.Add((waves.SelectedIndex+2)+" 波木桩");
       terms.Add("每波 "+hp.Text+" 血");terms.Add("间隔 "+gap.Text+" 帧");
       if(drops.Text!="0")terms.Add("击破产球 "+drops.Text);
       terms.Add("通关率");
     }else{
       if(Value(opponent)>0)terms.Add(opponent.SelectedItem.ToString());
       if(tier.SelectedIndex>0)terms.Add(tier.SelectedItem.ToString());
       if(Mode==StudyMode.Walk)terms.Add("侧移回位");
     }
     if(zero.IsChecked==true)terms.Add("零能量开局");
     if(customDuration.IsChecked==true)terms.Add("时长 "+duration.Text+" 秒");
     if(tries.SelectedIndex>0)result["budget"]=new[]{8,16,32,64,96}[tries.SelectedIndex-1];
     if(!Timing&&seeds.SelectedIndex>0)result["samples"]=seeds.SelectedIndex switch{1=>3,2=>5,_=>1};
     result["goal"]=string.Join("，",terms);
     return result;
   }
   internal void Restore(AdviceForm from){
     // Retain task settings while dropping stale positional selections when
     // the user replaces/reorders actions or changes the team.
     bool sameSteps=J.DeepEquals(source["steps"],from.source["steps"])&&
       source["team"].AsArray().Select(x=>x["id"].Str()).SequenceEqual(from.source["team"].AsArray().Select(x=>x["id"].Str()));
     updating=true;
     from.lastModes.CopyTo(lastModes,0);
     if(sameSteps){
       from.lastScope.CopyTo(lastScope,0);from.lastEnd.CopyTo(lastEnd,0);
       from.lastCycle.CopyTo(lastCycle,0);from.lastRepeat.CopyTo(lastRepeat,0);
     }
     expanded=from.expanded;
     foreach(var (to,old) in new[]{(changes,from.changes),(priority,from.priority),(metric,from.metric),
       (shift,from.shift),(pacing,from.pacing),(emphasis,from.emphasis),(waves,from.waves),
       (tries,from.tries),(seeds,from.seeds),(opponent,from.opponent)})to.SelectedIndex=old.SelectedIndex;
     zero.IsChecked=from.zero.IsChecked;customDuration.IsChecked=from.customDuration.IsChecked;
     third.IsChecked=from.third.IsChecked;
     threshold.Text=from.threshold.Text;radius.Text=from.radius.Text;hp.Text=from.hp.Text;
     gap.Text=from.gap.Text;drops.Text=from.drops.Text;duration.Text=from.duration.Text;
     LoadDifficulty();
     if(tier.Items.Contains(from.tier.SelectedItem))tier.SelectedItem=from.tier.SelectedItem;
     SetMode(from.Mode,sameSteps?from.Value(from.scope):0,false);
     if(sameSteps&&Pair&&Step>0&&from.partner.SelectedItem is string item&&partner.Items.Contains(item)){
       updating=true;
       partner.SelectedItem=item;
       lastEnd[group]=from.lastEnd[group];LoadSteps();
       updating=false;
     }
     Update();
   }
 }
}
