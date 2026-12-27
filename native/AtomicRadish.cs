namespace Rotation;

sealed partial class AtomicActors {
  static void RadishHealing(SkillCanvas root){
    var g=root.Group("mend","白玉萝卜同时影响本次范围内的场上角色");
    var each=Iterate(g,Members(g,"active"),"记录实际接受者");
    var boost=MemberMark(g,RadishOne,480,"current");boost.Hitlag=false;
    var restore=If(g,g.Op("not",Has(g,RadishEnergy)),"每五秒恢复一次体力",
      Steps(g,g.Cmd("skillStamina","恢复十五点体力",fallback:15),Status(g,RadishEnergy,300)));
    var one=If(g,Is(g,RadishOne),"妙受琼阁",Steps(g,boost,restore));
    var heal=Healing(g,RadishMend,Scale(g,g.Query("hp"),.008,"瑶瑶生命值上限的 0.8%"),"self",Given(g));Target(g,heal,"current");
    var slot=g.N("skillSlot","每名接受者独立刷新",n=>{n.Key=RadishMend;n.PerObject=true;});
    var check=HasMemberMark(g,Members(g,"current"),RadishMend);
    var stop=g.N("skillDismiss","当前队员的持续治疗结束");g.Wire(slot,stop,"slot","slot");
    var task=PulseTask(g,"每秒治疗原接受者一次",60,60,36000,If(g,check,"治疗标记仍在",heal,stop),true);
    g.Wire(slot,task,"slot","slot");
    var four=If(g,Is(g,RadishMend),"推己及人",Steps(g,MemberMark(g,RadishMend,300,"current"),task));
    g.Wire(each,Seq(g,one,four),"in","each");
  }
  static BlueprintNode RadishRange(SkillCanvas g,BlueprintNode yes,bool mega=false){
    var where=WithinRange(g,"active","落点范围内的场上角色",mega?4:2,"origin");
    var count=g.N("summarize","实际在场人数",n=>{n.Text="count";n.Key="element";});g.Wire(where,count,"objects","objects");
    return If(g,g.Op("gt",count,g.Const(0)),"角色在白玉萝卜炸裂范围内",yes);
  }
  BlueprintNode RadishFlight(SkillCanvas g,BlueprintNode panel,string key,bool jumping,bool enemy){
    bool running=panel==null,thrower=!jumping&&!running;
    string target=enemy?"current":"active";
    var skill=casts.Value[id]["skill"].Hits[0];
    var burst=casts.Value[id]["burst"].Hits[1];
    BlueprintNode Throw(bool enhanced){
      var h=(enhanced||jumping?burst:skill) with{Delay=1,Center="origin",At=0};
      var category=enhanced||jumping?"burst":"skill";
      int track=enhanced?2:1;
      string title=enhanced?"桂子仙机 · 白玉萝卜":"白玉萝卜";
      var hp=running?g.Query("hp"):g.Get(key+" · 生命上限");
      var given=running?Given(g):g.Get(key+" · 治疗加成");
      var amt=g.Op("add",g.Op("multiply",hp,TalentBy(g,track,0,"生命值倍率")),TalentBy(g,track,1,"额外治疗量"));
      var heal=Healing(g,title,amt,enhanced?"team":"active",given);
      var restore=g.Timer(1,"炸裂时检查范围并治疗",RadishRange(g,Steps(g,heal,g.Invoke("mend"))),"independent");
      var ratio=g.N("talent",title+"倍率",n=>n.Table=[..h.Rate]);g.Data(g.Query(enhanced||jumping?"rankBurst":"rankSkill"),ratio,"level");
      var hit=ActionHit(g,jumping?"桂子仙机 · 白玉萝卜":title,h,category,title,stored:panel,rate:ratio,keepCallbacks:true);
      if(thrower){
        var drop=g.Cmd("skillParticle","抛掷型命中产生草元素微粒",RadishThrow,1,configure:n=>{n.Element="dendro";n.ICD=90;n.Hitlag=true;});
        FirstResponse(g,hit,drop);
      }
      if(enhanced){
        var refund=If(g,AllTrue(g,Is(g,RadishTwo),g.Op("not",Has(g,RadishWait))),"二命 · 每 0.8 秒至多一次",
          Steps(g,Status(g,RadishWait,48),g.Cmd("skillEnergy","恢复三点元素能量",RadishTwo,3)));
        FirstResponse(g,hit,refund);
      }
      return Steps(g,restore,hit);
    }
    var release=If(g,Has(g,Radish),"落地前检查桂子仙机",Throw(true),Throw(false));
    var flight=g.Timer(12,"投掷后随瑶瑶计时",release,"independentCharacter");
    Target(g,flight,target,"landing");
    if(!thrower)return flight;
    var mega=skill with{At=0,Delay=0,Width=4,Center="origin",ICD="none",IcdGroup=null,IcdTag=null,Callbacks=0};
    var blast=ActionHit(g,RadishHeal,mega,"untyped","白玉萝卜",rate:g.Const(.75),stored:panel);
    var treat=Healing(g,RadishHeal,g.Get(RadishHeal),"active",g.Get(RadishBonus));
    var extra=g.Timer(20,"超厉害 · 白玉萝卜落地",Seq(g,RadishRange(g,treat,true),blast),"independent");
    Target(g,extra,target,"landing");
    var third=g.Op("or",g.Op("eq",g.Get(RadishCharge),g.Const(3)),g.Op("eq",g.Get(RadishCharge),g.Const(6)));
    var proc=If(g,AllTrue(g,Is(g,RadishSix),third),"六命 · 第三和第六次额外投出",
      Steps(g,g.Write(RadishHeal,Scale(g,g.Query("hp"),.075)),g.Write(RadishBonus,Given(g)),extra));
    return Steps(g,flight,proc);
  }
}
