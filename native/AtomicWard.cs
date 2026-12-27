namespace Rotation;

sealed partial class AtomicActors {
  void Holistic(J pkg){
    var root=new SkillCanvas(Title(2));
    root.Resource(WardRequest,999999);root.Resource(WardLive,1);
    root.Resource(WardBuff,1);root.Resource(WardC4,1);root.Resource(WardC6,1);
    root.Motion(102,new(){["attack"]=104,["skill"]=104,["walk"]=104,["jump"]=104,["swap"]=102}).Timing.EnergyDelay=5;

    var vein=root.Group("vein","气脉 · 发射");
    var extra=vein.Choose(Is(vein,WardC6),Scale(vein,vein.Query("hp"),.08,"生命值上限的 8%"),vein.Const(0),"六命附加伤害");
    var h=Spell(2,4,"dendro",1.5,29,0,snapshot:21,center:"primary",kind:"none");
    ActionHit(vein,"气脉",h,"burst","气脉",flat:extra,rate:TalentBy(vein,2,4,"气脉伤害倍率"));

    var shield=root.Group("renew","生成或替换无郤气护盾");
    var amount=HealthValue(shield,2,0,"护盾吸收量");
    var grant=shield.Cmd("skillShield",Ward,Ward,value:amount,configure:n=>{
      n.Duration=152;n.Hitlag=false;n.FollowActive=true;n.ShieldElement="dendro";
    });
    Seq(shield,If(shield,Is(shield,WardLive),"原护盾仍存在",shield.Invoke("vein")),Steps(shield,grant,shield.Set(WardLive,1)));
    var g=root.Group("return","无郤气护盾 · 治疗与木运之岁");
    var heal=Healing(g,Ward,HealthValue(g,2,2,"无郤气护盾治疗量"),"active");
    var hp=g.Op("min",g.Const(50),Scale(g,g.Query("hp"),.001,"每一千点生命值上限"),"最多计入五万生命值");
    var grants=new List<BlueprintNode>{heal,g.Test(Is(g,WardBuff),"已解锁木运之岁")};
    foreach(var tag in new[]{"bloom","hyperbloom","burgeon","burning","catalyzed","lunarbloom"}){
      var rate=tag=="lunarbloom"?.007:tag=="catalyzed"?.008:.02;
      var react=g.Cmd("skillReact",ModSignature.TagLabels[tag],WardBuff+" · "+tag,value:Scale(g,hp,rate),configure:n=>{
        n.Duration=360;n.Hitlag=true;n.HitTag=tag;
      });
      Target(g,react,"active");grants.Add(react);
    }
    g.Chain([..grants]);
    // A refresh, a break, and a C6 creation each have different effects.
    var broken=Watch(root,"shieldBreak","护盾破碎或到期");
    root.Chain(broken,root.Test(OwnSource(root,broken),"本角色施加"),root.Test(root.N("eventKey",Ward,n=>n.Key=Ward),"无郤气护盾"),
      root.Set(WardLive,0),root.Invoke("return"),root.Invoke("vein"));
    root.Wire(root.Entry("六命请求生成护盾","change",variable:WardRequest),root.Invoke("renew"));
    var first=root.Cue("first","首次生成护盾",81,false,"shield","护盾");
    first.Invoke("renew");
    var every=root.Cue("refresh","定期刷新护盾",0,false,"shield","护盾");
    var renew=Steps(every,every.Invoke("renew"),every.Invoke("return"));
    PulseTask(every,"首次生成后 142 帧开始刷新",223,146,5,renew);
    var mastery=root.Cmd("skillStat","队伍元素精通提升",WardC4,80,configure:n=>{
       n.Stat="em";n.Duration=900;n.Hitlag=true;n.Who="team";
    });
    root.Chain(root.Entry("施放愈气全形论","begin"),root.Test(Is(root,WardC4)),mastery);
    Bind(pkg,"burst",root,105,1200);
  }
}
