'use strict'
// A lit icon, an input overlay and a visible start are three different
// observations. Join only adjacent markers of a named stage. The join is
// descriptive: no key, simulated rejection or earliest cancel is synthesized.
const frames=ms=>Math.round(ms*60/1000)
const seconds=ms=>(ms/1000).toFixed(3)
function attach(events,rows,points){
 const spans=points.map(x=>x.data)
 const byEnd=(axis)=>new Map(spans.filter(p=>p.axis===axis).map(p=>[p.to,p]))
 const fromBurst=byEnd('burstToReady'),confirmed=byEnd('inputToCast')
 for(const segment of points){
  const p=segment.data
  if(p.axis!=='readyToCast'||!/^verdict[123]$/.test(p.cue))continue
  const ready=events[p.from-1],cast=events[p.to-1]
  if(cast.cue!==p.cue||ready.cue&&ready.cue!==p.cue)continue
  const gate={readyMs:ready.ms,castMs:cast.ms,wait:p.observed}
  const onset=p.cue==='verdict1'&&fromBurst.get(p.from)
  if(onset&&onset.slot===p.slot){
   gate.burstMs=onset.fromMs
   gate.burstToReady=onset.observed
   onset.cue=p.cue
   onset.label=p.label
   // Do not merge an unlabelled burst (or a different first skill)
   // with an observed first verdict in the independent clip.
   points.find(x=>x.data===onset).signature+='/first-verdict'
  }
  const paired=confirmed.get(p.to)
  if(paired){
   gate.pairedEvent=paired.from
   gate.pairedMs=paired.fromMs
   gate.pressToCast=paired.observed
  }
  // Retain an earlier attempt only while its 600 ms association window
  // is observable, with no camera cut, different skill or ambiguous press.
  let count=0,other=0
  for(let j=p.to-2;j>=0;j--){
   const e=events[j],r=rows[j]
   if(e.ms<ready.ms-1000)break
   if(e.include===false)continue
   if(e.key==='swap'||e.kind==='gap'||e.key==='burst'&&e.kind!=='hit')break
   if(e.slot!==p.slot||e.key!=='skill')continue
   if(e.kind==='ready'&&j===p.from-1)continue
   if(e.kind!=='input'||e.confidence==='low'||e.cue&&e.cue!==p.cue)break
   if(j+1===gate.pairedEvent)continue
   if(!r.unconfirmed||cast.ms-e.ms<=600){other++;continue}
   const diff=e.ms-ready.ms
   const relation=diff<-(ready.windowMs??17)?'before':diff>(e.windowMs??17)?'after':'overlap'
   count++
   gate.first={event:j+1,ms:e.ms,offsetMs:diff,offset:Math.sign(diff)*frames(Math.abs(diff)),relation}
  }
  if(count)gate.unconfirmed=count
  if(other&&!paired)gate.ambiguous=true
  gate.text=explain(gate)
  p.gate=gate
  // Both endpoints remain independently navigable in the desktop viewer.
  if(onset)onset.gate=gate
 }
}
function explain(gate){
 if(!gate)return ''
 const {first,pairedMs,pressToCast,unconfirmed}=gate
 const wait=seconds(gate.readyMs)+' 秒图标亮起，'+seconds(gate.castMs)+' 秒可见出手，间隔 '+gate.wait+' 帧。'
 const lead=first?(unconfirmed>1?'有 '+unconfirmed+' 次未配对的 E 回显，最早在 ':'')+
  seconds(first.ms)+' 秒的 E 回显'+(first.relation==='overlap'?'与亮起时间的采样范围重叠':
   (first.relation==='before'?'早于':'晚于')+'亮起约 '+Math.abs(first.offset)+' 帧')+'，600 毫秒内未配到出手。':''
 const linked=pairedMs!=null?seconds(pairedMs)+' 秒的 E 回显与出手相隔 '+pressToCast+' 帧。':
  gate.ambiguous?'有相邻的按键记录，不能确认对应哪一次。':'没有可单独配对的按键记录。'
 return wait+lead+linked
}
module.exports={attach,explain}
