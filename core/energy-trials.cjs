'use strict'
const {settlePiece}=require('./rolls.cjs')
const {read}=require('./energy-evidence.cjs')
const round=n=>Math.round(n*100)/100
const total=(rows,key)=>rows.reduce((n,r)=>n+r[key],0)

function available(member){
 return member.pieces.reduce((sum,p)=>sum+settlePiece(p,member.equipment?.[p.set]).rows
  .reduce((v,r)=>v+(r.key==='er'?r.value:0),0),0)
}
// The income ratio chooses an inexpensive first probe. Only actual paired
// replays can qualify it; talent refunds, caps, extra procs and team effects
// can invalidate a linear extrapolation.
function group(plan,bases,scope,actor,lower){
 const items=bases.flatMap(b=>[...b.bursts.values()].filter(a=>scope.selected(a)&&a.actor===actor))
 const affected=items.filter(x=>x.shortage&&!x.cdMasked&&(x.cast||x.energyFailure)),lost=affected.filter(x=>x.energyFailure)
 const entry={actor,er:bases[0].stats[actor],lower,tests:[],lost:lost.length,affected:affected.length}
 if(!items.length)return {...entry,skip:'尚未轮到该队员的爆发。'}
 if(lower){
  if(items.length!==scope.planned[actor]*bases.length||items.some(x=>!x.cast))
   return {...entry,skip:'原轴未完整施放所选爆发，先排除阻塞。'}
  if(items.some(x=>!x.ordinary))return {...entry,skip:'含专属资源、蓝图条件或免消耗，不估算减充能余量。'}
  // Never reduce more than actual ER from artifacts, even under a temporary buff.
  const limit=Math.floor(Math.min(100,available(plan.team[actor]))*10+1e-7)
  if(!limit)return {...entry,skip:'当前圣遗物没有可下调的充能词条。'}
  if(items.every(x=>!x.endIncome.per100))return {...entry,skip:'所选爆发前没有可核对的接球记录，无法判断持续循环余量。'}
  const hints=items.filter(x=>x.endIncome.per100>0)
   .map(x=>Math.floor(1000*x.endIncome.overflow/x.endIncome.per100))
  return {...entry,limit,first:Math.min(limit,Math.max(1,Math.min(...hints)))}
 }
 if(!affected.length&&items.some(x=>x.cdMasked))return {...entry,skip:'能量回满时爆发仍在冷却，先把两次爆发间隔拉开。'}
 if(!affected.length)return {...entry,skip:items.some(x=>x.blocked&&!x.ordinary)?'按专属资源或施放条件核对，不换算普通充能。':null}
 const candidates=(lost.length?lost:affected).map(x=>{
  const [gap,log]=x.cast?[x.gap,x.income]:[x.endGap??x.gap,x.endIncome]
  return log.per100>0?Math.ceil(1000*gap/log.per100):0
 }).filter(n=>n>0)
 if(!candidates.length)return {...entry,skip:lost.length?
  '有效窗口内没有可放大的微粒或晶球回能。先安排产球、接球或直接回能。':
  '判定前没有接球，先看球到达的时间。'}
 return {...entry,first:Math.min(1000,Math.max(1,...candidates)),limit:1000}
}
function paired(b,t,scope,g){
 let restored=0,earlier=0,saved=0,unresolved=0,waiting=0,newBlock=null,first=null
 const risks=new Set()
 let firstRisk
 function risk(label,k,a,c){
  risks.add(label)
  if(!g.verify||firstRisk)return
  const [index,cycle,repeat]=k.split('/').map(Number)
  firstRisk={step:index+1,cycle,repeat,before:a?.start??null,after:c?.start??null}
 }
 if(t.deaths>b.deaths)risks.add('倒下次数增加')
 // Protect existing casts across the entire plan even for a single-step query.
 for(const [key,a] of b.actions){
  const c=t.actions.get(key)
  if(!c){risk('已有动作未执行',key,a,c);continue}
  if(c.interrupted&&!a.interrupted)risk('新增打断',key,a,c)
  if(c.misses>a.misses)risk('新增未命中',key,a,c)
  if(a.key==='burst'&&a.hits>0&&c.hits===0)risk('原有爆发失去命中',key,a,c)
  if(a.key==='burst'&&c.start>a.start)risk('原有爆发推迟',key,a,c)
 }
 for(const [key,x] of b.bursts){
  const y=t.bursts.get(key)
  if(y?.energyFrames>x.energyFrames&&x.cast)risk('原有爆发等能量更久',key,x,y)
  if(!(g.actors?.has(x.actor)??(x.actor===g.actor))||!scope.selected(x))continue
  if(!g.lower&&(!x.shortage||x.cdMasked||!x.cast&&!x.energyFailure))continue
  if(!y?.cast)unresolved++
  else if(!x.cast)restored++
  else if(y.start<x.start){earlier++;saved+=x.start-y.start}
  if(y?.energyFrames)waiting++
  if(!first&&(!y?.cast||!x.cast||x.start!==y.start||y.energyFrames!==x.energyFrames)){
   first={slot:x.actor+1,step:x.index+1,cycle:x.cycle,repeat:x.repeat,before:x.start,after:y?.start??null,
    waitBefore:x.energyFrames,waitAfter:y?.energyFrames??null,
    ...(y?.shortage?{frame:y.frame,value:y.value,cost:y.cost,gap:y.gap}:{})}
  }
 }
 for(const [key,y] of t.bursts){
  if(!b.bursts.has(key)&&!y.cast){newBlock={step:y.index+1,cycle:y.cycle,slot:y.actor+1};break}
 }
 return {seed:b.seed,restored,earlier,saved,unresolved,waiting,risks:[...risks],newBlock,first,...(firstRisk?{firstRisk}:{}),
  deltaDps:round(t.dps-b.dps)}
}

function comparePair(base,after,scope,g,edits){
 const pair=paired(base,after,scope,g)
 if(edits.some(({actor,points})=>Math.abs(after.stats[actor]-base.stats[actor]-points)>.002))
  pair.risks.push('开局面板存在其他联动变化')
 return pair
}
function evaluate(g,amount,pairs){
 const points=(g.lower?-1:1)*amount/10,restored=total(pairs,'restored'),earlier=total(pairs,'earlier')
 const unresolved=total(pairs,'unresolved'),risks=[...new Set(pairs.flatMap(p=>p.risks))]
 const passed=!risks.length&&!unresolved&&(g.lower||restored+earlier>0)
 return {points,panel:Math.round((g.er+points)*1000)/1000,passed,risks,unresolved,restored,earlier,
  lowerSamples:pairs.filter(p=>p.deltaDps<0).length,worstDelta:Math.min(...pairs.map(p=>p.deltaDps)),
  waiting:total(pairs,'waiting'),advanced:pairs.filter(p=>p.restored||p.earlier).length,
  next:pairs.find(p=>p.newBlock)?.newBlock,deltaDps:round(total(pairs,'deltaDps')/pairs.length),pairs}
}
// Adaptive probes use 0.1 point increments. Timing can change non-monotonically,
// so report only the values actually run, never a theoretical threshold.
function next(g){
 if(!g.limit)return
 if(!g.tests.length)return g.first
 let low=0,high=g.limit
 for(const t of g.tests){
  const n=Math.round(Math.abs(t.points)*10)
  if(t.passed===g.lower)low=Math.max(low,n)
  else high=Math.min(high,n)
 }
 if(low===g.limit)return
 if(g.lower&&g.tests.length===1&&g.tests[0].passed)return low+1
 if(g.lower&&g.tests.length===1&&!g.tests[0].passed&&high>1)return high-1
 if(g.lower&&g.tests.every(t=>t.passed))return g.limit
 // Gauge snapshots have millipoint precision. Try the adjacent higher
 // tenth before widening a near miss to the whole search range.
 if(!g.lower&&g.tests.length===1&&!g.tests[0].passed)return low+1
 if(!g.lower&&!g.tests.some(t=>t.passed))return g.limit
 if(high-low<=1)return
 if(!g.lower&&g.tests.length===1&&g.tests[0].passed)return high-1
 return Math.floor((low+high)/2)
}
function runTrials(ctx,bases,scope,seeds){
 const {options:o,plan,run,progress}=ctx,groups=scope.slots.filter(i=>scope.planned[i])
  .map(actor=>group(plan,bases,scope,actor,o.lower))
  .sort((a,b)=>b.lost-a.lost||b.affected-a.affected||a.actor-b.actor)
 const eligible=groups.filter(g=>g.limit).length
 const reserve=o.lower&&eligible>=2&&o.budget>eligible
 const limit=o.budget-Number(reserve)
 let tested=0
 function compare(edits,g,stage){
  const pairs=seeds.map((fixedSeed,i)=>{
   progress({stage,done:(tested+1)*seeds.length+i,limit:(o.budget+1)*seeds.length})
   const after=read(plan,run({...plan,fixedSeed},edits),scope,fixedSeed)
   return comparePair(bases[i],after,scope,g,edits)
  })
  tested++
  return pairs
 }
 // Round robin prevents a first, already-healthy teammate eating the budget.
 while(tested<limit){
  let ran=false
  for(const g of groups){
   const amount=next(g)
   if(amount==null)continue
   const points=(g.lower?-1:1)*amount/10
   const pairs=compare([{actor:g.actor,points}],g,scope.names[g.actor]+' 充能 '+(points>0?'+':'')+points+' 个百分点')
   g.tests.push(evaluate(g,amount,pairs))
   ran=true
   if(tested>=limit)break
  }
  if(!ran)break
 }
 for(const g of groups){
  g.tests.sort((a,b)=>a.points-b.points)
  g.best=g.tests.filter(t=>t.passed).sort((a,b)=>g.lower?a.points-b.points:
   b.advanced-a.advanced||b.earlier-a.earlier||a.waiting-b.waiting||a.points-b.points)[0]
  g.more=next(g)!=null
 }
 // Verify selected reductions together. A single control passing says
 // nothing about the other team members' particle or timing dependencies.
 const edits=groups.filter(g=>g.best).map(g=>({actor:g.actor,points:g.best.points}))
 if(reserve&&edits.length>1){
  const g={actors:new Set(edits.map(row=>row.actor)),lower:true}
  const pairs=compare(edits,g,'多人同时下调充能')
  const {passed,risks,next,deltaDps,lowerSamples,worstDelta}=evaluate(g,0,pairs)
  const changes=edits.map(x=>({slot:x.actor+1,points:x.points,name:scope.names[x.actor]}))
  return {groups,tested,joint:{changes,pairs,passed:passed&&!next,risks,next,deltaDps,lowerSamples,worstDelta}}
 }
 return {groups,tested}
}
module.exports={runTrials,comparePair}
