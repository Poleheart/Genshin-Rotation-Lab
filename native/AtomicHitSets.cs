namespace Rotation;

sealed partial class AtomicEffects {
  internal void Song(){
    const string total="昔时之歌累计治疗量",recorder="昔时之歌记录者",owner="昔时之歌结算者";
    const string snap="封存治疗量",uses="彼时的浪潮剩余次数",window="彼时的浪潮";
    g.Resource(total,100000000,0,true).Real=true;
    g.Resource(recorder,4);g.Resource(owner,4);
    g.Resource(snap,100000000,0,false).Real=true;
    g.Resource(uses,10000,0,false);
    var self=Actor("id");
    var sum=Op("add",g.Get(total),Event("field.beforeDebt"),"实际治疗与溢出治疗");
    var store=g.Write(total,Op("min",sum,Number(15000,"记录上限"),"限制累计治疗量"));
    g.Wire(Own("heal"),store);
    var start=Test(store,Op("eq",g.Get(recorder),g.Const(0),"队内没有记录者"),"开始首次记录");
    var freeze=g.Write(snap,g.Get(total));
    g.Chain(start,g.Write(recorder,self),g.Timer(360,"记录治疗六秒",freeze));
    var waves=g.Cmd("skillStatus","开启彼时的浪潮",window,configure:n=>{n.Duration=600;n.Hitlag=false;});
    g.Chain(freeze,g.Set(total,0),g.Set(recorder,0),g.Write(owner,self),g.Write(uses,Number(5,"最多生效次数")),waves);
    var mine=Op("eq",g.Get(owner),self,"负责本轮结算");
    var live=Op("gt",g.Query("status",window,"增益剩余帧"),g.Const(0),"持续时间内");
    var remains=Op("gt",g.Get(uses),g.Const(0),"仍有次数");
    var hit=Listen("beforeHit");
    var front=FromEvent("isActive","攻击者在场",hit);
    var ok=Tag("normal","charge","plunge","skill","hold","burst");
    var check=Test(hit,All(All(front,ok),All(mine,All(live,remains))),"符合条件的前台攻击");
    var amount=Op("multiply",g.Get(snap),Percent(8,"治疗量转化比例"),"本击基础伤害附加值");
    g.Chain(check,g.Cmd("skillHitFlat","彼时的浪潮",value:amount),g.Add(uses,-1));
    g.Observe("昔时之歌 · 累计治疗量",g.Get(total));
    g.Observe("昔时之歌 · 剩余次数",When(All(mine,live),g.Get(uses),g.Const(0),"可用次数"));
    var unload=g.N("event","卸下四件套",n=>n.Event="unequip");
    g.Chain(Test(unload,Op("eq",g.Get(recorder),self,"本轮记录者卸下"),"解除本轮记录"),g.Set(recorder,0),g.Set(total,0));
  }
  internal void Bloodstained(){
    var boost=Timed(Own("defeat",true),"击败敌人后强化重击",600,ModSignature.Attack,"dmg%",Percent(50,"重击伤害加成"),Tag("charge"));
    var reduction=Definition(ModSignature.Stamina,"",Percent(-100,"重击体力消耗变化"),null,false);
    reduction.Tags="charge";
    var free=Grant("免除重击体力消耗",600,1,("重击体力消耗",reduction));free.Hitlag=false;
    g.Wire(boost,free);
  }
  internal void Shadow(){
    React("superconduct","超导伤害加成",80);
    React("stellarconduct","直接星超导伤害加成",40);
    var triggered=Op("or",Property(true,"gameStatus","目标受超导影响","superconduct-phys-shred"),
      Property(true,"gameStatus","目标受星超导影响","polestar-field-phys-shred"),"目标处于对应减抗状态");
    var value=Percent(16,"暴击率");
    Define(ModSignature.Attack,"cr",value,triggered);
    Define(ModSignature.Contributor,"cr",value,triggered);
  }
  internal void Echoes(){
    const string misses="连续未触发次数",cooldown="幽谷祝祀判定间隔",window="幽谷祝祀生效";
    g.Resource(misses,100,0,false);
    var gain=Op("multiply",g.Get(misses),Percent(20,"未触发时提高"),"累计概率增量");
    var chance=Op("add",Percent(36,"初始触发概率"),gain,"本次触发概率");
    var normal=Tag("normal");
    var canRoll=All(normal,All(Ready(cooldown),Ready(window)));
    var icd=TimerStatus(cooldown,12);icd.Hitlag=false;
    var roll=g.N("draw","仅在可判定时取样",n=>{n.Text="combatReal";n.BoxW=0;n.BoxL=1;});
    g.Chain(Own("hit",true,canRoll),icd,roll);
    var branch=Test(roll,Op("le",roll,chance,"样本不超过概率"),"触发幽谷祝祀");
    var timer=TimerStatus(window,3);timer.Hitlag=false;
    g.Chain(branch,g.Set(misses,0),timer);
    g.Wire(branch,g.Add(misses,1),"in","else");
    var active=Op("gt",g.Query("hasStatus",window,"幽谷祝祀"),g.Const(0),"处于生效窗口");
    var bonus=Op("multiply",Actor("atk"),Percent(70,"攻击力转化比例"),"本次普通攻击基础伤害附加值");
    Define(ModSignature.Flat,"",AsAmount(bonus),All(normal,All(active,Actor("isActive"))),true);
    g.Observe("下次触发概率",chance);
  }
  internal void Husk(){
    const string key="问答",cd="前台获得间隔";
    g.Resource(key,4,0,false);
    var count=g.Get(key);
    var enter=g.Write(key,Number(0,"开局问答层数"));
    g.Wire(Listen("begin"),enter);
    var start=Test(enter,Op("not",Actor("isActive"),null,"位于后台"),"开局处于后台");
    var off=g.N("skillCycle","后台每三秒获得一层",n=>{n.Text="replace";n.Delay=180;n.Num=180;n.Max=1200;n.Duration=0;});
    g.Wire(start,off);g.Wire(Own("swapOut"),off);
    var stop=g.N("skillStopCycle","切入后停止后台叠层");
    g.Wire(Own("swapIn"),stop);g.Wire(off,stop,"slot","ref");
    var valid=All(g.N("eventElement","本次岩元素伤害",n=>n.Element="geo"),Ready(cd));
    var inc=g.Add(key,1);
    g.Chain(Own("damage",true,valid),TimerStatus(cd,18),inc);
    g.Wire(off,inc,"in","pulse");
    var lose=g.N("skillCycle","重新计时，六秒未获得则逐层失去",n=>{n.Text="replace";n.Delay=360;n.Num=360;n.Max=4;n.Duration=0;});
    g.Wire(inc,lose);
    g.Wire(g.N("objects","持有者",n=>n.Text="self"),lose,"clock","objects");
    g.Wire(lose,g.Add(key,-1),"in","pulse");
    var bonus=AsPercent(Op("multiply",count,Percent(6,"每层属性提高"),"问答加成"));
    Define(ModSignature.Panel,"def%",bonus,null,true);
    Define(ModSignature.Panel,"geo%",bonus,null,true);
    g.Observe("问答层数",count);
  }
}
