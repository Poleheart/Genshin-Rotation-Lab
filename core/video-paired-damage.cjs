'use strict'
// Retain two numbers and the HP cap flag, never the full replay. Always
// compare results with the same seed and horizon, including blocked inputs.
const valid=x=>Number.isFinite(x)&&x>=0
const round=x=>Math.round(x*100)/100
const signed=x=>(x>0?'+':'')+x
// Only an explicit comparison of the recording drafts should start the
// extra replays. A meter reading or a generic editor DPS goal is separate.
function requested(goal){
 const t=goal.replace(/\s+/g,'')
 const compare=/(?:逐组(?:看|对照|比较|对比)?(?:DPS|伤害|总伤|秒伤)|(?:顺序版|校时版|两版)(?:和|与|跟|比|对比|相比|、)?(?:顺序版|校时版)?(?:的|逐组|平均|模拟|相差多少|差多少)?(?:DPS|伤害|总伤|秒伤)|(?:顺序版(?:比|和|与|跟|、)校时版|校时版(?:比|和|与|跟|、)顺序版).{0,8}(?:高|低|损失|提升))/i
 const negative=/(?:不要|不用|不想|无需|不必|不需要|不做|别|不)(?:再|看|算|复测|对比|比较|对照|检查|分析|试算|计算|做){0,4}(?:逐组|顺序版|校时版|两版|DPS|伤害|总伤|秒伤)/i
 return compare.test(t)&&!negative.test(t)
}
function snapshot(plan,result){
 const {duration,fixedSeed:seed}=plan
 if(!Number.isInteger(seed)||seed<=0||!(duration>0)||!Number.isFinite(duration)||
   !valid(result?.total)||!valid(result.dps))return
 return {duration,seed,total:result.total,dps:result.dps,capped:result.enemyDefeat?.frame!=null}
}
function pair(a,b,through){
 if(!a||!b||a.seed!==b.seed||a.duration!==b.duration)return
 return {before:round(a.dps),after:round(b.dps),delta:round(b.dps-a.dps),
  beforeTotal:round(a.total),afterTotal:round(b.total),deltaTotal:round(b.total-a.total),
  capped:a.capped||b.capped,complete:!!through}
}
function median(values){
 const sorted=values.slice().sort((a,b)=>a-b),n=sorted.length
 return round((sorted[(n-1)>>1]+sorted[n>>1])/2)
}
function byCompletion(samples){
 const groups={both:[],baselineOnly:[],candidateOnly:[],neither:[]}
 for(const row of samples){
  // Only null means a completed replay. A missing field cannot count
  // as success, even if we have a damage reading for the same seed.
  const [a,b]='strict' in row?[row.strict,row.queued]:[row.original,row.trial]
  if(a===undefined||b===undefined||row.damage.complete!==(a===null&&b===null))return
  const key=a===null?(b===null?'both':'baselineOnly'):(b===null?'candidateOnly':'neither')
  groups[key].push(row.damage)
 }
 for(const [key,rows] of Object.entries(groups)){
  const count=rows.length
  if(!count){groups[key]={count};continue}
  const ds=rows.map(r=>r.delta)
  groups[key]={count,delta:round(ds.reduce((x,y)=>x+y,0)/count),median:median(ds),
   up:ds.filter(d=>d>0).length,down:ds.filter(d=>d<0).length,capped:rows.filter(r=>r.capped).length}
 }
 return groups
}
function summarize(samples){
 const available=samples.filter(s=>s.damage!=null)
 if(available.length!==samples.length||!available.length)
  return {tested:samples.length,paired:available.length,text:'DPS 成对读数不全，不汇总差额。'}
 const count=samples.length,rows=samples.map(s=>s.damage)
 const mean=k=>round(rows.reduce((sum,row)=>sum+row[k],0)/count)
 const values=rows.map(r=>r.delta),min=Math.min(...values),max=Math.max(...values)
 const complete=rows.filter(r=>r.complete).length,capped=rows.filter(r=>r.capped).length
 const up=values.filter(v=>v>0).length,down=values.filter(v=>v<0).length
 const delta=mean('delta'),middle=median(values),groups=byCompletion(samples),both=groups?.both
 const reversal=!!both?.count&&both.delta*delta<0
 const text='同种子 DPS 平均差 '+signed(delta)+'，中位差 '+signed(middle)+'，范围 '+signed(min)+' 到 '+signed(max)+
  '。上升 '+up+' 组，下降 '+down+' 组，持平 '+(count-up-down)+' 组。'+
  '两版都打完 '+complete+' / '+count+' 组。'+(complete<count?'均值包含受阻样本。':'')+
  (both?.count&&complete<count?'都打完的组平均差 '+signed(both.delta)+'。':'')+
  (reversal?'两项平均差方向相反，不能把总体差额当成完整执行时的增伤。':'')+
  (capped?capped+' 组遇到击败封顶，不据此判断提升。':'')
 return {tested:count,paired:count,before:mean('before'),after:mean('after'),delta,min,max,
  beforeTotal:mean('beforeTotal'),afterTotal:mean('afterTotal'),deltaTotal:mean('deltaTotal'),
  up,down,same:count-up-down,complete,capped,median:middle,...groups&&{byCompletion:groups,reversal},text}
}
module.exports={snapshot,pair,summarize,requested}
