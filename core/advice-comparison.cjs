'use strict'
// Every counterfactual starts from the frozen input. Deltas from different
// candidates overlap; they are never added to form a "total recoverable DPS".
const trials=require('./trial-pool.cjs')
const actionKeys=['start','state','key','actor','index','repeat','cycle','cancelled']
const duo=require('./advice-pairs.cjs')
const round=n=>Math.round(n*100)/100
const mean=v=>v.reduce((a,b)=>a+b,0)/v.length
const actions=r=>r.why?.actions||[]
function facts(r){
 const waits=[],a=actions(r)
 let blocked=0,misses=0,executed=0,bursts=0,truncated=0
 for(const x of a){
  if(x.state==='executed'){executed++;if(x.key==='burst')bursts++}
  if(x.state==='truncated')truncated++
  misses+=x.misses||0
  for(const w of x.waits||[]){
   if(['animation','entry','delay','swap','queue'].includes(w.code)||!(w.to>w.from))continue
   blocked+=w.to-w.from
   waits.push({step:x.index>=0?x.index+1:null,cycle:x.cycle,frame:w.from,frames:w.to-w.from,reason:w.reason})
  }
 }
 const last=r.hits.findLast(x=>x[7]>0)
 return {dps:round(r.dps),damage:round(r.total),hits:r.hits.length,executed,bursts,truncated,
  lastDamageFrame:last?.[0]??null,defeatFrame:r.enemyDefeat?.frame??null,misses,blocked,
  longestWait:waits.sort((x,y)=>y.frames-x.frames)[0]||null,
  deaths:(r.events||[]).filter(x=>x[2]==='角色'&&x[3]?.includes('无法战斗')).length}
}
function firstChange(r,s){
 const a=actions(r),b=actions(s)
 for(let i=0;i<Math.max(a.length,b.length);i++){
  const x=a[i],y=b[i]
  if(!x||!y||actionKeys.some(k=>x[k]!==y[k]))
   return {step:(x??y).index>=0?(x??y).index+1:null,before:x?.start??null,after:y?.start??null,
    keyBefore:x?.key??null,keyAfter:y?.key??null}
 }
 return null
}
function edits(p,opt){
 const changes=[]
 for(const [i,s] of p.steps.entries()){
  if((opt.selectedSteps&&!opt.selectedSteps.includes(i+1))||(opt.step&&opt.step!==i+1)||(opt.endStep&&i+1>opt.endStep)||(opt.slot&&s.who!==opt.slot-1))continue
  const tested=new Set()
  function add(to,priority){
   if(to===s.times||to<1||to> (s.key==='wait'?36000:50))return
   if(tested.has(to))return
   tested.add(to)
   changes.push({step:i+1,slot:s.who+1,key:s.key,from:s.times,to,priority,
    occurrences:(s.zone??1)===1?p.cycles:1})
  }
  if(s.key==='wait'&&!/不改等待|只改普攻|保持等待/.test(opt.goal)){
   // A targeted wait is cheap to sweep. Pair ±1, ±2 and ±3 in that order
   // before exploring reductions further away from the current value.
   if(opt.step){
    for(const n of [1,2,3]){add(s.times-n,0);add(s.times+n,0)}
    add(Math.max(1,Math.floor(s.times/2)),0);add(1,0)
    continue
   }
   add(Math.max(1,s.times-3),0)
   add(Math.max(1,Math.floor(s.times/2)),1)
   add(1,2);add(s.times+3,5)
  }
  if(s.key==='attack'&&!/不改普攻|保持普攻|只改等待/.test(opt.goal)){
   add(s.times+1,3)
   if(!/保留|保住|不少|不减|不丢/.test(opt.goal))add(s.times-1,4)
  }
 }
 // Keep a small budget useful on long rotations with many authored waits.
 const order=/普攻|枪数/.test(opt.goal)?[3,4,0,1,2,5]:[0,3,4,1,2,5]
 const groups=order.map(n=>changes.filter(x=>x.priority===n))
 const result=[]
 for(let j=0;j<Math.max(...groups.map(g=>g.length));j++)for(const g of groups)if(g[j])result.push(g[j])
 return result
}
function thirdShots(r){
 const requests=new Map(actions(r).map(a=>[a.seq,a]))
 const seen=new Set(),shots=[]
 for(const c of r.why?.contacts||[]){
  if(c.kind!=='damage'||!/德戈梅诺.*第\s*3\s*段/.test(c.label)||seen.has(c.request))continue
  const a=requests.get(c.request)
  if(!a)continue
  seen.add(c.request)
  shots.push([a.actor,a.index,a.cycle,a.repeat].join('/'))
 }
 return shots
}
function lostShots(expected,actual){
 const have=new Set(actual)
 return expected.some(k=>!have.has(k))
}
const nominal=v=>v>0?'+'+v:String(v)
// Source DPS already includes feedback from mechanisms. Contact damage alone
// omits some of that feedback. Each row below is a paired mean, including
// zeroes for sources absent from one member of a pair.
function bySource(bases,trials,delta){
 const totals=new Map()
 function collect(samples,field){
  for(const sample of samples)for(const [actor,name,dps,hits] of sample.sources||[]){
   const id=actor+'/'+name
   if(!totals.has(id))totals.set(id,{slot:actor+1,name,before:0,after:0,beforeHits:0,afterHits:0})
   const entry=totals.get(id)
   entry[field]+=dps/samples.length
   entry[field+'Hits']+=hits/samples.length
  }
 }
 collect(bases,'before')
 collect(trials,'after')
 const all=[...totals.values()].map(a=>({slot:a.slot,name:a.name,
  deltaDps:round(a.after-a.before),beforeHits:round(a.beforeHits),afterHits:round(a.afterHits)}))
  .filter(a=>a.deltaDps!==0||a.beforeHits!==a.afterHits)
  .sort((a,b)=>Math.abs(b.deltaDps)-Math.abs(a.deltaDps)||a.slot-b.slot)
 const top=all.slice(0,3)
 return {top,changed:all.length,otherDps:round(round(delta)-top.reduce((sum,a)=>sum+a.deltaDps,0))}
}
// Recheck one paired sample for a hit just outside the requested horizon.
// A later hit is evidence only if the positive hit series up to the original
// boundary is unchanged on BOTH sides. Never include overtime in scores.
function verifyCutoff(ctx,worst){
 const {plan,base,run,progress}=ctx
 const limit=Math.round(plan.duration*60)
 if(plan.duration+1>600||worst.item.sample.defeatFrame!=null)return
 const hits=(stream,x)=>stream.filter(h=>h[1]+1===x.slot&&h[2]===x.name&&h[7]>0)
 const suspects=[]
 for(const x of worst.item.sources.top){
  if(x.deltaDps>=0||x.beforeHits<=x.afterHits)continue
  const before=hits(base.hits,x),after=hits(worst.hits,x)
  const last=before.at(-1)?.[0]
  if(before.length===after.length+1&&last<=limit&&last>limit-60)
   suspects.push({slot:x.slot,name:x.name,before,after})
 }
 if(!suspects.length)return
 progress({stage:'核对截止帧',done:0,limit:2})
 const extend={...plan,duration:plan.duration+1}
 const left=run(extend).hits
 progress({stage:'核对截止帧',done:1,limit:2})
 const right=run({...extend,steps:worst.steps}).hits
 const matches=(a,b)=>a.every((h,i)=>b[i]&&[0,3,4,5,6,7].every(k=>h[k]===b[i][k]))
 const late=[]
 for(const x of suspects){
  const a=hits(left,x),b=hits(right,x)
  if(a.length!==x.before.length||b.length!==a.length||!matches(x.before,a)||!matches(x.after,b))continue
  const after=b.at(-1)[0]
  if(after>limit&&after<=limit+60)late.push({slot:x.slot,name:x.name,ordinal:b.length,
    before:a.at(-1)[0],after,over:after-limit})
 }
 if(late.length)return {seed:plan.fixedSeed,limit,extraSeconds:1,late}
}
function changedSteps(plan,group){
 const steps=plan.steps.slice()
 for(const change of group)steps[change.step-1]={...steps[change.step-1],times:change.to}
 return steps
}
// Workers return paired deltas. Only seed zero needs contacts for the
// optional one-second cutoff check. Frame grids and logs stay in the worker.
function damageTrial({plan,groups,seeds,bases,initial,protect,keepThird,target},index,run=require('./bridge.cjs').damageReplay){
 const j=index%seeds.length,fixedSeed=seeds[j],b=bases[j]
 const steps=changedSteps(plan,groups[Math.floor(index/seeds.length)])
 try{
  const trial=run({...plan,steps,fixedSeed}),f=facts(trial)
  const saved=b.facts.defeatFrame!=null&&f.defeatFrame!=null?b.facts.defeatFrame-f.defeatFrame:null
  const row={seed:fixedSeed,dps:trial.dps-b.dps,damage:trial.total-b.total,saved,sources:trial.sources,
   killed:f.defeatFrame!=null,wasKilled:b.facts.defeatFrame!=null,bursts:f.bursts-b.facts.bursts,deaths:f.deaths-b.facts.deaths,
   lostAction:protect&&duo.protectedLoss(b.protected,trial),
   reached:target?(target.metric==='damage'?trial.total:trial.dps)>=target.value:false,
   lostShot:keepThird&&lostShots(b.third,thirdShots(trial)),truncated:f.truncated>b.facts.truncated}
  if(!j){
   row.firstChange=firstChange(initial,trial)
   row.sample=f
   row.hits=trial.hits.filter(h=>h[7]>0).map(h=>h.slice(0,8))
  }
  return row
 }catch{return {seed:fixedSeed,failed:true}}
}
if(require.main===module)trials.serve(damageTrial)

function comparePhase(spec,jobs,pool,run,step,score){
 if(!jobs.length)return
 const payload={...spec,groups:jobs.map(job=>job.group)}
 const width=spec.seeds.length
 if(!pool){
  for(const [k,job] of jobs.entries()){
   const rows=[]
   for(let j=0;j<width;j++){
    step()
    const row=damageTrial(payload,k*width+j,run)
    rows.push(row)
    if(row.failed)break
   }
   score(job,rows)
  }
  return
 }
 // The arrival order must not decide which candidates advance to pairs.
 const rows=Array(jobs.length*width)
 pool.batch(payload,rows.length,({index,result})=>{
  if(result?.seed!==spec.seeds[index%width])throw Error('伤害复测的种子与候选不一致')
  rows[index]=result
  step()
 })
 for(const [k,job] of jobs.entries())score(job,rows.slice(k*width,(k+1)*width))
}
function runDamage(ctx){
 const {plan,options:o,summary,base,rows,run,progress}=ctx
 const baseline=facts(base),a=baseline.longestWait
 if(a)summary.notes.push((a.step?'第 '+a.step+' 步':'F'+a.frame)+'因'+a.reason+'等待 '+a.frames+' 帧。等待长度不等于可节省时间。')
 if(baseline.defeatFrame!=null)summary.notes.push('基线在 F'+baseline.defeatFrame+' 击破，优先按更早的击破帧评价。')
 if(plan.interactive&&plan.interactive.enabled!==false||!base.why?.aligned){
  summary.advice='当前是交互输入或步骤未对齐。'+(a?'先检查最长等待的原因。':'请先检查输入回执。')+'转换为结构化动作后可比较次数和等待。'
  return
 }
 const available=edits(plan,o)
 const {singles:candidates,slots}=duo.controls(available,o)
 const jobs=candidates.map(({priority,...change})=>({group:[change]}))
 if(!candidates.length){
  summary.advice='所选范围没有可单独调整的等待或普攻。'+(a?'建议先复核'+a.reason+'。':'可改用容错或实战分析。')
  return
 }
 const seeds=[plan.fixedSeed]
 for(let i=1;i<o.samples;i++)seeds.push((plan.fixedSeed-1+i*104729)%4294967295+1)
 const keepThird=/保留第三枪|保住第三枪|不丢第三枪|保留3枪|保留三枪/.test(o.goal)
 const bases=[{dps:base.dps,total:base.total,facts:baseline,protected:duo.lostActions(base),third:thirdShots(base),sources:base.sources}]
 if(keepThird&&!bases[0].third.length)throw Error('该样本没有识别到女皇第三枪命中，无法核对保留第三枪的要求')
 let done=0,worst
 const step=()=>progress({stage:'对照',done:done++,limit:(candidates.length+slots+1)*seeds.length-1})
 for(const fixedSeed of seeds.slice(1)){
  step();const r=run({...plan,fixedSeed})
  bases.push({dps:r.dps,total:r.total,facts:facts(r),protected:duo.lostActions(r),third:thirdShots(r),sources:r.sources})
 }
 if(keepThird&&bases.some(b=>!b.third.length))throw Error('有基线样本未识别到女皇第三枪，无法核对保留要求')
 const baseDps=mean(bases.map(r=>r.dps)),baseDamage=mean(bases.map(r=>r.total))
 const capped=bases.some(x=>x.facts.defeatFrame!=null)
 summary.comparison={seeds,baseDps:round(baseDps),baseDamage:round(baseDamage),candidates:candidates.length,
  protectedThird:keepThird?bases.map(b=>b.third.length):null,ranking:(o.robust?'最差组优先 · ':'')+(capped?'击破帧':'队伍 DPS')}
 if(o.paired){
  summary.comparison.search={objective:o.robust?'worst':'mean',available:available.length,singles:candidates.length,pairs:0,
   steps:o.selectedSteps||null,protectedActions:!capped}
  summary.notes.push('两步组合与各自单改均从原轴复算。联动差额等于组合提升减去两项单改提升。循环行每轮同步，首次变化取第一组。')
  if(!slots)summary.notes.push('本轮仅能比较单项。组合至少需要两行可调整的普攻或等待，预算至少为 3。')
  if(o.robust&&seeds.length===1)summary.notes.push('只有一个样本，无法判断不同种子的稳定性。')
 }else summary.notes.push('独立修改一行，循环区每轮同步改变。各行收益不可相加。首次变化与招数均取第一组种子。')
 if(seeds.length===1)summary.notes.push('仅对照一个种子，暴击与随机事件会受时序影响，采纳前建议多种子复核。')
 const measured=new Map()
 function score({group,controls},pairs){
  const item=duo.task(group)
  rows.push(item)
  if(!pairs[0].failed){
   item.firstChange=pairs[0].firstChange
   item.sample=pairs[0].sample
  }
  if(pairs.some(p=>p.failed)){
   item.status='无法比较';item.detail='该改动未能完成所有试算，请检查动作和模拟条件。'
   return
  }
  const delta=mean(pairs.map(x=>x.dps)),damage=mean(pairs.map(x=>x.damage))
  const saved=pairs.every(p=>p.saved!=null)?mean(pairs.map(p=>p.saved)):null
  const harm=pairs.some(p=>p.bursts<0||p.deaths>0||p.wasKilled&&!p.killed||p.lostShot||p.lostAction||p.truncated)
  const wins=pairs.filter(p=>capped?p.saved!=null&&p.saved>0:p.dps>0.005).length
  const good=!harm&&(capped?saved!=null&&saved>0:delta>0.005)
  const concerns=[]
  if(pairs.some(p=>p.bursts<0))concerns.push('少开爆发')
  if(pairs.some(p=>p.deaths>0))concerns.push('新增倒下')
  if(pairs.some(p=>p.wasKilled&&!p.killed))concerns.push('未能击破')
  if(pairs.some(p=>p.lostShot))concerns.push('第三枪命中次数减少')
  if(pairs.some(p=>p.lostAction))concerns.push('原本已出手的战技或爆发未保留')
  if(pairs.some(p=>p.truncated))concerns.push('时限截断增加')
  const status=harm?'有代价':good?wins===seeds.length?(seeds.length>1?'复测提升':'样本提升'):'有波动':'未改善'
  Object.assign(item,{dps:round(baseDps+delta),damage:round(baseDamage+damage),deltaDps:round(delta),deltaDamage:round(damage),
   percent:baseDps>0?round(delta/baseDps*100):null,savedFrames:saved==null?null:round(saved),wins,
   deltas:pairs.map(p=>round(p.dps)),sources:bySource(bases,pairs,delta),status,eligible:good&&wins===seeds.length&&!concerns.length,
   detail:'DPS '+nominal(round(delta))+'，总伤 '+nominal(round(damage))+
    (saved==null?'':'，击破提前 '+round(saved)+' 帧')+'，爆发 '+baseline.bursts+' → '+item.sample.bursts+
    (concerns.length?'，'+concerns.join('、'):'')})
  if(o.target)item.reached=pairs.filter(p=>p.reached).length
  if(o.paired){
   item.minimumDeltaDps=round(Math.min(...pairs.map(p=>p.dps)))
   if(saved!=null)item.minimumSavedFrames=Math.min(...pairs.map(p=>p.saved))
   if(!controls)measured.set(item,pairs.map(p=>p.dps))
   else{
    item.interaction=duo.interaction(pairs,controls,measured)
    item.detail+='，联动差额 '+nominal(item.interaction.deltaDps)+' DPS'
   }
   if(o.robust)item.detail+=capped?(saved==null?'':'，最差组提前 '+item.minimumSavedFrames+' 帧'):'，最差组 '+nominal(item.minimumDeltaDps)+' DPS'
  }
  if(!capped&&item.deltaDps<(worst?.item.deltaDps??0))worst={item,hits:pairs[0].hits,steps:changedSteps(plan,group)}
 }
 const initial={why:{actions:actions(base).map(a=>Object.fromEntries(actionKeys.map(key=>[key,a[key]])))}}
 const spec={plan,seeds,bases,initial,protect:o.paired&&!capped,keepThird,target:o.target}
 const lanes=run===require('./bridge.cjs').damageReplay?trials.capacity(plan,jobs.length*seeds.length,{minSeconds:20}):1
 const pool=trials.parallel(lanes,__filename,'伤害复测')
 try{
  comparePhase(spec,jobs,pool,run,step,score)
  if(slots){
   const pairs=duo.combinations(rows,slots,capped,o.robust)
   summary.comparison.search.pairs=pairs.length
   if(pairs.length<slots)summary.notes.push('部分单改未能完成，已跳过缺少对照的组合。')
   const combined=pairs.map(controls=>({group:controls.map(a=>a.change),controls}))
   comparePhase(spec,combined,pool,run,step,score)
  }
 }finally{pool?.close()}
 const ranking=r=>capped?r.savedFrames:r.deltaDps
 summary.comparison.candidates=rows.length
 if(o.paired){
  const search=summary.comparison.search
  search.failed=rows.filter(r=>!r.deltas).length
  summary.notes.push('可单改 '+search.available+' 项，本轮试了 '+search.singles+' 项单改和 '+search.pairs+' 项组合，'+search.failed+' 项未完成。')
 }
 rows.sort((a,b)=>duo.compare(a,b,capped,o.robust))
 const best=rows.find(r=>r.eligible)
 const describe=r=>r.changes?r.action:'第 '+r.step+' 步，'+r.action
 if(o.paired&&best)summary.comparison.search.tieCount=rows.filter(r=>r.eligible&&r.deltaDps===best.deltaDps&&r.savedFrames===best.savedFrames&&
   (!o.robust||(capped?r.minimumSavedFrames===best.minimumSavedFrames:r.minimumDeltaDps===best.minimumDeltaDps))).length
 summary.advice=best?'建议对照'+describe(best)+'。'+best.detail+'。'+
  (seeds.length===1?'这是一组样本的候选。':'已对照 '+seeds.length+' 组种子。'):
  '已试的 '+rows.length+' 个改动没有一致且无已知代价的提升。保留原轴，'+(a?'先检查'+a.reason+'。':'可尝试其他步骤。')
 const loss=rows.filter(r=>Number.isFinite(ranking(r))&&ranking(r)<0).sort((a,b)=>ranking(a)-ranking(b))[0]
 if(loss){
  summary.comparison.largestLoss={step:loss.step,...(loss.changes?{changes:loss.changes,interaction:loss.interaction}:{change:loss.change}),deltaDps:loss.deltaDps,
   deltaDamage:loss.deltaDamage,savedFrames:loss.savedFrames,firstChange:loss.firstChange,sources:loss.sources}
  summary.notes.push('本轮损失最大的改动是'+describe(loss)+'，'+
   (capped?'击破晚 '+(-loss.savedFrames)+' 帧':'少 '+(-loss.deltaDps)+' DPS')+'。')
  if(worst?.item===loss){
   let cutoff
   try{cutoff=verifyCutoff(ctx,worst)}
   catch{summary.notes.push('未能复核末秒命中。以下成绩仅采用原时限。')}
   if(cutoff){
    summary.comparison.largestLoss.cutoff=loss.cutoff=cutoff
    const x=cutoff.late[0]
    summary.notes.push('首组额外看 1 秒，'+x.slot+' 号位「'+x.name+'」第 '+x.ordinal+' 击由 F'+x.before+
     ' 变为 F'+x.after+'，超时 '+x.over+' 帧。额外伤害不计分。')
   }
  }
 }
}
const names={legacy:'沿用原模型',fixed:'固定行动轴',auto:'自主行为'}
function scene(r,mode,plan,api){
 const a=r.enemySummary||{}
 const contact=(r.enemyActions||[]).find(x=>['命中','仅判定','护盾吸收'].includes(x.state))
 const phases=(r.events||[]).filter(x=>x[2]==='怪物阶段'&&x[3]!=='开始挑战')
 const opening=phases.find(x=>/召唤|饮用|蓝盾|护盾|进入|开启/.test(x[3]))
 const resolved=phases.find(x=>/瘫痪|虚弱|破除|机制解除|输出窗口|防御瓦解|解除全装甲|反噬|护盾破裂|打断饮用/.test(x[3]))
 return {kind:'encounter',action:names[mode],mode,...facts(r),attacks:a.attacks||0,contacts:a.contacts||0,
  evaded:a.evaded||0,missed:a.misses||0,absorbed:round(a.absorbed||0),lost:round(a.lost||0),
  firstContact:contact?{frame:contact.frame,name:contact.name,slot:contact.actor+1,state:contact.state}:null,
  phaseCount:phases.length,phases:phases.slice(0,40).map(x=>({frame:x[0],event:x[3],state:x[4]})),
  mechanism:opening?{frame:opening[0],event:opening[3]}:null,
  response:resolved?{frame:resolved[0],event:resolved[3]}:null,duck:r.duckSample,
  survival:require('./encounter-survival.cjs').analyze(r,plan,api)}
}
function runEncounter(ctx){
 const {plan,base,summary,rows,execute,run,progress,api,options}=ctx
 const clearance=require('./encounter-clearance.cjs')
 const course=require('./encounter-waves.cjs').isCourse(plan)
 const def=execute({cmd:'enemy-behavior',plan}),mode=def.options.mode
 const label=def.label||plan.enemyBlueprint?.program?.name||api.enemies[plan.monster?.id]?.name||'木桩'
 const info=summary.encounter={name:label,level:plan.enemy,difficulty:plan.monster?.difficulty,mode,source:def.source,damage:def.options.damage}
 if(!course&&def.source!=='training'&&def.profiles?.length)
  summary.notes.push('敌人行为对照保持队伍、时长、难度和首领机制不变。场景差额不能直接计为可追回的伤害。')
 const alternate=m=>({...plan,enemyBehavior:{...plan.enemyBehavior,mode:m}})
 const add=(report,m)=>{
  const r=clearance.observe(ctx,report)
  const row=scene(r,m,plan,api),s=row.survival,t=s.totals
  row.status=row.defeatFrame==null?'未记录击破':'击破 F'+row.defeatFrame
  row.detail='DPS '+row.dps+(s.evidence.incoming?'，起手 '+row.attacks+'，接触 '+row.contacts+'，规避 '+row.evaded+
   '，吸收 '+row.absorbed+'，敌方扣血 '+row.lost:'，无敌方行动记录')+
   (s.evidence.vitals?'，有效治疗 '+t.effective+'，溢出 '+t.overflow+'，倒下 '+t.falls+'，复苏 '+t.revives:'')+
   (t.controlWait?'，受控等待 '+t.controlWait+' 帧':'')+(t.interruptions?'，中断 '+t.interruptions+' 次':'')
  if(course)row.action=label
  clearance.collect(ctx,row,r,m===mode?plan:alternate(m))
  rows.push(row)
 }
 add(base,mode)
 if(def.source==='training'||!def.profiles?.length){
  summary.advice=(def.source==='training'?'当前对手只有演练行为。请从图鉴选择具体敌人或导入行为蓝图，再比较自主行为。':'该蓝图没有可执行的敌人行为，只列当前样本。')+rows[0].survival.tip
  clearance.explain(ctx,rows[0])
  return
 }
 const other=mode==='legacy'?'auto':'legacy'
 const budget=options.budget
 progress({stage:'敌人行为对照',done:1,limit:budget+1})
 const alt=run(alternate(other))
 add(alt,other)
 if(mode==='fixed'){
  if(budget>=2){
   progress({stage:'自主行为对照',done:2,limit:budget+1})
   add(run(alternate('auto')),'auto')
  }else summary.notes.push('候选预算只有一次，固定行动轴仅与原模型对照。')
 }
 const compared=rows.find(r=>r.mode==='auto')||rows[0],legacy=rows.find(r=>r.mode==='legacy')
 info.comparedMode=compared.mode
 info.deltaDps=round(compared.dps-legacy.dps)
 info.deltaDefeatFrames=compared.defeatFrame!=null&&legacy.defeatFrame!=null?compared.defeatFrame-legacy.defeatFrame:null
 const changes=info.survivalDelta={}
 for(const k of ['loggedLoss','effective','overflow','shieldBreaks','falls','revives','controlWait','interruptions','rejectedFallen']){
  const a=compared.survival.totals[k],b=legacy.survival.totals[k]
  if(a!=null&&b!=null)changes[k]=round(a-b)
 }
 const focus=mode==='legacy'?compared:rows[0],s=focus.survival,t=s.totals
 const first=focus.firstContact
 const suggestion=s.tip||(first?'从 F'+first.frame+' 的'+first.name+'开始核对走位、护盾与闪避。':
  focus.attacks?'没有记录到命中，检查追击范围与落空。':'没有记录到起手，检查警戒距离、技能条件与时长。')
 const dt=info.deltaDefeatFrames
 const contrast=dt==null?compared.action+'相比原模型 DPS '+nominal(info.deltaDps)+'。':
  compared.action+'与原模型均已击破，'+(!dt?'击破时刻相同。':'前者'+(dt<0?'早 ':'晚 ')+Math.abs(dt)+' 帧（'+round(Math.abs(dt)/60)+' 秒）。')
 summary.advice=label+'，'+contrast+focus.action+'下，'+suggestion
 if(focus.mechanism)summary.notes.push(focus.action+' F'+focus.mechanism.frame+' '+focus.mechanism.event+'。'+
  (focus.response?'F'+focus.response.frame+' '+focus.response.event+'。':''))
 if(focus.duck)summary.notes.push('冲鸭机关 '+focus.duck.waves+' 波，反馈本体 '+round(focus.duck.feedback)+'。机关承伤不重复计入总伤。')
 if(def.options.damage===0)summary.notes.push('敌方攻击基数为 0，命中记录不能说明队伍可承受实战伤害。')
 if(t.rejectedFallen||t.interruptions||t.controlWait)
  summary.notes.push(focus.action+'下因倒下拒绝 '+t.rejectedFallen+' 条动作，受控等待 '+t.controlWait+' 帧'+(t.interruptions?'，明确记录的打断 '+t.interruptions+' 次':'')+'。')
 // The original input remains immutable. Only an additional same-mode
 // replay can establish that a dash evaded the very same strike.
 let spent=rows.length-1
 const before=mode==='legacy'?alt:base
 const walk=require('./encounter-walk.cjs')
 const wantsWalk=walk.requested(options.goal)
 if(budget>=rows.length+(wantsWalk?1:0)&&s.evidence.vitals){
  const dodge=require('./encounter-dodge.cjs')
  const probe=dodge.candidate(alternate(focus.mode),before,def.options)
  if(probe){
   spent++
   progress({stage:'复核同一击的闪避',done:rows.length,limit:budget+1})
   let after
   try{after=run(probe.plan)}
   catch{summary.notes.push('插入冲刺的副本无法复算，保留原样本，未验证闪避。')}
   if(after){
    const d=s.dodge=dodge.check(probe,before,after)
    s.text+='\n'+d.text
    summary.notes.push(focus.action+'下，'+d.text)
   }
  }
 }
 if(wantsWalk){
  const probe=s.walk=walk.study(ctx,focus,alternate(focus.mode),before,def.profiles,spent)
  if(probe.eligible)focus.eligible=true
 }
 clearance.explain(ctx,rows[0])
 if(wantsWalk)walk.present(ctx,focus)
}
module.exports={runDamage,runEncounter,facts,firstChange,edits,thirdShots,lostShots,bySource,verifyCutoff}
