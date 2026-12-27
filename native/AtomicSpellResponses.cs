namespace Rotation;

sealed partial class AtomicActors {
  static void FirstResponse(SkillCanvas g,BlueprintNode hit,BlueprintNode response)=>
    g.Respond(hit,"contact",Steps(g,g.Test(FirstContact(g,hit),"首次命中"),response));
  void SpellCallback(SkillCanvas g,BlueprintNode hit,bool burst,int i){
    if(id=="sucrose")BreezeOnHit(g,hit);
    if(burst){
      if(id=="faruzan")g.Respond(hit,"contact",Shred(g,"诡风之祸","anemo",g.Const(-.3),240));
      if(id=="nilou"){
        var h=Spell(2,0,"hydro",100,0,0,kind:"none",center:"victim") with{Scaling="hp"};
        var follow=ActionHit(g,"永世流沔",h,"burst","永世流沔");
        g.Respond(hit,"contact",g.Timer(121,"永世流沔结束",follow,"independentEnemy"));
      }
      return;
    }
    if(id is "aetherdendro" or "luminedendro")FirstResponse(g,hit,If(g,ConsAt(g,1),"寄身的倚草",g.Cmd("skillEnergy","一命 · 恢复元素能量","寄身的倚草",3.5)));
    if(id=="xinyan")RaveCount(g,hit);
    if(id=="vodyanitsa"){
      var amount=Scale(g,Ratio(g,1,0,"抗性降低比例"),-1,"抗性变化");
      g.Respond(hit,"contact",Steps(g,Shred(g,"水元素抗性降低","hydro",amount,360),Shred(g,"冰元素抗性降低","cryo",amount,360)));
    }
    if(id=="arlecchino"&&i==1)BloodOrder(g,hit);
    if(i!=0)return;
    if(id=="neuvillette")SkillWater(g,hit);
    if(id=="lynette"){
      var gain=g.Cmd("skillHealScaled","回复生命值","谜影障身法",value:Scale(g,g.Query("hp"),.25,"生命值上限的 25%"),configure:n=>n.Who="self");
      BlueprintNode previous=gain;
      for(int step=1;step<=4;step++){
        var loss=g.Cmd("skillDrain","每秒损耗生命值","谜影障身法",value:Scale(g,new AtomicEffects(g).Actor("currentHP"),.06,"当时生命值的 6%"),configure:n=>n.Who="self");
        var timer=g.Timer(step*60,"第 "+step+" 秒",loss,"independentCharacter");
        previous=Seq(g,previous,timer);
      }
      FirstResponse(g,hit,previous);
    }
  }
}
