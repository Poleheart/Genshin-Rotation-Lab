'use strict'
const {outcome,adjacent}=require('./video-delay.cjs')
const paired=require('./video-paired-damage.cjs')

function requested(goal){
 const q=goal.replace(/\s+/g,'')
 const rule=/(?:连续|连着|整条轴|整轴|全轴|多段|多处|多步|整轮|多次)(?:尝试|试算|试排|安排|检查)?(?:等球|等能量|爆发等待)/
 return rule.test(q)&&!new RegExp('(?:别|不|不想|不必|不用|无需|不要|不需要|不做)(?:再|尝试|试算|检查)?'+rule.source).test(q)
}
// Extra seeds are validation only. The explicit total is separate from
// the caller's selection budget, even when the total precedes that budget.
function expansion(goal){
 if(!requested(goal))return {selection:goal,expand:false}
 const rule=/(?:别|不要|不必|不用|不需要|无需|不想|不)?\s*(?:再)?扩(?:大|展)?(?:复测)?(?:至|到)\s*(\d+)\s*组(?:种子|样本|复测|对照)?/g
 let expand=false
 const selection=goal.replace(rule,(text,total)=>{
  if(/^(?:别|不|无需)/.test(text.trim()))return ' '
  if(+total!==64)throw Error('连续等球支持扩至 64 组。选时仍用原有组数，新增种子只验证。')
  expand=true
  return ' '
 })
 return {selection,expand}
}
// The first failure is the only observation made on an intact prefix.
// Never learn a delay from a later action in the same failed replay.
function proposals(batch,past){
 const buckets=new Map()
 for(const {seed,fault:f} of batch){
  const frames=f?.energy?.frames
  if(!f||f.step<=past||f.key!=='burst'||f.code!=='insufficient_energy'||!Number.isSafeInteger(frames)||frames<1||frames>120)continue
  const key=f.step+'/'+frames
  if(!buckets.has(key))buckets.set(key,{step:f.step,frames,seed,count:0,source:f.energy.source})
  const entry=buckets.get(key)
  entry.count++
  if(entry.source!==f.energy.source)entry.source=null
 }
 return [...buckets.values()].filter(t=>t.count>=2).sort((a,b)=>a.step-b.step||b.count-a.count||a.frames-b.frames)
}
const compact=f=>f?{step:f.step,event:f.event,code:f.code,reason:f.reason}:null
function compare(base,changed,step){
 const samples=base.map(({seed,fault,score},i)=>{
  if(changed[i].seed!==seed)throw Error('seed mismatch')
  return {seed,original:compact(fault),trial:compact(changed[i].fault),
   damage:paired.pair(score,changed[i].score,!fault&&!changed[i].fault)}
 })
 return {...outcome(samples,step),worse:samples.filter(s=>s.trial&&(!s.original||s.trial.step<s.original.step)).length}
}
function experiment({fixed,timed,focus,run,check,batch,progress,step,limited,expand=false}){
 const tested=fixed.length,attempts=[]
 const skip=reason=>({tested:0,canSave:false,attempts,text:'连续等球。'+reason})
 if(limited||step)return skip('整轴试排仅按测到的等球间隔调整。指定一步或固定帧数时，请单独试延后爆发。')
 if(timed.ignore||focus.some(r=>r.restart||r.retimed.buffer!==0)||fixed[0]?.fault)
  return skip('需要首组完整执行、遵守能量限制且没有试重起的零缓冲校时版。')
 if(tested<4)return skip('请至少用 4 组种子。')
 const limit=Math.min(4,Math.floor(96/tested))
 const each=batch??require('./video-resample.cjs').serial(run,check)
 let base=timed,marks=focus,samples=fixed,last=0,best
 const waits=[]
 for(let turn=0;turn<limit;turn++){
  const next=proposals(samples,last)[0]
  if(!next)break
  const {step,frames,seed}=next,i=step-1,s=base.steps[i]
  const record={...next,from:s.at,to:s.at+frames}
  attempts.push(record)
  last=step
  if(s.key!=='burst'||record.to>base.duration*60||record.to>=(base.steps[i+1]?.at??Infinity)){
   record.reason='跨过下一次输入或战斗终点';continue
  }
  // Measure only the contiguous animation/switch locks behind this burst.
  // Later, unrelated particle or cooldown stalls are never pulled in.
  const probe={...base,fixedSeed:seed,steps:base.steps.map((a,j)=>i===j?{...a,at:record.to}:a)}
  const correction=adjacent(probe,i,frames,run)
  const steps=correction?.plan.steps??probe.steps
  const candidate={...base,steps}
  if(steps.some((a,j)=>a.buffer!==0||a.at<timed.steps[j].at||a.at-timed.steps[j].at>120||
    a.at>base.duration*60||j>0&&a.at<=steps[j-1].at)){
   record.reason='后续帧号超时、重叠或移动超过 120 帧';continue
  }
  const follow=focus.map((r,j)=>({...r,retimed:steps[j]}))
  const nextSamples=[]
  each(fixed.map(x=>x.seed),[{plan:candidate,rows:follow}],([sample])=>{
   nextSamples.push(sample)
   progress?.({stage:'逐处试等球',done:turn*tested+nextSamples.length,limit:limit*tested})
  })
  const previous=compare(samples,nextSamples,step)
  record.follow=correction?.edits.length||0
  record.through=previous.throughAfter
  record.before=previous.before
  record.after=previous.after
  record.recovered=previous.fixed
  record.earlier=previous.worse
  if(!previous.fixed||previous.throughAfter<=previous.throughBefore){
   record.reason='未增加通过目标步的样本';continue
  }
  waits.push({...next,event:focus[i].event,slot:focus[i].slot,from:s.at,to:record.to,follow:record.follow})
  base=candidate;marks=follow;samples=nextSamples;last=step+record.follow
  const same=compare(fixed,samples,waits[0].step)
  // A local improvement may expose an earlier failure elsewhere. Retain
  // the exploratory prefix, but only a complete, non-losing candidate may
  // enter the holdout. Equal completion keeps the shorter modification.
  if(same.worse||same.after<=same.before||samples[0].fault){
   record.reason=same.worse?'仍有样本更早受阻':samples[0].fault?'首组仍受阻':'整轮完成数未增加';continue
  }
  if(best&&same.after<=best.same.after){record.reason='整轮完成数未进一步增加';continue}
  best={waits:[...waits],base,marks,same,selected:turn}
 }
 const remaining=proposals(samples,last).length
 if(!best)return {...skip(!attempts.length?'没有至少两组在相同帧数补足能量的爆发，未改时刻。':
  '首批试排缺少没有退化且能多打完整轮的方案，保留原时刻。'),limit,remaining}
 // Lock the candidate. These fresh seeds cannot change its timing, the
 // selected prefix or the number of attempts above.
 const original=[],proposed=[],validation=expand?64-tested:tested
 const seeds=Array.from({length:validation},(_,i)=>(timed.fixedSeed-1+tested+i)%4294967295+1)
 each(seeds,[{plan:timed,rows:focus},{plan:best.base,rows:best.marks}],([a,b],i)=>{
  original.push(a)
  proposed.push(b)
  progress?.({stage:'新种子整轮复核',done:i+1,limit:validation})
 })
 const {same,selected}=best
 const holdout=compare(original,proposed,best.waits[0].step)
 const edits=focus.flatMap((r,i)=>{
  const from=r.retimed.at,to=best.base.steps[i].at
  return from===to?[]:[{step:i+1,event:r.event,slot:r.slot,key:r.key,from,to,ms:r.ms,observed:r.frame}]
 })
 const maxShift=Math.max(...edits.map(e=>e.to-e.from))
 const canSave=holdout.after>holdout.before&&!holdout.worse
 const verdict=holdout.worse?'regressed':canSave?'improved':'unconfirmed'
 const warning=!canSave?(holdout.worse?'新种子中有 '+holdout.worse+' 组更早受阻。':'新种子未复现整轮收益。')+'保留原时刻。':
  [same,holdout].every(t=>t.damage.delta>0&&!t.damage.capped)?
   '两批都多打完整轮，平均 DPS 也提高。可另存副本复查。':'两批都多打完整轮，伤害提升未确认。可另存稳定性试验。'
 const earliestLoss=holdout.samples.find(s=>s.trial&&(!s.original||s.trial.step<s.original.step))
 const risk=earliestLoss?'种子 '+earliestLoss.seed+' 原来'+(earliestLoss.original?'在第 '+earliestLoss.original.step+' 步受阻':'打完')+
  '，等球后第 '+earliestLoss.trial.step+' 步先受阻。':''
 const text='连续等球，按首批选择'+best.waits.map(t=>'第 '+t.step+' 步 +'+t.frames+' 帧').join('、')+
  '。固定 '+edits.length+' 处帧号，最多后移 '+maxShift+' 帧。首批 '+tested+' 组，完整执行 '+
  same.before+' → '+same.after+' 组，新种子 '+validation+' 组，完整执行 '+holdout.before+' → '+holdout.after+' 组。'+warning+risk+
  (remaining?'还有 '+remaining+' 个后续间隔超出预算。':'')+'仅在模拟中检验零缓冲固定输入。'
 return {tested:tested+validation,expanded:validation>tested,canSave,verdict,seed:timed.fixedSeed,limit,remaining,attempts,selected,
  waits:best.waits,edits,maxShift,same,holdout,text}
}
module.exports={requested,expansion,proposals,compare,experiment}
