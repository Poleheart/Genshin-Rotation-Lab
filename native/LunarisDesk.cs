namespace Rotation;

partial class MainWin {
 internal static bool IsLunarisRecord(J p)=>p is Obj && p["steps"]==null &&
    p["gameVersion"]!=null && p["result"] is Obj && p["hits"] is Arr && p["team"] is Arr;
 async void PickLunaris(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择 Lunaris 战斗记录",Filter="Lunaris 战斗记录|*.json"};
   if(dialog.ShowDialog(this)!=true)return;
   try{
     var path=dialog.FileName;
     if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("战斗记录不能超过 8 MiB。");
     var data=J.Parse(await File.ReadAllTextAsync(path),documentOptions:new(){AllowDuplicateProperties=false});
     if(!IsLunarisRecord(data))throw new InvalidDataException("请从 Lunaris 导出完整的 lunaris-run-*.json。排轴副本请用「打开方案」。");
     ShowLunaris(data,path);
   }catch(Exception e){Warn("无法导入战斗记录。\n"+e.Message);}
 }
 void CompareLunaris(){if(plan?["lunaris"] is Obj data)ShowLunaris(data,null);}
 void ShowLunaris(J data,string source,Window owner=null){
   if(!FinishWorkspaceInput())return;
   var rev=planRevision;
   // The file contains no executable programs. Only enabled local actors, an
   // explicitly chosen verified release, or the current plan supply snapshots.
   var local=actors.Packages.Where(x=>x.Value["enabled"].Yes()&&actors.Members.ContainsKey(x.Key))
           .Select(x=>actors.Members[x.Key]["avatar"]).Where(x=>x is Obj).ToList();
   if(source==null)foreach(var actor in Team.Select(m=>m["avatar"]).Where(a=>a is Obj)){
     local.RemoveAll(x=>x["name"].Str()==actor["name"].Str());
     local.Add(actor);
   }
   J current=source==null&&rev==decisionRevision&&result!=null?LunarisComparison():null;
   var window=new LunarisDesk(owner??this,db,data,source,local,current,()=>!busy&&planRevision==rev);
   window.View.ShowDialog();
   if(window.Accepted is {} approved&&rev==planRevision&&!busy){
      Use(approved);
   }
 }
 J LunarisComparison(){
   // A saved draft can be reordered, edited or assigned a new team. Match
   // members by identity rather than assigning damage to their previous slot.
   var names=new Arr();var counts=new Arr();var versions=new HashSet<string>();
   var sample=result["hits"] as Arr;
   for(int index=0;index<Team.Count;index++){
     var title=WorkActor(Team[index])["name"].Str();
     if(Regex.IsMatch(title,@" · 7\.4 V[23]$"))versions.Add(title[^2..]);
     names.Add(Regex.Replace(title,@" · 7\.4 V[23]$",""));
     counts.Add(sample==null?null:(J)sample.Count(h=>h[1].I()==index));
   }
   return new Obj{["dps"]=result["dps"].Copy(),["iterations"]=result["iterations"].Copy(),
       ["teams"]=result["teams"].Copy(),["counts"]=counts,["names"]=names,
       ["health"]=result["lunarisHealth"]?.Copy(),["matchRecordedHp"]=plan["lunarisHp"]!=null,
       ["sample"]=new Arr((sample??[]).Select(h=>(J)new Arr(h[0].Copy(),h[1].Copy(),h[7].Copy())).ToArray()),
       ["seconds"]=result["seconds"].Copy(),["prefer"]=versions.Count==1?versions.First():"auto",
       ["enemy"]=plan["enemy"].Copy(),["res"]=plan["res"].Copy(),["ignore"]=plan["ignore"].Copy()};
 }
}

sealed partial class LunarisDesk {
 internal readonly Window View;
 internal J Accepted {get;private set;}
 readonly J db,input,current;
 readonly string source;
 readonly List<J> local;
 readonly Func<bool> valid;
 readonly CancellationTokenSource closed=new();
 readonly Dictionary<string,J> temporary=new();
 readonly Obj options=new(){["enemy"]=90,["res"]=10};
 readonly ComboBox version=Pick(["自动匹配","7.4 V2","7.4 V3","仅用内置"],0,w:114);
 readonly CheckBox ignore,timing,pad,matchHp;
 readonly TabControl tabs=new();
 readonly TextBlock heading=T("正在解析记录…",White,16,true),original=T("",Blue,16,true),
   calculated=T("",Green,16,true),diff=T("",White,14,true),info=Para(""),condition=Para(""),status=Para("",White);
 readonly DataGrid party=Table(("角色","Name",104),("等级 / 命座","Level",103),("原记录总伤","Total",121),("占比","Share",81),
   ("命中 / 暴击","Counts",110),("原记录 DPS","Dps",114),("本地 DPS","Sim",110),("差值","Delta",94),("本地命中","Hits",90));
 readonly DataGrid gear=Table(("角色","Name",102),("天赋","Talent",95),("武器","Weapon",200),("套装","Set",220),("沙 / 杯 / 冠","Main",0));
 readonly DataGrid segments=Table(("前台角色","Name",110),("起始秒","Start",105),("结束秒","End",105),
   ("时长","Span",88),("全队命中","Hits",90),("全队伤害","Total",120),("前台本人","Own",115),("后台及其他","Other",0));
 readonly DataGrid groups=Table(("角色","Name",100),("元素","El",70),("命中","Count",70),("暴击","Crit",70),
   ("总伤","Damage",112),("首 / 末次命中","Range",150),("原始技能标识","Ability",0));
 readonly DataGrid hits=Table(("序号","Index",68),("秒","Time",87),("角色","Name",105),("元素","El",68),
    ("伤害","Damage",104),("暴击","Crit",62),("原始技能标识","Ability",0));
 readonly DataGrid actions=Table(("步骤","Index",52),("参考秒","Time",72),("本地帧","Frame",70),("角色","Name",95),("动作","Action",108),
    ("次数 / 帧","Times",82),("本地样本","Status",188),("来源","Source",64),("依据","Why",0));
 readonly DataGrid panels=Table(("角色","Name",115),("属性","Stat",154),("原记录","Source",138),("本地开场","Value",138),("本地 − 原记录","Delta",0));
 readonly StackPanel notes=Col();
 readonly StackPanel versions=Col();
 readonly Button compare;
 readonly Button load,generate,apply,save;
 readonly WrapPanel controls;
 readonly TextBox find=Box("",238);
 readonly TextBlock count=T("",Dim,12);
 bool working;
 J report,record,candidate;
 record Hit(int Index,string Time,string Name,string El,string Damage,string Crit,string Ability);
 Hit[] details=[];
 static readonly string[] modes=["auto","V2","V3","native"];
 static readonly string[] statNames=["生命值","攻击力","防御力","元素精通","暴击率","暴击伤害","元素充能效率"];
 internal LunarisDesk(Window owner,J database,J data,string origin,IEnumerable<J> snapshots,J result,Func<bool> canUse){
    db=database;input=data;source=origin;local=snapshots.ToList();current=result;valid=canUse;
    if(current!=null){
       options["enemy"]=current["enemy"].I(90);options["res"]=current["res"].D(10);
       version.SelectedIndex=Math.Max(0,Array.IndexOf(modes,current["prefer"].Str()));
    }
    View=Dialog(owner,"Lunaris   ·   战斗记录与排轴",Math.Min(1150,SystemParameters.WorkArea.Width-24),Math.Min(775,SystemParameters.WorkArea.Height-52));
    View.MinWidth=Math.Min(805,View.Width);View.MinHeight=Math.Min(550,View.Height);
    load=Btn("临时加载角色包…",ChooseKit,false,"验证 .release.json 的源图与快照，仅供此窗口试算，不安装或覆盖角色。");
    generate=Btn("重新试算",()=>_ = Rebuild());
    ignore=Check("忽略爆发能量",current?["ignore"].Yes()==true,_=>Changed());
    matchHp=Check("按记录校准生命",current?["matchRecordedHp"]?.Yes()??true,_=>Changed());
    matchHp.ToolTip="双水队中，若记录低于零生命副词条的下限，且相差不超过一份共鸣，仅在复现时抵消该角色的一份双水加成。关闭后重新试算可恢复本地规则。";
    timing=Check("对齐时点",true,_=>Changed());
    pad=Check("补足首尾",true,_=>Changed());
    pad.ToolTip="当原记录第 0 秒已经命中时，把本地起手时间计入排轴。末击落在边界时最多再补 6 帧。取消勾选可按原时长复测。";
    timing.Click+=(_,_)=>pad.IsEnabled=timing.IsChecked==true;
    timing.ToolTip="按前台时间估计等待帧。记录无法确定每次按键和动画取消时点。";
    ignore.ToolTip="仅用于排查能量不足，勾选后会随排轴副本保存。";
    controls=Wrap(T("蓝图",Dim),version,T("敌人等级",Dim),Number(options,"enemy",66,true,Changed),
       T("抗性 %",Dim),Number(options,"res",66,false,Changed),timing,pad,ignore,load,generate);
    version.SelectionChanged+=(_,_)=>Changed();
    save=Btn("另存排轴…",Save);
    apply=Btn("带入为副本",Accept,true,"用估算排轴替换当前编辑内容并模拟，不改动源文件和练度库。");
    var cancel=Btn("关闭",View.Close);cancel.IsCancel=true;
    var footer=Docked(status,right:Wrap(cancel,save,apply));
    var header=Col(heading,Wrap(original,calculated,diff),info,Block(controls,Bar,5),condition);
    void Tab(string label,UIElement content)=>tabs.Items.Add(new TabItem{Header=label,Content=content});
    Tab("伤害对照",ComparisonPage());
    Tab("装备",Docked(gear,bottom:Para("副词条和花、羽部位没有完整记录。估算结果只用于这份方案，不会修改个人练度。")));
    Tab("前台分段",segments);
    Tab("技能汇总",groups);
    find.TextChanged+=(_,_)=>Filter();
    Tab("原始逐击",Docked(hits,Wrap(T("筛选角色、元素或技能",Dim),find,Btn("清空",()=>find.Clear()),count)));
    Tab("推测动作",Docked(actions,bottom:Para("参考秒是动作推测依据，包含命中、切人或触发时间。实际执行帧请看试算后的战斗时间轴。")));
    Tab("面板差值",panels);
    Tab("生命核对",HealthPage());
    Tab("核对提示",Scroll(Block(notes,PanelBg,10)));
    compare=Btn("固定草稿对照 V2 / V3",()=>_ = Rebuild(true),true);
    Tab("版本对照",Docked(Scroll(versions),Col(
        Wrap(compare,Para("先临时加载两个版本的角色包，再对照同一份草稿。已启用的本机蓝图可直接使用。")),
        Para("保持当前试算的动作、时长、配装和种子不变。对照结果只供查看，带入副本仍按上方选中的版本。"))));
    View.Content=Block(Docked(tabs,header,footer),PanelBg,12);
    Enable(false);
    View.Loaded+=async(_,_)=>await Init();
    View.Closed+=(_,_)=>{closed.Cancel();closed.Dispose();};
 }
 static string F(J x)=>x==null?"—":x.D().ToString("N0");
 static string Time(J x)=>x.D().ToString("0.00#");
 static string Rate(double a,double b)=>b>0?(a/b-1).ToString("+0.00%;-0.00%;0.00%"):"—";
 static string El(J el)=>el.Str() switch{"Pyro"=>"火","Hydro"=>"水","Electro"=>"雷","Cryo"=>"冰","Anemo"=>"风","Geo"=>"岩","Dendro"=>"草","Physical"=>"物理",var x=>x};
 static string Act(J a)=>a["key"].Str() switch{
   "skill"=>a["params"].Str().Contains("hold=1")?"长按战技":"元素战技","burst"=>"元素爆发","attack"=>"普攻","charge"=>"重击",
   "dash"=>"冲刺","jump"=>"跳跃","wait"=>"等待","walk"=>"移动","high_plunge"=>"高空下落","aim"=>"瞄准射击","swap"=>"切人",var s=>s};
 static string Label(J stat)=>stat.Str() switch{
   "Elemental Mastery"=>"精通","Crit Rate"=>"暴击","Crit DMG"=>"暴伤","Energy Recharge"=>"充能","Healing Bonus"=>"治疗",
   "HP" or "HP%"=>"生命","ATK" or "ATK%"=>"攻击","DEF" or "DEF%"=>"防御",var s when s.EndsWith(" DMG")=>El(s[..^4])+"伤",var s=>s};
 string Member(int i)=>i<0?"其他来源":report["roles"][i]["name"].Str();
 string Ability(int i)=>"#"+i+"   "+record["abilities"][i].Str();
 void Enable(bool busy){
   working=busy;
   controls.IsEnabled=!busy&&record!=null;
    matchHp.IsEnabled=!busy&&record!=null;
   apply.IsEnabled=save.IsEnabled=!busy&&candidate!=null;
    compare.IsEnabled=!busy&&candidate!=null;
 }
 void Filter(){
   string key=find.Text.Trim();
   var rows=key==""?details:details.Where(h=>h.Name.Contains(key,StringComparison.OrdinalIgnoreCase)||
      h.El.Contains(key,StringComparison.OrdinalIgnoreCase)||h.Ability.Contains(key,StringComparison.OrdinalIgnoreCase)).ToArray();
   hits.ItemsSource=rows;count.Text=$"{rows.Length:N0} / {details.Length:N0} 条";
 }
 void DisplaySource(){
    pad.Visibility=record["hits"] is Arr list&&list.Count>0&&list[0][0].D()==0?Visibility.Visible:Visibility.Collapsed;
    if(current!=null)pad.IsChecked=current["seconds"].D()>report["elapsed"].D()+.02;
    var roles=report["roles"].AsArray();
    heading.Text="Lunaris   "+report["gameVersion"].Str()+"     "+string.Join("  /  ",roles.Where(r=>r["slot"].I()>=0).Select(r=>r["name"].Str()));
    original.Text="原记录   "+F(report["dps"])+" DPS";
    var enemy=report["enemy"];string target=enemy["monsterId"].I()==24010101?"遗迹守卫":enemy["name"].Str();
    info.Text=$"总伤 {F(report["totalDamage"])}    ·    {Time(report["elapsed"])} 秒    ·    {F(report["hits"])} 条命中，含 {F(report["zeros"])} 条零伤害    ·    {target}   #{enemy["monsterId"].Str()}";
    chartWho.ItemsSource=new[]{"全队"}.Concat(roles.Select(r=>r["name"].Str())).ToArray();
    chartWho.SelectedIndex=0;
    gear.ItemsSource=record["team"].AsArray().Select((m,i)=>new{
       Name=Member(i),Talent=string.Join(" / ",m["talents"].AsArray().Take(3).Select(t=>t["level"].Str())),
       Weapon=roles[i]["weapon"].Str()+(m["weapon"] is {} w?$"  Lv.{w["level"].Str()} 精{w["refinement"].Str()}":""),
       Set=string.Join("  ",roles[i]["sets"].AsArray().Select(s=>s.Str())),
       Main=string.Join(" / ",new[]{"sands","goblet","circlet"}.Select(k=>Label(m["mainStats"].AsArray().FirstOrDefault(x=>x["slot"].Str()==k)?["stat"])))
    }).ToList();
    segments.ItemsSource=report["windows"].AsArray().Select(x=>new{Name=x["active"].Str(),Start=Time(x["start"]),End=Time(x["end"]),
       Span=(x["end"].D()-x["start"].D()).ToString("0.00"),Hits=x["count"].I(),Total=F(x["total"]),Own=F(x["own"]),Other=F(x["total"].D()-x["own"].D())}).ToList();
    groups.ItemsSource=report["groups"].AsArray().Select(g=>new{Name=Member(g["slot"].I()),El=El(g["el"]),Count=g["count"].I(),Crit=g["crits"].I(),
       Damage=F(g["total"]),Range=Time(g["first"])+" – "+Time(g["last"]),Ability=Ability(g["key"].I())}).ToList();
    var names=roles.ToDictionary(r=>r["avatarId"].I(),r=>r["name"].Str());
    details=record["hits"].AsArray().Select((h,i)=>new Hit(i+1,Time(h[0]),names[h[1].I()],El(h[4]),F(h[2]),h[3].I()==1?"是":"",Ability(h[5].I()))).ToArray();
    Filter();
 }
 void DisplayComparison(J sim,string caption="本地估算"){
    chartData=sim;
    DisplayHealth(sim);
    DrawChart();
    calculated.Text=sim==null?"":caption+"   "+F(sim["dps"])+" DPS";
    diff.Text=sim==null?"":Rate(sim["dps"].D(),report["dps"].D())+"    ·    "+F(sim["iterations"])+" 次模拟";
    if(sim!=null)diff.Text+="    ·    本地 "+Time(sim["seconds"])+" 秒";
    party.ItemsSource=report["roles"].AsArray().Select(role=>{
       int slot=role["slot"].I();
       if(slot>=0)slot=ComparisonSlot(sim,slot);
       var localDps=slot>=0&&sim?["teams"] is Arr scores&&slot<scores.Count?scores[slot]:null;
       var localHits=slot>=0&&sim?["counts"] is Arr counts&&slot<counts.Count?counts[slot]:null;
       double total=role["total"].D(),dps=total/report["precise"].D();
       return new{Name=role["name"].Str(),Level=role["slot"].I()<0?"—":$"{role["level"].Str()}  /  {role["cons"].Str()} 命",
         Total=F(role["total"]),Share=report["totalDamage"].D()>0?(total/report["totalDamage"].D()).ToString("P1"):"—",
         Counts=F(role["count"])+"  /  "+F(role["crits"]),Dps=F(dps),Sim=F(localDps),Delta=localDps==null?"—":Rate(localDps.D(),dps),Hits=F(localHits)};
    }).ToList();
 }
 void ShowNotes(J items){
   notes.Children.Clear();
   notes.Children.Add(T("原记录校验",Blue,14,true));
   var sums=report["sums"];
   notes.Children.Add(Para($"逐击合计 {F(sums["hits"])}　角色与其他来源 {F(sums["party"])}　分桶合计 {F(sums["buckets"])}　统计时长 {report["precise"].D():0.######} 秒。原表各项独立取整，可能相差几个点。",White));
   notes.Children.Add(T("模拟条件和推测",Blue,14,true));
   notes.Children.Add(Para("文件不包含完整按键、随机种子、初始血量和敌方等级。试算采用单目标和固定种子 7741，命中停顿开启，切人延迟 3 帧。"+(record["enemy"]["monsterId"].I()==24010101?"遗迹守卫的物理抗性单独设为 70%。":"请核对敌方抗性。"),White));
   if(items is Arr list)foreach(var n in list)notes.Children.Add(Para("•  "+n.Str(),White));
 }
 void ShowVersions(J pair,J sim){
    versions.Children.Clear();
    if(pair?["missing"] is Arr errors&&errors.Count>0){
       foreach(var e in errors)versions.Children.Add(Para(e.Str(),Gold));
       return;
    }
    if(pair?["v2"] is not Obj v2||pair["v3"] is not Obj v3)return;
    string Delta(double d)=>d.ToString("+#,##0;-#,##0;0");
    versions.Children.Add(T($"全队   V2   {F(v2["dps"])}      V3   {F(v3["dps"])}      {Rate(v3["dps"].D(),v2["dps"].D())}    ·    每组 {F(sim["iterations"])} 次",Blue,15,true));
    var table=Table(("队员","Name",112),("V2 DPS","Old",125),("V3 DPS","New",125),("个人变化","Change",114),("命中 V2 / V3","Counts",130),("仅换该角色的全队变化","Alone",0));
    table.ItemsSource=record["team"].AsArray().Select((_,i)=>new{
      Name=Member(i),Old=F(v2["teams"][i]),New=F(v3["teams"][i]),
      Change=Delta(v3["teams"][i].D()-v2["teams"][i].D()),
      Counts=F(v2["counts"][i])+"   /   "+F(v3["counts"][i]),
      Alone=pair["alone"][i] is {} x?Delta(x.D())+" DPS":"内置角色"
    }).ToArray();
    table.Height=190;versions.Children.Add(table);
    versions.Children.Add(Para("个人变化比较两套完整队伍。最后一列以整队 V2 为基准，仅替换该角色为 V3。角色间的增益会相互影响，最后一列不能直接相加。命中数取第一个样本。",White));
    if(pair["warnings"] is Arr warnings&&warnings.Count>0)
      versions.Children.Add(Para("部分组合出现"+string.Join("、",warnings.Select(w=>w.Str()))+"。请先核对是否完成整段排轴。",Gold));
    if(ignore.IsChecked==true)versions.Children.Add(Para("本次忽略爆发能量限制。",Gold));
 }
 void Changed(){
    if(record==null||working)return;
    candidate=null;
    versions.Children.Clear();
    fittedPanels=null;
    actions.ItemsSource=panels.ItemsSource=null;
    DisplayComparison(null);ShowNotes(report["notes"]);
    condition.Text="试算条件已改动。";
    status.Text="选择「重新试算」更新结果。";
    Enable(false);
 }
 async Task Init(){
    Enable(true);
    try{
       var r=await Bridge("lunaris",extra:new Obj{["record"]=input.Copy()},token:closed.Token);
       if(closed.IsCancellationRequested)return;
       report=r["report"];record=r["record"];
       DisplaySource();DisplayComparison(null);ShowNotes(report["notes"]);
       if(source==null){
          condition.Text="已保留当前编辑。重新试算会从原记录重新推测一份草稿。";
          if(current!=null)DisplayComparison(current,"当前方案");
          status.Text=current==null?"当前方案尚没有对应的新结果，请先在主窗口重新模拟。":"当前方案与原记录对照。"+(current["ignore"].Yes()?"当前方案忽略爆发能量。":"");
          Enable(false);return;
       }
       Enable(false);await Rebuild();
    }catch(Exception e){Error(e,"无法解析战斗记录");}
 }
 void Error(Exception e,string message){
    if(closed.IsCancellationRequested)return;
    if(record==null)heading.Text=message;
    status.Text=message+"。"+e.Message;
    Enable(false);
 }
 Arr Actors(){
   var names=report["roles"].AsArray().Select(r=>r["name"].Str()).ToHashSet();
   return new Arr(temporary.Values.Concat(local.Where(x=>!temporary.ContainsKey(x["name"].Str())))
       .Where(x=>Regex.Match(x["name"].Str(),@"^(.+) · 7\.4 V[23]$") is {Success:true} m&&names.Contains(m.Groups[1].Value))
       .Take(33).Select(x=>x.Copy()).ToArray());
 }
 internal async Task Rebuild(bool compareVersions=false){
    if(record==null||working)return;
    Changed();Enable(true);
    status.Text="正在匹配开场属性、推测动作并试算…";
    condition.Text=temporary.Count>0?"临时角色包仅在本窗口有效。":"试算使用本机已启用的角色。";
    try{
      var q=(Obj)options.Copy();
      q["mode"]="draft";q["record"]=record.Copy();q["prefer"]=modes[version.SelectedIndex];
      q["actors"]=Actors();q["timing"]=timing.IsChecked==true;q["ignoreEnergy"]=ignore.IsChecked==true;
      q["includeStartup"]=pad.IsChecked==true;
      q["matchRecordedHp"]=matchHp.IsChecked==true;
      q["compareVersions"]=compareVersions;
      var r=await Bridge("lunaris",extra:q,token:closed.Token);
      if(closed.IsCancellationRequested)return;
      var missing=r["missing"].AsArray();
      ShowNotes(r["notes"]);
      if(missing.Count>0){
         condition.Text="可只读查看原记录。"+(missing.Any(m=>m.Str().Contains("蓝图"))?"请选择对应的角色发布包，或更换版本。":"请在「核对提示」中查看详情。");
         status.Text=missing[0].Str()+(missing.Count>1?$"（共 {missing.Count} 项）":"");
         foreach(var m in missing)notes.Children.Add(Para(m.Str(),Gold));
         return;
      }
      var p=r["plan"];
      var sim=r["local"];
      if(compareVersions)ShowVersions(r["comparison"],sim);
      var steps=p["steps"].AsArray();
      actions.ItemsSource=steps.Select((a,i)=>{
        var e=r["evidence"][i];
        return new{Index=i+1,Time=Time(e["time"]),Frame=e["frame"]==null?"—":"F"+e["frame"].Str(),
          Status=e["warning"]==null?e["status"].Str():e["status"].Str()+" · "+e["warning"].Str(),
          Name=Member(a["who"].I()),Action=Act(a),
          Times=a["params"].Str().StartsWith("f=")?a["params"].Str()[2..]:a["times"].Str(),Source=e["inferred"].Yes()?"推测":"触发",Why=e["reason"].Str()};
      }).ToList();
      fittedPanels=r["panels"] as Arr;
      condition.Text=string.Join("    ·    ",r["selected"].AsArray().Select(x=>x.Str()))+(temporary.Count>0?"    |    已加载临时角色包":"");
      DisplayComparison(sim,p["ignore"].Yes()?"忽略能量":"本地估算");
      if(sim["health"] is Arr health&&health.Any(h=>h["adjusted"].Yes()))
         condition.Text+=$"    |    生命核对 · {health.Count(h=>h["adjusted"].Yes())} 人使用记录校准";
      var warnings=sim["warnings"].AsArray();
      var stopped=r["evidence"].AsArray().Select((item,i)=>(item,i)).FirstOrDefault(x=>x.item["frame"]==null||x.item["status"].Str()=="未执行");
      var hint=stopped.item!=null?$"第 {stopped.i+1} 步未执行　"+(stopped.item["warning"]?.Str()??"请查看推测动作"):
        warnings.Count>0?"试算提示　"+string.Join("、",warnings.Select(x=>x.Str())):
        p["ignore"].Yes()?"已忽略爆发能量，不能据此判断循环。":"请核对动作、面板与模拟条件。";
      status.Text=$"{steps.Count} 步估算    ·    本地样本 {F(sim["hitCount"])} 条命中    ·    "+hint;
      await Bridge("check",p,token:closed.Token);
      if(!closed.IsCancellationRequested)candidate=p;
    }catch(Exception e){Error(e,"无法生成草稿，仍可查看原记录");}
    finally{if(!closed.IsCancellationRequested)Enable(false);}
 }
 async void ChooseKit(){
    var dialog=new Microsoft.Win32.OpenFileDialog{Filter="角色发布包|*.release.json|JSON|*.json",Title="临时加载 7.4 V2 或 V3 角色发布包"};
    if(dialog.ShowDialog(View)!=true)return;
    await LoadKit(dialog.FileName);
 }
 internal async Task LoadKit(string path){
   if(working||record==null)return;
   Changed();Enable(true);status.Text="正在验证发布包并重新编译角色源图…";
   try{
     var bundle=await Task.Run(async()=>{
        var document=ReleaseCodec.ReadFile(path);
        if(document["format"].Str()!=ReleaseCodec.Format||document["mode"].Str()!="editable"||
           document["assets"] is not Arr rows||rows.Count is 0 or >32||rows.Any(r=>r["kind"].Str()!="actor"))
           throw new InvalidDataException("请选用只含角色的可编辑 .release.json 发布包。");
        return await ReleaseCodec.Open(Home,document,db);
     });
     if(closed.IsCancellationRequested)return;
     var entries=bundle.Assets.Values.Select(r=>r.Runtime).Where(x=>Regex.IsMatch(x["name"].Str(),@" · 7\.4 V[23]$")).ToList();
     if(entries.Count==0||entries.Select(x=>x["name"].Str()).Distinct().Count()!=entries.Count)
        throw new InvalidDataException("未找到名称唯一的 7.4 V2 或 V3 角色。");
     foreach(var x in entries)temporary[x["name"].Str()]=x;
     var suffix=entries.Select(x=>x["name"].Str()[^2..]).Distinct().ToArray();
     if(suffix.Length==1)version.SelectedIndex=suffix[0]=="V2"?1:2;
     Enable(false);await Rebuild();
   }catch(Exception e){Error(e,"加载失败");}
 }
 void Save(){
    if(candidate==null||working)return;
    var dialog=new Microsoft.Win32.SaveFileDialog{Filter="排轴方案|*.json",FileName=string.Concat(candidate["title"].Str().Split(Path.GetInvalidFileNameChars()))+".json"};
    if(dialog.ShowDialog(View)!=true)return;
    if(source!=null&&Path.GetFullPath(dialog.FileName).Equals(Path.GetFullPath(source),StringComparison.OrdinalIgnoreCase)){
       status.Text="请另选文件名，保留原始战斗记录。";return;
    }
    try{Atomic(dialog.FileName,candidate.ToJsonString(Pretty));status.Text="已保存独立副本　"+Path.GetFileName(dialog.FileName);}
    catch(Exception e){Error(e,"另存失败");}
 }
 void Accept(){
   if(candidate==null||working)return;
   if(!valid()){status.Text="当前方案已变化或模拟正在进行，请重新打开本窗口。";return;}
   Accepted=candidate;View.Close();
 }
}
