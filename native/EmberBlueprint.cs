namespace Rotation;

// Numeric adaptation authored entirely in the workshop's existing skill IR.
sealed partial class EmberBlueprint:Adaptation {
 const string Fire="火种",Ruin="毁伤",Turns="剩余动作",Form="卡厄斯兰那",World="时墟铁墓",
   Parry="弑魂之炽",Paid="本次消耗",Exit="收尾次数",Power="负世",Extra="满额追加行动",Riposte="额外反击层",Chase="追击启用",
   Counter="反击窗口",Ember="火种回补",Frenzy="反击层数",Draw="满额战技次数";
 static void Vars(SkillCanvas g,params string[] keys){
    foreach(string key in keys){
      var (max,init)=key switch{
        Fire=>(15,1),Ruin=>(7,0),Turns=>(8,0),Frenzy=>(256,0),Paid or Riposte=>(4,0),Power=>(2,1),
        Draw or Exit=>(1000000,0),Ember=>(3,0),_ =>(1,0)};
      var v=g.Resource(key,max,init);v.Exposed=key is Fire or Ruin or Turns or Form or Parry or Frenzy or Exit or Paid;
    }
 }
 static BlueprintNode Toggle(SkillCanvas g,string key,double factor,string title)=>
      g.Choose(Is(g,key),g.Const(factor),g.Const(0),title);
 static BlueprintNode SpendTurn(SkillCanvas g){
    var recover=g.Cmd("skillHealPercent","变身攻击后恢复自身","卡厄斯兰那 · 自愈",.20);
    return Steps(g,recover,g.Add(Turns,-1),If(g,g.Op("not",Is(g,Turns)),"最后一次主动动作",End(g,World)));
 }
 static SkillCanvas Burst(){
    var g=new SkillCanvas("负世 · "+World);Vars(g,Fire,Ruin,Turns,Form,Power,Ember,Exit,Parry,Frenzy,Chase);
    var r=Slot(g,World,g.N("skillRealm",World,n=>{n.Key="realm.main";n.Stack=Fire;n.Num=12;n.Duration=720;}));
    g.Data(Expose(g,"境界持续帧",720),r,"duration");
    Enter(g.Group("enter","变身与上场限制"));
    Finish(g.Group("last","最后一击与退场"));
    Attributes(g.Group("form","面板与形态加成"));
    g.Wire(r,g.Invoke("enter"),"in","begin");
    g.Wire(r,g.Invoke("last"),"in","end");
    g.Chain(g.Entry("基础天赋","init"),g.Invoke("form"));
    return g;
 }
 static void Enter(SkillCanvas g){
    var gate=Slot(g,"变身上场限制",g.N("skillGate","仅白厄可上场",n=>n.Duration=36000));
    Target(g,gate,"others");Slot(g,World,gate,"host");
    var guard=Slot(g,World,g.N("skillControlGuard","抵抗控制"));
    Steps(g,g.Set(Form,1),g.Write(Turns,Expose(g,"主动动作额度",7)),g.Add(Ruin,4),
       g.Cmd("skillResetCD","解除常态战技冷却","skill"),guard,gate);
 }
 static void Finish(SkillCanvas g){
    // close() removes this exact realm before running 'end'. Its callback
    // snapshots the damage while the transformation is still applied.
    var penalty=Scale(g,g.Get(Turns),.125,"每个未用动作扣除 12.5%");
    var ratio=g.Op("multiply",Rank(g,"最后一击倍率",9.6),g.Op("max",g.Const(0),g.Op("subtract",g.Const(1),penalty)));
    var last=Shot(g,"时墟铁墓 · 最后一击","pyro","burst",ratio,split:true,radius:120);
    Steps(g,last,g.Set(Parry,0),g.Set(Frenzy,0),g.Set(Form,0),g.Set(Turns,0),g.Add(Power,1),
      g.Change(Fire,g.Get(Ember)),g.Add(Exit,1));
 }
 static void Attributes(SkillCanvas g){
    var atk=g.Op("add",Toggle(g,Form,.8,"变身攻击力"),Scale(g,g.Get(Power),.5,"负世 · 最多两层"));
    g.Chain(Stat(g,"负世与变身","atk%",atk),Stat(g,"变身生命上限","hp%",Toggle(g,Form,2.7,"变身生命加成")));
 }
 static SkillCanvas Basic(string tag,int index,double ratio,int frame){
    var label=tag switch{"normal"=>"普通攻击 · 第"+index+"段","charge"=>"重击","plunge" when index==1=>"低空下落攻击",_=>"高空下落攻击"};
    var root=new SkillCanvas(label);Vars(root,Form,Turns,Ruin);
    var g=root.Cue("hit",label,frame);
    var plain=Shot(g,label,"physical",tag,Rank(g,label+"倍率",ratio),radius:4);
    var power=Spread(g,"强化"+label,tag,2.5,.75);
    var flame=Seq(g,power,g.Add(Ruin,2));
    If(g,Is(g,Form),"变身中",Seq(g,flame,SpendTurn(g),"攻击后处理"),plain);
    return root;
 }
 static BlueprintNode Spread(SkillCanvas g,string label,string tag,double main,double near){
    var primary=g.N("filterSet","最近的主目标",n=>{n.Text="player";n.Element="any";n.Status="distance";n.Num=1;});
    Target(g,primary,"enemies","input");
    var saved=g.N("snapshotSet","冻结主目标");g.Wire(primary,saved,"input","objects");
    var others=g.N("combineSet","排除主目标",n=>n.Text="except");
    Target(g,others,"enemies","left");g.Wire(saved,others,"right","objects");
    var first=Shot(g,label+" · 主目标","pyro",tag,Rank(g,"主目标倍率",main),targets:saved,radius:8,icd:tag=="plunge"?"none":tag);
    var around=Shot(g,label+" · 邻近目标","pyro",tag,Rank(g,"附近目标倍率",near),targets:others,radius:5,icd:tag=="plunge"?"none":tag);
    return Steps(g,saved,first,around);
 }
 static SkillCanvas Skill(){
    var g=new SkillCanvas("承天 · 烬火与毁伤");
    Vars(g,Fire,Ruin,Turns,Form,Parry,Paid,Frenzy,Riposte,Extra,Chase,Draw);
    var standard=g.Group("standard","常态 · 火种积累");
    var strike=Spread(standard,"承天","skill",3,1.2);
    standard.Chain(standard.Cmd("skillUseCD","常态战技冷却","skill",360),standard.Add(Fire,2),
      standard.Timer(22,"战技命中",strike,"character"));
    Hold(g.Group("hold","长按 · 毁伤弹射"));
    ParryWindow(g.Group("parry","点按 · 反击窗口"));
    var hold=g.Op("gt",Param(g,"hold","长按战技","0 点按，开启 90 帧反击窗口。1 长按，消耗最多 4 点毁伤。无毁伤时改为点按。"),g.Const(0));
    var heavy=g.Op("and",hold,Is(g,Ruin),"可消耗毁伤");
    var enhanced=If(g,heavy,"选择强化战技",g.Invoke("hold"),g.Invoke("parry"));
    g.Chain(g.Entry("元素战技起手","begin"),If(g,Is(g,Form),"卡厄斯兰那",enhanced,g.Invoke("standard")));
    // Hold and ordinary attacks can be followed up earlier. A counter gets its
    // full 90-frame window before the next rotation command is admitted.
    var motion=g.Motion(40,new(){["attack"]=48,["skill"]=48,["burst"]=48,["charge"]=48,["swap"]=48,["dash"]=48,["jump"]=48});
    var wait=g.Op("and",Is(g,Form),g.Op("not",heavy),"等待反击");
    var delay=g.Choose(wait,g.Const(91),g.Const(48),"下一动作帧");
    foreach(var key in motion.Timing.Cancel.Keys)g.Data(delay,motion,"after_"+key);
    return g;
 }
 static void Hold(SkillCanvas g){
    var spend=g.Op("min",g.Get(Ruin),g.Const(4),"最多 4 点");
    var count=g.Op("multiply",g.Get(Paid),Expose(g,"每点弹射段数",4),"弹射次数");
    var one=Shot(g,"毁伤 · 弹射","pyro","skill",Rank(g,"单段倍率",.45),pick:"random",icd:"skill");
    var n=Repeat(g,count,one,"按消耗点数弹射");
    var split=Shot(g,"毁伤 · 分摊","pyro","skill",Rank(g,"分摊总倍率",4.5),split:true,icd:"skill");
    var after=If(g,Is(g,Chase),"启用六命追加攻击",Shot(g,"毁伤 · 追击","pyro","skill",Rank(g,"追击倍率",4.212),pick:"highestHP",icd:"skill"));
    var full=Steps(g,split,g.Add(Draw,1),g.Change(Turns,g.Get(Extra)),after);
    var hit=If(g,g.Op("gt",g.Get(Paid),g.Const(3)),"消耗了 4 点",full);
    g.Chain(g.Write(Paid,spend),g.Change(Ruin,Scale(g,g.Get(Paid),-1)),n,Seq(g,hit,SpendTurn(g),"追加后结算"));
 }
 static void ParryWindow(SkillCanvas g){
    var timer=Slot(g,Counter,g.N("skillCycle","90 帧后收束",n=>{n.Delay=90;n.Num=90;n.Max=1;}));
    Slot(g,World,timer,"host");
    g.Data(Expose(g,"反击窗口帧数",90),timer,"first");
    g.Chain(g.Set(Parry,1),g.Write(Frenzy,g.Op("add",g.Get(Riposte),g.Const(1),"获得首层")),g.Change(Ruin,Count(g,"enemies")),timer);
    var amp=g.Op("add",g.Const(1),Scale(g,g.Get(Frenzy),.2,"每层提高两成"),"反击增幅");
    BlueprintNode Ratio(double k)=>g.Op("multiply",Rank(g,"反击倍率",k),amp);
    var aoe=Shot(g,"弑魂之炽 · 反击","pyro","skill",Ratio(.4),icd:"skill");
    var one=Shot(g,"弑魂之炽 · 弹射","pyro","skill",Ratio(.3),pick:"random",icd:"skill");
    var done=Steps(g,g.Test(Is(g,Parry),"窗口仍有效"),g.Set(Parry,0),aoe,Repeat(g,g.Const(4),one,"追加四段弹射"),g.Set(Frenzy,0),SpendTurn(g));
    g.Wire(timer,done,"in","pulse");
 }
}
