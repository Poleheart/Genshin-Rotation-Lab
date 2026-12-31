'use strict'
// A probe reconstructs individual, single-frame key attempts in the offline
// simulator. It has no device API and never writes a plan or a key file.
const {timeline,marksByRequest}=require('./action-macro.cjs')
const {args}=require('./interactive.cjs')
const check=(v,m)=>{if(!v)throw Error(m)}
function setup(plan,tape,options){
 check(plan&&!plan.custom&&plan.steps?.length===tape?.stepCount,'请重新从当前排轴生成按键')
 const time=timeline(tape,options)
 check(!time.errors.length,time.errors[0])
 const first=time.strokes[0].ordinal
 // For a selection rebuild the prefix only. Missing intermediate keys stay
 // missing: reinserting them here would hide a missing switch in the file.
 const prefix=first?timeline(tape).strokes.filter(s=>s.ordinal<first):[]
 const all=prefix.concat(time.strokes)
 check(all.length<=10000,'前置动作过多，请先缩短模拟时长再试按')
 const last=all.at(-1).tryAt
 check(Number.isSafeInteger(last)&&last<36000,'按键超过 600 秒试按范围，请缩短排轴或减小间隔')
 const actions=all.map((s,i)=>{
  const a=plan.steps[s.index]
  check(a&&Number.isInteger(s.tryAt)&&s.tryAt>=1&&s.actor===a.who&&
   (s.auto?s.originKey==='swap':s.after?s.originKey==='dash':s.originKey===a.key),
   '按键与步骤不符，请重新生成预览')
  const params=s.auto||s.after?{}:args(a.params)
  if(a.dashAfter&&a.lateDash&&a.key==='charge'&&!s.after&&!s.auto&&plan.team[s.actor].id==='nefer'){
   params.late_dash=1
   if(s.repeat>1)params.buffer=1
  }
  return {id:'press_'+i,at:s.tryAt,who:s.actor,key:s.originKey,params,buffer:0,requireActive:true}
 })
 const seed=plan.fixedSeed??74581
 const p={...plan,cycles:1,iterations:1,fixedSeed:seed,interactive:{version:1,initial:tape.initial},
  duration:Math.min(600,Math.max(plan.duration,Math.ceil((last+180)/60)))}
 return {plan:p,actions,all,base:prefix.length,unseeded:plan.fixedSeed==null,risks:time.risks,manual:time.manual,absent:time.absent,
  ignored:!!tape.warnings.length||tape.rows.some(a=>a.skip)}
}
function finish(probe,r){
 const marks=marksByRequest(r.why)
 const states=new Map(r.why.actions.map(a=>[a.id,a]))
 const receipts=new Map(),swaps=new Set()
 for(const x of r.inputs||[]){
  if(x.status==='swap')swaps.add(x.id)
  if(['expired','rejected','noop','executed'].includes(x.status))receipts.set(x.id,x)
 }
 let lost=0,changed=0,passed=0,prefixFailed=0,differentHits=0
 const rows=[]
 for(let i=0;i<probe.all.length;i++){
  const s=probe.all[i],q=probe.actions[i]
  const event=receipts.get(q.id),a=states.get(q.id)
  const start=a?.start??null
  const name=start!=null?(a.motion||r.frames[start]?.[1]||''):''
  const actual=name.includes('裁灭')?name.split('·').at(-1).trim():''
  const lance=s.lance&&name.includes('德戈梅诺')?Number(name.match(/第([1-5])段/)?.[1]):0
  const dropped=!a||a.state!=='executed'||event?.status!=='executed'||start!==q.at||swaps.has(q.id)
  const next=states.get(probe.actions[i+1]?.id)
  const contacts=dropped?undefined:marks(a)
  const linked=s.linked&&!dropped&&!a.interrupted&&next?.state==='executed'&&a.cancelled===next.start&&
   a.hits===s.hits&&contacts?.count===s.contacts?.count&&contacts?.frames.every((v,k)=>s.contacts.frames[k]===v)
  const altered=!dropped&&((s.stage||'')!==actual||(s.lance||0)!==lance||a.cancelled!=null&&!linked)
  const why=dropped?(swaps.has(q.id)?'发生了计划外切人，请更新配套引擎':event?.reason||a?.reason||'本帧未出手'):
   altered?(a.cancelled!=null&&!linked?'动作在 F'+a.cancelled+' 中断':'实际动作变为 '+(name||(s.lance?'普通攻击':'普通战技'))):''
  if(i<probe.base){if(dropped||altered)prefixFailed++;continue}
  if(dropped)lost++;else if(altered)changed++;else passed++
  // Counts are diagnostics. A different number of targets or a fight
  // ending earlier can change them even though the same input succeeded.
  const hits=a?.hits??0,expectedHits=s.hits??0
  const hitChange=!dropped&&!altered&&hits!==expectedHits
  if(hitChange)differentHits++
  rows.push({hits,expectedHits,hitChange,contacts,risk:s.risk,zone:s.zone,cycle:s.cycle,ordinal:s.ordinal,index:s.index,key:s.key,label:s.label,frame:s.frame,at:q.at,start,
   state:dropped?'未出手':altered?'有变化':'已出手',why})
 }
 return {rows,lost,changed,passed,differentHits,risks:probe.risks,prefix:probe.base,prefixFailed,unseeded:probe.unseeded,
  manual:probe.manual,absent:probe.absent,ignored:probe.ignored,seed:probe.plan.fixedSeed}
}
module.exports={setup,finish}
