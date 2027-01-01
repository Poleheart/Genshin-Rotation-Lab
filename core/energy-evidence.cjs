'use strict'
// Attribute each burst to one editor occurrence. The queue can stop before
// the next request; absence of a request is never an energy check.
const interactive=require('./interactive.cjs')
const round=n=>Math.round(n*1000)/1000
const id=x=>[x.index,x.cycle,x.repeat].join('/')
const seq=x=>[x.zone,x.cycle,x.index,x.repeat]
function order(a,b){
 const av=seq(a),bv=seq(b)
 for(let i=0;i<4;i++)if(av[i]!==bv[i])return av[i]-bv[i]
 return 0
}
function scope(plan,o,api){
 const origins=new Map(),timed=interactive.active(plan)
 if(timed)interactive.compile(plan,origins)
 const names=plan.team.map((m,i)=>m.avatar?.name||api.chars[m.id]?.name||'队员 '+(i+1))
 const named=names.flatMap((n,i)=>(n.length>1&&o.goal.includes(n)||plan.team[i].id==='anastasya'&&o.goal.includes('女皇'))?[i]:[])
 const slots=o.slot?[o.slot-1]:named.length?named:names.map((_,i)=>i)
 const selected=x=>slots.includes(x.actor)&&(!o.step||x.index+1===o.step)&&
  (!o.endStep||x.index<o.endStep)&&(!o.cycle||x.zone===1&&x.cycle===o.cycle)&&(!o.repeat||x.repeat===o.repeat)
 const planned=plan.team.map(()=>0)
 const rows=[]
 for(const [index,s] of plan.steps.entries()){
  if(s.key!=='burst')continue
  const zone=s.zone??1,cycles=zone===1?plan.cycles:1
  const entry={index,zone,actor:s.who,cycle:o.cycle??1,repeat:o.repeat??1}
  if(entry.cycle>cycles||entry.repeat>s.times||!selected(entry))continue
  planned[s.who]+=(o.cycle?1:cycles)*(o.repeat?1:s.times)
  rows.push({entry,cycles,count:s.times})
 }
 // Enumerate only the unrequested occurrences that will fit on screen.
 function* expected(){
  for(const zone of [0,1,2])for(let cycle=1;cycle<=(zone===1?plan.cycles:1);cycle++){
   for(const {entry,count} of rows){
    if(entry.zone!==zone||o.cycle&&cycle!==o.cycle)continue
    for(let repeat=entry.repeat;repeat<=(o.repeat??count);repeat++)yield {...entry,cycle,repeat}
   }
  }
 }
 return {names,slots,timed,origins,planned,selected,expected}
}

// Walk back to the previous payment, not the previous press. Some bursts
// spend several frames later. The log index separates a same-frame pickup
// from a refund or drain after the readiness decision.
function income(events,stop){
 let particle=0,other=0,lost=0,spent=0,per100=0,active=0,off=0,last=null,from=0
 for(let i=events.length-1;i>=0;i--){
  const e=events[i]
  if(e.index>=stop)continue
  if(e.type==='draining energy'){from=e.frame;break}
  const v=e.logs,delta=v.post_recovery-v.pre_recovery
  if(!Number.isFinite(delta))continue
  if(delta<0){spent-=delta;continue}
  if(e.type==='particle'){
   particle+=delta
   if(v.ER>0&&v.amt>0)per100+=v.amt/v.ER
   if(v.is_active)active+=delta
   else off+=delta
   lost+=Math.max(0,(v.amt||0)-delta)
  }else if(e.type==='adding energy'){
   other+=delta
   lost+=Math.max(0,(v["rec'd"]||0)-delta)
  }
  if(!last&&delta>0)last={frame:e.frame,source:e.title,amount:round(delta),front:v.is_active}
 }
 return {from,particle:round(particle),active:round(active),off:round(off),other:round(other),
  spent:round(spent),overflow:round(lost),per100:round(per100),last}
}

function occurrence(x,decisions,events,r){
 const spans=code=>x.waits.reduce((n,w)=>n+(w.code===code?w.to-w.from:0),0)
 const lack=decisions.find(d=>d.reason==='insufficient_energy')
 const ready=decisions.findLast(d=>d.state==='ready')
 const gate=lack??decisions.find(d=>d.reason==='burst_cd')??ready
 const b=gate?.burst,cast=x.state==='executed',point=gate?.frame??x.start??x.requested
 const energyFrames=spans('insufficient_energy'),cdFrames=spans('burst_cd')
 const unclassified=(energyFrames>0||cdFrames>0||cast)&&!b
 if(unclassified)throw Error('缺少施放前的爆发读数，请使用配套的模拟引擎重新分析。')
 const custom=!!b?.custom,resource=b?.resource||'能量'
 const ordinary=!!b&&!custom&&resource==='能量'&&!b.waived&&b.cost>0
 const shortage=!!lack&&ordinary&&b.value<b.cost
 // ReadyCheck tests the gauge before the cooldown. Once the observable
 // reason changes to cooldown, the earlier wait cannot be reclaimed by ER.
 const lastLack=decisions.findLastIndex(d=>d.reason==='insufficient_energy')
 const cooled=shortage&&decisions.slice(lastLack+1).find(d=>d.reason==='burst_cd')
 const cdMasked=!!cooled&&b.cd>0&&cooled.frame<=point+b.cd
 const energyFailure=!cast&&shortage&&x.waits.at(-1)?.code==='insufficient_energy'&&!cdMasked
 const rawWait=x.waits.find(w=>!['animation','entry','queue','delay','swap','insufficient_energy','burst_cd'].includes(w.code))
 const row={index:x.index,cycle:x.cycle,repeat:x.repeat,zone:x.zone,actor:x.actor,
  requested:x.requested,frame:point,start:x.start,state:x.state,cast,energyFrames,cdFrames,
  stateReason:rawWait?.reason||(!cast?x.reason:null),cooldown:b?.cd??0,resource,custom,ordinary,
  shortage,cdMasked,energyFailure,blocked:!!lack,waived:!!b?.waived,interrupted:!!x.interrupted,
  value:b&&!custom?b.value:null,cost:b&&!custom?b.cost:null,
  gap:lack&&!custom?Math.max(0,b.cost-b.value):null}
 // An expired button's last opportunity was the prior frame, not a later
 // pickup. An engine time limit has the same exclusive upper bound.
 if(ordinary){
  row.income=income(events,b.events)
  row.endIncome=row.income
  if(shortage){
   const resolved=cooled||ready
   const end=resolved?.frame??Math.max(point,(x.ended??r.why.end)-1)
   const stop=resolved?.burst.events??events.find(e=>e.frame>end)?.index??Infinity
   row.endIncome=income(events,stop)
   const gauge=r.frames[end]?.[7]?.[x.actor]
   if(resolved&&resolved.burst.cost===b.cost&&!resolved.burst.waived&&!resolved.burst.resource){
    row.endValue=round(resolved.burst.value)
   }else if(!resolved&&gauge&&Math.abs(gauge[3]-b.cost)<.001)row.endValue=gauge[2]
   if(row.endValue!=null){
    row.endGap=round(Math.max(0,b.cost-row.endValue))
    row.endFrame=end
   }
  }
 }
 return row
}
function read(plan,r,s,seed){
 const decisions=new Map(),events=plan.team.map(()=>[]),actions=new Map(),bursts=new Map()
 if(!s.timed&&!r.why.aligned)throw Error('动作请求与步骤未能对齐，不能按步骤推算充能。')
 for(const d of r.energyTrace.decisions){
  if(!decisions.has(d.seq))decisions.set(d.seq,[])
  decisions.get(d.seq).push(d)
 }
 for(const e of r.energyTrace.events)events[e.actor]?.push(e)
 let stop
 for(const a of r.why.actions){
  if(a.auto||a.after)continue
  const src=s.timed?s.origins.get(a.id):a
  if(src?.after)continue
  const step=plan.steps[src?.index]
  if(!step||step.key!==a.key&&!(step.key==='returnpos'&&a.key==='walk')||a.key==='burst'&&step.who!==a.actor){
   if(a.key==='burst')throw Error('爆发输入与原步骤未能对齐，请检查交互排轴。')
   continue
  }
  const key=id(src),x={...a,index:src.index,repeat:src.repeat,cycle:src.cycle,zone:step.zone??1}
  if(a.state==='executed')actions.set(key,{key:a.key,start:a.start,hits:a.hits,misses:a.misses,interrupted:a.interrupted})
  if(a.state==='truncated')stop={step:x.index+1,cycle:x.cycle,repeat:x.repeat,
   reason:a.waits.at(-1)?.reason||a.reason||'模拟结束'}
  if(x.key==='burst'){
   const row=occurrence(x,decisions.get(a.seq)??[],events[a.actor],r)
   if(stop&&a.state==='truncated'&&row.blocked&&!row.ordinary)stop.reason=row.custom?'蓝图条件未满足':row.resource+'不足'
   bursts.set(key,row)
  }
 }
 const stats=r.frames[0][7].map(a=>a[11])
 return {seed,actions,bursts,stats,stop,dps:r.dps,deaths:r.events.filter(e=>e[2]==='角色'&&e[3]?.includes('无法战斗')).length}
}
module.exports={scope,read,order,id}
