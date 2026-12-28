namespace Rotation;

partial class MainWin {
 sealed partial class EquippedWindow:Window {
  readonly MainWin win;
  readonly InventorySnapshot snapshot;
  readonly Dictionary<string,EquippedBuild> catalog;
  readonly J source;
  readonly string before;
  readonly long revision;
  readonly long document;
  readonly List<EquippedChoice> team=[],all=[];
  readonly HashSet<int> chosen=[];
  readonly Dictionary<int,CheckBox> checks=new();
  readonly Button roster,individual,pending,compare,apply,cancel;
  readonly TextBox search=Box("");
  readonly CheckBox onlyReady,unleveled;
  readonly WrapPanel filterBar;
  readonly TextBlock message=Para(""),summary=Para(""),header=T("",White,15,true),selection=Para("");
  readonly StackPanel card=Col(),tools=Col();
  readonly ListBox list=new(){Background=B(PanelBg),BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  readonly ScrollViewer body;
  readonly Grid center;
  readonly DockPanel root,find;
  bool single,reviewOnly,filling,stacked,stale;
  CancellationTokenSource running;
  internal int Applied{get;private set;}
  internal string Compared{get;private set;}
  internal int SelectedCount=>Selection().Length;
  EquippedChoice FocusedRow=>(list.SelectedItem as ListBoxItem)?.Tag as EquippedChoice;
  EquippedChoice[] Selection()=>single?FocusedRow is {Allowed:true} row?[row]:[]:team.Where(x=>chosen.Contains(x.Slot)&&x.Allowed).ToArray();

  internal EquippedWindow(MainWin main,Window owner,InventorySnapshot bag,string id=null){
   win=main;snapshot=bag;
   source=main.plan.Copy();before=source.ToJsonString();revision=main.planRevision;document=main.planDocument;
   catalog=win.EquippedIndex(bag);
   Owner=owner;Title="已装备配装  /  "+main.InventoryProfileText(bag.Profile);
   FontFamily=owner.FontFamily;FontSize=13;Foreground=B(White);Background=B(PanelBg);UseLayoutRounding=true;
   Width=Math.Min(1120,DesktopBounds.Visible.Width);Height=Math.Min(782,DesktopBounds.Visible.Height);
   MinWidth=600;MinHeight=456;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
   roster=Btn("当前队伍",()=>Mode(false));
   individual=Btn("选择一人",()=>Mode(true,FocusedRow?.Key));
   var missing=catalog.Values.Count(x=>!x.Ready);
   pending=Btn("待核对 "+missing,()=>Mode(true,FocusedRow?.Key,true),false,"只看记录不全的角色。缺少圣遗物时可试补缺件。");
   pending.IsEnabled=missing>0;
   compare=Btn("试算前后",async()=>await ProcessSelection(false),false,"以相同的固定随机种子各模拟一次，只比较本次改动");
   apply=Btn("带入排轴",async()=>await ProcessSelection(true),true,"只更新本次勾选的队员，可在主窗口一次撤销");
   cancel=Btn("取消",()=>{if(running!=null)running.Cancel();else Close();});
   find=Docked(search,left:T("查找",Dim,12));
   search.ToolTip="查找角色名称或编号";search.TextChanged+=(_,_)=>{if(single&&!filling)Populate();};
   onlyReady=Check("只看齐全",false,_=>Populate());
   unleveled=Check("含 +0",false,_=>Populate());unleveled.Tag="equipped-zero";
   unleveled.ToolTip="只列出至少穿着一件 +0 圣遗物的角色。没有扫描到的部位不算 +0。";
   filterBar=Wrap(onlyReady,unleveled);list.Tag="equipped-people";
   System.Windows.Automation.AutomationProperties.SetName(search,"查找背包角色");
   System.Windows.Automation.AutomationProperties.SetName(list,"背包配装与当前队伍");
   ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
   list.SelectionChanged+=(_,_)=>{
    if(filling)return;
    Present();
    if(single)Changed();
   };
   var party=source["team"].AsArray();
   for(int i=0;i<party.Count;i++){
    var key=party[i]["id"].Str();
    var line=win.MatchEquipped(source,i,key,catalog.GetValueOrDefault(key));
    team.Add(line);
    if(line.Allowed)chosen.Add(i);
   }
   foreach(var entry in catalog.Values){
    var found=team.Find(item=>item.Key==entry.Id);
    all.Add(found??win.MatchEquipped(source,party.Count<4?party.Count:-1,entry.Id,entry));
   }
   all=all.OrderByDescending(x=>x.Allowed).ThenByDescending(x=>x.Build.Ready).ThenBy(x=>x.Name).ToList();
   var rail=Docked(list,Block(tools,Back,5));
   body=Scroll(card);
   var detail=Docked(body,Block(Col(header,summary),Bar,7));
   center=Split(true,rail,detail,.242,204,318);
   var actions=Wrap(compare,apply,cancel);
   var top=Docked(T("配装齐全 "+(catalog.Count-missing)+" / "+catalog.Count,Dim,12),left:Wrap(roster,individual,pending));
   var bottom=Col(message,Docked(selection,right:actions));
   root=Docked(center,Block(top,Back,7),Block(bottom,Back,7));
   Content=root;
   void ArrangeDetail(){
    bool small=body.ActualWidth<584;
    if(small==stacked)return;
    stacked=small;Present();
   }
   body.SizeChanged+=(_,_)=>ArrangeDetail();
   Closed+=(_,_)=>running?.Cancel();
   PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape){
     if(running!=null)running.Cancel();else Close();e.Handled=true;
    }
   };
   Mode(id!=null,id);
  }
  internal void Mode(bool pick,string key=null,bool review=false){
   if(running!=null)return;
   single=pick;reviewOnly=pick&&review;
   roster.Background=B(pick?"#363A41":"#396AA3");individual.Background=B(pick&&!reviewOnly?"#396AA3":"#363A41");
   pending.Background=B(reviewOnly?"#396AA3":"#363A41");
   tools.Children.Clear();
   if(single){
    filling=true;search.Clear();onlyReady.IsChecked=unleveled.IsChecked=false;filling=false;
    tools.Children.Add(find);
    onlyReady.Visibility=reviewOnly?Visibility.Collapsed:Visibility.Visible;
    tools.Children.Add(filterBar);
   }else{
    tools.Children.Add(Wrap(Btn("全选可带入",()=>SelectMany(true)),Btn("清空",()=>SelectMany(false))));
   }
   Populate(key);
  }
  internal void SelectMany(bool enabled){
   if(single||running!=null)return;
   chosen.Clear();
   foreach(var t in team){
    bool include=t.Allowed&&enabled;if(include)chosen.Add(t.Slot);
    if(checks.TryGetValue(t.Slot,out var box))box.IsChecked=include;
   }
   Changed();
  }
  void Populate(string key=null){
   if(filling)return;
   filling=true;key??=FocusedRow?.Key;
   list.Items.Clear();checks.Clear();
   var q=search.Text.Trim();
   foreach(var row in single?all:team){
    if(single&&(reviewOnly&&row.Build.Ready||onlyReady.IsChecked==true&&!row.Build.Ready||
      unleveled.IsChecked==true&&row.Build.Unleveled==0||!(row.Name+" "+row.Key).Contains(q,StringComparison.OrdinalIgnoreCase)))continue;
    var item=new ListBoxItem{Tag=row,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=M(4,5),Margin=M(1,1)};
    var name=T((!single?(row.Slot+1)+"   ":"")+row.Name,White,14,true);
    var subtitle=row.Allowed?(row.Slot==source["team"].AsArray().Count?"加入空位 "+(row.Slot+1):"更新队员 "+(row.Slot+1)):row.Note;
    if(row.Build?.Unleveled>0)subtitle+=$"　·　+0 ×{row.Build.Unleveled}";
    var hint=Para(subtitle,row.Allowed?Green:row.Same?Dim:Gold);
    var block=Col(name,hint);
    item.ToolTip=row.Allowed?"点选核对各部位数值":row.Note;
    if(!single){
     var check=Check("",chosen.Contains(row.Slot),yes=>{
      if(yes)chosen.Add(row.Slot);else chosen.Remove(row.Slot);
      list.SelectedItem=item;Changed();
     });
     check.IsEnabled=row.Allowed;check.Margin=M(1,3);checks[row.Slot]=check;
     System.Windows.Automation.AutomationProperties.SetName(check,"带入"+row.Name);
     item.Content=Docked(block,left:check);
    }else item.Content=block;
    list.Items.Add(item);if(key==row.Key)list.SelectedItem=item;
   }
   if(list.SelectedItem==null&&list.Items.Count>0)list.SelectedIndex=0;
   if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
   filling=false;Present();Changed();
  }
  void Changed(){
   var count=SelectedCount;
   Compared=null;
   apply.Content=count>0?"带入排轴（"+count+"）":"带入排轴";
   selection.Text=count>0?"已选 "+count+" 人　·　带入后可一次撤销":single?"请选择可用的角色":"勾选要带入的队员";
   if(!stale&&single&&FocusedRow?.Build?.GapBaseline!=null){
    selection.Text="未穿戴齐全";
    Tell("如需比较补齐后的表现，请在右侧选择「试补缺件」。原排轴和背包均不变。",Blue);
   }else if(!stale)Tell(count==0&&list.Items.Count==0?"没有匹配的角色。请先确认角色、武器和圣遗物已导入同一档案。":
     "只使用本人穿戴的装备。保留排轴、开局条件和角色参数，原始背包不变。",Dim);
   Busy();
  }
  void Busy(){
   bool idle=running==null;
   roster.IsEnabled=individual.IsEnabled=center.IsEnabled=idle;
   pending.IsEnabled=idle&&catalog.Values.Any(x=>!x.Ready);
   compare.IsEnabled=apply.IsEnabled=idle&&!stale&&SelectedCount>0;
   cancel.Content=!idle?"停止":"取消";
  }
  void Tell(string text,string color){message.Text=text;message.Foreground=B(color);if(text!=Compared)message.ToolTip=null;}
  void CheckFresh(){
   if(!InventoryStore.Unchanged(snapshot.Profile)){
    stale=true;throw new InvalidOperationException("背包已更新，请关闭窗口并刷新档案后再核对。");
   }
   if(win.planDocument!=document||win.planRevision!=revision||win.previous!=before||win.plan.ToJsonString()!=before){
    stale=true;throw new InvalidOperationException("排轴已有变化，请关闭窗口并重新核对。");
   }
  }
  internal async Task ProcessSelection(bool commit){
   if(running!=null||stale||SelectedCount==0)return;
   var requested=Selection();
   using var cancel=new CancellationTokenSource();
   running=cancel;Busy();
   try{
    CheckFresh();var candidate=source.Copy();
    UseEquipped(candidate,catalog,requested.Select(x=>(x.Slot,x.Key)));
    if(commit){
     Tell("正在核对所选配装…",Blue);
     await Bridge("check",candidate,token:cancel.Token);
     cancel.Token.ThrowIfCancellationRequested();CheckFresh();
     win.WorkAtomic(()=>{win.plan=candidate;win.Mark();win.Reload();});
     win.WorkPlanChanged();
     Applied=requested.Length;Close();return;
    }
    long seed=source["fixedSeed"]?.D()>0?(long)source["fixedSeed"].D():74029;
    Compared=null;
    async Task<J> Run(J plan,string name){
     Tell("正在试算"+name+"   ·   固定种子 "+seed,Blue);
     var local=plan.Copy();local["iterations"]=1;local["fixedSeed"]=seed;
     var result=await Bridge("run",local,token:cancel.Token);
     cancel.Token.ThrowIfCancellationRequested();CheckFresh();
     return result;
    }
    var a=await Run(source,"当前排轴");var b=await Run(candidate,"所选配装");
    double old=a["dps"].D(),now=b["dps"].D();
    string delta=old==0?"":$"（{(now>old?"+":"")}{F(100*(now/old-1),2)}%）";
    Compared=$"队伍 DPS　{F(old,1)} → {F(now,1)} {delta}　·　命中 {a["hits"].AsArray().Count} → {b["hits"].AsArray().Count} 次　·　同种子 {seed}，各 1 次样本";
    var aura=win.OwnAuraChanges(source,candidate,a["selfAuraFrames"],b["selfAuraFrames"]).ToList();
    if(aura.Count>0){
      Compared+=Environment.NewLine+"模拟内累计　"+string.Join("　",aura.Take(2))+(aura.Count>2?$"　等 {aura.Count} 项":"");
      message.ToolTip=string.Join(Environment.NewLine,aura);
    }
    Tell(Compared,now>=old?Green:Gold);
   }catch(OperationCanceledException){Tell("已停止，排轴未变。",Dim);}
   catch(Exception ex){Tell(ex.Message,Gold);}
   finally{running=null;Busy();}
  }
 }
}
