namespace Rotation;

sealed partial class AtomicEffects {
  internal BlueprintNode StateMenu(string state)=>g.N("menuValue","动作状态",n=>{
    MenuCatalog.Configure(n,MenuCatalog.Motion,state);
    var m=MenuCatalog.Find(MenuCatalog.Motion);n.Name=m.Labels[Array.IndexOf(m.Keys,state)];
  });
  internal BlueprintNode StateIs(BlueprintNode ev,string field,string state){
    var condition=g.N("eq",field=="prevState"?"原状态符合":"新状态符合");
    g.Wire(ev,condition,"a","field."+field);g.Data(StateMenu(state),condition,"b");return condition;
  }
  BlueprintNode MagicRite()=>Op("ge",Team("sum","hexerei","队伍魔导角色人数"),g.Const(2),"魔导秘仪");
  // A one-frame gate rejects further targets of the same attack. Using an
  // absolute frame allows the next frame, including the inclusive boundary.
  BlueprintNode Debounce(BlueprintNode from,string label,int frames){
    var key=label+"下次允许帧";
    g.Resource(key,1000000,0,false);
    var now=Event("frame");
    var ok=Test(from,Op("ge",now,g.Get(key),label+"间隔已过"),"检查"+label+"间隔");
    var next=g.Write(key,Op("add",now,Number(frames,label+"间隔帧"),key));
    g.Wire(ok,next);return next;
  }
  internal void Feathers(){
    const string key="瞄准叠层",pending="离开瞄准后计时",cd="瞄准叠层间隔";
    g.Resource(key,6,0,false);
    g.Resource(pending,1,0,false);
    var fired=Own("aim",true,Ready(cd));
    g.Chain(fired,TimerStatus(cd,30),g.Set(pending,0),g.Add(key,1));
    var change=Listen("animation");
    var leave=All(StateIs(change,"prevState","aim"),Op("not",StateIs(change,"nextState","aim"),null,"不再瞄准"));
    var outOfAim=OwnEvent(change,true,leave);
    var start=Test(outOfAim,Op("eq",g.Get(pending),g.Const(0),"没有待清除标记"),"退出瞄准开始计时");
    g.Wire(Own("swapOut"),start);
    var expire=HolderClock("十秒后检查",600);
    g.Chain(start,g.Set(pending,1),expire);
    var stillOut=Op("not",Op("eq",Actor("motionState"),StateMenu("aim"),"正在瞄准"),null,"未回到瞄准");
    var clear=g.N("equipBranch","离开瞄准后没有再次射击");
    g.Data(All(stillOut,Op("eq",g.Get(pending),g.Const(1),"尚未取消清除")),clear,"test");
    g.Wire(expire,clear,"in","pulse");
    g.Wire(clear,g.Set(key,0));
    var layers=g.Get(key);
    Define(ModSignature.Attack,"dmg%",AsPercent(Times(layers,Refined(6,1.5,"每层重击加成"),"重击加成")),Tag("charge"),true);
    g.Observe(key,layers);
  }
  internal void Vivid(){
    Define(ModSignature.Panel,"atk%",Refined(28,7,"攻击力加成"));
    var change=Listen("animation");
    var plunge=OwnEvent(change,true,StateIs(change,"nextState","plunge"));
    var grounded=Op("gt",Event("field.attackUnits"),g.Const(0),"落地命中携带附着量");
    var hit=Own("damage",false,All(Tag("plunge"),grounded));
    var split=g.N("skillSequence","分别安排两个清除任务");g.Wire(hit,split);
    void Bonus(string title,BlueprintNode from,double first,double per,bool spell){
      var mark=TimerStatus(title,900);
      g.Wire(from,mark);
      if(spell)g.Wire(Own("burst",true),mark);
      var clear=HolderClock(title+"落地后移除",6);
      g.Wire(split,clear,"in",spell?"then":"first");
      var stop=g.N("skillStopCycle","重新获得时取消旧清除任务");
      g.Wire(mark,stop);g.Wire(clear,stop,"slot","ref");
      g.Wire(clear,TimerStatus(title,0),"in","pulse");
      Define(ModSignature.Attack,"cd",Refined(first,per,title+"暴击伤害"),All(Tag("plunge"),ActiveStatus(title)),true);
    }
    Bonus("开始下落",plunge,28,7,false);
    Bonus("施放战技或爆发",Own("skill",true),40,10,true);
  }
  internal void WolfSong(){
    const string key="四风之歌",state="四风之歌生效";
    Define(ModSignature.Panel,"atkspd%",Percent(10,"普通攻击速度"),Actor("normalState"),true);
    var ev=Listen("animation");
    var segment=g.N("not","不重复计算动作分段");g.Wire(ev,segment,"a","field.segmented");
    var charge=OwnEvent(ev,true,All(StateIs(ev,"nextState","charge"),segment));
    const string qty="本次层数";
    g.Resource(key,4,0,false);g.Resource(qty,2,0,false);
    var one=g.Set(qty,1);var two=g.Set(qty,2);
    g.Wire(Own("damage",true,Tag("normal")),one);g.Wire(charge,two);g.Wire(Own("skill",true),two);
    var from=g.N("skillSequence","汇合叠层请求");g.Wire(one,from);g.Wire(two,from);
    var fresh=Test(Debounce(from,"叠层",1),Ready(state),"旧层已失效");
    var gain=g.Change(key,g.Get(qty));var timer=TimerStatus(state,240);timer.Hitlag=false;
    g.Chain(fresh,g.Set(key,0),gain,timer);g.Wire(fresh,gain,"in","else");
    var applied=Op("gt",g.Query("status",state,"增益剩余帧"),g.Const(0),"持续属性仍生效");
    var count=When(applied,g.Get(key),g.Const(0),"有效层数");
    var bonus=AsPercent(Times(count,Refined(7.5,2,"每层增益"),"四风之歌加成"));
    Define(ModSignature.Panel,"dmg%",bonus,null,true);
    Define(ModSignature.Panel,"cd",bonus,MagicRite(),true);g.Observe(key,count);
  }
  internal void Dawn(string key,params string[] tags){
    g.Resource(key,6,6,false);
    var loss=HolderClock("逐秒消退",60,6);
    g.Wire(Listen("begin"),loss);
    g.Wire(loss,g.Add(key,-1),"in","pulse");
    var gain=When(MagicRite(),Number(2,"魔导秘仪获得层数"),Number(1,"通常获得层数"),"本次获得层数");
    var hit=Debounce(Own("hit",false,Tag(tags)),"各类型命中",6);
    g.Chain(hit,g.Change(key,gain),loss);
    var count=g.Get(key);
    var bonus=AsPercent(Times(count,Refined(10,2.5,"每层增伤"),"当前加成"));
    Define(ModSignature.Attack,"dmg%",bonus,Tag(tags),true);
    g.Observe(key,count);
  }
  internal void Tulay(){
    const string key="堆叠强化",window="战技后",cd="普攻叠层间隔";
    g.Resource(key,10,0,false);
    Define(ModSignature.Panel,"atkspd%",Refined(10,2.5,"普通攻击速度"),Actor("normalState"),true);
    var tick=HolderClock("每秒加一层",60,10);
    g.Chain(Own("skill",true),g.Set(key,0),TimerStatus(window,840),tick);
    g.Wire(tick,g.Add(key,1),"in","pulse");
    var normal=Tag("normal");
    g.Chain(Own("damage",false,All(normal,Ready(cd))),TimerStatus(cd,18),g.Add(key,2));
    var stop=g.N("skillStopCycle","切人停止递增");g.Wire(tick,stop,"slot","ref");
    g.Chain(Own("swapOut",false,ActiveStatus(window)),TimerStatus(window,0),g.Set(key,0),stop);
    var count=When(ActiveStatus(window),g.Get(key),g.Const(0),"有效层数");
    Define(ModSignature.Attack,"dmg%",AsPercent(Times(count,Refined(4.8,1.2,"每层普通攻击加成"),"普通攻击伤害")),normal,true);
    g.Observe(key,count);
  }
}

static partial class AtomicCatalog {
  static void MotionWeapons(Action<Recipe> add){
    void Weapon(string id,string scope,Action<AtomicEffects> build)=>add(new("weapon",id,scope,false,[new(scope,0,build)]));
    Weapon("flowerwreathedfeathers","瞄准射击叠加重击伤害，离开瞄准延后清层。略过滑翔体力消耗",a=>a.Feathers());
    Weapon("vividnotions","攻击力及两种下落攻击暴击伤害增益，落地命中后延迟移除",a=>a.Vivid());
    Weapon("gestofthemightywolf","普攻加速、三类动作叠层和魔导秘仪暴击伤害",a=>a.WolfSong());
    Weapon("tulaytullahsremembrance","普通攻击速度，战技后按秒与普攻命中叠层，切人清除",a=>a.Tulay());
    add(new("weapon","thedaybreakchronicles","普通攻击、战技、爆发独立消退，命中恢复与魔导秘仪",false,[
      new("普通攻击",0,a=>a.Dawn("普通攻击层数","normal")),
      new("元素战技",0,a=>a.Dawn("元素战技层数","skill","hold")),
      new("元素爆发",0,a=>a.Dawn("元素爆发层数","burst"))]));
  }
}
