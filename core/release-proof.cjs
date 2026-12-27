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
function proof(p,document,conf,report,sample){
 const contacts=new Map()
 for(const hit of report.hits){
  if(!contacts.has(hit[0]))contacts.set(hit[0],[])
  contacts.get(hit[0]).push(hit.slice(1,8))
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
   return party
  })
  return digest([copy,contacts.get(i)||[]])
 })
 return {version:1,seed:p.fixedSeed,sample:1,sampleSeed:String(sample.seed),runtime:digest([conf,document]),
  rules:p.rules?.package?.hash||'',elements:p.elementRules?.package?.hash||'',
  iterations:report.iterations,dps:report.dps,damage:report.total,hits:report.hits.length,frames,effects}
}
module.exports={proof}
