namespace Rotation;

partial class MainWin {
 sealed partial class InteractivePane {
  // The snapshot is authoritative. Polling the combat queue to paint a button
  // would emit failed-input events and can affect the recorded rotation.
  readonly record struct HudResources(int Charges,int Capacity,int NextCharge,int BurstCD,
   string Resource,double Value,double Limit,double Cost,bool IgnoreEnergy,bool Fallen,
   string SkillBlock,string BurstBlock,string SkillName){
   internal string Stock=>Capacity>0?$"{Charges} / {Capacity} 次":$"剩 {Charges} 次";
   internal string Amount=>Limit>0?$"{Number(Value)} / {Number(Limit)}":Number(Value);
   internal double Ratio=>Limit>0?Math.Clamp(Value/Limit,0,1):0;
   internal string Energy=>Resource+"  "+Amount;
   internal string Gate=>IgnoreEnergy?(Resource=="能量"?"忽略能量":"免资源限制"):
    Cost==Limit?"":Cost==0?"无需"+Resource:"需 "+Number(Cost);
   static string Number(double n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
   internal static HudResources Read(J unit,bool ignore){
    var v=unit.At(17) as Obj;
    int count=Math.Max(0,(v?["charges"]??unit.At(6)).I());
    int capacity=v?["maxCharges"].I()??0;
    int next=Math.Max(0,(v?["nextCharge"]??unit.At(4)).I());
    int cd=Math.Max(0,(v?["burstCD"]??unit.At(5)).I());
    string resource=v?["resource"].Str()??"";
    if(resource=="")resource="能量";
    double value=(v?["value"]??unit.At(2)).D(),limit=(v?["limit"]??unit.At(3)).D();
    double cost=v?["burstCost"].D(limit)??limit;
    if(v?["ignoreEnergy"] is {} flag)ignore=flag.Yes();
    bool fallen=unit.At(15)?["无法战斗"].I()==1;
    string skill=v?["skillBlock"].Str()??"",burst=v?["burstBlock"].Str()??"";
    // Pre-HUD builds lack both capacity and the actor's individual lock.
    // Retain the actual remaining count without manufacturing a denominator.
    if(v==null){
     if(count==0&&next>0)skill="战技冷却中";
     if(cd>0)burst="爆发冷却中";
     else if(!ignore&&value<cost)burst="元素能量不足";
    }
    if(unit==null)skill=burst="无队员数据";
    if(fallen)skill=burst="无法战斗";
    return new(count,capacity,next,cd,resource,value,limit,cost,ignore,fallen,skill,burst,v?["skillName"].Str()??"");
   }
  }
  // Round upwards so that even the last frame never reads as zero seconds.
  static string HudSeconds(int frames)=>((frames+5)/6/10d).ToString("0.0",CultureInfo.InvariantCulture)+" 秒";
  static string HudLock(J ready){
   if(ready==null)return "";
   string why=ready["block"].Str();
   int frames=ready["frames"].I();
   return why!=""&&frames>0?why+" "+HudSeconds(frames):why;
  }
  readonly record struct ButtonHint(string Label,string Detail,string Color);
  static ButtonHint DescribeButton(HudResources v,bool skill,J ready,bool onField){
   int frames=skill?v.NextCharge:v.BurstCD;
   string block=skill?v.SkillBlock:v.BurstBlock;
   string delay=frames>0?HudSeconds(frames):"";
   string detail="";
   if(delay!=""){
    if(skill&&v.Charges>0&&block!="战技冷却中")detail=delay+"后恢复 1 次";
    else detail="冷却 "+delay;
   }
   if(v.Fallen)return new("无法战斗","","#FF9785");
   if(block is "战技冷却中" or "爆发冷却中"&&detail!=""){
    if(!skill&&!v.IgnoreEnergy&&v.Value<v.Cost)return new(detail,v.Resource+"不足",Gold);
    return new(detail,"",Gold);
   }
   if(block!="")return new(block,detail,Gold);
   if(HudLock(ready) is {Length:>0} reason)return new(reason,detail,Gold);
   if(!onField)return new("需先切换",detail,Blue);
   return new(skill?"可用":"就绪",detail,Green);
  }
  static string ReceiptLabel(string status)=>status switch{
    "requested"=>"请求","queued"=>"入队","waiting"=>"等待","executed"=>"施放","noop"=>"忽略",
    "expired"=>"已过期","swap"=>"自动切换","rejected"=>"未执行",_=>status};
 }
}
