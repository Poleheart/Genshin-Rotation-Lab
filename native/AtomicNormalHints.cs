namespace Rotation;

sealed partial class AtomicActors {
  // A finished animation may already be idle. The dash/skill checks in
  // these kits use the last accepted command even after that transition.
  static BlueprintNode KeepsSavedNormal(SkillCanvas g)=>
    g.Op("or",g.Op("gt",g.Query("priorAction","attack","上一动作为普攻"),g.Const(0)),
      g.Op("gt",g.Query("priorAction","skill","上一动作为战技"),g.Const(0)),"保留已保存的段数");

  // These two first-swing inputs only describe the combo visible to a player.
  // They never choose a move or advance the normal counter.
  void NormalHints(SkillCanvas g,BlueprintNode motion){
    void Count(BlueprintNode form,int value,int basic=0)=>
      g.Data(g.Choose(form,g.Const(value),g.Const(basic),"当前形态的普攻总段数"),motion,"hintCount");
    void Next(BlueprintNode form,BlueprintNode step)=>
      g.Data(g.Choose(form,step,g.Const(0),"当前形态的下一段"),motion,"hintNormal");
    switch(id){
      case "cyno":{
        var form=Has(g,Pact);
        Count(form,5,4);
        Next(AllTrue(g,Is(g,PactSlide),g.Op("not",form)),g.Const(1));
        break;
      }
      case "mavuika":{
        // The bike is selected at cast start. Nightsoul arrives 87 frames later.
        var burst=g.Op("gt",g.Query("ownerCastingBurst"),g.Const(0));
        Count(AllTrue(g,Is(g,SunBike),g.Op("or",burst,Night(g))),5,4);
        break;
      }
      case "xilonen":{
        // Exhaustion during a hit defers the end of the blessing. The next
        // input already uses the first sword attack during that window.
        var skate=CanSkate(g);
        Count(skate,4,3);
        Next(AllTrue(g,Night(g),g.Op("not",skate)),g.Const(1));
        break;
      }
      case "chasca":case "ifa":case "mualani":Count(Night(g),1);break;
      case "kinich":Count(Night(g),2);break;
      case "clorinde":{
        g.Resource(VigilChain,1);
        var form=Has(g,Vigil);
        Count(form,3);
        Next(AllTrue(g,Is(g,VigilChain),g.Op("not",form)),g.Const(1));
        break;
      }
      case "kamisatoayato":Count(Has(g,Kanka),3);break;
      case "dehya":Count(LionBoxing(g),1);break;
      case "varesa":Count(Has(g,FieryFollow),1);break;
      case "iansan":Count(Has(g,TKFast),1);break;
      case "durin":Count(Has(g,DrakeWindow),1);break;
      case "lanyan":Count(Has(g,Pinion),1);break;
      case "freminet":Count(HighPressure(g),1);break;
      case "linnea":{
        g.Resource(LumiTap,5);
        var feeding=InTime(g,LumiCD);
        Count(feeding,4);
        Next(feeding,g.Get(LumiTap));
        break;
      }
      case "nilou":Next(HasDance(g),g.Op("add",g.Get(LotusStep),g.Const(1)));break;
      case "aratakiitto":case "wriothesley":{
        if(id=="wriothesley")g.Resource(WardenChain,5,1);
        var dash=g.Op("gt",g.Query("ownerDashing"),g.Const(0));
        var skill=g.Op("gt",g.Query("ownerCastingSkill"),g.Const(0));
        Next(g.Op("or",dash,skill,"保留普攻段数"),g.Get(id=="aratakiitto"?OniLast:WardenChain));
        break;
      }
    }
  }
}
