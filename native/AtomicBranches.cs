namespace Rotation;

// Authoring-time rules only. Copies own their motion, tables, commands and
// timeline tracks. No reference to the original simulator survives export.
sealed partial class AtomicActors {
  static string BranchScope(string key)=>key switch{
    "aetherdendro" or "luminedendro"=>"草灯莲受击附着、莲光幻变、水雷转化分次选敌、火转化引爆、蔓生的埜草逐秒叠层和六命元素增伤。",
    "gaming"=>"瑞兽登高躯、璨光激斗和文仔返场、踏云献瑞坠地扣血及持续回复、满血溢出增益。",
    "sayu"=>"点按、短按与指定长按帧数、风风轮每段产球判定和元素转化、二命舞踢加成、场上扩散治疗回能及不倒貉貉。",
    "eula"=>"冷酷之心、点按长按战技与逐目标冰涡之剑、残缺光降之剑、叠层引爆、切人提前引爆及四命低血判定。",
    "xianyun"=>"步天梯三段腾跃与冲击波、霜翎逐队员独立到期、竹星持续治疗、仙力助推八次与单体下落攻击增伤、六命免冷却。",
    "alyosha"=>"点按和长按提前松手、扇形展开及左右转向限制、弋猎印记逐敌施加和消耗、轰霆猎场与图加林、猎者之准和辉映·星超导。",
    "xinyan"=>"三级护盾按命中人数变化、每两秒火伤、二命额外脉冲、四命减物抗与六命重击转化。",
    "dori"=>"售后服务弹、利上加利面板快照、灯灵连接矩形与前台附着、治疗和回能、相连反应缩短冷却、灯灵炮与六命附魔。",
    "ororon"=>"宿灵球弹射、夜魂迸发与水雷命中计数、显象超感逐敌判定、灵相之印双人回能、超音灵眼及六命独立计时。",
    "lanyan"=>"凤缕随翦舞碰撞判定、普攻与战技接续、风盾转化与恢复、翦月环逐段弹射、精通转化、四命全队精通与六命追加次数。",
    "yoimiya"=>"焰硝矢的逐箭快照与产球、袖火百景图、队伍攻击力、琉金火光标记与引爆、六命追加箭。",
    "odette"=>"独舞倒影与柔板·破晓终奏的独立冷却、刷新续段、华彩转移、辉映转换、星烁追击、雪鹄之梦及擢升。",
    "nilou"=>"七域舞步共用三段计数，剑舞步与旋舞步交替、祷月、净天水环、金杯的丰馈与丰穰之核、双抗削减及永世流沔。",
    "kaveh"=>"画则巧施、繁绘隅穹与六命使范围内草原核提前到期，受击治疗、草附魔、攻击范围、增伤与精通叠层。",
    "beidou"=>"捉浪按实际受击或 counter 判档，hold 追加格挡帧。含自身雷附着、攻速、满档反击后重击起手 windup（暂估 15 帧）、斫雷快照、闪雷弹射、前台减伤与抗打断、受击后普攻、持续重击与终结斩的追加雷伤及减抗。",
    "aetherelectro" or "lumineelectro"=>"雷影剑命中数、勾玉拾取与回能、雷轰电转协同和强化落雷。",
    "albedo"=>"阳华造物、领域索敌、刹那之花、七朵生灭之花、快照和生灭计数。魔导秘仪含两枚瑰银、阳华损毁时接替、魔导角色增伤、后台清层、强化跳跃和无垢之土。起跳半径暂按 3 米。",
    "kujousara"=>"乌羽护持、后退、二命乌羽、雷砾、乌眼、御公仪与我界，锁定施放点，按爆炸后一帧的场上角色结算，月感电逐人判定。",
    "chiori"=>"量体裁衣、二段切人、袖与绢、双岩及造物、织锦协同、附魔与六命冷却。",
    "kaedeharakazuha"=>"千早振点按、长按与分重量牵引、滑翔取消、乱岚拨止与落地风穴、元素转化、风物之诗咏、精通领域与附魔。四命按施放方式回能，飞行探索除外。",
    "shikanoinheizou"=>"点按与长按勠心拳、扩散积累变格、正论、队友精通、逐目标聚风真眼、入场与回能。二命按重量区分牵引强度。",
    "thoma"=>"烈烧佑命护盾的替换与叠加上限、护盾强效、普攻协同、回能和全队增伤。一命只在本人的护盾保护其他场上角色受击时缩短冷却。",
    "yunjin"=>"点按、两段蓄力、按实际受击或 perfect 参数判定精准格挡、飞云旗阵逐人计次、队伍元素倍率、结晶提高防御与六命攻速。",
    "rosaria"=>"噬罪的告解背击与正面、冰枪延长、暴击率共享、普攻速度与伤害、暴击回能、物理减抗。",
    "chongyun"=>"重华叠霜领域、近战附魔和加速、切人、按新冷却减时、普攻末段冰刃、冰附着回能与四柄灵刃。重施保留旧阵位置及面板，各自追冰落剑。",
    "xiangling"=>"锅巴的快照、四次喷火、减火抗与辣椒拾取，末段油爆、旋火轮跟随前台逐帧碰撞与独立命中间隔，四命延长和六命全队火伤增益。",
    "faruzan"=>"疾风示现的蓄力、风压坍陷牵引与分目标回能，三角脉冲、祈风之赐和前台协同。",
    "gorou"=>"长按瞄准与放旗，旗帜与大将威仪互斥、按岩角色人数增益和抗打断、最近目标崩破、牵引晶片、延时治疗和冷却缩减。",
    "kukishinobu"=>"生命消耗下限、精通转化、草轮持续治疗、雷草标与草轮独立产球、半血延时、精通与免死独立冷却。",
    "diona"=>"猫爪点按长按、护盾时长与剩余量、启示反应追击、酒雾快照治疗与回能、半血增益和蓄力缩短。含护盾期间移动速度与进入冰气酒雾后的敌人攻击力降低。",
    "charlotte"=>"点按、提前松开和最大画幅、单次产球、逐目标标记、击败减冷却、临事场域与核实追疗、标记增伤和限次回能、聚焦跟拍。",
    "aloy"=>"冰尘弹与至多六枚冷冻炸弹，逐目标减攻，六帧线圈间隔，冰驰、战斗覆盖和强力攻击，含重施引爆。",
    "collei"=>"飞叶轮去程与回程可指定位置，新叶跟随前台，柯里安巴领域固定落点并检查重新进入，含后台充能、队友精通和迷你柯里安巴。",
    "layla"=>"安眠帷幕、新生晚星、飞星索敌、队友战技与星光弹补充、护盾强效和命座联动。",
    "keqing"=>"雷楔瞄准、限时再施放、地面瞬移与起终点伤害、按落点重击引爆、附魔、雷反应、产球和四类独立增益。",
    "bennett"=>"点按、两段蓄力、四命追加斩击、领域内免击飞和减冷却、治疗门槛、低生命充能与近战附魔。",
    "jean"=>"含风压剑逐帧蓄力与体力消耗、一命牵引加速、蒲公英进出伤害与治疗、附着扩散、减抗及离场后三次减伤。",
    "diluc"=>"永不休止减半重击消耗并将持续时间延长至八秒，逆焰之刃三段接续与独立时点、黎明火附魔、受击叠层、延时增伤与六命普攻续段。",
    "kaeya"=>"含霜袭逐目标治疗、冻结产球、冰棱自定义接触、击败延长、低血护盾与六命回能。",
    "venti"=>"高天之歌长短按与下落、绪风之拥的 20 秒上升气流（范围暂按长按 6 米）、瞄准分裂箭、风眼快照与逐次转化、同元素队友回能、风伤加成和逐敌减抗。风眼逐帧牵引。未完成魔女课业的二命击飞减抗用 airborne 指定落地前帧数，默认 0。颂时风若含飓风箭、增加爆发冷却及存续、追踪箭、风起之时及命座强化。",
    "klee"=>"蹦蹦炸弹的弹跳、诡雷和速切取消，轰轰火花六轮与退场爆炸，普攻提前出手、连环轰隆、减防、队友回能和火伤提升，含课业强化、三朵爆裂火花、嘭嘭轰击、三枚勋章和留场爆炸。",
    "razor"=>"雷之印积累与消耗、雷牙攻速与协同、魔导溢出落雷、提前退场按剩余帧线性返能、六命充能、雷抗和抗打断。雷牙每两秒对自身施加雷元素，离场停发。",
    "noelle"=>"护心铠的治疗与破裂伤害、后台救援、重击减耗和增伤、命中缩短冷却、大扫除攻防转化与范围。六命按实际击败延长，后台到期补满十秒，可用 extend 固定延长秒数。",
    "zhongli"=>"地心点按与长按、玉璋护盾、双岩脊独立快照与造物共鸣、护盾强效、减抗、六命治疗与天星逐目标石化。",
    "candace"=>"点按、长按、受击自动完成蓄力或 perfect 指定格挡，同步反击、收盾和冷却。含水附魔、普攻强化、切人水波、生命值提高与六命追加攻击。",
    "aino"=>"妙思捕手瞄准和地面牵引、固定水冷域选敌及满辉降水、前台协同、命中返能和反应强化。",
    "aetherpyro" or "luminepyro"=>"流火剑、前台协同与增伤、夜魂、反应回能、火噬和六命转化。可在角色配置开启古斯托特剧情战。",
    "aethercryo" or "luminecryo"=>"冰雾剑、栗烈寒星、寒辉、凝冰之刃、重击·冰凝、聚冰成锋、精通与星烁反应加成。",
    "danica"=>"准雷定锚、协同、心意、护持、锚击、荡除与净世卫仪。高命祝歌与护盾细节待核。",
    "anastasya"=>"慈爱与荣耀、圣冕、枪击、荣勋转移、双形态爆发、封存与解封、入场凯旋、三段裁灭和命座。",
    "durin"=>"战技二段、黑白双形态、龙焰按实际帧间隔攻击、分角色消耗、反应减抗与命座。",
    "citlali"=>"白曜护盾、伊兹帕帕、灵髑、夜魂加持和消耗、融化冻结减抗、星刃、宿灵之髑·黑星与秘律之数。",
    "linnea"=>"首次战技后再以战技或普通攻击投喂四次、露米三种形态、双锤与重锤、重新部署、减抗、治疗、月笼谐奏与命座。",
    "ineffa"=>"光流屏障、薇尔琪塔重新部署、雷暴云追加、参数重构、惩戒敕谕延时与击败引爆、月感电限时回能和追加攻击。",
    "yaemiko"=>"三座杀生樱的独立编号、等级、替换、启示、天狐霆雷与命座。按每座杀生樱安置位置独立探测，范围内无敌人时选取战斗物件。",
    "illuga"=>"点按、长按、夜莺之歌逐击消耗、水岩人数、队友增益与命座。附近已有或新建岩造物各补充五次，合计最多三件。",
    "vodyanitsa"=>"遥久之歌与唤春角笛、施放爆发时的状态判定、流荡风旋、领唱与重唱、双音及全队强化。",
    "escoffier"=>"逐目标水冰减抗、治疗与暴击回能、冷盘和特级冻霜芭菲。",
    "lisa"=>"苍雷独立引雷层、点按副目标传导、超载与超导范围引雷、长按消耗、重击、入场、抗打断、蔷薇的雷光快照、多重放电及减防。",
    "arlecchino"=>"血偿勒令、逐目标结清、回收上限、红死之宴、重击提前取消、厄月血火和仅接受厄月将升治疗、抗打断与全抗提升。",
    "yaoyao"=>"月桂抛掷型、三个弹跳型、移动投掷、低血量选人、范围治疗与独立持续治疗、回能及超厉害白玉萝卜。",
    "hutao"=>"彼岸蝶舞生命消耗和攻击转化、火附魔与产球、重击接续、逐目标血梅香、安神秘法、离场暴击与低血强化。",
    "aetheranemo" or "lumineanemo"=>"点按与逐段长按、回转的怒风牵引、眷护的和风减伤与抗打断、爆风、元素转化、风息激荡逐帧牵引与可调前进距离、回血与逐目标减抗。",
    "aethergeo" or "luminegeo"=>"星陨剑点按与瞄准、荒星生成与破碎、冲击波、分次保留岩嶂中心、一命暴击率与抗打断、四命按目标回能。",
    "lynette"=>"点按、长按、刺影征标与闪掠、一命牵引、治疗与四次生命消耗、流涌之刃、猫盒受击与转化、彩练术弹、协同增益、额外次数与风附魔。",
    "xiao"=>"傩面、周期耗血、退场、跳跃、两种高度与碰撞、风轮两立增伤、四命每 18 帧检查生命值、六命双目标恢复次数与免冷却窗口。",
    "mika"=>"点按穿透与长按破片、灵风、侦明、鹰翎分队员治疗、暴击叠层与命座。",
    "nahida"=>"所闻遍计点按与长按、蕴种印、灭净三业、摩耶之殿三种元素增益、前台精通、逐目标二命及六次业障除。",
    "mavuika"=>"战意积攒与消耗、焚曜之环、驰轮车换式、五段普攻、爆发增伤和联动攻击。连续重击、终结、预输入、冲刺与下落。按旋转相位逐个判定可被技能选取的物件，包括草原核、草灯莲、惊奇猫猫盒和旋转途中新生成的受击体。",
    "jahoda"=>"突进路径与烟雾弹、掠影追袭、秘藏瓶、猫猫球弹跳、协调器分别转化、协同治疗与月兆增益。",
    "zibai"=>"月转时隙、时隙浮光、灵驹飞踏、月涣华、满辉第四段、月结晶与月笼谐奏。",
    "skirk"=>"蛇之狡谋、七相一闪、虚境裂隙、长按、两种爆发、死河渡刻、至源与全队战技等级。",
    "navia"=>"逐目标晶弹判定、长按牵引、弹片消耗与返还、岩元素转化和礼炮支援。",
    "emilie"=>"柔灯之匣三阶变化、香韵、燃烧、余薰和命座。",
    "yumemizukimizuki"=>"梦浮行走与连续攻击、扩散增益、二十三夜待、谕示及点心拾取。点心按落点与接触距离拾取、独立到期。",
    _=>""
  };
  BlueprintNode BranchHit(SkillCanvas g,string note,HitData h,bool burst,int i){
    BlueprintNode rate=null,flat=null;
    if(id=="citlali"&&burst&&i==0)flat=OpalBonus(g,12);
    if(h.OtherRank)rate=TalentBy(g,1,h.Row,"战技独立倍率");
    if(id=="emilie"&&burst&&h.Attack=="burst")h=h with{Center="current"};
    var hit=ActionHit(g,note,h,h.Attack,ActorLibrary.SlotName(h.Attack=="skill"?"skill":"burst"),flat:flat,rate:rate,keepCallbacks:id=="emilie");
    if(id=="danica"&&burst&&i is 0 or 4){
      var extra=AnchorBlow(g,"净世卫仪 · 星超导",i==0?1:4,6,burst:true);
      return Steps(g,hit,If(g,Has(g,"polestar"),"处于极星辉域时追加",extra));
    }
    if(id=="emilie"&&burst&&h.Attack=="burst"){
      const string mark="香露 · 排除刚刚选中的敌人";
      var targets=EnemiesIn(g,"柔灯之匣附近的敌人",12,y:2.1);
      targets.WithoutStatus=mark;
      var label=g.Cmd("skillMarkEnemy","同一目标间隔",mark,configure:n=>{n.Duration=42;n.Hitlag=true;});
      g.Data(g.Choose(Is(g,AromaC4),g.Const(24),g.Const(42),"四命缩短同目标间隔"),label,"duration");
      Target(g,label,"current");
      var disk=g.N("draw","空闲时随机落点",n=>{n.Text="combatDisk";n.BoxW=.5;n.BoxL=12;});
      var forward=g.N("add","柔灯之匣前方偏移");g.Wire(disk,forward,"a","y");g.Data(g.Const(2.1),forward,"b");
      var miss=ActionHit(g,note,h with{Center="owner"},"burst","香露",offsetX:disk,offsetY:forward,keepCallbacks:true);
      foreach(var shot in new[]{hit,miss})AromaParticle(g,shot);
      PerfumeContact(g,hit);PerfumeContact(g,miss);
      return RandomPick(g,targets,"选择一名敌人",Steps(g,label,hit),Steps(g,disk,miss));
    }
    return hit;
  }
  void BranchStart(SkillCanvas root,bool burst,CastData cast){
    string title=Title(burst?2:1);
    SkillCanvas Cue(string key,string name,int at=0)=>root.Cue(key,name,at,true,"mechanics","状态与资源");
    BlueprintNode Amount(SkillCanvas g,string field,int row)=>
      g.Op("add",g.Op("multiply",g.Query(field),TalentBy(g,burst?2:1,row,"属性倍率")),TalentBy(g,burst?2:1,row+1,"固定量"),"合计");
    if(!burst){
      if(id=="gaming")LionRush(root);
      return;
    }
    switch(id){
      case "linnea":{
        var g=Cue("heal","治疗与持续效果");
        BlueprintNode Heal(string who,int row)=>g.Cmd("skillHealScaled",who=="team"?"全队治疗":"场上角色治疗",title,
          value:Amount(g,"def",row),configure:n=>n.Who=who);
        var after=PulseTask(g,"每秒治疗",60,60,12,Heal("active",2),true);
        g.Timer(96,"首次治疗",Steps(g,Heal("team",0),after),"independentCharacter");
        break;
      }
      case "mona":Omen(root);break;
    }
  }
}
