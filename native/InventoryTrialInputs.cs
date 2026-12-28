using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials:Window {
  static readonly int[] caps=[20,40,50,60,70,80,90];
  static readonly string[] targetLevels=["不调整",..caps.Select(n=>n+" 级")];
  static readonly string[] targetCaps=["自动",..caps.Skip(1).Select(n=>"突破至 "+n)];
  sealed class RoleFields {
   internal int Team,Who;
   internal string Ref=>Team+"."+Who;
   internal CheckBox Enabled,Character,Weapon;
   internal CheckBox[] Artifacts;
   internal Dictionary<int,string> Force=new();
   internal TextBlock Selected=Para("",Gold);
   internal ComboBox Set,Threshold,Level,Cap,WeaponLevel,WeaponCap;
   internal Expander Criteria;
   internal TextBox Er=Box("0",52),Crit=Box("0",52),Frame=Box("0",58),Energy=Box("0",52),Bursts=Box("0",42),Cycle=Box("0",58),Every=Box("0",58);
   internal TextBox[] Talents=[Box("0",35),Box("0",35),Box("0",35)];
  }
  internal readonly ComboBox goal=Pick(["总秒伤优先","总伤害优先","缺能等待最短","指定帧伤害优先"],0,null,151);
  internal readonly ComboBox borrow=Pick(["只用本人和空闲","所选队员互借","允许向队外拆借"],0,null,156);
  internal readonly ComboBox Upgrades=Pick(["仅立即换装","分别试下一步升级","自选目标一起升级"],0,null,170);
  readonly CheckBox stable=Check("循环稳定",true,_=>{}), unknown=Check("允许装备者未提供",false,_=>{}),craft=Check("允许按明确配方合成",false,_=>{});
  readonly TextBox budget=Box("32",52),seed=Box("12345",112),samples=Box("1",44),mora=Box("",109);
  readonly StackPanel teams=Col(),targets=Col();
  readonly List<RoleFields> roleFields=[];
  readonly List<TextBox> teamNames=[];
  string[] setKeys;
  static int Integer(TextBox field,string label){
   if(!int.TryParse(field.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var value))throw new InvalidDataException("请核对非负整数　"+label);
   return value;
  }
  static double Amount(TextBox field,string label){
   if(!double.TryParse(field.Text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value)||!double.IsFinite(value))
     throw new InvalidDataException("请核对数值　"+label);
   return value;
  }
  static int GoalLevel(ComboBox choice)=>choice.SelectedIndex>0?caps[choice.SelectedIndex-1]:0;
  Obj Settings(){
    if(!long.TryParse(seed.Text.Trim(),out var chosenSeed)||chosenSeed<1||chosenSeed>4294967295L)throw new InvalidDataException("固定种子需为 1 至 4294967295 的整数。");
    if(gaps!=null)return GapSettings(chosenSeed);
    var roles=new Arr();var custom=new Arr();var names=new Arr();var limits=new Arr();
    for(int t=0;t<teamLimits.Count;t++)limits.Add(teamLimits[t].Read(t,goal.SelectedIndex==3));
    foreach(var name in teamNames)names.Add(name.Text.Trim());
    foreach(var r in roleFields.Where(x=>x.Enabled.IsChecked==true)){
      var slots=new Arr();
      for(int i=0;i<5;i++)if(r.Artifacts[i].IsChecked==true)slots.Add(i);
      if(r.Weapon.IsChecked==true)slots.Add(5);
      var force=new Obj();
      foreach(var n in slots)if(r.Force.TryGetValue(n.I(),out var id))force[n.Str()]=id;
      roles.Add(new Obj{{"force",force},{"team",r.Team},{"who",r.Who},{"slots",slots},{"character",r.Character.IsChecked==true},
        {"er",Amount(r.Er,"充能下限")},{"crit",Amount(r.Crit,"暴击下限")},{"frame",Integer(r.Frame,"关键帧")},{"energy",Amount(r.Energy,"能量下限")},
        {"bursts",Integer(r.Bursts,"全轴最少爆发")},{"cycle",Integer(r.Cycle,"每轮帧数")},{"energyEvery",Integer(r.Every,"能量检查间隔")},{"set",r.Set.SelectedIndex<=0?"":setKeys[r.Set.SelectedIndex-1]},
        {"pieces",r.Set.SelectedIndex>0&&EarlySets.Crown(setKeys[r.Set.SelectedIndex-1])?1:r.Threshold.SelectedIndex==0?2:4}});
      if(Upgrades.SelectedIndex==2){
        var talents=r.Talents.Select(x=>Integer(x,"基础天赋目标")).ToArray();
        var level=GoalLevel(r.Level);var weapon=GoalLevel(r.WeaponLevel);
        var asc=r.Cap.SelectedIndex;var weaponAsc=r.WeaponCap.SelectedIndex;
        if(level>0||asc>0||weapon>0||weaponAsc>0||talents.Any(n=>n>0))
         custom.Add(new Obj{{"role",r.Ref},{"level",level},{"ascend",asc},{"weaponLevel",weapon},{"weaponAscend",weaponAsc},
          {"talents",new Arr(talents.Select(n=>(J)n).ToArray())}});
      }
    }
    if(roles.Count==0)throw new InvalidDataException("请选择至少一名队员。");
    if(Upgrades.SelectedIndex==2&&custom.Count==0)throw new InvalidDataException("请展开左侧「自选升级目标」，填写目标等级或天赋。");
    return new Obj{{"seed",chosenSeed},{"budget",Integer(budget,"候选预算")},{"samples",Integer(samples,"样本数")},{"roles",roles},{"teamNames",names},{"limits",limits},
      {"moraLimit",string.IsNullOrWhiteSpace(mora.Text)?null:Integer(mora,"摩拉支出上限")},{"stable",stable.IsChecked==true},{"allowUnknown",unknown.IsChecked==true},
      {"craft",craft.IsChecked==true},{"goal",new[]{"dps","total","wait","window"}[goal.SelectedIndex]},
      {"borrow",new[]{"none","team","all"}[borrow.SelectedIndex]},{"upgrades",new[]{"none","steps","custom"}[Upgrades.SelectedIndex]},{"targets",custom}};
  }
  internal void SetGearChoice(int team,int who,Dictionary<int,string> chosen){
    var r=roleFields.Single(v=>v.Team==team&&v.Who==who);
    r.Force=new(chosen);
    foreach(var slot in chosen.Keys){
      if(slot==5)r.Weapon.IsChecked=true;
      else r.Artifacts[slot].IsChecked=true;
    }
    r.Selected.Text=string.Join("　",chosen.OrderBy(p=>p.Key).Select(p=>(p.Key==5?"武器":r.Artifacts[p.Key].Content)+" #"+p.Value[..8]));
    r.Selected.Visibility=chosen.Count==0?Visibility.Collapsed:Visibility.Visible;
    InvalidateResult();
  }
  void AddTeamFields(int t){
   var p=plans[t];var box=Box("队"+(t+1),118);box.MaxLength=32;
   teamNames.Add(box);
   var group=Col(Wrap(T("第 "+(t+1)+" 队",Gold,14,true),T("预留名"),box,T(p["duration"]+" 秒",Dim,12)),Para(p["title"].Str()));
   var metric=new TeamMetricFields(win,p);teamLimits.Add(metric);
   metric.Panel.IsExpanded=goal.SelectedIndex==3;
   group.Children.Add(metric.Panel);
   var available=snapshot.Items.Where(x=>!x["missing"].Yes()&&!x["omit"].Yes()&&x["usable"]?.Yes()!=false).ToList();
   for(int i=0;i<p["team"].AsArray().Count;i++){
    var actor=p["team"][i]["id"].Str();
    var person=win.people.GetValueOrDefault(actor);
    var key=actor.StartsWith("aether",StringComparison.Ordinal)||actor.StartsWith("lumine",StringComparison.Ordinal)?"traveler":actor;
    var name=person?["name"].Str()??actor;
    var hasCharacter=available.Any(x=>x["kind"].Str()=="characters"&&x["key"].Str()==actor);
    var hasWeapon=available.Any(x=>x["kind"].Str()=="weapons"&&x["type"].Str()==person?["type"].Str()&&x["location"]!=null&&
      (x["location"].Str()==key||x["location"].Str()==""));
    var r=new RoleFields{Team=t,Who=i,Enabled=Check(name,i==0,_=>{}),Character=Check("档案练度",hasCharacter,_=>{}),
      Weapon=Check("背包武器",hasWeapon,_=>{}),Set=Pick(new[]{"不限套装"}.Concat(setKeys.Select(k=>win.db["sets"][k].Str())),0,null,200),
      Threshold=Pick(["2 件","4 件"],1,null,77),Level=Pick(targetLevels,0,null,92),Cap=Pick(targetCaps,0,null,112),
      WeaponLevel=Pick(targetLevels,0,null,92),WeaponCap=Pick(targetCaps,0,null,112)};
    int previousThreshold=1;bool singlePiece=false;
    r.Set.SelectionChanged+=(_,_)=>{
      bool crown=r.Set.SelectedIndex>0&&EarlySets.Crown(setKeys[r.Set.SelectedIndex-1]);
      if(crown==singlePiece)return;
      singlePiece=crown;
      if(crown)previousThreshold=Math.Max(0,r.Threshold.SelectedIndex);
      r.Threshold.ItemsSource=crown?new[]{"1 件"}:new[]{"2 件","4 件"};
      r.Threshold.SelectedIndex=crown?0:previousThreshold;
      r.Threshold.IsEnabled=!crown;
    };
    r.Enabled.FontWeight=FontWeights.Bold;r.Character.IsEnabled=hasCharacter;
    if(!hasCharacter){r.Character.ToolTip="此档案没有对应角色，沿用排轴的人物参数。";ToolTipService.SetShowOnDisabled(r.Character,true);}
    r.Artifacts=Enumerable.Range(0,5).Select(n=>{
      var has=available.Any(x=>x["kind"].Str()=="artifacts"&&x["slot"].I()==n&&x["location"]!=null&&(x["location"].Str()==key||x["location"].Str()==""));
      var b=Check(new[]{"花","羽","沙","杯","冠"}[n],has,_=>{});b.ToolTip=win.db["parts"][n].Str();return b;
    }).ToArray();
    roleFields.Add(r);
    var thresholds=r.Criteria=new Expander{Header="套装、面板与循环要求",Foreground=B(Blue),Margin=M(),Content=Col(
     Wrap(r.Set,r.Threshold),Wrap(T("充能 ≥"),r.Er,T("%   暴击 ≥"),r.Crit,T("%")),
     Wrap(T("起始 F"),r.Frame,T("能量 ≥"),r.Energy),
     Wrap(T("每隔"),r.Every,T("帧复查能量，0 仅查一次")),
     Wrap(T("全轴 Q ≥"),r.Bursts,T("每"),r.Cycle,T("帧至少 1 次 Q")),
     Para("0 为不约束。面板取 F0，各样本取最小值。每轮爆发按首个样本的完整时间窗核对。"))};
    var slots=Wrap(r.Artifacts);
    slots.Children.Add(Btn("指定单件",()=>{
      var picker=new InventoryChoice(win,this,snapshot,actor,r.Force);
      picker.ShowDialog();
      if(picker.Accepted)SetGearChoice(r.Team,r.Who,picker.Chosen);
    }));
    r.Selected.Visibility=Visibility.Collapsed;
    var edit=Col(slots,r.Selected,thresholds);
    var upgrade=Col(T("第 "+(t+1)+" 队  ·  "+name,Gold,13,true),Wrap(T("角色"),r.Level,r.Cap),
      Wrap(T("天赋 A / E / Q"),r.Talents[0],r.Talents[1],r.Talents[2]),Wrap(T("武器"),r.WeaponLevel,r.WeaponCap));
    void Toggle(){var selected=r.Enabled.IsChecked==true;edit.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
      r.Character.IsEnabled=selected&&hasCharacter;r.Weapon.IsEnabled=selected;upgrade.Visibility=edit.Visibility;}
    r.Enabled.Click+=(_,_)=>Toggle();Toggle();
    group.Children.Add(Block(Col(Wrap(r.Enabled,r.Character,r.Weapon),edit),i%2==0?"#2C3138":"#24282F",3));
    targets.Children.Add(upgrade);
   }
   teams.Children.Add(Block(group,Back,4));
  }
  async void AddPlan(){
   if(plans.Count>=4){status.Text="同次最多试算 4 支队伍。";return;}
   var selector=new Microsoft.Win32.OpenFileDialog{Filter="本机排轴方案|*.json"};
   if(selector.ShowDialog(this)!=true||running!=null)return;
   await AttachPlan(selector.FileName);
  }
  internal async Task AttachPlan(string filename){
   if(plans.Count>=4||running!=null||closed)return;
   using var cts=running=new CancellationTokenSource();Enable();
   try{
    var text=InventoryStore.ReadFiles([filename],cts.Token)[0]["text"].Str();
    var p=J.Parse(text.TrimStart('\uFEFF'),nodeOptions:null,documentOptions:new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=64});
    await Bridge("check",p,token:cts.Token);cts.Token.ThrowIfCancellationRequested();
    if(closed)return;
    plans.Add(p);AddTeamFields(plans.Count-1);UpdateTeams();InvalidateResult();
   }catch(Exception e){status.Text=cts.IsCancellationRequested?"已停止附加方案。":"附加方案无法读取。"+e.Message;}
   finally{running=null;Enable();}
  }
  internal void RemovePlan(){
    if(plans.Count<=1)return;
    int n=plans.Count-1;plans.RemoveAt(n);teamNames.RemoveAt(n);teamLimits.RemoveAt(n);teams.Children.RemoveAt(n);
    var removed=roleFields.RemoveAll(r=>r.Team==n);
    targets.Children.RemoveRange(targets.Children.Count-removed,removed);
    UpdateTeams();InvalidateResult();
  }
  void UpdateTeams(){
    copyTeam.ItemsSource=plans.Select((p,i)=>"第 "+(i+1)+" 队 · "+p["title"]).ToArray();copyTeam.SelectedIndex=0;
    copyTeam.Visibility=plans.Count>1?Visibility.Visible:Visibility.Collapsed;
  }
  FrameworkElement Inputs(){
   setKeys=win.db["sets"].Pairs().OrderBy(k=>k.Value.Str()).Select(k=>k.Key).ToArray();
   var p=plans[0];seed.Text=p["fixedSeed"]?.Str()??"12345";samples.Text=Math.Clamp(p["iterations"].I(),1,3).ToString();
   stable.IsChecked=!p["ignore"].Yes();
   stable.ToolTip="每名队员的平均缺能等待不得增加，所有样本中最少的爆发次数不得减少。";
   if(gaps!=null)return GapInputs(p);
   mora.ToolTip="留空只受背包和预留限制。填 0 只允许不消耗摩拉的候选。";
   var custom=new Expander{Header="自选升级目标",Foreground=B(Blue),IsExpanded=true,Content=Col(
     Para("0 为不调整。填目标等级而非增量。需勾选相应的档案练度或武器。"),targets)};
   custom.Visibility=Visibility.Collapsed;
   Upgrades.SelectionChanged+=(_,_)=>custom.Visibility=Upgrades.SelectedIndex==2?Visibility.Visible:Visibility.Collapsed;
   AddTeamFields(0);UpdateTeams();
   goal.SelectionChanged+=(_,_)=>{if(goal.SelectedIndex==3)foreach(var row in teamLimits)row.Panel.IsExpanded=true;};
   var controls=Col(
      T("试算条件",White,15,true),Wrap(goal,stable),Wrap(T("候选上限"),budget,T("样本"),samples),Wrap(T("固定种子"),seed),
      Para("与原排轴比较，共用目标、时长、种子和样本数。多队目标按各队结果之和排序。"),
      T("占用与借用",White,14,true),Wrap(borrow,unknown),
      Para("未选角色固定。仅勾选的部位采用指定件，否则保留原轴参数。预留名须与库存里的名称一致。"),
      Wrap(Btn("附加本机方案",AddPlan),Btn("移除末队",RemovePlan)),
      teams,T("资源预算",White,14,true),Wrap(Upgrades),Wrap(T("摩拉支出上限"),mora),Wrap(craft),
      custom,Para("经验按当前等级 0 进度估计到突破点，不抵扣溢出或随机返还。支出只作对照，不扣库存。"));
   return TrialControls(controls);
  }
  FrameworkElement TrialControls(StackPanel controls){
   controls.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,_)=>InvalidateResult()));
   controls.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler((_,_)=>InvalidateResult()));
   controls.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,e)=>{if(e.OriginalSource is CheckBox)InvalidateResult();}));
   return Scroll(Block(controls,PanelBg,6));
  }
 }
}
