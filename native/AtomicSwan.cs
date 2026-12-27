namespace Rotation;

sealed partial class AtomicActors {
  const string Reflection="独舞倒影",Duet="破晓终奏",DuetActive="独舞倒影 · 强化",SwanParticle="柔板 · 产球冷却",
    SwanRate="独舞倒影 · 首次间隔",SwanStep="独舞倒影 · 即将呈现旋翼",SwanStored="独舞倒影 · 上次攻击后应接旋翼",
    SwanRecast="独舞倒影 · 周期启动次数",SwanNew="独舞倒影 · 召唤次数",SwanRefresh="独舞倒影 · 召唤及刷新次数",
    SwanSelf="华彩 · 奥黛塔",SwanOther="华彩 · 其他队员",SwanDream="雪鹄之梦",SwanFour="蓝空 · 协同间隔",
    SwanOne="破晓终奏 · 额外攻击",SwanAsc="赤忱者的悲歌",SwanSix="保留自身华彩",SwanShare="共享雪鹄之梦";
  static void SwanInputs(SkillCanvas g){
    FlagInputs(g,SwanOne,SwanAsc,SwanSix,SwanShare,SwanStep,SwanStored);
    foreach(string key in new[]{SwanRecast,SwanNew,SwanRefresh})g.Resource(key,99999);
    g.Resource(SwanRate,36000);g.Resource(SwanSelf,6);g.Resource(SwanOther,6);
  }
  static void SwanDrop(SkillCanvas g,BlueprintNode hit){
    var give=g.Cmd("skillParticle","生成五枚冰元素微粒",SwanParticle,5,configure:n=>n.Element="cryo");
    FirstResponse(g,hit,If(g,g.Op("not",Has(g,SwanParticle)),"产球间隔结束",Steps(g,HaltStatus(g,SwanParticle,720),give)));
  }
  static BlueprintNode BrightPlume(SkillCanvas g,BlueprintNode amount){
    var extra=g.Op("max",g.Const(0),g.Op("subtract",g.Query("atk"),g.Const(1000)),"攻击力高于 1000 的部分");
    var capped=g.Op("min",g.Const(.3),Scale(g,extra,.00015),"每百点提高 1.5%，至多 30%");
    var multi=g.Op("add",g.Const(1),g.Choose(Is(g,SwanAsc),capped,g.Const(0)));
    return g.Op("multiply",amount,multi,"赤忱者的悲歌 · 星烁倍率");
  }
  BlueprintNode SwanGlimmer(SkillCanvas g,string name,bool swirl,double radius,BlueprintNode rate,
    string center="owner",double y=0,bool particle=false,bool help=false,bool halt=false){
    var h=Spell(1,0,"cryo",radius,help?5:0,0,0,help?5:0,center,"none") with{
      IgnoreDefense=1,Deployable=help,Y=y,Halt=halt?2.4:0,Factor=halt?.01:0};
    string reaction=swirl?"星扩散":"星超导";
    var hit=ActionHit(g,name+" · "+reaction,h,"untyped",reaction,rate:help?rate:BrightPlume(g,rate),keepCallbacks:particle);
    StrikeNodes.Show(hit,"reaction");
    g.Wire(Part(g,"skillReaction","直接"+reaction,n=>n.Num=swirl?2:1),hit,"reaction","setting");
    if(particle)SwanDrop(g,hit);
    return hit;
  }
  static BlueprintNode SwanSummon(SkillCanvas g,bool burst){
    var first=g.Set(SwanRate,burst?252:134);
    BlueprintNode next=burst?g.Get(SwanStored):g.Const(0);
    var step=g.Write(SwanStep,next);
    var stage=Status(g,Reflection,1262);
    var fresh=g.Add(SwanNew,1);
    var transfer=burst?If(g,g.Op("not",Has(g,Reflection)),"首次登场才重新分配华彩",fresh):fresh;
    return Seq(g,transfer,Steps(g,stage,first,step,g.Add(SwanRecast,1),g.Add(SwanRefresh,1)));
  }
  void SwanSkill(SkillCanvas root,BlueprintNode motion,CastData p){
    SwanInputs(root);
    var special=AllTrue(root,Has(root,Reflection),Has(root,Duet));
    root.Data(special,motion,"followup");root.Data(root.Const(1),motion,"specialCharges");
    root.Data(root.N("constant","减冷却与重置只作用于当前战技",n=>{n.Unit="boolean";n.Value=1;}),motion,"specialOnly");
    void Frame(string key,int basic,int alt)=>root.Data(root.Choose(special,root.Const(alt),root.Const(basic),"破晓终奏或幻灵夜舞"),motion,key);
    Frame("length",p.Length,76);Frame("queue",p.Queue,74);
    Dictionary<string,int> moves=new(){["attack"]=75,["burst"]=76,["dash"]=74,["jump"]=75,["walk"]=75,["swap"]=74};
    foreach(var key in moves.Keys)motion.Timing.Cancel.TryAdd(key,p.Length);
    foreach(var (name,f) in motion.Timing.Cancel)Frame("after_"+name,f,moves.GetValueOrDefault(name,76));

    var g=root.Cue("dance","选择幻灵夜舞或破晓终奏",0,false,"dance","柔板");
    var hit=ActionHit(g,Title(1),p.Hits[0],"skill","幻灵夜舞");
    SwanDrop(g,hit);
    var summon=g.Timer(23,"召唤独舞倒影",SwanSummon(g,false),"independentCharacter");
    var miss=Param(g,"miss","幻灵夜舞挥空","1 使首次战技挥空，保留独舞倒影与破晓终奏。再次施放战技不受影响。");
    var opening=If(g,g.Op("not",g.Op("eq",miss,g.Const(1))),"首次战技命中",hit);
    var start=Seq(g,opening,Steps(g,summon,HaltStatus(g,Duet,394)));
    var duo=root.Group("duet","破晓终奏 · 共舞与结束时的星烁");
    var hits=new List<BlueprintNode>();
    foreach(var (i,at) in new[]{11,20,28}.Index()){
      var h=Spell(1,6,"cryo",4.2,at,0,snapshot:at,kind:"none",icd:"pair") with{Y=.5,IcdTag="OdetteDanceDuo",IcdGroup="OdetteDanceDuo"};
      var dance=ActionHit(duo,Duet+" · 共舞 "+(i+1),h,"skill",Duet);
      SwanDrop(duo,dance);hits.Add(dance);
    }
    BlueprintNode Finale(bool swirl){
      var note=SwanGlimmer(duo,Duet,swirl,4.6,TalentBy(duo,1,swirl?8:7,"共舞结束倍率"),particle:true,halt:true);
      var plus=SwanGlimmer(duo,"破晓终奏 · 一命",swirl,4.5,duo.Const(swirl?4.5:3),particle:true);
      return Steps(duo,note,Status(duo,DuetActive,1200),If(duo,Is(duo,SwanOne),"一命 · 追加攻击",plus));
    }
    var final=If(duo,DreamStar(duo),"按终奏时的辉映选择星烁类型",Finale(true),Finale(false));
    hits.Add(duo.Timer(62,"共舞结束",final,"independentCharacter"));
    hits.Add(duo.Set(SwanStep,0));hits.Add(duo.Set(SwanRate,114));hits.Add(duo.Add(SwanRecast,1));
    hits.Add(duo.Cmd("skillUseCD","破晓终奏独立冷却","special_skill",900));
    hits.Add(Status(duo,Duet,0));
    duo.Chain([..hits]);
    If(g,AllTrue(g,Has(g,Reflection),Has(g,Duet)),"倒影在场且处于接续窗口",g.Invoke("duet"),start);
  }
  void SwanBurst(SkillCanvas root,CastData p){
    SwanInputs(root);
    var g=root.Cue("reflection","独舞倒影与特殊战技窗口",0,false,"dream","苍羽一梦");
    g.Chain(Status(g,Duet,361),g.Timer(1,"召唤或刷新独舞倒影",SwanSummon(g,true),"independentCharacter"));
    for(int i=0;i<4;i++){
      var h=p.Hits[i];
      var cast=root.Cue("swan"+i,Title(2)+" · 第 "+(i+1)+" 击",h.At,true,"cuts","疾板");
      var hit=ActionHit(cast,i==3?"苍羽一梦 · 终击":"苍羽一梦 · 斩击",h with{At=0},"burst","元素爆发");
      if(i!=3)continue;
      var rate=TalentBy(cast,2,0,"雪鹄之梦 · 反应伤害提升");
      BlueprintNode Grant(bool ally){
        var mod=cast.Cmd("skillReact",ally?"雪鹄之梦 · 队友":SwanDream,SwanDream,value:ally?Scale(cast,rate,.5):rate,
          configure:n=>{n.HitTag="stellar";n.Duration=1200;n.Hitlag=true;});
        if(ally)Target(cast,mod,"others");
        return mod;
      }
      cast.Chain(hit,Grant(false),If(cast,Is(cast,SwanShare),"四命 · 其他队员获得一半增益",Grant(true)));
    }
  }
}
