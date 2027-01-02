namespace Rotation;

partial class MainWin {
 J SingleActorPlan(J member)=>SingleActorPlan(member,db["presets"][3]);
 static J SingleActorPlan(J member,J template){
  var p=template.Copy();
  var a=member["avatar"];
  var skillCount=a["charges"].I(1)>=2?2:1;
  var title=a["name"].Str();
  p["title"]="单人试排 · "+title[..Math.Min(50,title.Length)];
  p["team"]=new Arr(member.Copy());
  p["duration"]=12;p["iterations"]=1;p["hitlag"]=false;p["custom"]=false;p["cycles"]=1;p["script"]="";
  J Step(string key,int count=1)=>new Obj{["who"]=0,["key"]=key,["times"]=count,["params"]="",["zone"]=1};
  var preview=a["base"].Str()==""?new Arr(Step("skill",skillCount),Step("charge",2),Step("attack",a["normals"].I()),Step("burst"))
    :new Arr(Step("attack"),Step("skill"),Step("burst"));
  foreach(var step in preview.Where(s=>ActorLibrary.MissingAction(a,s["key"].Str())).ToArray())preview.Remove(step);
  if(preview.Count==0)preview.Add(Step("wait",60));
  p["steps"]=preview;
  return p;
 }
 void ActorWorkshop()=>OpenEditorWorkspace("角色工坊");

 void EditActor(Window workshop,J pkg,Action refresh,string attachedSlot=null)=>ActorWindow(workshop,pkg,refresh,attachedSlot).ShowDialog();
 internal Window ActorWindow(Window workshop,J pkg,Action refresh,string attachedSlot=null,EvidenceNote focus=null){
  var originalDraft=pkg.Copy();
  ActorLayout.Traits(pkg);
  var history=new ActorHistory(pkg);
  var a=pkg["actor"];bool clone=a["base"].Str()!="";
  var d=Dialog(workshop,"角色定义   /   "+a["name"],960,760);
  var status=Para("",Gold);
  var tabs=new TabControl();
  void Tab(string caption,UIElement el)=>tabs.Items.Add(new TabItem{Header=caption,Content=Scroll(Block(el,PanelBg,14))});
  NumericField Num(J node,string key,double lo,double hi,bool whole=false,double width=128,Action after=null)
   =>new(node[key].Str(),lo,hi,whole,v=>{if(whole)node[key]=int.Parse(v);else node[key]=double.Parse(v,CultureInfo.InvariantCulture);after?.Invoke();},width);
  var profile=Col(T("基本信息",Blue,15,true),Labelled("角色名称",Box(a["name"].Str(),320,v=>a["name"]=v)),Labelled("独立编号",T(a["id"].Str(),Dim,12)));
  Tab("角色",profile);
  var actions=Col();
  var skills=Col();
  var passive=Col();
  var countBar=Wrap();
  void Step(bool back){
   history.Step(back);PaintMoves();status.Text=back?"已撤销结构调整":"已重做结构调整";
  }
  var elements=db["elements"].Pairs().Select(p=>(p.Key,p.Value.Str())).ToArray();
  Button undo=null,redo=null;
  undo=Btn("撤销结构",()=>Step(true));
  redo=Btn("重做结构",()=>Step(false));
  void Apply(Action update){
   try{history.Apply(update);status.Text="调整已保留在本次编辑中。保存草稿或注册后写入角色库。";}
   catch(Exception ex){status.Text=ex.Message;}
   PaintMoves();
  }
  async void Migrate(){
   d.IsEnabled=false;
   try{
     var preview=await ModifierMigration.PreviewActor(pkg);
     if(preview.Graphs.Count==0){status.Text="动作、天赋与命之座源图中没有待迁移的旧修正。";return;}
     d.IsEnabled=true;
     ModifierMigration.Review(d,preview.Display,"应用到角色草稿",ModifierMigration.ActorPlan.Hint,
       ()=>{
         preview.Apply(pkg,history);PaintMoves();
         status.Text="已迁移 "+preview.Count+" 处修正。保存或注册后生效。";
       }).ShowDialog();
   }catch(Exception ex){status.Text=ex.Message;}
   finally{d.IsEnabled=true;}
  }
  profile.Children.Add(Wrap(Btn("预览修正迁移…",Migrate,false,"检查所有动作、天赋与命之座中的旧修正。")));
  void Resize(int next){
    int previous=a["normals"].I();
    if(previous==next)return;
    if(previous>next&&!ConfirmSlots(d,pkg,Enumerable.Range(next+1,previous-next).Select(x=>"attack"+x)))return;
    Apply(()=>ActorLayout.Resize(pkg,next));
  }
  void DrawCount(){
   countBar.Children.Clear();
   foreach(int i in Enumerable.Range(1,6))countBar.Children.Add(ActorCommand(i+" 段","普攻段数-"+i,()=>Resize(i),true,i==a["normals"].I()));
  }
  if(clone){
   profile.Children.Add(Para("原型 · "+Name(a["base"].Str())+"    基础属性与动作沿用内置实现。可以额外挂载天赋及命座节点组，或在排轴中临时替换重击。副本与原件拥有独立编号。"));
  }else{
   profile.Children.Add(Labelled("星级",Pick(["4★","5★"],a["stars"].I()-4,i=>a["stars"]=4+i,128)));
   profile.Children.Add(Labelled("元素",KeyPick(elements.Where(x=>x.Key!="physical"),a["el"].Str(),k=>{
    var old=a["el"].Str();a["el"]=k;
    foreach(var (_,m) in a["moves"].Pairs())if(m["element"].Str()==old)m["element"]=k;
    PaintMoves();
   },128)));
   profile.Children.Add(Labelled("武器类型",KeyPick(db["types"].Pairs().Select(kv=>(kv.Key,kv.Value.Str())),a["type"].Str(),k=>a["type"]=k,160)));
   var identities=db["people"].AsArray().Where(p=>!p["id"].Str().StartsWith("labactor"))
     .OrderBy(p=>p["name"].Str()).Select(p=>(p["id"].Str(),p["name"].Str())).Prepend(("self","仅自身"));
   profile.Children.Add(Labelled("效果判定身份",KeyPick(identities,WeaponArguments.Identity("self",a),k=>a["effectIdentity"]=k,188)));
   profile.Children.Add(Para("供专属装备与角色判定节点使用。选择「仅自身」可取消原角色身份。技能和队伍编号保持独立。"));
   profile.Children.Add(T("战斗参数",Blue,15,true));
   profile.Children.Add(Labelled("韧性类型",KeyPick(new (string,string)[]{("","按武器类型"),("melee","近战 · 100 点"),("ranged","远程 · 50 点")},
     a["poiseClass"].Str(),k=>{if(k=="")a.AsObject().Remove("poiseClass");else a["poiseClass"]=k;},188)));
   profile.Children.Add(Para("近战每秒恢复 5 点，破韧后 120 帧恢复。远程每秒恢复 3 点，破韧后 180 帧恢复。默认弓、法器按远程处理。"));
   profile.Children.Add(Labelled("普通攻击段数",countBar));
   profile.Children.Add(Labelled("战技可用次数",Num(a,"charges",1,9,true)));
   profile.Children.Add(Labelled("爆发能量上限",Num(a,"energy",0,200,true)));
   profile.Children.Add(Labelled("微粒飞行帧数",new NumericField(a["particleDelay"]?.Str()??"100",0,36000,true,v=>a["particleDelay"]=int.Parse(v),128)));
   profile.Children.Add(Para("角色技能与装备默认共用该延迟。产球节点单独指定正帧数时，优先使用节点设置。"));
   profile.Children.Add(Labelled("重击体力消耗",Num(a,"stamina",0,240)));
   profile.Children.Add(Para("能量上限 0 表示不使用常规能量，额外资源及其消耗需自行搭建。修改元素时，同元素的基础动作一起更新，技能蓝图内的元素保持原样。"));
   TextBlock Column(string text,double width){var label=T(text,Dim);label.Width=width;return label;}
   var growth=Col(T("等级成长与突破",Blue,15,true),Labelled("突破属性",KeyPick(AtomicGrowth.Ascensions.Select(k=>(k,BlueprintPane.StatName(k))),a["asc"].Str(),k=>a["asc"]=k,190)));
   int[] levels=[1,20,40,50,60,70,80,90,95,100];
   var values=Col();
   J previousPromotion=null;
   void DrawGrowth(){
    values.Children.Clear();
    if(a["growth"].Str() is "four" or "five"){
     values.Children.Add(Para("标准成长倍率 × 1 级基础属性，加上当前突破阶段对应的累计数值。切换曲线会保留表内数值，星级单独设置。"));
     values.Children.Add(Row(Column("等级上限",86),Column("生命值",144),Column("攻击力",144),Column("防御力",144),Column("突破属性",132)));
     for(int i=0;i<=7;i++){
       var r=i==0?a["curve"][0]:a["promotion"][i-1];
       var line=Row(Column(i==0?"基础 Lv.1":"突破 "+levels[i],86));
       for(int j=0;j<3;j++){
         var col=j;line.Children.Add(new NumericField(r[j].Str(),i==0?.001:0,1e7,false,v=>r[col]=double.Parse(v,CultureInfo.InvariantCulture),144));
       }
       var q=a["curve"][i];
       if(i>0)line.Children.Add(new NumericField(q[3].Str(),0,1e5,false,v=>q[3]=double.Parse(v,CultureInfo.InvariantCulture),132));
       values.Children.Add(line);
     }
   }
   else {
    values.Children.Add(Para("相邻等级之间线性插值。突破属性按等级上限读取累计值，95 和 100 级沿用 90 级加成。"));
    values.Children.Add(Row(Column("等级",60),Column("基础生命值",140),Column("基础攻击力",140),Column("基础防御力",140),Column("突破累计加成",140)));
    for(int i=0;i<levels.Length;i++){
    var r=a["curve"][i];var label=T("Lv."+levels[i],White);label.Width=60;
    var row=Row(label);
    for(int j=0;j<4;j++){
     int col=j;
     if(j==3&&i is 0 or 8 or 9)row.Children.Add(T("—",Dim));
     else row.Children.Add(new NumericField(r[j].Str(),j==3?0:.001,1e7,false,v=>r[col]=double.Parse(v,CultureInfo.InvariantCulture),144));
    }
    values.Children.Add(row);
   }
   }
   }
   var curveMode=KeyPick(new (string,string)[]{("linear","自定义等级插值"),("four","四星标准成长"),("five","五星标准成长")},
     a["growth"].Str() is "four" or "five"?a["growth"].Str():"linear",mode=>{
       if(mode=="linear"){
         previousPromotion=a["promotion"]?.Copy();
         a.AsObject().Remove("promotion");a.AsObject().Remove("growth");
       }else{
         a["growth"]=mode;
         a["promotion"]??=previousPromotion?.Copy()??new Arr(Enumerable.Range(0,7).Select(_=>(J)new Arr(0,0,0)).ToArray());
       }
       DrawGrowth();
     },190);
   curveMode.Tag="标准成长选择";
   growth.Children.Add(Labelled("成长方式",curveMode));
   growth.Children.Add(Labelled("基础元素精通",new NumericField(a["baseEM"]?.Str()??"0",0,1e5,false,
     v=>a["baseEM"]=double.Parse(v,CultureInfo.InvariantCulture),144)));
   growth.Children.Add(values);DrawGrowth();
   Tab("成长与突破",growth);Tab("动作参数",actions);Tab("技能蓝图",skills);
  }
  Tab("天赋与命之座",passive);
  string Label(string slot)=>ActorLayout.Label(pkg,slot);
  void PaintBindings(StackPanel host,IEnumerable<string> slots,bool isPassive){
   host.Children.Clear();
   host.Children.Add(Para(isPassive?"挂载行为蓝图，按突破或命座层数启用。动作专用入口需要绑定到对应动作。":"可直接挂载行为蓝图。图内命中代替基础伤害，时间轴从施放起点计时。装备图也能复用，须包含可用的战斗事件或动作入口。"));
   host.Children.Add(Para("点击「新建蓝图」可直接编辑节点和连线。也可挂载外部蓝图，保存时把源图一起打包。"));
   if(isPassive)host.Children.Add(PassiveNew(pkg,Apply));
   foreach(var slot in slots){
    var raw=pkg["sources"][slot];
    void Link(BlueprintDoc graph){
     try{history.Apply(()=>ActorLibrary.Attach(pkg,slot,graph));status.Text="已挂载 "+graph.Name;}
     finally{PaintMoves();}
    }
    void FromFile(){
     try{
      var open=new Microsoft.Win32.OpenFileDialog{Filter="蓝图|*.json",InitialDirectory=BlueprintFolder};
      if(open.ShowDialog(d)==true)Link(Blueprint.Parse(File.ReadAllText(open.FileName)));
     }catch(Exception e){status.Text=e.Message;}
    }
    void Extract(){
     try{
      var save=new Microsoft.Win32.SaveFileDialog{Filter="蓝图|*.json",FileName=slot+".json"};
      if(save.ShowDialog(d)==true)Atomic(save.FileName,raw.ToJsonString(Pretty));
     }catch(Exception e){status.Text=e.Message;}
    }
    bool composite=isPassive&&raw?["kind"].Str()=="modifier"&&raw["gear"]?["modifiers"] is Arr {Count:>0};
    void Members(){
      try{
        var graph=raw==null?new BlueprintDoc{Id=Blueprint.NewObjectId(),Kind="modifier",Name=Label(slot)}:Blueprint.Parse(raw.ToJsonString());
        GearWindow(graph,"modifier",owner:d,local:Link).ShowDialog();
      }catch(Exception ex){status.Text=ex.Message;}
    }
    var row=Wrap(Btn(raw==null?"新建蓝图":composite?"编辑组合":"编辑蓝图",()=>{
     if(composite){Members();return;}
     try{EditActorGraph(d,slot,Label(slot),raw,isPassive?null:a["moves"][slot]??ActorLibrary.OptionalMove(slot,a["el"].Str()),Link);}catch(Exception e){status.Text=e.Message;}
    },true));
    if(blueprints!=null)row.Children.Add(Btn("挂当前图",()=>{try{Link(blueprints.Doc);}catch(Exception e){status.Text=e.Message;}},false,blueprints.Doc.Name));
    row.Children.Add(Btn("从文件选择",FromFile));
    if(isPassive){
     Button fromLibrary=null;
     fromLibrary=Btn("挂载库中组",()=>{
      var menu=new ContextMenu{PlacementTarget=fromLibrary,Placement=PlacementMode.Bottom};
      foreach(var p in GearMods.Items.Where(x=>x.Enabled&&x.Graph.Kind=="modifier").OrderBy(x=>x.Graph.Name)){
       var option=new MenuItem{Header=p.Graph.Name+" · v"+p.Gear.Revision+" · "+p.Gear.Id[^6..]};
       option.Click+=(_,_)=>{try{Link(p.Graph);}catch(Exception ex){status.Text=ex.Message;}};
       menu.Items.Add(option);
      }
      if(!menu.HasItems)menu.Items.Add(new MenuItem{Header="请先在管理器发布节点组",IsEnabled=false});
      fromLibrary.ContextMenu=menu;menu.IsOpen=true;
     },false,"复制一个可编辑的节点组快照，独立调整本次挂载的参数。");
     fromLibrary.Tag="库中组-"+slot;row.Children.Add(fromLibrary);
    }
    if(isPassive&&!composite&&(raw==null||raw["kind"].Str()=="modifier"))row.Children.Add(Btn(raw==null?"组合节点组":"管理子组",Members));
    if(isPassive&&!clone&&raw==null)row.Children.Add(Btn("新建技能图",()=>{
      try{
        var src=new SkillCanvas(Label(slot));
        src.Node("skillEntry","初始化",0,0,x=>x.Event="init");
        EditActorGraph(d,slot,Label(slot),J.Parse(Blueprint.Serialize(src.Doc)),null,Link);
      }catch(Exception e){status.Text=e.Message;}
    }));
    if(raw!=null){row.Children.Add(Btn("导出源图",Extract));row.Children.Add(Btn("移除挂载",()=>{
      if(ConfirmSlots(d,pkg,[slot]))Apply(()=>{
        if(ActorLayout.UsedBy(pkg,slot).Count>0)throw new InvalidDataException("请先解除对此源图的读写引用。");
        ActorLibrary.Bind(pkg,slot,null);
      });
    }));}
    var badge=T(raw?["name"].Str()??(isPassive?"未挂载":slot=="aim"?"未启用":slot=="jump"?"使用通用跳跃":slot=="walk"?"使用通用行走":slot=="dash"?"使用通用冲刺":"使用基础动作"),raw==null?Dim:Blue);
    var body=Col();
    if(isPassive)body.Children.Add(PassiveEditor(pkg,slot,d,Apply));
    body.Children.Add(Wrap(T(isPassive?"节点组":Label(slot),White,13,true),badge,row));
    if(raw!=null)PassiveValues(body,raw,slot);
    var strip=Block(body,Back,7);
    strip.Margin=M(0,3);host.Children.Add(strip);
   }
  }
  void PaintMoves(){
   undo.IsEnabled=history.CanUndo;redo.IsEnabled=history.CanRedo;
   int Order(string key)=>key switch{"a1"=>0,"a4"=>1,"innate"=>2,_=>key.StartsWith('c')?10+key[1]-'0':3};
   PaintBindings(passive,ActorLayout.PassiveKeys(pkg).OrderBy(Order).ToArray(),true);
   if(clone)return;
   var slots=ActorLibrary.Slots.Where(s=>!s.StartsWith("attack")||s[^1]-'0'<=a["normals"].I()).ToArray();
   PaintBindings(skills,slots.Concat(ActorLibrary.OptionalSlots),false);
   DrawCount();
   actions.Children.Clear();
   int count=a["normals"].I();
   actions.Children.Add(Wrap(T("普通攻击  ·  "+count+" 段",Blue,15,true),
      ActorCommand("添加一段","增加",()=>Resize(count+1),count<6,true),
      T("在「角色」页可快速选择 1 至 6 段。动作与挂载源图会一起移动。",Dim,12)));
   actions.Children.Add(Para("基础动作按攻击力结算。倍率 = 1 级倍率 + 每级增量 ×（天赋等级 − 1）。挂载技能图后由图内定义命中和倍率。「命中帧」变为开始入口的延迟。动作衔接节点可设置排队帧和可接动作。每次施放只回复一次设定的能量。"));
   actions.Children.Add(Para("在「技能蓝图」挂载冲刺图可替换通用冲刺，挂载瞄准射击图可解锁 R。解除挂载后恢复默认。"));
   foreach(string slot in slots.Concat(ActorLibrary.OptionalSlots.Where(s=>a["moves"][s]!=null))){
    var m=a["moves"][slot];
    var header=Wrap(T(Label(slot),Blue,14,true),Box(m["name"].Str(),170,v=>m["name"]=v),T("总帧",Dim),Num(m,"frames",2,3600,true,86),T("命中帧",Dim),Num(m,"hit",0,3599,true,86));
    if(slot is "skill" or "burst"){header.Children.Add(T("冷却帧",Dim));header.Children.Add(Num(m,"cd",0,36000,true,88));}
    header.Children.Add(T("回能",Dim));header.Children.Add(Num(m,"recovery",0,200,false,84));
    var fields=Wrap(KeyPick(elements,m["element"].Str(),v=>m["element"]=v,82),T("1 级倍率 %",Dim),Num(m,"ratio",0,1e6,false,106),
      T("每级增量 %",Dim),Num(m,"growth",0,1e6,false,95),T("元素量 U",Dim),Num(m,"units",0,4,false,82));
    var raw=pkg["sources"][slot];
    var body=Col(header,raw==null?fields:T("技能图 · "+raw["name"],Gold));
    if(raw==null&&m["pending"].Yes())body.Children.Add(Para("待搭建的动作不参与试排。挂载技能图，或填写倍率、每级增量、元素量、回能中的任一项后即可使用。",Dim));
    if(slot.StartsWith("attack"))body.Children.Add(NormalActions(pkg,d,slot[^1]-'0',Apply));
    var box=Block(body,Back,6);
    box.Margin=M(0,4);actions.Children.Add(box);
   }
  }
  PaintMoves();
  if(attachedSlot!=null){
   tabs.SelectedIndex=ActorLayout.IsTrait(pkg,attachedSlot)?tabs.Items.Count-1:tabs.Items.Count-2;
   status.Text="预览挂载 · "+Label(attachedSlot)+" · "+pkg["sources"][attachedSlot]["name"].Str()+"。保存并注册后生效。";
  }
  if(focus!=null&&attachedSlot!=null){
   bool opened=false;
   d.ContentRendered+=(_,_)=>{
    if(opened)return;opened=true;
    try{
     var raw=pkg["sources"][attachedSlot]??throw new InvalidDataException("草稿中没有这个挂载位。");
     EditActorGraph(d,attachedSlot,Label(attachedSlot),raw,a["moves"]?[attachedSlot],graph=>{
      history.Apply(()=>ActorLibrary.Attach(pkg,attachedSlot,graph));PaintMoves();status.Text="已更新源图，保存草稿或注册后写入。";
     },focus);
    }catch(Exception err){status.Text=err.Message;}
   };
  }
  async void SaveActor(bool copy){
   d.IsEnabled=false;
   try{
    a["name"]=a["name"].Str().Trim();
    await actors.Save(copy?ActorLibrary.Duplicate(pkg):pkg);refresh();d.Close();
    if(copy){RefreshMods();return;}
    try{actors.CloseDraft(originalDraft);RefreshMods();}catch(Exception ex){Warn("角色已注册，草稿仍保留。"+ex.Message);}
   }catch(Exception e){status.Text=e.Message;d.IsEnabled=true;}
  }
  void Draft(){
   try{actors.SaveDraft(pkg);originalDraft=pkg.Copy();RefreshMods();status.Text="已保存草稿。关闭后在模组管理器继续编辑，现有注册和队伍未改变。";}
   catch(Exception ex){status.Text=ex.Message;}
  }
  d.Content=Block(Docked(tabs,bottom:Col(status,Docked(Wrap(undo,redo),right:Wrap(Btn("取消",d.Close),Btn("保存草稿",Draft),Btn("另存为副本",()=>SaveActor(true)),Btn("保存并注册",()=>SaveActor(false),true))))),Back,9);
  return d;
 }
}
