namespace Rotation;

sealed partial class AtomicActors {
  const string QuillWindow="冰翎",QuillA1="大洞弥罗尊法",QuillA4="缚灵通真法印",QuillC1="心斋",QuillC2="定蒙",QuillC4="洞观",QuillC6="忘玄",
    QuillLevel="洞观 · 霜霄诀层数",QuillSpent="仰灵威召将役咒 · 消耗霜霄诀层数";
  static string QuillName(int i)=>QuillWindow+" · 队员 "+i;
  void QuillListener(J pkg){
    TalentFlags(pkg,("a1",QuillA1),("a4",QuillA4),("c1",QuillC1),("c2",QuillC2),("c4",QuillC4),("c6",QuillC6));
    var g=new SkillCanvas("冰翎 · 每名队员独立消耗");
    FlagInputs(g,QuillC4,QuillC6);g.Resource(QuillLevel,50);
    var hit=Watch(g,"beforeHit","每次攻击结算前");
    var source=Property(g,hit,"id","source");
    var cryo=g.N("eventElement","冰元素伤害",n=>n.Element="cryo");
    var basic=TypeIs(g,"normal","charge");
    var special=TypeIs(g,"skill","hold","burst","plunge");
    var ready=AllTrue(g,cryo,MarkOf(g,hit,QuillWindow),g.Op("or",basic,special));
    var free=AllTrue(g,basic,Is(g,QuillC6));
    var ratio=TalentBy(g,1,0,"冰翎倍率");
    var amount=g.Op("multiply",g.Query("atk"),ratio,"申鹤的实时攻击力转化");
    var growth=g.Op("add",g.Choose(Has(g,QuillLevel),g.Get(QuillLevel),g.Const(0)),g.Const(1),"重新计算霜霄诀");
    var gain=If(g,Is(g,QuillC4),QuillC4,Steps(g,g.Write(QuillLevel,growth),HaltStatus(g,QuillLevel,3600)));
    var add=g.Cmd("skillHitFlat","提高本次伤害",value:amount);
    g.Chain(add,g.N("skillAfterHit","冰翎结算后累计霜霄诀"),gain);
    BlueprintNode which=null;
    for(int i=4;i>=1;i--){
      var key=QuillName(i);g.Resource(key,7);
      var cost=If(g,g.Op("not",free),"六命普通攻击和重击免扣",g.Add(key,-1));
      var grant=Steps(g,g.Test(Is(g,key),"有剩余次数"),Seq(g,cost,add));
      which=If(g,g.Op("eq",source,g.Const(i)),"队员 "+i,grant,which);
    }
    g.Chain(hit,g.Test(ready,"本次命中可触发冰翎"),which);
    AddTalent(pkg,"innate",g);
  }
  void QuillSkill(SkillCanvas root,CastData p,BlueprintNode motion){
    FlagInputs(root,QuillA4,QuillC1,QuillC4);
    root.Resource(QuillLevel,50);root.Resource(QuillSpent,50);
    for(int i=1;i<=4;i++)root.Resource(QuillName(i),7);
    BlueprintNode Held(SkillCanvas g)=>g.Op("ne",Param(g,"hold","长按战技","填 1 长按，赋予每名队员七次冰翎并强化普通攻击、重击和下落攻击。"),g.Const(0));
    var held=Held(root);
    void Opt(string port,int tap,int hold)=>root.Data(root.Choose(held,root.Const(hold),root.Const(tap)),motion,port);
    root.Data(root.Choose(Is(root,QuillC1),root.Const(2),root.Const(1),"心斋 · 一命额外次数"),motion,"initialCharges");
    Opt("length",p.Length,78);Opt("queue",p.Queue,38);Opt("cooldown",p.CD,900);Opt("cooldownDelay",p.CDAt,32);
    foreach(var (key,at) in motion.Timing.Cancel)
      Opt("after_"+key,at,key switch{"dash"=>38,"jump"=>39,"swap"=>44,_=>45});
    void Make(bool hold){
      int dur=hold?900:600,frame=hold?33:4;
      string title=hold?"长按":"点按";
      var g=root.Group(hold?"hold":"press",title+" · 授予冰翎并攻击");
      var cmds=new List<BlueprintNode>{MemberMark(g,QuillWindow,dur,"team")};
      for(int i=1;i<=4;i++)cmds.Add(g.Set(QuillName(i),hold?7:5));
      BlueprintNode Bonus(string tag)=>g.Cmd("skillAttackMod",QuillA4+" · "+ActorOps.Filters[tag],QuillA4+title+" · "+tag,.15,configure:n=>{
        n.Stat="dmg%";n.Who="team";n.Duration=dur;n.Hitlag=true;n.HitTag=tag;
      });
      var buffs=hold?Steps(g,Bonus("normal"),Bonus("charge"),Bonus("plunge")):Steps(g,Bonus("skill"),Bonus("hold"),Bonus("burst"));
      cmds.Add(If(g,Is(g,QuillA4),QuillA4,buffs));
      var hit=ActionHit(g,"仰灵威召将役咒 · "+title,hold?Spell(1,1,"cryo",4,0,0,2,kind:"slash") with{Y=1.5}:p.Hits[0] with{At=0},"skill",title);
      FirstResponse(g,hit,g.Cmd("skillParticle","产生冰元素微粒",QuillWindow+" · "+title,hold?4:3,configure:n=>{n.Element="cryo";n.ICD=hold?30:0;n.Hitlag=hold;}));
      // All targets of this cast share the pre-hit C4 value. Their own quill procs feed the next cast.
      var spent=g.Write(QuillSpent,g.Choose(AllTrue(g,Is(g,QuillC4),Has(g,QuillLevel)),g.Get(QuillLevel),g.Const(0)));
      g.Respond(hit,"before",g.Cmd("skillHitStat","洞观 · 每层提高战技伤害 5%",value:Scale(g,g.Get(QuillSpent),.05),configure:n=>n.Stat="dmg%"));
      var launch=Steps(g,spent,g.Set(QuillLevel,0),Status(g,QuillLevel,0),hit);
      if(!hold)g.Wire(hit,ForwardTravel(g,true,600,"仅点按生效。伤害范围独立。"));
      g.Chain(g.Timer(frame,"战技命中",launch,"independent"),g.Timer(frame-1,"命中前一帧授予全队冰翎",Steps(g,[..cmds]),"independent"));
    }
    Make(false);Make(true);
    var first=root.Cue("cast","仰灵威召将役咒",0,false,"hits","元素战技");
    If(first,Held(first),"长按或点按",first.Invoke("hold"),first.Invoke("press"));
  }
  void QuillStormCast(SkillCanvas root,CastData p){
    FlagInputs(root,QuillA1,QuillC2);
    var g=root.Cue("storm","神女遣灵真诀 · 箓灵",0,false,"hits","元素爆发");
    var initial=ActionHit(g,"神女遣灵真诀 · 初始伤害",p.Hits[0],"burst","施放");
    var longer=Is(g,QuillC2);
    var host=Slot(g,QuillStorm,g.N("skillHost",QuillStorm,n=>{n.Text="replace";n.SpawnY=2;n.Duration=767;}));
    g.Data(g.Choose(longer,g.Const(1127),g.Const(767),"箓灵持续至领域结束"),host,"duration");
    var origin=ReadHat(g,QuillStorm);
    var stats=Part(g,"skillCaptureStats","箓灵 · 生成时的面板");
    var work=new List<BlueprintNode>{stats};
    var extra=new List<BlueprintNode>();
    for(int i=0;i<9;i++)for(int j=0;j<2;j++){
      int delay=82+i*117+j*(30+2*(i%3));
      var h=p.Hits[1] with{At=0,Delay=delay,Center="fixed",Y=0};
      var dot=ActionHit(g,"箓灵 · 第 "+(2*i+j+1)+" 击",h,"burst","箓灵",stored:stats,offset:origin);
      (i<6?work:extra).Add(dot);
    }
    work.Add(If(g,longer,"二命 · 额外三轮",Steps(g,[..extra])));
    var near=WithinRange(g,"active","领域内的场上角色",8,"object");near.Overlap=true;
    var enemies=EnemiesIn(g,"领域内的敌人",8,"object");enemies.Overlap=true;
    var amount=Scale(g,Ratio(g,2,0,"抗性降低比例"),-1,"抗性变化");
    BlueprintNode Reduce(string label,string el){
      var n=g.Cmd("skillResist",label,label,value:amount,configure:q=>{q.Element=el;q.Duration=36;q.Hitlag=true;});
      g.Wire(enemies,n,"objects","objects");return n;
    }
    var bonus=ActiveBuff(g,QuillA1,"cryo%",g.Const(.15),36);
    var crit=ActiveOnly(g,g.Cmd("skillAttackMod","定蒙 · 冰元素暴击伤害",QuillC2,.15,configure:n=>{
      n.Stat="cd";n.Duration=36;n.Hitlag=true;n.HitTag="hitcryo";
    }));
    var apply=Seq(g,If(g,Is(g,QuillA1),QuillA1,bonus),If(g,longer,QuillC2,crit));
    var grant=Iterate(g,near,"为领域内的场上角色刷新增益");
    g.Wire(grant,apply,"in","each");
    var pulse=Steps(g,grant,Reduce("箓灵 · 冰元素抗性","cryo"),Reduce("箓灵 · 物理抗性","physical"));
    var clock=PulseTask(g,"每 18 帧刷新一次",0,18,40,pulse);clock.KeepOrder=true;
    Slot(g,QuillStorm,clock,"host");g.Data(g.Choose(longer,g.Const(60),g.Const(40),"二命延长六秒"),clock,"count");
    g.Wire(host,g.Timer(47,"箓灵开始攻击并刷新领域",Seq(g,Steps(g,[..work]),clock),"independent"),"in","created");
    g.Wire(initial,host);
  }
}
