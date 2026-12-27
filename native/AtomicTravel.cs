namespace Rotation;

// Travel and attack size are separate controls. Unmeasured horizontal
// projections stay opt-in. Defaults below are estimates, not game constants.
static class TravelOptions {
  internal sealed record Entry(int Default,int Max,string Detail,int Reach=0);
  internal static readonly Dictionary<string,Entry> Skills=new(){
    ["alhaitham"]=new(0,1000,"共相·理式摹写触敌停下。长按可偏转，按落点判定命中。"),
    ["chiori"]=new(1000,1000,"点按最多 1000 厘米，长按最多 600 厘米。接触即停，在落点召唤袖。织锦仅换人。"),
    ["varka"]=new(0,2000,"烈风终坠点按基础距离。长按 1 至 60 帧按比例增加，至多翻倍且不超过 2000 厘米。四风将起不移动。"),
    ["arlecchino"]=new(0,1200,"万相化灰起手攻击保留在原地，随后接近目标，在落点切斩。"),
    ["rosaria"]=new(600,1000,"噬罪的告解闪现上限。目标超距不闪现。距离不足以绕背或不能绕背时停在近侧。0 沿用原地判定。"),
    ["gaming"]=new(0,1000,"瑞兽登高楼前扑，触敌停止。扑空不能接踏云献瑞。"),
    ["xianyun"]=new(0,1000,"步天梯可逐段指定水平距离。每轮对同一敌人只造成一次步天梯伤害。"),
    ["lanyan"]=new(1200,1200,"点按最多 1000 厘米，长按最多 1200 厘米。撞到敌人后才能反弹投环。前冲填 0 沿用原地 5 米判定。"),
    ["xilonen"]=new(0,1000,"进入刃轮巡猎时移动至接触点。结束夜魂加持不位移。"),
    ["wriothesley"]=new(0,800,"向前接敌，最多 15 帧。提前接爆发会中断。"),
    ["valeriy"]=new(0,1000,"举盾前冲，接触敌人即停。以战技命中时的位置为中心。"),
    ["sayu"]=new(0,800,"仅点按短滚，长按和短暂长按不自动移动。"),
    ["xiao"]=new(700,1000,"风轮两立穿过目标。连续施放时重新转向。",700),
    ["cyno"]=new(0,1000,"仅常态战技突进。冥祭不位移。",600),
    ["iansan"]=new(0,1000,"仅电掣雷驰。后续踏击不自动移动。",600),
    ["varesa"]=new(0,1000,"仅点按冲撞。长按奔行、后续重击不自动移动。",600),
    ["clorinde"]=new(0,1000,"仅夜巡中再次施放的贯夜。",600),
    ["yelan"]=new(0,1200,"仅点按。正值按实际路径标记，0 仅检测指定的判定长度。长按沿用手填目标数。",600),
  };
  internal static readonly ActionArgument Backstab=new("nobehind",1,"1 仅正面，0 允许绕背。留空时暂按半径大于 2 米的大体型不可绕背估算。",Min:0,Max:1);
  internal static readonly ActionArgument Aim=new("aim_deg",45,"长按的水平瞄准偏角，正数顺时针，负数逆时针，范围 −180 至 180 度。默认沿当前朝向。",Min:-180,Max:180);
  internal static bool CanAim(string id)=>id is "alhaitham" or "chiori" or "varka" or "lanyan";
  internal static readonly ActionArgument Rebound=new("retreat_cm",200,"仅触敌后反弹。试验水平距离为 0 至 500 厘米，未标定时默认 0。",Min:0,Max:500);
  internal static readonly ActionArgument LeapHold=new("hold",30,"仅烈风终坠生效。0 点按，1 至 60 帧按蓄力时长增加腾跃距离和起手耗时。试验曲线，满蓄力为点按距离两倍。",Min:0,Max:60);
  internal static readonly ActionArgument GamingMiss=new("miss",1,"正距离按路径接触判定，原地默认腾跃。显式 0 模拟接触地形，1 强制扑空。",Min:0,Max:1);
  internal static readonly ActionArgument Marked=new("marked",1,"点按指定正位移时，默认标记全部沿途接触的敌人。原地和长按默认 1 名。填 0 至 128 限制标记人数，0 不标记。",Min:0,Max:128);
  internal static IEnumerable<ActionArgument> For(string id){
    if(id==null||!Skills.TryGetValue(id,out var entry))yield break;
    yield return Rush(id);
    if(CanAim(id))yield return Aim;
    if(entry.Reach>0)yield return Reach(id);
    switch(id){
      case "rosaria":yield return Backstab;break;
      case "lanyan":yield return Rebound;break;
      case "varka":yield return LeapHold;break;
      case "gaming":yield return GamingMiss;break;
      case "yelan":yield return Marked;break;
    }
  }
  // Let a copied, unmodified template keep its bounds and insertion sample.
  // Edited defaults, custom annotations and menus remain authoritative.
  internal static ActionArgument Match(string id,string key,int def,string hint){
    if(id==null||!Skills.TryGetValue(id,out var entry))return null;
    var expected=key switch{
      "rush_cm"=>entry.Default,"reach_cm"=>entry.Reach,"miss" or "nobehind" or "marked"=>-1,_=>0
    };
    return def==expected?For(id).FirstOrDefault(a=>a.Key==key&&a.Help==hint):null;
  }
  internal static ActionArgument Rush(string id){
    var spec=Skills[id];
    string preset=id switch{
      "chiori"=>"暂估点按 1000、长按 600",
      "lanyan"=>"暂估点按 1000、长按 1200",
      _ when spec.Default!=0=>"暂估 "+spec.Default,
      _=>"未标定，默认 0"
    };
    return new("rush_cm",spec.Default==0?300:spec.Default,spec.Detail+$" 试验距离 0 至 {spec.Max} 厘米，{preset}，填 0 原地施放。",Min:0,Max:spec.Max);
  }
  internal static ActionArgument Reach(string id){
    int cm=Skills[id].Reach;
    string scope=id=="yelan"?"仅点按且位移为 0 时的标记路径。":"从施放点向前判定，独立于角色落点。";
    return new("reach_cm",cm,scope+$"试验长度 1 至 2000 厘米，未标定时取 {cm}。",Min:1,Max:2000);
  }
}

sealed partial class AtomicActors {
  BlueprintNode RushMeters(SkillCanvas g){
    var spec=TravelOptions.Skills[id];
    var cm=Param(g,"rush_cm","突进基础位移（厘米）",TravelOptions.Rush(id).Help,spec.Default);
    return Metres(g,cm,spec.Max);
  }
  static BlueprintNode Metres(SkillCanvas g,BlueprintNode cm,int max,int min=0)=>
    g.Op("divide",g.Op("max",g.Const(min),g.Op("min",cm,g.Const(max))),g.Const(100),"限制距离并换算为米");
  BlueprintNode SweepReach(SkillCanvas g){
    var range=TravelOptions.Reach(id);
    return Metres(g,Param(g,range.Key,"前方判定长度（厘米）",range.Help,range.Example),2000,1);
  }
  static HitData Sweep(HitData h,double width,double length=6)=>h with{
    Shape="box",Center="player",Width=width,Length=length,X=0,Y=0,Single=false
  };
  static BlueprintNode AimAngle(SkillCanvas g){
    var a=TravelOptions.Aim;
    return g.Op("max",g.Const(-180),g.Op("min",Param(g,a.Key,"长按瞄准偏角",a.Help),g.Const(180)),"水平瞄准角度");
  }
  static BlueprintNode Segment(SkillCanvas g,string label,BlueprintNode distance,int frames,double stop=-1,int delay=0){
    var node=g.N("skillTravel",label,n=>{
      n.TravelFrames=frames;n.TravelDelay=delay;n.StopOnContact=stop>=0;n.TravelRadius=Math.Max(0,stop);
    });
    Target(g,node,"active");
    var front=new AtomicEffects(g);
    foreach(var axis in new[]{"x","y"}){
      var direction=front.ActiveStat("d"+axis,SharedNodes.Properties["d"+axis]);
      g.Data(g.Op("multiply",distance,direction),node,axis);
    }
    return node;
  }
  BlueprintNode Rush(SkillCanvas g,int frames,double stop=-1,int delay=0,BlueprintNode amount=null,BlueprintNode angle=null,BlueprintNode wait=null){
    var distance=amount??RushMeters(g);
    var move=Segment(g,stop<0?"沿朝向移动":"移动至首次接触",distance,frames,stop,delay);
    if(angle!=null)g.Data(angle,move,"travelAngle");
    if(wait!=null)g.Data(wait,move,"travelDelay");
    return If(g,AllTrue(g,HasFront(g),g.Op("gt",distance,g.Const(0))),"开始战技位移",move);
  }
}
