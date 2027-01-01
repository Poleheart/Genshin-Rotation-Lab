using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials:Window {
  readonly MainWin win;
  readonly InventorySnapshot snapshot;
  readonly Arr plans;
  readonly FrameworkElement settings;
  readonly TextBlock status=Para("选择队员和可更换的部位。只把当前档案中实际存在的物品作为候选。",Blue);
  readonly TextBlock baseLine=Para("",White),stats=Para("",Dim);
  readonly Button run,stop,apply,verify,compare,advice;
  readonly ComboBox copyTeam=Pick([],-1,null,176);
  readonly ComboBox group=Pick(["全部候选","立即换装","库存内升级","仍需获取","未满足约束"],0,null,135);
  readonly TextBox details=TextArea(100,true);
  readonly DataGrid list=Table(("编号","Number",52),("来源","Group",105),("候选目标","Metric",105),("对原轴","Delta",100),("摩拉需求","Mora",95),("借用件数","Borrowed",78),("条件与成本","Summary",0));
  readonly Dictionary<string,J> byId;
  List<TrialRow> rows=[];
  Obj options;
  J anchor;
  CancellationTokenSource running;
  bool closed;
  internal J Report{get;private set;}
  internal J Verified{get;private set;}
  internal J Selected=>(list.SelectedItem as TrialRow)?.Item;
  internal InventoryTrials(MainWin main,Window owner,InventorySnapshot basis,J startingPlan=null,GapTrial gap=null){
   win=main;snapshot=basis;gaps=gap;plans=new Arr((gap?.Plan??startingPlan??win.plan).Copy());
   byId=snapshot.Items.ToDictionary(x=>x["id"].Str());
   var name=gaps==null?"库存实例试配":gaps.ActionName+" · "+gaps.Entry.Title+" · "+gaps.Scope;
   Owner=owner;Title=name+"  /  "+win.InventoryProfileText(basis.Profile);
   FontFamily=owner.FontFamily;FontSize=13;Foreground=B(White);Background=B(PanelBg);UseLayoutRounding=true;
   Width=Math.Min(1380,DesktopBounds.Visible.Width);Height=Math.Min(886,DesktopBounds.Visible.Height);
   MinWidth=560;MinHeight=420;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
   run=Btn("开始试配",async()=>await Search(),true);stop=Btn("停止",()=>running?.Cancel());
   verify=Btn("复算",async()=>await Verify());
   apply=Btn("应用到副本",SaveCopy,true);compare=Btn("选为对照",Compare);
   advice=Btn("脱敏摘要",()=>{
     try{Fresh();if(Selected!=null)new InventoryAdvice(win,this,snapshot,new InventoryDigest(snapshot,plans,Report,Selected,Verified)).ShowDialog();}
     catch(Exception e){status.Text=e.Message;}
   });
   coverage=Btn("试配范围",()=>{if(Report?["stats"]?["coverage"]!=null)CoverageWindow().ShowDialog();});
   settings=Inputs();
   list.Columns[3].SortMemberPath="Rank";list.SelectionChanged+=(_,_)=>Select();
   list.SizeChanged+=(_,_)=>{
    if(gaps!=null)return;
    list.Columns[5].Visibility=list.ActualWidth>=715?Visibility.Visible:Visibility.Collapsed;
    list.Columns[4].Visibility=list.ActualWidth>=630?Visibility.Visible:Visibility.Collapsed;
   };
   group.SelectionChanged+=(_,_)=>Filter();
   var header=Block(Col(Wrap(T(name,Gold,15,true),T(win.InventoryProfileText(basis.Profile)),run,stop,group,coverage),status),Bar,6);
   if(SinglePractice)apply.Visibility=copyTeam.Visibility=Visibility.Collapsed;
   var footer=Block(Wrap(compare,verify,advice,copyTeam,apply,T(SinglePractice?"单人试换仅供比较，不写入当前队伍。":"复算通过后另存独立排轴，原方案不变。",Dim,12)),Bar,5);
   var results=Docked(Split(false,list,details,.45,gaps==null?140:68,gaps==null?132:60),Block(Col(baseLine,stats,partLeaders),Back,5),footer);
   Content=gaps==null?Fit(Docked(Split(true,settings,results,354,308,518),header),902,582):GapLayout(header,results);
   Closing+=(_,_)=>{closed=true;running?.Cancel();};
   Enable();
  }
  static string GroupName(string key)=>key switch{"now"=>"立即换装","upgrade"=>"库存内升级","need"=>"仍需获取","risk"=>"未满足约束",_=>"未知"};
  static string GoalName(string key)=>key switch{"window"=>"指定帧伤害","total"=>"总伤害","wait"=>"缺能等待（秒）",_=>"秒伤"};
  static string CostStep(J step)=>(step["kind"].Str() switch{
    "level"=>"角色等级","ascension"=>"角色突破","weaponLevel"=>"武器等级","weaponAscension"=>"武器突破",
    "auto"=>"普通攻击","skill"=>"元素战技","burst"=>"元素爆发",_=>"升级"})+" "+step["from"]+" → "+step["to"];
  string Role(string key){
   var a=key.Split('.');
   if(a.Length!=2||!int.TryParse(a[0],out int team)||!int.TryParse(a[1],out int who))return "队员";
   var id=plans.At(team)?["team"]?.At(who)?["id"].Str()??"";
   return "队 "+(team+1)+" · "+(win.people.ContainsKey(id)?win.Name(id):"角色 "+(who+1));
  }
  static string Diff(double delta)=>delta.ToString("+0.00;-0.00;0.00",CultureInfo.InvariantCulture);
  static double GoalValue(J outcome,string goal)=>goal=="wait"?outcome["wait"].D():outcome["score"].D();
  sealed class TrialRow {
   public J Item{get;}
   public int Number=>Item["number"].I();
   public string Group=>GroupName(Item["group"].Str());
   public double Metric{get;}
   public int Borrowed=>Item["swaps"].AsArray().Count(s=>s["borrowed"].Yes());
   public string Delta{get;}
   public double Rank=>Item["delta"].D();
   public int Mora=>Item["payment"]["lines"].AsArray().FirstOrDefault(line=>line["key"].Str()=="Mora")?["need"].I()??0;
   public string Summary{get;}
   internal TrialRow(J row,string goal,string gapLabel=null){
    Item=row;Metric=Math.Round(GoalValue(row["outcome"],goal),2);
    Delta=Diff(Rank*(goal=="wait"?-1:1));
    if(gapLabel!=null){Summary=gapLabel;return;}
    var costs=row["payment"]["lines"].AsArray();var issues=row["outcome"]["losses"].AsArray();
    var unpaid=costs.Count(x=>x["gap"]==null||x["gap"].D()>0)+row["payment"]["experience"].AsArray().Count(x=>x["uncovered"].D()>0);
    var steps=row["requests"].AsArray().SelectMany(x=>x["steps"].AsArray()).Select(CostStep).ToArray();
    Summary=issues.Count>0?issues.Count+" 项约束未通过":unpaid>0?unpaid+" 项缺口或未知":steps.Length>0?string.Join("、",steps):"无额外升级消耗";
   }
  }
  void Enable(){
   var idle=running==null;run.IsEnabled=idle&&gapRange?.Blocked==null;settings.IsEnabled=idle;stop.IsEnabled=!idle;
   coverage.IsEnabled=idle&&Report?["stats"]?["coverage"]!=null;
   list.IsEnabled=idle;group.IsEnabled=idle;partLeaders.IsEnabled=idle;
   advice.IsEnabled=compare.IsEnabled=verify.IsEnabled=idle&&Selected!=null;
   apply.IsEnabled=!SinglePractice&&idle&&Verified?["applicable"].Yes()==true;
  }
  void InvalidateResult(){
   if(Report==null)return;
   Report=null;Verified=null;ClearPartLeaders();anchor=null;compare.Content="选为对照";rows.Clear();list.ItemsSource=null;
   details.Clear();baseLine.Text="";stats.Text="";status.Text="条件已改变。请重新试配。";Enable();
  }
  void Fresh(){
   if(!InventoryStore.Unchanged(snapshot.Profile))throw new InvalidOperationException("背包版本已变化，请关闭后刷新档案再试配。");
  }
  async Task<J> Invoke(string op,J selected=null){
    Fresh();
    var token=running.Token;
    if((op=="verify")!=(selected!=null))throw new InvalidOperationException("请核对试配操作与选中候选。");
    return await Task.Run(()=>CallBag(plans,snapshot,options,selected,token),token);
  }
  internal async Task Search(){
   if(running!=null)return;
   InvalidateResult();
   using var cts=running=new CancellationTokenSource();Enable();
   try{
    options=Settings();status.Text=$"正在用相同目标、相同种子和相同时长复算{Baseline}及背包候选，可随时停止…";
    var result=await Invoke("trial");cts.Token.ThrowIfCancellationRequested();
    if(closed)return;Fresh();Report=result;
    if(gaps!=null)Report["gap"]=gapRange.Summary();
    var goal=result["goal"].Str();var st=result["stats"];
    rows=result["groups"].Pairs().SelectMany(kv=>kv.Value.AsArray()).Select(x=>new TrialRow(x,goal,gaps==null?null:GapRowLabel(x))).ToList();
    baseLine.Text=$"{Baseline}{GoalName(goal)}  {F(GoalValue(result["base"],goal),2)}    固定种子 {result["seed"]}    样本 {result["samples"]}    队伍 {plans.Count}";
    if(gaps!=null)list.Columns[2].Header=GoalName(goal);
    stats.Text=gaps!=null?GapStats(st):$"试算 {st["assessed"]}/{st["budget"]}  ·  装备组合 {st["checked"]}  ·  占用剪枝 {st["conflicts"]}  ·  套装排除 {st["setFiltered"]}  ·  升级无法估价 {st["errors"]}"+
     (st["shortages"]!=null?"  ·  实物不足":st["complete"].Yes()?"  ·  已遍历所选范围":"  ·  已到搜索上限，可能遗漏更优组合")+
     (st["failures"].AsArray().Count>0?"\n"+string.Join("  ",st["failures"].AsArray().Select(v=>v.Str())):"");
    status.Text=rows.Count==0?"没有满足占用或套装要求的组合。请核对固定角色、预留与可用部位。":"每组保留至多 8 项。选中候选查看换装、预算与约束，点击「复算」核验后可保存副本。";
    if(gaps!=null)status.Text=Swapping?SwapAdvice(result):"按试算结果排序，每组保留至多 8 项。请复算选中的搭配后再保存副本。";
    if(st["coverage"] is Obj cov&&st["cost"] is Obj cost&&gaps==null)
     baseLine.Text+=$"    实物 {cov["tried"]}/{cov["eligible"]} 件    计算 {cost["total"]} 场";
    if(st["shortages"] is Arr shortage&&shortage.Count>0)
     status.Text=shortage[0]["text"].Str()+"  点击「试配范围」查看占用。";
    group.SelectedIndex=0;Filter();
    if(AllParts)ShowPartLeaders(st,goal);
    if(gaps!=null&&rows.Count>0)showGapPane(true);
   }catch(Exception e){
     Report=null;ClearPartLeaders();status.Text=cts.IsCancellationRequested?"已停止试算。原始库存与排轴均保留。":e.Message;
   }finally{running=null;Enable();}
  }
  void Filter(){
    var visible=rows.Where(v=>group.SelectedIndex<=0||v.Item["group"].Str()==new[]{"","now","upgrade","need","risk"}[group.SelectedIndex]).ToList();
    list.ItemsSource=visible;list.SelectedIndex=visible.Count>0?0:-1;Select();
  }
  void Select(){
   if(Verified!=null&&Report!=null)
    status.Text=Selected==null?"请选择候选。":"已改选候选。请对当前选项重新复算。";
   Verified=null;Enable();
   if(AllParts)MarkPartLeader();
   details.Text=Selected==null?(Swapping?"请确认原件和空闲候选范围。":gaps!=null?"请确认缺件部位和试算条件。":Report==null?"先设定试算范围。未选的角色和部位保留原排轴，不能据此认定档案拥有这些装备。":
    Report["stats"]?["shortages"] is Arr reasons?string.Join("\n",reasons.Select(r=>r["text"].Str()))+
    "\n\n可取消其中一人的指定件，或检查角色占用、物品预留和允许互借的范围。增加候选上限不能解决实物不足。":"此组没有候选。"):Describe(Selected);
   details.ScrollToHome();
  }
  void Compare(){
    if(Selected==null)return;
    anchor=anchor==Selected?null:Selected;
    compare.Content=anchor==null?"选为对照":"取消对照 #"+anchor["number"];
    details.Text=Describe(Selected);details.ScrollToHome();
  }
  internal async Task Verify(){
   if(running!=null||Selected==null)return;
   var item=Selected;Verified=null;
   using var cts=running=new CancellationTokenSource();Enable();
   try{
    status.Text="正在重新核对实际物品、占用、升级材料和同种子回放…";
    var verified=await Invoke("verify",item);cts.Token.ThrowIfCancellationRequested();
    if(closed)return;Fresh();Verified=verified;
    status.Text=verified["applicable"].Yes()?(SinglePractice?"复算通过。单人试换只读，配队收益请在当前队伍核对。":"复算通过，可保存独立方案副本。"):"已完成复算。仍有约束未通过或资源未核实，不能应用。";
    details.Text=Describe(item);details.ScrollToHome();
   }catch(Exception e){status.Text=cts.IsCancellationRequested?"复算已停止。":e.Message;}
   finally{running=null;Enable();}
  }
  internal void WriteCopy(string path,int team){
    Fresh();
    if(SinglePractice)throw new InvalidOperationException("单人试换是只读练习，不能另存排轴。");
    if(Verified?["applicable"].Yes()!=true||Verified["row"]["proof"].Str()!=Selected?["proof"].Str())
      throw new InvalidOperationException("请先对选定的候选完成复算。");
    var p=Verified["plans"].At(team)?.Copy()??throw new InvalidDataException("未选定队伍。");
    var title=p["title"].Str();p["title"]=title[..Math.Min(48,title.Length)]+(gaps==null?" · 背包试配副本":" · "+gaps.ActionName+"副本");
    var bytes=new UTF8Encoding(false).GetBytes(p.ToJsonString(Pretty));
    var temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Guid.NewGuid().ToString("N")+".tmp");
    bool created=false;
    try{
      using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
        created=true;output.Write(bytes);output.Flush(true);
      }
      Fresh();
      File.Move(temp,path,false);created=false;
    }finally{if(created&&File.Exists(temp))File.Delete(temp);}
  }
  void SaveCopy(){
   if(Verified?["applicable"].Yes()!=true)return;
   var file=new Microsoft.Win32.SaveFileDialog{FileName="背包试配-队"+(copyTeam.SelectedIndex+1)+".json",Title="保存为独立排轴，不覆盖旧文件",Filter="原神排轴 JSON|*.json",OverwritePrompt=false};
   if(file.ShowDialog(this)!=true)return;
   try{WriteCopy(file.FileName,copyTeam.SelectedIndex);status.Text="已保存独立排轴副本，原轴和库存未变。";}
   catch(IOException e){status.Text=File.Exists(file.FileName)?"文件已存在，请为副本选择新名称。":e.Message;}
   catch(Exception e){status.Text=e.Message;}
  }
  string Describe(J row){
    var text=new StringBuilder();void Put(string value="")=>text.AppendLine(value);
    var goal=Report["goal"].Str();var dir=goal=="wait"?-1:1;
    var measure=row["outcome"];var payment=row["payment"];
    int? swapPart=Swapping?row["swaps"][0]["slot"].I():null;
    var parts=swapPart is int chosen?EquippedParts[chosen]:gaps?.Names;
    if(gaps!=null)Put(gaps.Entry.Title+" · "+gaps.Scope+(Swapping?"　仅试换":"　仅试补")+parts+"，其余装备按扫描记录。");
    Put($"库存候选 #{row["number"]}  ·  {GroupName(row["group"].Str())}　{GoalName(goal)} {F(GoalValue(measure,goal),2)}　对{Baseline} {Diff(dir*row["delta"].D())}");
    if(row["selection"]["variant"].I()!=0)Put("升级相对同套装备 "+Diff(dir*row["upgradeDelta"].D()));
    if(anchor!=null){
      Put($"对照 #{anchor["number"]}　{GoalName(goal)} {F(GoalValue(anchor["outcome"],goal),2)}　差值 {Diff(dir*(measure["score"].D()-anchor["outcome"]["score"].D()))}");
      foreach(var swap in row["swaps"].AsArray()){
       var then=anchor["swaps"].AsArray().FirstOrDefault(s=>s["team"].I()==swap["team"].I()&&s["who"].I()==swap["who"].I()&&s["slot"].I()==swap["slot"].I());
       if(then!=null&&then["id"].Str()!=swap["id"].Str())Put("对照差异  "+Role(swap["team"]+"."+swap["who"])+" · "+byId[then["id"].Str()]["name"]+" → "+byId[swap["id"].Str()]["name"]);
      }
    }
    if(Verified!=null)Put(Verified["applicable"].Yes()?"已核对实物、预算和回放。":"已复算，仍不能应用。");
    foreach(var loss in measure["losses"].AsArray()){
      var metric=loss["kind"].Str() switch{"window"=>"指定帧伤害","dps"=>"全队秒伤","er"=>"充能效率","crit"=>"暴击率","energy"=>"关键帧能量","wait"=>"缺能等待上限","bursts"=>"最少爆发次数","cycle"=>"本轮爆发次数",_=>"约束"};
      var subject=loss["team"]==null?Role(loss["role"].Str()):"第 "+(loss["team"].I()+1)+" 队";
      var deficit=loss["gap"]!=null?$"　还差 {F(loss["gap"].D(),3)}"+(loss["kind"].Str() switch{
        "er" or "crit"=>" 个百分点","energy"=>" 点","bursts"=>" 次",_=>""}):"";
      Put($"未通过  {subject}  {metric}  {loss["value"]} / 要求 {loss["need"]}"+deficit+
        (loss["frame"]==null?"":"  F"+loss["frame"]+(loss["to"]==null?"":"–F"+loss["to"])));
    }
    Put();Put("换装顺序　按上一步互换后的归属继续");
    int step=0;
    foreach(var op in row["order"].AsArray()){
      string id=op["id"].Str(),from=op["from"]==null?"装备者待核对":op["from"].Str()==""?"背包":win.InventoryOwner(op["from"].Str());
      string next=op["displaced"].Str();
      Put($"  {++step}.  {from} → {win.InventoryOwner(op["owner"].Str())}　{(gaps!=null?EquippedParts[byId[id]["slot"].I()]+" · ":"")}{byId[id]["name"]} #{id[..8]}"+
        (next==""?"":$"　{byId[next]["name"]} #{next[..8]} → {from}"));
      if(op["review"].Str()=="unknown")Put("     先在游戏里确认这件装备的归属，若已占用请更新背包后重算。");
      if(op["review"].Str()=="weapon")Put("     未登记接收者原武器，请先核对交换后留给原持有者的武器。");
    }
    if(step==0)Put("  已登记的装备无须更换。");
    Put();Put(gaps==null?"换装明细　未选位置沿用原轴，不代表背包拥有":Swapping?"换装明细　只换"+parts:"补件明细　仅列出本次试补的空位");
    if(Swapping)Put("原件  "+OriginalLabel(swapPart));
    foreach(var role in Report["roles"].AsArray()){
      var team=role["team"].I();var who=role["who"].I();var c=plans[team]["team"][who];
      Put(Role(role["ref"].Str())+(gaps!=null||role["character"].Yes()?"   使用档案练度":"   保留排轴角色练度"));
      foreach(var s in row["swaps"].AsArray().Where(s=>s["team"].I()==team&&s["who"].I()==who).OrderBy(s=>s["slot"].I())){
        int slot=s["slot"].I();var x=byId[s["id"].Str()];var line=new InventoryLine(win,x);
        var old=slot==5?win.db["weapons"][c["weapon"].Str()]?["name"].Str():win.db["sets"][c["pieces"][slot]["set"].Str()].Str();
        string source=s["unknown"].Yes()?"原装备者未提供":s["borrowed"].Yes()?"从 "+win.InventoryOwner(s["from"].Str())+" 借用":s["from"].Str()==""?"空闲":"本人";
        Put($"  {(gaps!=null&&!Swapping?EquippedParts[slot]+"空位":!string.IsNullOrEmpty(old)?old:"原轴散件")} → {line.Name} {line.Value}  #{line.Id[..8]}  ·  {source}"+
          (x["reserve"].Str()==""?"":"  预留 "+x["reserve"]));
        if(slot<5)Put("     "+string.Join("  ",x["subs"].AsArray().Select(sub=>win.InventStat(sub[0].Str(),sub[1]))));
      }
    }
    Put();Put("同种子对照　"+Baseline+" → 候选");
    foreach(var t in measure["teams"].AsArray()){
      int i=t["team"].I();var before=Report["base"]["teams"][i];
      Put($"第 {i+1} 队  {t["duration"]} 秒　秒伤 {F(before["dps"].D(),2)} → {F(t["dps"].D(),2)}　总伤 {F(before["total"].D())} → {F(t["total"].D())}");
      var range=t["range"];
      if(range["active"].Yes()){
       var scope=range["who"].I()<0?"全队":Role(i+"."+range["who"]);
       var target=range["target"].I()==0?"全部敌人":"敌人 "+range["target"];
       var label=range["clock"].Str()=="contact"?"命中":"结算";
       var span="F"+range["from"]+(range["from"].I()==range["to"].I()?"":"–F"+range["to"]);
       Put($"  {span} {label}　{scope} · {target}　伤害 {F(before["window"].D(),2)} → {F(t["window"].D(),2)}　平均 {F(t["matches"].D(),2)} 次");
      }
      if(plans.Count>1&&Report["frontiers"]?[row["group"].Str()]?.At(i) is J best)
       Put($"  同组已测可行组合中，本队最高秒伤 {F(best["dps"].D(),2)}　此分配少 {F(Math.Max(0,best["dps"].D()-t["dps"].D()),2)}");
      Put($"  首样本命中 {before["hits"]} → {t["hits"]}　"+(t["first"]==null?"首样本未观察到逐击变化":"首个逐击变化 F"+t["first"])+(t["ignore"].Yes()?"　忽略爆发能量，不能证明循环":""));
      foreach(var (a,n) in t["actors"].AsArray().Select((a,n)=>(a,n))){
        var old=before["actors"][n];
        Put($"  {Role(a["ref"].Str())}　充能 {F(old["er"].D(),1)} → {F(a["er"].D(),1)}%　暴击 {F(old["crit"].D(),1)} → {F(a["crit"].D(),1)}%");
        string probe=a["energyChecks"].I()<=1?"能量 F"+a["frame"]:$"{a["energyChecks"]} 次检查最低能量（F{old["energyFrame"]} → F{a["energyFrame"]}）";
        Put($"    {probe}　{F(old["energy"].D(),1)} → {F(a["energy"].D(),1)}　最少爆发 {old["bursts"]} → {a["bursts"]}　缺能等待 {F(old["wait"].D(),2)} → {F(a["wait"].D(),2)} 秒");
      }
    }
    if(row["requests"].AsArray().Count>0){
      Put();Put("培养成本　数据 "+payment["version"]+"　按可用库存扣除预留，预计获取不抵扣");
      foreach(var request in row["requests"].AsArray())Put(Role(request["role"].Str())+"　"+string.Join("，",request["steps"].AsArray().Select(CostStep)));
      foreach(var x in payment["lines"].AsArray()){
        var gap=x["gap"]==null?"未核实":x["gap"].I()>0?"缺 "+x["gap"]:"已覆盖";
        Put($"  {x["name"]}　需 {x["need"]}　实有 {Qty(x["actual"])}　预留 {Qty(x["held"])}　可用 {Qty(x["available"])}　支出 {x["used"]}　余 {Qty(x["left"])}　{gap}");
      }
      foreach(var e in payment["experience"].AsArray()){
        Put($"  {Role(e["role"].Str())} {(e["kind"].Str()=="weapon"?"武器":"角色")} {e["from"]} → {e["to"]}　需经验 {e["count"]}，投入 {e["spent"]}，摩拉 {e["mora"]}"+
           (e["uncovered"].I()==0?"":e["unknown"].Yes()?"　经验道具未核实":"　缺经验 "+e["uncovered"]));
      }
      foreach(var v in payment["crafts"].AsArray())Put($"  模拟合成 {v["low"]} × {v["count"]} → {v["key"]} × {v["qty"]}　摩拉 {v["mora"]}");
      Put("等级经验按零进度估算，分段不返还溢出，未计活动折扣与角色返还。不会扣除物品。");
    }else Put("立即换装，不产生升级消耗。");
    if(Verified?["details"] is Arr trace)foreach(var e in trace){
      int t=e["team"].I();
      Put();Put("复算回放　第 "+(t+1)+" 队");
      foreach(var line in win.OwnAuraChanges(plans[t],Verified["plans"][t],e["beforeAuras"],e["afterAuras"]))
        Put("  首样本累计　"+line);
      foreach(var which in new[]{"before","after"}){
        var bursts=e[which+"Bursts"].AsArray();
        Put((which=="before"?"  "+Baseline:"  候选")+"　爆发　"+(bursts.Count==0?"无":string.Join(" · ",bursts.Select(b=>"F"+b[0]+" / 队员 "+(b[1].I()+1)))));
        foreach(var v in e[which].AsArray()){
          string span=v[4].I()>v[0].I()?"–F"+v[4]:"";
          string energy=v[5]==null?"":"　开始能量 "+F(v[5].D(),1)+" / "+F(v[6].D(),1);
          Put($"    F{v[0]}{span}  {v[2]}  {v[3]}{energy}");
        }
      }
      if(e["truncated"].Yes())Put("每组仅列前 64 个等待或阶段区间。");
    }
    return text.ToString();
  }
 }
}
