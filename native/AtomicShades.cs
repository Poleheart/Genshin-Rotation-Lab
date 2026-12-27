namespace Rotation;

sealed partial class AtomicActors {
  void Performance(SkillCanvas g){
    var early=g.Op("not",g.Op("eq",Param(g,"early_cancel","取消本体第二击","1 主动省略本体第二击和六命终幕，0 正常释放。"),g.Const(0)));
    var check=g.Test(PhantasmPossible(g),"前摇结束仍能发动");
    var pay=Steps(g,g.Cmd("skillConsumeDew","消耗一枚草露",fallback:1),AbsorbSeed(g));
    var timers=new List<BlueprintNode>{check,PhaseMark(g,"幻戏","幻戏"),g.Add(Mirage,-1),g.Write(StartMastery,g.Query("em")),
      g.Timer(9,"发动后第 9 帧才消耗草露",pay,"character")};
    var labels=new[]{"本体第一击","虚影第一击","虚影第二击","本体第二击","虚影第三击","六命 · 终幕"};
    var at=new[]{10,29,37,61,61,106};
    for(int i=0;i<6;i++){
      var title="幻戏 · "+labels[i];string k="hit"+i;
      var child=g.Group(k,title);
      if(i==3)If(child,Is(child,FinalShade),"六命转化为月绽放伤害",ShadeHit(child,i,title,true),ShadeHit(child,i,title,false));
      else ShadeHit(child,i,title,i!=0);
      var timer=g.Timer(at[i],title,g.Invoke(k),i==3?"owner":"independent",i==3?SecondBlow:"");
      timers.Add(timer);
    }
    var second=If(g,g.Op("not",early),"保留本体第二击",timers[^3]);
    var finale=If(g,g.Op("and",Is(g,FinalShade),g.Op("not",early)),"六命且未主动取消",timers[^1]);
    var tail=Seq(g,second,Steps(g,timers[^2],finale),"本体第二击与虚影第三击同帧");
    g.Chain([..timers.Take(timers.Count-3),tail]);
  }
  BlueprintNode ShadeHit(SkillCanvas g,int i,string title,bool lunar){
    var radii=new[]{1,3.3,3.3,2.75,4,4.5};var y=new[]{1,1,1,2.75,2.75,3.15};
    var rows=new[]{2,6,7,4,8,8};
    BlueprintNode RatioAt(int j,string name){
      var r=Ratio(g,1,j,name);g.Data(g.Query("rankSkill"),r,"level");return r;
    }
    var veil=g.Op("add",g.Const(1),Scale(g,VeilCount(g),.08),"每层伪秘之帷提高 8%");
    var mult=lunar&&i==3?g.Const(.85):i==5?g.Const(1.2):RatioAt(rows[i],lunar?"虚影精通倍率":"本体攻击倍率");
    if(lunar)mult=g.Op("add",mult,g.Choose(Is(g,ShadeBonus),g.Const(.6),g.Const(0)),"一命 · 额外的虚影精通倍率");
    BlueprintNode flat=null;
    if(i is 0 or 3){
      var em=g.Op("multiply",g.Get(StartMastery),RatioAt(rows[i]+1,"本体精通倍率"),"发动时精通提供的附加值");
      flat=g.Op("multiply",em,veil,"伪秘之帷提高附加值");
    }
    int delay=i==5?1:0;
    var h=Spell(1,rows[i],"dendro",radii[i],delay,0,units:lunar?0:1,snapshot:delay,kind:"none") with{
      X=i==1?.3:i==2?-.3:0,Y=y[i],Factor=.01,Halt=i==0?3.6:i is 3 or 4?4.8:0,
      Scaling=lunar?"em":null,IgnoreDefense=lunar?1:0
    };
    return ActionHit(g,title,h,lunar?"lunarbloom":"charge",lunar?"月绽放":"重击",flat:flat,rate:g.Op("multiply",mult,veil,"命中时伪秘之帷提高倍率"));
  }
}
