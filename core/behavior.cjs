'use strict'
// The mode is a property of a rehearsal. Authored moves belong to a graph.
// This keeps a stationary comparison from modifying a published blueprint.
const defaults=Object.freeze({mode:'legacy',damage:2200,dashStart:3,dashFrames:20,burstFrames:-1})
function options(plan){
 const src=plan.enemyBehavior
 if(src==null)return defaults
 if(typeof src!=='object'||Array.isArray(src)||Object.keys(src).some(k=>k!=='graph'&&!Object.hasOwn(defaults,k)))throw Error('敌人行为含未知设置')
 const {graph,...values}=src
 if(graph!=null){
  const a=graph.program
  if(graph.format!=='genshin-rotation/enemy'||graph.version!==1||a?.version!==1||a.overlay!==true||
    !Array.isArray(a.behaviors)||a.behaviors.length>(plan.monster?.id===9?6:5)||a.scene||a.events||!a.name||!a.id||
    graph.source!=null&&(graph.source.kind!=='enemy'||graph.source.id!==a.id||graph.source.name!==a.name))
    throw Error('敌人行动方案与源图不一致，请重新应用')
  if(plan.enemyBlueprint?.program?.behaviors!=null)throw Error('此敌人已内嵌行动节点，请直接编辑其蓝图，或先移除独立行动方案')
 }
 const x={...defaults,...values}
 if(!['legacy','fixed','auto'].includes(x.mode))throw Error('敌人行为应为沿用原模型、固定行动轴或自主行为')
 for(const [k,l,h,label] of [['damage',0,999999,'敌方攻击基数'],['dashStart',0,60,'闪避起效帧'],['dashFrames',0,120,'闪避持续帧'],['burstFrames',-1,600,'爆发无敌帧']]){
  if(!Number.isFinite(x[k])||x[k]<l||x[k]>h||k!=='damage'&&!Number.isInteger(x[k]))throw Error(label+' 超出范围 '+l+' ～ '+h)
 }
 return x
}
function profiles(api,plan){
 const g=plan.enemyBlueprint?.program
 const active=plan.enemyBehavior?.graph?.program
 if(active)return {source:'overlay',label:active.name,profiles:active.behaviors}
 if(g?.behaviors!=null)return {source:'graph',label:g.name,profiles:g.behaviors}
 const scene=g?.scene
 const known=scene&&/^scene_(\d+)(?:_[012])?$/.exec(g.id)
 const id=plan.monster?.id??(known?Number(known[1]):-1)
 const book=require('./enemy-actions.cjs')
 if(id>=0&&api.enemies[id]){
  return {source:'catalog',id,profiles:book.forEncounter(id,api.enemies[id].name,scene)}
 }
 return {source:'training',profiles:book.training(g?.name||'演练对手')}
}
// Strategies are opt-in per actor. Reject malformed pasted programs before
// invoking the engine, including cross-actor links and self-referential IR.
const strategyOps=new Set(('choiceHeld choiceLastAge choiceAge choiceStreak choiceUsed choiceSame choiceHit choiceEvade choiceMiss choiceCancel '+
 'distance taunted focusDistance homeDistance facingError moveAge movePart moveLost moveAbsorbed moveConnected moveDodged moveMissed moveAura moveReacted moveAmplify moveExtra moveFreeze moveICD '+
 'enemyX enemyY targetX targetY targetHP targetMaxHP targetSlot hp maxHP shield before lost absorbed arkhe frame stage index stageAge live taken transitions unitAge party').split(' '))
const strategyBinary=new Set('add multiply subtract divide min max gt gte lt lte eq neq'.split(' '))
function validateStrategy(actor,budget){
 const list=actor.moves
 if(!Array.isArray(list)||!list.some(m=>m&&Object.hasOwn(m,'strategy')))return
 if(list.length>24)throw Error('同一主体最多有 24 个候选招式')
 const byNode=new Map()
 for(const m of list){
  if(!m||typeof m.node!=='string'||!m.node.trim()||byNode.has(m.node))throw Error('候选招式编号缺失或重复')
  byNode.set(m.node,m)
 }
 function expression(x,strategy,depth=0){
  if(!x||Array.isArray(x)||typeof x!=='object'||depth>32||--budget.left<0||typeof x.op!=='string')throw Error('候选策略条件无效、循环或超出限制')
  const binary=strategyBinary.has(x.op)
  for(const k of Object.keys(x))if(k!=='op'&&!(binary&&(k==='a'||k==='b'))&&!(k==='value'&&x.op==='literal')&&!(k==='key'&&x.op==='counter'))
   throw Error('候选策略条件含未知字段或无效引用')
  if(binary){expression(x.a,strategy,depth+1);expression(x.b,strategy,depth+1);return}
  if(x.op==='counter'&&typeof x.key==='string'&&x.key.trim()&&x.key.length<=80)return
  if(x.op==='literal'&&(x.value===undefined||Number.isFinite(x.value)&&Math.abs(x.value)<=999999999))return
  if(!strategyOps.has(x.op)||!strategy&&x.op.startsWith('choice'))throw Error('候选策略条件无效，读取选招记忆只能用于策略条件')
 }
 let reserve=0
 for(const m of list){
  const visited=new Set()
  for(let current=m;current.after;){
   if(visited.has(current.node))throw Error('候选招式的前置关系形成环')
   visited.add(current.node)
   current=byNode.get(current.after)
   if(!current)throw Error('前置招式不存在或不属于同一行动主体')
  }
  if(m.when!=null)expression(m.when,false)
  if(!Object.hasOwn(m,'strategy'))continue
  const s=m.strategy
  if(!s||typeof s!=='object'||Array.isArray(s)||Object.keys(s).some(k=>!['weight','fallback','avoidRepeat','filter'].includes(k)))
   throw Error('候选策略含未知设置或格式无效')
  if(!Number.isInteger(s.weight)||s.weight<1||s.weight>10000)throw Error('候选策略的同级权重应为 1 到 10000 的整数')
  for(const k of ['fallback','avoidRepeat'])if(Object.hasOwn(s,k)&&typeof s[k]!=='boolean')throw Error('候选策略开关必须为布尔值')
  if(Object.hasOwn(s,'filter'))expression(s.filter,true)
  if(!s.fallback)continue
  reserve++
  if(s.avoidRepeat||s.filter||m.when||m.after||m.stage||m.gate&&m.gate!=='any'||m.hpBelow||m.home||m.ram||m.min>actor.sight||
   m.streakFrames||m.streakLimit||m.focusFrames||m.restFrames)
   throw Error('兜底须能独立起手，不能依赖条件、记忆、接招、归位、撞击或警戒范围外的目标')
 }
 if(reserve!==1||list.length<2)throw Error('启用候选策略时须有至少一个常规招式和恰好一个独立兜底')
}
function validatePoise(actor){
 for(const [key,max] of [['poiseLimit',100000],['poiseRegen',100000],['poiseBreak',3600],['poiseDelay',10800]]){
  const value=actor[key]
  if(Object.hasOwn(actor,key)&&(!Number.isFinite(value)||value<0||value>max||max<100000&&!Number.isInteger(value)))
   throw Error('敌人韧性设置的 '+key+' 应为 0 到 '+max+(max<100000?' 的整数帧':' 的数值'))
 }
 if(!!actor.poiseLimit!==!!actor.poiseBreak||actor.poiseRegen&&!actor.poiseLimit||actor.poiseDelay&&!actor.poiseRegen)
  throw Error('敌人韧性上限与破韧硬直应同时启用，有恢复速度时才能设置恢复延迟')
 for(const m of actor.moves||[])if(m&&Object.hasOwn(m,'armorFrames')){
  const span=(m.windup??0)+(m.hits-1)*(m.gap??0)+m.active+(m.recovery??0)
  if(!Number.isInteger(m.armorFrames)||m.armorFrames<0||m.armorFrames>10800||
    m.armorFrames>0&&(!actor.poiseLimit||!Number.isInteger(span)||m.armorFrames>span))
   throw Error('起手霸体帧需要启用韧性，且不能超过出招总长')
 }
}
// A cross-member dependency shares the same graph as ordinary follow-ups.
// Resolve the stable move id and the explicit slot, never the displayed name.
function validateCommands(profiles,limit){
 if(!profiles.some(a=>Array.isArray(a.moves)&&a.moves.some(m=>m&&Object.hasOwn(m,'command'))))return
 const moves=new Map(),slots=new Set()
 for(const a of profiles){
  const slot=a.slot??0
  if(!Number.isInteger(slot)||slot<0||slot>limit||slots.has(slot))throw Error('协同出招的成员编号超出范围或重复')
  slots.add(slot)
  if(!Array.isArray(a.moves)||!a.moves.length||a.moves.length>24)throw Error('协同出招需要每名成员设置 1 至 24 个候选招式')
  for(const m of a.moves){
   if(typeof m?.node!=='string'||!m.node.trim()||moves.has(m.node))throw Error('协同出招的招式编号缺失或重复')
   moves.set(m.node,{slot,m})
  }
 }
 for(const {slot,m} of moves.values()){
  if(m.after&&moves.get(m.after)?.slot!==slot)throw Error('前置招式不存在或不属于同一行动主体')
  if(!Object.hasOwn(m,'command'))continue
  const q=m.command
  if(!q||typeof q!=='object'||Array.isArray(q)||Object.keys(q).some(k=>!['leader','move','delay','window'].includes(k)))
   throw Error('协同响应含未知设置或格式无效')
  if(m.after||m.strategy?.fallback)throw Error('协同响应不能同时依赖本人的衔接或作为兜底')
  if(!slot||!Number.isInteger(q.leader)||q.leader<=0||q.leader===slot||moves.get(q.move)?.slot!==q.leader)
   throw Error('协同响应需要另一名明确成员的指挥招式，请检查编号和引用')
  if(!Number.isInteger(q.delay)||!Number.isInteger(q.window)||q.delay<1||q.window<1||q.delay+q.window>10800)
   throw Error('响应延迟和窗口须为正帧数，合计不超过 10,800 帧')
  const visited=new Set()
  for(let t=m;t;t=moves.get(t.command?.move??t.after)?.m){
   if(visited.has(t.node))throw Error('协同与衔接依赖不能成环')
   visited.add(t.node)
  }
 }
}
function program(api,plan){
 const x=options(plan)
 if(x.mode==='legacy')return null
 const data=profiles(api,plan)
 if(['graph','overlay'].includes(data.source)&&Array.isArray(data.profiles)&&data.profiles.length===0)return null
 if(!data.profiles?.length)throw Error('当前敌人缺少行为定义')
 const budget={left:2048}
 for(const actor of data.profiles){
  if(!actor)throw Error('敌人行为缺少行动主体')
  validateStrategy(actor,budget)
  validatePoise(actor)
  for(const k of ['sightMargin','moveMargin']){
   if(Object.hasOwn(actor,k)&&(!Number.isFinite(actor[k])||actor[k]<0||actor[k]>100))throw Error('索敌设置的 '+k+' 应为 0 到 100 米')
  }
  for(const [k,max] of [['reacquireFrames',10800],['targetLeader',plan.monster?.id===9?6:5]]){
   if(Object.hasOwn(actor,k)&&(!Number.isInteger(actor[k])||actor[k]<0||actor[k]>max))throw Error('索敌设置的 '+k+' 应为 0 到 '+max+' 之间的整数')
  }
  if(actor.targetLeader&&(!(actor.slot>0)||actor.slot===actor.targetLeader||!data.profiles.some(p=>p?.slot===actor.targetLeader&&!p.targetLeader)))
   throw Error('协同索敌需要两个不同的明确成员编号，指挥者须独立索敌')
 }
 validateCommands(data.profiles,plan.monster?.id===9?6:5)
 for(const actor of data.profiles)for(const move of actor?.moves||[]){
  for(const [k,max] of [['focusFrames',10800],['restFrames',10800],['streakLimit',60],['streakFrames',10800]]){
   if(Object.hasOwn(move,k)&&(!Number.isInteger(move[k])||move[k]<0||move[k]>max))throw Error('招式记忆的 '+k+' 应为 0 到 '+max+' 之间的整数')
  }
  if(!!move.streakLimit!==!!move.streakFrames)throw Error('连续上限和连续记忆帧需要同时设置为正数，或同时为 0')
  if(move.leap!=null&&(typeof move.leap!=='boolean'||move.leap&&move.shape!=='site'))
   throw Error('跃至落点仅适用于落点攻击')
  for(const key of ['continuousCharge','haltOnHit']){
   if(Object.hasOwn(move,key)&&(typeof move[key]!=='boolean'||move[key]&&move.shape!=='charge'))
    throw Error('连续突进和命中停判是仅适用于突进形状的开关')
  }
  if(move.haltOnHit&&!move.continuousCharge)throw Error('命中停判需要开启连续突进')
  if(move.continuousCharge&&(!(move.hits>=2)||move.reaim||move.gap!==move.active))
   throw Error('连续突进要求至少两段、段间隔等于有效帧且关闭每段重瞄')
  if(Object.hasOwn(move,'contactFrames')&&(!Number.isInteger(move.contactFrames)||move.contactFrames<0||move.contactFrames>10800||
    move.contactFrames>0&&(!Array.isArray(move.partPowers)||!move.partPowers.length)))
   throw Error('连击计时须为 0 至 10800 帧，启用时需要指定段倍率')
 }
 const targets=plan.monster?.id===9?6:plan.targets
 if(data.profiles.some(p=>!p||p.slot>targets))throw Error('敌人行为指定了不存在的成员槽，请更改行动主体的成员编号或移除独立方案')
 return data.source==='graph'?x:{...x,profiles:data.profiles}
}
function preview(api,plan){
 const o=options(plan),p=profiles(api,plan)
 return {defaults,options:o,...p}
}
function event(l,who,elements){
 const a=l.logs.enemyAction
 const fmt=n=>+n.toFixed(2)
 const front=who(a.actor)
 const verdict=[a.state,a.focus&&'瞄准 '+a.focus,a.why].filter(Boolean).join(' · ')
 const c=a.contact||{}
 const reaction=c.name?(c.name+(c.amplify?' × '+c.amplify:'')):''
 const text=[('#'+a.slot+' '+a.enemy),a.name,verdict,reaction].filter(Boolean).join(' · ')
 return [l.frame,a.actor,'敌人行动',text,[
  '敌人 '+a.slot+' · '+a.enemy+(a.state==='生命流失'?'　流失者 ':'　前台 ')+front+(a.focus?'　瞄准 '+a.focus:a.aimSlot?'　瞄准 '+who(a.aimSlot-1):''),
  (a.field?'区域第 ':'第 ')+a.part+' 段　'+(elements[a.element]||a.element)+'　起手 F'+a.start,
  a.lost||a.absorbed?'实际扣血 '+fmt(a.lost)+'　护盾吸收 '+fmt(a.absorbed):'',
  a.hitPower!=null?'本段伤害倍率 × '+a.hitPower:'',
  a.debtBefore||a.debtAfter?'生命之契 '+fmt(a.debtBefore||0)+' → '+fmt(a.debtAfter||0)+(a.debtMultiplier?'　有契时倍率 × '+fmt(a.debtMultiplier):''):'',
  c.cooldown?'未附着　同招附着间隔剩余 '+c.cooldown+' 帧':'',
  c.units?'入射 '+fmt(c.units)+' U'+(c.applied?'　附着后 '+fmt(c.applied)+' U':''):'',
  c.prior?'原有'+(elements[c.prior]||c.prior)+' '+fmt(c.before)+' U → '+fmt(c.after||0)+' U':'',
  c.extra?'剧变伤害 '+fmt(c.extra)+'　其中护盾吸收 '+fmt(c.extraShield||0)+'　生命损失 '+fmt(c.extraLost||0)+'（已计入本行合计）':'',
  c.frozen?'冻结限制行动 '+c.frozen+' 帧':'',
  '位置 ('+fmt(a.x)+', '+fmt(a.y)+')　瞄准 ('+fmt(a.aimX)+', '+fmt(a.aimY)+')'
 ].filter(Boolean).join('\n')]
}
function report(plan,raw){
 if(!plan.enemyBehavior||options(plan).mode==='legacy')return {}
 const actions=raw.filter(r=>r.logs?.enemyAction).map(r=>({frame:r.frame,...r.logs.enemyAction}))
 const summary={attacks:0,contacts:0,evaded:0,misses:0,cancelled:0,absorbed:0,lost:0}
 for(const x of actions){
  if(x.state==='起手')summary.attacks++
  if(['命中','仅判定','护盾吸收'].includes(x.state))summary.contacts++
  if(x.state==='规避')summary.evaded++
  if(x.state==='落空')summary.misses++
  if(x.state==='中断')summary.cancelled++
  summary.absorbed+=x.absorbed;summary.lost+=x.lost
 }
 return {enemyActions:actions,enemySummary:summary}
}
module.exports={options,program,preview,report,defaults,event}
