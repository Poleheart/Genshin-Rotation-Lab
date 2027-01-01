'use strict'
const paired=require('./video-paired-damage.cjs')
const {feasibleStarts}=require('./video-schedule.cjs')

// Only inferred starts can be perturbed. An observed cast, manual input,
// swap, cooldown, hit or gap never becomes a free fitting parameter.
function requested(goal){
 const pattern=/(?:试调|微调|试算|调整)(?:一下)?(?:录像|视频)?(?:估算|估计|推测)(?:的)?起手|(?:缩小|减少|减小)(?:录像|视频)?校时(?:的)?(?:误差|偏移|时差)/
 return pattern.test(goal)&&!new RegExp('(?:不|不要|不用|无需|不必|不想|不需要|别|禁止)\\s*(?:再)?(?:'+pattern.source+')').test(goal)
}
function choices(focus,limit){
 const options=[],seen=new Set()
 const eligible=r=>r.evidence==='estimate'&&r.candidate&&['attack','dash','charge','skill'].includes(r.key)&&r.windowMs>0&&r.confidence!=='low'&&
  ['meter','floating','hud'].includes(r.source)&&!r.restart
 const selected=focus.filter(eligible)
 if(!selected.length)return options
 const groups=new Map()
 for(const r of selected){
  const k=r.slot+'/'+r.key
  if(!groups.has(k))groups.set(k,{slot:r.slot,key:r.key,label:r.action,count:0})
  groups.get(k).count++
 }
 const kinds=[...groups.values()].sort((a,b)=>b.count-a.count||a.slot-b.slot||a.key.localeCompare(b.key))
 function add(label,when,delta){
  if(options.length>=limit)return
  const shifts=focus.map((r,i)=>{
   if(!eligible(r)||!when(r)||i===0||Math.abs(delta)>Math.floor(r.windowMs*.06))return 0
   return delta
  })
  const steps=focus.map((r,i)=>({...r.candidate,at:r.candidate.at+shifts[i]}))
  if(!shifts.some(Boolean)||steps.some((s,i)=>s.at<1||s.at>36000||i&&steps[i-1].at>=s.at))return
  const key=shifts.join()
  if(seen.has(key))return
  seen.add(key)
  options.push({label:label+(delta>0?'推迟 ':'提前 ')+Math.abs(delta)+' 帧',steps,shifts})
 }
 for(const delta of [-1,1])add('估计起手统一',()=>true,delta)
 // Sample different skills before trying larger offsets. Do not derive
 // a search direction from the subsequent, independent simulation seeds.
 for(const kind of kinds)for(const delta of [-1,1])
  add(kind.label+'的估计起手',r=>r.slot===kind.slot&&r.key===kind.key,delta)
 for(const delta of [-2,2,-3,3])add('估计起手统一',()=>true,delta)
 return options
}
function metric(focus,steps){
 let max=0,maxStep=0,warnings=0,total=0
 for(const [i,r] of focus.entries()){
  const diff=Math.abs(steps[i].at-r.frame)
  total+=diff
  if(diff>max){max=diff;maxStep=i+1}
  if(diff>Math.max(12,Math.ceil((r.windowMs||0)*.06)))warnings++
 }
 return {max,maxStep,warnings,total}
}
function experiment({fixed,timed,focus,video,run,check,batch,progress,budget}){
 const trials=[]
 const skip=reason=>({tested:trials.length,canSave:false,trials,text:'估计起手试算。'+reason})
 if(video.inputs||timed.ignore||focus.some(r=>r.restart||r.evidence==='input'||!r.candidate||r.candidate.at!==r.frame))
  return skip('请使用未忽略能量、未试重起且没有按键回显的画面草稿。')
 if(fixed.length<2||fixed[0].fault)return skip('需要首组种子能完整执行校时版，并留出另一组复核。')
 const options=choices(focus,Math.min(8,budget))
 if(!options.length)return skip('缺少有采样范围的可调整起手，或调整后存在同帧冲突。')
 const before=metric(focus,timed.steps)
 if(!before.max)return skip('当前校时帧已与观察帧相符。')
 let best,fit
 const neutral=video.retimed?.method==='readiness'?timed:feasibleStarts({...timed,steps:focus.map(r=>r.candidate)},focus,run)
 const report=(stage,done,limit)=>progress?.({stage,done,limit})
 for(const option of options){
  const row={label:option.label,adjusted:option.shifts.filter(Boolean).length}
  trials.push(row)
  report('试调估计起手',trials.length,options.length)
  const proposal=feasibleStarts({...timed,steps:option.steps},focus,run)
  if(!proposal){row.reason='排队仍有未执行动作';continue}
  if(proposal.steps.at(-1).at>timed.duration*60){row.reason='超出复算区间';continue}
  if(neutral&&neutral.steps.every((s,i)=>proposal.steps[i].at===s.at)){
   row.reason='排队后帧号与未调起手时相同';continue
  }
  const candidate={...timed,steps:proposal.steps}
  const marks=focus.map((r,i)=>({...r,retimed:proposal.steps[i]}))
  const fault=check(marks,candidate,run(candidate),true)
  if(fault){row.reason='第 '+fault.step+' 步'+fault.reason;continue}
  const m=row.after=metric(focus,candidate.steps)
  // Require a real reduction in the worst shift and no increase in
  // total absolute error or in the number of review points.
  if(m.max>=before.max||m.total>before.total||m.warnings>before.warnings){
   row.reason='未同时改善最大时差并守住总时差与疑点数';continue
  }
  const wins=!fit||m.max<fit.max||m.max===fit.max&&(m.warnings<fit.warnings||
   m.warnings===fit.warnings&&m.total<fit.total)
  if(wins){fit=m;best={candidate,marks,option,index:trials.length-1}}
 }
 if(!best)return {...skip('已试 '+trials.length+' 组，未找到复算通过且整体时差更小的方案。原校时版不变。'),before}
 const {candidate,marks,option,index}=best
 const edits=[]
 for(const [i,r] of focus.entries()){
  const from=timed.steps[i].at,to=candidate.steps[i].at
  if(from!==to||option.shifts[i])edits.push({step:i+1,event:r.event,slot:r.slot,key:r.key,
   ms:r.ms,observed:r.frame,from,to,offset:option.shifts[i]})
 }
 const samples=[]
 let passed=0,original=0,improved=0,worse=0
 const each=batch??require('./video-resample.cjs').serial(run,check)
 each(fixed.slice(1).map(x=>x.seed),[{plan:candidate,rows:marks}],([trial],i)=>{
  const {seed,fault,score}=fixed[i+1],next=trial.fault
  const damage=paired.pair(score,trial.score,!fault&&!next)
  if(!fault)original++
  if(!next)passed++
  if((fault?.step??Infinity)<(next?.step??Infinity))improved++
  if((fault?.step??Infinity)>(next?.step??Infinity))worse++
  samples.push({seed,damage,before:fault?.step??null,after:next?.step??null,
   beforeReason:fault?.reason??null,reason:next?.reason??null})
  report('固定微调帧复测',samples.length,fixed.length-1)
 })
 const damage=paired.summarize(samples.map(s=>({strict:s.before,queued:s.after,damage:s.damage})))
 const holdout={tested:samples.length,original,passed,improved,worse,samples,damage}
 const caution=worse>0?'有 '+worse+' 组更早受阻，请保留原版对照。':
  passed<samples.length?'仍有受阻样本，请检查最早未出手的步骤。':'本批复测均打完。'
 const text='只用首组种子选择「'+option.label+'」。最大校时偏移 '+before.max+' → '+fit.max+' 帧，时差较大的步骤 '+
  before.warnings+' → '+fit.warnings+'。固定所选帧号，另用 '+samples.length+' 个种子，打完 '+original+' → '+passed+' 组。'+caution+
  '这只是一种模拟对齐假设，保留录像、原校时版和技能参数。'
 return {tested:trials.length,trials,selected:index,seed:fixed[0].seed,canSave:true,before,after:fit,edits,holdout,text}
}
module.exports={requested,choices,metric,experiment}
