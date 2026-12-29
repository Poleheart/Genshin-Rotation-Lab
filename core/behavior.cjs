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
function program(api,plan){
 const x=options(plan)
 if(x.mode==='legacy')return null
 const data=profiles(api,plan)
 if(['graph','overlay'].includes(data.source)&&Array.isArray(data.profiles)&&data.profiles.length===0)return null
 if(!data.profiles?.length)throw Error('当前敌人缺少行为定义')
 for(const actor of data.profiles)for(const move of actor?.moves||[]){
  if(move.leap!=null&&(typeof move.leap!=='boolean'||move.leap&&move.shape!=='site'))
   throw Error('跃至落点仅适用于落点攻击')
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
  '敌人 '+a.slot+' · '+a.enemy+(a.state==='生命流失'?'　流失者 ':'　前台 ')+front+(a.focus?'　瞄准 '+a.focus:''),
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
