'use strict'
// Observation times are independent of the simulation. Never fill an occluded
// interval with actions from the reference. A cooldown or hit is not a keypress.
const {prepare}=require('./action-macro.cjs')
const {projectRecording,signalMatches,replayDuration,sustainedSkill}=require('./video-schedule.cjs')
const labels={swap:'切人',skill:'战技',burst:'爆发',attack:'普攻',charge:'重击',dash:'冲刺',jump:'跳跃',
 aim:'瞄准',low_plunge:'低空下落',high_plunge:'高空下落',unknown:'待核对'}
const kinds={input:'按键',cast:'可见动作',active:'前台变化',cooldown:'冷却出现',hit:'首次命中',ready:'图标就绪',gap:'遮挡',
 damage:'未归属出伤',estimate:'估计起手'}
const allowed=new Set(['slot','key','ms','kind','confidence','note','hold','source','include','confirmedMiss','releaseMs','clippedStart','untilMs','windowMs','observedMs','observedWindowMs','amount','cue','restart','tint','readings'])
function check(test,message){if(!test)throw Error(message)}
const frame=ms=>Math.round(ms*60/1000)
function normalize(events,size){
 check(Array.isArray(events)&&events.length>0&&events.length<=512,'请提供 1 至 512 条战斗观察记录')
 let last=-1
 return events.map((e,i)=>{
  const where='录像第 '+(i+1)+' 条'
  check(e&&typeof e==='object'&&!Array.isArray(e)&&Object.keys(e).every(k=>allowed.has(k)),where+' 字段不正确')
  check(Number.isSafeInteger(e.ms)&&e.ms>=last&&e.ms>=0&&e.ms<=10800000,where+' 需按毫秒非降序排列，最长 3 小时')
  last=e.ms
  const key=e.key,kind=e.kind??(key==='unknown'?'gap':key==='swap'?'active':'cast'),confidence=e.confidence??'medium'
  check(typeof key==='string'&&Object.hasOwn(labels,key)&&typeof kind==='string'&&Object.hasOwn(kinds,kind),where+' 动作或证据类型未知')
  check(Number.isInteger(e.slot)&&e.slot>=1&&e.slot<=size||e.slot==null&&key==='unknown',where+' 请核对当前队伍槽位')
  check(['high','medium','low'].includes(confidence)&&['manual','agent','hud','overlay','meter','floating'].includes(e.source??'agent'),where+' 来源或置信等级无效')
  if(e.confirmedMiss!=null)check(typeof e.confirmedMiss==='boolean'&&kind==='input'&&key==='skill'&&!e.hold&&!e.clippedStart,
   where+' 未出手标记只用于点按战技的输入回显')
  if(e.releaseMs!=null)check(kind==='input'&&Number.isSafeInteger(e.releaseMs)&&e.releaseMs>e.ms&&e.releaseMs<=10800000,
   where+' 松开时间仅用于按键，应晚于亮起且在录像范围内')
  if(e.clippedStart!=null)check(kind==='input'&&typeof e.clippedStart==='boolean',where+' 起点截断仅用于按键')
  if(e.untilMs!=null)check(kind==='gap'&&Number.isSafeInteger(e.untilMs)&&e.untilMs>e.ms&&e.untilMs<=10800000,where+' 遮挡结束时间应晚于起点且在录像范围内')
  if(e.windowMs!=null)check(Number.isSafeInteger(e.windowMs)&&e.windowMs>=0&&e.windowMs<=1000,where+' 采样间隔需为 0 至 1000 毫秒')
  if(e.observedMs!=null)check(kind==='estimate'&&Number.isSafeInteger(e.observedMs)&&e.observedMs>=0&&e.observedMs<=10800000&&
   Math.abs(e.observedMs-e.ms)<=2500,where+' 请核对估计起手与画面证据时间')
  if(e.observedWindowMs!=null)check(e.observedMs!=null&&Number.isSafeInteger(e.observedWindowMs)&&e.observedWindowMs>0&&e.observedWindowMs<=1000,
   where+' 需同时提供画面证据时间和 1 至 1000 毫秒的采样间隔')
  if(e.amount!=null)check(['hit','damage'].includes(kind)&&Number.isSafeInteger(e.amount)&&e.amount>0&&e.amount<=999999999,where+' 出伤增量无效')
  if(e.tint!=null||e.readings!=null)check(e.source==='floating'&&kind==='damage'&&
   ['frost','cyan','violet','white','orange','blue','green','gold','other'].includes(e.tint)&&
   Number.isSafeInteger(e.readings)&&e.readings>=1&&e.readings<=65535,where+' 飘字颜色与读数次数不正确')
  if(e.cue!=null)check(typeof e.cue==='string'&&(key==='skill'&&/^(?:stance|recast|verdict[123]|shadow|dance[0-3])$/.test(e.cue)||
   key==='charge'&&['phantasm','ordinary'].includes(e.cue)||
   key==='attack'&&(/^spear[1-5]$/.test(e.cue)||kind==='estimate'&&/^normal[1-6]$/.test(e.cue))||
   key==='aim'&&e.cue==='toggle'&&kind==='input'||key==='dash'&&e.cue==='stamina'),where+' 画面特征与动作不符')
  check(e.note==null||typeof e.note==='string'&&e.note.length<=160,where+' 备注最多 160 字')
  check(e.include==null||typeof e.include==='boolean',where+' 请明确是否采用')
  check(e.restart==null||typeof e.restart==='boolean'&&e.cue==='spear1'&&kind==='estimate',where+' 只有第一枪的估计起手可试算重起')
  check(e.hold==null||key==='skill'&&typeof e.hold==='boolean',where+' 只有战技可指定长按')
  check((kind!=='active'||key==='swap')&&(['gap','damage'].includes(kind)===(key==='unknown'))&&
   (kind!=='damage'||e.amount&&(e.slot!=null||e.source==='floating'||e.source==='manual'))&&(kind!=='estimate'||['dash','attack','charge','skill'].includes(key))&&
   (e.source!=='floating'||kind==='damage'&&e.slot==null||kind==='estimate'&&e.observedMs!=null)&&
   (e.source!=='meter'||['estimate','hit','damage'].includes(kind))&&
   (kind!=='ready'||['skill','burst'].includes(key))&&(kind!=='hit'||!['swap','jump','dash'].includes(key))&&
   (kind!=='cooldown'||['skill','burst'].includes(key)),where+' 动作与证据不符')
  return {...e,kind,confidence:e.clippedStart||e.cue==='toggle'?'low':confidence,source:e.source??'agent'}
 })
}
// Ordered edit alignment. A missing action is cheaper than matching the wrong
// actor or key. Relative time breaks ties among repeated attacks.
const channel=e=>e.kind==='input'?'input':e.kind==='hit'?'hit':'cast'
function align(events,actions,confirmed=new Set()){
 // A single simulated action can explain one keypress, one visible start
 // and one first hit at distinct times. Omit actions with no observable
 // counterpart from the table so invisible normals cannot force a bad match.
 const refs=[]
 const possible=new Set(events.map(e=>[e.slot-1,e.key,channel(e)].join('/')))
 for(const a of actions){
  const add=(evidence,expected)=>{
   if(Number.isFinite(expected)&&possible.has([a.actor,a.originKey,evidence].join('/')))
    refs.push({a,evidence,expected})
  }
  add('input',a.request??a.frame)
  add('cast',a.frame)
  if(a.contacts?.frames?.length)add('hit',a.frame+a.contacts.frames[0])
 }
 refs.sort((x,y)=>x.expected-y.expected)
 const n=events.length,m=refs.length
 if(!n||!m)return []
 check(n*m<=2500000,'参照动作过长，请缩短到本段战斗')
 const same=(e,r)=>r.a.actor===e.slot-1&&r.a.originKey===e.key&&channel(e)===r.evidence&&signalMatches(e,r.a)
 const at=(e,r)=>r.expected
 let origin=0
 for(const e of events){
  const r=refs.find(x=>same(e,x)&&Number.isFinite(at(e,x)))
  if(r){origin=frame(e.ms)-at(e,r);break}
 }
 const back=new Uint8Array((n+1)*(m+1))
 let prev=new Float64Array(m+1)
 for(let i=1;i<=n;i++){
  const next=new Float64Array(m+1),e=events[i-1]
  // Prefer a corroborated change over one of several adjacent attempts.
  // Do not gain a closer normal-attack fit by dropping a visible burst.
  const penalty=e.cue?.startsWith('verdict')?28:
   confirmed.has(e)||channel(e)==='cast'&&['skill','burst'].includes(e.key)?9:e.kind==='estimate'?1.8:2.4
  next[0]=prev[0]+penalty
  for(let j=1;j<=m;j++){
   const r=refs[j-1],loc=i*(m+1)+j
   const disagreement=Math.abs(frame(e.ms)-at(e,r)-origin)
   const cost=Math.sqrt(disagreement)/12+Math.max(0,disagreement-240)/100
   const pair=same(e,r)&&Number.isFinite(disagreement)?prev[j-1]+cost:Infinity
   const omit=prev[j]+penalty,skip=next[j-1]+.08
   if(pair<=omit&&pair<=skip){next[j]=pair;back[loc]=1}
   else if(skip<=omit){next[j]=skip;back[loc]=2}
   else next[j]=omit
  }
  prev=next
 }
 let j=0
 for(let k=1;k<=m;k++)if(prev[k]<prev[j])j=k
 const pairs=[]
 for(let i=n;i>0&&j>0;){
  const b=back[i*(m+1)+j]
  if(b===1){
   const e=events[--i],r=refs[--j]
   pairs.push({event:e,ref:r.a,expected:at(e,r)})
  }else if(b===2)j--;else i--
 }
 return pairs.reverse()
}
// A drift from the first observation includes every previous timing change.
// Measure local intervals separately. Gaps, unmatched attempts and skipped
// actions cannot establish a cancellation point or a reliable cadence.
function intervals(rows,pairs,refs,index){
 const link=new Map(pairs.map(p=>[index.get(p.event),p.ref]))
 const order=new Map(refs.map((ref,i)=>[ref,i]))
 const clock=new Map()
 let last=null
 const counts={inputToCast:0,castToHit:0,inputToHit:0,inputInterval:0}
 function record(row,start,type,label){
  if(!start||row.ms<start.ms||row.refFrame<start.refFrame)return
  const ms=row.ms-start.ms,observed=frame(ms),expected=row.refFrame-start.refFrame
  const delta=observed-expected
  row.interval={type,fromEvent:start.event,ms,observed,expected,delta}
  row.detail+='。'+label+' '+observed+' 帧，原轴 '+expected+' 帧'
  counts[type]++
 }
 for(const [i,r] of rows.entries()){
  if(r.status==='已忽略')continue
  if(r.evidence==='gap'){last=null;clock.clear();continue}
  const ref=link.get(i)
  if(r.evidence==='input'&&!ref){last=null;continue}
  if(!ref)continue
  if(!clock.has(ref))clock.set(ref,{})
  const times=clock.get(ref)
  if(r.evidence==='input'){
   if(last&&order.get(ref)===order.get(last.ref)+1)
    record(r,last.row,'inputInterval','相邻按键间隔')
   times.input=r
   last={ref,row:r}
  }else if(r.evidence==='cast'){
   record(r,times.input,'inputToCast','按键至可见动作')
   times.cast=r
  }else if(r.evidence==='hit'){
   if(times.cast)record(r,times.cast,'castToHit','可见动作至首次命中')
   else record(r,times.input,'inputToHit','按键至首次命中')
  }
 }
 return counts
}
// A late spear projectile may be observed AFTER a subsequent skill starts.
// First reconcile starts, then attach their independent contact evidence.
// A derived start never turns its own measured hit into a timing sample.
function associate(events,rows,refs){
 const index=new Map(events.map((e,i)=>[e,i]))
 const seen=events.filter((e,i)=>rows[i].candidate||rows[i].relatedToInput||
  e.kind==='hit'&&(e.include??e.confidence!=='low'))
 const primary=seen.filter(e=>e.kind!=='hit'&&!rows[index.get(e)].relatedToInput)
 const evidence=new Map()
 const keyed=primary.map(e=>{
  const effect=events[rows[index.get(e)].effectEvent-1]
  const match=effect?.cue?{...e,cue:effect.cue}:e
  evidence.set(match,e)
  return match
 })
 const confirmed=new Set(keyed.filter(e=>rows[index.get(evidence.get(e))].effectEvent))
 const pairs=align(keyed,refs,confirmed)
 for(const pair of pairs)pair.event=evidence.get(pair.event)
 const linked=new Map(pairs.map(p=>[p.event,p.ref]))
 for(const e of seen){
  const row=rows[index.get(e)],ref=linked.get(events[row.linkedInput-1])
  if(row.relatedToInput&&ref){pairs.push({event:e,ref,expected:ref.frame});linked.set(e,ref)}
 }
 const consumed=new Set()
 for(const e of seen){
  if(e.kind!=='hit')continue
  let found=false
  for(let j=index.get(e)-1;j>=0;j--){
   const a=events[j]
   if(a.include===false)continue
   if(a.kind==='gap'||a.key==='swap'||e.ms-a.ms>12000)break
   if(e.key!==a.key||e.slot!==a.slot||!['input','cast','cooldown','estimate'].includes(a.kind))continue
   if(e.ms-a.ms>5000&&!sustainedSkill(events,a.kind==='input'?a:events[rows[j].linkedInput-1],e.ms))break
   if(e.cue&&a.cue&&e.cue!==a.cue)continue
   if(a.kind==='estimate'&&a.observedMs!=null&&a.observedMs!==e.ms)continue
   if(!rows[j].candidate&&!rows[j].relatedToInput)continue
   found=true
   const ref=linked.get(a)
   if(ref&&!consumed.has(ref)&&ref.contacts?.frames?.length&&signalMatches(e,ref)){
    pairs.push({event:e,ref,expected:ref.frame+ref.contacts.frames[0]})
    consumed.add(ref)
   }
   break
  }
  // A lone explicitly observed hit may still be aligned. It creates no
  // input, order step or fitted interval without an independent start.
  if(!found&&e.source!=='meter'){
   const before=pairs.findLast(p=>p.event.ms<=e.ms)
   const after=pairs.find(p=>p.event.ms>e.ms)
   const options=refs.filter(x=>!consumed.has(x)&&(!before||x.frame>=before.ref.frame)&&(!after||x.frame<=after.ref.frame))
   const hit=align([e],options)[0]
   if(hit){pairs.push(hit);consumed.add(hit.ref)}
  }
 }
 pairs.sort((a,b)=>index.get(a.event)-index.get(b.event))
 return {index,pairs,seen}
}
function draft(events,team=[]){
 const use=e=>!e.clippedStart&&e.cue!=='toggle'&&e.key!=='unknown'&&!['hit','ready','gap'].includes(e.kind)&&
  e.include!==false&&(e.include||e.confidence!=='low')
 const first=events.find(use)
 const start=first?.ms??events[0].ms,initial=first?.slot??null
 let prev=-1,slot=initial,lastAction=null,lastGap=0
 const presses=[]
 const rows=[],steps=[]
 for(const [i,e] of events.entries()){
  const at=1+frame(e.ms-start)
  const row={kind:'video',event:i+1,ms:e.ms,slot:e.slot??null,key:e.key,frame:at<1?null:at,source:e.source,
   confidence:e.confidence,evidence:e.kind,action:(e.slot?e.slot+' 号位 · ':'')+labels[e.key]+(e.hold?'（长按）':''),
   note:e.note||'',status:'仅记录',detail:kinds[e.kind]}
  for(const field of ['cue','releaseMs','clippedStart','untilMs','windowMs','amount','observedMs','observedWindowMs','hold','tint','readings'])if(e[field]!=null)row[field]=e[field]
  if(e.releaseMs!=null){
   if(!e.clippedStart)row.heldMs=e.releaseMs-e.ms
   row.detail+='，松开画面 '+e.releaseMs+' ms'
  }
  if(e.clippedStart)row.detail+='，按下时刻不明，仅用于定位'
  if(e.cue==='toggle')row.action=e.slot+' 号位 · R 开关瞄准'
  if(e.confirmedMiss)row.confirmedMiss=true
  if(e.kind==='damage')row.action=e.slot?e.slot+' 号位 · 出伤 +'+e.amount:'飘字约 '+e.amount
  if(e.cue?.startsWith('normal'))row.action+='第 '+e.cue.at(-1)+' 段'
  if(e.cue==='ordinary')row.action=e.slot+' 号位 · 普通重击'
  if(e.kind==='estimate')row.detail+='，不作实测出手帧'+(e.observedMs!=null?'，画面证据 '+e.observedMs+' ms':'')
  rows.push(row)
  if(e.kind==='gap'&&e.include!==false){lastGap=row.event;lastAction=null}
  if(!use(e)){
   if(e.include===false)row.status='已忽略'
   else if(e.cue==='toggle')row.status='仅记录'
   else if(e.kind==='gap'||e.confidence==='low'||e.clippedStart)row.status='待核对'
   continue
  }
  const press=['cast','cooldown','active'].includes(e.kind)&&presses.findLast(p=>
    p.event>lastGap&&p.slot===e.slot&&p.key===e.key&&e.ms-p.ms<=(e.kind==='active'?850:600))
  if(press){
   const delay=frame(e.ms-press.ms)
   row.status='关联证据';row.relatedStep=press.draftStep;row.relatedToInput=true
   row.linkedInput=press.event;row.delayFrames=delay
   row.detail+='，按键回显后 '+delay+' 帧'
   if(!press.effectEvent){
    press.effectEvent=row.event;press.effectDelay=delay;press.detail+='，'+delay+' 帧后有'+kinds[e.kind]+'记录'
   }
   continue
  }
  if(lastAction&&lastAction.key===e.key&&lastAction.slot===e.slot&&e.key!=='swap'&&
      lastAction.kind==='cast'&&e.kind==='cooldown'&&e.ms-lastAction.ms<=400){
   row.status='关联证据';row.relatedStep=steps.length
   row.detail+='，与草稿第 '+steps.length+' 步合并'
   continue
  }
  if(e.kind==='input')presses.push(row)
  if(e.key==='swap'&&e.slot===slot){
   row.status=e===first?'初始前台':'重复前台'
   continue
  }
  // A low-rate picture can reveal the new party slot and its first
  // cooldown or stance at once. Only separate that ordered HUD pair in
  // the draft. Keep both raw timestamps for review and calibration.
  const stance=e.kind==='cast'&&e.cue==='stance'&&e.hold&&team[e.slot-1]?.id==='anastasya'
  if(at===prev&&(e.kind==='cooldown'||stance)&&e.source==='hud'&&e.windowMs>=25&&
     lastAction?.kind==='active'&&lastAction.source==='hud'&&lastAction.slot===e.slot&&
     lastAction.windowMs>=25&&lastAction.ms===e.ms&&steps.at(-1)?.key==='swap'&&
     (steps.at(-2)?.at??0)<at-1){
   const swap=rows.findLast(r=>r.candidate===steps.at(-1))
   swap.observedFrame=at
   swap.frame=swap.candidate.at=--prev
   swap.detail+='，同一画面还出现'+(stance?'姿态变化':'冷却')+'，仅将草稿切人前移 1 帧'
   row.detail+='，与切人同画面，实际间隔未知'
  }
  if(at<=prev){row.status='帧冲突';row.detail+='，请区分同帧动作';continue}
  if(at>36000){row.status='超出范围';row.detail+='，请拆分录像';continue}
  if(e.key!=='swap'&&e.slot!==slot)row.detail+='，未见换人时刻'
  if(e.kind==='cooldown')row.detail+='，可见时间可能晚于出手'
  slot=e.slot
  // The evidence nominates a possible restart. The user must opt in, and
  // changing the preceding action invalidates this hypothesis.
  if(e.kind==='estimate'&&e.cue==='spear1'&&lastAction?.cue==='spear3'&&lastAction.slot===slot&&
     lastAction.kind==='estimate'&&team[slot-1]?.id==='anastasya'&&at-prev>=60&&at-prev<=600){
   row.restartGap=at-prev
   if(e.restart){
    row.restart=true
    row.detail+='，按第三枪后间隔 '+row.restartGap+' 帧重起的假设试算'
   }
  }
  if(e.restart&&!row.restart)throw Error('第 '+row.event+' 条缺少同一角色的第三枪或 1 至 10 秒的观察间隔，请先撤掉重起假设')
  row.candidate={who:slot-1,key:e.key,times:1,params:row.restart?'restart_gap='+row.restartGap:e.hold?'hold=1':'',zone:0,
   at,buffer:0,sid:'clip_'+(i+1)}
  row.status='草稿';row.draftStep=steps.length+1
  steps.push(row.candidate);prev=at;lastAction=e
 }
 for(const row of presses){
  if(row.candidate&&['skill','burst'].includes(row.key)&&!row.effectEvent){
   row.unconfirmed=true
   row.detail+='，600 毫秒内未匹配到同一技能的画面变化'
   for(let j=row.event;j<rows.length&&rows[j].ms-row.ms<=1000;j++){
    const event=rows[j]
    if(event.status==='已忽略')continue
    if(event.key==='swap'||event.evidence==='gap')break
    if(event.slot!==row.slot||event.key!==row.key)continue
    if(event.evidence==='ready'&&event.confidence!=='low'){
     row.readyMs=event.ms;row.beforeReadyMs=event.ms-row.ms
     row.detail+='，约 '+row.beforeReadyMs+' 毫秒后才观测到图标亮起'
    }
    break
   }
  }
 }
 // The next visible key can overlap this one even if it was never cast.
 // This annotation is deliberately independent of the reconstructed steps.
 let next
 for(let i=rows.length-1;i>=0;i--){
  const r=rows[i]
  if(r.evidence==='gap'){next=null;continue}
  if(r.evidence!=='input'||r.status==='已忽略')continue
  if(r.heldMs!=null&&next&&next.ms<r.releaseMs){
   const delta=next.ms-r.ms
   r.overlap={event:next.event,key:next.key,ms:next.ms,intervalMs:delta,frames:frame(delta)}
   r.detail+='，'+(delta?'约 '+frame(delta)+' 帧后':'同一帧')+'另有'+next.action+'亮键'
  }
  next=r.clippedStart?null:r
 }
 return {rows,steps,start,initial}
}
// An editable, untimed list is deliberately a separate output. Keep each
// observed switch and every attempted key. Only contiguous normals of the
// same actor are represented as a repeat count.
function ordered(rows,team=[]){
 const steps=[]
 let previous=null
 for(const row of rows){
  const item=row.candidate
  if(!item){
   if(row.evidence==='gap')previous=null
   continue
  }
  if(item.key==='attack'&&previous?.key==='attack'&&!item.params&&!previous.params&&previous.who===item.who&&previous.times<50)
   previous.times++
  else{
   previous={who:item.who,key:item.key,params:item.params,times:1,zone:0}
   if(!steps.length&&item.key==='swap'){
    const initial=rows.find(r=>r.status==='初始前台'&&r.evidence==='active'&&r.event<row.event)
    const from=team[initial?.slot-1]?.id
    if(from&&from!==team[item.who]?.id)previous.openingFrom=from
   }
   row.editor=previous
   steps.push(previous)
  }
  row.editorStep=steps.length
 }
 return steps
}
// Mark attempts that have neither visual confirmation nor an execution in
// the replay. Ignoring them requires a separate, reversible user action.
function retries(rows){
 const presses=rows.filter(r=>r.evidence==='input'&&r.source==='overlay'&&r.candidate)
 let count=0
 for(const [i,r] of presses.entries()){
  if(r.simulated!=null||!r.simulationState||r.effectEvent||r.candidate.params||r.key==='swap')continue
  const close=x=>x&&x.key===r.key&&x.slot===r.slot&&Math.abs(x.ms-r.ms)<=235
  if(!close(presses[i-1])&&!close(presses[i+1]))continue
  r.retry=true;count++
  r.detail+='，相邻同键连点，模拟未执行'
 }
 return count
}
// Compare one explicitly observed but uncertain row at a time. The original
// observations stay untouched. Neither the reference nor the holdout can
// provide a missing input or influence the choice.
function checkHypothesis(events,rows,video,plan,run,budget){
 const before=video.retimed
 if(!before||video.inputs||!before.formChanges&&!before.reviewShifts)return
 const list=[]
 let last=null
 for(const [i,row] of rows.entries()){
  const e=events[i]
  if(e.include===false)continue
  if(row.formMismatch&&row.restartGap&&!row.restart)
   list.push({i,field:'restart',label:'第三枪后重起'})
  if(e.kind==='estimate'&&e.confidence==='low'&&e.include==null&&e.key==='attack'&&e.cue==='spear4'&&
     e.observedMs!=null&&last?.cue==='spear3'&&e.slot===last.slot&&e.ms-last.ms>250&&e.ms-last.ms<=1800&&
     plan.team[e.slot-1]?.id==='anastasya')
   list.push({i,field:'include',label:'采用第四枪候选'})
  if(row.candidate||e.kind==='gap')last=e
 }
 for(const {i,field,label} of list.slice(0,Math.min(2,budget))){
  try{
   const test=events.slice()
   test[i]={...events[i],[field]:true}
   const alt=draft(test,plan.team)
   const edited=alt.rows[i]
   if(!edited.candidate||field==='restart'&&!edited.restart||
      alt.steps.length!==video.steps+(field==='include'?1:0))continue
   const current={...plan,steps:alt.steps,cycles:1,duration:video.duration,interactive:{version:1,initial:alt.initial-1}}
   const editor={...current,steps:ordered(alt.rows,plan.team)}
   delete editor.interactive
   const after=projectRecording({rows:alt.rows,editor,replay:run(editor),current,run,
    limit:video.durationSource==='automatic'?null:video.duration,manual:video.durationSource==='manual'}).report
   if(!after||after.formChanges>before.formChanges||after.reviewShifts>before.reviewShifts||
      after.maxShift>before.maxShift||after.formChanges===before.formChanges&&
      (after.reviewShifts===before.reviewShifts||before.maxShift-after.maxShift<6))continue
   const detail=label+'试算，最大调整 '+before.maxShift+' → '+after.maxShift+' 帧，段数不符 '+
    before.formChanges+' → '+after.formChanges+' 步。仅为待核对假设，未自动采用'
   const candidate={event:i+1,field,label,ms:events[i].ms,after,detail}
   rows[i].hypothesis=candidate
   rows[i].detail+='。'+detail
   if(!video.hypothesis||video.hypothesis.after.formChanges>after.formChanges||
      video.hypothesis.after.formChanges===after.formChanges&&video.hypothesis.after.maxShift>after.maxShift)
    video.hypothesis=candidate
  }catch{
   // An optional edit may introduce a collision, break a restart, or make
   // the ordered replay invalid. Do not disturb the verified base version.
  }
 }
}
// A party portrait can appear long before the first action. Only use a
// later origin if there is no key, manual mark or switch to preserve.
function replayOrigin(events,d){
 const first=d.rows.find(r=>r.candidate)
 if(!first||first.ms<=d.start||first.key==='swap'||first.slot!==d.initial||
    events.some(e=>e.kind==='input'))return d.start
 const intro=events.slice(0,first.event-1).filter(e=>e.include!==false)
 if(intro.some(e=>e.include===true||e.source!=='hud'||!(e.kind==='gap'||e.kind==='active'&&e.slot===first.slot)))return d.start
 return first.ms
}
function analyze({options:o,plan,summary,rows,run,execute,api,progress}){
 check(o.events?.length,'请在桌面「录像转排轴」选择战斗视频，复核后点「供 MCP 分析」，或由 Agent 提交按时间排列的画面观察。没有按键显示也可以')
 let events=normalize(o.events,plan.team.length)
 const confirm=o.validationEvents==null?null:normalize(o.validationEvents,plan.team.length)
 let calibrationRefs,editorPlan,editorRefs
 const clock=require('./video-clock.cjs')
 const mainClock=clock.read(o.timerRuns),checkClock=clock.read(o.validationTimerRuns)
 let d=draft(events,plan.team)
 const battle=clock.battle(o.timerRuns,mainClock,d.rows)
 if(battle){
  mainClock.battle=battle
  if(!battle.applied&&clock.wantsBattle(o.goal)){
   events=events.map(e=>e.ms<battle.startMs||e.ms>=battle.endMs?{...e,include:false}:e)
   d=draft(events,plan.team)
   battle.applied=true
  }
  summary.notes.push('木桩计时 '+battle.duration+' 秒。'+(battle.applied?'已按首招和归零时刻取计时段。':'可选择只取计时段。首尾观察仍可恢复。'))
 }
 const manual=o.videoDuration??(battle?.applied&&clock.wantsBattle(o.goal)?null:o.desktopDuration)
 const limit=manual??(battle?.applied?battle.duration:null)
 let window
 if(manual!=null){
  const startMs=replayOrigin(events,d),endMs=startMs+limit*1000
  const intro=startMs-d.start
  const beyond=e=>e.ms>=endMs||frame(e.ms-startMs)>=limit*60
  const excluded=d.rows.filter(r=>r.candidate&&beyond(r)).length
  window={startMs,endMs,excluded,...intro>0&&{introMs:intro}}
  // Keep all rows addressable for review. This mask is local to this
  // calculation; it must not alter saved includes, clip time or raw data.
  events=events.map(e=>(intro>0&&e.ms<startMs)||beyond(e)?{...e,include:false}:e)
  d=draft(events,plan.team)
  for(const row of d.rows)if(intro>0&&row.ms<startMs){
   row.outsideWindow=true
   row.detail+='。首招之前的观察，保留在录像中'
  }else if(beyond(row)){
   row.outsideWindow=true
   row.detail+='。超出本次复算时长，保留原录像记录'
  }
  summary.notes.push('从'+(intro?'首招候选':'草稿起点')+' '+startMs+' 毫秒起复算 '+limit+' 秒。'+
   (intro?'初始前台早 '+intro+' 毫秒出现。':'')+(excluded?'区间外有 '+excluded+' 步未参与本次复算。':''))
 }
 const video=summary.video={startMs:d.start,initialSlot:d.initial,steps:d.steps.length,observations:events.length,
  durationSource:window?'manual':battle?.applied?'timer':'automatic',...(window?{window}:{}),
  inputs:d.rows.filter(r=>r.evidence==='input').length,linked:d.rows.filter(r=>r.effectEvent).length,
  unconfirmed:d.rows.filter(r=>r.unconfirmed).length,
  estimates:d.rows.filter(r=>r.evidence==='estimate'&&r.candidate).length,
  floating:d.rows.filter(r=>r.source==='floating'&&r.status!=='已忽略').length,
  observedHits:d.rows.filter(r=>r.evidence==='hit'&&r.status!=='已忽略').length,
  unassigned:d.rows.filter(r=>r.evidence==='damage'&&r.status!=='已忽略').length,
  pending:d.rows.filter(r=>['待核对','帧冲突','超出范围'].includes(r.status)).length,matched:0,
  reference:!!plan.steps.length&&o.reference!==false}
 rows.push(...d.rows)
 const used=d.rows.filter(r=>r.status!=='已忽略')
 video.evidence={
  controls:used.filter(r=>r.evidence==='input').length,
  releases:used.filter(r=>r.releaseMs!=null).length,overlaps:used.filter(r=>r.overlap).length,
  meter:used.filter(r=>r.source==='meter'&&['damage','hit'].includes(r.evidence)).length,
  labels:used.filter(r=>r.source==='floating'&&r.evidence==='damage').length,
  fromLabels:used.filter(r=>r.source==='floating'&&r.evidence==='estimate'&&r.candidate).length,
  pendingNormals:used.filter(r=>r.cue?.startsWith('normal')&&r.status==='待核对').length,
  sameFrame:used.filter(r=>r.observedFrame!=null).length
 }
 if(video.evidence.pendingNormals)summary.notes.push('有 '+video.evidence.pendingNormals+' 段普攻仅由飘字连段推测，待确认后才会放入草稿。')
 if(video.evidence.sameFrame)summary.notes.push('有 '+video.evidence.sameFrame+' 次切人和冷却在同一帧出现。只在草稿中分开 1 帧，原片时刻不变。')
 const damage=require('./video-damage.cjs'),totals=damage.read(o.damageTotals,plan.team.length)
 let verified
 if(mainClock){video.timer=mainClock;summary.notes.push('主片'+mainClock.text)}
 if(checkClock){video.validationTimer=checkClock;summary.notes.push('复验片'+checkClock.text)}
 if(mainClock?.stop){
  const end=mainClock.stop.ms
  let count=0
  for(const r of rows)if(r.ms>=end&&r.status!=='已忽略'&&r.evidence!=='gap'){
   r.afterTimer=true
   r.detail+='。倒计时已经归零，未用于时序校准。请核对是否还在战斗'
   if(r.candidate)count++
  }
  if(count){
   video.afterTimer=count
   summary.notes.push('计时归零后有 '+count+' 步。仍保留在草稿中，请核对是否需要忽略。归零不代表目标被击破。')
  }
 }
 const timingWarning=mainClock?.issue?'主片'+mainClock.text:checkClock?.issue?'复验片'+checkClock.text:''
 summary.notes.push('草稿按画面时间记录。遮挡和未确认的低置信动作不补写。命中、就绪与冷却都不能证明真实按键时刻。')
 video.restarts=d.rows.filter(r=>r.restart).length
 if(video.restarts)summary.notes.push('本次有 '+video.restarts+' 处按第三枪后的实测间隔试算重起，仅作用于草稿。没有据此修改原连段规则。')
 if(video.estimates)summary.notes.push('有 '+video.estimates+' 个起手由体力弧、资源变化或连段出伤估算，只用于试排，不参与技能时序拟合。')
 if(video.floating)summary.notes.push('飘字只能说明画面出现了数字，不能区分前后台和攻击目标。普攻连段和中途切招只列候选，不用飘字自动校准命中。')
 else if(video.unassigned)summary.notes.push('另有 '+video.unassigned+' 次前台累计伤害变化，未归属动作。')
 if(plan.steps.length&&o.reference!==false){
  try{
   const r=run(plan),refs=prepare(plan,r).rows.filter(a=>!a.skip&&!a.wait)
   const {index,pairs,seen}=associate(events,rows,refs)
   calibrationRefs=refs
   video.unmatched=seen.length
   if(pairs.length){
    const anchor=pairs[0]
    video.referenceStep=anchor.ref.index+1;video.anchorMs=anchor.event.ms;video.anchorFrame=anchor.expected
    for(const {event,ref,expected} of pairs){
     const row=rows[index.get(event)]
     row.step=ref.index+1;row.refFrame=expected;row.cycle=ref.cycle;row.repeat=ref.repeat
     row.refAction=ref.label
     row.drift=frame(event.ms-anchor.event.ms)-(expected-anchor.expected)
     row.detail+='，参照第 '+row.step+' 步 '+ref.label+' F'+expected+'，相对偏移 '+(row.drift>0?'+':'')+row.drift+' 帧'
    }
    video.matched=pairs.length
    video.maxAbsDrift=Math.max(...rows.map(r=>Math.abs(r.drift||0)))
    video.intervals=intervals(rows,pairs,refs,index)
    if(Object.values(video.intervals).some(Boolean))
     summary.notes.push('逐条间隔独立比较按键、可见出手和首次命中。冷却图标不作为出手帧，时间差不能直接当作可取消帧。')
    video.unmatched=seen.length-pairs.length
    const observed=new Set(pairs.map(p=>p.ref))
    // These are gaps in the evidence between two matched events. Never
    // generate a hidden cast or conclude a player missed it from this alone.
    const included=pairs.map(p=>refs.indexOf(p.ref))
    const span=refs.slice(Math.min(...included),Math.max(...included)+1)
    const gaps=span.filter(a=>!observed.has(a)&&['skill','burst','swap'].includes(a.originKey))
    video.gapCount=gaps.length
    video.referenceGaps=gaps.slice(0,24).map(a=>({step:a.index+1,cycle:a.cycle,slot:a.actor+1,
     key:a.originKey,action:a.label,frame:a.frame}))
    const special=video.referenceGaps.filter(a=>a.action?.includes('裁灭'))
    if(special.length)summary.notes.push('原轴'+special.map(g=>'第 '+g.step+' 步'+g.action).join('、')+'缺少匹配画面，需人工核对。')
    summary.notes.push('以 '+anchor.event.ms+' ms 对齐原轴 F'+anchor.expected+'。按同队员、动作和顺序匹配，漏招和重复动作可能导致错配。')
   }
  }catch(e){summary.notes.push('当前排轴无法生成参照，已保留独立的录像草稿。')}
 }
 if(d.steps.length){
  const current={...plan,steps:d.steps,cycles:1,duration:limit??replayDuration(d.steps),
   interactive:{version:1,initial:d.initial-1}}
  video.duration=current.duration
  if(!limit)summary.notes.push('自动复算 '+current.duration+' 秒。按末步另留约 3 秒并取整，范围 5 至 600 秒。比较 DPS 时请统一复算时长。')
  try{
   const r=run(current)
   const states=new Map(r.why.actions.map(a=>[a.id,a]))
   video.notExecuted=0;video.accepted=0
   for(const row of rows)if(row.candidate){
    const a=states.get(row.candidate.sid)
    row.simulated=a?.start??null
    row.simulationState=a?.state??'unknown'
    row.simulationReason=a?.reason??''
    if(a?.state!=='executed'||a.start!==row.frame){
     row.status='需复核';video.notExecuted++
     row.detail+='。原始时间版未按时执行，'+(a?.reason||(a?.start!=null?'模拟 F'+a.start+' 才出手':'请检查上一动作'))
    }else{
     video.accepted++
     if(row.unconfirmed)row.status='仅按键'
    }
   }
   if(totals&&video.accepted===d.steps.length&&!r.why.unrequested?.length&&r.why.actions.length===d.steps.length)
    verified={mode:'candidate',hits:r.hits,duration:current.duration}
  }catch(e){summary.notes.push('草稿未通过模拟复核，请检查起始状态、动作和技能参数。')}
  const editor=ordered(rows,plan.team)
  if(editor[0]?.openingFrom)summary.notes.push('顺序版从画面确认的 '+d.initial+' 号位开始，保留第一次切人。')
  try{
   const untimed={...current,steps:editor}
   delete untimed.interactive
   const replay=run(untimed)
   video.editor={steps:editor.length,duration:untimed.duration,attempts:d.steps.length,
    executed:replay.why.actions.filter(a=>a.state==='executed').length,
    blocked:replay.why.actions.filter(a=>a.state!=='executed').length,
    unrequested:replay.why.unrequested?.length||0}
   summary.notes.push('顺序版合并同队员的连续普攻，保留换人和按键尝试，由模拟器排队执行。'+(video.restarts?'仅重起试验保留指定的起手间隔。':'不会保留录屏间隔。'))
   if(!mainClock?.issue)try{
   const adjusted=projectRecording({rows,editor:untimed,replay,current,run,
    limit,manual:!!window})
    editorPlan=untimed;editorRefs=adjusted.refs
    if(adjusted.report){
     const fix=video.retimed=adjusted.report
     if(totals||plan.team.some(m=>m.id==='nefer'))
      verified=fix.formChanges?null:{mode:'retimed',hits:adjusted.hits,duration:fix.duration}
     if(fix.method==='readiness'){
      const waits=fix.energyWaits
      summary.notes.push('压紧动作后资源或接招有冲突。按录像时刻逐步等到可出手，再用零缓冲独立复算。'+
       (waits.length?'本次有 '+waits.length+' 步等待能量，首次在第 '+waits[0].step+' 步等了 '+waits[0].frames+
        ' 帧。请检查起始能量、产球和接球，勿把这段等待计入前摇。':''))
     }
     summary.notes.push('校时版在本次模拟中按时执行 '+fix.executed+' 步，移动 '+fix.changed+' 步，最大 '+fix.maxShift+
      ' 帧。'+(fix.formChanges?fix.formChanges+' 步段数与录像候选不同。':'')+'未改写原始观察。')
     if(fix.reviewShifts)summary.notes.push('有 '+fix.reviewShifts+' 步移动超过 12 帧且超出采样范围。模拟能执行仍可能漏招，请先检查这一段。')
    }else if(!video.inputs)summary.notes.push(adjusted.issue)
   }catch{summary.notes.push('校时版未通过独立复算。已保留时间版和顺序版。')}
   else summary.notes.push('主片计时存在疑点。保留原始时间与顺序，暂停校时版试算。')
  }catch(e){summary.notes.push('当前记录不能转为普通动作顺序版。')}
 }
 const reference=calibrationRefs?.length?calibrationRefs:editorRefs||[]
 function inspect(list,items,timer,cut){
  const end=Math.min(cut??Infinity,timer?.stop?.ms??Infinity)
  if(Number.isFinite(end)){
   // A back-calculated start can be in the window while its visual
   // evidence is outside. Keep event indices stable for the review UI.
   list=list.filter(e=>e.ms<end).map(e=>e.observedMs>=end?{...e,include:false}:e)
   items=items.slice(0,list.length)
  }
  return {events:list,rows:items,refs:reference,pairs:reference.length?associate(list,items,reference).pairs:[]}
 }
 const calibration=require('./video-calibration.cjs').analyze({
  ...inspect(events,rows,mainClock,window?.endMs),secondary:confirm?inspect(confirm,draft(confirm,plan.team).rows,checkClock):null,
  plan:calibrationRefs?.length?plan:editorPlan,basis:calibrationRefs?.length?'reference':editorPlan?'editor':'observations',
  execute,timingWarning,goal:o.goal,elements:plan.team.map(m=>api?.chars?.[m.id]?.el)})
 for(const r of rows)if(r.confirmedMiss&&r.status!=='已忽略'){
  r.status=r.canMarkMiss?'确认未出手':'标记冲突'
  r.detail+=r.canMarkMiss?'。已人工核对这次战技未出手':'。未出手标记与现有证据不匹配，未用于边界判断'
 }
 if(calibration.points.length||confirm||calibration.request){
  video.calibration=calibration
  if(!timingWarning&&calibration.points.some(p=>p.axis==='skillToPhantasm')){
   try{
    const trial=require('./video-continuation.cjs').trial({calibration,rows,video,plan,verified,run})
    if(trial){
     calibration.continuation=trial;summary.notes.push(trial.text)
     if(calibration.request?.axis==='skillToPhantasm')calibration.request.text+=trial.text
    }
   }catch{summary.notes.push('连续长按副本未完成复算，保留校时版和测量区间。')}
  }
  summary.notes.push('实测 '+calibration.points.length+' 个时间区间。'+(confirm?
   '第二段录像与主样本相符的组数为 '+calibration.verified+'。':'可用另一次战斗复验。'))
  if(calibration.displayOnly)summary.notes.push('有 '+calibration.displayOnly+' 个同色飘字区间只供回看，归属待确认。')
 }
 if(video.inputs)summary.notes.push('观察到 '+video.inputs+' 次按键回显，'+video.unconfirmed+' 次战技或爆发尝试未在 600 毫秒内匹配到图标变化。连点和遮挡时可能漏配，不代表判定失败。')
 video.retries=retries(rows)
 if(!mainClock?.issue)checkHypothesis(events,rows,video,plan,run,o.budget)
 const hypothesis=video.hypothesis
 if(hypothesis)summary.notes.push(hypothesis.detail+'。')
 const review=!mainClock?.issue&&require('./video-schedule.cjs').reviewTiming(rows,video)
 if(review){
  video.review=review
  summary.notes.push(review.text)
 }
 const suspect=rows.find(r=>r.beforeReadyMs>0&&r.refAction?.includes('裁灭')&&r.simulated==null)||
  rows.find(r=>r.unconfirmed&&!r.retry&&r.refAction?.includes('裁灭')&&r.simulated==null)||
  rows.find(r=>r.unconfirmed&&!r.retry&&r.simulated==null)||(hypothesis&&rows[hypothesis.event-1])||
  (review&&rows[review.event-1])||rows.find(r=>r.formMismatch)||rows.find(r=>r.shiftWarning)||
  rows.find(r=>r.status==='帧冲突'||r.status==='超出范围')||
  rows.find(r=>r.afterTimer&&r.candidate)||(!video.retimed&&rows.find(r=>r.status==='需复核'))||rows.find(r=>r.status==='待核对'&&r.evidence!=='damage')
 if(suspect){
  video.inspect={event:suspect.event,ms:suspect.ms,slot:suspect.slot,action:suspect.refAction||suspect.action,
   step:suspect.step??null,frame:suspect.frame,readyMs:suspect.readyMs,beforeReadyMs:suspect.beforeReadyMs,
   reason:suspect.hypothesis?.detail||suspect.timingWarning||(suspect.shiftWarning||suspect.formMismatch?suspect.detail:suspect.simulationReason||suspect.detail)}
 }
 require('./video-review.cjs').build(video,rows,events)
 if(video.checkCount)summary.notes.push('按优先级整理了 '+video.checkCount+' 处疑点。'+(video.chainCount?'其中 '+video.chainCount+' 组普攻可回看片段后整组试采。':''))
 const fit=video.retimed
 const adjusted=fit&&fit.executed===d.steps.length&&fit.steps===fit.executed
 const gap=video.referenceGaps?.find(g=>g.action?.includes('裁灭'))
 const timing=calibration.trial
 const cadence=!calibration.request&&calibration.groups.find(g=>g.pass&&g.axis==='hitToHit')
 summary.advice=timingWarning+(calibration.request?.text||'')+(review&&!hypothesis?review.text:'')+'从 '+events.length+' 条观察整理出 '+d.steps.length+' 步，'+video.pending+' 条待核对。'+
  (video.reference?video.matched+' 条与当前轴对齐。':'独立还原，未使用原轴动作。')+
  (video.estimates?'其中 '+video.estimates+' 次为估计起手。':'')+
  (video.afterTimer?'约 '+(mainClock.stop.ms/1000).toFixed(3)+' 秒计时归零，之后 '+video.afterTimer+' 步待核对。':'')+
  (video.restarts?'试算了 '+video.restarts+' 处第三枪后重起。':'')+
  (timing?.canSave?'第 '+timing.step+' 步裁灭二段复验相符，可在副本上试 '+timing.candidate+' 帧命中，后续按键时间不变。':'')+
  (cadence?'两场'+cadence.action+'命中间隔相符，主样本中位数 '+cadence.candidate+' 帧，含接招等待。':'')+
  (adjusted&&(!review||hypothesis)?'校时版 '+fit.executed+' 步全部按时执行，最大调整 '+fit.maxShift+' 帧。'+
   (hypothesis?'请核对 '+(hypothesis.ms/1000).toFixed(3)+' 秒。'+hypothesis.detail+'。':
    fit.formChanges?'有 '+fit.formChanges+' 步段数与画面不符，请回看 '+(suspect.ms/1000).toFixed(3)+' 秒。':
    fit.reviewShifts?'有 '+fit.reviewShifts+' 步时差偏大，请从 '+(rows[fit.firstShift-1].ms/1000).toFixed(3)+' 秒附近检查漏招。':''):'')+
  (video.unconfirmed?'有 '+video.unconfirmed+' 次 E / Q 缺画面佐证。':'')+
  (suspect&&video.inputs?'建议回看 '+(suspect.ms/1000).toFixed(3)+' 秒的'+(suspect.refAction||suspect.action)+
   (suspect.beforeReadyMs?'，约 '+suspect.beforeReadyMs+' 毫秒后才看到图标亮起':'')+'。':'')+
  (gap?'原轴第 '+gap.step+' 步'+gap.action+'缺少对应画面。':'')+
  (!d.steps.length?'请补充能确认队员和动作的画面。':video.notExecuted?(adjusted?'原始时间版仍有 '+video.notExecuted+' 步未按时执行。':'先核对 '+video.notExecuted+' 个未按时执行的动作。'):'请核对换人、普攻段数和长按，再另存。')
 if(totals){
  const tally=video.damage=damage.compare(totals,video,verified)
  summary.notes.push(tally.text)
  if(/伤害|差距|偏差|差额|dps/i.test(o.goal))summary.advice=tally.text+summary.advice
 }
 const replayRisk=/(?:换种子|多种子|稳定性|稳不稳|容错|掉招|漏招|断轴|充能够不够|能量风险|能量缺口|[差缺]多少(?:点)?能量|能量(?:差多少|够不够|不足|不够|何时补足)|等球多久|(?:爆发|大招|Q).{0,6}(?:放不出|没放出))/i
 const waits=require('./video-delay.cjs')
 const sequence=require('./video-wait-sequence.cjs').requested(o.goal)
 const delay=!sequence&&waits.requested(o.goal)
 const tune=require('./video-fit-trial.cjs').requested(o.goal)
 const pairs=require('./video-paired-damage.cjs').requested(o.goal)
 if((delay||pairs||tune||sequence||replayRisk.test(o.goal))&&!/(?:不要|不用|无需|不做|不必|不想|不需要|别|不)\s*(?:再)?(?:复测|换种子|多种子)/.test(o.goal)&&
    !new RegExp('(?:不要|不用|无需|不做|不必)\\s*(?:检查|分析|复测)?\\s*'+replayRisk.source,'i').test(o.goal)){
  try{
   video.reliability=require('./video-reliability.cjs').analyze({plan,video,rows,run,progress,budget:o.budget,step:o.step,
    delay,tune,sequence,expand:o.expand,frames:delay||sequence?waits.offset(o.goal):undefined})
  }catch{video.reliability={tested:0,text:'换种子复算中断，未统计不完整样本。请缩短片段或减少组数再试。'}}
  summary.notes.push(video.reliability.text)
  summary.advice=video.reliability.text+summary.advice
 }
}
module.exports={normalize,align,draft,ordered,retries,intervals,associate,analyze}
