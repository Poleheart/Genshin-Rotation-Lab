namespace Rotation;

sealed partial class AtomicActors {
  static BlueprintNode VoidBladeMode(SkillCanvas g){
    var after=AllTrue(g,Is(g,VoidLast),g.Op("gt",g.Query("normalState"),g.Const(0)),g.Op("gt",g.Query("normalIndex"),g.Const(0)));
    return g.Op("or",Has(g,VoidFlash),after,"七相一闪期间或接在其强化普攻中段后");
  }
  static BlueprintNode VoidBladeMotion(SkillCanvas g,StepData step,int i){
    VoidInputs(g);
    if(i<0)return FormMotion(g,VoidBladeMode(g),new(step.Length,step.Queue,step.Frames),
      new(54,27,new(){["burst"]=43,["charge"]=53,["dash"]=27,["jump"]=28,["swap"]=42,["walk"]=52}));
    int[] length=[30,43,42,60,72],queue=[12,11,23,27,25],chain=[12,21,31,33,51],charge=[13,12,34,40,42];
    var m=g.Motion(step.Queue,new(step.Frames),step.Speed);
    var mode=Has(g,VoidFlash);
    var prev=g.Op("gt",g.Query("normalState"),g.Const(0),"普攻循环");
    var shortBase=g.Op("or",prev,g.Op("gt",g.Query("burstState"),g.Const(0)),"爆发后或普攻循环");
    var skip=g.Op("or",prev,g.Op("and",g.Op("not",mode),shortBase),"缩短首段起手");
    var cut=g.Choose(skip,g.Const(2),g.Const(0));
    void Set(string port,int first,int alt){
      var t=g.Choose(mode,g.Const(alt),g.Const(first),"七相一闪与常态");
      g.Data(i==0?g.Op("subtract",t,cut,"移除首段前摇"):t,m,port);
    }
    Set("length",step.Length,length[i]);Set("queue",step.Queue,queue[i]);
    foreach(var (k,v) in step.Frames)Set("after_"+k,v,k=="attack"?chain[i]:k=="charge"?charge[i]:queue[i]);
    g.Resource(VoidNormal,2,0,false,true).Real=true;
    g.Chain(g.Entry("记录本段普攻模式和倍率","begin"),g.Write(VoidLast,g.Choose(mode,g.Const(1),g.Const(0))),g.Write(VoidNormal,VoidScale(g,false)));
    return m;
  }
  void VoidBlade(SkillCanvas root,HitData h,int i,int j,string title){
    var g=root.Cue("hit"+(j+1),title,0,false,"hits","普攻 · 出手");
    var regular=ActionHit(g,title,h,"normal","普通攻击");
    var plain=g.Timer(h.At,"常态普通攻击",regular,"independentCharacter");
    int[] width=[7,7,6,5,11];double[] length=[5,3.5,3.5,6,6];int[] first=[12,11,11,11,25];
    BlueprintNode Swing(int part){
      int at=first[i]+(part==0?0:i==2?12:16);
      int row=i+part+(i>2?1:0)+(i>3?1:0);
      var skill=h with{Shape="box",Width=width[i],Length=length[i],Y=i==2&&part==1?-.2:i==3?-.5:-.4,
        Kind="slash",NoInfusion=true,Element="cryo",Halt=part>0?0:i==3?1.8:h.Halt,Factor=part>0?0:.01};
      var power=g.Op("multiply",TalentBy(g,1,row,"七相一闪普攻倍率"),g.Get(VoidNormal),"计入起手时的死河渡刻");
      var shot=ActionHit(g,"七相一闪 · "+title+(i==3?" · 第 "+(part+1)+" 击":""),skill,"normal","强化普攻",rate:power);
      if(i is 2 or 4){
        var ready=AllTrue(g,Is(g,VoidC6),g.Op("not",Has(g,VoidSixGate)),g.Op("gt",VoidCount(g,true),g.Const(0)));
        var extra=ChainParts(g,VoidPop(g),HaltStatus(g,VoidSixGate,14),SeverBlows(g,false));
        FirstResponse(g,shot,If(g,ready,"三、五段各消耗一层至源",extra));
      }
      var timer=g.Timer(at,"七相一闪 · 第 "+(part+1)+" 击",shot,"independentCharacter");
      if(i==0)g.Data(g.Choose(g.Op("gt",g.Query("normalState"),g.Const(0)),g.Const(10),g.Const(12),"连续普攻省去两帧"),timer,"delay");
      return timer;
    }
    var enhanced=i==3?Steps(g,Swing(0),Swing(1)):Swing(j);
    If(g,Has(g,VoidFlash),"七相一闪强化普攻",enhanced,plain);
  }
  BlueprintNode VoidSlash(SkillCanvas g,HitData h,int i,BlueprintNode plain){
    BlueprintNode Swing(int j){
      int at=28+9*j;
      var spec=h with{Delay=at,Snapshot=at,Element="cryo",NoInfusion=true,Width=3.3,Center="owner"};
      var hit=ActionHit(g,"七相一闪 · 重击第 "+(j+1)+" 击",spec,"charge","强化重击",rate:TalentBy(g,1,7+j,"强化重击倍率"),keepCallbacks:true);
      g.Respond(hit,"contact",g.Add(VoidGather,1));
      return hit;
    }
    return If(g,VoidBladeMode(g),"衔接三段强化重击",i==0?Swing(0):Steps(g,Swing(1),Swing(2)),plain);
  }
}
