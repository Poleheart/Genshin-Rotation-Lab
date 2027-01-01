namespace Rotation;
partial class MainWin {
 TabControl tabs=new();
 TextBox find=Box("",140);
 ComboBox eventFilter,actorFilter;
 DataGrid log=Table(("帧","Frame",62),("归属","Who",94),("事件","Kind",100),("说明","Desc",0));
 DataGrid hits=Table(("帧","Frame",56),("角色","Who",95),("伤害来源","Skill",0),("反应","Reaction",88),("暴击","Critical",44),("伤害","Amount",91),("目标","Target",56),("元素","Element",76));
 DataGrid sources=Table(("角色","Who",95),("来源","Desc",0),("平均命中","Value",80),("每秒伤害","SourceDps",90),("占比","SourceShare",75));
 DataGrid energy=Table(("角色","Who",96),("站场 / 秒","Value",88),("剩余能量","Extra",82),("等待原因 / 秒","Desc",0));
 DataGrid enemy=Table(("帧","Frame",68),("目标","Who",115),("行动与机制","Desc",186),("详情","Info",0));
 Border frameBody=new();
 Item[] events=[];
 TextBlock filterCount=T("",Dim,11);
 void InitTabs(){
   void Tab(string name,UIElement content)=>tabs.Items.Add(new TabItem{Header=name,Content=content});
   frameBody.IsVisibleChanged+=(_,_)=>{if(frameBody.IsVisible&&result!=null)PaintFrame();};
   var forHits=new Border();var forEvents=new Border();
   var lower=Btn("试降选中队员充能",()=>{
    if(energy.SelectedItem is not Item {Actor:>=0} row)return;
    if(row.Actor>=hitActorIds.Length||plan["team"].At(row.Actor)?["id"].Str()!=hitActorIds[row.Actor]){
     status.Text="队伍已变化，请重新模拟后选择队员。";return;
    }
    OpenRotationAdvice(false,energyGoal:(row.Actor+1)+" 号位能少带多少充能？");
   },false,"选中一名队员，按当前排轴验证降低充能后会不会推迟爆发。");
   lower.IsEnabled=false;
   energy.SelectionChanged+=(_,_)=>lower.IsEnabled=energy.SelectedItem is Item {Actor:>=0};
   var chargeTools=Wrap(Btn("全队充能诊断",()=>OpenRotationAdvice(false,energyGoal:"全队充能诊断"),false,
    "用当前排轴重新核对缺能、冷却和接球。"),lower);
   Tab("逐帧",Scroll(frameBody));Tab("逐击",Docked(hits,forHits));Tab("战斗日志",Docked(log,forEvents));Tab("伤害构成",sources);Tab("能量",Docked(energy,chargeTools));Tab("敌人",enemy);
   eventFilter=Pick(["全部事件"],0,null,119);actorFilter=Pick(["全部角色"],0,null,107);
   mainHitLens=new(this,hits,find,Filter,true);
   eventFilter.SelectionChanged+=(_,_)=>{if(!changing){if(tabs.SelectedIndex!=2)tabs.SelectedIndex=2;Filter();}};
   actorFilter.SelectionChanged+=(_,_)=>{if(!changing){mainHitLens.PickActor(actorFilter.SelectedIndex);if(tabs.SelectedIndex!=1&&tabs.SelectedIndex!=2)tabs.SelectedIndex=2;Filter();}};
   find.TextChanged+=(_,_)=>{if(tabs.SelectedIndex!=1&&tabs.SelectedIndex!=2)tabs.SelectedIndex=2;Filter();};
   var filters=ReportFilters();
   tabs.SelectionChanged+=(_,e)=>{
     if(e.Source!=tabs)return;
     forHits.Child=forEvents.Child=null;
     if(tabs.SelectedIndex==1||tabs.SelectedIndex==2){
       Display(eventFilter,tabs.SelectedIndex==2);Display(mainHitLens.Tools,tabs.SelectedIndex==1);
       (tabs.SelectedIndex==2?forEvents:forHits).Child=filters;
     }
     if(!changing)Filter();
   };
   LinkDebugTable(log);LinkDebugTable(hits);
   log.SelectionChanged+=(_,_)=>{if(log.SelectedItem is Item a)ReportPosition(a.Frame,a.Index,false);};
   hits.SelectionChanged+=(_,_)=>{if(hits.SelectedItem is Hit a)ReportPosition(a.Frame,a.Index,true);};
   enemy.SelectionChanged+=(_,_)=>{if(enemy.SelectedItem is Item a)Seek(a.Frame);};
   hits.MouseDoubleClick+=(_,_)=>{if(hits.SelectedItem is Hit h)InspectHit(h);};
   foreach(var t in new[]{log,enemy})t.MouseDoubleClick+=(_,_)=>{if(t.SelectedItem is Item a)InspectEvent(a,t==log);};
   viewHost.Child=Docked(tabs);
 }
 UIElement ReportFilters(){
   actorFilter.ToolTip="只看选定角色";
   eventFilter.ToolTip="按事件筛选，例如草种子、草露与幻戏、元素附着或召唤物与领域。";
   find.ToolTip="输入角色、伤害来源或事件关键字";
   find.Width=double.NaN;find.MinWidth=74;
   var box=new Grid();
   box.Children.Add(find);
   var ghost=T("搜索记录",Dim,12);ghost.Margin=M(12,0);ghost.IsHitTestVisible=false;
   box.Children.Add(ghost);
   void Hint()=>Display(ghost,find.Text.Length==0&&!find.IsKeyboardFocused);
   find.TextChanged+=(_,_)=>Hint();find.IsKeyboardFocusedChanged+=(_,_)=>Hint();
   var clear=QuietAction("清除",()=>{if(tabs.SelectedIndex==1){mainHitLens.Apply(HitSelection.All);return;}actorFilter.SelectedIndex=0;eventFilter.SelectedIndex=0;find.Clear();},"清除角色、事件和关键字筛选");
   var row=Docked(box,left:Row(actorFilter,eventFilter),right:Row(mainHitLens.Tools,clear));
   row.SizeChanged+=(_,_)=>{
     var width=UiUnits(row.ActualWidth);
     actorFilter.Width=width>506?124:width>352?99:73;
     eventFilter.Width=width>506?147:width>352?111:79;
     clear.Content=width>352?"清除":"×";
     find.MinWidth=width>352?74:28;
   };
   filterCount.TextWrapping=TextWrapping.Wrap;
   filterCount.Margin=new Thickness(9,1,5,4);
   return Col(row,filterCount);
 }
 static string LogQuery(string s)=>s.Trim().Replace("丰壤之核","丰穰之核").Replace("丰饶之核","丰穰之核");
 static string SeedSummary(IEnumerable<Item> rows){
   int spawned=0,rich=0,deceit=0,bursts=0;
   foreach(var e in rows){
     if(e.Desc.StartsWith("生成草原核"))spawned++;
     else if(e.Desc.Contains("转化为丰穰之核"))rich++;
     else if(e.Desc.Contains("转化为诳言之核"))deceit++;
     else if(e.Desc.StartsWith("丰穰之核迸发"))bursts++;
   }
   return $"生成 {spawned}    转丰穰之核 {rich}    丰穰迸发 {bursts}    转诳言之核 {deceit}";
 }
 static string DewSummary(IEnumerable<Item> rows)=>
   $"单次样本    幻戏 {rows.Count(i=>i.Desc.StartsWith("施放幻戏"))}    普通重击 {rows.Count(i=>i.Desc.StartsWith("普通重击"))}";
 void ShowReaction(string kind){
   tabs.SelectedIndex=2;actorFilter.SelectedIndex=0;find.Clear();eventFilter.SelectedItem=kind;Filter();
 }
 void Filter(){
  if(result==null||changing)return;
  int a=actorFilter.SelectedIndex-1;string k=eventFilter.SelectedIndex>0?eventFilter.SelectedItem?.ToString():"",q=LogQuery(find.Text);if(q=="草种子"&&k=="")k=q;
  bool Match(string s)=>s.Contains(q,StringComparison.OrdinalIgnoreCase);
  if(q=="草种子")q="";filterCount.Text="";filterCount.Tag=null;filterCount.ToolTip=null;filterCount.Foreground=B(Dim);
  if(tabs.SelectedIndex==2){
   var list=events.Where(l=>(a<0||l.Actor==a)&&(string.IsNullOrEmpty(k)||k==l.Kind)&&Match(l.Who+l.Kind+l.Desc)).ToList();
   log.ItemsSource=list;filterCount.Text=q==""&&a<0?k switch{"草露与幻戏"=>DewSummary(list),"草种子"=>SeedSummary(list),_=>list.Count+" 条"}:list.Count+" 条";
  }else if(tabs.SelectedIndex==1){
   mainHitLens.Refresh(filterCount);
  }else if(tabs.SelectedIndex==0)PaintFrame();
 }
 void BindReport(TraceRun recorded=null){
  ForgetPreviousHit();reportRevision++;
  decisionRevision=J.DeepEquals(plan,actual)?planRevision:-1;decisionIndex=null;
  recording=recorded;
  var d=result;changing=true;
  chart.Names=d["ids"].AsArray().Select(i=>Name(i.Str())).ToArray();chart.Colors=d["ids"].AsArray().Select(i=>ColorOf(i.Str())).ToArray();
  chart.Total=d["frames"].AsArray().Count-1;
  chart.Hits=d["hits"].AsArray().Select((h,i)=>new Hit(h[0].I(),h[1].I(),Who(h[1].I()),h[2].Str(),h[3].Str(),h[4].Str(),h[5].Yes(),h[6].I(),h[7].D(),h[8].Str(),i){
   Kind=h.At(9)?["kind"].Str()??"",DisplayDamage=h.At(9)?["display"].D(h[7].D())??h[7].D()
  }).ToArray();
  chart.DefeatFrame=d["enemyDefeat"]?["frame"].I()??-1;
  events=d["events"].AsArray().Select((e,i)=>new Item(e[0].I(),Who(e[1].I()),e[2].Str(),e[3].Str(),e[4].Str(),Actor:e[1].I(),Index:i)).ToArray();
  chart.Seeds=events.Where(e=>e.Kind=="草种子").ToArray();
  chart.Stars=events.Where(e=>e.Kind=="星烁反应").ToArray();
  legend.Text=(chart.Seeds.Length>0?"草种子   绿 生成   蓝 转化   黄 消耗    ":"")+(chart.Stars.Length>0?"星烁   蓝 辉域   绿 风旋   黄 结束":"");
  chart.Bars=d["bars"].AsArray().Select(b=>new Segment(b[0].I(),b[1].I(),b[2].I(),b[3].Str(),b[4].Str())).ToArray();
  chart.Fit();timelineSlider.Maximum=chart.Total;
  hitActorIds=d["ids"].AsArray().Select(i=>i.Str()).ToArray();mainHitLens.Rebind();
  var old=eventFilter.SelectedItem?.ToString();
  eventFilter.ItemsSource=new[]{"全部事件","草种子","草露与幻戏","星烁反应","元素附着","召唤物与领域"}.Concat(events.Select(e=>e.Kind)).Distinct().ToArray();eventFilter.SelectedItem=old;if(eventFilter.SelectedIndex<0)eventFilter.SelectedIndex=0;
  changing=false;
  sources.ItemsSource=d["sources"].AsArray().Select(s=>new Item(0,Who(s[0].I()),"",s[1].Str(),Value:F(s[3].D(),1)){
    SourceDps=s[2].D(),SourceShare=100*s[2].D()/Math.Max(1,d["dps"].D())}).ToList();
  string[] blocked=["能量不足","战技冷却","爆发冷却","切人冷却","冲刺冷却","体力不足","动作间隔"];
  energy.ItemsSource=d["energy"].AsArray().Select(row=>new Item(0,Who(row[0].I()),"",string.Join("  ",blocked.Take(Math.Max(0,row.AsArray().Count-3)).Select((n,i)=>row[3+i].D()>.004?n+" "+F(row[3+i].D(),2):"").Where(s=>s!="")),"",F(row[1].D(),2),F(row[2].D(),1),Actor:row[0].I())).ToList();
  enemy.ItemsSource=events.Where(x=>x.Kind is "怪物阶段" or "敌人行动").Select(x=>{
    var lines=x.Info.Split('\n');
    var head=lines.FirstOrDefault(s=>s.StartsWith("目标 "));
    var fields=head?.Split(" · ",3);
    if(x.Kind=="敌人行动"&&fields?.Length==3){
      string prefix="#"+fields[0][3..].Trim()+" "+fields[1]+" · ";
      return x with{Who=prefix[..^3],Desc=x.Desc.StartsWith(prefix)?x.Desc[prefix.Length..]:x.Desc,Info=fields[2]+"　"+string.Join("　",lines.Skip(1))};
    }
    if(fields?.Length==3&&(fields[1] is "首领" or "增援" or "机关"||result?["encounter"]!=null)){
      return x with{Who=fields[1]+head[2..].Split('·')[0].TrimEnd(),Info=fields[2]+"　"+string.Join("　",lines.Skip(1))};
    }
    return x with{Who=head??x.Who,Info=x.Info.Replace("\n","  ")};
  }).Concat(EnemyChoice.Rows(d,Who)).OrderBy(item=>item.Frame).ToList();
  UpdateDecisionCells();RefreshPanelData();Metrics();BindDebug();Seek(recording==null?Math.Min(current,chart.Total):instruction?.Frame??recording.Start);Filter();
 }
 void Seek(int f){
  if(archivePane!=null){current=Math.Clamp(f,0,chart.Total);FollowFrame();return;}
  if(result==null)return;
  current=Math.Clamp(f,0,chart.Total);changing=true;timelineSlider.Value=current;frameNum.Maximum=chart.Total;frameNum.Text=current.ToString();changing=false;
  FollowFrame();RefreshFrameStatus();
   frameLabel.Text=$"/ {chart.Total}    {current/60d:0.0000} s";chart.Center(current);UpdatePanels(true);
  if(tabs.SelectedIndex==0&&frameBody.IsVisible)PaintFrame();
 }
 void Jump(int dir){
  var next=dir>0?chart.Hits.FirstOrDefault(h=>h.Frame>current):chart.Hits.LastOrDefault(h=>h.Frame<current);
  if(next!=null){Seek(next.Frame);tabs.SelectedIndex=0;}
 }
 static string[] attributes=["当前生命值","生命值上限","当前元素能量","能量上限","战技冷却帧","爆发冷却帧","战技次数","生命之契","攻击力","防御力","元素精通","元素充能效率%","暴击率%","暴击伤害%"];
 static bool EmptyResource(KeyValuePair<string,J> entry)=>entry.Value.D(double.NaN)==0;
 static string ResourceValue(KeyValuePair<string,J> entry){
   var (name,value)=entry;
   return name is "草露进度%" or "移动速度加成%" or "受到伤害变化%" or "受到削韧降低%"?
     $"{name[..^1]} {value.D():0.###}%":value?.GetValueKind()==JsonValueKind.Number&&Math.Abs(value.D())>=.001?
     $"{name} {value.D():0.###}":name+" "+value;
 }
 new string Resources(J u)=>string.Join("    ",u[15].Pairs().Select(ResourceValue));
 UIElement FrameResources(Border host,J data,EffectVisibility settings){
   var rows=Col();int zeroCount=0;
   var team=data[7].AsArray();
   // Collapse identical values only if every party member actually reports them.
   // Expanded mode shows each raw entry in the original order.
   var shared=new HashSet<string>();
   void AddRow(string who,string color,IEnumerable<KeyValuePair<string,J>> values){
     var items=Wrap();
     foreach(var entry in values){
       if(EmptyResource(entry)){zeroCount++;if(!settings.ShowZeros)continue;}
       var item=T(ResourceValue(entry),White,12);
       item.Margin=M(5,3);item.ToolTip=entry.Key+" "+entry.Value;
       items.Children.Add(item);
     }
     if(items.Children.Count==0)return;
     var title=T(who,color,12,true);
     title.Width=PreferenceTheme.TypeSize(75);title.ToolTip=who;title.VerticalAlignment=VerticalAlignment.Top;
     rows.Children.Add(Docked(items,left:title));
   }
   if(team.Count>1&&!settings.ShowZeros){
     var common=team[0][15].Pairs().Where(pair=>!EmptyResource(pair)&&team.Skip(1).All(u=>
       u[15] is Obj other&&other.TryGetPropertyValue(pair.Key,out var val)&&J.DeepEquals(val,pair.Value))).ToList();
     foreach(var pair in common)shared.Add(pair.Key);
     AddRow("全队",Dim,common);
   }
   for(int i=0;i<team.Count;i++)AddRow(Who(i),chart.Colors[i],team[i][15].Pairs().Where(pair=>!shared.Contains(pair.Key)));
   var target=BattleColors.Paragraph(FrameTargets(data));
   if(zeroCount==0)rows.Children.Add(target);
   else{
     var toggle=QuietAction((settings.ShowZeros?"▾ 收起":"▸ 展开")+"零值 · "+zeroCount+" 项",()=>{
       settings.ShowZeros=!settings.ShowZeros;DrawFrame(host);SaveWorkspace();
     },"切换当前分区的零值资源。角色完整属性、本帧 JSON 和全帧 CSV 始终保留所有值。");
     WorkspaceControl(toggle,"frame.zeros","显示或收起零值资源");
     rows.Children.Add(Docked(target,right:toggle));
   }
   return rows;
 }
 string Effects(J u,int f)=>string.Join("    ",result["mods"][u[14].I()].AsArray().Select(e=>e[0].Str()+" "+(e[1].I()<0?"常驻":(e[1].I()-f)+"帧")));
 static string PhaseTarget(J t){
   var prefix=$"{t[9]} {t[0]} · {t[10]}　{t[4]}";
   if(t.At(18) is Obj extra){
     if(extra["generation"].I()>0)prefix+=$"　位置 {extra["slot"]} · 第 {extra["generation"]} 次登场";
     if(extra["id"]!=null){
       if(extra["height"].D()>0)prefix+=$"　最低触达 {extra["height"].D():0.##} 米";
       if(extra["wave"].I()>0)prefix+=$"　第 {extra["wave"]} 轮";
       if(extra["broken"].Yes())prefix+="　已破盾";
       if(extra["armor"].Yes())prefix+="　装甲";
       if(extra["sharedShield"]!=null)prefix+=$"　共享护盾 {extra["sharedShield"].D():0.##}";
       if(extra["shaved"].D()>0)prefix+=$"　累计削盾 {extra["shaved"].D():0.##}";
       if(extra["feedback"].D()>0)prefix+=$"　机制返伤 {extra["feedback"].D():N1}";
       if(extra["counters"] is Obj state)foreach(var (label,v) in state)prefix+=$"　{label} {v}";
       if(extra["clocks"] is Obj clocks)foreach(var (label,v) in clocks)prefix+=$"　{label}剩余 {v} 帧";
       if(extra["links"] is Obj links)foreach(var (_,link) in links)if(link["open"].Yes())prefix+=$"　{link["name"]}已开放";
     }else if(extra["counters"] is Obj counts){
        prefix+=$"　切换 {extra["transitions"]} 次　受到伤害提高 {extra["taken"].D()*100:0.##}%";
        foreach(var (key,value) in counts)prefix+=$"　{key} {value}";
        string[] labels=["临时爆发","控制"];
        int k=0;
        foreach(var id in new[]{"permits","controls"}){
           if(extra[id] is Arr frames)for(int i=0;i<frames.Count;i++)
              if(frames[i].I()>0)prefix+=$"　队员{i+1} {labels[k]} {frames[i]} 帧";
           k++;
        }
     }
   }
   if(t[12].D()<=0)return prefix;
   return prefix+$"　生命值 {F(t[2].D())} / {F(t[12].D())}　护盾 {F(t[3].D())}"+
      (t[5].D()>0?$"　无敌 {t[5]} 帧":"")+(t[11].Yes()?$"　位置 ({t[13].D():0.##}, {t[14].D():0.##})　"+(t[1].Str()==""?"无附着":t[1].Str()):"")+
      $"　累计扣血 {F(t[17].D(),1)}　吸收 {F(t[16].D(),1)}";
 }
 string Targets(J a)=>string.Join("\n",a.AsArray().Where(EncounterReadout.Visible).Select(t=>EncounterReadout.Special(t)?EncounterReadout.Details(t):t.At(9)!=null?PhaseTarget(t):"目标 "+t[0]+"   "+(t[1].Str()==""?"无附着":t[1].Str())+(t.At(2)!=null&&t[2].Str()!=""?$"   生命 {F(t[2].D())}  {t.At(4)}   阶段计量 {t.At(3)}  剩余 {t.At(5)} 帧":"")+(t.At(6).Str().Length>0?"   免疫"+t[6]:"")));
 string FrameTargets(J x){
   var readout=Targets(x[8]);
  foreach(var t in x[8].AsArray())if(t.At(19) is Arr {Count:>=24} m){
   var state=m[3].I()>0?"瞄准":m[4].I()>0?"已锁定":m[5].I()>0?"判定中":m[6].I()>0?"收招":"";
   var cue=state switch{
    "瞄准"=>$"　{m[8]} 帧后锁定",
    "已锁定"=>$"　{m[9]} 帧后判定",
    "判定中"=>$"　含本帧剩余 {m[10]} 帧",
    _=>""
   };
   readout+=$"\n目标 {t[0]}　距前台 {m[2].D():0.##} 米";
   if(state!="")readout+=$"　{state} · 第 {m[7]} 段"+cue;
   if(m[19].I()>0)readout+="　留场区域 "+m[19];
   if(m[21].D()>0)readout+="　本帧我方护盾吸收 "+F(m[21].D(),1);
   if(m[20].D()>0)readout+="　本帧我方扣血 "+F(m[20].D(),1);
  }
   if(x.At(11) is not Arr rows)return readout;
   foreach(var row in rows){
     var weight=row[3].I()>0?"重量 "+row[3]:"固定";
     readout+=$"\n目标 {row[0]}   位置 ({row[1]}, {row[2]}) 米   {weight}   攻击力系数 ×{row[4]}";
     if(row.At(5)?.I()>0)readout+="   石化剩余 "+row[5]+" 帧";
   }
   return readout;
 }
 string Shields(J a)=>string.Join("  ",a.AsArray().Select(t=>t[0]+"  吸收量 "+t[1]+"  至第 "+t[2]+" 帧"));
 string Stars(J x)=>string.Join("    ",x[10].AsArray().Select(t=>{
   int n=t[4].I();
   if(t[0].Str()=="field"){
     double dmg=t.At(9)?.D()??(n>0?28+n:20),power=t.At(8)?.D()??(n>0?1.4+n*.05:1);
     var bonus=t[6].Yes()?$"冰雷 +{dmg:0.######}%  星超导 ×{power:0.00####}":"角色在领域外";
     return $"极星辉域 #{t[1]}    剩余 {t[2]} 帧    冻存 {t[3]}/{t.At(7)?.I()??12}    {t[5]} 帧后释放    生效 {n} 层    {bonus}";
   }
   var spec=t.At(10)!=null?$"引爆倍率 ×{t[10].D():0.######}    半径 {t[11].D():0.######} 米":t[3].I()>=3?"大风旋":"小风旋";
   return (t[4].Yes()?"流荡风旋":"星辉风旋")+$" #{t[1]}    {t[3]}/{t.At(7)?.I()??6}    {spec}    距自然引爆 {t[2]} 帧";
  }));
 void PaintFrame(){DrawFrame(frameBody);}
 static TextBlock FrameDamageLabel(double amount,bool total){
   var label=total?T("累计 "+PreferenceTables.Damage(amount)):T("当帧 "+PreferenceTables.Damage(amount,1),Green,13,true);
   label.ToolTip=total?"截至本帧采样时已经结算的伤害。回调可能晚于命中，尚未结算的命中会在稍后计入。":"按逐击日志的命中帧合计。结算时点可能不同，可对照「累计」和下一帧。";
   return label;
 }
 void DrawFrame(Border frameBody,bool standalone=false){
  if(result==null)return;
  var x=result["frames"][current];int active=x[0].I();
  var box=Col(Block(Wrap(T("F"+current,Blue,14,true),T(Who(active),chart.Colors[active],13,true),T(x[1]+$" · 第 {current-x[2].I()+1} 帧"),T("体力 "+x[3]),T("切人 "+(x[4].I()==0?"就绪":x[4]+"帧")),FrameDamageLabel(x[5].D(),false),FrameDamageLabel(x[6].D(),true)),"#283342",3));
  var localEffects=frameEffects.GetOrCreateValue(frameBody);
  box.Children.Add(FrameResources(frameBody,x,localEffects));
  if(x[10].AsArray().Count>0)box.Children.Add(BattleColors.Paragraph(Stars(x)));
  if(Shields(x[9])!="")box.Children.Add(Para(Shields(x[9]),Gold));
  var p=Table(("角色","Who",95),("生命值","Value",88),("能量","Extra",86),("战技 / 爆发","Kind",113),("攻击 · 防御 · 精通","Desc",199),("充能 · 暴击率 · 暴伤 %","Info",183));
  p.Height=50+PreferenceTheme.RowHeight*chart.Names.Length;
  static string PanelReading(J row,int index)=>Math.Round((decimal)row[index].D(),2,MidpointRounding.AwayFromZero).ToString("F2",CultureInfo.InvariantCulture);
  p.ItemsSource=x[7].AsArray().Select((u,i)=>new Item(current,Who(i),$"{u[4]}f ×{u[6]} / {u[5]}f",PanelReading(u,8)+" · "+PanelReading(u,9)+" · "+F(u[10].D()),PanelReading(u,11)+" · "+PanelReading(u,12)+" · "+PanelReading(u,13),F(u[0].D()),$"{u[2].D():0.#} / {u[3]}")).ToList();
  p.MouseDoubleClick+=(_,_)=>{if(p.SelectedIndex>=0){var u=x[7][p.SelectedIndex];Info(Who(p.SelectedIndex)+" · F"+current,string.Join("\n",attributes.Select((l,j)=>l+"   "+u[j]))+"\n\n"+Resources(u)+"\n\n"+Effects(u,current));}};
  box.Children.Add(p);
  bool showMods=localEffects.Expanded;
  box.Children.Add(Wrap(QuietAction(showMods?"▾ 收起状态":"▸ 状态与增益",()=>{
    localEffects.Expanded=!showMods;DrawFrame(frameBody,standalone);SaveWorkspace();
  },emphasis:true),QuietAction("核对开局面板",()=>new PanelCheckDesk(this,actual).View.ShowDialog()),QuietAction("本帧 JSON",ExportFrame),T("双击队员查看完整属性",Dim,11)));
  if(showMods)foreach(var (u,i) in x[7].AsArray().Select((u,i)=>(u,i)))box.Children.Add(Para(Who(i)+"    "+Effects(u,current),chart.Colors[i]));
  foreach(var hit in FrameHits(current)){
    var btn=Btn("",()=>InspectHit(hit));btn.Background=B("#283342");
    var line=T("",White,13);BattleColors.AddName(line.Inlines,hit.Who,true);
    BattleColors.Highlight(line.Inlines,$"   {hit.Skill}   {hit.Reaction}   ");
    line.Inlines.Add(PreferenceTheme.Ink(hit.DisplayLabel,hit.Separate?Blue:hit.Kind=="feedback"?Gold:Green));
    btn.Content=line;box.Children.Add(btn);
  }
  var notes=FrameEvents(current).OrderByDescending(e=>e.Kind=="草种子"||e.Kind=="星烁反应").ToArray();
  box.Children.Add(T("本帧事件   "+notes.Length,Dim,12,true));
  if(notes.Length>0){
    var rows=Para("",White);
    foreach(var a in notes){
      if(rows.Inlines.Count>0)rows.Inlines.Add(new System.Windows.Documents.LineBreak());
      BattleColors.AddName(rows.Inlines,a.Who);
      BattleColors.Highlight(rows.Inlines,$"   {a.Kind}   {a.Desc}");
    }
    box.Children.Add(rows);
  }
  frameBody.Child=box;
 }
 void Info(string name,string value,int? frame=null){
  var d=Dialog(this,name,580,535);var t=new RichTextBox{IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B("#171A1F"),Foreground=B(White),BorderThickness=new Thickness(0),Padding=new Thickness(12),SelectionBrush=B("#4984B9")};
  var lines=new System.Windows.Documents.Paragraph(){Margin=new Thickness(0),LineHeight=21};
  BattleColors.Highlight(lines.Inlines,value);t.Document.Blocks.Clear();t.Document.Blocks.Add(lines);
  var footer=Wrap(Btn("关闭",d.Close));if(frame!=null)footer.Children.Add(Btn("定位到第 "+frame+" 帧",()=>{d.Close();Seek(frame.Value);tabs.SelectedIndex=0;},true));
  d.Content=Docked(t,bottom:footer);d.ShowDialog();
 }
 void ExportFrame(){
  if(result==null)return;var x=result["frames"][current];
  var data=new {帧=current,二维战场=SceneFor(result).Export(current),秒=current/60d,前台=Who(x[0].I()),动作=x[1],体力=x[3],切换冷却=x[4],当帧伤害=x[5],累计伤害=x[6],队伍=x[7].AsArray().Select((u,i)=>new {角色=Who(i),属性=attributes.Select((s,n)=>(s,n)).ToDictionary(z=>z.s,z=>u[z.n]),状态=Effects(u,current),资源=u[15]}),目标=FrameTargets(x),目标位移与攻击力=(x.At(11) as Arr??new Arr()).Select(t=>new {目标=t[0],X=t[1],Y=t[2],重量=t[3],攻击力系数=t[4]}),护盾=Shields(x[9]),星烁反应=Stars(x),星烁对象=x[10],事件=FrameEvents(current).Select(e=>e.Details),逐击=FrameHits(current).Select(h=>h.Details)};
  WriteFile("单帧数据|*.json","F"+current+".json",JsonSerializer.Serialize(data,Pretty));
 }
 static string Csv(IEnumerable<IEnumerable<object>> rows)=>string.Join("\r\n",rows.Select(r=>string.Join(",",r.Select(v=>"\""+(v?.ToString()??"").Replace("\"","\"\"")+"\""))));
 IEnumerable<IEnumerable<object>> FrameRows(){
  yield return new object[]{"帧","秒","角色","动作","体力","切换冷却","当帧伤害","累计伤害","目标","护盾","星烁反应"}.Concat(chart.Names.SelectMany(n=>attributes.Append("专属资源").Select(k=>n+" "+k)));
  int f=0;foreach(var x in result["frames"].AsArray())yield return new object[]{f,f++/60d,Who(x[0].I()),x[1],x[3],x[4],x[5],x[6],FrameTargets(x),Shields(x[9]),Stars(x)}.Concat(x[7].AsArray().SelectMany(u=>u.AsArray().Take(14).Cast<object>().Append(Resources(u))));
 }
 IEnumerable<IEnumerable<object>> HitRows(){
   var labels=new object[]{"帧","秒","角色","来源","元素","反应","暴击","目标","伤害"};
   bool extra=chart.Hits.Any(h=>h.Kind!="");
   yield return extra?labels.Concat(["结算类别","机关承伤","护盾吸收"]):labels;
   foreach(var h in chart.Hits){
    var cells=new object[]{h.Frame,h.Time,h.Who,h.Skill,h.Element,h.Reaction,h.Crit,h.Target,h.Damage};
    yield return extra?cells.Concat([h.Category,h.Kind=="duck"?h.DisplayDamage:0,h.Kind=="shield"?h.DisplayDamage:0]):cells;
   }
 }
 string TextReport(){
   var summary=new StringBuilder();
   summary.AppendLine("原神排轴　·　"+actual["title"].Str());
   summary.AppendLine($"时长 {result["seconds"]} 秒　　模拟 {result["iterations"]} 次");
   summary.AppendLine((result["iterations"].I()>1?"平均":"")+$"总伤害 {result["total"]}　　平均每秒伤害 {result["dps"]}");
   if(VictoryNotes(result) is {Length:>0} victory)summary.AppendLine(victory);
   if(result["duckSample"] is {} duck)summary.AppendLine($"本次回放　重拳出击鸭直伤 {F(duck["direct"].D(),1)}　撞击返伤 {F(duck["feedback"].D(),1)}　另计机关承伤 {F(duck["childDamage"].D(),1)}");
   if(chart.Hits.Any(h=>h.Kind=="shield"))summary.AppendLine($"本次回放　护盾吸收 {F(chart.Hits.Where(h=>h.Kind=="shield").Sum(h=>h.DisplayDamage),1)}　机制返伤 {F(chart.Hits.Where(h=>h.Kind=="feedback").Sum(h=>h.Damage),1)}");
   if(result["enemySummary"]!=null)summary.AppendLine("敌人行动　"+EnemySummary(result));
   for(int i=0;i<chart.Names.Length;i++)summary.AppendLine($"{chart.Names[i]}　　每秒伤害 {result["teams"][i]}");
   if(result["inputBatch"] is J batch)summary.AppendLine(InputTitle(batch)).AppendLine(InputText(batch));
   if(Preferences.Saved.Flag("save.notice"))summary.AppendLine().AppendLine("项目声明").AppendLine(AboutInfo.Disclaimer);
   return summary.ToString();
 }
 void Export(){
   if(result==null)return;var d=Dialog(this,"导出上一次模拟",490,468);
   void SaveCsv(string label,IEnumerable<IEnumerable<object>> rows){d.Close();WriteFile("CSV 数据|*.csv",actual["title"]+"-"+label+".csv",Csv(rows));}
   d.Content=Block(Col(T("导出  /  "+actual["title"],White,16,true),Btn("模拟摘要（文本）",()=>{d.Close();WriteFile("文本报告|*.txt",actual["title"]+"-摘要.txt",TextReport());}),Btn("当前帧 JSON",()=>{d.Close();ExportFrame();}),Btn("全部帧 CSV",()=>SaveCsv("逐帧",FrameRows())),Btn("逐击明细 CSV",()=>SaveCsv("逐击",HitRows())),Btn("目标伤害 CSV",()=>SaveCsv("目标伤害",TargetRows())),Btn("战斗日志 CSV",()=>SaveCsv("日志",events.Select(e=>new object[]{e.Frame,e.Who,e.Kind,e.Desc,e.Info}).Prepend(["帧","角色","事件","说明","详情"]))),Btn("草种子事件 CSV",()=>SaveCsv("草种子",chart.Seeds.Select(e=>new object[]{e.Frame,e.Who,e.Desc}).Prepend(["帧","角色","说明"]))),Btn("引擎配置",async()=>{d.Close();WriteFile("配置|*.txt","config.txt",(await Bridge("config",actual)).Str());})),PanelBg,16);d.ShowDialog();
 }
}
