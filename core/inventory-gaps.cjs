'use strict'
// Only changes the order in which permitted physical pieces are tried.
// All scores and all constraints still come from the same battle simulator.
const cmp=(a,b)=>a<b?-1:a>b?1:0
function orderVacancies(choices,actor,element,replace=-1){
  const counts=new Map()
  for(const [i,x] of actor.pieces.entries())if(i!==replace&&x.set)counts.set(x.set,(counts.get(x.set)||0)+1)
  const mains=[element+'%','cr','cd','atk%','em','er','hp%','def%','phys%','heal']
  const rank=x=>{const n=mains.indexOf(x.main);return n<0?mains.length:n}
  const keys=new Map(choices.map(x=>[x,JSON.stringify([x.key,x.main,x.value,x.subs.slice().sort((a,b)=>cmp(a[0],b[0]))])]))
  choices.sort((a,b)=>b.level-a.level||b.star-a.star||rank(a)-rank(b)||
    (counts.get(b.key)||0)-(counts.get(a.key)||0)||cmp(keys.get(a),keys.get(b))||cmp(a.id,b.id))
}
function distinct(items,field){
  const seen=new Set()
  return items.filter(x=>!seen.has(x[field])&&seen.add(x[field]))
}
function options(d){
  const choices=d.choices,main=distinct(choices,'main'),set=distinct(choices,'key')
  // Spread the early attempts over both main stats and sets. A long run of
  // identical main stats in the file must not consume the whole budget.
  const result=new Set()
  for(let i=0;i<Math.max(main.length,set.length);i++){
    if(main[i])result.add(main[i])
    if(set[i])result.add(set[i])
    if(choices[i])result.add(choices[i])
  }
  return [...new Set([...result,...choices])]
}
function sets(dims,origin,crown,replace=-1){
  const possible=new Map(),equipped=new Map()
  for(const [i,p] of origin.pieces.entries())if(i!==replace&&p.set)equipped.set(p.set,(equipped.get(p.set)||0)+1)
  for(const [index,d] of dims.entries())for(const x of distinct(d.choices,'key')){
    if(!possible.has(x.key))possible.set(x.key,[])
    possible.get(x.key).push({index,x,loss:d.choices[0].level-x.level})
  }
  const runs=[]
  for(const [key,parts] of possible){
    const now=equipped.get(key)||0
    parts.sort((a,b)=>a.loss-b.loss||a.index-b.index)
    for(const size of crown(key)?[1]:[2,4]){
      if(size<=now||size-now>parts.length)continue
      const picks=parts.slice(0,size-now)
      runs.push({key,picks,loss:picks.reduce((n,p)=>n+p.loss,0),now,size})
    }
  }
  return runs.sort((a,b)=>a.loss-b.loss||b.now-a.now||b.size-a.size||cmp(a.key,b.key))
}
function tryVacancies(ctx,consider,leader,done,crown){
  const dims=ctx.dimensions,r=ctx.roles[0],actor=ctx.plans[r.team].team[r.who]
  const variants=dims.map(options)
  const first=variants.map(items=>items[0].id)
  const starters=sets(dims,actor,crown,ctx.opts?.swapOriginal?dims[0].slot:-1)
  consider(first)
  // Mix set completions, multi-slot starts and one-slot refinements of the
  // best eligible candidate. Identical tuples cost nothing in consider().
  const rounds=Math.min(ctx.budget,Math.max(starters.length,...variants.map(x=>x.length)))
  for(let n=0;n<rounds&&!done();n++){
    if(n<starters.length){
      const proposal=leader()??first.slice()
      for(const {index,x} of starters[n].picks)proposal[index]=x.id
      consider(proposal)
    }
    if(done())break
    consider(variants.map(items=>items[(n+1)%items.length].id))
    for(let j=0;j<dims.length&&!done();j++){
      const i=(j+n)%dims.length
      if(variants[i].length<2)continue
      const current=leader()??first.slice()
      current[i]=variants[i][(n+1)%variants[i].length].id
      consider(current)
    }
  }
}
function vacancyCoverage(dims){
  const attempts=dims.map(()=>new Set())
  return {
    mark(ids){ids.forEach((id,i)=>attempts[i].add(id))},
    summary(){return dims.map(({slot,choices},i)=>{
      const tested=choices.filter(x=>attempts[i].has(x.id))
      return {slot,available:choices.length,tried:tested.length,mainTotal:distinct(choices,'main').length,mainTried:distinct(tested,'main').length}
    })}
  }
}
// Compare the union of five per-slot pools, never their Cartesian product.
// Budget is shared across slots. The original build is always measured once.
function singleChanges(dims){
  const queues=dims.map(d=>({slot:d.slot,items:options(d),passed:0,tried:0,top:null,locked:d.locked}))
  const bySlot=new Map(queues.map(q=>[q.slot,q]))
  const total=queues.reduce((s,q)=>s+q.items.length,0)
  return {
    total,
    walk(consider,done){
      const max=Math.max(...queues.map(q=>q.items.length))
      for(let i=0;i<max&&!done();i++)for(const q of queues){
        if(done())break
        const item=q.items[i]
        if(item)consider([item.id])
      }
    },
    record(row){
      const q=bySlot.get(row.swaps[0].slot)
      q.tried++
      if(row.group!=='now')return
      q.passed++
      if(!q.top||q.top.delta<row.delta)q.top=row
    },
    finish(stats,groups){
      stats.combinations=String(total)
      stats.parts=queues.map(q=>{
        const {slot,tried,passed,top,locked,items}=q
        const comparison=locked?'locked':!items.length?'empty':!tried?'untried':!top?'noEligible':top.delta>0?'improved':'keep'
        return {slot,locked,available:items.length,tried,passed,comparison,best:top?.number??null,delta:top?.delta??null}
      })
      // Keep every slot's leader selectable even if a single slot takes the
      // first eight places. The first row stays the overall recommendation.
      for(const {top} of queues)if(top&&!groups.now.includes(top))groups.now.push(top)
      groups.now.sort((a,b)=>b.delta-a.delta||a.number-b.number)
      for(const p of stats.parts)p.bestIndex=p.best==null?null:groups.now.findIndex(r=>r.number===p.best)
    }
  }
}
module.exports={orderVacancies,tryVacancies,vacancyCoverage,singleChanges}
