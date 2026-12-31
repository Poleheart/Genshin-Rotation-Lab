'use strict'
const paired=require('./video-paired-damage.cjs')
// Keep the proposal independent of the extra seeds. One burst may move.
// No retry, buffer, re-projection of later actions, or picking successful runs.
function requested(goal){
 const plain=goal.replace(/第\s*\d+\s*步(?:的)?/g,'').replace(/\s+/g,'')
 const rule=/(?:等球再(?:放|开|按|用)|晚开大|(?:爆发|大招|Q).{0,5}?(?:晚点|晚放|延后|推迟|晚按|等球|后移)|(?:延后|后移|推迟|晚点(?:开|放)?|晚按).{0,5}?(?:爆发|大招|Q)|试算等球)/i
 const negative=/(?:不要|不想|不需要|不用|无需|不做|不必|不|别)(?:再|把|只|试试|试一下|试算|验证|单独|尝试|让|开|做){0,4}(?:等球|试算等球|推迟|晚点|晚放|延后|晚按|后移|晚开大|(?:爆发|大招|Q).{0,5}?(?:晚点|晚放|延后|推迟|晚按|等球|后移))/i
 return rule.test(plain)&&!negative.test(plain)
}
function offset(goal){
 const text=goal.replace(/\s+/g,'')
 if(/(?:推迟|延后|后移|晚放|晚按|晚点)(?:爆发|大招|Q)?[+-]?\d+(?:\.\d+)?秒/i.test(text))return NaN
 const all=[...text.matchAll(/([+-]?\d+(?:\.\d+)?)(帧|毫秒|ms|[fF](?!\w))/g)]
 if(!all.length&&!/[零一二两三四五六七八九十百]+帧/.test(text))return
 // A missed or ambiguous constraint must not silently become a different
 // automatically chosen energy wait.
 if(all.length!==1||/[-~～至到、或和]\d+(?:帧|[fF])/.test(text)||all[0][2].length>1)return NaN
 return Number(all[0][1])
}
function choose(failures,step){
 const groups=failures.filter(f=>f.key==='burst'&&f.code==='insufficient_energy'&&(!step||step===f.step))
 const pick=groups.find(f=>f.energy?.times[0]?.count>=2)
 if(!pick)return
 const {frames,count,source}=pick.energy.times[0]
 if(!Number.isSafeInteger(frames)||frames<=0)return
 return {step:pick.step,event:pick.event,slot:pick.slot,ms:pick.ms,frames,count,source}
}
function outcome(samples,step){
 let before=0,after=0,gain=0,loss=0,earlier=0,throughBefore=0,throughAfter=0,fixed=0,relocated=0
 const obstacles=new Map()
 for(const {original:a,trial:b} of samples){
  if(!a)before++
  if(!b)after++
  if(a&&!b)gain++
  if(!a&&b)loss++
  if(a?.step<step)earlier++
  if(!a||a.step>step)throughBefore++
  if(!b||b.step>step)throughAfter++
  if(a?.step===step&&(!b||b.step>step)){
   fixed++
   if(b)relocated++
  }
  if(b&&(!a||a.step!==b.step||a.code!==b.code)){
   const k=b.step+'/'+b.code
   if(!obstacles.has(k))obstacles.set(k,{step:b.step,event:b.event,ms:b.ms,reason:b.reason,code:b.code,count:0})
   obstacles.get(k).count++
  }
 }
 const changed=[...obstacles.values()].sort((a,b)=>b.count-a.count||a.step-b.step)
 return {tested:samples.length,before,after,gain,loss,earlier,throughBefore,throughAfter,fixed,relocated,changed,samples,
  damage:paired.summarize(samples)}
}
function line(label,g){
 const f=g.changed[0]
 return label+' '+g.tested+' 组，完整执行 '+g.before+' → '+g.after+' 组，目标步通过 '+g.throughBefore+' → '+g.throughAfter+' 组。'+
  (g.earlier?g.earlier+' 组此前已受阻。':'')+(g.relocated?g.relocated+' 组通过目标步后又在后面受阻。':'')+
  (g.loss?g.loss+' 组原本能打完，改后失败。':'')+
  (f?f.count+' 组改后首次受阻变为第 '+f.step+' 步（'+f.reason+'）。':'')+g.damage.text
}
// A queue is a measuring instrument here. Stop at the first unchanged
// successor. Never let a later, unrelated energy wait change this trial.
function adjacent(plan,at,frames,run){
 if(at+1>=plan.steps.length)return
 const proposed=plan.steps.map((s,i)=>i>at?{...s,buffer:-1}:{...s})
 const commands=run({...plan,steps:proposed})?.why?.actions
 if(!commands)return
 const steps=[],edits=[]
 for(const [i,s] of plan.steps.entries()){
  const a=commands[i]
  if(!a||a.id!==s.sid||a.key!==s.key||a.actor!==s.who||a.state!=='executed'||
     !Number.isSafeInteger(a.start)||a.start<s.at||a.start>plan.duration*60||
     a.start<=steps.at(-1)?.at||s.buffer!==0)return
  if(i>at&&a.start===s.at)break
  if(a.start>s.at){
   if(i<=at||a.start-s.at>frames||!a.waits?.length||
      a.waits.some(w=>!['queue','animation','action_interval','entry','swap'].includes(w.code)))return
   edits.push({step:i+1,from:s.at,to:a.start})
  }
  steps.push({...s,at:a.start})
 }
 if(!edits.length)return
 return {plan:{...plan,steps:steps.concat(plan.steps.slice(steps.length))},edits}
}
function conclusion(same,holdout){
 if(same.loss||holdout.loss)return {verdict:'regressed',note:'有原本能完成的样本改后掉招，建议保留原时刻。'}
 if(!same.gain)return {verdict:'no_gain',note:'选时样本的完整执行数没有增加，暂保留原时刻。'}
 if(!holdout.gain)return {verdict:'unconfirmed',note:'新种子没有复现完整收益，暂保留原时刻。'}
 // Completion and damage are separate outcomes. An HP cap, a missing
 // pair or a drop in one batch cannot support a damage recommendation.
 const batches=[same.damage,holdout.damage]
 if(batches.some(d=>d.paired<d.tested||d.capped||d.tested<2))
  return {verdict:'improved',note:'两批完整执行数均增加。伤害对照受限，先保留原时刻。'}
 if(batches.some(d=>d.delta<=0))
  return {verdict:'improved',note:'两批完整执行数均增加，但平均 DPS 没有在两批中都上升。先保留原时刻。'}
 return {verdict:'improved',note:'两批完整执行数均增加，可在副本中核对。'}
}
function experiment({fixed,failures,step,timed,focus,run,check,progress,frames}){
 const skip=text=>({tested:0,text})
 let pick
 if(frames!==undefined){
  if(!Number.isSafeInteger(frames)||frames<=0)return skip('请只指定一个正整数帧数，例如「录像第 24 步爆发延后 15 帧」。')
  if(!step)return skip('请注明要延后的爆发步号。未自动更换步骤或帧数。')
  if(timed.steps[step-1]?.key!=='burst')return skip('第 '+step+' 步不是爆发，未试改。')
  const {event,slot,ms}=focus[step-1]
  pick={step,event,slot,ms,frames,manual:true}
 }else{
  if(timed.ignore)return skip('当前忽略爆发能量限制，未试算等球。')
  pick=choose(failures,step)
 }
 if(!pick)return skip((step?'第 '+step+' 步':'本轮')+'没有至少两组在相同时差补足能量的爆发，未试改。')
 const i=pick.step-1,source=timed.steps[i],to=source?.at+pick.frames
 if(source?.key!=='burst'||source.buffer!==0||!Number.isSafeInteger(to)||to>timed.duration*60||
    to>=(timed.steps[i+1]?.at??Infinity))return skip('延后会越过下一次输入或复算终点，保留原时刻。')
 const steps=timed.steps.map((s,n)=>n===i?{...s,at:to}:s)
 const variant={...timed,steps}
 const link=adjacent(variant,i,pick.frames,run)
 const candidates=(link?[variant,link.plan]:[variant]).map(p=>({plan:p,
  rows:focus.map((r,n)=>({...r,retimed:p.steps[n]})),primary:[],extra:[]}))
 const evaluate=(p,rows,seed)=>{
  const current={...p,fixedSeed:seed},report=run(current)
  return {seed,fault:check(rows,current,report,true),score:paired.snapshot(current,report)}
 }
 const compact=f=>f?{step:f.step,code:f.code,reason:f.reason,event:f.event,ms:f.ms}:null
 const n=fixed.length
 function compare(t,base){
  const b=evaluate(t.plan,t.rows,base.seed)
  return {seed:base.seed,original:compact(base.fault),trial:compact(b.fault),
   damage:paired.pair(base.score,b.score,!base.fault&&!b.fault)}
 }
 for(const current of fixed){
  for(const t of candidates)t.primary.push(compare(t,current))
  progress?.({stage:'只延后一次爆发',done:candidates[0].primary.length,limit:n})
 }
 for(let k=0;k<n;k++){
  const seed=(timed.fixedSeed-1+n+k)%4294967295+1
  const original=evaluate(timed,focus,seed)
  for(const t of candidates)t.extra.push(compare(t,original))
  progress?.({stage:'独立种子对照',done:k+1,limit:n})
 }
 const summarize=({primary,extra})=>{
  const same=outcome(primary,pick.step),holdout=outcome(extra,pick.step)
  const {verdict,note}=conclusion(same,holdout)
  return {same,holdout,verdict,text:line(pick.manual?'首批样本':'选时样本',same)+line('新种子',holdout)+note}
 }
 const first=summarize(candidates[0])
 const next=link?{edits:link.edits,...summarize(candidates[1])}:null
 const edits=next?.edits.map(e=>'第 '+e.step+' 步 +'+(e.to-e.from)+' 帧')
 const detail=next?'另测相邻接招，'+edits.slice(0,3).join('、')+(edits.length>3?'等 '+edits.length+' 步':'')+'。'+next.text:''
 const text='仅把第 '+pick.step+' 步爆发延后 '+pick.frames+' 帧（F'+source.at+' → F'+to+'），其他输入帧不动。'+
  (pick.manual?'帧数由本次目标指定。':'依据是 '+pick.count+' 组在这个间隔补足能量。')+first.text+detail+'未修改排轴。'
 return {...pick,from:source.at,to,tested:n*2,...first,...next&&{adjacent:next},text}
}
module.exports={requested,offset,experiment,outcome,choose,adjacent}
