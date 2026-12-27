namespace Rotation;

// These helpers create regular version-two sockets. No attack bypasses the
// editor's source validation or resolves through a weapon-specific handler.
sealed partial class AtomicEffects {
  BlueprintNode StrikePart(string kind,string title,Action<BlueprintNode> init=null)=>
    g.N(kind,title,n=>{StrikeNodes.Init(n,true);init?.Invoke(n);});
  BlueprintNode FollowUp(string label,string tag,BlueprintNode scale,BlueprintNode flat,string center,
      double width,double length=0,int delay=1,bool skipStats=false,double ignoreDefense=0,bool inherit=false,string strike=null,bool weak=false,BlueprintNode flightDelay=null,BlueprintNode stored=null,BlueprintNode arkhe=null){
    var area=g.N("skillRange",length>0?"矩形判定":"圆形判定",n=>{
      n.Text=length>0?"box":"circle";n.BoxW=width;n.BoxL=length>0?length:1;
    });
    var probe=StrikePart("skillProbe","判定范围内的敌人");
    g.Wire(area,probe,"area","area");
    var anchor=StrikePart("skillCenter",center=="victim"?"仅命中事件目标":center=="target"?"触发本击的目标位置":center=="current"?"所选对象的位置":"当前角色位置",n=>n.Text=center);
    g.Wire(anchor,probe,"center","setting");
    var damage=StrikePart("skillDamage",label,n=>{
      n.Text=label;n.Element="physical";n.HitTag=tag;n.StrikeKind=strike;n.HitWeakPoint=weak;n.Value=0;n.IgnoreDefense=ignoreDefense;
    });
    if(arkhe!=null)g.Data(arkhe,damage,"arkhe");
    if(scale!=null)g.Data(scale,damage);
    if(flat!=null)g.Data(flat,damage,"flat");
    var launch=StrikePart("skillLaunch","发射 · "+label,n=>n.StrikePorts=["snapshot","flight"]);
    g.Wire(probe,launch,"probe","probe");g.Wire(damage,launch,"damage","damage");
    var snap=StrikePart("skillSnapshot",skipStats?"不读取角色面板":inherit?"沿用上一击面板":"发射时快照",n=>{n.SkipStats=skipStats;n.InheritStats=inherit;});
    if(stored!=null){
      snap.Name="使用已保存面板";g.Wire(stored,snap,"stored","stored");
    }
    var flight=StrikePart("skillFlight","命中延迟",n=>n.Delay=delay);
    if(flightDelay!=null)g.Data(flightDelay,flight,"delay");
    g.Wire(snap,launch,"snapshot","setting");g.Wire(flight,launch,"flight","setting");
    return launch;
  }
  internal void Perception(){
    const string marker="eye-of-perception-bounce",cd="orb";
    var eligible=All(Tag("normal","charge"),Op("eq",g.Query("hasStatus",cd,"冷却状态"),g.Const(0),"已就绪"));
    var start=g.Cmd("skillStatus","法球触发冷却",cd,configure:n=>{n.Duration=720;n.Hitlag=true;});
    g.Data(Flat(720,-60,"冷却帧"),start,"duration");
    g.Wire(Chance(Own("damage",false,eligible),Percent(50,"触发概率")),start);
    var scale=Flat(2.4,.3,"法球攻击力倍率");
    var enemies=g.N("objects","存活敌人",n=>n.Text="enemies");
    var current=g.N("objects","当前遍历对象",n=>n.Text="current");
    var range=g.N("skillRange","选敌范围",n=>{n.Text="circle";n.BoxW=8;});
    var maximum=Number(4,"最多弹射次数（0 至 4）");
    BlueprintNode last=null;
    for(int i=0;i<=4;i++){
      var title=i==0?"首次发射":"第 "+i+" 次弹射";
      var query=g.N("filterSet",title+" · 最近且未标记",n=>{
        n.Num=1;n.Status="distance";n.Element="any";n.Text=i==0?"player":"current";n.WithoutStatus=marker;
      });
      g.Wire(enemies,query,"input","objects");g.Wire(range,query,"area","area");
      var each=g.N("forObjects",title+" · 选中敌人");
      g.Wire(query,each,"objects","objects");
      if(i==0)g.Wire(start,each);
      else{
        var hit=StrikePart("skillHitRead","读取上一击");
        g.Wire(last,hit,"ref","hit");
        var first=g.N("eq","仅首个命中目标");
        g.Wire(hit,first,"a","ordinal");g.Data(g.Const(1),first,"b");
        var allowed=Op("ge",maximum,g.Const(i),"弹射次数足够");
        var branch=g.N("equipBranch","本次只派生一枚法球");
        g.Wire(last,branch,"in","contact");g.Data(All(first,allowed),branch,"test");
        g.Wire(branch,each);
      }
      var mark=g.Cmd("skillMarkEnemy","避免短时间重复选中",marker,configure:n=>{n.Duration=36;n.Hitlag=true;});
      g.Wire(current,mark,"objects","objects");g.Wire(each,mark,"in","each");
      last=FollowUp("昭心法球","weapon",scale,null,"current",.6,delay:10,inherit:i>0);
      g.Wire(mark,last);
    }
  }
  internal void Foam(){
    const string source="海染泡沫归属",total="累积治疗量",cooldown="下次可产生帧";
    g.Resource(source,4,0,true);
    g.Resource(total,100000000,0,false).Real=true;
    g.Resource(cooldown,100000000,0,false);
    var owner=g.Get(source);
    var self=Actor("id");
    var idle=Op("eq",owner,g.Const(0),"队内没有泡沫");
    var mine=Op("eq",owner,self,"当前泡沫来自持有者");
    var trigger=Own("heal",false,Op("or",idle,mine,"允许累积治疗"));
    var amount=g.Get(total);
    var sum=Op("add",amount,Event("field.beforeDebt"),"含溢出治疗");
    var store=g.Write(total,Op("min",sum,Number(30000,"累积上限"),"限制治疗总量"));
    g.Wire(trigger,store);
    var frame=Event("frame");
    var ready=Test(store,Op("gt",frame,g.Get(cooldown),"已超过冷却截止帧"),"生成泡沫");
    var start=g.Write(source,self);
    var expiry=g.Write(cooldown,Op("add",frame,Number(210,"触发间隔帧"),"冷却截止帧"));
    var damage=Op("multiply",amount,Percent(90,"治疗量转化比例"),"泡沫基础伤害");
    var pop=FollowUp("海染泡沫","nonStat",null,damage,"owner",6,skipStats:true,ignoreDefense:1);
    g.Chain(ready,start,expiry,g.Timer(180,"泡沫持续时间",pop));
    g.Chain(pop,g.Set(source,0),g.Set(total,0));
    var end=g.N("event","卸下四件套",n=>n.Event="unequip");
    g.Wire(Test(end,mine,"只移除自己的泡沫"),g.Set(source,0));
    g.Observe("海染泡沫 · 累积治疗量",amount);
    g.Observe("海染泡沫 · 归属槽位",owner);
  }
  internal void Pride(){
    const string count="真空刃已触发",active="blade";
    g.Resource(count,64,0,false);
    var ready=g.Cmd("skillStatus","真空刃可用",active,configure:n=>{n.Duration=1200;n.Hitlag=true;});
    g.Chain(Own("burst"),ready,g.Set(count,0));
    var current=g.Get(count);
    g.Observe("真空刃已触发次数",current);
    var left=Op("lt",current,Number(8,"真空刃上限"),"尚有次数");
    var live=Op("gt",g.Query("hasStatus",active,"真空刃持续中"),g.Const(0),"持续时间内");
    var trigger=Own("damage",false,All(Tag("normal","charge"),All(live,left)));
    var slash=FollowUp("真空刃","weapon",Flat(.8,.2,"真空刃攻击力倍率"),null,"target",.1,.1);
    g.Chain(trigger,g.Add(count,1),slash);
  }
}
static partial class AtomicCatalog {
  static void DerivedAttacks(Action<Recipe> add){
    add(new("weapon","eyeofperception","普通攻击和重击命中有概率发射法球，逐次弹射、标记目标并继承快照",false,[
      new("昭心法球",0,a=>a.Perception(),false)
    ]));
    add(new("weapon","skywardpride","常驻伤害加成，元素爆发后普通攻击与重击命中触发真空刃",false,[
      new("常驻伤害加成",0,a=>a.Define(ModSignature.Panel,"dmg%",a.Refined(8,2,"伤害加成"))),
      new("真空刃",0,a=>a.Pride(),false)
    ]));
  }
}
