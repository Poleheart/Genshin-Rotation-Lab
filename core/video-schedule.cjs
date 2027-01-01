'use strict'
// Per-row time estimates can violate both animation locks and switch delays.
// Reuse the actual ordered replay as a feasible spacing proposal. Constrain
// each start to its replay frame plus non-decreasing extra delay. Weighted
// pool-adjacent-violators minimizes the squared shift in that family. Combat
// state still changes with time, so only expose a file after a fresh run.
const {prepare}=require('./action-macro.cjs')
// A held skill may resolve while the key is still lit. Allow the same
// short feedback delay as key-to-cast linking after a verified release.
// This never classifies an unassigned damage tick as a hit.
function sustainedSkill(events,input,ms){
 return input?.kind==='input'&&input.key==='skill'&&input.hold===true&&!input.clippedStart&&
  input.confidence!=='low'&&input.include!==false&&input.releaseMs>input.ms&&
  input.releaseMs-input.ms<=12000&&ms>=input.ms&&ms-input.ms<=12000&&ms<=input.releaseMs+600&&
  !events.some(e=>e.kind==='gap'&&e.ms>=input.ms&&e.ms<=Math.max(ms,input.releaseMs))
}
function project(offsets,weights){
 const blocks=[]
 for(let i=0;i<offsets.length;i++){
  const weight=weights[i]
  let b={end:i,weight,sum:weight*offsets[i]}
  while(blocks.length){
   const a=blocks.at(-1)
   if(a.sum*b.weight<=b.sum*a.weight)break
   blocks.pop()
   b={end:i,weight:a.weight+b.weight,sum:a.sum+b.sum}
  }
  blocks.push(b)
 }
 const result=[]
 for(const b of blocks)while(result.length<=b.end)result.push(Math.max(0,Math.round(b.sum/b.weight)))
 return result
}
function shape(r,a){
 return a&&r.slot-1===a.actor&&r.key===a.originKey
}
function signalMatches(r,a){
 if(r.cue?.startsWith('verdict'))return a.stage===['一段','二段','三段'][Number(r.cue.at(-1))-1]
 if(r.cue?.startsWith('spear'))return a.lance===Number(r.cue.at(-1))
 if(r.cue==='stance')return !a.stage
 if(r.cue==='phantasm')return a.phantasm===true
 if(r.cue==='ordinary')return a.ordinary===true
 return true
}
function chargeForms(bars=[]){
 const phantasm=new Set(),ordinary=new Set()
 for(const b of bars){
  const id=b[2]+'/'+b[0]
  if(b[4]==='幻戏')phantasm.add(id)
  if(typeof b[3]==='string'&&b[3].startsWith('普通重击'))ordinary.add(id)
 }
 return (actor,frame)=>{
  const id=actor+'/'+frame
  return {phantasm:phantasm.has(id),ordinary:ordinary.has(id)&&!phantasm.has(id)}
 }
}
function actions(p,r){
 const refs=prepare(p,r).rows.filter(a=>!a.skip&&!a.wait)
 if(p.team?.some(m=>m.id==='nefer')){
  // A valid charge command can turn into an ordinary charged attack or
  // spend time in Slither. Check the resolved form, not the startup label.
  const resolve=chargeForms(r.bars)
  for(const a of refs)if(a.originKey==='charge'&&p.team[a.actor]?.id==='nefer')
   Object.assign(a,resolve(a.actor,a.frame))
 }
 return refs
}
// A compacted rotation can consume an entirely different set of particles
// or resources. In that case solve a second, causal proposal from the
// observation clock itself. This queue is for discovering release times
// only. No queue, retries, extra actions or stat changes may survive export.
function feasibleStarts(current,selected,run){
 const proposed=current.steps.map((s,i)=>{
  const next=current.steps[i+1],before=current.steps[i-1]
  let at=s.at
  // The first active portrait can lag an actual character switch. Use
  // only the portion of the configured switch delay needed by the next
  // action, and never move it before the previous observation.
  if(s.key==='swap'&&next&&next.who===s.who&&next.key!=='swap'&&selected[i].source==='hud')
   at=Math.max((before?.at??0)+1,Math.min(at,next.at-(current.delay??0)))
  return {...s,at,buffer:-1}
 })
 const probe=run({...current,steps:proposed,duration:Math.min(600,current.duration+8)})
 const commands=new Map(probe.why.actions.map(a=>[a.id,a]))
 const waits=[],steps=[]
 for(const [i,s] of proposed.entries()){
  const a=commands.get(s.sid)
  if(a?.state!=='executed'||a.key!==s.key||a.actor!==s.who||!Number.isSafeInteger(a.start)||
     a.start<s.at||a.start>36000||a.start<=steps.at(-1)?.at)return null
  const energy=(a.waits||[]).filter(w=>w.code==='insufficient_energy').reduce((n,w)=>n+w.to-w.from,0)
  if(energy>0)waits.push({step:i+1,frames:energy})
  steps.push({...s,at:a.start,buffer:0})
 }
 return {steps,waits}
}
// F1 is at t=0. Count elapsed frames before rounding up, otherwise an
// action exactly on a whole second gets an extra second of empty time.
function replayDuration(steps,minimum=5){
 return Math.min(600,Math.max(minimum,Math.ceil((steps.at(-1).at-1)/60)+3))
}
function rerun(current,selected,steps,run,limit,manual){
 if(limit&&steps.at(-1).at>limit*60)
  return {issue:'校时后的末步超出'+(manual?'指定复算时长':'木桩计时段')+'。请核对末招、能量和冷却。'}
 const duration=limit||replayDuration(steps,current.duration)
 const plan={...current,steps,duration}
 const test=run(plan),checked=new Map(test.why.actions.map(r=>[r.id,r]))
 const failed=steps.findIndex(s=>checked.get(s.sid)?.state!=='executed'||checked.get(s.sid)?.start!==s.at)
 if(failed>=0||test.why.unrequested?.length)
  return {issue:failed>=0?'校时复算未通过第 '+(failed+1)+' 步。'+(checked.get(steps[failed].sid)?.reason||'请核对。'):
   '校时复算有未执行的动作。'}
 const actual=actions(plan,test)
 if(actual.length!==steps.length||!selected.every((r,i)=>shape(r,actual[i])&&actual[i].frame===steps[i].at))
  return {issue:'模拟出现额外动作或动作顺序改变。'}
 return {duration,actual,steps,hits:test.hits}
}
function projectRecording({rows,editor,replay,current,run,limit,manual=false}){
 const selected=rows.filter(r=>r.candidate),refs=actions(editor,replay)
 if(!selected.length||selected.length!==refs.length||!selected.every((r,i)=>shape(r,refs[i])))
  return {issue:'顺序版有未执行或额外动作，无法在保持动作一致的情况下校时。'}
 if(selected.some((r,i)=>r.restart&&(!signalMatches(r,refs[i])||!i||refs[i].frame-refs[i-1].frame<r.restartGap)))
  return {issue:'顺序版未复现第三枪后重起，请检查引擎版本或前一段动作。',refs}
 if(selected.some(r=>r.evidence==='input'))
  return {issue:'含真实按键尝试，保留这些时刻。仅在无按键画面模式下生成校时版。',refs}
 const weights=selected.map(r=>r.evidence==='estimate'?1:r.key==='swap'?2:r.source==='manual'?8:4)
 const offsets=project(selected.map((r,i)=>r.frame-refs[i].frame),weights)
 const proposed=selected.map((r,i)=>({...r.candidate,at:refs[i].frame+offsets[i]}))
 if(proposed.at(-1).at>36000||proposed.some((s,i)=>i&&proposed[i-1].at>=s.at))
  return {issue:'动作超出 600 秒或有同帧冲突，请分段核对。',refs}
 let result=rerun(current,selected,proposed,run,limit,manual)
 let energyWaits
 if(result.issue&&!selected.some(r=>r.restart)){
  const fallback=feasibleStarts(current,selected,run)
  if(fallback){
   result=rerun(current,selected,fallback.steps,run,limit,manual)
   energyWaits=fallback.waits
  }
 }
 if(result.issue)return {issue:result.issue,refs}
 const {steps,actual,duration}=result
 const delta=steps.map((s,i)=>s.at-selected[i].frame)
 const changes=[],shifts=[]
 for(const [i,r] of selected.entries()){
  r.retimed=steps[i]
  r.shift=delta[i]
  r.detail+='。校时版 F'+steps[i].at+(delta[i]?'（'+(delta[i]>0?'+':'')+delta[i]+' 帧）':'（原帧）')
  // A usable replay may still have waited an entire cooldown after a missed
  // action. Flag it even when every action and combo label now matches.
  if(Math.abs(delta[i])>Math.max(12,Math.ceil((r.windowMs||0)*.06))){
   r.shiftWarning=true
   r.detail+='。时差偏大，请回看前后动作是否漏记或冷却尚未结束'
   shifts.push(r.event)
  }
  const energy=energyWaits?.find(w=>w.step===i+1)
  if(energy){
   r.energyWait=energy.frames
   r.detail+='。本次样本等能量 '+r.energyWait+' 帧，建议检查接球、产球和起始能量'
  }
  if(!signalMatches(r,actual[i])){
   r.formMismatch=true
   r.detail+=r.cue==='phantasm'?'。模拟中没有发动幻戏，请检查草露、战技和冲刺':
    r.cue==='ordinary'?'。模拟未出现普通重击，请核对幻戏次数与动作来源':'。模拟动作段数与录像候选不一致'
   changes.push(r.event)
  }
 }
 return {refs,hits:result.hits,report:{duration,steps:steps.length,executed:steps.length,
  ...(energyWaits?{method:'readiness',energyWaits}:{}),
  changed:delta.filter(x=>x).length,maxShift:Math.max(...delta.map(Math.abs)),
  formChanges:changes.length,firstMismatch:changes[0]??null,
  reviewShifts:shifts.length,firstShift:shifts[0]??null}}
}
// A single long wait can pull an entire earlier block of timestamps back.
// Prefer a local gap in the evidence, then the worst adjacent jump, over
// the first row whose absolute offset happens to exceed the warning limit.
function reviewTiming(rows,video){
 const fit=video.retimed
 if(video.inputs)return
 const steps=rows.filter(r=>r.candidate)
 const at=r=>(r.ms/1000).toFixed(3)
 const conflict=!fit||fit.formChanges||fit.reviewShifts
 let jump,missing,cut
 for(let i=1;i<steps.length;i++){
  const prev=steps[i-1],next=steps[i],span=next.ms-prev.ms
  const delta=next.shift-prev.shift
  if(delta>45&&delta>(jump?.delta||0)&&(next.shiftWarning||prev.shiftWarning))
   jump={prev,next,delta}
  // A burst cut may hide the only frame of a normal. Mark the interval
  // for inspection without inventing a press or promoting a weak reading.
  if(!cut&&prev.evidence==='estimate'&&prev.key==='dash'&&next.key==='burst'&&next.evidence==='cast'&&
     prev.slot===next.slot&&steps[i-2]?.slot===prev.slot&&steps[i-2]?.cue?.startsWith('spear')&&
     next.windowMs>=28&&span>=510&&span<=940&&
     !rows.slice(prev.event,next.event-1).some(r=>r.evidence==='gap'||r.key==='attack'))
   cut={prev,next}
  if(conflict&&!missing&&prev.key==='dash'&&next.key==='dash'&&prev.evidence==='estimate'&&next.evidence==='estimate'&&
     next.slot===prev.slot&&span>=1000&&span<=2600&&steps[i-2]?.key==='attack'&&steps[i+1]?.key==='attack'&&
     steps[i-2].slot===prev.slot&&steps[i+1].slot===prev.slot&&
     !rows.slice(prev.event,next.event-1).some(r=>r.evidence==='gap'))
   missing={prev,next}
 }
 const severe=fit?.maxShift>45&&fit?.reviewShifts>0
 if(!severe&&!missing&&!cut)return
 const peak=severe&&steps.filter(r=>r.shiftWarning).sort((a,b)=>Math.abs(b.shift)-Math.abs(a.shift))[0]
 const {prev,next}=missing||cut||jump||{prev:peak,next:peak}
 const text=(missing?'两次冲刺之间没有识别到攻击，请回看 '+at(prev)+' 至 '+at(next)+' 秒。':
  cut?'请回看 '+at(prev)+' 至 '+at(next)+' 秒。冲刺后直接切入爆发特写，未确认中间有普攻。':
  jump&&next.energyWait?'录像 '+at(next)+' 秒这一步在当前样本中等了 '+next.energyWait+' 帧能量。请核对起始能量、产球和接球。':
  jump?'模拟器在 '+at(prev)+' 至 '+at(next)+' 秒间多等了 '+jump.delta+' 帧，请检查漏招、冷却和能量。':
  '请回看 '+at(peak)+' 秒附近的动作和冷却。')+
  (severe?'校时版最大调整 '+fit.maxShift+' 帧，暂不宜用作录像时间依据。':'')
 prev.timingWarning=text
 prev.detail+='。'+text
 return {event:prev.event,ms:prev.ms,endEvent:next.event,endMs:next.ms,
  kind:missing?'dashInterval':cut?'burstCut':jump?'wait':'shift',severe:!!severe,text}
}
module.exports={sustainedSkill,project,projectRecording,feasibleStarts,signalMatches,reviewTiming,actions,replayDuration,chargeForms}
