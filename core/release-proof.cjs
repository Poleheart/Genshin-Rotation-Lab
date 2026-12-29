'use strict'
const {createHash}=require('node:crypto')

// The debug layout and the order of object keys have no simulation meaning.
// Do preserve array order, including two attacks landing in the same frame.
function digest(value){
 return createHash('sha256').update(JSON.stringify(value,(_,x)=>{
  if(!x||typeof x!=='object'||Array.isArray(x))return x
  return Object.fromEntries(Object.keys(x).sort().map(k=>[k,x[k]]))
 })).digest('hex')
}
// Format 1 predates the optional display of a character's own gauge. Keep
// ordinary runs comparable with old exports. Timed-attachment modifiers and
// the gauges they affect are mechanics and must remain in the frame proof.
const auraColumns=['火','水','雷','冰','草'].map(el=>['自身'+el+'元素附着量 U',el+'元素附着时间缩短%'])
function frameResources(resource){
 if(!resource)return resource
 let projected=resource
 for(const [key,reduction] of auraColumns){
  if(!Object.hasOwn(resource,key)||Object.hasOwn(resource,reduction))continue
  if(projected===resource)projected={...resource}
  delete projected[key]
 }
 return projected!==resource&&!Object.keys(projected).length?null:projected
}
function proof(p,document,conf,report,sample){
 const contacts=new Map()
 for(const hit of report.hits){
  if(!contacts.has(hit[0]))contacts.set(hit[0],[])
  contacts.get(hit[0]).push(hit.slice(1,8))
 }
 const hostile=new Map()
 for(const action of report.enemyActions??[]){
  const {node,name,enemy,frame,...combat}=action
  if(!hostile.has(frame))hostile.set(frame,[])
  hostile.get(frame).push(combat)
 }
 // Modifier list indices are local to the report. Expand them before
 // comparing two builds so a different allocation order cannot move F0.
 const names=report.mods.map(m=>digest(m.slice().sort((a,b)=>{
  const x=JSON.stringify(a),y=JSON.stringify(b)
  return x<y?-1:x>y?1:0
 })))
 const mods=report.mods.map(m=>digest(m.map(row=>row[1]).sort((a,b)=>a-b)))
 const effects=[]
 let last=''
 const frames=report.frames.map((frame,i)=>{
  const titles=digest(frame[7].map(row=>names[row[14]]))
  if(last!==titles){effects.push([i,titles]);last=titles}
  const copy=frame.slice()
  copy[7]=copy[7].map(row=>{
   const party=row.slice()
   party[14]=mods[row[14]]
   if(party.length>15)party[15]=frameResources(row[15])
   return party
  })
  const data=[copy,contacts.get(i)||[]]
  if(hostile.has(i))data.push(hostile.get(i))
  return digest(data)
 })
 return {version:1,seed:p.fixedSeed,sample:1,sampleSeed:String(sample.seed),runtime:digest([conf,document]),
  rules:p.rules?.package?.hash||'',elements:p.elementRules?.package?.hash||'',
  iterations:report.iterations,dps:report.dps,damage:report.total,hits:report.hits.length,frames,effects}
}
module.exports={proof}
