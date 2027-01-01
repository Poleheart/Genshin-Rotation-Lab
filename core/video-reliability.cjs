'use strict'
const {actions,signalMatches}=require('./video-schedule.cjs')
const paired=require('./video-paired-damage.cjs')

// Use the failed replay itself. Never carry an energy snapshot across
// another input, a field change, a different resource or a changed cost.
function energyWindow(plan,report,i,observation){
 const step=plan.steps[i],at=observation??step?.at,who=step?.who
 if(plan.ignore||step?.key!=='burst'||step.buffer!==0||!Number.isInteger(at)||!Number.isInteger(who))return
 const status=f=>{
  const frame=report.frames?.[f],b=frame?.[7]?.[who]?.[17]
  if(frame?.[0]!==who||!b||b.ignoreEnergy!==false||b.resource&&b.resource!=='能量'||
    !Number.isFinite(b.value)||b.value<0||!Number.isFinite(b.burstCost)||b.burstCost<=0)return
  return b
 }
 const first=status(at)
 if(!first)return
 if(first.value>=first.burstCost)return observation!=null?{ready:true,value:first.value,cost:first.burstCost}:undefined
 // For an observed frame earlier than a corrected burst, stop at that
 // burst. Never credit particles received after the action to its wait.
 const end=Math.min(observation!=null?step.at+1:Infinity,plan.steps[i+1]?.at??Infinity,Math.floor(plan.duration*60)+1)
 if(!Number.isSafeInteger(end)||end<=at)return
 const result={value:first.value,cost:first.burstCost,gap:+(first.burstCost-first.value).toFixed(3),
  frames:null,observed:0,source:null}
 for(let f=at+1;f<end;f++){
  const b=status(f)
  if(!b||b.burstCost!==first.burstCost)break
  result.observed++
  if(b.value<first.burstCost)continue
  result.frames=f-at
  // Retain a short label from a positive, same-frame energy log. Several
  // credit events in the same frame do not establish a single cause.
  const sources=new Set()
  for(const [frame,actor,type,label] of report.events||[]){
   if(frame!==f||actor!==who||type!=='元素能量'||typeof label!=='string')continue
   const hit=/^([\p{Script=Han}·]{2,36})(?: × [\d.]+)?　([\d.]+) → ([\d.]+)$/u.exec(label)
   if(hit&&+hit[3]>+hit[2])sources.add(hit[1])
  }
  result.source=sources.size===1?[...sources][0]:null
  break
 }
 return result
}

function energySummary(traces,earlier=false){
 const gaps=traces.map(t=>t.gap),groups=new Map()
 for(const t of traces){
  if(t.frames===null)continue
  if(!groups.has(t.frames))groups.set(t.frames,{frames:t.frames,count:0,source:t.source})
  const group=groups.get(t.frames)
  group.count++
  if(group.source!==t.source)group.source=null
 }
 const times=[...groups.values()].sort((a,b)=>b.count-a.count||a.frames-b.frames)
 const min=Math.min(...gaps),max=Math.max(...gaps),missing=traces.filter(t=>t.frames===null).length
 const samples=times.slice(0,3).map(t=>t.count+' 组在 '+t.frames+' 帧后达到门槛'+(t.source?'（'+t.source+'）':''))
 if(times.length>3)samples.push('另有 '+(times.length-3)+' 种时差')
 if(missing)samples.push(missing+' 组在可追踪区间内未见补足')
 const text=traces.length+' 组可读，'+(earlier?'原片对应帧还差 ':'尝试施放时还差 ')+min+(max!==min?' 至 '+max:'')+' 点能量。'+
  samples.join('，')+(earlier?'。只追踪至校时后的这一招。':'。只追踪到下一次输入前，能量足够仍需检查后续衔接。')
 return {count:traces.length,min,max,times,missing,text}
}

// The largest wait chosen while fitting the first seed need not be the
// first failure on another seed. Read the existing fixed-clock reports.
// Discard a changed prefix or an observation before the previous input.
function waitChecks(focus,plan){
 const waits=[]
 if(!plan.ignore)for(const [i,r] of focus.entries()){
  if(r.key==='burst'&&r.energyWait>0&&r.retimed?.buffer===0&&r.frame>0&&r.retimed.at>r.frame)
   waits.push({step:i+1,event:r.event,ms:r.ms,slot:r.slot,frame:r.frame,at:r.retimed.at,wait:r.energyWait,
    ready:0,earlier:0,unknown:0,samples:[]})
 }
 return {
  probes:waits.map(({step,frame})=>({step,frame})),
  observe(report,fault,seed,readings){
   for(const [i,w] of waits.entries()){
    if(fault&&fault.step<w.step){w.earlier++;continue}
    if((plan.steps[w.step-2]?.at??0)>=w.frame){w.unknown++;continue}
    const e=readings?readings[i]:energyWindow(plan,report,w.step-1,w.frame)
    if(!e){w.unknown++;continue}
    if(e.ready)w.ready++
    else w.samples.push({seed,...e})
   }
  },
  result(){
   for(const w of waits){
    w.missing=w.samples.length
    if(w.missing)w.energy=energySummary(w.samples,true)
    w.text='第 '+w.step+' 步，原片 '+(w.ms/1000).toFixed(3)+' 秒。生成校时版时等能量 '+w.wait+' 帧。'+
     '按相同的前序输入复看原片对应帧，'+w.ready+' 组能量已足，'+w.missing+' 组不足。'+
     (w.earlier?w.earlier+' 组此前已受阻，另计。':'')+(w.unknown?w.unknown+' 组无法判读。':'')+
     (w.energy?.text??'')+'能量读数来自模拟，不能证明原片中按下了爆发。'
   }
   return waits.sort((a,b)=>b.wait-a.wait||a.step-b.step)
  }
 }
}

// Retiming is performed once, outside this experiment. Never re-project
// against the seed that is supposed to test the fixed input times.
function check(rows,plan,report,timed){
 const commands=report.why.actions
 function fail(i,code,reason){
  const row=rows[i]
  return {step:i+1,event:row?.event??null,ms:row?.ms??null,slot:row?.slot??null,
   key:row?.key??null,frame:row?.retimed?.at??null,code,reason}
 }
 let played
 for(const [i,r] of rows.entries()){
  const a=commands[i],s=r.retimed
  if(!a)return fail(i,'deadline','截至战斗结束仍未出手')
  if(a.key!==s.key||a.actor!==s.who||timed&&a.id!==s.sid)return fail(i,'order','动作或队员顺序变化')
  if(a.state!=='executed'||!Number.isInteger(a.start)){
   const wait=a.waits?.at(-1)
   const fault=fail(i,wait?.code||a.state||'blocked',a.reason||wait?.reason||'动作未执行')
   if(timed&&fault.code==='insufficient_energy'&&a.requested===s.at){
    const sample=energyWindow(plan,report,i)
    if(sample)fault.energy=sample
   }
   return fault
  }
  if(a.start>plan.duration*60)return fail(i,'deadline','超过战斗截止帧')
  if(timed&&a.start!==s.at)return fail(i,'late','未按校时帧出手')
  // An earlier wrong combo is the first divergence even when a later
  // burst runs out of energy. Keep the two checks in chronological order.
  if(!played&&(timed||report.why.aligned))played=actions(plan,report)
  if(played){
   const actual=played[i]
   if(!actual||actual.actor!==r.slot-1||actual.originKey!==r.key||actual.frame!==a.start)
    return fail(i,'order','动作轨道与施放记录不符')
   if(!signalMatches(r,actual))return fail(i,'form',r.cue==='phantasm'?'未发动幻戏':r.cue==='ordinary'?'未发动普通重击':'实际连段与观察不符')
  }
 }
 if(report.why.unrequested?.length||commands.length!==rows.length)return fail(rows.length,'extra','动作总数发生变化')
 if(!played)return fail(0,'order','动作轨道未能逐一对应')
 return played.length===rows.length?null:fail(rows.length,'extra','模拟出现额外动作')
}
function tally(misses){
 const groups=new Map()
 for(const {seed,fault} of misses){
  if(!fault)continue
  const key=fault.step+'/'+fault.code
  if(!groups.has(key))groups.set(key,{...fault,firstSeed:seed,count:0,traces:[]})
  if(fault.energy)groups.get(key).traces.push(fault.energy)
  groups.get(key).count++
 }
 return [...groups.values()].map(({traces,...g})=>traces.length?{...g,energy:energySummary(traces)}:g)
  .sort((a,b)=>b.count-a.count||a.step-b.step)
}
function analyze({plan,video,rows,run,progress,budget,step,delay=false,tune=false,sequence=false,expand=false,frames}){
 const skip=reason=>({tested:0,text:'换种子复算暂不可用。'+reason})
 if(video.inputs)return skip('保留实际按键时刻。请用纯画面草稿检查校时版。')
 if(video.timer?.issue||video.afterTimer)return skip('请先核对倒计时与片尾动作。')
 const focus=rows.filter(r=>r.retimed),fit=video.retimed
 if(step>video.steps)return skip('录像草稿共有 '+video.steps+' 步，请核对指定步号。')
 if(!fit||fit.formChanges||!focus.length||fit.steps!==focus.length||fit.executed!==fit.steps||
    !video.editor?.steps||focus.some((r,i)=>r.draftStep!==i+1||r.retimed.buffer!==0))
  return skip('请先完成零缓冲校时并核对动作段数。')
 const count=Math.min(budget,32)
 if(count<2)return skip('至少需要 2 组对照。')
 const common={...plan,iterations:1,duration:fit.duration,cycles:1}
 const timed={...common,steps:focus.map(r=>r.retimed),interactive:{version:1,initial:video.initialSlot-1}}
 const plain={...common,steps:focus.filter(r=>r.editor).map(r=>r.editor)}
 delete plain.interactive
 if(plain.steps.length!==video.editor.steps)return skip('请重新生成动作顺序。')
 // Each seed is paired across both modes. A replay error is not a missed
 // action, so never silently include it in the denominator.
 const {withBatch}=require('./video-resample.cjs')
 return withBatch({plan:timed,count,run,check},batch=>compareBatches({
  batch,focus,timed,plain,video,count,step,run,progress,delay,sequence,tune,expand,frames,budget
 }))
}
function compareBatches({batch,focus,timed,plain,video,count,step,run,progress,delay,sequence,tune,expand,frames,budget}){
 const fixed=[],ordered=[],waits=waitChecks(focus,timed)
 const seeds=Array.from({length:count},(_,i)=>(timed.fixedSeed-1+i)%4294967295+1)
 batch(seeds,[{plan:timed,rows:focus,probes:waits.probes},{plan:plain,rows:focus,timed:false}],([a,b],i)=>{
  waits.observe(null,a.fault,a.seed,a.readings)
  fixed.push(a)
  ordered.push(b)
  progress?.({stage:'校时版与顺序版复算',done:i+1,limit:count})
 })
 const result=list=>({passed:list.filter(x=>!x.fault).length,firstFailures:tally(list)})
 const strict=result(fixed),queued=result(ordered)
 const head=strict.firstFailures[0],energyWaits=waits.result()
 const earliest=strict.firstFailures.slice().sort((a,b)=>a.step-b.step||b.count-a.count)[0]
 const first=earliest?'校时版最早在第 '+earliest.step+' 步受阻，'+earliest.count+' 组首先在此遇到'+earliest.reason+'。':''
 let requested
 if(step){
  const input=focus[step-1]
  const atStep=list=>{
   const earlier=list.filter(x=>x.fault&&x.fault.step<step).length
   const failures=tally(list.filter(x=>x.fault?.step===step))
   const failed=failures.reduce((n,x)=>n+x.count,0)
   return {earlier,failed,passed:count-earlier-failed,failures}
  }
  const fixedStep=atStep(fixed),orderStep=atStep(ordered)
  const detail=fixedStep.failures.map(x=>x.count+' 组'+x.reason+'。'+(x.energy?.text??'')).join('')
  const text='录像草稿第 '+step+' 步，'+input.slot+' 号位，原片 '+(input.ms/1000).toFixed(3)+' 秒。'+
   '校时版 '+fixedStep.passed+' 组通过此步，'+fixedStep.failed+' 组首先在这里受阻，'+fixedStep.earlier+' 组在此前已受阻。'+
   detail+'顺序版 '+orderStep.passed+' 组通过此步。'
  requested={step,event:input.event,ms:input.ms,slot:input.slot,key:input.key,strict:fixedStep,queued:orderStep,text}
 }
 let trial
 if(delay){
  try{
   trial=require('./video-delay.cjs').experiment({fixed,failures:strict.firstFailures,step,timed,focus,run,check,batch,progress,frames})
  }catch{
   trial={tested:0,text:'延后对照未完成，只保留原先的完整复测。'}
  }
 }
 let sequenceTrial
 if(sequence){
  try{sequenceTrial=require('./video-wait-sequence.cjs').experiment({fixed,timed,focus,run,check,batch,progress,step,expand,limited:frames!==undefined})}
  catch{sequenceTrial={tested:0,canSave:false,text:'连续等球试排未完成，保留原版复测。'}}
 }
 let fitTrial
 if(tune){
  try{fitTrial=require('./video-fit-trial.cjs').experiment({fixed,timed,focus,video,run,check,batch,progress,budget})}
  catch{fitTrial={tested:0,canSave:false,text:'微调过程未完成，保留原校时版与顺序版的对照。'}}
 }
 const samples=fixed.map(({seed,fault,score},i)=>({seed,strict:fault?.step??null,queued:ordered[i].fault?.step??null,
  ...fault?.energy&&{energy:fault.energy},damage:paired.pair(score,ordered[i].score,!fault&&!ordered[i].fault)}))
 const damage=paired.summarize(samples)
 const groups=damage.byCompletion
 let suggestion=''
 if(groups&&count>=8&&!damage.capped&&!timed.ignore){
  if(groups.baselineOnly.count&&groups.candidateOnly.count)
   suggestion='两版各有能打完而另一版受阻的样本，先回看各自首次受阻的动作。'
  else if(groups.candidateOnly.count&&!groups.baselineOnly.count&&queued.passed===count&&damage.delta>0)
   suggestion='这批样本优先用顺序版检查整条循环，保留校时版核对原片时刻。'
  else if(groups.baselineOnly.count&&!groups.candidateOnly.count&&strict.passed===count&&damage.delta<0)
   suggestion='这批样本优先用校时版核对完整执行。'
 }
 const text=(sequenceTrial?.text??'')+(fitTrial?.text??'')+suggestion+(trial?.text??'')+'同一组 '+count+' 个种子，'+timed.duration+' 秒内校时版完整执行 '+strict.passed+' 组，顺序版 '+queued.passed+' 组。'+
  (energyWaits.length||requested||earliest!==head?first:'')+(energyWaits[0]?.text??'')+
  '顺序版减校时版，'+damage.text+
  (requested?requested.text:head?.ms!=null?'校时版有 '+head.count+' 组最先在第 '+head.step+' 步受阻，'+head.reason+'。回看 '+(head.ms/1000).toFixed(3)+' 秒。'+
   (head.energy?.text??(head.code==='insufficient_energy'?'优先核对开局能量和接球，再决定是否为爆发留出等待。':'')):'')+
  (timed.ignore?'当前忽略爆发能量限制。':'')+'这只表示模拟对随机种子的敏感程度。'
 return {tested:count,duration:timed.duration,steps:focus.length,strict,queued,...requested&&{requested},...trial&&{trial},
  samples,damage,...sequenceTrial&&{sequenceTrial},...fitTrial&&{fitTrial},...energyWaits.length&&{energyWaits},...suggestion&&{suggestion},text}
}
module.exports={check,tally,analyze,energyWindow,waitChecks}
