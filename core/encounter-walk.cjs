'use strict'
// Freeze a pair of inputs from the first observed attack. Every seed must
// independently show the original loss, both moves and the same strike missing.
const {active}=require('./interactive.cjs')
const clearance=require('./encounter-clearance.cjs')
const {requested,snapshot,recalled,compare,part,sameLock,lockFor,resolved,round}=require('./encounter-walk-check.cjs')
const signed=x=>x>0?'+'+x:String(x)
const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y)
const damaging=a=>a.state==='命中'&&a.lost>0&&!a.field
function direction(lock){
 const x=lock.aimX-lock.x,y=lock.aimY-lock.y,n=Math.hypot(x,y)
 if(!Number.isFinite(n))return
 return n?{x:x/n,y:y/n,n}:{x:0,y:-1,n:0}
}
// Use the two incoming lines to try their bisectors. Geometry only proposes
// directions. Both the original contacts and new ones come from the engine.
function crossing(actions,hit,axis,from,to){
 let best
 for(const a of actions){
  if(!resolved(a)||a.field||a.target===hit.target||a.frame<from||a.frame>to)continue
  const lock=lockFor(actions,a)
  const d=lock&&direction(lock)
  if(!axis.n||!d?.n)continue
  const cross=Math.abs(axis.x*d.y-axis.y*d.x)
  if(cross<.1||best&&cross<=best.cross)continue
  const angle=Math.acos(Math.max(-1,Math.min(1,axis.x*d.x+axis.y*d.y)))*180/Math.PI
  best={d,cross,source:{enemySlot:a.slot,instance:a.target,node:a.node,name:a.name,start:a.start,
   part:a.part,frame:a.frame,lock:lock.frame,state:a.state,angle:round(angle)}}
 }
 return best
}
function windows(p,r,profiles){
 const track=p.interactive,prior=track.moves??[]
 const taken=new Set([...prior,...(track.aims??[])].map(g=>g.id))
 for(const s of p.steps)taken.add(s.sid)
 function unique(prefix){
  let n=0
  while(taken.has(prefix+n))n++
  return prefix+n
 }
 const out=unique('trial_out_'),back=unique('trial_back_')
 const actions=r.enemyActions
 for(const hit of actions){
  if(!damaging(hit))continue
  const lock=lockFor(actions,hit)
  const axis=lock&&direction(lock)
  if(!axis)continue
  const profile=profiles.find(a=>a.slot===hit.slot)||profiles.find(a=>!a.slot)
  const move=profile?.moves.find(m=>m.node===hit.node)
  if(!move)continue
  const returnAt=hit.frame+Math.max(1,move.active||1)+1
  const available=Math.min(hit.frame-lock.frame-1,45,r.frames.length-returnAt-1)
  if(available<4)continue
  const {x:ux,y:uy,n}=axis
  const other=crossing(actions,hit,axis,hit.frame-available,returnAt+available)
  const dirs=[['横移',-uy,ux],['反向横移',uy,-ux]]
  if(other){
   const {x,y}=other.d
   dirs.push(['交叉斜撤',ux+x,uy+y],['反向斜撤',ux-x,uy-y])
  }
  dirs.push(['后撤',ux,uy])
  const probes=[]
  for(const [label,dx,dy] of dirs){
   const length=Math.hypot(dx,dy)
   const x=dx/length||0,y=dy/length||0
   const span=move.shape==='site'?move.reach+.45:label==='后撤'?Math.max(.9,move.reach-n+.45):2.5
   const duration=Math.min(available,Math.ceil(span*12))
   if(!Number.isFinite(duration)||duration<4)continue
   const at=hit.frame-duration,end=returnAt+duration
   if(prior.some(m=>m.at<=end&&m.at+(m.duration||0)>=at)||r.frames[at]?.[0]!==hit.actor)continue
   const walk={kind:'move',mode:'walk',speed:5,duration}
   const extra=[{...walk,id:out,at,x,y},{...walk,id:back,at:returnAt,x:-x||0,y:-y||0}]
   probes.push({label,hit,lock,extra,end,crossing:other?.source,plan:{...p,interactive:{...track,moves:[...prior,...extra]}}})
  }
  if(probes.length)return probes
 }
 return []
}
function movement(probe,r){
 const [out,back]=probe.extra
 const steps=r.spatial?.tracks?.find(t=>t.kind==='player')?.steps
 const point=f=>steps?.findLast(t=>t.f<=f)
 const from=point(out.at-1),turn=point(out.at+out.duration-1),start=point(back.at-1),to=point(probe.end)
 if(![from,turn,start,to].every(a=>Number.isFinite(a?.x)&&Number.isFinite(a?.y)))
  return {returned:false,reason:'缺少可核对的角色轨迹'}
 const trigger=m=>r.markers?.some(x=>x.id===m.id&&x.kind==='move'&&x.frame===m.at&&x.value===m.speed&&
   Math.abs((x.x??0)-m.x)<1e-6&&Math.abs((x.y??0)-m.y)<1e-6)&&
  r.markers.some(x=>x.id===m.id&&x.kind==='stop'&&x.frame===m.at+m.duration&&x.value>0)
 if(!trigger(out)||!trigger(back))return {returned:false,reason:'未核实两段移动的起步和停步'}
 const along=(a,b,m)=>(b.x-a.x)*m.x+(b.y-a.y)*m.y
 const offset=distance(from,to)
 const result={travel:round(distance(from,turn)),backTravel:round(distance(start,to)),offset:round(offset),
  returned:offset<=.05,outAt:out.at,backAt:back.at,end:probe.end,x:out.x,y:out.y}
 if(along(from,turn,out)<.1||along(start,to,back)<.1)
  return {...result,returned:false,reason:'沿预定方向的实际位移不足 0.1 米'}
 return result
}
function missOf(hit,lock,actions,backAt){
 if(!lock)return
 const outcomes=actions.filter(a=>resolved(a)&&part(a,hit))
 if(outcomes.length!==1)return
 const miss=outcomes[0]
 const latest=lockFor(actions,miss)
 if(!latest||!sameLock(latest,lock))return
 if(miss.actor===hit.actor&&miss.state==='落空'&&miss.why==='判定范围外'&&miss.frame>=hit.frame&&miss.frame<backAt)
  return miss
}
const failed=(seed,reason)=>({seed,verified:false,returned:false,passed:false,reason})
function inspect(probe,seed,before,report){
 const after=snapshot(report)
 if(!before||!after||before.limit!==after.limit||before.party.length!==after.party.length)
  return failed(seed,'缺少完整的前后对照记录')
 const {hit,lock,extra}=probe
 const movementProof=movement(probe,report)
 const result={seed,...compare(before,after),...movementProof,verified:false,passed:false}
 const reject=reason=>({...result,reason})
 // No per-seed retargeting: the exact original cast and its lock must
 // also exist in this seed's untouched baseline.
 const old=before.enemy.find(a=>damaging(a)&&part(a,hit)&&a.actor===hit.actor&&a.frame===hit.frame)
 if(!old){
  const other=before.enemy.find(a=>damaging(a)&&a.frame===hit.frame&&a.slot===hit.slot)
  if(other)result.observed={frame:other.frame,instance:other.target,enemySlot:other.slot,
   node:other.node,name:other.name,part:other.part,start:other.start,slot:other.actor+1}
  return reject('原样本同帧未被同一段攻击扣血'+(other?'，F'+other.frame+' 记录为「'+other.name+'」第 '+other.part+' 段':''))
 }
 const prior=lockFor(before.enemy,old)
 if(!prior||!sameLock(prior,lock))return reject('原样本的锁定对象、时间或位置不同')
 Object.assign(result,{frame:old.frame,lock:prior.frame,slot:old.actor+1,enemySlot:old.slot,
  instance:old.target,node:old.node,start:old.start,part:old.part})
 if(movementProof.reason)return result
 const miss=missOf(old,prior,after.enemy,extra[1].at)
 if(!miss)return reject('未确认同一段攻击在回位前判定范围外')
 const avoided=[]
 for(const a of before.enemy){
  if(!damaging(a)||a.frame<extra[0].at||a.frame>=extra[1].at)continue
  const evidence=missOf(a,lockFor(before.enemy,a),after.enemy,extra[1].at)
  if(evidence)avoided.push({instance:a.target,enemySlot:a.slot,node:a.node,start:a.start,part:a.part,
   slot:a.actor+1,frame:a.frame,name:a.name,miss:evidence.frame,lost:round(a.lost)})
 }
 Object.assign(result,{verified:true,miss:miss.frame,avoided:avoided.length,avoidedHits:avoided.slice(0,5)})
 if(result.tradeoff)return reject('这次走位存在代价')
 if(!result.returned)return reject('回位偏差超过 0.05 米')
 if(result.deltaLost>=0)return reject('整场敌方扣血未减少')
 return {...result,passed:true}
}
function summarize(probe,trials){
 const count=key=>trials.filter(t=>t[key]).length
 const total=key=>trials.reduce((s,t)=>s+(t[key]||0),0)
 const verifiedCount=count('verified'),returnedCount=count('returned'),passed=count('passed')
 const complete=trials.every(t=>Number.isFinite(t.deltaLost))
 return {label:probe.label,moves:probe.extra,samples:trials.length,passed,verifiedCount,returnedCount,
  verified:verifiedCount===trials.length,returned:returnedCount===trials.length,tradeoff:trials.some(t=>t.tradeoff),
  extraContacts:total('extraContacts'),extraEffects:total('extraEffects'),heavier:total('heavier'),
  meanLost:complete?round(total('deltaLost')/trials.length):null,
  meanDps:complete?round(total('deltaDps')/trials.length):null,
  worstFalls:complete?Math.max(...trials.map(t=>t.deltaFalls)):null,
  worstLost:complete?Math.max(...trials.map(t=>t.deltaLost)):null,
  worstDps:complete?Math.min(...trials.map(t=>t.deltaDps)):null,
  firstFailure:trials.find(t=>!t.passed),trials}
}
function rank(a,b){
 return b.passed-a.passed||b.verifiedCount-a.verifiedCount||b.returnedCount-a.returnedCount||
  Number(a.tradeoff)-Number(b.tradeoff)||a.extraContacts-b.extraContacts||
  (a.worstFalls??Infinity)-(b.worstFalls??Infinity)||
  (a.worstLost??Infinity)-(b.worstLost??Infinity)||(a.meanLost??Infinity)-(b.meanLost??Infinity)||
  (b.worstDps??-Infinity)-(a.worstDps??-Infinity)
}
function cost(a){
 const first=a.firstChange
 const risk=a.risks?.[0]
 return (a.dropped||a.delayed||a.fewerHits?'原动作少执行 '+a.dropped+' 条，推迟 '+a.delayed+' 条，少命中 '+a.fewerHits+' 次。':'')+
  (first?'F'+first.from+' '+first.slot+' 号位 '+first.reason+'。':'')+
  (a.deltaInterrupts>0?'额外中断 '+a.deltaInterrupts+' 次。':'')+(a.deltaBreaks>0?'额外破盾 '+a.deltaBreaks+' 次。':'')+
  (risk?'新增接触 '+a.extraContacts+' 次，新增反应伤害或流失 '+a.extraEffects+' 次，加重 '+a.heavier+' 次。'+
   'F'+risk.frame+' 敌人 '+risk.enemySlot+'「'+risk.name+'」第 '+risk.part+' 段'+risk.reason+'，'+
   risk.slot+' 号位扣血 '+risk.lost+'，吸收 '+risk.absorbed+'。':'')+
  (a.worsened||[]).map(v=>v.slot+' 号位结束时'+(v.hp<0?'生命减少 '+(-v.hp)+' ':'')+(v.energy<0?'能量减少 '+(-v.energy):'')+'。').join('')+
  (a.slower?'击破推迟或未击破。':'')+(a.newWarnings?.length?'新增提示 '+a.newWarnings.join('、')+'。':'')
}
function describe(a){
 const [m,b]=a.moves
 const position='F'+m.at+' '+a.label+' '+m.duration+' 帧，方向 ('+round(m.x)+', '+round(m.y)+
  ')，速度 5 米/秒。F'+b.at+' 反向走 '+b.duration+' 帧。'
 const verdict=a.eligible?'可另存首种子的走位副本。':a.firstFailure?'种子 '+a.firstFailure.seed+' '+a.firstFailure.reason+'，仅供对照。':
  '本次试算已切换敌人或关卡，仅供对照。'
 const brief=position+'同一走位通过 '+a.passed+'/'+a.samples+' 组。'+verdict
 const lines=[brief+'同一招「'+a.name+'」第 '+a.part+' 段 F'+a.lock+' 锁定。']
 const c=a.crossing
 if(c)lines.push('附近还有来自敌人 '+c.enemySlot+' 的「'+c.name+'」，锁定方向夹角 '+c.angle+'°，原 F'+c.frame+' '+c.state+'。')
 for(const t of a.trials){
  let line='种子 '+t.seed+'　'
  if(t.verified)line+='原 F'+t.frame+' 命中，复算 F'+t.miss+' 判定范围外。'+(t.avoided>1?'共确认避开 '+t.avoided+' 段。':'')
  if(t.travel!=null)line+='实移 '+t.travel+' 米，反向移动 '+t.backTravel+' 米，回位偏差 '+t.offset+' 米。'
  if(t.deltaLost!=null)line+='敌方扣血变化 '+signed(t.deltaLost)+'，倒下次数变化 '+signed(t.deltaFalls)+
   '，结束时全队生命变化 '+signed(t.deltaHP)+'，DPS 变化 '+signed(t.deltaDps)+'。'
  lines.push(line+cost(t)+(t.reason?t.reason+'。':'通过。'))
 }
 for(const alt of a.alternatives){
  const bad=alt.firstFailure
  lines.push('另试'+alt.label+'，通过 '+alt.passed+'/'+a.samples+' 组。'+
   (alt.meanLost!=null?'平均扣血变化 '+signed(alt.meanLost)+'，平均 DPS 变化 '+signed(alt.meanDps)+'。':'')+
   (bad?'种子 '+bad.seed+' '+bad.reason+'。'+cost(bad):''))
 }
 lines.push('可试 '+a.available+' 个方向，预算内试了 '+a.tried+' 个，共 '+a.runs+' 次走位复算。')
 return {brief,text:lines.join('\n')}
}
function study(ctx,focus,plan,before,profiles,spent){
 const samples=ctx.options.samples||1
 const seeds=clearance.seedList(plan.fixedSeed,samples)
 const meta={seed:plan.fixedSeed,mode:focus.mode,verified:false,eligible:false,tried:0,samples,seeds,runs:0,baselineRuns:0}
 const unavailable=text=>({...meta,text})
 if(!active(plan))return unavailable('走位复算需要交互排轴，当前动作表没有启用移动轨。')
 if(plan.interactive.moves?.some(g=>g.bind))return unavailable('原移动轨含动作绑定，未尝试改写走位。')
 if(!before.enemyActions?.some(damaging))return unavailable('首种子未记录到可对照的直接攻击扣血，未尝试走位。')
 const budget=ctx.options.budget-spent
 if(budget<1)return unavailable('当前预算已用于行为或冲刺对照，未复测步行。')
 const probes=windows(plan,before,profiles)
 if(!probes.length)return unavailable('没有可在锁定后插入横移和回位的空闲时段。')
 meta.available=probes.length
 const selected=probes.slice(0,budget)
 meta.tried=selected.length
 const originals=recalled(focus)
 const groups=selected.map(()=>[])
 for(const fixedSeed of seeds){
  const base={...plan,fixedSeed}
  let reference
  if(fixedSeed===plan.fixedSeed)reference=snapshot(clearance.observe(ctx,before,true))
  else if(originals?.has(fixedSeed))reference=originals.get(fixedSeed)
  else{
   // User-defined programs without a clearance objective still need the
   // unmodified control. Run it once per seed, outside the direction loop.
   meta.baselineRuns++
   try{
    const report=ctx.run?ctx.run(base):ctx.execute({cmd:'run',plan:base,spatial:false,decisions:false,series:false,survival:true})
    reference=snapshot(clearance.observe(ctx,report,true))
   }catch{reference=null}
  }
  for(const [i,probe] of selected.entries()){
   if(!reference){groups[i].push(failed(fixedSeed,'未取得原方案的完整记录'));continue}
   ctx.progress({stage:'核对'+probe.label+'与回位 · 种子 '+fixedSeed,done:meta.runs,limit:selected.length*samples})
   meta.runs++
   let report
   try{report=ctx.execute({cmd:'run',plan:{...probe.plan,fixedSeed},spatial:true,decisions:false,series:false,survival:true})}
   catch{groups[i].push(failed(fixedSeed,'走位副本复算失败'));continue}
   groups[i].push(inspect(probe,fixedSeed,reference,clearance.observe(ctx,report,true)))
  }
 }
 const ranked=groups.map((trials,i)=>summarize(selected[i],trials)).sort(rank)
 const [best,...others]=ranked
 const conditions=ctx.summary.conditions
 const {hit,lock,crossing}=probes[0]
 const alternatives=others.map(({trials,...v})=>({...v,outcomes:trials.map(t=>({
  seed:t.seed,verified:t.verified,passed:t.passed,returned:t.returned,reason:t.reason,extraContacts:t.extraContacts,
  deltaLost:t.deltaLost,deltaDps:t.deltaDps,firstRisk:t.risks?.[0]}))}))
 const item={...meta,...best.trials[0],...best,alternatives,crossing,
  name:hit.name,node:hit.node,part:hit.part,instance:hit.target,enemySlot:hit.slot,slot:hit.actor+1,
  frame:hit.frame,start:hit.start,lock:lock.frame,eligible:best.passed===samples&&!conditions.enemy&&!conditions.waves}
 return {...item,...describe(item)}
}
// Put the requested walking result first. Clearance and the unmodified
// encounter remain visible in the same row and in the saved report.
function present(ctx,focus){
 const {summary,options}=ctx
 const s=focus.survival,w=s.walk
 const original=summary.advice
 const combined=/通关|过关|清场|换波/.test(options.goal)
 const impact=w.meanLost==null?'':(w.meanLost<0?'平均少扣 '+(-w.meanLost):w.meanLost>0?'平均多扣 '+w.meanLost:'平均扣血不变')+
  (w.meanDps?'，平均 DPS 变化 '+signed(w.meanDps)+'。':'，平均 DPS 不变。')
 summary.advice=summary.encounter.name+'，'+focus.action+'。'+(w.brief||w.text)+impact+(combined?original:'')
 focus.status=w.tried?'走位 '+w.passed+'/'+w.samples:'未试走位'
 focus.detail=(w.tried?'F'+w.moves[0].at+' '+w.label+'，F'+w.moves[1].at+' 回位。'+impact:w.text)+' '+focus.detail
 s.text=w.text+'\n'+(combined?'':original+'\n')+s.text
}
module.exports={requested,study,present}
