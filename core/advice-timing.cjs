'use strict'
// The probe replays single-frame attempts offline. Verify actual press frames:
// an automatic margin can otherwise absorb a requested nudge or move other keys.
const {prepare,timeline}=require('./action-macro.cjs')
const windows=require('./advice-window.cjs')
const count=r=>({ok:r.passed,lost:r.lost,changed:r.changed,hitChanges:r.differentHits,risks:r.risks})
const failed=r=>r.lost+r.changed+r.differentHits
function firstIssue(run){
 const at=run.rows.find(r=>r.state!=='已出手'||r.hitChange)||run.rows.find(r=>r.risk)
 if(!at)return null
 return {step:at.index+1,ordinal:at.ordinal,frame:at.at,
  reason:at.why||(at.hitChange?'命中数 '+at.expectedHits+' → '+at.hits:at.risk)}
}
function shifts(options,list,i,delta,mode){
 const now=list[i],next=list[i+1]
 const nudge={[now.ordinal]:delta}
 if(mode==='single'&&next)nudge[next.ordinal]=-delta
 return {...options,nudge}
}
function targets(strokes,opt){
 let ranked=[]
 const stage=/第?([一二三123](?:\s*[和及、,，]\s*第?[一二三123])*)\s*段\s*(?:特殊)?(?:[Ee]|裁灭)/.exec(opt.goal)?.[1]
 const want=stage?new Set((stage.match(/[一二三123]/g)||[]).map(x=>({'1':'一','2':'二','3':'三'}[x]||x)+'段')):null
 const after=/(?:后|接).{0,5}(普攻|普工|首枪|枪击|[Aa])/.test(opt.goal)
 for(let i=1;i<strokes.length;i++){
  const a=strokes[i],prev=strokes[i-1]
  if(opt.step&&a.index+1!==opt.step||opt.repeat&&a.repeat!==opt.repeat||
    opt.cycle&&a.cycle!==opt.cycle||opt.slot&&a.actor+1!==opt.slot)continue
  if(opt.step&&!opt.repeat&&a.repeat>1)continue
  if(opt.step&&a.auto)continue
  if(!opt.step&&want&&(!want.has(after?prev.stage:a.stage)||after&&a.kind!=='attack'))continue
  let score=0
  if(a.risk)score+=90
  if(prev.stage)score+=75
  if(a.stage)score+=65
  if(a.kind==='dash')score+=55
  if(a.auto||a.kind==='swap')score+=35
  if(a.kind==='burst')score+=25
  if(/闪避|冲刺/.test(opt.goal)&&a.kind==='dash')score+=140
  if(/普攻|普工|枪/.test(opt.goal)&&a.kind==='attack')score+=35
  if(/切人|换人/.test(opt.goal)&&(a.auto||a.kind.startsWith('swap')))score+=130
  if(opt.step||want)score=0
  ranked.push({i,score})
 }
 const seen=new Set(),steps=new Set(),first=[],more=[]
 const unique=ranked.sort((a,b)=>b.score-a.score).filter(({i})=>{
  const a=strokes[i],key=[a.index,a.kind,a.stage].join('/')
  if(seen.has(key))return false
  seen.add(key);return true
 }).map(t=>t.i)
 for(const i of unique){
  const n=strokes[i].index
  if(steps.has(n))more.push(i)
  else{first.push(i);steps.add(n)}
 }
 return [...first,...more]
}
function runTiming(ctx){
 const {options:o,plan,base,execute,summary,rows,progress}=ctx
 const tape=prepare(plan,base)
 const options={pacing:o.pacing==='auto'?(tape.measured04?'measured':'original'):o.pacing}
 if(o.endStep){
  options.scope='selected';options.selection=Array.from({length:o.endStep},(_,i)=>i)
  if((plan.cycles||1)>1&&plan.steps.some((s,i)=>i<o.endStep&&(s.zone??1)===1))
   throw Error('选区进入多轮循环，请用完整时间线并指定要检查的步骤和轮次')
 }
 const t=timeline(tape,options)
 if(t.errors.length)throw Error(t.errors[0])
 const list=t.strokes
 const probe=opts=>execute({cmd:'macro-probe',plan,tape,options:opts})
 const baseRun=probe(options),cause=firstIssue(baseRun)
 const info=summary.timing={...count(baseRun),pacing:t.pacing,inputs:list.length,absent:t.absent,
  manual:t.manual,first:cause,endStep:o.endStep||null,beyond:t.beyond,
  mode:o.shiftMode,points:o.offsets}
 summary.notes.push(o.continuous?'按单帧无预输入回放，未验证实机取消帧和成功率。':'只统计无预输入回放。偏移量是离散试验点，不是实机成功率。')
 if(t.absent||t.manual||tape.warnings.length)summary.notes.push('存在缺失或需要手动操作的步骤，以下只检查已生成的按键。')
 if(t.beyond)summary.notes.push('有 '+t.beyond+' 次按键越过模拟时限。试按允许延长，不能据此认定限时内能打完。')
 if(failed(baseRun)||baseRun.prefixFailed){
  summary.advice='原时序已有分歧。'+(cause?'先查第 '+cause.step+' 步 F'+cause.frame+'，'+cause.reason:'先检查前置动作')+'。修复后再测单键余量。'
  for(const a of baseRun.rows.filter(a=>a.state!=='已出手'||a.hitChange||a.risk).slice(0,100))
   rows.push({kind:'baseline',step:a.index+1,frame:a.at,action:a.label,status:a.state,detail:a.why||(a.hitChange?'命中次数变化':a.risk)})
  return
 }
 const modes=o.shiftMode==='both'?['single','tail']:[o.shiftMode]
 const chosen=targets(list,o)
 if(!chosen.length){
  summary.advice='当前范围没有符合条件的可移动按键。第一键用于定位，等待步没有独立按键。请检查步骤、轮次或连段。'
  return
 }
 const limit=Math.min(o.budget,chosen.length*o.offsets.length*modes.length)
 const trials=new Map()
 const tested=[]
 // Compare both modes and both directions for a few different transitions
 // before spending the rest of a generic request on larger perturbations.
 const width=o.continuous?1:Math.min(chosen.length,Math.max(1,Math.floor(limit/Math.min(2,o.offsets.length)/modes.length)))
 const queue=[]
 for(let start=0;start<chosen.length&&queue.length<limit;start+=width){
  const batch=chosen.slice(start,start+width)
  for(let k=0;k<o.offsets.length&&queue.length<limit;k+=2)
   for(const i of batch)for(const shift of o.offsets.slice(k,k+2))for(const mode of modes)queue.push({i,shift,mode})
 }
 for(const {i,shift,mode} of queue.slice(0,limit)){
  const now=list[i],prev=list[i-1],step=now.index+1
  progress({stage:'容错',done:tested.length,limit})
  const item={kind:'timing',step,cycle:now.cycle,repeat:now.repeat,ordinal:now.ordinal,slot:now.actor+1,
   action:(prev.stage?'裁灭'+prev.stage:prev.label)+' → '+(now.stage?'裁灭'+now.stage:now.label),
   frame:now.tryAt,gap:now.tryAt-prev.tryAt,shift,mode,attempt:now.tryAt+shift,actualGap:now.tryAt+shift-prev.tryAt}
  if(o.continuous){
   const label=a=>a.stage?'裁灭'+a.stage:a.lance?'第'+a.lance+'枪':a.label
   item.action=label(prev)+' → '+label(now)
  }
  const opts=shifts(options,list,i,shift,mode)
  const changed=timeline(tape,opts)
  const exact=(a,j)=>a===list[j].tryAt+((mode==='tail'?j>=i:j===i)?shift:0)
  if(changed.strokes.at(-1)?.tryAt>=36000){
   item.status='冲突';item.detail='偏移后超出 600 秒回放上限'
  }else if(changed.errors.length||changed.strokes.length!==list.length||!changed.strokes.every((s,j)=>exact(s.tryAt,j))){
   item.status='冲突';item.detail=changed.errors[0]||'自动余量改变了其他按键时刻，未计入'
  }else{
   const k=JSON.stringify(opts.nudge)
   if(!trials.has(k)){
    const r=probe(opts)
    if(r.rows.length!==list.length||!r.rows.every((s,j)=>s.ordinal===list[j].ordinal&&exact(s.at,j)))
     throw Error('实际试按时序不符合请求，已停止归因')
    const first=firstIssue(r)
    trials.set(k,{...count(r),first,...(o.continuous?{trace:windows.report(list,i,r)}:{}),status:failed(r)?'分歧':r.risks?'风险':'通过',
     detail:first?'第 '+first.step+' 步 F'+first.frame+'，'+first.reason:'动作与命中次数符合预期'})
   }
   Object.assign(item,trials.get(k))
  }
  tested.push(item)
 }
 rows.push(...tested)
 info.checked=tested.length
 info.steps=[...new Set(tested.map(a=>a.step))]
 info.available=chosen.length
 info.remaining=Math.max(0,chosen.length-new Set(tested.map(t=>t.ordinal)).size)
 if(info.remaining)summary.notes.push('本轮仍有 '+info.remaining+' 处候选衔接未试，指定步骤可集中复算。')
 info.diverged=tested.filter(a=>a.status==='分歧').length
 info.conflicts=tested.filter(a=>a.status==='冲突').length
 info.warnings=tested.filter(a=>a.status==='风险').length
 const linked=tested.find(a=>a.mode==='single'&&a.status==='分歧'&&
  tested.some(b=>b.ordinal===a.ordinal&&b.mode==='tail'&&b.shift===a.shift&&b.status==='通过'))
 const bad=linked||tested.find(a=>a.status==='分歧')
 const flag=tested.find(a=>a.status==='风险'||a.status==='冲突')
 if(bad){
  summary.advice='第 '+bad.step+' 步 '+bad.action+'，'+(bad.mode==='single'?'单键':'整段')+
   (bad.shift<0?'提前':'延后')+Math.abs(bad.shift)+' 帧会分歧。'+bad.detail+'。'+
   (linked?'相同偏移改为整段'+(bad.shift>0?'顺延':'前移')+'可通过，保留后续间隔。':'先保留原间隔，复核首次分歧处。')
 }else if(flag)summary.advice='第 '+flag.step+' 步需复核。'+flag.detail
 else summary.advice='抽查的 '+tested.length+' 个偏移均通过。'+(cause?'原时序有经验警告，'+cause.reason:'可扩大检查范围或核对录像。')
 if(o.continuous)windows.summarize(info,summary,tested,baseRun,list,o)
}
module.exports={runTiming,targets,shifts}
