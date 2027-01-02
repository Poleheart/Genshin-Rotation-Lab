namespace Rotation;
partial class MainWin {
 string ModeName(string m)=>m switch{"N5"=>"无畏 N5","N6"=>"绝境 N6","W9"=>"世界等级 9",_=>"自定义"};
 void Enemies(){
   var d=Dialog(this,"敌人图鉴  /  选择预设",890,698);
   var all=db["monsters"].AsArray();var m=plan["monster"];int choice=m?["id"].I()??4;string mode=m?["difficulty"].Str() is "N6" or "W9"?m["difficulty"].Str():"N5";
   string[] groups=["全部敌人","幽境危战","地方传奇",..all.Skip(29).Select(v=>v["family"].Str()).Distinct(),..db["rounds"].AsArray().Select(x=>x[0]+" 期")];
   var family=Pick(groups,0,null,161);var search=Box("",185);search.ToolTip="搜索名称、阶段或机制";
   var list=Table(("编号","Id",50),("名称","Name",0),("分类","Type",113));
   var pane=Col();
   string ChosenMode()=>all[choice]["modes"][mode]!=null?mode:all[choice]["modes"]["N5"]!=null?"N5":"W9";
   J Profile()=>all[choice]["modes"][ChosenMode()];
   void Apply(){ExecuteWork(plan,"enemy.select",McpObj(("id",choice),("difficulty",ChosenMode())));d.Close();Mark();Sidebar();}
   void Describe(){
    var e=all[choice];var q=Profile();var spec=q["monster"];pane.Children.Clear();
    pane.Children.Add(Para(e["name"].Str(),Blue));pane.Children.Add(T(e["family"].Str()+"   ·   "+e["phase"],White,14,true));
    if(e["modes"].AsObject().Count>1){
     var modes=Wrap();
     foreach(var (key,_) in e["modes"].Pairs()){
      string label=key switch{"N5"=>"N5  无畏","N6"=>"N6  绝境",_=>"大世界 9"};
      modes.Children.Add(Btn(label,()=>{mode=key;Describe();},ChosenMode()==key));
     }
     pane.Children.Add(modes);
    }
    pane.Children.Add(T(ModeName(spec["difficulty"].Str())+"    Lv."+q["enemy"],White,14,true));
    pane.Children.Add(Para(EncounterReadout.HpLabel(spec),Green));
    pane.Children.Add(Para("基础抗性   "+q["res"]+"%    "+string.Join("   ",q["overrides"].Pairs().Select(z=>db["elements"][z.Key]+" "+z.Value+"%"))));
    if(e["resNote"]!=null)pane.Children.Add(Para("资料中的阶段抗性    "+e["resNote"]));
    pane.Children.Add(Para("本地近似机制\n"+e["mechanic"],White));
    pane.Children.Add(Para(EncounterReadout.RuleLabel(spec)));
    pane.Children.Add(Para(e["estimate"].Yes()?"同类水下敌人的生命值按等级曲线估算。":"基础生命值来自单人资料。阶段阈值、抗性变化和交互为近似模型。",Gold));
    pane.Children.Add(Btn("查看资料来源 ↗",()=>Process.Start(new ProcessStartInfo(e["source"].Str()){UseShellExecute=true})));
    pane.Children.Add(Btn("应用敌人与难度",Apply,true));
   }
   void Refresh(){
    var g=family.SelectedIndex;var text=search.Text.Trim();
    var choices=all.Select((v,i)=>new{Id=i,Name=v["name"].Str(),Type=v["family"].Str(),text=v["name"]+" "+v["phase"]+" "+v["mechanic"]}).Where(o=>(g==0||g==1&&o.Id<29||g==2&&o.Id>=29||g>2&&(o.Type==groups[g]||db["rounds"].AsArray().Any(r=>r[0]+" 期"==groups[g]&&r.AsArray().Skip(1).Any(k=>k.I()==o.Id))))&&o.text.Contains(text,StringComparison.OrdinalIgnoreCase)).ToArray();
    list.ItemsSource=choices;list.SelectedValuePath="Id";
    if(choices.Length>0){list.SelectedIndex=Math.Max(0,Array.FindIndex(choices,x=>x.Id==choice));list.ScrollIntoView(list.SelectedItem);}else pane.Children.Clear();
   }
   list.SelectionChanged+=(_,_)=>{if(list.SelectedValue is int n){choice=n;Describe();}};
   list.MouseDoubleClick+=(_,_)=>{if(list.SelectedIndex>=0)Apply();};
   family.SelectionChanged+=(_,_)=>Refresh();search.TextChanged+=(_,_)=>Refresh();Refresh();
   d.Content=Docked(Split(true,list,Scroll(Block(pane,PanelBg,10)),.54,270,220),Block(Wrap(T("分类"),family,T("查找"),search,Btn("怪物工坊",()=>{d.Close();OpenEnemyEditor();},false,EditorHelp("enemy")),Btn("切回训练目标",()=>{ExecuteWork(plan,"enemy.dummy",new Obj());d.Close();Mark();Sidebar();})),Bar,6));d.ShowDialog();
 }
 void EnvironmentEditor()=>EnvironmentDialog().ShowDialog();
 Window EnvironmentDialog(bool focusAuras=false){
  var d=Dialog(this,"战斗环境与机制参数",650,710);var p=plan.Copy();var col=Col(T("目标与位置",Blue,14,true));
  void Fields(J a,params (string,string)[] items){foreach(var (key,title) in items)col.Children.Add(Labelled(title,Number(a,key,double.NaN,key is "hp" or "enemy" or "targets" or "freeze" or "hurt" or "pullWeight",assign:v=>{
    if(a==p)WorkEnvironmentField(p,key,v);else WorkMonsterField(a,key,v);
   }),210));}
  PrepareBossFields(p);
  bool duck=p["monster"]?["id"].I()==9;
  var hurtSources=Wrap();
  void DrawHurtSources(){
    hurtSources.Children.Clear();
    int count=duck?6:Math.Clamp(p["targets"].I(),1,5);
    int selected=p["hurtEnemy"]?.I()??0;
    if(selected<0||selected>count)p["hurtEnemy"]=selected=0;
    for(int i=0;i<=count;i++){
      int slot=i;
      var b=Btn(slot==0?"环境":duck?(slot==1?"本体":"机关 "+(slot-1)):"敌人 "+slot,()=>{p["hurtEnemy"]=slot;DrawHurtSources();},selected==slot);
      b.Padding=M(7,4);hurtSources.Children.Add(b);
    }
  }
  var dummyRows=Col();
  bool isScene=p["enemyBlueprint"]?["program"]?["scene"]!=null;
  if(isScene)col.Children.Add(Para("已启用多目标遭遇。对象数量、坐标、护盾和触达高度由敌人蓝图提供，交互方式在「遭遇」里设置。",Green));
  else if(p["enemyBlueprint"]?["program"] is {} target)
    col.Children.Add(Para("已使用敌人蓝图「"+target["name"]+"」。目标数量仅指首领，每个首领单独结算血线与增援。生命值上限和阶段请在怪物工坊中编辑。",Green));
  Fields(p,("enemy","等级"));
  NumericField amount=null;
  var radius=Number(p,"radius",double.NaN,false);var ahead=Number(p,"distance",double.NaN,false);
  var spotNote=Para("");
  if(!duck)amount=Number(p,"targets",double.NaN,true,RefreshDummies);
  if(!isScene){
   if(duck)col.Children.Add(Para("重拳出击鸭 · 1 个首领与 5 个冲鸭机关。机关在歼灭阶段登场，可分别命中。",Green));
   else col.Children.Add(Labelled("目标数量  1 – 5",amount,210));
   col.Children.Add(Labelled("目标半径 / 米",radius,210));
   col.Children.Add(Labelled("正前方距离 / 米",ahead,210));
   if(p["monster"]==null&&p["enemyBlueprint"]==null)col.Children.Add(Docked(spotNote,left:Btn("布置木桩…",()=>{
    LayoutWindow(d,p,(choice,positions)=>{
     ExecuteWork(p,"enemy.layout",McpObj(("preset",choice),("positions",positions?.Copy())));
     RefreshDummies();
    }).ShowDialog();
   })));
  }
  void RefreshDummies(){
    var places=PlacementOf(p);
    if(amount!=null){amount.Text=p["targets"].Str();amount.IsEnabled=places==null;}
    radius.IsEnabled=ahead.IsEnabled=places==null;
    spotNote.Text=places==null?"自动排列。可单独编辑每个目标的位置。":places.Count+" 根木桩采用独立位置与半径。";
    DrawHurtSources();
    dummyRows.Children.Clear();if(p["monster"]!=null||isScene)return;
    if(p["dummyAuras"]==null)p["dummyAuras"]=new Arr();
    var entries=p["dummyAuras"].AsArray();
    var elements=WorkAuraElements;
    dummyRows.Children.Add(T("木桩元素附着",Blue,14,true));
    for(int i=0;i<p["targets"].I();i++){
      if(i>=entries.Count)entries.Add(new Obj{{"element",""},{"units",1},{"fixed",false}});
      int dummy=i;
      var cfg=entries[i];
      var strip=Wrap();
      var strength=Number(cfg,"units",87,false,assign:v=>WorkSetAura(p,dummy,McpObj(("units",v))));
      var fixedAura=Check("持续附着",cfg["fixed"].Yes(),v=>WorkSetAura(p,dummy,McpObj(("fixed",v))));
      void Paint(){
        strip.Children.Clear();
        foreach(string el in elements){
          var active=cfg["element"].Str()==el;
          var b=Btn(el==""?"无":db["elements"][el].Str(),()=>{WorkSetAura(p,dummy,McpObj(("element",el)));Paint();},active);
          b.Padding=M(7,4);b.MinWidth=27;
          if(el!=""){b.Foreground=B(active?Back:Palette[el]);if(active)b.Background=B(Palette[el]);}
          strip.Children.Add(b);
        }
        strength.IsEnabled=fixedAura.IsEnabled=cfg["element"].Str()!="";
      }
      Paint();
      dummyRows.Children.Add(Wrap(T("木桩 "+(i+1)),strip,strength,T("U",Dim),fixedAura));
    }
    dummyRows.Children.Add(Para("开局施加 0.1 – 4 U，按引擎规则初始保留 80%，之后自然衰减。勾选持续附着会在消耗后补回，不额外造成伤害。"));
  }
  RefreshDummies();col.Children.Add(dummyRows);
  if(focusAuras)d.ContentRendered+=(_,_)=>dummyRows.BringIntoView();
  col.Children.Add(T("敌人行动",Blue,14,true));col.Children.Add(BehaviorControls(p));
  col.Children.Add(T("星超导 · 极星辉域",Blue,14,true));
  void SetField(int frames){
    WorkEnvironmentField(p,"polestarFrames",frames);
  }
  var lifetime=new NumericField((p["polestarFrames"]?.I()??360).ToString(),1,10800,true,
    v=>SetField(int.Parse(v)),112){Tag="polestarFrames",DefaultValue=()=>360,ToolTip="每次展开、刷新后重新计时。刷新持续时间不会重置结算间隔。"};
  void PresetFrames(int frames){lifetime.Text=frames.ToString();SetField(frames);}
  col.Children.Add(Labelled("持续帧",Wrap(lifetime,Btn("默认 360",()=>PresetFrames(360)),
      Btn("试用 480",()=>PresetFrames(480))),118));
  void Pulse(int frames){
    WorkEnvironmentField(p,"polestarPulseFrames",frames);
  }
  var period=new NumericField((p["polestarPulseFrames"]?.I()??240).ToString(),1,10800,true,
    v=>Pulse(int.Parse(v)),112){Tag="polestarPulseFrames",DefaultValue=()=>240,ToolTip="从辉域形成时起，按这一间隔结算实际附着层数。"};
  void SetPulse(int frames){period.Text=frames.ToString();Pulse(frames);}
  col.Children.Add(Labelled("结算间隔帧",Wrap(period,Btn("默认 240",()=>SetPulse(240)),
      Btn("木桩 234",()=>SetPulse(234))),118));
  col.Children.Add(Para("仅本方案生效。480 帧持续时间来自达妮卡试用，234 帧间隔来自女皇六命木桩录像的估算。每次结算都按实际附着计层。",Dim));
  if(p["pullWeight"]==null)p["pullWeight"]=0;
  var petrify=Wrap();
  void PaintPetrify(){
    petrify.Children.Clear();
    bool? mode=p["petrifyImmune"]?.Yes();
    var auto=p["monster"]!=null&&p["monster"]["id"].I()<29||p["enemyBlueprint"]!=null;
    foreach(bool? value in new bool?[]{null,false,true}){
      var label=value==null?(auto?"自动 · 免疫":"自动 · 可石化"):value==true?"免疫":"可石化";
      petrify.Children.Add(Btn(label,()=>{
        if(value==null)p.AsObject().Remove("petrifyImmune");else p["petrifyImmune"]=value.Value;
        PaintPetrify();
      },value==mode));
    }
  }
  PaintPetrify();col.Children.Add(Labelled("石化",petrify,116));
  col.Children.Add(Para("自动按幽境敌人、敌人蓝图免疫，木桩和地方传奇可石化。石化暂停指定敌人的攻击，环境伤害照常。",Dim));
  Fields(p,("pullWeight","牵引重量，0 固定"));
  col.Children.Add(Para("只影响牵引。0 表示不移动，60 可测试轻型敌人，120 可测试重型敌人。所有初始目标使用相同重量。",Dim));
  Fields(p,("freeze","冻结抗性 %"),("res","基础抗性 %"));
  col.Children.Add(T("单独抗性 · 留空沿用基础值",Blue,14,true));
  foreach(var kv in db["elements"].Pairs()){
   var a=p["overrides"];var k=kv.Key;col.Children.Add(Labelled(kv.Value+"抗性 %",new NumericField(a[k].Str(),-200,500,false,v=>{WorkResistance(p,k,v==""?null:(J)double.Parse(v));},allowEmpty:true){DefaultValue=()=>p["res"].D()},210));
  }
  col.Children.Add(T("环境微粒与周期受击",Blue,14,true));
  col.Children.Add(Para("周期受击按时间单独结算，即使敌人招式落空，环境伤害依然有效。只看主动出招时将周期受击伤害设为 0。"));
  Fields(p,("particles","无色微粒间隔 / 秒，0 关闭"),("hurt","周期受击伤害，0 关闭"),("hurtEvery","受击间隔 / 秒"),("hurtPoise","削韧值，0 沿用原打断判定"));
  col.Children.Add(Labelled("周期受击来源",hurtSources,118));
  var hurtTypes=Wrap();
  void DrawHurtTypes(){
    hurtTypes.Children.Clear();
    var selected=p["hurtElement"]?.Str()??"physical";
    foreach(string key in new[]{"physical","pyro","hydro","anemo","electro","dendro","cryo","geo"}){
      bool chosen=selected==key;
      var b=Btn(db["elements"][key].Str(),()=>{p["hurtElement"]=key;DrawHurtTypes();},chosen);
      b.Padding=M(7,4);b.MinWidth=27;
      if(Palette.TryGetValue(key,out var color)){
        b.Foreground=B(chosen?Back:color);
        if(chosen)b.Background=B(color);
      }
      hurtTypes.Children.Add(b);
    }
  }
  DrawHurtTypes();
  col.Children.Add(Labelled("受击伤害类型",hurtTypes,118));
  col.Children.Add(Para("环境使用设定值。选择敌人后还会计入该敌人的攻击力修正，敌人倒下后停止。受击仍结算抗性与护盾，不施加元素附着。",Dim));
  var m=p["monster"];
  if(m!=null){
    col.Children.Add(T("敌人机制 · 近似模型",Blue,14,true));
    Fields(m,("hp",duck?"本体生命值":"首个目标生命值"));
    if(m["targetHP"] is Arr hp)for(int i=1;i<hp.Count;i++){int j=i;col.Children.Add(Labelled((duck?"冲鸭机关 "+i:"目标 "+(i+1))+" 生命值",new NumericField(hp[i].Str(),1,999999999,true,v=>hp[j]=int.Parse(v),dragScale:1000),210));}
    if(duck){
     col.Children.Add(Para(EncounterReadout.RuleLabel(m),Dim));
     Fields(m,("gate","充满所需反应数"),("armor","歼灭时额外抗性 %"),("weak","过载减抗 %"),("back",m["difficulty"].Str()=="W9"?"撞击扣血比例 %":"机关返伤系数 %"),("start","首次歼灭 / 秒"),("period","歼灭时长 / 秒"),("window","过载瘫痪 / 秒"));
    }else if(m["id"].I()==16){
     col.Children.Add(Para(EncounterReadout.RuleLabel(m),Dim));
     Fields(m,("gate","豪胆上限"),("armor","奋勇额外抗性（非雷）%"),("start","首次饮用 / 秒"),("period","满豪胆自然耗尽 / 秒"),("window","未满再饮间隔 / 秒"));
     if(m["difficulty"].Str()!="W9")Fields(m,("back","非星烁反噬比例 %"));
    }else{
    Fields(m,("gate","阶段阈值"),("armor","额外抗性 %"),("weak","瘫痪减抗 %"),("back","反噬系数 %"),("start","首次启动 / 秒"),("period","阶段时长 / 秒"),("window","输出窗口 / 秒"),("hurt","反击伤害基数"));
    col.Children.Add(Labelled("手动交互时间 / 秒，逗号分隔",Box(m["manual"].Str(),double.NaN,v=>m["manual"]=v),210));
    }
  }
  d.Content=Block(Docked(Scroll(col),bottom:Btn("应用环境",async()=>{if(m?["targetHP"] is Arr a)a[0]=m["hp"].I();try{await Bridge("check",p);plan=p;Mark();Reload();d.Close();}catch(Exception e){Warn(e.Message);}},true)),PanelBg,12);return d;
 }
 void Choose(int slot){
  var d=Dialog(this,"角色图鉴",760,660);var all=db["people"].AsArray();var q=Box("",158);
  var list=Table(("角色","Name",0),("元素","El",68),("武器","Type",100),("地区","Region",126),("星级","Star",65),("模型","Kind",108));
  var el=Pick(new[]{"全部元素"}.Concat(db["elements"].Pairs().Select(z=>z.Value.Str()).Where(x=>x!="物理")),0,null,95);
  var type=Pick(new[]{"全部武器"}.Concat(db["types"].Pairs().Select(z=>z.Value.Str())),0,null,103);
  var region=Pick(new[]{"全部地区"}.Concat(all.Select(c=>c["info"][1].Str()).Distinct()),0,null,111);
  var star=Pick(["全部星级","5★","4★"],0,null,90);
  bool Pass(ComboBox c,string v)=>c.SelectedIndex==0||v==c.SelectedItem?.ToString();
  void Refresh(){
   var rows=all.Select(c=>new{Id=c["id"].Str(),Name=c["name"].Str(),El=db["elements"][c["el"].Str()].Str(),Type=db["types"][c["type"].Str()].Str(),Region=c["info"][1].Str(),Star=c["info"][0]+"★",Kind=c["kind"].Str(),Alias=c["alias"].Str()}).Where(a=>Pass(el,a.El)&&Pass(type,a.Type)&&Pass(region,a.Region)&&Pass(star,a.Star)&&q.Text.Split(' ').All(k=>(a.Name+a.Id+a.Alias+a.El+a.Type+a.Region).Contains(k,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x.Name).ToList();
   list.ItemsSource=rows;list.SelectedValuePath="Id";list.SelectedIndex=0;
  }
  void Select(){
   if(list.SelectedValue is not string id)return;
   if(busy||slot>Team.Count||!FinishWorkspaceInput())return;
   if(!SetMember(slot,all.First(x=>x["id"].Str()==id)["default"]))return;d.Close();Character(slot);
  }
  foreach(var f in new[]{el,type,region,star})f.SelectionChanged+=(_,_)=>Refresh();q.TextChanged+=(_,_)=>Refresh();list.MouseDoubleClick+=(_,_)=>Select();Refresh();
  var tray=new UniformGrid{Rows=1};
  var hint=Para("将角色拖到下方或主窗口的队伍位置，使用图鉴默认配装。",Dim);
  void RefreshTray()=>FillTeamStrip(tray);
  RefreshTray();RosterChanged+=RefreshTray;d.Closed+=(_,_)=>RosterChanged-=RefreshTray;
  DragSource(list,()=>{
   if(list.SelectedValue is not string id)return null;
   var revision=planRevision;
   string Why(int target){
    if(!d.IsLoaded||revision!=planRevision||list.SelectedValue as string!=id)return "队伍或选择已变化，请重新拖动。";
    if(target<0||target>Team.Count||target>=4)return "请选择有效的队伍位置。";
    if(Team.Where((_,i)=>i!=target).Any(m=>GearOwner(m["id"].Str())==GearOwner(id)))return "队内已有该角色或其他元素的旅行者。";
    if(Team.At(target)?["id"].Str()==id)return "该位置已有此角色，原配装保留。";
    if(InventoryShelf.ProtectedSlot(plan,target))return "该位置有自定义角色或装备，请先在工坊核对。";
    return null;
   }
   Task Assign(int target){
    if(!busy&&Why(target)==null&&FinishWorkspaceInput()&&SetMember(target,people[id]["default"]))
     hint.Text=$"已将{Name(id)}放入第 {target+1} 位，可撤销。";
    return Task.CompletedTask;
   }
   return new RoleDrag(Name(id),-1,Why,Assign,text=>hint.Text=text);
  });
  d.Content=Docked(list,Block(Wrap(T("查找"),q,el,type,region,star),Bar,5),Col(hint,tray,Btn("选用角色",Select,true)));d.Show();
 }
 bool SetMember(int slot,J c){
   try{WorkPutMember(plan,slot,c);}catch(McpException e){Warn(e.Message);return false;}
   Mark();Reload();return true;
 }
 // Keep stable keys in the plan. A stale or disabled version stays selectable
 // on its owner even if the global library has changed since the save.
 ComboBox GearPick(J member,int part,IEnumerable<(string key,string label)> standard,Action changed=null){
   bool weapon=part<0;
   string kind=weapon?"weapon":"set", type=people[member["id"].Str()]["type"].Str();
   string current=weapon?member["weapon"].Str():member["pieces"][part]["set"].Str();
   var choices=new List<(string key,string label,Obj data)>();
   string Label(J m){
     string star=weapon?m["star"].Str():m["minStar"].Str()==m["star"].Str()?m["star"].Str():m["minStar"]+"–"+m["star"];
     string piece=weapon?"":"  ·  "+m["parts"].At(part).Str();
     return $"{star}★  {m["name"]}{piece}   [自定义 v{m["revision"]}]";
   }
   foreach(var item in GearMods.Items.Where(x=>x.Enabled&&x.Graph.Kind==kind&&(!weapon||x.Gear.Type==type)&&
     (!x.Gear.CircletOnly||part==4&&!member["pieces"].AsArray().Take(4).Any(p=>p["set"].Str()==x.Gear.Id)))
     .OrderByDescending(x=>x.Gear.Star).ThenBy(x=>x.Graph.Name)){
     choices.Add((item.Gear.Id,Label(item.Snapshot),ReleaseInputs.NewMount(item.Snapshot.Copy()).AsObject()));
   }
   foreach(var (key,data) in member["equipment"].Pairs().Where(x=>x.Value?["kind"].Str()==kind)){
     if(data is not Obj snapshot || part!=4&&snapshot["circletOnly"].Yes() || choices.Any(x=>x.key==key&&J.DeepEquals(snapshot,x.data)))continue;
     var origin=GearMods.Find(key);
     string suffix=origin==null?"来源不在库中":!origin.Enabled?"来源已停用":"保留已选版本";
     choices.Insert(0,(key,Label(snapshot)+"  ·  方案快照 · "+suffix,snapshot));
   }
   choices.AddRange(standard.Select(x=>(x.key,x.label,(Obj)null)));
   var combo=Pick(choices.Select(x=>x.label),choices.FindIndex(x=>x.key==current),i=>{
     var item=choices[i];
     GearLibrary.Select(member,item.key,item.data,part);
     changed?.Invoke();
   });
   combo.Tag=weapon?"武器选择":"套装选择"+part;
   combo.ToolTip="自定义装备保留选用时的版本。选择新版套装将同步同一角色穿戴的同编号部位。";
   return combo;
 }
 void Character(int slot){
   var c=Team[slot].Copy();var id=c["id"].Str();var who=people[id];var d=Dialog(this,Name(id)+"  /  角色配置",800,706);
   var tab=new TabControl();
   var settings=Col(T("角色与武器",Blue,14,true));
   void Field(string label,string key)=>settings.Children.Add(Labelled(label,Number(c,key,double.NaN,assign:v=>WorkMemberField(c,key,v)),234));
   Field("角色等级","level");Field("突破上限  20 / 40 / 50 … 100","cap");
   ComboBox cons=null;
   var rank=new NumericField(c["cons"].Str(),0,6,true,v=>cons.SelectedIndex=int.Parse(v),90);
   cons=Pick(new[]{"未激活"}.Concat(who["cons"].AsArray().Select((v,i)=>$"第{i+1}层 · {v}")),c["cons"].I(),i=>{WorkMemberField(c,"cons",i);rank.Text=i.ToString();});
   settings.Children.Add(Labelled("命之座",Docked(cons,right:rank),234));
   bool HasGraph(string kind)=>plan["blueprints"] is Arr items && items.Any(x=>x?["who"]?.Str()==id && x?["kind"]?.Str()==kind);
   var weapons=db["weapons"].Pairs().Where(k=>k.Value["type"].Str()==who["type"].Str()).OrderByDescending(k=>k.Value["star"].I()).Select(k=>(k.Key,k.Value["star"]+"★   "+k.Value["name"]));
   if(HasGraph("weapon"))weapons=weapons.Prepend(("labblueprint",BlueprintLabel(id,"weapon")+"  ·  临时"));
   var weaponParams=Box(c["wp"].Str(),double.NaN,v=>c["wp"]=v);
   var presets=new WrapPanel();
   void ShowWeaponArguments(){
     presets.Children.Clear();
     string weapon=c["weapon"].Str();
     string curve=c["equipment"]?[weapon]?["curve"].Str();
     string identity=WeaponArguments.Identity(id,c["avatar"]);
     int refinement=c["refine"].I();
     var hint=WeaponArguments.Find(string.IsNullOrEmpty(curve)?weapon:curve,identity,refinement);
     if(weapon=="exaiphanesblade"&&hint==null)
       presets.Children.Add(Para(!StoryArguments.IsTraveler(identity)
         ?"星锋剑 · 仅旅行者可触发武器特效。当前角色只获得武器基础属性。"
         :"星锋剑 · 精炼二阶起按掌握的元素数提高暴击伤害。"));
     if(hint==null)return;
     presets.Children.Add(Para(hint.Label+"　"+hint.Key+"  "));
     void SetParam(int? value)=>weaponParams.Text=WeaponArguments.Set(weaponParams.Text,hint.Key,value);
     foreach(var (number,caption) in hint.Examples)
       presets.Children.Add(Btn(caption,()=>SetParam(number),tip:hint.Key+"="+number));
     presets.Children.Add(Btn("用默认值",()=>SetParam(null),tip:"移除此项覆盖，使用武器或节点组中的默认值"));
   }
   settings.Children.Add(Labelled("武器",GearPick(c,-1,weapons,ShowWeaponArguments),234));
   ShowWeaponArguments();
   Field("武器等级","wl");Field("武器突破上限","wcap");
   settings.Children.Add(Labelled("精炼等阶",Number(c,"refine",double.NaN,after:ShowWeaponArguments),234));
   settings.Children.Add(T("基础天赋  ·  命之座等级另计",Blue,14,true));
   for(int i=0;i<3;i++){int j=i;settings.Children.Add(Labelled(who["talents"][i].Str(),new NumericField(c["talents"][j].Str(),1,10,true,v=>c["talents"][j]=int.Parse(v)),355));}
   Field("初始生命值 %","hp");Field("初始元素能量  −1 为默认","energy");
   var characterParams=Box(c["params"].Str(),double.NaN,v=>c["params"]=v);
   characterParams.ToolTip="多项用英文逗号分隔。particle_delay 为本角色微粒飞行帧数，electro_res_delay 为全队双雷共鸣微粒飞行帧数（均为 0 至 600）。";
   settings.Children.Add(Labelled("角色参数",characterParams,234));
   foreach(var option in StoryArguments.For(id,c["avatar"])){
     if(option.Key=="early_verdict")characterParams.ToolTip+="\nearly_verdict=1 让一段和三段裁灭分别从第 42、105 帧可接普攻。只影响普通攻击。原录像复现请保持关闭。";
     if(option.Key=="quick"){
       characterParams.ToolTip+=WeaponArguments.Identity(id,c["avatar"])=="danica"
         ?"\nquick=1 缩短登场战技和爆发的动作时间。link_travel 为协同攻击飞行帧数（0 至 120，默认 20）。"
         :"\nquick=1 使用三段枪击衔接冲刺或战技的帧表，第一枪在出手时读取增益。";
     }
     void Set(int? value)=>characterParams.Text=WeaponArguments.Set(characterParams.Text,option.Key,value);
     settings.Children.Add(Labelled(option.Label,Wrap(
       Btn("开启",()=>Set(1),tip:option.Key+"=1"),Btn("关闭",()=>Set(0),tip:option.Key+"=0"),
       Btn("默认",()=>Set(null),tip:"移除此参数，采用节点组配置或原角色默认值（"+(option.Default?"开启":"关闭")+"）")),234));
   }
   settings.Children.Add(Labelled("武器参数",weaponParams,234));
   settings.Children.Add(presets);
   settings.Children.Add(Para("模型   "+who["kind"]+"   ·   初始属性与增益可在模拟后的第 0 帧查看。"));
   tab.Items.Add(new TabItem{Header="角色",Content=Scroll(Block(settings,PanelBg,10))});
   var setBoxes=new Border[5];
   void RefreshSets(){
     for(int j=0;j<5;j++){
       int slot=j;
       var choices=db["sets"].Pairs().Where(k=>slot==4||!EarlySets.Crown(k.Key))
         .Select(k=>(k.Key,k.Value.Str()+(EarlySets.Crown(k.Key)?"  ·  1 件":"")));
       if(HasGraph("set"))choices=choices.Prepend(("labblueprintset",BlueprintLabel(id,"set")+"  ·  临时"));
       setBoxes[j].Child=GearPick(c,j,choices.Prepend(("","散件")),()=>Dispatcher.BeginInvoke(new Action(RefreshSets)));
     }
   }
   for(int i=0;i<5;i++){
    int j=i;var pc=c["pieces"][j];var field=Col(T("圣遗物套装",Blue,14,true));
    setBoxes[j]=new Border();field.Children.Add(setBoxes[j]);
    pc["modifiers"]??=new Arr();
    field.Children.Add(ModifierPanel(pc["modifiers"].AsArray(),"单件节点组",setGate:true));
    var val=Number(pc,"value",102,false);
    var main=KeyPick(db["mains"][j].AsArray().Select(k=>(k.Str(),db["stats"][k.Str()].Str())),pc["main"].Str(),k=>{WorkMain(pc,k);val.SetValueText(db["maxMain"][k].Str());},228);
    field.Children.Add(T("主词条",Blue,14,true));field.Children.Add(Wrap(main,val,Btn("满级数值",()=>val.SetValueText(db["maxMain"][pc["main"].Str()].Str()))));
    field.Children.Add(T("副词条   ·   百分比按面板数字填写",Blue,14,true));
    foreach(var a in pc["subs"].AsArray()){
     var choice=KeyPick(db["subKeys"].AsArray().Select(k=>(k.Str(),db["stats"][k.Str()].Str())).Prepend(("","无")),a[0].Str(),k=>a[0]=k,228);
     field.Children.Add(Row(choice,new NumericField(a[1].Str(),0,99999,false,v=>a[1]=double.Parse(v),106)));
    }
    var mode=Check("按强化档位还原数值",pc["literalStats"]?.Yes()!=true,on=>{
     if(on)pc.AsObject().Remove("literalStats");else pc["literalStats"]=true;
    });
    field.Children.Add(Wrap(mode,Btn("查看结算值",async ()=>{
     try{
      var mod=c["equipment"]?[pc["set"].Str()];
      var detail=await Bridge("artifact-stats",null,new Obj{["piece"]=pc.Copy(),["mod"]=mod==null?null:new Obj{["minStar"]=mod["minStar"].I(),["star"]=mod["star"].I()}});
      if(!d.IsVisible)return;
      var view=Dialog(d,db["parts"][j].Str()+" · 结算值",488,340);
      view.Content=Block(Docked(Scroll(Col(T("录入值  →  模拟值",Blue,15,true),Para(detail["summary"].Str(),White))),
        bottom:Wrap(Btn("关闭",view.Close))),PanelBg,14);
      view.ShowDialog();
     }catch(Exception ex){if(d.IsVisible)Warn(ex.Message);}
    })));
    field.Children.Add(Para("强化档位有多种可能时使用估算值。自定义或无法还原的词条按原值累加。"));
    tab.Items.Add(new TabItem{Header=db["parts"][i].Str(),Content=Scroll(Block(field,PanelBg,14))});
   }
   RefreshSets();
   var effects=new TabItem{Header="装备效果"};
   tab.Items.Add(effects);
   tab.SelectionChanged+=(_,e)=>{
     if(e.Source==tab && tab.SelectedItem==effects)effects.Content=SharedGearEffects(c);
   };
   J EditedMember(){
    var updated=c.Copy();
    foreach(var piece in updated["pieces"].AsArray())
      if(piece["modifiers"] is Arr {Count:0})piece.AsObject().Remove("modifiers");
    return updated;
   }
   var header=Wrap(T(Name(id),ColorOf(id),17,true),Btn("从练度库选取",()=>{d.Close();Accounts(slot);},true),Btn("更换角色",()=>{d.Close();Choose(slot);}),Btn("核对开局面板",()=>{
    var draft=plan.Copy();draft["team"][slot]=EditedMember();new PanelCheckDesk(d,draft).View.ShowDialog();
   }));
   async void Apply(){
    var updated=EditedMember();
    var v=plan.Copy();v["team"][slot]=updated.Copy();
    try{await Bridge("check",v);WorkPutMember(plan,slot,updated);Mark();Reload();d.Close();}catch(Exception e){Warn(e.Message);}
   }
   void Remove(){
    if(Team.Count==1){Warn("至少保留一名角色");return;}
    if(MessageBox.Show("同时移除对应的排轴动作？","移除队员",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
    ExecuteWork(plan,"team.remove",McpObj(("slot",slot)));
    Mark();Reload();d.Close();
   }
   var remove=Btn("移出队伍",Remove);remove.Foreground=B("#FFA795");
   var footer=Docked(new Border(),left:remove,right:Row(Btn("取消",d.Close),Btn("应用配置",Apply,true)));
   footer.Background=B(Bar);
   d.Content=Docked(tab,Block(header,Bar,7),Block(footer,Bar,5));d.ShowDialog();
 }
}
