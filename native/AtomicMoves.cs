namespace Rotation;

sealed partial class AtomicActors {
  static readonly Lazy<Dictionary<string,Dictionary<string,StepData>>> additions=new(()=>{
    using var data=typeof(AtomicActors).Assembly.GetManifestResourceStream("Rotation.AtomicMoves.json");
    return JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,StepData>>>(data);
  });
  static readonly Lazy<J> dashGroups=new(()=>{
    using var stream=typeof(AtomicActors).Assembly.GetManifestResourceStream("Rotation.LowPlungeDash.json");
    return J.Parse(stream);
  });
  static J DashGroup(string key)=>dashGroups.Value[AtomicGrowth.PolearmBody(key)];
  internal static string PolearmScope(string key,int landing){
    var group=DashGroup(key);
    if(group==null)return "";
    string role=group["name"].Str();
    if(group["after"]==null)return $"{role}长柄尚无同条件单点复测，低空下落接冲刺保留原时序。";
    int after=group["after"].I();
    string source=group["samples"]?[key]!=null?"参与分组测算":"同体型推算";
    string state=key switch{
      "kachina"=>"未搭乘时","lohen"=>"未进入奇谋时","cyno" or "xiao" or "raidenshogun"=>"未开爆发时","hutao"=>"未进入彼岸蝶舞时",_=>"常态"
    };
    if(group["samples"].AsObject().Count==1)source+="，仅一人录像";
    return $"{role}长柄（{source}）。{state}低空下落接冲刺暂取落地后 {after} 帧，起手后 {landing+after} 帧。最早稳定时点待核。";
  }
  static string AdditionalScope(string key){
    if(!additions.Value.TryGetValue(key,out var extra))return "";
    string label="";
    if(extra.ContainsKey("first"))label+="普攻起手随衔接状态变化。";
    if(extra.ContainsKey("aim1"))label+=ArrowScope(key,extra.ContainsKey("aim2"));
    if(extra.ContainsKey("charge"))label+="常规重击。";
    if(extra.ContainsKey("low_plunge"))label+="高空与低空下落。";
    if(extra.TryGetValue("charge",out var charge)&&charge.Origin=="estimated")
      label+="重击按独立天赋倍率、参考双手剑时序计算，间隔与范围待测。";
    if(extra.TryGetValue("low_plunge",out var low))label+=PolearmScope(key,low.Hits[^1].Delay);
    foreach(var (slot,p) in extra.Where(x=>x.Key.EndsWith("_plunge")&&x.Value.Origin=="estimated")){
      if(slot=="low_plunge"&&DashGroup(key)?["after"]!=null)
        label+="落地时间、其他衔接和范围仍为估算。";
      else label+=ActorLibrary.SlotName(slot)+"使用独立倍率，同武器动作帧和范围为估算。";
    }
    return label;
  }
  void AdditionalMoves(J pkg){
    if(!additions.Value.TryGetValue(id,out var extra))return;
    if(extra.ContainsKey("aim1"))AimAction(pkg,extra);
    foreach(var (slot,step) in extra){
      if(slot.StartsWith("aim"))continue;
      if(slot=="first")continue;
      if(slot=="charge"){if(id=="anastasya")AimAction(pkg,extra,"charge");else if(id=="columbina")MoonCleanse(pkg);else ChargeAction(pkg,step);continue;}
      bool high=slot=="high_plunge";
      if(id=="mavuika"){RidePlunge(pkg,slot,step,high);continue;}
      if(id=="xilonen"&&high){RollerPlunge(pkg,step);continue;}
      string name=high?"高空下落攻击":"低空下落攻击";
      var root=new SkillCanvas(Title(0)+" · "+name);
      if(FlameTraveler)root.Resource(FlameC6,1);
      if(IceTraveler)ShardVars(root);
      if(id=="zhongli")FlagInputs(root,SteleGold);
      if(id=="alhaitham")MirrorInputs(root,true);
      var timing=id=="cyno"?PactMotion(root,step,high?-3:-2):id=="raidenshogun"?ShogunMotion(root,step,slot):root.Motion(step.Queue,new(step.Frames));timing.Timing.RequireAir=true;
      if(!high&&id=="kachina"){
        root.Resource(DrillRide,1);
        root.Data(root.Choose(Is(root,DrillRide),root.Const(75),root.Const(step.Frames["dash"]),"搭乘时保留原估算冲刺帧"),timing,"after_dash");
      }
      if(high&&id=="kaedeharakazuha")MapleFall(root,timing,step);
      if(id=="xiao")MaskFall(root,timing,step,high);
      if(id=="hutao")ButterflyFall(root,timing,step,high);
      if(id=="flins")root.Data(root.Op("not",Has(root,Lantern),null,"幽焰显迹期间无法下落攻击"),timing,"canStart");
      if(id=="danica")root.Data(root.Op("not",InTime(root,Anchor)),timing,"canStart");
      if(id=="xianyun"){CraneFall(pkg,slot,root,timing,step,high);continue;}
      if(id=="gaming"){LionFall(pkg,slot,root,timing,step,high);continue;}
      if(!high&&id=="chiori"){SilkInputs(root);root.Wire(root.Entry("下落起手触发裁锦","begin"),Tailor(root));}
      if(id=="arlecchino")FlagInputs(root,"红死之宴");
      if(id=="kinich")root.Data(root.Op("not",Night(root)),timing,"canStart");
      if(id=="xilonen")root.Data(root.Op("not",CanSkate(root)),timing,"canStart");
      bool special=id=="alhaitham"&&!high;
      if(special)RisingMotion(root,timing,step);
      if((id=="venti"&&high)||(id=="chiori"&&!high)){
        var prior=root.Op("gt",root.Query("priorAction","skill"),root.Const(0));
        var held=root.Op("gt",root.Query("priorArg","hold"),root.Const(0));
        root.Data(root.Op("and",prior,held,"长按战技后直接下落"),timing,"airPass");
      }
      if(!high&&id=="ifa"){
        root.Data(Has(root,CareAir),timing,"airPass");
        root.Wire(root.Entry("使用下落窗口","begin"),Status(root,CareAir,0));
      }
      if(!high&&id=="wanderer"){
        root.Data(Has(root,SkyFall),timing,"airPass");
        root.Wire(root.Entry("使用下落窗口","begin"),Status(root,SkyFall,0));
      }
      if(!high&&id=="chasca"){
        root.Data(Has(root,SpiritFall),timing,"airPass");
        root.Wire(root.Entry("使用下落窗口","begin"),Status(root,SpiritFall,0));
      }
      if(id=="varesa")FieryPlunge(root,timing,step,high);
      if(step.Hits.Count==2){
      var collision=root.Cue("collision","下落期间",0,false,"fall","下落期间");
      var hit=id=="xiao"?MaskFallHit(collision,step.Hits[0],high,true,"下落期间伤害"):ActionHit(collision,"下落期间伤害",step.Hits[0],"plunge","下落期间");
      if(id=="arlecchino")hit=MasqueMelee(collision,step.Hits[0],"plunge",hit,"下落期间伤害");
      if(id=="cyno")hit=PactPlunge(collision,step.Hits[0],hit,high,true);
      if(id=="raidenshogun")hit=ShogunPlunge(collision,step.Hits[0],hit,high,true);
      if(high&&id=="kaedeharakazuha")hit=MapleFallHit(collision,step.Hits[0],hit,true);
      if(IceTraveler)ShardMelee(collision,hit,step.Hits[0],"plunge");
      var pass=Param(collision,"collision","下落期间碰撞","0 仅坠地冲击，1 在下落期间额外判定一次碰撞");
      var allowed=collision.Op("gt",pass,collision.Const(0),"开启碰撞");
      if(special)allowed=collision.Op("and",allowed,collision.Op("not",Is(collision,Rising)),"常规下落碰撞");
      If(collision,allowed,"下落期间判定",hit);
      }
      var land=root.Cue("impact","坠地冲击",0,false,"land","坠地冲击");
      var normal=id=="varesa"?FieryImpact(land,step.Hits[^1],high,name):id=="xiao"?MaskFallHit(land,step.Hits[^1],high,false,name+" · 坠地冲击"):ActionHit(land,name+" · 坠地冲击",step.Hits[^1],"plunge",name);
      if(id=="arlecchino")MasqueMelee(land,step.Hits[^1],"plunge",normal,name);
      if(id=="cyno")PactPlunge(land,step.Hits[^1],normal,high,false);
      if(id=="raidenshogun")ShogunPlunge(land,step.Hits[^1],normal,high,false);
      if(high&&id=="kaedeharakazuha")MapleFallHit(land,step.Hits[^1],normal,false);
      if(IceTraveler)ShardMelee(land,normal,step.Hits[^1],"plunge");
      if(special)RisingLand(land,step.Hits[^1],normal);
      Install(pkg,slot,root,step);
    }
  }
  static void Install(J pkg,string slot,SkillCanvas root,StepData step){
    var move=pkg["actor"]["moves"][slot];
    move["growth"]=0;move["ratio"]=0;move["units"]=0;move["pending"]=true;
    Bind(pkg,slot,root,step.Length,elemental:step.Hits[0].Element!="physical");
  }
}
