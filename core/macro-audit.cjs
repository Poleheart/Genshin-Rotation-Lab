'use strict'
// File replay checks only the two formats emitted by this application.
// No file is opened, no input is sent and no external XML is accepted.
const assert=(ok,what)=>{if(!ok)throw Error('导出核对未通过，'+what+'。请重新生成预览')}
const rounded=x=>+x.toFixed(6)
function summary(tape,rows,out,pre,speed,keepHolds){
 const omitted=rows.filter(r=>r.skip).map(r=>({index:r.index,frame:r.frame,cycle:r.cycle,reason:r.skip}))
 let maxRounding=0,peakDelta=0,peakAt=null,clipped=0,removedMs=0,addedFrames=0,preserved=0
 for(const s of out.strokes){
  // Compare absolute starts with the real time corresponding to the
  // original frames. Never sum individually rounded intervals.
  const base=(s.frame-out.origin)*100000/(60*speed)
  const ideal=pre+base+s.drift*1000/60
  const delta=s.down-pre-Math.round(base)
  maxRounding=Math.max(maxRounding,Math.abs(s.down-ideal))
  if(Math.abs(delta)>Math.abs(peakDelta)){peakAt=s.ordinal;peakDelta=delta}
  if(s.holdPad){preserved++;addedFrames+=s.holdPad}
  const cut=s.requested-(s.up-s.down)
  if(cut>0){clipped++;removedMs+=cut;s.clippedMs=cut}
 }
 const last=out.strokes.at(-1)
 const endMs=pre+Math.round((tape.end-out.origin)*1000/60)
 const endDelta=last?last.down-pre-Math.round((last.frame-out.origin)*100000/(60*speed)):0
 return {pre,speed,keepHolds,events:out.events.length,omitted,clipped,removedMs,preserved,addedFrames,
  totalMs:out.total,lastPressMs:last?.down??0,tailMs:out.tail,
  lastDeltaMs:endDelta,peakDeltaMs:peakDelta,peakAt,roundingMs:out.errors.length?null:rounded(maxRounding),
  overrunMs:Math.max(0,out.total-endMs)}
}
function verify(tape,file,format,scan,mouse){
 const expected=tape.events
 let at=0,index=0
 function event(time,button,pressed){
  const e=expected[index++]
  assert(e&&e.at===time&&e.button===button&&e.pressed===pressed,'第 '+index+' 个事件与预览不一致')
 }
 if(format==='synapse4'){
  const keys=new Map([...mouse].map(([key,v])=>[v,key]))
  let header=false
  for(const [,body] of file.matchAll(/<MacroEvent>([^]*?)<\/MacroEvent>/g)){
   const field=k=>body.match(new RegExp('<'+k+'>([^<]*)</'+k+'>'))?.[1]
   const type=field('Type')
   if(type==='actionBar'){assert(!header&&!index&&!at,'起始标记不一致');header=true;continue}
   assert(header,'没有起始标记')
   if(type==='0'){
    const delay=field('Number')
    assert(/^\d+(?:\.\d{1,3})?$/.test(delay),'延时精度无效')
    const [sec,frac='']=delay.split('.')
    at+=Number(sec)*1000+Number(frac.padEnd(3,'0'))
    continue
   }
   const state=field('State')
   assert(state==='0'||state==='1','按键状态无效')
   let key
   if(type==='2')key=keys.get(Number(field('MouseButton')))
   else if(type==='1'){
    const n=Number(field('Makecode'))
    key=n===32?'Space':String.fromCharCode(n)
    assert(scan.get(key)===Number(field('ScanCode')),'物理键码不一致')
   }else assert(false,'出现未映射的事件')
   event(at,key,state==='0')
  }
 }else{
  assert(format==='timing','未知文件类型')
  const lines=file.slice(1).trimEnd().split('\r\n').slice(1)
  assert(file.startsWith('\ufeff')&&lines.length===tape.strokes.length,'时序表行数不一致')
  let prev=0,tail=0
  for(const [i,line] of lines.entries()){
   const a=line.split(','),s=tape.strokes[i]
   const down=Number(a[7]),up=Number(a[8])
   assert(a.length===12&&down===s.down&&up===s.up&&a[6]===s.button&&up-down===Number(a[9])&&
    down-prev===Number(a[10])&&Number(a[5])===s.frame&&Number(a[0])===s.index+1&&
    a[1]===['起手','循环','收尾'][s.zone]&&Number(a[2])===s.cycle&&Number(a[3])===s.repeat&&
    Number(a[4])===s.actor+1&&Number(a[11])===(i===lines.length-1?tape.tail:0),'时序表第 '+(i+1)+' 项与预览不一致')
   prev=down
   at=Math.max(at,up)
   tail+=Number(a[11])
   index+=2
  }
  at+=tail
 }
 assert(index===expected.length&&at===tape.total,'文件内总时长或事件数与预览不一致')
 return {format,events:index,totalMs:at}
}
module.exports={summary,verify}
