namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode SkyLead(SkillCanvas g,int i,bool air){
    (string,int)[] options=(air,i<0) switch{
      (true,true)=>[("attack",-4),("charge",-7),("jump",-7),("burst",-2),("dash",-9)],
      (false,true)=>[("attack",-2),("low_plunge",-4)],
      (true,false)=>[("dash",-3),("charge",-2),("jump",-2)],
      _=>[("attack",i==0?3:0),("charge",-2),("burst",-2)]
    };
    var lead=g.Const(0,"无前摇变化");
    foreach(var (from,offset) in options){
      if(offset==0)continue;
      lead=g.Choose(g.Op("gt",g.Query("priorAction",from),g.Const(0)),g.Const(offset),lead,"按前一动作调整");
    }
    return lead;
  }
  static BlueprintNode SkyMotion(SkillCanvas g,StepData p,int i){
    SkyVars(g);
    var m=g.Motion(p.Queue,new(p.Frames),false);
    var on=Has(g,SkyFlight);
    var lead=g.Choose(on,SkyLead(g,i,true),SkyLead(g,i,false),"前摇变化");
    int[] lengths=[43,34,70,70],queues=[15,3,33,38];
    Dictionary<string,int>[] cancel=[
      new(){["attack"]=30,["charge"]=31},
      new(){["attack"]=17,["charge"]=23,["skill"]=4,["burst"]=6,["dash"]=5,["jump"]=5},
      new(){["attack"]=54,["charge"]=53,["skill"]=33,["burst"]=33,["jump"]=33},
      new(){["attack"]=49,["charge"]=49,["skill"]=38,["burst"]=38,["dash"]=38,["jump"]=38}
    ];
    int slot=i<0?3:i;
    int[] fallback=[15,3,40,70];
    void Frame(string port,int ground,int sky,bool adjust=false){
      var frame=g.Choose(on,g.Const(sky),g.Const(ground));
      if(adjust)frame=AdjustNormalTime(g,frame);
      g.Data(g.Op("add",frame,lead,"计入前摇"),m,port);
    }
    Frame("length",p.Length,lengths[slot]);Frame("queue",p.Queue,queues[slot]);
    foreach(var (name,t) in p.Frames)Frame("after_"+name,t,cancel[slot].GetValueOrDefault(name,fallback[slot]),true);
    if(i==0)g.Data(g.Choose(on,g.Const(12),g.Const(0),"雨帘剑协同起手"),m,"supportA");
    if(i<0){
      m.Timing.ChargeMode=p.Gate;
      g.Data(g.Choose(on,g.Const(0),g.Const(p.Cost),"空居 · 刀风界不消耗体力"),m,"stamina");
    }
    return m;
  }
  void SkyShot(SkillCanvas root,HitData h,int i,int j,string note){
    var g=root.Cue("wind"+j,note,0,false,"hits","优风倾姿与普通攻击");
    bool heavy=i<0;
    var baseRate=g.N("talent",heavy?"重击倍率":"普通攻击倍率",n=>n.Table=[..h.Rate]);
    var enhanced=g.Op("multiply",baseRate,TalentBy(g,1,heavy?1:0,"优风倾姿 · 倍率系数"),"空中伤害倍率");
    int air=i switch{0=>15,1=>3,2=>j==0?32:40,_=>36};
    double width=i switch{0 or 1=>2.5,2=>3,_=>3.5};
    BlueprintNode Attack(bool hover){
      var rate=hover?enhanced:baseRate;
      var shape=hover?h with{Width=width,Snapshot=air,Delay=air+h.Delay-h.Snapshot}:h;
      var frame=g.Const(shape.Snapshot);
      if(i==2&&j==1){
        var close=Param(g,"point_blank","贴身双击","1 模拟贴身时第三段两击同时发出，0 分开发射。");
        frame=g.Choose(g.Op("eq",close,g.Const(1)),g.Const(32),frame,"贴身时与第一击同时发射");
      }
      var snap=g.Op("add",frame,SkyLead(g,i,hover),"出手时快照");
      bool interrupt=hover&&i==2;
      if(interrupt)shape=shape with{Snapshot=0,Delay=shape.Delay-shape.Snapshot};
      var name=hover?heavy?"空居 · 刀风界":"空居 · 不生断":note;
      var hit=ActionHit(g,name,shape,heavy?"charge":"normal",name,rate:rate,snapshotFrames:interrupt?null:snap,keepCallbacks:true);
      SkyResponse(g,hit,heavy?null:rate);
      if(!interrupt)return hit;
      var launch=If(g,Has(g,SkyFlight),"出手时仍在优风倾姿",hit);
      var timer=g.Timer(air,"第三段 · 第 "+(j+1)+" 击出手",launch,"independent");
      g.Data(snap,timer,"delay");
      return timer;
    }
    If(g,Has(g,SkyFlight),"起手时是否处于优风倾姿",Attack(true),Attack(false));
  }
  void SkyCharge(J pkg,StepData p){
    var g=new SkillCanvas("空居 · 刀风界与重击");
    pkg["actor"]["stamina"]=p.Cost;
    SkyMotion(g,p,-1);SkyShot(g,p.Hits[0],-1,0,Title(0)+" · 重击");
    Install(pkg,"charge",g,p);
  }
}
