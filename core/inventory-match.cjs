'use strict'
// A cohort contains one weapon at the same ascension/level/refinement, or
// artifacts with the same slot, active stats and level. Scanner IDs are row
// numbers. They are never evidence of ownership or persistent identity.
const sorted=pairs=>(pairs||[]).slice().sort(([a],[b])=>a.localeCompare(b))
const samePairs=(a,b)=>JSON.stringify(sorted(a))===JSON.stringify(sorted(b))
function conflict(a,b){
  if(a.kind!=='artifacts')return false
  if(a.unactivated?.length&&b.unactivated?.length&&!samePairs(a.unactivated,b.unactivated))return true
  if(a.totalRolls!=null&&b.totalRolls!=null&&a.totalRolls!==b.totalRolls)return true
  if(a.elixirCrafted!=null&&b.elixirCrafted!=null&&a.elixirCrafted!==b.elixirCrafted)return true
  const base=new Map(a.initialValues??[])
  return b.initialValues?.some(([k,v])=>base.has(k)&&base.get(k)!==v)??false
}
function describe(x,row){
  const source=JSON.stringify([x.source,x.sourceTag])
  const detail=JSON.stringify([sorted(x.unactivated),sorted(x.initialValues),x.totalRolls,x.elixirCrafted])
  const flags=JSON.stringify([x.lock,x.astralMark,x.omit,x.mark])
  const owner=x.location??null
  const observation=JSON.stringify([source,detail,owner,flags])
  const local=JSON.stringify([!!x.pinned,x.reserve??'',!!x.missing])
  return {x,row,source,detail,owner,flags,observation,local}
}
function groups(rows,keys){
  const table=new Map()
  for(const r of rows){
    const key=JSON.stringify(keys.map(k=>r[k]))
    if(!table.has(key))table.set(key,[])
    table.get(key).push(r)
  }
  return table
}
function uniform(rows,key){
  return rows.every(r=>r[key]===rows[0][key])
}
// A scanner may omit all the optional roll fields on the second pass.
// When every incoming detail is identical and compatible with every old
// piece, preserve the whole owner/flag multiset without pairwise matching.
function unchangedOmissions(rows,old,assign){
  if(rows.length!==old.length||!uniform(rows,'detail'))return false
  const evidence=rows[0].x
  if(old.some(b=>b.x.missing||conflict(b.x,evidence)||!subset(evidence,b.x)))return false
  const kept=groups(old,['owner','flags']),incoming=groups(rows,['owner','flags'])
  for(const [key,part] of incoming)if(kept.get(key)?.length!==part.length)return false
  for(const [key,part] of incoming)part.forEach((a,i)=>assign(a,kept.get(key)[i]))
  return true
}
// Missing evidence is not another roll value. Several changed owners may
// otherwise form a plausible but wrong chain of owner-based matches.
function partialScans(inputs,prior,assign){
  if(inputs[0].x.kind!=='artifacts')return
  const stock=groups(prior,['source'])
  for(const [key,rows] of groups(inputs,['source'])){
    const old=stock.get(key)
    if(!old||Math.max(old.length,rows.length)<2)continue
    if(uniform(old,'detail')&&rows.every(r=>r.detail===old[0].detail))continue
    const balance=new Map()
    for(const b of old)balance.set(b.detail,(balance.get(b.detail)||0)+1)
    for(const a of rows)balance.set(a.detail,(balance.get(a.detail)||0)-1)
    if([...balance.values()].every(v=>v===0)||unchangedOmissions(rows,old,assign))continue
    // The ordinary exact case above is linear even on a full bag of
    // duplicates. Do not build an unbounded matrix for a damaged scan.
    if(Math.max(rows.length,old.length)>64){
      for(const a of rows)a.unclear=true
      continue
    }
    const choices=new Map(rows.map(a=>[a,old.filter(b=>!conflict(b.x,a.x))]))
    if(!rows.some(a=>choices.get(a).some(b=>b.detail!==a.detail)))continue
    // A singleton on each side is safe even for a partial import.
    const taken=new Set()
    const pending=new Set(rows)
    while(pending.size){
      const candidates=new Map(),claims=new Map()
      for(const a of pending){
        const possible=choices.get(a).filter(b=>!taken.has(b))
        candidates.set(a,possible)
        for(const b of possible)claims.set(b,(claims.get(b)||0)+1)
      }
      const singles=new Map()
      for(const [a,possible] of candidates)if(possible.length===1){
        const b=possible[0]
        singles.set(b,singles.has(b)?null:a)
      }
      let changed=false
      for(const [b,a] of singles){
        if(!a||(claims.get(b)>1&&rows.length!==old.length))continue
        assign(a,b);pending.delete(a);taken.add(b);changed=true
      }
      if(!changed)break
    }
    // It is safe to leave unchanged observations in place. Do not use
    // owner/lock as a tie-breaker to *move* incomplete observations.
    const keep=new Map(),left=new Set(old.filter(b=>!taken.has(b)))
    if(pending.size===left.size)for(const a of pending){
      const b=choices.get(a).find(b=>left.has(b)&&!b.x.missing&&a.owner===b.owner&&a.flags===b.flags&&subset(a.x,b.x))
      if(!b)break
      keep.set(a,b);left.delete(b)
    }
    if(keep.size===pending.size)for(const [a,b] of keep)assign(a,b)
    else for(const a of pending)a.unclear=true
  }
}
function subset(next,old){
  if(next.unactivated?.length&&!old.unactivated?.length)return false
  if(next.totalRolls!=null&&old.totalRolls==null||next.elixirCrafted!=null&&old.elixirCrafted==null)return false
  const prior=new Map(old.initialValues||[])
  return !next.initialValues?.some(([k])=>!prior.has(k))
}
function pairGear(incoming,stock,used,review,possibleUpgrade,expandToken){
  const inputs=incoming.filter(r=>!r.target&&!r.status&&r.decision!=='new').map(r=>describe(r.item,r))
  const prior=stock.filter(x=>!used.has(x.id)).map(x=>describe(x))
  if(!prior.length||!inputs.length)return
  function assign(a,b){
    a.row.target=b.x.id
    used.add(b.x.id)
  }
  partialScans(inputs,prior,assign)
  const active=inputs.filter(v=>!v.unclear)
  function pass(keys,strict=true){
    const old=groups(prior.filter(v=>!used.has(v.x.id)),keys)
    if(!old.size)return
    for(const [key,rows] of groups(active.filter(v=>!v.row.target),keys)){
      let found=old.get(key)
      if(!found)continue
      const live=found.filter(r=>!r.x.missing)
      if(live.length>=rows.length)found=live
      // A partial scan that drops details can still update an unambiguous
      // single record. It must not relink two conflicting known values.
      if(!uniform(found,'observation')||!uniform(rows,'observation'))continue
      if(found.length>rows.length&&!uniform(found,'local'))continue
      if(!strict&&conflict(found[0].x,rows[0].x))continue
      for(let i=0;i<Math.min(found.length,rows.length);i++)assign(rows[i],found[i])
    }
  }
  // Complete all exact matches before allowing even one fallback. In particular,
  // swapping two owners should move their distinct latent rolls with them.
  pass(['observation'])
  pass(['source','detail','owner'])
  pass(['source','detail','flags'])
  pass(['source','detail'])
  // In a complete pair a higher-level row may still be at one of the old
  // positions. Keep that item for explicit upgrade review. Never apply this
  // tie-breaker to items with differing local reservations or restrictions.
  const remaining=prior.filter(v=>!used.has(v.x.id))
  const unmatched=active.filter(v=>!v.row.target)
  if(unmatched.length&&remaining.length>unmatched.length&&uniform(unmatched,'observation')&&uniform(remaining,'local')&&
     uniform(remaining,'flags')&&remaining.every(v=>v.source===unmatched[0].source&&v.detail===unmatched[0].detail)){
    const stay=remaining.filter(v=>!possibleUpgrade(v.x))
    if(stay.length===unmatched.length&&uniform(stay,'observation'))unmatched.forEach((row,i)=>assign(row,stay[i]))
  }
  pass(['source','owner','flags'],false)
  pass(['source','owner'],false)
  pass(['source','flags'],false)
  pass(['source'],false)
  const left=prior.filter(v=>!used.has(v.x.id))
  if(!left.length)return
  const candidates=groups(left,['source'])
  for(const info of inputs){
    if(info.row.target)continue
    const preferred=candidates.get(JSON.stringify([info.source]))
    const group=preferred||left
    const limit=info.row.token===expandToken?group.length:32
    const old=group.slice(0,limit)
    const reason=!preferred?'不同来源的词条相同，请确认是否为同一件':
      info.unclear?'多件相似圣遗物缺少可区分的词条，请核对旧件以保留预留和禁借记录':
      old.length===group.length&&old.every(r=>conflict(r.x,info.x))?'已激活属性相同，未激活词条或初始记录不符，请核对旧件':
      info.x.kind==='weapons'?'有多把相似武器，无法确定归属。请核对装备者、锁定、预留和禁借':
      '有多件相似圣遗物，无法确定归属。请核对未激活词条、锁定、预留和禁借'
    review(info.row,reason,old.map(v=>v.x.id),old.length<group.length)
  }
}
module.exports={pairGear,sorted,samePairs}
