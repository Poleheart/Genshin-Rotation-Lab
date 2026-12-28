namespace Rotation;

// Keep the slot restriction on a copied node set. Its new id no longer carries
// the built-in key, and snapshots can be shared without the original catalog.
static class EarlySets {
  internal static readonly (string Id,string Element)[] Circlets=[
    ("prayersforillumination","pyro"),("prayersfordestiny","hydro"),
    ("prayersforwisdom","electro"),("prayerstospringtime","cryo")];
  internal static bool Crown(string id)=>Circlets.Any(x=>x.Id==id);
  internal static bool ThreeStar(string id)=>id is "adventurer" or "luckydog" or "travelingdoctor";
  internal static bool Exploration(string id)=>id is "adventurer" or "luckydog";
}

sealed partial class AtomicEffects {
  internal void DoctorBurst(){
    var heal=g.Cmd("skillHealPercent","按生命值上限治疗自身","游医 · 施放元素爆发",value:Percent(20,"生命值上限回复比例"),configure:n=>n.Who="self");
    g.Wire(Own("burst",true),heal);
  }
  internal void Miracle(){
    const string cd="奇迹 · 触发冷却";
    var ev=Listen("struck");
    var loss=g.N("gt","本次实际扣血");
    g.Wire(ev,loss,"a","field.amount");g.Data(g.Const(0),loss,"b");
    var target=FromEvent("isSelf","持有者承受攻击",ev,"target");
    var first=Test(ev,All(target,All(loss,Ready(cd))),"持有者受伤且冷却完毕");
    var boost=Percent(30,"对应元素抗性");
    // Exactly one matching element may start the shared cooldown.
    var prior=first;
    foreach(string el in SkillImpact.Elements.Take(7)){
      string label=ActorOps.AuraName(el);
      var branch=g.N("equipBranch","受到"+label+"伤害");
      g.Wire(prior,branch,"in",prior==first?"then":"else");
      g.Data(MatchElement(ev,"elementId",el),branch,"test");
      var timer=TimerStatus(cd,600);timer.Hitlag=false;
      g.Wire(branch,timer);
      var buff=Timed(timer,"奇迹 · "+label+"抗性",600,ModSignature.Panel,el+"_res",boost);
      buff.Hitlag=false;
      prior=branch;
    }
  }
}
