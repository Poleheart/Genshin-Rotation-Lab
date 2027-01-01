'use strict'
// Candidate lists have already passed ownership, type, reservation and
// borrowing checks. Match physical ids, not equality of their rolled stats.
function allocate(dims,parts){
 const used=new Map(),ids=Array(dims.length).fill(null)
 function assign(i,seen){
  if(seen.has(i))return false
  seen.add(i)
  function take(id){ids[i]=id;used.set(id,i);return true}
  // Keep the original preferred allocation whenever a free id is available.
  for(const {id} of dims[i].choices)if(!used.has(id))return take(id)
  for(const {id} of dims[i].choices)if(assign(used.get(id),seen))return take(id)
  return false
 }
 const failed=new Map()
 for(let i=0;i<dims.length;i++){
  if(assign(i,new Set()))continue
  const d=dims[i],kind=d.slot===5?d.choices[0]?.type:d.slot
  if(!failed.has(kind))failed.set(kind,[])
  failed.get(kind).push(i)
 }
 // Alternating reachability from unmatched roles gives a verifiable
 // shortage: the union of their eligible lists is smaller than the demand.
 const shortages=[]
 for(const unmatched of failed.values()){
  const roles=new Set(unmatched),items=new Set()
  for(const i of roles)for(const {id} of dims[i].choices){
   items.add(id)
   if(used.has(id))roles.add(used.get(id))
  }
  const slot=dims[unmatched[0]].slot
  const members=[...roles].sort((a,b)=>a-b).map(i=>dims[i].role)
  const names=members.map(r=>r.title).join('、'),label=slot===5?'武器':parts[slot]
  const gap=roles.size-items.size
  shortages.push({slot,roles:members.map(r=>r.ref),available:items.size,required:roles.size,gap,
   text:names+' 合计需要 '+roles.size+' 件'+label+'，符合当前条件的实物只有 '+items.size+' 件，至少还缺 '+gap+' 件。'})
 }
 return shortages.length?{shortages}:{ids,shortages}
}

// A proposal only. Fixed pieces, weapons, passives, set bonuses and energy
// income must still be checked by the actual simulator on this allocation.
function directed(dims){
 if(!dims.some(d=>d.slot<5&&(d.role.set||d.role.lower.er||d.role.lower.crit)))return
 return dims.map(d=>{
  const {slot,role,choices}=d
  if(slot===5||choices.length<2)return d
  const {set,lower}=role
  const score=x=>{
   const value=k=>(x.main===k?x.value:0)+x.subs.reduce((sum,[key,v])=>key===k?sum+v:sum,0)
   return (set&&x.key===set?10000:0)+(lower.er?value('er'):0)+(lower.crit?value('cr'):0)
  }
  const ranked=choices.map(x=>({x,n:score(x)})).sort((a,b)=>b.n-a.n)
  return {...d,choices:ranked.map(y=>y.x)}
 })
}

// Count distinct role/slot/physical-id edges that actually went through
// combat. A set rejection, duplicate id or upgrade does not extend coverage.
function coverage(ctx){
 const dims=ctx.dimensions
 const seen=dims.map(()=>new Set())
 const eligible=new Map()
 for(const d of dims)for(const x of d.choices)eligible.set(x.id,1+(eligible.get(x.id)||0))
 const tested=new Set()
 const bounds=ctx.roles.filter(r=>r.lower.er||r.lower.energy).map(r=>
  ({role:r.ref,team:r.team,who:r.who,needEr:r.lower.er,needEnergy:r.lower.energy}))
 let kits=0
 function record(ids,measurement){
  kits++
  for(const [i,id] of ids.entries()){
   const index=ctx.allParts?dims.findIndex(d=>d.slot===ctx.inventory.get(id).slot):i
   seen[index].add(id);tested.add(id)
  }
  for(const b of bounds){
   const a=measurement.teams[b.team].actors[b.who]
   if(b.needEr&&(b.er==null||b.er<a.er))b.er=a.er
   if(b.needEnergy&&(b.energy==null||b.energy<a.energy)){b.energy=a.energy;b.energyFrame=a.energyFrame}
  }
 }
 function finish(stats){
  const slots=dims.map(({role:r,slot,choices},i)=>({role:r.ref,slot,eligible:choices.length,tried:seen[i].size,
   shared:choices.filter(x=>eligible.get(x.id)>1).length}))
  for(const b of bounds){
   if(b.er!=null)b.erGap=gap(b.er,b.needEr)
   if(b.energy!=null)b.energyGap=gap(b.energy,b.needEnergy)
  }
  const teams=ctx.plans.length
  const cycles=new Set(ctx.roles.filter(r=>r.lower.cycle).map(r=>r.team)).size
  const cases=1+stats.assessed
  stats.coverage={eligible:eligible.size,tried:tested.size,kits,slots,bounds}
  stats.cost={teams,samples:ctx.samples,baseline:teams*ctx.samples,variants:stats.assessed*teams*ctx.samples,
   cycleReplays:cases*cycles,total:cases*(teams*ctx.samples+cycles)}
 }
 return {record,finish}
}
function gap(value,need){return +Math.max(0,need-value).toFixed(6)}
module.exports={allocate,directed,coverage,gap}
