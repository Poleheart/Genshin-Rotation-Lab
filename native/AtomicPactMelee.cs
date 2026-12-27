namespace Rotation;

sealed partial class AtomicActors {
  static TimingForm PactFrames(int i){
    int[] length=[28,35,41,36,62],queue=[12,14,18,14,40],next=[16,31,41,27,62];
    int q=queue[i];
    return new(length[i],q,new(){["aim"]=q,["skill"]=q,["burst"]=q,["dash"]=q,["jump"]=q,
      ["swap"]=q,["attack"]=next[i],["charge"]=i==2?39:length[i]});
  }
  static BlueprintNode PactMotion(SkillCanvas g,StepData p,int i){
    PactVars(g);
    var mode=Has(g,Pact);
    TimingForm alt=i switch{
      -1=>new(65,27,new(){["skill"]=63,["dash"]=27,["jump"]=27,["swap"]=63}),
      -2=>new(74,57,new(){["skill"]=57,["burst"]=57,["attack"]=58,["dash"]=59,["jump"]=58,["swap"]=62}),
      -3=>new(74,60,new(){["skill"]=60,["burst"]=60,["attack"]=60,["dash"]=61,["jump"]=61,["swap"]=63}),
      _=>PactFrames(i)
    };
    var motion=FormMotion(g,mode,new(p.Length,p.Queue,p.Frames),alt,p.Speed);
    if(i==0)g.Data(g.Choose(mode,g.Const(12),g.Const(10)),motion,"supportA");
    if(i==3)g.Data(g.Choose(mode,g.Const(5),g.Const(1),"启途誓使追加第五段"),motion,"nextNormal");
    return motion;
  }
  BlueprintNode PactContact(SkillCanvas g,bool enhanced){
    var boost=AllTrue(g,Is(g,PactC2),g.Op("not",InTime(g,PactHit)));
    var clear=If(g,g.Op("not",Has(g,PactAT)),"旧加成到期",g.Set(PactCharges,0));
    var layer=Steps(g,HaltStatus(g,PactHit,6),Seq(g,clear,Steps(g,g.Add(PactCharges,1),HaltStatus(g,PactAT,240))));
    var c2=If(g,boost,"令仪 · 普攻命中叠加雷伤",layer);
    if(!enhanced)return c2;
    var ready=AllTrue(g,Is(g,PactC6),InTime(g,PactFeather),g.Op("gt",g.Get(PactBolts),g.Const(0)),g.Op("not",InTime(g,PactLimit)));
    var bolt=Steps(g,HaltStatus(g,PactLimit,24),g.Add(PactBolts,-1),PactBolt(g,true));
    return Seq(g,c2,If(g,ready,"羽仪 · 消耗一层豺祭",bolt));
  }
  void PactNormal(SkillCanvas g,int i,int j,BlueprintNode normal){
    if(normal!=null)FirstResponse(g,normal,PactContact(g,false));
    if(i==2&&j==1){
      If(g,g.Op("not",Has(g,Pact)),"常态第三段第二击",normal);return;
    }
    BlueprintNode Strike(int k,int at){
      double[] radius=[2,2,2.5,2.5,3.5],y=[1,1,-.2,.8,1.5],halt=[.01,.01,.03,.01,.03,.05];
      var data=Spell(2,k,"electro",radius[i],0,i==2?64.0248:i==4?77.7:0,kind:i is 2 or 4?"blunt":"slash",icd:"normal")
        with{Y=y[i],NoInfusion=true,Shape=i==2?"box":"circle",Length=i==2?6:0,Factor=.01,Halt=halt[k],Defense=i==4};
      var hit=ActionHit(g,"启途誓使 · 第 "+(i+1)+" 段",data,"normal","启途誓使",rate:TalentBy(g,2,k,"元素爆发等级 · 普攻倍率"),flat:PactFlat(g,1.5));
      FirstResponse(g,hit,PactContact(g,true));
      return g.Timer(at,"启途誓使 · 出手帧",hit,"independentCharacter");
    }
    int frame=PactFrames(i).Queue;
    var attacks=i==3?Steps(g,Strike(3,5),Strike(4,14)):Strike(i==4?5:i,frame);
    If(g,Has(g,Pact),"启途誓使强化普攻",Seq(g,PactKeep(g,frame),attacks),normal);
  }
  void PactFinisher(J pkg){
    var root=new SkillCanvas("启途誓使 · 第五段");
    PactVars(root);
    var p=PactFrames(4);root.Motion(p.Queue,p.After,true);
    PactNormal(root.Cue("hit1","启途誓使 · 第五段",0,false,"hits","普攻 · 发射"),4,0,null);
    Bind(pkg,"attack5",root,p.Length,elemental:true);
  }
  BlueprintNode PactCharge(SkillCanvas g,HitData h,BlueprintNode normal){
    var hit=ActionHit(g,"启途誓使 · 重击",h with{Element="electro",Delay=27,NoInfusion=true},"charge","重击",rate:TalentBy(g,2,6,"重击倍率"));
    return If(g,Has(g,Pact),"启途誓使强化重击",Seq(g,PactKeep(g,27),hit),normal);
  }
  BlueprintNode PactPlunge(SkillCanvas g,HitData h,BlueprintNode normal,bool high,bool collision){
    int delay=collision?41:high?48:47;
    var data=h with{Element="electro",Snapshot=delay,Delay=delay,NoInfusion=true,Width=collision?1:high?6:4};
    var hit=ActionHit(g,collision?"启途誓使 · 下落期间伤害":"启途誓使 · 坠地冲击",data,"plunge","下落攻击",
      rate:TalentBy(g,2,collision?7:high?9:8,"下落倍率"));
    return If(g,Has(g,Pact),"启途誓使强化下落",hit,normal);
  }
}
