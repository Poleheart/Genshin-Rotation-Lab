namespace Rotation;

sealed partial class AtomicActors {
  static readonly int[] tideLength=[23,23,37,37,23,65],tideAfter=[10,11,32,33,22,65],tideAt=[8,6,16,7,7,4,20];
  static BlueprintNode TideNormalMotion(SkillCanvas g,StepData p,int i){
    int allow=tideAt[i==5?6:i];
    TimingForm melee=new(tideLength[i],allow,new(){
      ["attack"]=tideAfter[i],["aim"]=allow,["burst"]=allow,["dash"]=allow,["jump"]=allow,["skill"]=allow,["swap"]=allow
    });
    var mode=Has(g,TideMode);
    var motion=FormMotion(g,mode,new(p.Length,p.Queue,p.Frames),melee,true);
    if(i==0)g.Data(g.Choose(mode,g.Const(12),g.Const(9),"按形态选择剑雨延迟"),motion,"supportA");
    return motion;
  }
  BlueprintNode TideNormal(SkillCanvas g,int i,BlueprintNode ranged){
    BlueprintNode Strike(int index){
      double[] r=[1.8,1.8,2,2,2.2,2,2.2],y=[.8,.8,.6,.9,.6,.3,1.5],halt=[.03,.03,.06,.06,.06,.03,.12];
      double[] arc=[300,270,300,300,360,360,360];
      bool thrust=index==5;
      var h=Spell(1,index+1,"hydro",r[index],0,0,kind:thrust?"spear":"slash",icd:"normal") with{
        Shape=thrust?"box":arc[index]==360?"circle":"fan",Y=y[index],Angle=arc[index],Length=thrust?3.2:0,
        Factor=.01,Halt=halt[index]*60,Defense=true
      };
      var hit=ActionHit(g,"近战 · 第 "+(i+1)+" 段"+(i==5?" · 第 "+(index-4)+" 击":""),h,"normal","普通攻击",
        rate:TalentBy(g,1,index+1,"战技等级 · 近战普攻倍率"));
      MeleeContact(g,hit);
      return g.Timer(tideAt[index],"近战出手",hit,"independentCharacter");
    }
    var close=i==5?Steps(g,Strike(i),Strike(i+1)):Strike(i);
    return If(g,Has(g,TideMode),"近战普攻或弓箭射击",close,ranged);
  }
  void TideCharge(J pkg){
    pkg["actor"]["stamina"]=20;
    var g=new SkillCanvas("魔王武装 · 近战重击");
    var m=g.Motion(14,new(){["skill"]=29,["burst"]=29,["dash"]=14,["jump"]=15,["swap"]=52});
    m.Timing.ChargeMode="free";
    g.Data(g.Op("and",Has(g,TideMode),g.Op("gt",g.Query("priorAction","attack","上一动作为普通攻击"),g.Const(0)),"近战普攻后可重击"),m,"canStart");
    foreach(int i in new[]{0,1}){
      var label="重击 · 第 "+(i+1)+" 击";
      var shot=g.Cue("strike"+i,label,0,false,"hits","重击");
      int f=i==0?14:27;
      var weak=shot.Op("gt",Param(shot,"hitWeakPoint","命中弱点","1 表示近战重击命中弱点"),shot.Const(0));
      var hit=ActionHit(shot,label,Spell(1,8+i,"hydro",2.2,f,0,snapshot:f,kind:"slash",icd:"charge"),"charge",label,
        weak:weak,rate:TalentBy(shot,1,8+i,"战技等级 · 重击倍率"));
      MeleeContact(shot,hit);
    }
    Bind(pkg,"charge",g,55,elemental:true);
  }
}
