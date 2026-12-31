'use strict'
const {chargeForms,signalMatches}=require('./video-schedule.cjs')
// Pair two separate meter readings. The inferred start times are deliberately
// absent from the measured interval. A long hold is a hypothesis, not an input.
function intervals(events,resources,reading){
 const out=[]
 for(const {data:e} of resources){
  if(e.axis!=='pipToHit')continue
  const z=resources.find(({data:b})=>b.axis==='dewToHit'&&b.slot===e.slot&&b.from>e.from&&b.to>e.to)?.data
  if(!z||z.toMs-e.toMs>950||z.toMs<=e.toMs||z.fromMs<=e.fromMs||z.fromMs-e.fromMs>1000)continue
  const first=events[e.to-1],second=events[z.to-1]
  if(first.windowMs>90||second.windowMs>90)continue
  // The E hit can land after the inferred charge start. A dash inferred
  // from the same dew observation is not another meter reading.
  const middle=events.slice(e.from,z.to-1)
  if(middle.some((h,k)=>{
   if(e.from+k+1===z.from||h===first||h.kind==='ready')return false
   if(h.kind==='damage'&&h.ms<first.ms)return false
   if(h.cue==='stamina'&&h.kind==='estimate'&&h.observedMs===z.fromMs)return false
   return true
  }))continue
  let chain=false,charges=0
  for(let k=e.from-2;k>=0;k--){
   const prior=events[k]
   if(prior.slot!==e.slot||prior.kind==='gap'||prior.key==='swap'||e.fromMs-prior.ms>7800)break
   if(prior.kind==='hit'||prior.kind==='ready'||prior.kind==='damage')continue
   if(prior.include===false||prior.confidence==='low'||prior.kind!=='estimate')break
   if(prior.cue==='stamina')continue
   if(prior.cue==='phantasm'){charges++;continue}
   chain=prior.cue==='shadow'&&charges===3
   break
  }
  const span=reading(first,second,e.to-1,z.to-1)
  const context=chain?'三次幻戏后再次施放战技':'其他战技后衔接'
  const data={slot:e.slot,key:'charge',cue:'phantasm',axis:'skillToPhantasm',label:chain?'再施放 E → 幻戏':'E → 幻戏',
   clock:'战技首跳 → 本体首跳',context,chain,skillEvent:e.from,chargeEvent:z.from,
   ...span,step:null,expected:null,delta:null}
  out.push({signature:[e.slot,data.axis,context].join('/'),data})
 }
 return out
}
// Only compare corresponding personal hits on the single target. Do not
// relabel another attack, a self hit or the following charge as the first hit.
function gap(hits,actor,skill,charge){
 if(!Array.isArray(hits))return null
 const find=(name,at)=>hits.find(h=>h[0]>=at&&h[0]<at+56&&h[1]===actor&&h[6]===1&&h[2]===name&&h[7]>0)?.[0]
 const a=find('弈术·千夜一舞',skill),b=find('幻戏·自身一段',charge)
 return Number.isInteger(a)&&Number.isInteger(b)&&b>a?b-a:null
}
function trial({calibration,rows,video,plan,verified,run}){
 const fit=video.retimed
 if(!fit||fit.formChanges||video.inputs||plan.targets!==1||verified?.mode!=='retimed'||plan.ignore||
    video.timer?.issue||video.validationTimer?.issue||video.afterTimer)return
 const edits=[],all=rows.filter(r=>r.retimed)
 for(const p of calibration.points){
  if(p.axis!=='skillToPhantasm'||plan.team[p.slot-1]?.id!=='nefer')continue
  const e=rows[p.skillEvent-1],z=rows[p.chargeEvent-1]
  if(!e?.retimed||!z?.retimed||e.draftStep+1!==z.draftStep||z.retimed.params||
     e.retimed.who!==p.slot-1||z.retimed.who!==p.slot-1||z.retimed.key!=='charge'||e.retimed.key!=='skill')continue
  const expected=gap(verified.hits,p.slot-1,e.retimed.at,z.retimed.at)
  if(expected==null)continue
  p.expected=expected;p.delta=p.observed-expected;p.step=z.draftStep
  if(p.chain&&p.delta<=-12&&p.high-p.low<=6)
   edits.push({step:p.step,event:z.event,slot:p.slot,skill:e.retimed.at,charge:z.retimed.at,
    observed:p.observed,before:expected,fromMs:p.fromMs,toMs:p.toMs})
 }
 if(edits.length<3||all.length!==fit.steps||new Set(edits.map(e=>e.step)).size!==edits.length||
    all.some((r,i)=>r.draftStep!==i+1||r.retimed.buffer!==0))return
 const steps=all.map(r=>({...r.retimed}))
 for(const edit of edits)steps[edit.step-1].params='continue_hold=1'
 const candidate={...plan,steps,duration:fit.duration,cycles:1,interactive:{version:1,initial:video.initialSlot-1}}
 const batch=run(candidate),actions=batch.why.actions
 const failed=steps.findIndex((s,i)=>{
  const a=actions[i]
  return a?.id!==s.sid||a.actor!==s.who||a.key!==s.key||a.state!=='executed'||a.start!==s.at
 })
 const allExecuted=failed<0&&!batch.why.unrequested?.length&&actions.length===steps.length
 // A charge can be accepted yet resolve to a different move. Check every
 // later Phantasm too, not just the local timing samples.
 const resolve=chargeForms(batch.bars)
 const lost=all.find(r=>['phantasm','ordinary'].includes(r.cue)&&!signalMatches(r,resolve(r.retimed.who,r.retimed.at)))
 let before=0,after=0,closer=0
 for(const item of edits){
  item.after=gap(batch.hits,item.slot-1,item.skill,item.charge)
  if(item.after==null)continue
  const a=Math.abs(item.before-item.observed),b=Math.abs(item.after-item.observed)
  if(b<a)closer++
  before+=a;after+=b
 }
 const matched=edits.every(x=>x.after!=null)
 const changed=!allExecuted||!!lost||!matched
 const outcome=!allExecuted?failed<0?'有额外动作或动作缺失。':'第 '+(failed+1)+' 步未按时执行，'+(actions[failed]?.reason||'检查冷却与能量')+'。':
  lost?'第 '+lost.draftStep+' 步未发动'+(lost.cue==='ordinary'?'普通重击':'幻戏')+'。':'本种子全部动作按时执行。'
 const text='连续长按试验仅在副本中将 20 帧重击蓄力与战技重叠。'+
  (matched?edits.length+' 处有 '+closer+' 处更接近，平均绝对偏差 '+(before/edits.length).toFixed(1)+' → '+(after/edits.length).toFixed(1)+' 帧。':
   '部分本体首跳缺失。')+outcome+'无法仅凭录像认定一直按住。原轴、校时版和默认规则均未改动。'
 return {steps:edits,seed:plan.fixedSeed,matched,closer,changed,failedStep:failed>=0?failed+1:null,
  allExecuted,firstFormChange:lost?.draftStep??null,canSave:!changed&&closer===edits.length,
  parameter:'continue_hold=1',text}
}
module.exports={intervals,trial}
