namespace Rotation;

sealed partial class AtomicEffects {
  BlueprintNode StackAccess(BlueprintNode group,string type,string name){
    var n=g.N(type,name,s=>s.Stack=group.Key);
    g.Wire(group,n,StackBindings.Input,StackBindings.Output);return n;
  }
  BlueprintNode Grant(string name,int duration,int limit,params (string title,BlueprintNode def)[] parts){
    var buff=g.N("createBuff",name,n=>{
      n.Key=name;n.Max=limit;n.Duration=duration;n.Hitlag=true;n.Num=0;
      n.Formula=BuffClosure.New(empty:true);
    });
    foreach(var (title,def) in parts){
      string slot=BuffClosure.NextSlot(buff.Formula);
      BuffClosure.Append(buff.Formula,slot);BuffClosure.NameSlot(buff.Formula,slot,title);
      g.Wire(def,buff,slot,"effect");
    }
    return buff;
  }

  internal void Edict(){
    var group=g.N("stackGroup","炬中法度",n=>{n.Key="law";n.Max=3;n.Status="crystal";});
    var layer=StackAccess(group,"stackCount","当前层数");
    var per=Flat(24,6,"每层精通");
    var em=Op("add",Flat(48,12,"初始精通"),Op("multiply",per,layer,"叠层精通"),"当前精通加成");
    var mastery=Definition(ModSignature.Panel,"em",AsAmount(em),null,true);
    var bonus=Op("multiply",Refined(12,3,"每层暴击伤害"),layer,"叠层暴击伤害");
    var gate=All(Actor("gameStatus","polestar-field"),Tag("stellarconduct"));
    var cd=Definition(ModSignature.Attack,"cd",AsPercent(bonus),gate,true);
    var active=Grant("晶质调合",1200,1,("元素精通",mastery),("星超导暴击伤害",cd));
    active.Exclusive=group.Status;
    g.Chain(Own("skill"),StackAccess(group,"resetStacks","重新施放清层"),active);
    var react=g.N("event","全队触发元素反应",n=>{n.Event="reaction";n.Who="any";});
    var check=g.N("condition","层数未满",n=>{n.Check="stacksBelow";n.Stack=group.Key;n.Num=3;});
    g.Wire(group,check,StackBindings.Input,StackBindings.Output);
    g.Chain(react,check,StackAccess(group,"addStack","炬中法度 +1"));
  }

  internal void Paradise(){
    BlueprintNode Reaction(string tags,double pct,string title){
      var effect=Definition(ModSignature.Reaction,"",Percent(pct,title),null,false);
      effect.Name=title;effect.Tags=tags;return effect;
    }
    const string core="bloom,hyperbloom,burgeon",lunar="lunarbloom";
    g.Wire(Reaction(core,40,"绽放系列常驻"),bind,ModifierNodes.AddSlot(bind,"绽放系列"),"effect");
    g.Wire(Reaction(lunar,10,"月绽放常驻"),bind,ModifierNodes.AddSlot(bind,"月绽放"),"effect");
    var stack=g.N("stackGroup","绽放叠层",n=>{n.Key="flower";n.Max=4;n.Duration=600;n.Rotate=true;n.ICD=60;});
    var add=StackAccess(stack,"addStack","触发反应时叠层");
    foreach(string key in (core+","+lunar).Split(',')){
      var ev=g.N("event",ModSignature.TagLabels[key],n=>{n.Event=key;n.Who="self";});
      g.Wire(ev,add);
    }
    var bonus=Grant("独立叠层",600,4,("绽放系列",Reaction(core,10,"绽放系列每层")),
      ("月绽放",Reaction(lunar,2.5,"月绽放每层")));
    bonus.BindLayer=true;g.Wire(stack,bonus,"in","added");
  }
}
