namespace Rotation;

sealed partial class AtomicActors {
  const string GraceWindow="恩典 · 战技持续",GraceAwake="恩典 · 强化",GraceField="魔法投影 · 持续",GraceReady="队友的强化恩典",
    GraceLimit="魔法投影 · 剩余次数",GraceExtra="强化 · 附加伤害次数",GraceExtraGate="强化 · 再次获得间隔",GraceExtraLive="强化 · 可用时限";
  void GraceSkills(J pkg){
    var first=new SkillCanvas("魔法投影 · 齐心");
    Projection(first,true);
    AddTalent(pkg,"c1",first);
    var g=new SkillCanvas("强化恩典");
    string Uses(int i)=>GraceExtra+" · 队员 "+i;
    for(int i=1;i<=4;i++)g.Resource(Uses(i),8);
    var hit=Watch(g,"beforeHit","场上角色即将命中");
    var gate=AllTrue(g,HasAsc(g),Property(g,hit,"isActive","source"),Has(g,GraceWindow),g.Op("not",g.N("eventElement","物理伤害",n=>n.Element="physical")));
    var remaining=g.Query("status",GraceWindow,"战技加成剩余帧");
    var duration=g.Choose(ConsAt(g,6),remaining,g.Op("min",remaining,g.Const(480)),"六命时持续至战技结束");
    var upgrade=Status(g,GraceAwake,480);
    var six=ConsAt(g,6);
    var bonus=g.Choose(Has(g,GraceAwake),g.Const(300),g.Const(0),"强化期间增加攻击力");
    var extra=GiveStat(g,"强化恩典 · 自身攻击力提升","atk",bonus,480);extra.Hitlag=false;
    var friends=GiveStat(g,"六命 · 同时强化队友","atk",g.Choose(six,bonus,g.Const(0)),480,"team");
    friends.Hitlag=false;Target(g,friends,"others");g.Data(duration,friends,"duration");
    g.Data(duration,upgrade,"duration");g.Data(duration,extra,"duration");
    var nearby=EnemiesIn(g,"十米内的敌人",10);
    BlueprintNode ShredElement(string el){
      string title="恩典 · 降低"+ActorOps.AuraName(el)+"抗性";
      var lower=g.Cmd("skillResist",title,title,-.25,configure:n=>{n.Element=el;n.Hitlag=true;n.Duration=60;});
      g.Wire(nearby,lower,"objects","objects");
      if(el=="pyro")return lower;
      return If(g,g.Op("gt",NumberOf(g,TeamOf(g,el),"对应元素人数"),g.Const(0)),"存在对应元素队友",lower);
    }
    var lowerTeam=new[]{"hydro","cryo","anemo","dendro","geo","electro"}.Select(ShredElement).Aggregate((a,b)=>Seq(g,a,b));
    var refresh=Steps(g,g.Test(Has(g,GraceAwake)),ShredElement("pyro"),If(g,six,"队友同时强化",lowerTeam));
    var clock=PulseTask(g,"每 18 帧刷新减抗",0,18,0,refresh);
    g.Data(duration,clock,"duration");
    BlueprintNode Grant(BlueprintNode actor,BlueprintNode all){
      BlueprintNode One(int i){
        var slot=RoyalMember(g,i);
        BlueprintNode Mark(string key,int frames){
          var mark=g.Cmd("skillMemberMark","队员 "+i+" · "+key,key,configure:n=>{n.Duration=frames;n.Hitlag=true;});
          g.Wire(slot,mark,"objects","objects");return mark;
        }
        // 两个计时都跟随接收者的命中停顿，不跟随尼可。
        var ally=g.Op("eq",actor,g.Const(i));
        var valid=AllTrue(g,all==null?ally:g.Op("or",all,ally),g.Op("gt",SizeOf(g,slot,"实际队员"),g.Const(0)),g.Op("not",HasMemberMark(g,slot,GraceExtraGate)));
        return If(g,valid,"队员 "+i+" 重新获得八次",Steps(g,Mark(GraceExtraGate,960),Mark(GraceExtraLive,1200),g.Set(Uses(i),8)));
      }
      return If(g,ConsAt(g,4),"四命 · 独立判定获得间隔",Enumerable.Range(1,4).Select(One).Aggregate((a,b)=>Seq(g,a,b)));
    }
    var unlock=Grant(new AtomicEffects(g).Actor("id"),six);
    var combined=Seq(g,If(g,ConsAt(g,2),"二命",clock),unlock);
    var apply=If(g,gate,"场上角色造成元素伤害",Steps(g,upgrade,extra,friends,combined));
    var source=Property(g,hit,"id","source");
    var effect=TypeIs(g,"normal","charge","plunge","skill","hold","burst");
    BlueprintNode Use(int i){
      var flat=g.Cmd("skillHitFlat","四命 · 本击附加伤害",value:Scale(g,g.Query("atk"),.7));
      return If(g,AllTrue(g,g.Op("eq",source,g.Const(i)),Is(g,Uses(i)),MarkOf(g,hit,GraceExtraLive)),"队员 "+i+" 有剩余次数",Steps(g,flat,g.Add(Uses(i),-1)));
    }
    var spend=If(g,effect,"各队员独立消耗",Enumerable.Range(1,4).Select(Use).Aggregate((a,b)=>Seq(g,a,b)));
    var ignore=If(g,AllTrue(g,six,g.Op("or",Has(g,GraceAwake),MarkOf(g,hit,GraceReady))),"六命 · 强化期间",g.Cmd("skillHitIgnore","本击无视 40% 防御",fallback:.4));
    g.Wire(hit,Seq(g,apply,Seq(g,spend,ignore)));

    var swap=Watch(g,"swapIn","切人后重新计算强化延迟");
    var selector=Property(g,swap,"id","source");
    var check=AllTrue(g,Has(g,GraceWindow),g.Op("not",OwnSource(g,swap)),g.Op("not",g.Op("and",six,Has(g,GraceAwake))));
    var window=MemberMark(g,GraceReady,1200,"active");window.Hitlag=false;g.Data(remaining,window,"duration");
    // 六命时仅被「分有」强化的队员也会保留圣祝之引，直至战技到期或重施。
    BlueprintNode Apply(int i){
      var party=RoyalMember(g,i);
      var member=AllTrue(g,HasMemberMark(g,party,GraceReady),Has(g,GraceWindow),g.Op("not",g.Op("and",six,Has(g,GraceAwake))));
      var allyBonus=GiveStat(g,"分有 · 队员 "+i,"atk",g.Choose(member,g.Const(300),g.Const(0)),1200);
      allyBonus.Hitlag=false;
      g.Data(remaining,allyBonus,"duration");
      g.Wire(party,allyBonus,"objects","objects");
      return If(g,g.Op("eq",selector,g.Const(i)),"强化队员 "+i,allyBonus);
    }
    var register=Enumerable.Range(1,4).Select(Apply).Aggregate((a,b)=>Seq(g,a,b));
    BlueprintNode ByElement(string el){
      var same=g.N("eventElement","队员为"+ActorOps.AuraName(el),n=>n.Element=el);
      g.Data(Property(g,swap,"element","source"),same,"elementId");
      var lower=g.Cmd("skillResist","降低"+ActorOps.AuraName(el)+"抗性","恩典 · 降低"+ActorOps.AuraName(el)+"抗性",-.25,
        configure:n=>{n.Element=el;n.Hitlag=true;n.Duration=60;});
      g.Wire(nearby,lower,"objects","objects");
      var remains=HasMemberMark(g,TeamOf(g,el),GraceReady);
      var pulse=PulseTask(g,"每 18 帧检查"+ActorOps.AuraName(el)+"元素强化",0,18,0,Steps(g,g.Test(remains),lower));
      g.Data(remaining,pulse,"duration");
      return If(g,same,"降低对应抗性",pulse);
    }
    var byEl=new[]{"pyro","hydro","cryo","anemo","dendro","geo","electro"}.Select(ByElement).Aggregate((a,b)=>Seq(g,a,b));
    var eligible=Steps(g,g.Test(check,"队友仍然在场且恩典有效"),window,
      Seq(g,register,Seq(g,Grant(selector,null),If(g,ConsAt(g,2),"二命",byEl))));
    var wait=PulseTask(g,"魔导角色立即强化，其余队员等待三秒",180,180,1,eligible,true);
    g.Data(g.Choose(Property(g,swap,"hexerei","source"),g.Const(0),g.Const(180)),wait,"first");
    g.Wire(swap,Seq(g,If(g,g.Op("not",six),"离场移除分有",MemberMark(g,GraceReady,0,"team")),wait));
    AddTalent(pkg,"a1",g);
  }
  void Projection(SkillCanvas g,bool first){
    var hit=Watch(g,"hit","场上角色命中");
    string gate=first?"齐心 · 六秒间隔":"投影 · 三秒间隔";
    var ready=AllTrue(g,Property(g,hit,"isActive","source"),g.Op("not",Has(g,gate)));
    if(!first)ready=AllTrue(g,ready,Has(g,GraceField),Is(g,GraceLimit));
    var h=Spell(2,0,"pyro",4.5,0,0,0,center:"target",kind:"none");
    var power=new AtomicEffects(g);
    var hex=AllTrue(g,power.Actor("hexerei"),g.Op("ge",power.Team("sum","hexerei","魔导角色人数"),g.Const(2)),Property(g,hit,"hexerei","source"));
    var flat=g.Choose(hex,Scale(g,g.Query("atk"),3),g.Const(0),"魔导秘仪 · 附加伤害");
    var element=Property(g,hit,"element","source");
    var rate=first?g.Const(6):TalentBy(g,2,0,"投影倍率");
    BlueprintNode Attack(HitData shape){
      var launch=ActionHit(g,first?"魔法投影 · 齐心":"魔法投影",shape,"untyped","投影攻击",rate:rate,flat:flat);
      StrikeNodes.Show(launch,"attacker");
      g.Wire(hit,launch,"attacker","source");
      var damage=g.Doc.Nodes.Last(n=>n.Type=="skillDamage");
      g.Wire(element,damage,"element","menu");
      return launch;
    }
    BlueprintNode From(string key){
      var match=Property(g,hit,"characterKey","source");
      match.Stat=key;
      return match;
    }
    BlueprintNode bolt;
    if(first)bolt=Attack(h);
    else{
      var near=g.Op("or",From("razor"),From("sucrose"),"雷泽或砂糖");
      var regular=Attack(h with{X=-2.5,Y=2.5});
      var close=Attack(h with{X=-1.5,Y=2.5});
      // 可莉的投影沿近战方向后退 1.5 米，再向左偏移 0.5 米。
      var distance=Math.Sqrt(1.5*1.5+2.5*2.5);
      var spark=Attack(h with{X=-1.5+1/distance,Y=2.5-4.5/distance});
      var flower=Attack(h with{Shape="box",Width=3,Length=8,X=-1.5,Y=2.5});
      bolt=If(g,From("albedo"),"阿贝多 · 矩形投影",flower,
        If(g,From("klee"),"可莉 · 近身投影",spark,If(g,near,"近身圆形投影",close,regular)));
    }
    var fire=g.Timer(30,"命中后 30 帧生成投影",bolt,"independent");
    g.Chain(hit,g.Test(ready,"投影可触发"),HaltStatus(g,gate,first?360:180),first?fire:Steps(g,g.Add(GraceLimit,-1),fire));
  }
  void GraceBurst(SkillCanvas root){
    root.Resource(GraceLimit,4);
    var reset=root.Cue("resetProjection","重施爆发移除上次投影",0,false,"mechanics","结束上一轮投影");
    reset.Chain(Status(reset,GraceField,0),reset.Set(GraceLimit,0));
    var g=root.Cue("projections","登记四次投影",109,true,"field","投影追击");
    g.Chain(g.Set(GraceLimit,4),HaltStatus(g,GraceField,1200));
    Projection(root,false);
  }
}
