'use strict'
// Compare A, B and A+B against the same snapshot. Only measured single
// controls can participate. With a limited budget prefer distinct steps.
const round=n=>Math.round(n*100)/100
const mean=v=>v.reduce((a,b)=>a+b,0)/v.length
const stable=goal=>/稳(?:定|健)优先|最差(?:一组|样本|种子)|稳(?:定|健)(?:试排|输出|轴)|保底优先/.test(goal)
const requested=goal=>!/不要组合|不组合|只改一[行步]/.test(goal)&&
 (/组合(?:试排|优化|对照|损失|分析|调整)|联合(?:优化|试排|调整)|同时(?:修改|调整|改)|两步(?:一起|组合|联动)|双步试排/.test(goal)||stable(goal))
function steps(goal){
 if(!requested(goal))return
 const m=/第\s*\d+(?:\s*步?\s*(?:[、和与及+，,]|以及)\s*第?\s*\d+)+\s*步/.exec(goal)
 return m?[...new Set(m[0].match(/\d+/g).map(Number))]:undefined
}
function controls(changes,o){
 const budget=Math.min(o.budget,Math.floor(120/o.samples))
 if(!o.paired||budget<3)return {singles:changes.slice(0,budget),slots:0}
 const first=[],rest=[],seen=new Set()
 for(const a of changes){
  if(!seen.has(a.step)){first.push(a);seen.add(a.step)}
  else rest.push(a)
 }
 if(first.length<2)return {singles:changes.slice(0,budget),slots:0}
 // Avoid reserving more pair slots than distinct measured pairs.
 const pool=first.concat(rest)
 let n=Math.min(pool.length,budget-Math.max(1,Math.floor(budget/3)))
 const count=k=>{
  let total=0
  for(let i=0;i<k;i++)for(let j=i+1;j<k;j++)if(pool[i].step!==pool[j].step)total++
  return total
 }
 while(n<Math.min(pool.length,budget)&&count(n)<budget-n)n++
 return {singles:pool.slice(0,n),slots:Math.min(budget-n,count(n))}
}
function compare(a,b,capped,robust){
 const rank=r=>capped?r.savedFrames:r.deltaDps
 const order=f=>(f(b)??-Infinity)-(f(a)??-Infinity)
 return Number(!!b.eligible)-Number(!!a.eligible)||
  (robust?order(r=>capped?r.minimumSavedFrames:r.minimumDeltaDps):0)||order(rank)||
  order(r=>r.wins)||Number(!!a.changes)-Number(!!b.changes)
}
function combinations(rows,slots,capped,robust){
 const singles=rows.filter(r=>r.change&&r.deltas).sort((a,b)=>compare(a,b,capped,robust))
 const out=[]
 // Diagonal enumeration also tries lower-ranked controls. A bad result for
 // one change in isolation does not imply the combined change is bad.
 for(let sum=1;sum<2*singles.length&&out.length<slots;sum++){
  for(let i=0;i*2<sum&&out.length<slots;i++){
   const a=singles[i],b=singles[sum-i]
   if(!b||a.step===b.step)continue
   out.push([a,b].sort((x,y)=>x.step-y.step))
  }
 }
 return out
}
function interaction(pair,controls,measured){
 const [a,b]=controls.map(row=>measured.get(row))
 const bySeed=pair.map((value,i)=>value.dps-a[i]-b[i])
 return {singleDeltas:controls.map(r=>r.deltaDps),perSeed:bySeed.map(round),deltaDps:round(mean(bySeed))}
}
function lostActions(r){
 return (r.why?.actions||[]).filter(a=>a.state==='executed'&&(a.key==='burst'||a.key==='skill'))
  .map(a=>[a.actor,a.index,a.key,a.cycle,a.repeat].join('/'))
}
function protectedLoss(expected,trial){
 const got=new Set(lostActions(trial))
 return expected.some(k=>!got.has(k))
}
function short(c){return (c.key==='wait'?'等待 ':'普攻 ')+c.from+' → '+c.to+(c.key==='wait'?' 帧':' 次')}
function task(group){
 const changes=group.map(({priority,...c})=>c)
 return {kind:'damage',step:changes[0].step,...(changes.length>1?{changes}:{change:changes[0]}),
  action:changes.length===1?short(changes[0]):changes.map(c=>'第 '+c.step+' 步'+short(c)).join(' ＋ ')}
}
module.exports={stable,requested,steps,controls,compare,combinations,interaction,lostActions,protectedLoss,task}
