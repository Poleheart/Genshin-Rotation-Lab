'use strict'
// A frame of HUD evidence is not a frame of physical input. Keep the clocks
// separate, and never use starts back-calculated from hits as fit targets.
const {compare}=require('./macro-compare.cjs')
const {signalMatches,sustainedSkill}=require('./video-schedule.cjs')
const attempts=require('./video-attempts.cjs')
const readiness=require('./video-readiness.cjs')
const frame=ms=>Math.round(ms*.06)
const median=a=>{
 const x=[...a].sort((i,j)=>i-j)
 return Math.round((x[(x.length-1)>>1]+x[x.length>>1])/2)
}
const stages={verdict1:'裁灭一段',verdict2:'裁灭二段',verdict3:'裁灭三段',recast:'战技二次施放',stance:'长按战技',
 shadow:'奈芙尔战技',phantasm:'幻戏'}
const title={castToHit:'可见动作 → 首次命中',inputToHit:'按键回显 → 首次命中',
 inputToCast:'按键回显 → 可见动作',burstToReady:'爆发 → 首次图标就绪',readyToCast:'图标就绪 → 可见动作',
 hitToHit:'相邻两次首次命中',pipToHit:'战技扣次数 → 首次跳数',dewToHit:'草露发亮 → 本体首跳',
 pipToDew:'战技扣次数 → 草露发亮',dewToDew:'相邻两次草露发亮'}
const usable=e=>!e.clippedStart&&e.cue!=='toggle'&&e.include!==false&&(e.confidence!=='low'||e.include===true)
const resourceEdge=e=>e.source==='hud'&&e.kind==='estimate'&&['shadow','phantasm'].includes(e.cue)&&
 Number.isSafeInteger(e.observedMs)&&e.observedMs>=e.ms&&e.observedWindowMs>0&&e.observedWindowMs<=90
function duplicate(a,b){
 // Compare the observable clock, excluding inferred times, free text and
 // optional keyboard traces. Changing the clip offset cannot make a new run.
 function stamps(items){
  const observed=items.filter(e=>['cast','active','hit','ready','cooldown'].includes(e.kind))
  if(observed.length>=2)return observed.map(e=>[e.slot,e.key,e.kind,e.ms])
  return items.filter(e=>e.kind!=='estimate'||resourceEdge(e)).map(e=>resourceEdge(e)?
   [e.slot,e.key,e.cue,e.observedMs]:[e.slot,e.key,e.kind,e.ms])
 }
 // A second export may have a different scoreboard or start estimates.
 // Compare the resource edges independently so neither can disguise a copy.
 const edges=items=>items.filter(resourceEdge).map(e=>[e.slot,e.key,e.cue,e.observedMs])
 const r=edges(a),s=edges(b)
 if(Math.min(r.length,s.length)>=2&&sameClock(r,s))return true
 const x=stamps(a),y=stamps(b)
 return sameClock(x,y)
}
function sameClock(x,y){
 const [short,long]=x.length<=y.length?[x,y]:[y,x]
 if(short.length<2)return true
 // The opening of two runs may use an identical macro. Require the
 // signature to cover most of the shorter sample, including all short clips.
 const width=Math.min(short.length,Math.max(6,Math.ceil(short.length*.7)))
 for(let i=0;i<=short.length-width;i++){
  const s=short[i]
  for(let j=0;j<=long.length-width;j++){
   const start=long[j]
   if(s[0]!==start[0]||s[1]!==start[1]||s[2]!==start[2])continue
   const offset=s[3]-start[3]
   let k=1
   for(;k<width;k++){
    const u=short[i+k],v=long[j+k]
    if(u[0]!==v[0]||u[1]!==v[1]||u[2]!==v[2]||Math.abs(u[3]-v[3]-offset)>1)break
   }
   if(k===width)return true
  }
 }
 return false
}
function reading(start,end,i,j){
 const ms=end.ms-start.ms,observed=frame(ms)
 const low=Math.min(observed,Math.max(0,Math.ceil((ms-(end.windowMs??17))*.06-1e-6)))
 const high=Math.max(observed,Math.floor((ms+(start.windowMs??17))*.06+1e-6))
 return {from:i+1,to:j+1,fromMs:start.ms,toMs:end.ms,ms,observed,low,high}
}
// A chain of distinct, independently observed first hits can expose rhythm
// even if neither press is visible. Never fit a cancel window from this.
function contactSpans(events,linked,refs){
 const result=[],axis='hitToHit'
 const brief=e=>e.key==='attack'?'第'+e.cue.at(-1)+'枪':'裁灭'+'一二三'[Number(e.cue.at(-1))-1]
 let last=-1
 for(const [i,e] of events.entries()){
  if(e.kind==='gap'||e.key==='swap'){last=-1;continue}
  if(e.include===false||e.kind==='ready')continue
  if(e.kind!=='hit')continue
  const j=last
  last=e.confidence!=='low'&&/^(spear[1-5]|verdict[1-3])$/.test(e.cue)?i:-1
  if(last<0||j<0)continue
  const h=events[j]
  if(h.slot!==e.slot||e.ms<=h.ms||e.ms-h.ms>2000)continue
  if(h.key==='attack'&&e.key==='attack'){
   if(+h.cue.at(-1)+1!==+e.cue.at(-1))continue
  }else if(h.key==='skill'&&e.cue!=='spear1')continue
  const between=events.slice(j+1,i).filter(x=>{
   if(x.include===false||x.kind==='ready')return false
   // The estimated next normal can appear shortly before this hit.
   // Disregard that estimate only if the next independent hit proves
   // its association, without crossing a cut or an intervening action.
   if(x.kind==='estimate'&&x.slot===e.slot&&e.key==='attack'&&x.confidence!=='low'&&
      x.cue==='spear'+(Number(e.cue.at(-1))+1)&&x.observedMs>e.ms&&e.ms-x.ms<=130){
    const next=events.slice(i+1).find(y=>y.include!==false&&y.kind!=='ready')
    if(next?.kind==='hit'&&next.slot===x.slot&&next.ms===x.observedMs&&next.cue===x.cue&&next.confidence!=='low')return false
   }
   return true
  })
  // Allow one marker for the arrival at the second endpoint. Estimates
  // must explicitly identify that exact hit, never supply its timestamp.
  if(between.length>1||between.some(x=>x.slot!==e.slot||x.confidence==='low'||x.cue!==e.cue||
   !(x.kind==='cast'||x.kind==='estimate'&&x.observedMs===e.ms)))continue
  const a=linked.get(h),b=linked.get(e)
  const comparable=a&&b&&refs.includes(a)&&refs.indexOf(b)===refs.indexOf(a)+1&&
   signalMatches(h,a)&&signalMatches(e,b)&&Number.isFinite(a.contacts?.frames?.[0])&&Number.isFinite(b.contacts?.frames?.[0])
  const distance=comparable?b.frame+b.contacts.frames[0]-a.frame-a.contacts.frames[0]:null
  const expected=distance>0?distance:null
  const observed=reading(h,e,j,i)
  const signature=[e.slot,axis,h.cue,e.cue,h.source,e.source].join('/')
  const data={slot:e.slot,key:e.key,axis,label:brief(h)+'→'+brief(e),clock:title[axis],
   cue:e.cue,fromCue:h.cue,context:'含接招等待',step:expected===null?null:b.index+1,
   ...observed,expected,delta:expected===null?null:observed.observed-expected}
  result.push({signature,data})
 }
 return result
}
// Without a counter, an isolated, persistent number of the caster's
// element is a useful place to seek. Even the same delay in two recordings
// does not establish ownership or a hit, so these rows can never pass.
const tones={cryo:['cyan','frost'],pyro:['orange'],electro:['violet'],hydro:['blue'],
 geo:['gold'],anemo:['green'],dendro:['green']}
function displaySpans(events,rows,elements){
 const result=[]
 for(const [i,e] of events.entries()){
  if(!['cast','cooldown'].includes(e.kind)||!['skill','burst'].includes(e.key)||!usable(e)||e.confidence==='low')continue
  const colors=tones[elements[e.slot-1]]
  if(!Array.isArray(colors))continue
  const until=e.ms+(e.key==='burst'||e.cue==='verdict3'?2000:1000)
  const matches=[]
  for(let j=i+1;j<events.length&&events[j].ms<=until;j++){
   const x=events[j]
   if(x.include===false||x.kind==='ready')continue
   if(x.kind==='hit'||x.kind==='input'){matches.length=0;break}
   if(x.kind!=='damage')break
   if(x.source==='floating'&&colors.includes(x.tint))matches.push(j)
  }
  if(matches.length!==1)continue
  const j=matches[0],m=events[j]
  if(m.ms-e.ms<80||m.readings<3||m.confidence==='low')continue
  const label=stages[e.cue]||(e.key==='skill'?'战技':'爆发')
  const axis=e.kind==='cast'?'castToNumber':'cooldownToNumber'
  const signature=[e.slot,axis,e.key,e.cue||'',m.tint].join('/')
  const data={slot:e.slot,key:e.key,axis,label,clock:(e.kind==='cast'?'可见出手':'冷却')+' → 同色飘字',
   context:'待确认飘字归属',step:null,displayOnly:true,amount:m.amount,tint:m.tint,readings:m.readings,
   ...reading(e,m,i,j),expected:null,delta:null}
  result.push({signature,data})
  rows[j].nearby={event:i+1,slot:e.slot,key:e.key,delayMs:data.ms}
  rows[j].detail+='。'+e.slot+' 号位'+label+'图标变化后 '+data.ms+' 毫秒出现，仅供回看，未归属。'
 }
 return result
}
// A backdated start is not a timestamp. The *two* directly observed
// endpoints here are a resource transition and a separate meter increase.
// Neither the rule's assumed windup nor an aligned simulation enters this
// interval. Do not attach a fit target or a timing parameter to the result.
function resourceSpans(events){
 const spans=[]
 for(const [i,e] of events.entries()){
  if(e.include===false||e.confidence==='low'||!resourceEdge(e))continue
  const axis=e.cue==='shadow'?'pipToHit':'dewToHit'
  for(let j=i+1;j<events.length;j++){
   const h=events[j]
   if(h.ms-e.observedMs>450||h.kind==='gap'||h.key==='swap')break
   if(h.slot!==e.slot||h.kind==='ready')continue
   // The inferred charge start can precede the preceding E's last
   // counter. Compare the observed resource and counter timestamps only.
   if(h.kind==='estimate'&&h.key!==e.key&&(h.observedMs>e.observedMs||
     h.cue==='stamina'&&h.observedMs===e.observedMs&&e.cue==='phantasm'))continue
   if(h.ms<e.observedMs&&(h.kind==='damage'||h.kind==='hit'&&h.cue==='shadow'&&e.cue==='phantasm'))continue
   if(h.kind==='hit'&&h.cue===e.cue&&h.key===e.key&&h.ms>e.observedMs&&h.source==='meter'&&
     h.amount>0&&h.windowMs>0&&h.include!==false&&h.confidence!=='low'){
    const span=reading({ms:e.observedMs,windowMs:e.observedWindowMs},h,i,j)
    const data={slot:e.slot,key:e.key,cue:e.cue,axis,label:stages[e.cue],clock:title[axis],
     context:'画面资源变化至木桩跳数',resource:true,amount:h.amount,
     ...span,step:null,expected:null,delta:null}
    spans.push({signature:[e.slot,axis,e.cue,e.source,h.source].join('/'),data})
   }
   break
  }
 }
 return spans
}
// Two independently visible HUD edges survive a missing scoreboard.
// Keep the actual edge samples even if the action estimate changes.
// Never assign a hit, a simulated windup or an earliest-cancel frame.
function hudRhythm(events,rows){
 const result=[]
 let chain=null
 for(const [i,e] of events.entries()){
  if(e.kind==='gap'||e.key==='swap'){chain=null;continue}
  if(['hit','damage','ready'].includes(e.kind))continue
  if(chain&&chain.slot!==e.slot)chain=null
  if(e.key==='dash'&&e.cue==='stamina'&&e.kind==='estimate'){
   if(chain&&e.include!==false&&e.confidence!=='low'&&e.observedMs===chain.last.observedMs)chain.cancel=true
   continue
  }
  if(e.include===false||e.confidence==='low'||!resourceEdge(e)){
   chain=null;continue
  }
  if(e.cue==='shadow'){
   const repeat=chain?.count===3&&e.observedMs>chain.last.observedMs&&e.observedMs-chain.last.observedMs<=2600
   chain={slot:e.slot,last:e,index:i,count:0,repeat,cancel:false}
   continue
  }
  if(!chain)continue
  const axis=chain.count?'dewToDew':'pipToDew'
  const gap=e.observedMs-chain.last.observedMs
  if(chain.count>=3||gap<(chain.count?700:100)||gap>3400){chain=null;continue}
  const context=chain.count?(chain.cancel?'期间有冲刺候选':'期间未确认冲刺'):(chain.repeat?'三次幻戏后再施放':'常规起段')
  const label=chain.count?'草露 '+chain.count+' → '+(chain.count+1):chain.repeat?'再次 E 后首段':'E 后首段'
  const sample=x=>({ms:x.observedMs,windowMs:x.observedWindowMs})
  const data={slot:e.slot,key:e.key,cue:e.cue,axis,label,clock:title[axis],context,hudOnly:true,
   ...reading(sample(chain.last),sample(e),chain.index,i),step:rows[i]?.draftStep??null,expected:null,delta:null}
  result.push({signature:[e.slot,axis,chain.count,context].join('/'),data})
  chain.count++;chain.last=e;chain.index=i;chain.cancel=false
 }
 return result
}
function measure(events,rows,pairs,refs=[],elements=[]){
 const linked=new Map(pairs.map(p=>[p.event,p.ref]))
 const points=[],anchors=new Map(),bursts=new Map(),ready=new Map()
 const seq=(slot,key)=>slot+'/'+key
 function record(start,end,axis,via){
  if(!start||!end||end.ms<start.ms||end.ms-start.ms>12000)return
  const a=linked.get(start),b=linked.get(end),lifetime=axis==='burstToReady'||axis==='readyToCast'
  if(!lifetime&&a&&b&&a!==b)return
  if(via&&linked.has(via)&&(a&&a!==linked.get(via)||b&&b!==linked.get(via)))return
  const ref=lifetime?(axis==='burstToReady'?a:b):(a||b)
  const quantity=via||(axis==='readyToCast'?end:start)
  const cue=quantity.cue||end.cue
  const form=cue??(ref?.stage?'裁灭'+ref.stage:quantity.hold?'hold':'')
  const key=quantity.key
  const offset=ref?.contacts?.frames?.[0]
  let expected=null
  if(!lifetime&&ref){
   const wait=ref.frame-(ref.request??ref.frame)
   if(axis==='inputToCast')expected=wait
   else if(Number.isFinite(offset))expected=offset+(axis==='inputToHit'?wait:0)
  }
  const i=events.indexOf(start),j=events.indexOf(end)
  const label=stages[cue]||ref?.label||rows[events.indexOf(quantity)].action.split(' · ').at(-1)
  // A committed N3 may land after the skill starts. Do not jump over a
  // different attack, hit, party change or gap to find a convenient N3.
  const previous=cue==='verdict2'&&events.some(h=>h.slot===quantity.slot&&h.cue==='spear3'&&
   usable(h)&&h.confidence!=='low'&&h.kind==='hit'&&quantity.ms-h.ms>=-130&&quantity.ms-h.ms<=530&&
   !events.some(e=>e!==h&&e!==quantity&&e.ms>=Math.min(h.ms,quantity.ms)&&e.ms<=Math.max(h.ms,quantity.ms)&&
    e.include!==false&&e.kind!=='ready'&&e.kind!=='damage'&&
    !(e.kind==='input'&&e.key===quantity.key&&e.slot===h.slot&&e.ms<=quantity.ms)))
  const context=cue==='verdict2'?(previous?'第三枪接二段':'前招未确认'):''
  const signature=[quantity.slot,key,axis,form,context,start.source,end.source,via?.source].join('/')
  const span=reading(start,end,i,j)
  const data={slot:quantity.slot,key,axis,label,clock:title[axis],cue,context,step:ref?ref.index+1:null,
   ...span,expected,delta:expected==null?null:span.observed-expected,modelStart:ref?.frame,modelRequest:ref?.request}
  if(via){data.castMs=via.ms;data.castEvent=events.indexOf(via)+1}
  // A negative delta is a hit during the press. Both readings refer to the
  // same hit and must never increase the sample count or adjust the model.
  if(axis==='inputToHit'&&start.releaseMs>start.ms&&!start.clippedStart&&
     !events.slice(i+1).some(e=>e.ms<start.releaseMs&&e.kind==='gap')){
   const delta=end.ms-start.releaseMs
   data.releaseMs=start.releaseMs
   data.heldMs=start.releaseMs-start.ms
   data.releaseToHitMs=delta
   data.releaseToHitFrames=Math.sign(delta)*frame(Math.abs(delta))||0
  }
  if(axis==='castToHit'&&start.cue==='verdict2'&&end.cue==='verdict2'&&previous&&ref?.timingTrial==='verdict2'&&ref.stage==='二段'&&
   signalMatches(start,ref)&&signalMatches(end,ref)&&a===ref&&b===ref&&start.confidence!=='low'&&end.confidence!=='low')
   data.trial=true
  points.push({signature,data,ref})
 }
 for(const [i,e] of events.entries()){
  if(e.include===false)continue
  if(e.kind==='gap'||e.key==='swap'){
   anchors.clear();bursts.clear();ready.clear()
   continue
  }
  const k=seq(e.slot,e.key)
  if(!usable(e)||e.confidence==='low'){
   anchors.delete(k)
   if(e.key==='skill'||e.key==='burst'){bursts.delete(e.slot);ready.delete(seq(e.slot,'skill'))}
   continue
  }
  if(e.kind==='ready'&&e.key==='skill'){
   if(bursts.has(e.slot)){
    record(bursts.get(e.slot),e,'burstToReady')
    bursts.delete(e.slot)
   }
   ready.set(k,e)
  }
  if(e.kind==='input'){
   // Without an independent cast marker, two outstanding attempts can
   // explain the same hit. In particular a queued normal can be pressed
   // before the previous normal lands. Do not pick the last key by default.
   const old=anchors.get(k)
   const pending=old?.input||old?.confirmed
   anchors.set(k,{input:e,unresolved:!!old&&(e.ms-(old.input||old.cast).ms<=4500||
    sustainedSkill(events,pending,e.ms))})
  }
  if(e.kind==='cast'){
   const input=events[rows[i].linkedInput-1]
   // Repeated presses in one confirmation window do not identify the
   // accepted key. A previous completed cast closes the preceding window.
   let unique=input&&input===anchors.get(k)?.input&&input.kind==='input'&&usable(input)&&input.confidence!=='low'
   if(unique)for(let j=i-1;j>=0&&e.ms-events[j].ms<=600;j--){
    const p=events[j]
    if(p.include===false)continue
    if(p.kind==='gap'||p.key==='swap')break
    if(p.slot!==e.slot||p.key!==e.key)continue
    if(p.kind==='cast'||p.kind==='cooldown')break
    if(p!==input&&p.kind==='input'){unique=false;break}
   }
   if(unique)record(input,e,'inputToCast',e)
   anchors.set(k,{cast:e,confirmed:unique?input:null})
   if(e.key==='burst'){
    ready.delete(seq(e.slot,'skill'))
    bursts.set(e.slot,e)
   }
   if(e.key==='skill')bursts.delete(e.slot)
   if(ready.has(k)){record(ready.get(k),e,'readyToCast');ready.delete(k)}
  }
  if(e.key==='skill'&&['cooldown','estimate'].includes(e.kind)){ready.delete(k);bursts.delete(e.slot)}
  if(e.kind==='estimate'||e.kind==='cooldown')anchors.delete(k)
  if(e.kind==='hit'){
   const x=anchors.get(k)
   anchors.delete(k)
   const begin=x?.cast||x?.input
   if(!begin||x.unresolved||begin.cue&&e.cue&&begin.cue!==e.cue)continue
   if(e.ms-begin.ms>4500&&!sustainedSkill(events,x.input||x.confirmed,e.ms))continue
   record(begin,e,x.cast?'castToHit':'inputToHit')
   // Direct endpoint subtraction keeps the original sampling intervals.
   // This shares a hit with the cast span and is not a second trial.
   if(x.confirmed)record(x.confirmed,e,'inputToHit',x.cast)
  }
 }
 readiness.attach(events,rows,points)
 const resources=resourceSpans(events)
 return points.concat(contactSpans(events,linked,refs),displaySpans(events,rows,elements),resources,
  hudRhythm(events,rows),
  require('./video-continuation.cjs').intervals(events,resources,reading))
  .sort((a,b)=>a.data.to-b.data.to||a.data.from-b.data.from)
}
function nextCheck(p,g){
 if(p.hudOnly)return '只量两次资源图标变化，包含操作等待和显示延迟。不能据此确定按键、首次命中或最早打断帧。'
 if(p.axis==='skillToPhantasm')return '同一前台连续两笔木桩首跳，仅比较出伤间隔。请单独核对是否持续按住攻击键。'
 if(p.resource)return '按资源变化与独立木桩跳数核对。这里包含结算与显示延迟，不能用来改前摇或最早取消帧。'
 if(p.displayOnly)return '核对角色、反应和目标。确认是该技能首击后，再标为首次命中。'
 if(p.cue==='verdict2'&&p.context==='前招未确认')
  return '核对二段附近是否有第三枪命中以及其他动作。缺少前招证据时只保留测量。'
 if(g.status==='主样本分散')return '回看主片中差异最大的两次出手，按前招、长按与连段拆开，或换采样更密的原片。'
 if(g.status==='待复验')return '再选另一场相同队员和前招的战斗，保持测量起止点和证据来源一致。'
 if(g.status==='复验有差异'){
  if(p.axis==='hitToHit'||p.axis==='readyToCast')return '对齐两片起点，先查等待、换人和接招差异，勿用它改命中或取消帧。'
  return '点「两段同看」逐帧核对起点与终点，尤其注意遮挡、后台跳数和读数延迟。'
 }
 if(p.axis==='inputToCast')return '这里只量到按键回显与画面变化的间隔。核对更早按下是否同样能出手。'
 if(p.axis==='inputToHit')return '按键至命中含输入和显示延迟，不作为纯动作时长，也不增加独立样本数。'
 if(p.axis==='castToHit')return '两片的可见出手至首击相符。若要找打断边界，另测稍早接招和正常接招，核对两招是否都命中。'
 if(p.axis==='burstToReady')return '核对从爆发到图标亮起的过程，图标亮起不能证明技能立即可用。'
 return '保留这组实测间隔。确认最早接招仍需提前与正常输入的独立记录。'
}
function groups(primary,check){
 const list=new Map()
 for(const item of primary){
  if(!list.has(item.signature))list.set(item.signature,[])
  list.get(item.signature).push(item)
 }
 const groups=[]
 for(const [signature,rows] of list){
  const first=rows[0].data
  const samples=rows.map(x=>x.data.observed)
  const candidate=median(samples),mad=median(samples.map(x=>Math.abs(x-candidate)))
  const holdout=check.filter(p=>p.signature===signature)
  const validation=holdout.map(x=>x.data.observed)
  const largest=Math.max(...samples)-Math.min(...samples)
  const consistent=largest<=4&&rows.every(({data:d})=>d.high-d.low<=6&&candidate>=d.low&&candidate<=d.high)
  // Freeze the training candidate BEFORE looking at the second recording.
  const pass=!first.displayOnly&&consistent&&holdout.length>0&&holdout.every(({data:d})=>
   d.high-d.low<=6&&candidate>=d.low&&candidate<=d.high&&Math.abs(d.observed-candidate)<=3)
  const status=first.displayOnly?'待确认归属':!consistent?'主样本分散':!holdout.length?'待复验':pass?'复验相符':'复验有差异'
  const g={slot:first.slot,action:first.label,clock:first.clock,axis:first.axis,context:first.context,count:samples.length,
   candidate,mad,low:Math.min(...rows.map(x=>x.data.low)),high:Math.max(...rows.map(x=>x.data.high)),
   validationCount:validation.length,validation:validation.length?median(validation):null,
   validationLow:validation.length?Math.min(...validation):null,validationHigh:validation.length?Math.max(...validation):null,
   status,pass,validationMs:holdout[0]?.data.fromMs,
   validationSamples:holdout.map(({data:d})=>({fromMs:d.fromMs,toMs:d.toMs,observed:d.observed,low:d.low,high:d.high,...(d.gate?{gate:d.gate}:{})}))}
  g.nextCheck=nextCheck(first,g)
  attempts.flag(g,rows)
  const index=groups.length
  for(const point of rows)point.data.group=index
  groups.push(g)
 }
 return groups
}
// Keep the goal tied to the requested endpoints. An interval containing
// human waiting time can never answer "what is the earliest cancel?".
function requestFor(goal){
 const s=goal.replace(/\s+/g,'')
 const stage=s.match(/(?:裁灭|特殊E)(?:的)?第?([123一二三])段?|第?([123一二三])段(?:裁灭|特殊E)/i)
 const unlock=/解封|解锁裁灭/.test(s)
 const n=stage?'123一二三'.indexOf(stage[1]||stage[2])%3+1:unlock?1:null
 const cue=n?'verdict'+n:/长按(?:战技|E)/i.test(s)?'stance':null
 const cancel=/打断|取消|最早|提前|预输入|后摇/.test(s)
 if(!n&&!/按键|按下/.test(s)){
  if(/草露.*(?:草露|间隔|节奏)|(?:相邻|连续).*草露/.test(s)&&!/(?:战技|E).*草露/i.test(s))
   return {cue:'phantasm',axis:'dewToDew',cancel}
  if(/(?:次数|扣层|战技|E).*(?:草露|资源图标)|无木桩.*幻戏/i.test(s)&&!/命中|跳数/.test(s))
   return {cue:'phantasm',axis:'pipToDew',cancel}
  if(/(?:战技|E).*(?:幻戏|奈芙尔重击)|奈芙尔.*(?:连续|衔接|长按|保持)/i.test(s))
   return {cue:'phantasm',axis:'skillToPhantasm',cancel}
  if(/幻戏|草露/.test(s))return {cue:'phantasm',axis:'dewToHit',cancel}
  if(/奈芙尔.*(战技|E|次数)/i.test(s))return {cue:'shadow',axis:'pipToHit',cancel}
 }
 if(!cue&&!cancel)return
 const missed=/(没|未|不|漏)(有)?(能)?(按|放|打|施放|出|接|触发|成功)|[丢吞](了)?(键|输入|招)|按早|早按|按得太早|打不出|放不出/.test(s)
 const wait=/就绪|亮起|亮了|等了|等待|多久后|接上/.test(s)
 const burst=n===1&&(unlock||/(爆发|Q).*(就绪|亮起|亮了)/i.test(s))&&!missed&&!/(出手|接招|等待|按键|按下|等了|亮起后|就绪后|解封后|命中)/.test(s)
 if(burst)return {cue,axis:'burstToReady',cancel,gate:true}
 if(n&&(missed||wait||unlock&&!/命中|出伤/.test(s)))return {cue,axis:'readyToCast',cancel,gate:true,missed}
 const incoming=n&&/第?[12345一二三四五]枪(?:命中)?(?:后)?(?:接|到|→|衔接)/.test(s)
 const outgoing=n&&/(?:裁灭|特殊E).*(?:接|到|后|→).*(?:枪|普攻)/i.test(s)
 const lance=s.match(/([12345一二三四五])枪/)
 const other=lance?'spear'+('12345一二三四五'.indexOf(lance[1])%5+1):null
 const axis=incoming||outgoing?'hitToHit':wait?'readyToCast':
  /按键|按下/.test(s)?(/命中|出伤/.test(s)?'inputToHit':'inputToCast'):'castToHit'
 return {cue,axis,outgoing:!!outgoing,other,cancel}
}
function answer(want,result){
 const {cue,axis,outgoing,cancel,other}=want
 const name=stages[cue]||'指定动作'
 const text=cancel?'画面无法确定最早取消帧。需要核对提前按与正常按两次试验里，前后两招是否都执行和命中。':''
 if(!cue)return {axis,cancel,text}
 if(axis==='pipToDew'||axis==='dewToDew'){
  const points=result.points.filter(p=>p.axis===axis)
  const p=points[0]
  if(!p)return {axis,cue,cancel,text:text+'没有连续可读的「'+title[axis]+'」图标，请检查前台、遮挡和采样间隔。'}
  const info=[...new Set(points.map(x=>x.group))].map(index=>{
   const g=result.groups[index]
   return (axis==='dewToDew'?g.action+'，':'')+g.context+' '+g.count+' 次，中位 '+g.candidate+' 帧'
  })
  return {axis,cue,cancel,point:result.points.indexOf(p),group:p.group,
   text:text+title[axis]+'。'+info.join('。')+'。'+result.groups[p.group].nextCheck}
 }
 if(axis==='skillToPhantasm'){
  const all=result.points.filter(p=>p.axis===axis)
  const p=all.find(x=>x.chain)||all[0]
  if(!p){
   if(result.points.some(x=>x.axis==='pipToDew')){
    const alt=answer({...want,axis:'pipToDew'},result)
    return {...alt,requestedAxis:axis,text:'没有成对的战技和幻戏首跳。可单独核对图标节奏。'+alt.text}
   }
   return {axis,cue,cancel,text:text+'没有成对的奈芙尔战技和幻戏首跳，请保留同一段的草露与木桩统计。'}
  }
  const g=result.groups[p.group]
  return {axis,cue,cancel,point:result.points.indexOf(p),group:p.group,
   text:text+p.context+'，'+p.clock+'共 '+g.count+' 组，中位 '+g.candidate+' 帧。'+g.nextCheck}
 }
 if(want.gate){
  const matches=result.points.filter(p=>p.axis===axis&&p.cue===cue&&p.gate)
  const p=want.missed&&matches.find(p=>p.gate.first)||matches[0]
  if(!p)return {axis,cue,cancel,text:text+name+'缺少「'+title[axis]+'」的连续证据。请核对图标亮起和该段出手，中间不可跨过切人或遮挡。'}
  const g=result.groups[p.group],gate=p.gate
  const observation=(axis==='burstToReady'?'爆发到图标亮起 '+gate.burstToReady+' 帧。':'')+readiness.explain(gate)
  return {axis,cue,cancel,point:result.points.indexOf(p),group:p.group,text:text+name+'，'+observation+
   (g.validationCount?'另一场「'+p.clock+'」中位数 '+g.validation+' 帧。':'')+
   '图标亮起只表示画面变化，不能据此认定丢键或最早可出手帧。'}
 }
 const i=result.points.findIndex(p=>p.axis===axis&&(outgoing?p.fromCue:p.cue)===cue&&
   (axis!=='hitToHit'||!other||(outgoing?p.cue:p.fromCue)===other))
 if(i<0)return {axis,cue,cancel,text:text+name+'缺少「'+title[axis]+'」的成对证据。'+
  (axis.startsWith('input')?'请用单次可确认的按键回显或实测输入时刻，检查是否连按。':'请核对出手、命中和中间动作，不能用估计起手补齐。')}
 const p=result.points[i],g=result.groups[p.group]
 return {point:i,group:p.group,axis,cue,cancel,text:text+p.label+'「'+p.clock+'」主片中位数 '+g.candidate+' 帧'+
  (g.validation==null?'':'，复验中位数 '+g.validation+' 帧')+'。'+g.status+'。'+
  (axis==='hitToHit'||axis==='readyToCast'?'间隔包含玩家接招等待。':'')+(!g.pass?g.nextCheck:'')}
}
function analyze({events,rows,pairs,refs,secondary,plan,basis,execute,timingWarning,elements,goal=''}){
 const primary=measure(events,rows,pairs,refs,elements)
 const duplicateClip=secondary&&duplicate(events,secondary.events)
 const holdout=secondary&&!duplicateClip?measure(secondary.events,secondary.rows,secondary.pairs,secondary.refs,elements):[]
 const buckets=groups(primary,holdout)
 const result={basis,points:primary.map(p=>p.data),groups:buckets,verified:buckets.filter(g=>g.pass).length,
  validation:!secondary?'未复验':duplicateClip?'记录相同或证据不足':!holdout.length?'没有可比较的区间':'已对照',
  notes:['采样范围由前后相邻画面的时间差估算，未含网络、画面显示和木桩结算延迟。命中时刻不能确定最早接招帧。']}
 result.displayOnly=primary.filter(p=>p.data.displayOnly).length
 result.hudOnly=primary.filter(p=>p.data.hudOnly).length
 if(result.hudOnly)result.notes.push('含 '+result.hudOnly+' 段直接可见的资源图标变化。两个端点均取自原片，仅供核对节奏，不调整命中帧。')
 const resources=primary.filter(p=>p.data.resource).length
 if(resources)result.notes.push('含 '+resources+' 段资源变化到木桩跳数的间隔。起点取图标实际变化，未用估计起手倒推技能时间。')
 const requested=requestFor(goal)
 if(result.displayOnly)result.notes.push('其中 '+result.displayOnly+' 段只量到同色飘字出现，不证明属于该角色，不计入复验相符。')
 if(duplicateClip){
  result.notes.push('复验记录缺少独立证据。请使用另一次战斗，改片头或重新导出同一段不能作复验。')
  for(const group of buckets)group.nextCheck='改用另一次战斗的独立录像。'
 }
 if(timingWarning){
  result.notes.unshift(timingWarning+'下表保留媒体时间，暂停复验和参数试算。')
  result.validation='需核对计时'
  result.verified=0
  for(const group of buckets){group.status=result.validation;group.pass=false;group.nextCheck='先选原速连续片段重扫，再进行复验。'}
  if(requested)result.request={text:'计时存在疑点，请用原速片段重新核对。'}
  return result
 }
 const tests=attempts.collect(primary,holdout,{events,rows},!duplicateClip&&secondary)
 if(tests.length){
  result.attempts=tests
  result.notes.push('输入时机按同一槽位、裁灭段数、前招和证据来源分开。未配对的 E 需人工确认，保留原输入时刻。')
 }
 if(requested){
  result.request=answer(requested,result)
  if(requested.cancel||requested.missed||requested.gate){
   const match=tests.find(g=>g.cue===requested.cue&&g.between)||tests.find(g=>g.cue===requested.cue)
   if(match)result.request.text+=match.text
  }
 }
 const chosen=primary.find(p=>p.data.trial&&buckets[p.data.group].pass&&
  (!requested||!requested.cancel&&requested.axis==='castToHit'&&requested.cue===p.data.cue)&&
  holdout.some(q=>q.signature===p.signature&&q.data.trial))
 if(chosen&&plan&&execute){
  const group=buckets[chosen.data.group]
  try{
   const test=compare(execute,{plan,action:chosen.ref,candidate:group.candidate})
   const safe=test.canSave&&!test.changed&&test.before.next===test.after.next
   result.trial={point:primary.indexOf(chosen),index:test.index,step:test.index+1,params:test.params,candidate:test.candidate,
    current:test.current,seed:test.seed,canSave:safe,changed:test.changed,
    issue:test.issue||(!safe?'按键或后续动作时间发生变化，请逐步检查。':''),before:test.before,after:test.after}
   result.notes.push('在复制的排轴上只改变二段命中帧。变化的按键 '+test.changed+' 个。实机显示偏移仍需核对。')
  }catch(e){
   result.notes.push('该次二段无法独立试算。'+String(e.message).slice(0,145))
  }
 }
 return result
}
module.exports={analyze,duplicate,measure,groups}
