'use strict'
// A checkpoint can select evidence, never add an input. Event numbers
// address the original observation file, even when a timer clips its edges.
const live=r=>r.status!=='已忽略'&&!r.outsideWindow
const normal=r=>r.evidence==='estimate'&&r.source==='floating'&&r.key==='attack'&&
 /^normal[1-6]$/.test(r.cue)&&r.confidence==='low'&&r.observedMs!=null&&r.observedMs>r.ms&&live(r)&&!r.afterTimer
function chains(rows,events){
 const result=[]
 let group=[]
 function finish(){
  if(group.length>=3&&group.every(r=>!r.candidate&&events[r.event-1].include==null)){
   const from=group[0].ms,to=group.at(-1).observedMs
   const omit=new Set(group)
   // Re-check the interval after manual editing. Never reassemble a
   // group across a rejection, camera cut or a new overlapping action.
   if(!rows.some(r=>!omit.has(r)&&live(r)&&r.ms<=to&&
      (r.ms>=from||r.evidence==='gap'&&r.untilMs>from)&&
      !['ready','damage'].includes(r.evidence)))result.push(group)
  }
  group=[]
 }
 for(const r of rows){
  if(normal(r)){
   const prev=group.at(-1)
   if(r.cue==='normal1'){finish();group=[r]}
   else if(prev&&r.cue==='normal'+(group.length+1)&&r.slot===prev.slot&&
     r.ms-prev.ms>=90&&r.ms-prev.ms<=2200&&r.observedMs-prev.observedMs>=90)group.push(r)
   else group=[]
  }else if(r.evidence!=='damage'&&r.evidence!=='ready')finish()
 }
 finish()
 return result
}
function build(video,rows,events){
 const ranked=[],byId=new Map()
 function add(r,category,priority,reason,until=r.observedMs??r.ms,batch=null){
  if(!r||!live(r)||byId.has(r.event))return
  const id=r.event
  const item={event:id,category,priority,reason,fromMs:Math.min(r.ms,until),toMs:Math.max(r.ms,until),
   slot:r.slot,action:r.action,step:r.draftStep??null}
  if(batch)item.events=batch.map(e=>e.event)
  for(const member of batch||[r]){
   member.checkpoint=id
   byId.set(member.event,item)
  }
  ranked.push(item)
 }
 for(const g of chains(rows,events))add(g[0],'普攻连段',3,
  '有 '+g.length+' 次独立的同色飘字。请核实在场角色、普攻段数和最后一击，可整组试采后撤销。',g.at(-1).observedMs,g)
 let actor=null
 for(const r of rows){
  if(!live(r))continue
  if(r.evidence==='gap'){
   const span=r.untilMs!=null?'约 '+(r.untilMs-r.ms)+' 毫秒':'结束时刻未知'
   add(r,'画面缺口',4,'前台信息不连续，'+span+'。请核对两端，区间内不推定动作。',r.untilMs??r.ms)
   actor=null;continue
  }
  if(r.evidence==='damage'||r.evidence==='ready')continue
  if(r.candidate&&r.key!=='swap'&&actor!=null&&actor!==r.slot){
   add(r,'前台变化',1,'上次确认 '+actor+' 号位，本次为 '+r.slot+' 号位，未见中间切人。请先核对角色。')
  }
  if(r.candidate||r.evidence==='active'&&r.confidence!=='low')actor=r.slot
  if(r.afterTimer&&r.candidate)add(r,'计时结束',2,'此动作位于计时结束之后，请确认保留范围。')
  if(r.unconfirmed&&!r.retry&&(r.simulated==null||r.canMarkMiss)&&!r.confirmedMiss)add(r,'按键未配对',1,
   r.beforeReadyMs>0?'按下时尚未观察到图标亮起。请核对回显与首次亮起。':'600 毫秒内未匹配到画面佐证。连点或遮挡也可能导致漏配。',r.readyMs??r.ms)
  if(r.confirmedMiss&&!r.canMarkMiss)add(r,'标记冲突',1,'这里的未出手标记与当前画面不匹配，请重新核对按键和出手。')
  if(r.hypothesis)add(r,'可试算',1,r.hypothesis.detail)
  if(r.timingWarning)add(r,'时序疑点',1,r.timingWarning,video.review?.endMs??r.ms)
  if(r.formMismatch)add(r,'动作不符',1,'本次复算的动作形态或段数与画面不同，请从前一招核对。')
  if(r.shiftWarning)add(r,'时差偏大',2,'校时调整 '+r.shift+' 帧，请核对附近是否有漏招、冷却或能量等待。')
  if(r.status==='帧冲突'||r.status==='超出范围')add(r,r.status,1,r.detail)
  if(!video.retimed&&r.status==='需复核'&&!r.confirmedMiss)add(r,'未按时执行',2,r.simulationReason||r.detail)
  if(r.status==='待核对'&&r.evidence!=='hit')add(r,'低置信',3,r.note||'请核对原片后再决定是否采用。')
 }
 const target=video.inspect?.event
 const first=byId.get(target)
 if(first)first.priority=0
 ranked.sort((a,b)=>a.priority-b.priority||a.fromMs-b.fromMs||a.event-b.event)
 if(!ranked.length)return
 video.checkpoints=ranked
 video.checkCount=ranked.length
 video.chainCount=ranked.filter(r=>r.events).length
}
module.exports={build,chains}
