'use strict'
const fs=require('node:fs'),os=require('node:os'),path=require('node:path')
const {isDeepStrictEqual}=require('node:util')
const {api,execute}=require('./bridge.cjs')
const {evaluate}=require('./optimizer.cjs')
const {check,int,ownerKey,hash}=require('./inventory-read.cjs')
const {isGear}=require('./inventory-merge.cjs')
const {upgrade,pay,nextSteps}=require('./inventory-budget.cjs')
const clone=structuredClone
const sum=xs=>xs.reduce((a,b)=>a+b,0)
const unique=xs=>new Set(xs).size===xs.length
const min=xs=>Math.min(...xs)
const roleId=(t,i)=>t+'.'+i
const score=(m,goal)=>goal==='total'?m.total:goal==='wait'?-m.wait:m.dps
const finite=(n,lo,hi,k)=>{check(Number.isFinite(n)&&n>=lo&&n<=hi,k+' 应在 '+lo+' 至 '+hi+' 之间');return n}
function piece(item){
  check(item.kind==='artifacts'&&item.usable&&!item.omit&&!item.missing,'圣遗物不能参与计算')
  // 未激活词条、导入来源、档案关联与占用均不写入排轴。
  return {set:item.key,main:item.main,value:item.value,
    subs:Array.from({length:4},(_,i)=>item.subs[i]?.slice()??['',0])}
}
function prepare(state,input,opts){
  check(Array.isArray(input)&&input.length>=1&&input.length<=4,'请选择一至四支队伍')
  check(Array.isArray(state?.items)&&unique(state.items.map(x=>x.id)),'库存实例编号重复')
  const seed=int(opts.seed,1,4294967295,'固定种子'),samples=int(opts.samples,1,100,'样本数')
  const budget=int(opts.budget,1,512,'候选预算')
  const goal=opts.goal||'dps',borrow=opts.borrow||'none'
  check(['dps','total','wait'].includes(goal)&&['none','team','all'].includes(borrow),'目标或借用范围不正确')
  const plans=clone(input)
  for(const p of plans){
    p.fixedSeed=seed;p.iterations=samples;api.validate(p)
    if(opts.stable||goal==='wait')check(!p.ignore,'排轴开启了忽略爆发能量，无法检查循环，请先关闭或取消稳定要求')
  }
  const members=opts.roles
  check(Array.isArray(members)&&members.length>0&&members.length<=16,'至少选择一名试配角色')
  const inventory=new Map(state.items.map(v=>[v.id,v]))
  const participants=new Set(), frozen=new Set(), controlled=new Set()
  const roles=members.map(m=>{
    const team=int(m.team,0,plans.length-1,'队号'), p=plans[team],who=int(m.who,0,p.team.length-1,'角色序号')
    const c=p.team[who],owner=ownerKey(c.id),ref=roleId(team,who)
    check(!participants.has(owner),'共用库存时同一角色或不同元素的旅行者只能选择一次')
    participants.add(owner)
    check(Array.isArray(m.slots)&&unique(m.slots)&&m.slots.length<=6,'部位选择无效')
    const slots=m.slots.map(slot=>int(slot,0,5,'部位'))
    const character=m.character?state.items.find(x=>x.kind==='characters'&&!x.missing&&x.key===c.id):null
    const title='队 '+(team+1)+' · '+api.chars[c.id].name
    if(m.character)check(character,title+' 未录入此形态的角色练度，可取消选用背包练度')
    check(slots.length||character,title+' 没有选中部位或档案练度')
    for(const slot of slots)controlled.add(owner+'|'+slot)
    const lower={er:finite(m.er??0,0,1000,'充能下限'),crit:finite(m.crit??0,0,1000,'暴击率下限'),
      energy:finite(m.energy??0,0,500,'能量下限'),frame:int(m.frame??0,0,p.duration*60,'能量帧'),
      bursts:int(m.bursts??0,0,200,'全时段最少爆发次数'),cycle:int(m.cycle??0,0,p.duration*60,'每轮帧数')}
    if(lower.energy||lower.bursts||lower.cycle)check(!p.ignore,'排轴已忽略爆发能量，请先关闭后再设循环或能量约束')
    if(m.set)check(Object.hasOwn(api.sets,m.set)&&[2,4].includes(m.pieces),'套装阈值应为 2 或 4 件')
    return {team,who,ref,owner,id:c.id,title,slots,character,lower,set:m.set||'',pieces:m.pieces||0,force:m.force||{}}
  })
  for(const [t,p] of plans.entries())for(const [i,c] of p.team.entries()){
    if(!roles.some(r=>r.team===t&&r.who===i))frozen.add(ownerKey(c.id))
  }
  for(const owner of participants)check(!frozen.has(owner),'固定队和试配队出现同一角色，请移除重复的角色')
  const dimensions=[], pool=state.items.filter(x=>isGear(x)&&!x.missing&&!x.omit&&x.usable!==false)
  for(const r of roles)for(const slot of r.slots){
    const teamName=opts.teamNames?.[r.team]||''
    const same=x=>slot===5?x.kind==='weapons'&&x.type===api.chars[r.id].type:x.kind==='artifacts'&&x.slot===slot
    const pinned=pool.find(x=>x.pinned&&x.location===r.owner&&same(x))
    const choices=pool.filter(x=>{
      if(!same(x)||pinned&&x.id!==pinned.id||x.pinned&&x.location!==r.owner)return false
      if(r.force[slot]&&x.id!==r.force[slot])return false
      if(x.reserve&&x.reserve!==teamName)return false
      if(x.location==null&&!opts.allowUnknown)return false
      if(!x.location||x.location===r.owner)return true
      if(frozen.has(x.location)||opts.protect?.includes(x.location))return false
      // 未参与搜索的原装备位置仍由原队员占用。
      if(participants.has(x.location)&&!controlled.has(x.location+'|'+slot))return false
      return borrow==='all'||borrow==='team'&&participants.has(x.location)
    })
    const label=slot===5?'武器':api.parts[slot]
    check(choices.length,r.title+' · '+label+' 没有可用实例。请检查占用、装备者缺省、已忽略项或选定的部位')
    // 有限预算优先保留本人装备，再按等级和星级排序。不会合成不存在的副词条。
    choices.sort((a,b)=>Number(b.location===r.owner)-Number(a.location===r.owner)||b.level-a.level||b.star-a.star||a.id.localeCompare(b.id))
    dimensions.push({role:r,slot,choices})
  }
  dimensions.sort((a,b)=>a.choices.length-b.choices.length)
  return {plans,inventory,roles,dimensions,seed,samples,budget,goal,borrow,state,opts}
}
function applyKit(ctx,ids){
  check(Array.isArray(ids)&&ids.length===ctx.dimensions.length&&unique(ids),'候选未覆盖所选部位或重复使用了同一件装备')
  const plans=clone(ctx.plans), swaps=[]
  for(const r of ctx.roles)if(r.character){
    const {level,cap,cons,talents}=r.character
    Object.assign(plans[r.team].team[r.who],{level,cap,cons,talents:talents.slice()})
  }
  for(const [n,dim] of ctx.dimensions.entries()){
    const {role:r,slot,choices}=dim, item=ctx.inventory.get(ids[n])
    check(item&&choices.includes(item),'装备不存在、被占用，或未获准在该角色和部位使用')
    const c=plans[r.team].team[r.who]
    if(slot===5){
      if(c.weapon!==item.key)c.wp=''
      Object.assign(c,{weapon:item.key,wl:item.level,wcap:item.cap,refine:item.refine})
    }else c.pieces[slot]=piece(item)
    swaps.push({team:r.team,who:r.who,slot,id:item.id,key:item.key,from:item.location,owner:r.owner,level:item.level,
      borrowed:!!item.location&&item.location!==r.owner,unknown:item.location==null})
  }
  return {plans,swaps}
}
function variations(ctx,kit){
  if(ctx.opts.upgrades==='steps')return nextSteps(kit.plans,ctx.roles)
  if(ctx.opts.upgrades==='custom'){
    const list=ctx.opts.targets
    check(Array.isArray(list)&&list.length>0&&unique(list.map(v=>v.role))&&list.every(v=>ctx.roles.some(r=>r.ref===v.role)),'自选升级目标必须对应已选角色')
    return [list]
  }
  check(!ctx.opts.upgrades||ctx.opts.upgrades==='none','升级方式无效')
  return []
}
function build(ctx,kit,variant){
  if(variant===0)return {...kit,requests:[],payment:{ok:true,lines:[],experience:[],crafts:[]},group:'now'}
  const targets=variations(ctx,kit)[variant-1]
  check(targets,'目标升级未获准')
  const plans=clone(kit.plans)
  const requests=targets.map(t=>{
    const r=ctx.roles.find(x=>x.ref===t.role)
    return {role:r.ref,...upgrade(plans[r.team],r.who,t,{character:!!r.character,weapon:r.slots.includes(5)})}
  }).filter(req=>req.steps.length)
  check(requests.length,'没有产生升级，自选等级需高于当前值')
  const payment=pay(ctx.state,requests,ctx.opts)
  return {plans,swaps:kit.swaps,requests,payment,group:payment.ok?'upgrade':'need'}
}
function setLosses(ctx,plans){
  return ctx.roles.flatMap(r=>{
    if(!r.set)return []
    const count=plans[r.team].team[r.who].pieces.filter(p=>p.set===r.set).length
    return count<r.pieces?[{role:r.ref,kind:'set',value:count,need:r.pieces,key:r.set}]:[]
  })
}
function firstDifference(a,b){
  const hits=a.samples[0].hits,other=b.samples[0].hits
  for(let i=0;i<Math.max(hits.length,other.length);i++){
    const x=hits[i],y=other[i]
    if(!x||!y||[0,1,2,3,4,5,8,9].some(k=>x[k]!==y[k])||Math.abs(x[6]-y[6])>1e-6)
      return Math.min(x?.[0]??Infinity,y?.[0]??Infinity)
  }
  return null
}
function measure(ctx,plans,dir,base=null){
  const raw=[],teams=[],losses=[]
  for(const [team,p] of plans.entries()){
    const roles=ctx.roles.filter(r=>r.team===team)
    const frames=[...new Set([0,...roles.map(r=>r.lower.frame)])]
    const goals=[{kind:'hit'},...frames.map(frame=>({kind:'frame',frame}))]
    const out=evaluate(p,goals,ctx.samples,ctx.seed,dir)
    raw.push(out)
    const {stats,samples}=out
    const actors=p.team.map((c,i)=>{
      const r=roles.find(v=>v.who===i), ref=roleId(team,i)
      const er=min(samples.map(x=>x.frames[0][6][i][11])),crit=min(samples.map(x=>x.frames[0][6][i][12]))
      const wait=stats.failed_actions[i].insufficient_energy?.mean||0
      const bursts=stats.character_actions[i]?.sources?.burst?.min??0
      const frame=r?.lower.frame??0
      const energy=min(samples.map(x=>x.frames[frame][6][i][2]))
      const actor={ref,er,crit,wait,bursts,frame,energy}
      if(r)for(const key of ['er','crit','energy','bursts']){
        if(actor[key]+1e-6<r.lower[key])losses.push({role:ref,kind:key,value:actor[key],need:r.lower[key],frame:key==='energy'?frame:0})
      }
      if(base&&ctx.opts.stable){
        const before=base.teams[team].actors[i]
        if(wait>before.wait+1e-6)losses.push({role:ref,kind:'wait',value:wait,need:before.wait})
        if(bursts<before.bursts)losses.push({role:ref,kind:'bursts',value:bursts,need:before.bursts})
      }
      return actor
    })
    if(roles.some(r=>r.lower.cycle)){
      // 每轮以明确的固定帧窗为界；只读取首个固定种子回放的动作条，末尾不完整窗不计。
      const report=execute({cmd:'run',plan:{...p,iterations:1}})
      for(const r of roles)if(r.lower.cycle){
        const span=r.lower.cycle
        const casts=report.bars.filter(v=>v[2]===r.who&&/^Q(?:×\d+)?$/.test(v[4])).map(v=>v[0])
        actors[r.who].casts=casts
        for(let f=0;f+span<=p.duration*60;f+=span){
          if(!casts.some(t=>t>=f&&t<f+span))losses.push({role:r.ref,kind:'cycle',frame:f,to:f+span-1,value:0,need:1})
        }
      }
    }
    teams.push({team,actors,dps:stats.dps.mean,total:stats.total_damage.mean,
      wait:sum(actors.map(a=>a.wait)),hits:samples[0].hits.length,duration:p.duration,ignore:p.ignore,
      first:base?firstDifference(base.raw[team],out):null})
  }
  const m={teams,losses,dps:sum(teams.map(t=>t.dps)),total:sum(teams.map(t=>t.total)),wait:sum(teams.map(t=>t.wait))}
  m.score=score(m,ctx.goal)
  return {...m,raw}
}
function metrics({raw,...report}){return report}
function evidence(plans,baseline,measured){
  return plans.map((p,team)=>{
    const report=execute({cmd:'run',plan:p})
    const reference=execute({cmd:'run',plan:baseline[team]})
    const score=measured.teams[team]
    check(Math.abs(score.dps-report.dps)<1e-5*Math.max(1,Math.abs(score.dps)),'固定种子复算与候选不符')
    // 同一动作逐帧等待时合并为一个区间，避免一段长等待占满整份证据。
    const log=r=>{
      const entries=[]
      for(const [f,who,kind,description] of r.events){
        if(kind!=='动作等待'&&kind!=='怪物阶段')continue
        const prev=entries.at(-1)
        if(prev&&kind==='动作等待'&&prev[1]===who&&prev[2]===kind&&prev[3]===description&&prev[4]+1===f){prev[4]=f;continue}
        const actor=kind==='动作等待'?r.frames[f]?.[7]?.[who]:null
        entries.push([f,who,kind,description,f,actor?.[2]??null,actor?.[3]??null])
        if(entries.length>64)break
      }
      return entries
    }
    const before=log(reference),after=log(report)
    const markers=r=>r.bars.filter(x=>/^Q/.test(x[4])).map(x=>[x[0],x[2]])
    const first=score.first
    const frameValue=(r,f)=>f!=null?r.frames[f]?.[7]?.map(x=>x[2])??[]:[]
    return {team,first,beforeEnergy:frameValue(reference,first),afterEnergy:frameValue(report,first),
      before:before.slice(0,64),after:after.slice(0,64),truncated:before.length>64||after.length>64,beforeBursts:markers(reference),afterBursts:markers(report)}
  })
}
function result(ctx,base,measurement,built,ids,variant,serial,prior){
  const selection={ids:ids.slice(),variant}
  const outcome=metrics(measurement)
  return {number:serial,selection,group:outcome.losses.length?'risk':built.group,category:built.group,
    swaps:built.swaps,requests:built.requests,payment:built.payment,outcome,delta:outcome.score-base.score,
    upgradeDelta:variant?outcome.score-prior.score:0,
    proof:hash(JSON.stringify({selection,plans:built.plans,cost:built.payment,base:base.score,score:outcome.score,losses:outcome.losses}))}
}
// 小库存完整遍历。超出预算时先尝试本人装备、逐位置替换，再按稳定顺序遍历。
// 冲突跳过均计数，只有完整穷举才能显示“全部评估”。
function search(ctx,dir){
  const base=measure(ctx,ctx.plans,dir)
  const groups={now:[],upgrade:[],need:[],risk:[]}
  const stats={budget:ctx.budget,assessed:0,checked:0,conflicts:0,setFiltered:0,errors:0,failures:[],complete:true,branches:0}
  const ceiling=Math.max(20000,ctx.budget*150),visited=new Set()
  let stopped=false
  function consider(ids){
    if(stopped)return
    const key=ids.join('|')
    if(visited.has(key))return
    if(stats.assessed>=ctx.budget||++stats.checked>ceiling){stats.complete=false;stopped=true;return}
    visited.add(key)
    const kit=applyKit(ctx,ids)
    if(setLosses(ctx,kit.plans).length){stats.setFiltered++;return}
    const steps=variations(ctx,kit)
    let prior
    for(let v=0;v<=steps.length;v++){
      if(stats.assessed>=ctx.budget){stats.complete=false;stopped=true;break}
      let built
      try{built=build(ctx,kit,v)}catch(e){
        if(v===0)throw e
        stats.errors++
        if(stats.failures.length<8&&!stats.failures.includes(e.message))stats.failures.push(e.message)
        continue
      }
      const trial=measure(ctx,built.plans,dir,base)
      if(!v)prior=trial
      const row=result(ctx,base,trial,built,ids,v,++stats.assessed,prior)
      const bucket=groups[row.group]
      bucket.push(row)
      bucket.sort((a,b)=>a.outcome.losses.length-b.outcome.losses.length||b.delta-a.delta||
        a.swaps.filter(v=>v.borrowed).length-b.swaps.filter(v=>v.borrowed).length||a.number-b.number)
      if(bucket.length>8)bucket.pop()
    }
  }
  const dims=ctx.dimensions,chosen=[],taken=new Set()
  const product=dims.reduce((count,d)=>Math.min(Number.MAX_SAFE_INTEGER,count*d.choices.length),1)
  stats.cartesian=product
  if(product>ctx.budget){
    const primary=[]
    for(const d of dims){
      const pick=d.choices.find(x=>!primary.includes(x.id))
      if(!pick)break
      primary.push(pick.id)
    }
    if(primary.length===dims.length){
      consider(primary)
      for(let n=1;n<=Math.min(4,ctx.budget)&&!stopped;n++)for(const [i,d] of dims.entries()){
        const next=d.choices[n]
        if(!next||primary.includes(next.id))continue
        const test=primary.slice();test[i]=next.id;consider(test)
        if(stopped)break
      }
    }
  }
  function visit(i){
    if(stopped)return
    if(i===dims.length){consider(chosen);return}
    for(const x of dims[i].choices){
      if(stopped)break
      if(++stats.branches>ceiling*6){stats.complete=false;stopped=true;break}
      if(taken.has(x.id)){stats.conflicts++;continue}
      chosen.push(x.id);taken.add(x.id);visit(i+1);taken.delete(x.id);chosen.pop()
    }
  }
  visit(0)
  return {origin:'inventory',base:metrics(base),goal:ctx.goal,seed:ctx.seed,samples:ctx.samples,stats,groups,
    roles:ctx.roles.map(r=>({ref:r.ref,key:r.id,team:r.team,who:r.who,slots:r.slots,character:!!r.character,lower:r.lower,set:r.set,pieces:r.pieces})),
    plannedTeams:ctx.plans.length,stable:!!ctx.opts.stable}
}
function verify(ctx,dir,candidate){
  const {ids,variant}=candidate.selection??{}
  int(variant,0,100,'升级分支')
  const kit=applyKit(ctx,ids)
  check(!setLosses(ctx,kit.plans).length,'候选丢失了必需的套装效果')
  const built=build(ctx,kit,variant)
  const base=measure(ctx,ctx.plans,dir)
  const m=measure(ctx,built.plans,dir,base)
  const prior=variant?measure(ctx,kit.plans,dir,base):m
  const row=result(ctx,base,m,built,ids,variant,candidate.number,prior)
  check(row.proof===candidate.proof,'方案、库存或试算依据已改变，请重新搜索')
  // JSON 往返会把 -0 变为 0，先还原到桌面端收到的形式。
  const normalized=JSON.parse(JSON.stringify(row)),received=JSON.parse(JSON.stringify(candidate))
  const agrees=k=>isDeepStrictEqual(received[k],normalized[k])
  check(agrees('payment')&&agrees('requests'),'资源清单与复算不符')
  check(agrees('swaps'),'候选换装清单与实际归属不符')
  check(['outcome','group','category','delta','upgradeDelta'].every(agrees),'候选收益或约束与同种子复算不符')
  const details=evidence(built.plans,ctx.plans,m)
  const applicable=row.payment.ok&&!m.losses.length
  return {applicable,row,base:metrics(base),details,...(applicable?{plans:built.plans}:{})}
}
function trial(state,plans,options,candidate=null){
  const ctx=prepare(state,plans,options)
  const dir=fs.mkdtempSync(path.join(os.tmpdir(),'rotation-inventory-'))
  try{return candidate?verify(ctx,dir,candidate):search(ctx,dir)}
  finally{fs.rmSync(dir,{recursive:true,force:true})}
}
module.exports={trial,prepare,applyKit,build,piece,variations,setLosses}
