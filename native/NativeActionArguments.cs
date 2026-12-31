namespace Rotation;

static partial class ActionArguments {
  // Keep hand-written options for abilities with nonstandard actions or
  // constellation gates. Ordinary moves use the native declaration list.
  internal static List<ActionArgument> Native(J card,string member,string key,int cons){
    var options=BuiltIn(member,key,cons);
    if(options.Count==0&&card?["argumentKeys"]?[key] is Obj declared)foreach(var (name,label) in declared){
      if(!ValidKey(name))continue;
      if(name=="c6_travel"&&cons<6||name is "bunny" or "c2_travel"&&cons<2||name=="extend"&&cons<6)continue;
      options.Add(Option(member,key,name,label.Str()));
    }
    if(key=="skill")foreach(var arg in TravelOptions.For(member)){
      options.RemoveAll(item=>item.Key==arg.Key);
      options.Add(arg);
    }
    if(key=="walk")IncludeOrbit(options);
    return options;
  }
  static ActionArgument Toggle(string key,string hint)=>new(key,1,hint,Min:0,Max:1);
  static ActionArgument Flight(int n=10,string hint="从发射到命中的飞行帧数。留空沿用动作默认值。")=>new("travel",n,hint,Min:0);
  static List<ActionArgument> CombatOptions(string member,string key,int cons){
    if(member is "aethergeo" or "luminegeo"){
      if(key=="skill")return [Toggle("short_hold","1 短暂长按瞄准，0 点按。"),Toggle("no_meteorite","1 只造成伤害，不生成荒星。")];
      if(key=="burst")return [new("hits",4,"冲击波命中 0 至 4 次，每道相隔 15 帧。",Min:0,Max:4),
        new("construct_limit",4,"至多生成 0 至 4 座岩嶂。",Min:0,Max:4)];
    }
    if(key=="skill"&&member is "aetherelectro" or "lumineelectro")return [
      new("hits",3,"雷影剑对主目标命中 0 至 3 次，默认 1。",Min:0,Max:3),
      new("max_amulets",cons>=1?3:2,"拾取丰穰勾玉的数量上限。0 放弃拾取，第一命之座前至多两枚，解锁后至多三枚。",Min:0,Max:3),
      new("amulet_delay",107,"从起手计算，最早第 107 帧由前台角色拾取。",Min:0)];
    if(key=="skill"&&member is "aetherhydro" or "luminehydro")return [
      Toggle("hold","1 长按至满 22 枚露滴，优先于指定数量。"),
      new("hold_ticks",5,"1 至 22 指定露滴数，每增加一枚延长 15 帧。0 沿用点按或长按设置。",Min:0,Max:22),
      Flight(6,"长按时每枚露滴的额外飞行帧数，默认 6。")];
    if(key=="skill"&&member is "aetherpyro" or "luminepyro")return [
      Toggle("hold","0 点按唤出焰烈之槛，1 长按唤出灼火之槛。")];
    if(member is "aethercryo" or "luminecryo"){
      if(key=="skill")return [Flight(9,"冰晶发射后的飞行帧数，默认 9。")];
      if(key=="burst")return [Flight(6,"投矛首击的飞行帧数，默认 6。")];
    }
    if(member=="sandrone"&&key=="charge")return [
      new("beams",3,cons>0?"冷凝射线段数，第一命之座后 1 至 6 段。":"冷凝射线段数，1 至 3 段。",Exclusive:"channel",Min:1,Max:cons>0?6:3),
      new("frames",60,"按持续帧数结束，与段数二选一。",Exclusive:"channel",Min:1,Max:10800)];
    if(member=="neuvillette"&&key=="charge")return [
      Toggle("spin","1 转圈扫射，按周围 15 米圆形近似。0 沿原方向施放。"),Toggle("short","1 不蓄满，改为普通重击。"),
      new("ticks",3,"指定衡平推裁在第几段后取消，后接战技、爆发、冲刺或跳跃。",Min:1)];
    if(member=="nefer"&&key=="charge")return [
      new("hold",60,"有草露时直接发动幻戏。0 立即释放，留空最多等待 150 帧。",Min:0,Max:150),
      Toggle("early_cancel","1 主动省略本体第二击和六命终幕。"),
      Toggle("continue_hold","录像试验。仅在攻击键持续按住、上一招是战技且已有草露时用 1。假设本步的 20 帧蓄力与战技重合，保留战技接招限制。留空沿用常规时序。")];
    if(member=="beidou"&&key=="skill")return [
      new("counter",2,"按实际受击自动判定时留空或填 −1。填 0 至 2 指定反击档位。",Min:-1,Max:2),
      new("hold",60,"基础格挡之外的长按帧数，最多 180 帧。",Min:0,Max:180)];
    if(member=="gaming"&&key=="skill")return [
      TravelOptions.GamingMiss,
      new("man_chai_delay",92,"文仔从唤出到会合的帧数。",Min:0)];
    if(member=="ifa"){
      if(key=="skill")return [Toggle("hold","夜魂加持中，1 再次长按施放下落攻击，0 点按结束。"),Toggle("collision","1 计入下落期间伤害。")];
      if(key is "attack" or "charge")return [Flight(10,"秘药弹或普通攻击额外的飞行帧数。")];
    }
    if(member=="mavuika"&&key=="charge")return [
      new("buffered",15,"首段预输入 0 至 15 帧，根据上一动作缩短前摇。默认 15 帧。",Min:0,Max:15),
      new("hold",15,"从连续重击第二段起指定本段保持的帧数，最多一圈 45 帧。",Min:0),
      Toggle("final","1 直接进入终结斩。0 等待主目标下一次命中。")];
    return null;
  }

  static ActionArgument Hold(string member,string key){
    if(key=="aim"){
      if(member=="yoimiya")return new("hold",4,"0 不蓄力，1 火元素瞄准，2 至 4 追加一至三支焰硝矢。",Min:0,Max:4);
      if(member is "tighnari" or "lyney" or "ganyu" or "sigewinne" or "sethos")return new("hold",2,"0 不蓄力，1 一段蓄力，2 二段蓄力。",Min:0,Max:2);
      return new("hold",0,"0 立即射击，1 满蓄力。",Min:0,Max:1);
    }
    int frames=member switch{
      "chevreuse"=>301,"charlotte"=>809,"navia"=>241,"nahida"=>300,"kirara"=>600,
      "lynette"=>150,"lanyan"=>610,"skirk"=>184,_=>0
    };
    if(frames!=0)return new("hold",60,"0 点按，长按输入 1 至 "+frames+" 帧。",Min:0,Max:frames);
    if(member is "yunjin" or "sigewinne")return new("hold",2,"0 点按，1 一段蓄力，2 二段蓄力。",Min:0,Max:2);
    return Toggle("hold",member switch{
      "lisa"=>"1 长按消耗引雷，0 点按施加引雷。",
      "lauma"=>"1 长按，至少需要一枚草露或山月草露，最多消耗三枚。",
      "alhaitham"=>"1 长按，随后可接低空下落攻击。",
      "varesa"=>"1 进入突驰烈进，额外战技次数只可点按。",
      "shenhe"=>"1 长按赋予每名队员七枚冰翎，强化普通攻击、重击和下落攻击。",
      "eula"=>"1 长按，消耗冷酷之心并转化为冰涡之剑。",
      _=>"0 点按，1 长按。"
    });
  }
  static ActionArgument Option(string member,string key,string name,string label){
    ActionArgument Number(int n,string help,int? min=null,int? max=null)=>new(name,n,help,Min:min,Max:max);
    ActionArgument Flag(string help)=>Toggle(name,help);
    return name switch{
      "hold"=>Hold(member,key),
      "travel" when member=="diona"&&key=="skill"=>Flight(10,"从起手到首枚猫爪命中的帧数。默认 10，长按额外增加 24 帧。"),
      "travel"=>Flight(),
      "weakspot" or "hitWeakPoint"=>Flag("1 命中弱点，0 普通命中。"),
      "collision"=>Flag("1 计入下落期间伤害。"),
      "bunny"=>Flag("满蓄力箭改射最早的兔兔伯爵，箭矢不直接命中敌人。"),
      "c6_travel"=>Number(10,"第六命之座追加礼花术弹的飞行帧数。",0),
      "c2_travel"=>Number(10,"第二命之座治疗时发射的攻击飞行帧数。",0),
      "kindling_travel"=>Number(10,"二段蓄力追加的焰硝矢飞行帧数。",0),
      "wreath"=>Number(35,"从花筥箭抵达起算，默认 35 帧。",0),
      "wreath_weakspot"=>Flag("1 藏蕴花矢全部命中弱点，包含六命追加的花矢。"),
      "bullets"=>Number(6,"夜魂加持时装填 1 至 6 枚。六命快速装填触发时须为 6。",1,6),
      "rise"=>Number(15,"夜魂加持期间上升 1 至 120 帧。",1,120),
      "diagonal"=>Number(1,"0 垂直，1 斜上，2 视角朝上。地面上按普通跳跃处理。",0,2),
      "retreat_cm"=>Number(200,(member is "mona" or "diona"?"仅长按战技生效。":"")+"试验后退距离，0 至 500 厘米，默认 0，受移动速度影响。",0,500),
      "slide_cm" when member=="kamisatoayato"=>Number(200,"估算默认后退 200 厘米，受移动速度影响。填 0 原地施放。",0,1000),
      "slide_dir" when member=="kamisatoayato"=>new(name,0,"相对施放朝向，默认后退。水影留在起点。",MenuCatalog.SlideDirection),
      "slide_cm"=>Number(580,"默认按估算值 580 厘米移步，受移动速度影响。填 0 原地施放，最多 1000 厘米。",0,1000),
      "slide_dir"=>new(name,0,"相对施放时的朝向，默认后退。杀生樱留在施放起点。",MenuCatalog.SlideDirection),
      "rush_cm" when member=="shenhe"=>Number(300,"点按时试验前移 0 至 600 厘米，受移速影响，默认 0。长按不移步，伤害范围独立。",0,600),
      "rush_cm"=>Number(300,"试验参数。留空或 0 不位移，1 至 500 厘米沿朝向突进，受移动速度影响。",0,500),
      "aim_cm"=>Number(200,"沿前方指定目标位置，0 至 1500 厘米。",0,1500),
      "return_cm"=>Number(200,"从施放点沿朝向指定返回位置，0 至 1500 厘米。",0,1500),
      "hold_frames"=>Number(60,"瞄准 0 至 600 帧，放旗与冷却同步延后。",0,600),
      "miss"=>Flag("1 强制未接触并投掷烟雾弹。0 按路径判定。"),
      "sprint_frames"=>Number(60,"指定突驰烈进的持续帧数。长按时 0 持续至夜魂耗尽。",0),
      "prestack"=>Flag("1 第一段普攻接爆发时额外积累一层乱神之怪力。"),
      "ushihit"=>Number(2,"阿丑受到攻击的次数，最多 3 次，相隔至少 120 帧。",0,3),
      "ushiframe"=>Number(60,"阿丑首次受击的相对帧。0 随机，指定帧数时须给后续受击留出间隔。",0,359),
      "ushidmg"=>Number(1000,"每次受击扣除的阿丑耐久，填 0 只触发受击效果。",0),
      "bomb_delay"=>Number(30,"首枚冷冻炸弹间隔前的额外等待帧数。",0),
      "bomb_interval"=>Number(6,"冷冻炸弹引爆间隔帧数，含首枚。0 同帧引爆。",0),
      "bomblets"=>Number(2,"冷冻炸弹命中数，每枚可命中多个敌人。",0,6),
      "perfect" when member=="candace"=>Number(1,"留空或 −1 按长按受击自动判定。0 禁止，1 已解锁流羽交护时直接反击。",-1,1),
      "perfect" when member=="yunjin"=>Number(1,"留空或 −1 自动判定，点按前 12 帧、长按前 18 帧受击时触发。0 禁止，1 已解锁务守本真时直接反击。",-1,1),
      "perfect"=>Flag("1 精准格挡，按点按动作释放二段蓄力。"),
      "short_hold"=>Flag("1 冲撞一次后立刻翻正爪击，优先于长按。"),
      "hits" when member=="kirara"=>Number(2,"提前命中的猫草豆蔻数量，不超过实际生成数。",0),
      "mine_delay" when member=="kirara"=>Number(180,"提前命中帧，相对起手 34 至 800 帧。",34,800),
      "mine_delay"=>Number(210,"诡雷命中帧，相对战技起手。",0),
      "release"=>Number(0,"0 可在投出前转入元素爆发，默认 1。",0,1),
      "mine"=>Number(2,"诡雷命中数量，0 至 8。",0,8),
      "bounce"=>Number(1,"蹦蹦炸弹弹跳命中次数，0 至 3。",0,3),
      "extend"=>Number(10,"六命留空按击败和站位判定。0 至 10 指定延长秒数。",0,10),
      "no_limit"=>Flag("1 取消持续重击的总时间限制，仍需消耗体力。"),
      "final"=>Flag("1 直接施放终结斩。"),
      "early_cancel"=>Flag("1 提前回收，省略重击伤害，随后接冲刺或跳跃。"),
      "ticks"=>Number(2,"指定元素爆发第几段后提前结束。至少两段，后接冲刺、跳跃或换人。"),
      "recast" when member=="mavuika"=>Flag("1 在战技冷却期间切换诸火武装。"),
      "recast"=>Flag("1 重新定位奥兹，更新面板并保留剩余持续时间。"),
      "hold_nostele"=>Flag("1 长按地心，只生成护盾。"),
      "nobehind"=>Flag("1 无法从背后命中。"),
      "glide_cancel"=>Flag("1 用滑翔取消后摇，无法直接接乱岚拨止。"),
      "illusion_delay"=>new(name,60,"默认从第 35 帧起探测附近敌人，最迟第 360 帧破裂。填 35 至 360 指定破裂帧，0 恢复自动。",Min:35,Max:360,AllowZero:true),
      "illusion_range_cm"=>Number(350,"自动破裂时的探测半径，单位厘米。默认暂取 350，使用敌人中心判断，不改变实际伤害范围。",1,1000),
      "jade"=>Number(6,"本体发射的宝石数量，0 至 6。",0,6),
      "screen"=>Number(6,"璇玑屏存在时额外发射的宝石数量。",0,6),
      "noscreen"=>Flag("1 战技命中但下一帧移除璇玑屏。"),
      "man_chai_delay"=>Number(92,"文仔从唤出到会合的帧数。",0),
      "a4_delay"=>Number(60,"锅巴消失后拾取辣椒的延迟帧数，负数不拾取。",null,600),
      "vivid_travel"=>Number(10,"彩练术弹飞行帧数。",0),
      "skip_ticks"=>Number(1,"下一次攻击推迟的轮数，每轮 15 帧。",0),
      _=>Number(1,label)
    };
  }
}
