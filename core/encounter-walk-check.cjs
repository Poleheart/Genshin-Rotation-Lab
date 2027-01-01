'use strict'
// Keep small receipts from clearance replays, never a full frame array or
// the user's program. The cache is local to one analysis and is not serialized.
const requested=goal=>/走位|回位|侧移|横移|躲避|躲技能|后撤|避让|绕开|多[向点]来袭|多方向来袭/.test(goal)
const round=x=>Math.round(x*100)/100
const cache=new WeakMap()
const direct=x=>['命中','护盾吸收','仅判定'].includes(x.state)
const effect=x=>x.state==='反应伤害'||x.state==='生命流失'
const resolved=x=>direct(x)||x.state==='规避'||x.state==='落空'
const cast=(a,b)=>a.target===b.target&&a.slot===b.slot&&a.node===b.node&&a.start===b.start
const part=(a,b)=>cast(a,b)&&a.part===b.part&&!a.field&&!b.field
const sameLock=(a,b)=>part(a,b)&&['state','frame','actor','x','y','aimX','aimY','aimSlot','focus'].every(k=>a[k]===b[k])
const lockFor=(actions,hit)=>actions.findLast(a=>a.state==='锁定'&&!a.field&&cast(a,hit)&&a.part<=hit.part&&a.frame<=hit.frame)
function snapshot(r,defeat=r.enemyDefeat?.frame??null){
 const party=r.frames?.at(-1)?.[7]
 if(!Array.isArray(r.survivalEvents)||!Array.isArray(r.enemyActions)||!Array.isArray(r.why?.actions)||
    !Array.isArray(r.hits)||!party?.length||!Number.isFinite(r.dps)||!Number.isFinite(r.enemySummary?.lost)||
    !party.every(a=>Number.isFinite(a[0])&&Number.isFinite(a[2])))return null
 const hits=new Map()
 // Off-field damage isn't always attributed to an input. Track positive
 // hits by source and target in addition to per-input receipts.
 for(const h of r.hits)if(h[7]>0){
  const key=JSON.stringify([h[1],h[2],h[6]])
  hits.set(key,(hits.get(key)||0)+1)
 }
 const count=kind=>r.survivalEvents.filter(e=>e.kind===kind).length
 return {limit:r.frames.length-1,defeat,dps:r.dps,lost:r.enemySummary.lost,warnings:r.warnings||[],hits,
  party:party.map(a=>({hp:a[0],energy:a[2]})),falls:count('fall'),interrupts:count('interrupt'),breaks:count('break'),
  enemy:r.enemyActions.filter(a=>a.state==='锁定'||resolved(a)||effect(a)),
  actions:r.why.actions.map(({id,actor,key,start,state,hits})=>({id,actor,key,start,state,hits}))}
}
function remember(row,seed,report,defeat){
 if(!cache.has(row))cache.set(row,new Map())
 cache.get(row).set(seed,snapshot(report,defeat))
}
const recalled=row=>cache.get(row)
// The same direct strike may connect a few frames later in its active
// interval. Count each field pulse separately. Pair secondary losses by
// occurrence on their source because their clock follows the contact.
function exposure(before,after){
 const key=a=>JSON.stringify([a.target,a.slot,a.node,a.start,a.part,a.actor,!!a.field,
  effect(a)?a.state:'接触',a.field&&!effect(a)?a.frame:null])
 const matched=new Map()
 for(const a of before)if(direct(a)||effect(a)){
  const k=key(a)
  if(!matched.has(k))matched.set(k,[])
  matched.get(k).push(a)
 }
 let extraContacts=0,extraEffects=0,heavier=0
 const risks=[]
 for(const a of after){
  if(!direct(a)&&!effect(a))continue
  const old=matched.get(key(a))?.shift()
  let reason
  if(!old){
   if(direct(a)){extraContacts++;reason='新增接触'}
   else{extraEffects++;reason='新增'+a.state}
  }else if(a.lost>old.lost+1e-6||(a.contact?.frozen||0)>(old.contact?.frozen||0)){
   heavier++;reason=a.lost>old.lost+1e-6?'同段扣血增加':'冻结延长'
  }else continue
  if(risks.length<3)risks.push({reason,frame:a.frame,slot:a.actor+1,enemySlot:a.slot,instance:a.target,
   node:a.node,name:a.name,start:a.start,part:a.part,state:a.state,field:!!a.field,
   lost:round(a.lost),absorbed:round(a.absorbed),previousLost:old?round(old.lost):null})
 }
 return {extraContacts,extraEffects,heavier,risks}
}
function compare(before,after){
 const map=new Map(after.actions.map(a=>[a.id,a]))
 let dropped=0,delayed=0,fewerHits=0,firstChange
 for(const old of before.actions){
  if(old.state!=='executed')continue
  const current=map.get(old.id)
  let reason
  if(current?.state!=='executed'||current.actor!==old.actor||current.key!==old.key){
   dropped++;reason='原动作未执行'
  }else{
   if(current.start>old.start){delayed++;reason='出手推迟'}
   if(current.hits<old.hits){fewerHits+=old.hits-current.hits;reason??='命中减少'}
  }
  if(reason)firstChange??={id:old.id,slot:old.actor+1,key:old.key,reason,from:old.start,to:current?.start??null}
 }
 let missing=0
 for(const [k,n] of before.hits)missing+=Math.max(n-(after.hits.get(k)||0),0)
 fewerHits=Math.max(fewerHits,missing)
 const deltaFalls=after.falls-before.falls,deltaInterrupts=after.interrupts-before.interrupts
 const deltaBreaks=after.breaks-before.breaks
 const total=r=>r.party.reduce((sum,a)=>sum+a.hp,0)
 const deltaHP=round(total(after)-total(before)),deltaLost=round(after.lost-before.lost),deltaDps=round(after.dps-before.dps)
 const worsened=[]
 for(const [i,old] of before.party.entries()){
  const changed=after.party[i]
  const hp=changed.hp-old.hp,energy=changed.energy-old.energy
  if(hp< -1e-6||energy< -1e-6)worsened.push({slot:i+1,hp:round(hp),energy:round(energy)})
 }
 const slower=before.defeat!=null&&(after.defeat??Infinity)>before.defeat
 const newWarnings=after.warnings.filter(x=>!before.warnings.includes(x))
 const threats=exposure(before.enemy,after.enemy)
 const tradeoff=!!(dropped||delayed||fewerHits||slower||newWarnings.length||worsened.length||
  deltaFalls>0||deltaInterrupts>0||deltaBreaks>0||deltaHP<0||deltaLost>0||after.dps<before.dps-1e-6||
  threats.extraContacts||threats.extraEffects||threats.heavier)
 return {...threats,dropped,delayed,fewerHits,firstChange,deltaFalls,deltaInterrupts,deltaBreaks,
  deltaHP,deltaLost,deltaDps,beforeDefeat:before.defeat,afterDefeat:after.defeat,slower,newWarnings,worsened,tradeoff}
}
module.exports={requested,snapshot,remember,recalled,compare,part,sameLock,lockFor,resolved,round}
