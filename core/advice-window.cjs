'use strict'
// One replay only establishes its own frame. Never bridge gaps, a changed
// attack, a lost hit or an empirical warning just because later presses work.
const requested=goal=>/逐帧|连续(?:试按|扫|细扫|容错|窗口)|容错区间|安全窗口|输入窗口|最早(?:接招|取消|出手)|最晚接招/.test(goal)
function configure(o,s){
 if(o.focus!=='timing'||!requested(o.goal))return
 if(s.shiftMode==null){
  const one=/单键|只动这[一下]/.test(o.goal),tail=/整段|后续一起/.test(o.goal)
  if(one!==tail)o.shiftMode=one?'single':'tail'
 }
 if(s.offsets==null){
  const both=/(?:前后|正负|±)\s*(\d+)\s*帧/.exec(o.goal)
  const minus=/提前\s*(\d+)\s*帧/.exec(o.goal),plus=/(?:延后|推迟)\s*(\d+)\s*帧/.exec(o.goal)
  const size=Number(both?.[1]??Math.ceil(o.budget/(o.shiftMode==='both'?4:2)))
  const lo=Number(minus?.[1]??(plus&&!both?0:size)),hi=Number(plus?.[1]??(minus&&!both?0:size))
  if(Math.max(lo,hi)>60||lo+hi<1)throw Error('逐帧检查的每侧最多 60 帧，至少试一次偏移')
  o.offsets=[]
  for(let i=1;i<=Math.max(lo,hi);i++){
   if(i<=lo)o.offsets.push(-i)
   if(i<=hi)o.offsets.push(i)
  }
 }
 // An explicit range is itself a request to measure every frame for
 // the selected press. Preserve a user's smaller, explicit budget.
 if(s.budget==null&&Array.isArray(o.offsets))o.budget=Math.min(96,Math.max(o.budget,o.offsets.length*(o.shiftMode==='both'?2:1)))
 o.continuous=true
}
function report(list,i,r){
 const describe=j=>{
  const a=list[j],v=r.rows[j]
  if(!a||!v)return null
  const frames=v.contacts?.frames||[]
  return {step:a.index+1,slot:a.actor+1,cycle:a.cycle,repeat:a.repeat,
   kind:a.kind,stage:a.stage||null,lance:a.lance||null,action:a.label,
   press:v.at,start:v.start??null,state:v.state,hits:v.hits,expectedHits:v.expectedHits,
   firstHit:frames.length?v.start+frames[0]:null,lastHit:frames.length?v.start+frames.at(-1):null}
 }
 const previous=describe(i-1),current=describe(i),next=describe(i+1)
 return {previous,current,next,afterLastHit:previous.lastHit==null?null:current.press-previous.lastHit}
}
function windowFor(items,warning=false){
 const head=items[0],at=new Map(items.map(r=>[r.shift,r]))
 at.set(0,{status:warning?'风险':'通过'})
 const passes=k=>at.get(k)?.status==='通过'
 const spans=[]
 for(const k of [...at.keys()].sort((a,b)=>a-b)){
  if(!passes(k))continue
  if(spans.at(-1)?.max===k-1)spans.at(-1).max=k
  else spans.push({min:k,max:k})
 }
 const safe=spans.find(s=>s.min<=0&&s.max>=0)
 const edge=shift=>{
  const r=at.get(shift)
  return {shift,status:r?.status||'未测',...(r?.first?{first:r.first}:{})}
 }
 const misses=items.filter(r=>r.status!=='通过'&&r.shift>spans[0]?.min&&r.shift<spans.at(-1)?.max)
 const point=s=>({shift:s,frame:head.frame+s,gap:head.gap+s})
 return {step:head.step,slot:head.slot,cycle:head.cycle,repeat:head.repeat,ordinal:head.ordinal,mode:head.mode,
  checked:items.length,spans,holes:misses.map(r=>r.shift).sort((a,b)=>a-b),
  contiguous:safe?{earliest:point(safe.min),latest:point(safe.max),
   left:edge(safe.min-1),right:edge(safe.max+1)}:null}
}
const signed=x=>(x>0?'+':'')+x
function line(w){
 const name=w.mode==='tail'?'整段':'单键',c=w.contiguous
 if(!c)return name+'原时序有提示，暂不推断连续区间'
 const bound=e=>e.status==='未测'?'未测':signed(e.shift)+'F '+e.status
 const label=c.earliest.frame===c.latest.frame?'仅原帧 F'+c.earliest.frame:
  signed(c.earliest.shift)+' 至 '+signed(c.latest.shift)+'F，按下 F'+c.earliest.frame+'–'+c.latest.frame
 return name+' '+label+
  '，两侧 '+bound(c.left)+' / '+bound(c.right)+(w.holes.length?'，中间断点 '+w.holes.map(signed).join('、')+'F':'')
}
function summarize(info,summary,items,baseRun,list,options){
 const groups=new Map()
 for(const r of items){
  const key=r.ordinal+'/'+r.mode
  if(!groups.has(key))groups.set(key,[])
  groups.get(key).push(r)
 }
 info.windows=[]
 for(const g of groups.values()){
  const w=windowFor(g,baseRun.risks>0),i=list.findIndex(r=>r.ordinal===w.ordinal)
  w.base=report(list,i,baseRun)
  info.windows.push(w)
 }
 const first=items[0],primary=info.windows.filter(w=>w.ordinal===first.ordinal)
 const expected=options.offsets.length*(options.shiftMode==='both'?2:1)
 info.requestedPerInput=expected
 if(primary.reduce((s,w)=>s+w.checked,0)<expected)
  summary.notes.push('本次预算未覆盖请求的全部偏移，未测帧保留未知。')
 const parts=primary.map(line).join('。')
 const title='第 '+first.step+' 步 '+first.action
 summary.advice=title+'。'+parts+'。'+summary.advice.replace(title+'，','')
 const t=primary[0].base
 summary.notes.push('原时序前招 F'+t.previous.press+' 按下，'+(t.previous.lastHit==null?'未观察到归属于前招的命中':
  '最后一次归属命中 F'+t.previous.lastHit+'，本键相隔 '+signed(t.afterLastHit)+'F')+
  '。后台伤害可能晚于接招。区间只涵盖与原时序连续、无提示、动作和命中次数相符的模拟帧。')
}
module.exports={requested,configure,report,windowFor,summarize,line}
