'use strict';
const maxPlanSeconds=600;
const {character:chars, weapon:weapons, artifact:sets, reactions}=DB;
const elements={electro:'雷',hydro:'水',pyro:'火',cryo:'冰',anemo:'风',dendro:'草',geo:'岩',physical:'物理'};
const types={POLE:'长柄武器',SWORD_ONE_HAND:'单手剑',CLAYMORE:'双手剑',BOW:'弓',CATALYST:'法器'};
const stats={hp:'生命值',atk:'攻击力',def:'防御力','hp%':'生命值 %','atk%':'攻击力 %','def%':'防御力 %',em:'元素精通',er:'元素充能效率 %',cr:'暴击率 %',cd:'暴击伤害 %',heal:'治疗加成 %'};
for(let [el,name] of Object.entries(elements))stats[el==='physical'?'phys%':el+'%']=name+(el==='physical'?'':'元素')+'伤害加成 %';
const subKeys=Object.keys(stats).slice(0,10), flat=['hp','atk','def','em'];
const isCircletSet=k=>typeof k==='string'&&k.startsWith('prayers')&&Object.hasOwn(sets,k);
const parts=['生之花','死之羽','时之沙','空之杯','理之冠'];
const common=['atk%','hp%','def%','em'];
const mains=[['hp'],['atk'],[...common,'er'],[...common,...Object.keys(stats).slice(11)],[...common,'cr','cd','heal']];
const maxMain={hp:4780,atk:311,'hp%':46.6,'atk%':46.6,'def%':58.3,em:187,er:51.8,cr:31.1,cd:62.2,heal:35.9,'phys%':58.3};
const actions={skill:['E','元素战技'],burst:['Q','元素爆发'],attack:['A','普通攻击'],charge:['Z','重击'],aim:['R','瞄准射击'],dash:['D','冲刺'],jump:['J','跳跃'],low_plunge:['P','低空下落攻击'],high_plunge:['HP','高空下落攻击'],walk:['W','步行'],returnpos:['回位','回到强制位移前的位置'],swap:['S','切换上场'],wait:['T','等待']};
const fav={POLE:'favoniuslance',SWORD_ONE_HAND:'favoniussword',CLAYMORE:'favoniusgreatsword',BOW:'favoniuswarbow',CATALYST:'favoniuscodex'};
const emblem='emblemofseveredfate';
function member(id,weapon=fav[chars[id].type],set=emblem,sand='atk%',cup=chars[id].el+'%',crown='cr',cons=0,refine=1){
  const main=['hp','atk',sand,cup,crown];
  const pieces=main.map((key,i)=>{
    const pool=[['cr',6.6],['cd',13.2],['er',11],['atk%',4.7],['em',21],['hp%',5.3]];
    return {set:i===4?'':set,main:key,value:maxMain[key]??46.6,subs:pool.filter(([s])=>s!==key).slice(0,4)};
  });
  return {id,weapon,level:90,cap:90,wl:90,wcap:90,refine,cons,talents:[9,9,9],hp:100,energy:-1,pieces,params:'',wp:''};
}
function step(who,key='skill',times=1,params=''){return {who,key,times,params}}
function preset(index=0){
  const cfg={version:1,title:'雷神国家队',duration:24,iterations:100,delay:12,cycles:1,ignore:false,hitlag:true,simulateDisplacement:true,particles:0,hurt:0,hurtEvery:3,hurtPoise:0,hurtElement:'physical',hurtEnemy:0,pullWeight:0,enemy:100,res:10,overrides:{},targets:1,radius:2,distance:2.4,freeze:0,script:'',custom:false};
  let seq;
  if(index===0){
    cfg.team=[member('raidenshogun','engulfinglightning',emblem,'er','electro%'),member('xingqiu','sacrificialsword',emblem,'atk%','hydro%','cr',6,5),member('bennett','sapwoodblade','noblesseoblige','er','hp%','heal',5),member('xiangling','thecatch',emblem,'em','pyro%','cr',6,5)];
    seq='0E 1Q 1A 1E 2Q 2E 3Q 3E 0Q 0A3 0Z 0A3 0Z 0A3 0Z 0A 0Z 2E 3A2';
  }else if(index===1){
    cfg.title='胡桃双水';cfg.duration=22;
    cfg.team=[member('zhongli','favoniuslance','tenacityofthemillelith','hp%','hp%','cr'),member('yelan','aquasimulacra',emblem,'er'),member('xingqiu','favoniussword',emblem,'atk%','hydro%','cr',6,5),member('hutao','staffofhoma','crimsonwitchofflames','hp%','pyro%','cr',1)];
    cfg.team[3].hp=45;
    seq='0H 1E 1Q 2Q 2A 2E 3E '+'3A 3Z 3D '.repeat(7)+'3A 3Z 3Q';
  }else if(index===2){
    cfg.title='草行久夜';cfg.duration=24;
    cfg.team=[member('nahida','athousandfloatingdreams','deepwoodmemories','em','dendro%'),member('xingqiu','favoniussword',emblem,'atk%','hydro%','cr',6,5),member('yelan','favoniuswarbow',emblem,'hp%'),member('kukishinobu','ironsting','gildeddreams','em','em','em',2)];
    seq='0E 0Q 1Q 1A 1E 2E 2Q 3E 0A4 0D 0A4 0E 0A4 0D 0A4 2E 0A4';
  }else if(index===5){
    cfg.title='星超导·极星辉域';cfg.duration=18;
    cfg.team=['kaeya','lisa','odette'].map(id=>member(id));
    seq='0E 1A5 0Q 1A5';
  }else if(index===6){
    cfg.title='星扩散·风旋';cfg.duration=10;
    cfg.team=['kaeya','sucrose','odette','vodyanitsa'].map(id=>member(id));
    seq='0E 1E 3E';
  }else if(index===4){
    cfg.title='奈芙尔月绽放';cfg.duration=22;
    cfg.team=[member('nefer','reliquaryoftruth','nightoftheskysunveiling','em','em','cr'),member('lauma','sacrificialfragments','silkenmoonsserenade','em','em','em'),member('columbina','prototypeamber','aubadeofmorningstarandmoon','hp%','hp%','cr'),member('baizhu','prototypeamber','deepwoodmemories','er','hp%','heal')];
    seq='2E 2Q 3E 3Q 1Q 1E 0E 0Z3 0E 0Z3 0Q';
  }else{
    cfg.title='单人测试';cfg.team=[member('kaeya')];cfg.duration=10;seq='0E 0Q 0A4';
  }
  cfg.steps=seq.split(' ').map(x=>step(+x[0],x[1]==='H'?'skill':Object.keys(actions).find(k=>actions[k][0]===x[1]),+x.slice(2)||1,x[1]==='H'?'hold=1':''));
  return cfg;
}
function totals(c,computeStats=true){
  const values={},counts={};
  for(let p of c.pieces){
    if(p.set)counts[p.set]=(counts[p.set]||0)+1;
    if(!computeStats)continue;
    const {rows}=require('./rolls.cjs').settlePiece(p,c.equipment?.[p.set]);
    for(const {key,value} of rows)values[key]=(values[key]||0)+value;
  }
  return {values,counts};
}
function checkMod(v,msg){if(!v)throw Error(msg)}
// Each equipped mod carries a versioned snapshot. No library lookup is
// needed when replaying a saved plan or evaluating optimizer candidates.
const modLevels=[1,20,40,50,60,70,80,90]
function equippedMod(c,key,kind){
  if(typeof key!=='string'||!key.startsWith('mod_'))return null
  const m=c.equipment?.[key]
  checkMod(/^mod_[0-9a-f]{32}$/.test(key)&&m?.id===key&&m.kind===kind&&m.spec?.id===key&&
    typeof m.name==='string'&&m.name.trim()&&Number.isInteger(m.revision)&&m.revision>0,'自定义装备缺少快照或编号不一致，请重新选择装备')
  if(kind==='weapon'){
    checkMod(m.type===chars[c.id].type,'自定义武器类型不匹配')
    if(m.curve){
      checkMod(Object.hasOwn(weapons,m.curve)&&weapons[m.curve].type===m.type,'找不到匹配的武器成长曲线')
    }else{
      for(const [a,size,min] of [[m.attack,8,1],[m.secondary,8,0],[m.ascension,7,0]])
        checkMod(Array.isArray(a)&&a.length===size&&a.every(x=>Number.isFinite(x)&&x>=min&&x<=100000),'自定义武器成长曲线无效')
      checkMod(!m.substat||Object.hasOwn(stats,m.substat),'自定义武器副属性无效')
    }
  }
  return m
}
function weaponStats(m,c){
  if(m.curve)return {curve:m.curve}
  const i=Math.max(1,modLevels.findIndex(n=>n>=c.wl))
  const t=(c.wl-modLevels[i-1])/(modLevels[i]-modLevels[i-1])
  const lerp=a=>a[i-1]+t*(a[i]-a[i-1])
  const baseAtk=lerp(m.attack)+m.ascension[modLevels.indexOf(c.wcap)-1]
  const substat=m.substat||''
  const substatValue=substat?lerp(m.secondary)/(['em','atk','hp','def'].includes(substat)?1:100):0
  return {baseAtk,substat,substatValue}
}
// Resolve each instance independently before handing ordinary expression trees to Go.
function boundSpec(m){
  const values=new Map()
  checkMod(Array.isArray(m.inputs??[]),'装备输入列表无效')
  for(const p of m.inputs??[]){
    checkMod(p&&typeof p.id==='string'&&p.id&&!values.has(p.id)&&['number','percent'].includes(p.unit)
      &&Number.isFinite(p.value),'装备公开参数无效')
    if(p.integer)checkMod(Number.isInteger(p.value)&&p.value>=p.min&&p.value<=p.max,'装备整数参数超出范围 '+p.name)
    values.set(p.id,p.unit==='percent'?p.value/100:p.value)
  }
  function bind(x){
    if(!x||typeof x!=='object')return x
    if(Object.hasOwn(x,'settingId')){
      checkMod(values.has(x.settingId),'缺少装备配置参数 '+x.settingId)
      return values.get(x.settingId)
    }
    if(Object.hasOwn(x,'inputId')){
      checkMod(values.has(x.inputId),'装备输入缺失，请更新节点组或重新选择装备')
      return {const:values.get(x.inputId)}
    }
    if(Array.isArray(x))return x.map(bind)
    return Object.fromEntries(Object.entries(x).map(([key,v])=>[key,bind(v)]))
  }
  const spec=bind(m.spec)
  for(const rule of spec.rules||[]){
    if(Array.isArray(rule.reactions))rule.reactions=rule.reactions.filter(x=>typeof x==='string'||x.enabled===1)
      .map(x=>typeof x==='string'?x:x.tag)
  }
  return spec
}
function equipmentItems(p,sourceMap,parameterSource){
  const items=[]
  for(const c of p.team){
    // New mounts carry stable, author-visible aliases. The fallback preserves
    // old equipment snapshots without rewriting their IDs or saved input data.
    const mounted=new Set()
    let instanceCount=0
    function appendGroups(groups,scope,pieces,parents=[],prefix='',address=[]){
      checkMod(Array.isArray(groups??[])&&(groups??[]).length<=128&&parents.length<=12,'装备节点组列表无效或超过 12 层')
      const local=new Map()
      for(const g of groups??[]){
        if(!g?.mount)continue
        checkMod(typeof g.mount==='string'&&/^[a-zA-Z_][a-zA-Z0-9_.-]{0,95}$/.test(g.mount)&&!local.has(g.mount),'挂载编号无效或同级重复 '+g.mount)
        local.set(g.mount,prefix+g.mount)
      }
      function qualify(x){
        if(!x||typeof x!=='object')return
        if(x.access&&local.has(x.access.host))x.access.host=local.get(x.access.host)
        if(Array.isArray(x.exports))for(const e of x.exports)if(local.has(e.client))e.client=local.get(e.client)
        for(const child of Object.values(x))qualify(child)
      }
      for(const [i,g] of (groups??[]).entries()){
        checkMod(g?.kind==='modifier'&&/^mod_[0-9a-f]{32}$/.test(g.id)&&g.spec?.id===g.id&&
          Number.isInteger(g.revision)&&g.revision>0&&typeof g.enabled==='boolean','装备节点组快照无效')
        checkMod(!parents.includes(g.id),'节点组循环引用 '+g.name+' · '+g.id)
        if(g.minPieces!=null){
          checkMod(Number.isInteger(g.minPieces)&&g.minPieces>=1&&g.minPieces<=5&&pieces>0&&parents.length===0,'套装件数门槛仅可设在套装或单件的首层挂载，范围 1 至 5 件')
          if(g.minPieces>pieces)continue
        }
        if(!g.enabled)continue
        checkMod(++instanceCount<=256,'单个角色的节点组实例超过 256 项')
        const spec=boundSpec(g)
        spec.id='group_'+scope+'_'+i+'_'+g.id
        spec.slot=scope
        if(g.mount){
          const alias=local.get(g.mount)
          checkMod(!mounted.has(alias),'当前角色的挂载编号重复 '+alias+'，请修改节点组挂载编号')
          mounted.add(alias)
          spec.mount=alias
          spec.id='instance_'+alias
        }else if(spec.exports?.length)throw Error('请为公开端口的节点组指定挂载编号 '+g.name)
        qualify(spec)
        const instance=parameterSource?[...address,g.mount||i,g.id]:null
        if(parameterSource)parameterSource(c,g,scope,instance)
        if(sourceMap)sourceMap.set(items.length,g)
        items.push({who:c.id,kind:'modifier',pieces,spec})
        if(g.modifiers?.length||g.modifiers!=null&&!Array.isArray(g.modifiers)){
          appendGroups(g.modifiers,scope,pieces,[...parents,g.id],(spec.mount||spec.id)+'.',instance)
        }
      }
    }
    if(c.avatar)appendPassives(c,items,appendGroups)
    const legacy=kind=>(p.blueprints||[]).find(x=>x.who===c.id&&x.kind===kind)
    const skill=legacy('character')
    if(skill)items.push(skill)
    const w=equippedMod(c,c.weapon,'weapon')
    if(w){
      if(parameterSource)parameterSource(c,w,'weapon',[])
      if(sourceMap)sourceMap.set(items.length,w)
      items.push({who:c.id,kind:'weapon',spec:{...boundSpec(w),weapon:weaponStats(w,c)}})
      appendGroups(w.modifiers,'weapon',0)
    }
    else if(c.weapon==='labblueprint'){
      checkMod(legacy('weapon'),'缺少临时武器蓝图，请重新装备')
      items.push(legacy('weapon'))
    }
    const {counts}=totals(c,false)
    for(const [key,pieces] of Object.entries(counts)){
      const set=equippedMod(c,key,'set')
      if(set){
        if(parameterSource)parameterSource(c,set,key,[])
        if(sourceMap)sourceMap.set(items.length,set)
        items.push({who:c.id,kind:'set',pieces,spec:boundSpec(set)})
        appendGroups(set.modifiers,key,pieces)
      }
      else if(key==='labblueprintset'&&pieces>=2){
        checkMod(legacy('set'),'缺少临时套装蓝图，请重新装备')
        items.push({...legacy('set'),pieces})
      }
    }
    c.pieces.forEach((pc,i)=>appendGroups(pc.modifiers,'piece'+i,counts[pc.set]||1))
  }
  return items
}

// The target table and the statistics arrays have fixed lengths. The first
// rows are the requested bosses. Each reinforcement action owns a distinct
// dormant row per boss, activated only by the running phase graph.
function enemySlots(p){
  const book=p.enemyBlueprint;
  if(book==null)return p.monster?.id===9?6:p.targets;
  const g=book.program;
  if(p.monster!=null)throw Error('敌人蓝图和原生敌人不能同时启用');
  if(g?.version!==1||typeof g.id!=='string'||!g.id||!g.name||!Number.isFinite(g.hp)||g.hp<1||g.hp>999999999||
     !Array.isArray(g.events)||g.events.length>64||g.events.some(e=>!Array.isArray(e?.actions)||e.actions.length>256))
    throw Error('敌人蓝图的版本、编号、生命值或阶段数据无效');
  if(book.source&&(book.source.kind!=='enemy'||book.source.id!==g.id||book.source.name!==g.name))
    throw Error('敌人蓝图与发布包不一致，请重新注册');
  if(g.scene!=null){
    const units=g.scene.units
    if(!Array.isArray(units)||!units.length||units.length>5||units.length!==p.targets)throw Error('遭遇的目标槽数量应与对象声明一致')
    if(p.dummyAuras?.some(a=>a.element))throw Error('遭遇不能同时启用木桩常驻附着')
    return units.length
  }
  const count=g.events.reduce((n,e)=>n+e.actions.filter(a=>a?.op==='reinforce').length,0);
  const waves=g.events.some(e=>e.actions.some(a=>a?.op==='spawn'));
  if(count>4)throw Error('每个首领最多预留 4 个增援位置');
  if(waves&&count)throw Error('同一首领不能混用一次性增援和循环增援');
  return p.targets*(waves?5:count+1);
}
function validate(p){
  const check=(v,s)=>{if(!v)throw Error(s)};
  const num=(v,l,h,n,int=true)=>check(Number.isFinite(v)&&v>=l&&v<=h&&(!int||Number.isInteger(v)),n+' 应为 '+l+' ～ '+h+(int?' 的整数':''));
  const params=s=>check(typeof s==='string'&&s.length<400&&(!s||/^[a-zA-Z_][a-zA-Z0-9_%]*=-?\d+(?:,[a-zA-Z_][a-zA-Z0-9_%]*=-?\d+)*$/.test(s)),'参数应写成 hold=1 或 ticks=6,short=0 等整数形式');
  check(p.version===1&&typeof p.title==='string'&&p.title.length<=60&&typeof p.script==='string'&&p.script.length<=24000,'方案格式不兼容');
  for(let k of ['ignore','hitlag','custom'])check(typeof p[k]==='boolean','检查开关设置');
  check(p.simulateDisplacement===undefined||typeof p.simulateDisplacement==='boolean','模拟角色强制位移应为开启或关闭');
  check(Array.isArray(p.team)&&Array.isArray(p.steps)&&p.overrides&&Object.getPrototypeOf(p.overrides)===Object.prototype,'队伍、动作或抗性数据缺失');
  activateAvatars(p.team);
  validateMonster(p.monster);
  if(p.enemyBehavior!=null)require('./behavior.cjs').options(p);
  if(p.petrifyImmune!=null&&typeof p.petrifyImmune!=='boolean')throw Error('石化免疫设置无效');
  enemySlots(p);
  if(p.dummyLayout!=null){
    check(!p.monster&&!p.enemyBlueprint?.program?.scene&&Array.isArray(p.dummyLayout)&&p.dummyLayout.length===p.targets,'布桩数量与当前目标不一致');
    for(const v of p.dummyLayout)check(v&&Number.isFinite(v.x)&&Math.abs(v.x)<=200&&Number.isFinite(v.y)&&Math.abs(v.y)<=200&&Number.isFinite(v.radius)&&v.radius>=0.1&&v.radius<=10,'每根木桩需要有效坐标和碰撞半径');
  }
  if(p.fixedSeed!=null)num(p.fixedSeed,1,4294967295,'固定种子');
  if(p.polestarPulseFrames!=null)num(p.polestarPulseFrames,1,10800,'极星辉域结算间隔帧');
  if(p.polestarFrames!=null)num(p.polestarFrames,1,10800,'极星辉域持续帧');
  num(p.team.length,1,4,'队伍人数');num(p.duration,1,maxPlanSeconds,'时长',false);num(p.iterations,1,1000,'模拟次数');num(p.cycles,1,200,'循环');num(p.delay,1,120,'切人帧数');
  num(p.targets,1,p.monster?.id===9?6:5,'目标数量');num(p.enemy,1,200,'敌人等级');num(p.res,-200,500,'抗性',false);num(p.freeze,0,100,'冻结抗性');
  num(p.radius,0.1,10,'半径',false);num(p.distance,0,20,'距离',false);num(p.particles,0,60,'产球间隔',false);num(p.hurt,0,999999,'受伤值');num(p.hurtEvery,0.5,60,'受伤间隔',false);num(p.hurtPoise??0,0,9999,'削韧值',false);
  num(p.hurtEnemy??0,0,p.targets,'周期受击来源');num(p.pullWeight??0,0,10000,'牵引重量');
  check(typeof (p.hurtElement??'physical')==='string'&&Object.hasOwn(elements,p.hurtElement??'physical'),'受击伤害类型无效');
  for(let [k,v] of Object.entries(p.overrides)){check(Object.hasOwn(elements,k),'抗性类型无效');num(v,-200,500,'抗性',false)}
  check(new Set(p.team.map(c=>c.id)).size===p.team.length,'队伍里有重复角色');
  for(let c of p.team){
    check(typeof c.id==='string'&&typeof c.weapon==='string'&&Object.hasOwn(chars,c.id)&&(equippedMod(c,c.weapon,'weapon')|| (c.weapon==='labblueprint'?chars[c.id].type==='CATALYST':Object.hasOwn(weapons,c.weapon)&&chars[c.id].type===weapons[c.weapon].type)),'请检查角色与武器类型');
    num(c.cap,20,100,'等级上限');num(c.wcap,20,90,'武器上限');
    check([20,40,50,60,70,80,90,95,100].includes(c.cap)&&[20,40,50,60,70,80,90].includes(c.wcap),'检查突破等级');
    num(c.level,1,c.cap,'等级');num(c.wl,1,c.wcap,'武器等级');num(c.cons,0,6,'命座');num(c.refine,1,5,'精炼');num(c.hp,1,100,'起始生命');num(c.energy,-1,200,'起始能量');
    params(c.params);params(c.wp);
    check(Array.isArray(c.talents)&&Array.isArray(c.pieces)&&c.talents.length===3&&c.pieces.length===5,'检查天赋或圣遗物数量');
    c.talents.forEach(v=>num(v,1,10,'天赋等级'));
    c.pieces.forEach((a,i)=>{
      check(Array.isArray(a.subs)&&typeof a.main==='string'&&typeof a.set==='string'&&(a.set===''||equippedMod(c,a.set,'set')||a.set==='labblueprintset'||Object.hasOwn(sets,a.set))&&mains[i].includes(a.main)&&a.subs.length===4,'检查圣遗物部位或套装');
      check(i===4||!isCircletSet(a.set)&&!c.equipment?.[a.set]?.circletOnly,'此套装仅可装备在理之冠');
      check(a.literalStats==null||typeof a.literalStats==='boolean','请检查圣遗物结算方式');
      num(a.value,0,99999,'主词条',false);
      for(let [k,v] of a.subs){check(!k||subKeys.includes(k),'副词条无效');num(v,0,99999,'副词条',false)}
    });
  }
  if(p.dummyAuras!=null){
    check(Array.isArray(p.dummyAuras)&&p.dummyAuras.length<=5,'木桩附着数据无效');
    for(const a of p.dummyAuras){
      check(a&&['','hydro','pyro','cryo','electro','dendro'].includes(a.element)&&typeof a.fixed==='boolean','木桩附着类型无效');
      num(a.units,.1,4,'开局元素量',false);
    }
  }
  if(p.blueprints!=null){
    check(Array.isArray(p.blueprints),'蓝图数据无效');
    for(const b of p.blueprints)check(b&&typeof b.who==='string'&&['weapon','set','character'].includes(b.kind)&&(b.kind!=='character'||b.ability==='charge')&&b.spec&&typeof b.spec==='object','蓝图数据无效');
  }
  num(p.steps.length,0,300,'动作数量');
  let lastZone=0;
  for(let s of p.steps){
    const z=s.zone??1;
    check([0,1,2].includes(z)&&z>=lastZone,'动作需按起手、循环、收尾的顺序排列');lastZone=z;
    num(s.who,0,p.team.length-1,'出场位');check(typeof s.key==='string'&&Object.hasOwn(actions,s.key),'动作无效');
    num(s.times,1,s.key==='wait'||s.key==='returnpos'?maxPlanSeconds*60:50,'次数或帧数');params(s.params);
    if(s.key==='returnpos')check(!s.params,'回位时长请填在帧数栏');
  }
}
const rounded=x=>Number(x.toFixed(6));
function rotation(p){
  const emit=steps=>steps.map(s=>{
    if(s.key==='wait')return 'wait('+s.times+');';
    if(s.key==='returnpos')return p.team[s.who].id+' walk[return_origin=1,f='+s.times+'];';
    if(s.dashAfter===true&&s.key==='charge'&&p.team[s.who].id==='nefer'){
      return Array.from({length:s.times},(_,i)=>{
        const args=[s.params];
        if(s.lateDash===true)args.push('late_dash=1',i?'buffer=1':'');
        const params=args.filter(Boolean).join(',');
        return 'nefer charge'+(params?'['+params+']':'')+';\nnefer dash;';
      }).join('\n');
    }
    return p.team[s.who].id+' '+s.key+(s.params?'['+s.params+']':'')+(s.times>1?':'+s.times:'')+';';
  }).join('\n');
  const zones=[0,1,2].map(z=>emit(p.steps.filter(s=>(s.zone??1)===z)));
  if(zones[1]&&p.cycles>1)zones[1]='for let cycle = 0; cycle < '+p.cycles+'; cycle = cycle + 1 {\n'+zones[1]+'\n}';
  return zones.filter(Boolean).join('\n');
}
function rotationScript(p){
  let r=p.custom?p.script.trim():rotation(p);
  if(!r)return '';
  if(p.custom&&p.cycles>1)r='for let cycle = 0; cycle < '+p.cycles+'; cycle = cycle + 1 {\n'+r+'\n}';
  return r;
}
// Keep portable configs and their published hashes independent of the host.
// The native runner supplies the actual worker count for its private input.
function config(p,trialActions,erTrial,workers=4){
  validate(p);
  if(!Number.isInteger(workers)||workers<1||workers>32)throw Error('模拟并行数应在 1 到 32 之间');
  const track=trialActions?{version:1,actions:trialActions,gestures:[]}:p.interactive?require('./interactive.cjs').compile(p):null;
  if(!track&&!p.custom&&!p.steps.length)throw Error('请先添加动作');
  // Omit the opt-out for existing plans, including exports for older engines.
  const displacement=p.simulateDisplacement===false?' disable_skill_movement=true':'';
  const lines=['options iteration='+p.iterations+' workers='+workers+' duration='+p.duration+' swap_delay='+p.delay+' hitlag='+p.hitlag+' ignore_burst_energy='+p.ignore+displacement+';'];
  const replayHp=p.lunarisHp?require('./lunaris-hp.cjs').active(p,chars):[];
  for(const [slot,c] of p.team.entries()){
    let {values,counts}=totals(c),id=c.id;
    // Only a private paired replay supplies this argument. Never round-trip a
    // simulated ER bonus through the inventory or re-roll existing substats.
    if(erTrial?.has(c))values.er=(values.er||0)+erTrial.get(c);
    let extra=['start_hp%='+c.hp,c.energy>=0?'start_energy='+c.energy:'',c.params].filter(Boolean);
    lines.push(id+' char lvl='+c.level+'/'+c.cap+' cons='+c.cons+' talent='+c.talents.join(',')+' +params=['+extra+'];');
    lines.push(id+' add weapon="'+(equippedMod(c,c.weapon,'weapon')?'labblueprint':c.weapon)+'" refine='+c.refine+' lvl='+c.wl+'/'+c.wcap+(c.wp?' +params=['+c.wp+']':'')+';');
    let customPieces=0
    for(const [set,n] of Object.entries(counts)){
      if(equippedMod(c,set,'set')||(set==='labblueprintset'&&n>=2))customPieces+=n
      else if(n>=2||isCircletSet(set)){
        // The regular roster is still 7.3. Only members that actually have
        // an active Enlightened trait in their blueprint receive the 7.4 buff.
        let params=''
        if(set==='empyreansojourn'&&n>=4){
          const mask=p.team.reduce((bits,m,i)=>m.avatar?.traitSlots?.some(
            t=>t.name?.startsWith('启玄·')&&m.avatar.traits?.[t.id]&&activeTrait(m,t.id)
          )?bits|(1<<i):bits,0)
          if(mask)params=' +params=[enlightened='+mask+']'
        }
        lines.push(id+' add set="'+set+'" count='+n+params+';')
      }
    }
    if(customPieces)lines.push(id+' add set="labblueprintset" count='+customPieces+';')
    lines.push(id+' add stats '+Object.entries(values).map(([k,v])=>k+'='+rounded(flat.includes(k)?v:v/100)).join(' ')+';');
    // Keep this visible in exported configs and separate from artifact stats.
    if(replayHp.includes(slot))lines.push(id+' add stats hp%=-0.25 label=lunarishp;');
  }
  const slots=enemySlots(p);
  const immune=p.petrifyImmune??(p.monster?.id<29||!!p.enemyBlueprint);
  for(let i=0;i<slots;i++){
    // Per-member defaults precede user edits. A group-wide elemental override
    // remains explicit even if the default for one member happens to match it.
    const member=p.monster?profiles[p.monster.id].memberRes?.[i]:p.enemyBlueprint?.program?.scene?.units?.[i]?.baseRes;
    if(member!==undefined&&(!member||Object.getPrototypeOf(member)!==Object.prototype||
      Object.entries(member).some(([k,v])=>!Object.hasOwn(elements,k)||!Number.isFinite(v)||v< -200||v>500)))
      throw Error('目标 '+(i+1)+' 抗性无效');
    // UI values are absolute percentages. GCSL adds each per-element
    // modifier to resist=, so pass only the delta (including negative deltas).
    const res=Object.entries(member?{...member,...p.overrides}:p.overrides).map(([k,v])=>k+'='+rounded((v-p.res)/100)).join(' ');
    const main=p.monster?.id===9&&i&&track?require('./interactive.cjs').placement(p,0):null;
    const spot=p.dummyLayout?.[i]??(track?require('./interactive.cjs').placement(p,i):null)??p.enemyBlueprint?.program?.scene?.units?.[i]??
      (p.monster?.id===9&&i?duckPosition(i,main?.x??0,main?.y??p.distance,main?.radius??p.radius):null);
    let x=spot?.x??(i?Math.ceil(i/2)*(i%2?1:-1)*p.radius*2.01:0);
    lines.push('target lvl='+p.enemy+' resist='+rounded(p.res/100)+' '+res+' freeze_resist='+rounded(p.freeze/100)+ (p.pullWeight&&!(p.monster?.id===9&&i)?' pull_weight='+p.pullWeight:'')+(immune?' petrify_immune=1':'')+' radius='+(spot?.radius??p.radius)+' pos='+rounded(x)+','+rounded(spot?.y??p.distance)+';');
  }
  if(p.particles){let f=Math.max(1,Math.round(p.particles*60));lines.push('energy every interval='+f+','+(f+1)+' amount=1;')}
  if(p.hurt){let f=Math.round(p.hurtEvery*60);lines.push('hurt every interval='+f+','+(f+1)+' amount='+p.hurt+','+p.hurt+' element='+(p.hurtElement??'physical')+(p.hurtEnemy?' enemy_slot='+p.hurtEnemy:'')+(p.hurtPoise?' poise='+p.hurtPoise:'')+';')}
  // A recording may show a different active actor before the first
  // switch. Keep that identity on the switch itself, so deleting it or
  // moving a skill ahead of it restores the usual opening rule.
  const opening=track||p.custom?null:p.steps.find(s=>s.key!=='wait'&&s.key!=='returnpos');
  const from=opening?.key==='swap'&&typeof opening.openingFrom==='string'?
    p.team.findIndex(m=>m.id===opening.openingFrom):-1;
  const first=track?(p.interactive.initial??0):p.custom?0:from>=0?from:opening?.who??0;
  lines.push('active '+p.team[first].id+';');
  const r=track?'wait(0);':rotationScript(p);
  if(!r)throw Error('排轴脚本为空');
  if(track)lines.unshift('#rotation-v1 '+JSON.stringify(track));
  lines.push(r,'wait('+Math.ceil(p.duration*60)+');');
  const env={};
  if(p.polestarPulseFrames!=null&&p.polestarPulseFrames!==240)env.PolestarPulseFrames=p.polestarPulseFrames;
  if(p.polestarFrames!=null&&p.polestarFrames!==360)env.PolestarFrames=p.polestarFrames;
  if(p.monster)lines.unshift(monsterConfig(p.monster,env));
  else {
    if(p.dummyAuras?.some(a=>a.element))env.DummyAuras=p.dummyAuras.slice(0,p.targets);
    if(Object.keys(env).length)lines.unshift('#lab '+JSON.stringify(env));
  }
  return lines.join('\n');
}
