'use strict'
// Ranges here describe observations relative to the same on-screen gate.
// Unconfirmed inputs are not negative samples. No value from this module
// becomes an engine constant, an input event or an automatic parameter.
const text=x=>x>0?'+'+x:String(x)
const marker=(a,origin)=>{
 const delta=a.ms-origin.ms
 const offset=Math.sign(delta)*Math.round(Math.abs(delta)*.06)
 return {ms:a.ms,offset,low:Math.min(offset,Math.ceil((delta-(a.windowMs??17))*.06-1e-6)),
  high:Math.max(offset,Math.floor((delta+(origin.windowMs??17))*.06+1e-6))}
}
function findAttempt(p,events,rows,clip){
 const gate=p.gate
 const start=events[p.from-1],end=events[p.to-1]
 const last=events[gate.pairedEvent-1],first=events[gate.first?.event-1]
 const ok=e=>e&&e.kind==='input'&&e.key==='skill'&&e.slot===p.slot&&e.confidence!=='low'&&
  e.include!==false&&!e.hold&&(!e.cue||e.cue===p.cue)
 const sample={clip,event:p.from,slot:p.slot,cue:p.cue,origin:start.ms,cast:end.ms}
 if(ok(last)&&rows[gate.pairedEvent-1]?.effectEvent===p.to)
  sample.accepted={event:gate.pairedEvent,...marker(last,start)}
 if(ok(first)&&gate.unconfirmed===1&&!gate.ambiguous){
  const row=rows[gate.first.event-1]
  if(row?.unconfirmed&&!row.retry&&!row.effectEvent){
   sample.open={event:gate.first.event,...marker(first,start)}
   if(!row.afterTimer&&!row.outsideWindow)row.canMarkMiss=true
   if(first.confirmedMiss&&row.canMarkMiss)sample.open.manual=true
  }
 }
 if(!sample.accepted&&!sample.open)return
 const a=Math.min(p.from,gate.first?.event??p.from,gate.pairedEvent??p.from)
 // Do not compare across a revisit, intervening action, ambiguous repeated
 // press or unobserved interval. An omitted input is still a possible cause.
 const crossed=events.slice(0,a-1).some(e=>e.kind==='gap'&&e.untilMs>events[a-1].ms)||
  events.slice(a-1,p.to-1).some(e=>e!==start&&e!==last&&e!==first&&
   !(e.kind==='damage'||e.kind==='hit'&&e.slot===p.slot))
 const wide=x=>x&&x.high-x.low>6
 const conflict=sample.accepted&&last.confirmedMiss
 let context=gate.burstMs!=null?'爆发后':'前招未确认'
 for(let j=a-2;j>=0&&start.ms-events[j].ms<=2500;j--){
  const e=events[j]
  if(e.kind==='damage'||e.kind==='ready'||e.include===false)continue
  if(e.kind==='hit'&&e.cue&&e.slot===p.slot&&e.confidence!=='low')context='命中 '+e.cue
  else if(e.key!=='burst'||e.kind!=='cast')context='前招未确认'
  break
 }
 if(sample.open&&crossed)sample.open.intervening=true
 const why=conflict?'已标记未出手的回显同时关联到出手':
  crossed?'中间还有其他操作、切人或遮挡':
  first&&last&&first.source!==last.source?'两次输入的证据来源不同':
  wide(sample.accepted)||wide(sample.open)?'采样范围过宽':''
 sample.context=context
 if(why)sample.block=why
 const source=last?.source||first?.source
 return {sample,key:[p.slot,p.cue,start.source,end.source,source,context,context==='前招未确认'?[clip,p.from].join(':'):''].join('/')}
}
function describe(group){
 const {accepted:yes,missed:no,unconfirmed:unknown}=group
 let value='以图标亮起为 0 帧。'+(yes?'可配对 '+yes+' 次，最早 '+text(group.earliest.offset)+'F。':'没有可单独配对的回显。')+
  (no?'手动确认未出手 '+no+' 次，最晚 '+text(group.latestMiss.offset)+'F。':'')+
  (unknown?'另有 '+unknown+' 次未配对，暂不计为失败。':'')
 if(group.excluded){
  const e=group.samples.find(s=>s.block)
  value+='另有 '+group.excluded+' 组未合并。'+e.block+'。'+
   (e.open?(e.open.manual?'已确认未出手':'未配对')+' '+text(e.open.offset)+'F。':'')+
   (e.accepted?'与出手相邻的回显 '+text(e.accepted.offset)+'F。':'')
 }
 if(group.state==='ordered'){
  const w=group.between
  value+=w?'两侧采样范围之间还可测试 '+text(w.from)+' 至 '+text(w.to)+'F，先试 '+text(w.probe)+'F。':'两侧相邻，需在另一场战斗重复核对。'
 }else if(group.state==='overlap')value+='两侧采样误差重叠，不能排列先后。'
 else if(group.state==='conflict')value+='较早的回显也有出手，较晚的仍有失败。应拆开检查操作、资源和延迟。'
 else if(!group.missed&&group.accepted)value+='缺少已确认的失败样本。'
 return value+'这些记录不能确定最早取消帧。'
}
function collect(primary,secondary,main,check){
 const buckets=new Map()
 function add(records,{events,rows},clip){
  for(const rec of records){
   const p=rec.data
   if(p.axis!=='readyToCast'||!p.gate)continue
   const found=findAttempt(p,events,rows,clip)
   if(!found)continue
   const {key,sample}=found
   if(!buckets.has(key)){
    if(clip!=='primary')continue
    buckets.set(key,{slot:p.slot,cue:p.cue,label:p.label,context:sample.context,samples:[],primary:[]})
   }
   const group=buckets.get(key)
   group.samples.push(sample)
   if(clip==='primary')group.primary.push(p)
  }
 }
 add(primary,main,'primary')
 if(check)add(secondary,check,'validation')
 const out=[]
 for(const bucket of buckets.values()){
  const {primary:points,...g}=bucket
  const usable=g.samples.filter(s=>!s.block)
  const yes=usable.filter(s=>s.accepted).map(s=>({...s.accepted,clip:s.clip})).sort((a,b)=>a.offset-b.offset)
  const no=usable.filter(s=>s.open?.manual).map(s=>({...s.open,clip:s.clip})).sort((a,b)=>b.offset-a.offset)
  g.accepted=yes.length;g.missed=no.length;g.excluded=g.samples.length-usable.length
  g.unconfirmed=usable.filter(s=>s.open&&!s.open.manual).length
  g.earliest=yes[0]||null;g.latestMiss=no[0]||null
  g.clips=new Set(usable.map(s=>s.clip)).size
  g.state='incomplete'
  if(no.length&&yes.length){
   const from=Math.max(...no.map(x=>x.high))+1,to=Math.min(...yes.map(x=>x.low))-1
   if(no[0].low>yes[0].high)g.state='conflict'
   else if(from-1>=to+1)g.state='overlap'
   else{
    g.state='ordered'
    if(from<=to)g.between={from,to,probe:Math.floor((from+to)/2)}
   }
  }
  g.text=describe(g)
  for(const point of points)point.attemptGroup=out.length
  out.push(g)
 }
 return out
}
// A robust flag helps choose what to look at. Never throw out an
// inconvenient measurement and silently re-validate the remaining ones.
function flag(group,points){
 if(points.length<3)return
 const bad=points.map(x=>x.data).filter(p=>Math.abs(p.observed-group.candidate)>Math.max(3,3*group.mad)&&
  (p.low>group.candidate||p.high<group.candidate))
 if(!bad.length)return
 for(const p of bad)p.outlier=true
 group.outliers=bad.map(p=>p.from)
 group.nextCheck='有 '+bad.length+' 个区间明显偏离主片中位数。请从 '+(bad[0].fromMs/1000).toFixed(3)+' 秒开始检查，全部测量仍参加复验。'
}
module.exports={collect,marker,flag}
