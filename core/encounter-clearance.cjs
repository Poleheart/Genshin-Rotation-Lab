'use strict'
const waves=require('./encounter-waves.cjs')
const walk=require('./encounter-walk-check.cjs')
const seedList=(seed,count)=>Array.from({length:count},(_,i)=>(seed-1+i*104729)%4294967295+1)
const round=n=>Math.round(n*100)/100
const seconds=f=>round(f/60)
const requested=ctx=>ctx.options.samples>1||/通关|过关|清场|换波/.test(ctx.options.goal)||waves.isCourse(ctx.plan)

function objective(p){
 if(waves.isCourse(p))return 'waves'
 if(p.monster)return 'catalog'
 const g=p.enemyBlueprint?.program
 if(!g)return null
 if(g.scene)return 'scene'
 // Independent phase programs may schedule children or repeat waves.
 // Their author can assign a different completion condition.
 if(g.events?.some(e=>e.actions?.some(a=>a.op==='spawn'||a.op==='reinforce')))return null
 return 'targets'
}
function cleared(row,p,kind){
 const targets=row[8]
 if(kind==='targets')return targets.length>0&&targets.every(t=>t[11]===false&&t[2]===0)
 const main=targets[0]?.[18]
 if(!main)return false
 // A scene's inactive reserve or temporary recall is not a defeated
 // opponent. The built-in eye encounter dismisses its invulnerable parts.
 if(main.scene==='scene_77')return main.state==='已击败'&&targets[0][2]===0
 if(!targets.every(t=>t[18]?.generation>0&&t[11]===false&&t[2]===0&&t[4]==='已击破'))return false
 const clocks=main.clocks||{}
 return !p.enemyBlueprint.program.events?.some(e=>e.on==='due'&&clocks[e.tag]>0&&e.actions?.some(a=>a.op==='appear'))
}
function defeatFrame(p,r,kind){
 // The native adapter already handles the duck boss and reviving pairs.
 if(kind==='catalog'||kind==='waves')return r.enemyDefeat?.frame??null
 let f=r.frames.length-1
 if(!cleared(r.frames[f],p,kind))return null
 while(f>0&&cleared(r.frames[f-1],p,kind))f--
 return f
}
// Limit this inference to a requested encounter analysis. It supplies
// the same terminal frame to the survival and victory reports.
function observe(ctx,r,force=false){
 if((!force&&!requested(ctx))||r.enemyDefeat)return r
 const kind=objective(ctx.plan)
 if(!kind)return r
 const frame=defeatFrame(ctx.plan,r,kind)
 if(frame==null)return r
 if(!force&&r===ctx.base)ctx.summary.baseline.defeatFrame=frame
 return {...r,enemyDefeat:{frame,seconds:frame/60}}
}
// Controls can continue for the requested duration after the final kill.
// Preserve those diagnostics without blaming them for the clear time.
function inputs(r,frame,limit){
 const before=[],after=[]
 const cutoff=frame??limit
 for(const a of r.why.actions){
  const origin={step:a.index>=0?a.index+1:null,cycle:a.cycle,slot:a.actor+1,key:a.key,state:a.state}
  const record=(from,to,code,reason)=>{
   if(!Number.isFinite(from))return
   const list=from>cutoff?after:before
   list.push({...origin,from,to,code,reason})
  }
  for(const w of a.waits||[]){
   if(w.to>w.from&&!['animation','entry','delay','swap','queue','action_interval'].includes(w.code))
    record(w.from,w.to,w.code,w.reason)
  }
  if(['expired','rejected','invalid'].includes(a.state))record(a.ended??a.requested,null,a.state,a.reason)
 }
 function compact(list){
  list.sort((a,b)=>a.from-b.from)
  return {count:list.length,first:list[0],energy:list.find(x=>x.code==='insufficient_energy'),
   skill:list.find(x=>x.code==='burst_cd'||x.code==='skill_cd')}
 }
 return {warnings:[...(r.warnings||[])],before:compact(before),after:compact(after)}
}
function inputLine(x){
 const step=x.step?(x.cycle>1?'第 '+x.cycle+' 轮':'')+'第 '+x.step+' 步':x.slot+' 号位'
 const span=x.to!=null?'–'+x.to:''
 return step+' F'+x.from+span+' '+x.reason+(x.state==='truncated'?'，截止时仍未执行':'')
}
function sample(p,r,kind){
 const frame=defeatFrame(p,r,kind),last=r.frames.at(-1),limit=r.frames.length-1
 const won=frame!=null&&frame<=limit
 const result={seed:p.fixedSeed,won,frame,seconds:won?seconds(frame):null,limit,
  lastHit:r.hits.findLast(h=>h[7]>0)?.[0]??null,truncated:r.why.actions.filter(x=>x.state==='truncated').length,
  inputs:inputs(r,frame,limit)}
 if(kind==='waves'){
  result.waves=waves.trace(p,r)
  result.finished=result.waves.filter(w=>w.defeated!=null).length
 }
 if(won)return result
 const next=result.waves?.find(w=>w.defeated==null)
 const fallen=new Set()
 for(const e of r.survivalEvents||[]){
  if(e.kind==='fall')fallen.add(e.slot)
  if(e.kind==='revive')fallen.delete(e.slot)
 }
 const allDown=last[7].length>0&&last[7].every((c,i)=>fallen.has(i+1)||c[15]?.['无法战斗']===1)
 const remaining=p.monster?.id===9?last[8].slice(0,1):last[8]
 result.remaining=round(remaining.reduce((n,t)=>n+(t[11]===false?0:Math.max(0,t[2]||0)),0))
 result.reason=allDown?'全队倒下':next&&next.arrival==null?'刷新前截止':
  result.remaining>0?'限时内未击破':'未确认全部目标击破'
 if(next){
  result.nextWave=next.slot
  result.nextHP=next.remaining
  const timer=last[8][0][18]?.clocks?.['next_'+next.slot]
  if(timer>0)result.refreshIn=timer
 }
 return result
}
function distribution(list){
 const times=list.filter(x=>x.won).map(x=>x.frame).sort((a,b)=>a-b)
 const n=times.length
 return {samples:list.length,passed:n,rate:list.length?round(n/list.length*100):null,
  min:n?times[0]:null,median:n?(times[(n-1)>>1]+times[n>>1])/2:null,max:n?times[n-1]:null,
  mean:n?round(times.reduce((a,b)=>a+b,0)/n):null,
  failed:list.filter(x=>!x.won).map(({seed,reason,remaining,nextWave,nextHP,refreshIn})=>({seed,reason,remaining,nextWave,nextHP,refreshIn}))}
}
function format(stats){
 const {passed,samples,rate,min,median,max}=stats
 return '通关 '+passed+'/'+samples+'（'+rate+'%）'+
  (!passed?'':passed===1?'，用时 '+seconds(min)+' 秒':'，成功样本最快 / 中位 / 最慢 '+[min,median,max].map(seconds).join(' / ')+' 秒')
}
function failure(x){
 return '种子 '+x.seed+' '+x.reason+(x.nextWave?'，第 '+x.nextWave+' 波':'')+
  (x.refreshIn?'还需 '+x.refreshIn+' 帧刷新':x.remaining?'剩余生命 '+x.remaining:'')+
  (x.truncated?'，时限截断 '+x.truncated+' 条动作':'')
}
function detail(first,stats){
 const text=['首种子 '+first.seed+'，截止 F'+first.limit+'。'+format(stats)+'。']
 if(first.waves)for(const w of first.waves){
  const line='第 '+w.slot+' 波（'+w.x+', '+w.y+'）'
  if(w.arrival==null){text.push(line+'尚未登场。');continue}
  text.push(line+'F'+w.arrival+' 登场，'+(w.firstHit!=null?'F'+w.firstHit+' 首次扣血':'未受伤')+
   (w.defeated!=null?'，F'+w.defeated+' 击破。':'，剩余生命 '+w.remaining+'。')+
   (w.lateHits?'有 '+w.lateHits+' 次伤害源于登场前的动作，首次为 F'+w.firstLate.frame+'「'+w.firstLate.name+'」。':'')+
   (w.particles?'击破产球 '+w.particles+'，'+(w.pickedUp?'F'+w.pickupFrame+' 由 '+w.receiver+' 号位在场拾取。':'截止前未拾取。'):''))
  if(w.slot>1)text.push('登场帧末各队员生命 '+w.entry.hp.map(round).join(' / ')+'，能量 '+w.entry.energy.map(round).join(' / ')+'。')
 }
 return text
}
function inputDetail(x){
 const {warnings,before,after}=x.inputs
 function list(label,data){
  if(!data.count)return ''
  const examples=[...new Set([data.first,data.energy,data.skill].filter(Boolean))].map(inputLine)
  return label+' '+data.count+' 处，'+examples.join('。')+'。'
 }
 return list(x.won?'通关前开始的受阻记录':'限时内受阻记录',before)+
  list('通关后才开始的受阻记录',after)+(warnings.length?'模拟提示 '+warnings.join('、')+'。':'')
}
// Each seed gets exactly one continuous run of a mode. Reuse its existing
// first sample. Secondary runs are reduced immediately, not kept in memory.
function collect(ctx,row,report,p){
 if(!requested(ctx))return
 const kind=objective(p)
 if(!kind)return
 const {summary,options,progress,run}=ctx
 const seeds=seedList(p.fixedSeed,options.samples)
 const selected=summary.encounter.mode==='legacy'?'auto':summary.encounter.mode
 const keepWalk=selected===row.mode&&walk.requested(options.goal)&&require('./interactive.cjs').active(p)
 const trials=[sample(p,report,kind)]
 for(const fixedSeed of seeds.slice(1)){
  progress({stage:row.action+' · 通关复测',done:trials.length,limit:seeds.length})
  const other={...p,fixedSeed}
  const result=run(other)
  const trial=sample(other,result,kind)
  trials.push(trial)
  if(keepWalk)walk.remember(row,fixedSeed,result,trial.frame)
 }
 const first=trials[0],stats=distribution(trials)
 const labels={waves:'连续波次',catalog:'图鉴击破',scene:'遭遇清场',targets:'目标击破'}
 const extras=detail(first,stats)
 for(const x of trials)extras.push((x.won?'种子 '+x.seed+' 通关 F'+x.frame+'，'+x.seconds+' 秒。':failure(x)+'。')+inputDetail(x))
 row.seed=first.seed
 row.clearance={criterion:labels[kind],seeds,...stats,trials}
 row.defeatFrame=first.frame
 row.status=stats.passed+'/'+stats.samples+' 通关'
 row.detail=format(stats)+'，首种子 '+first.seed+'，'+row.detail
 row.survival.text=extras.join('\n')+'\n'+row.survival.text
 const info=summary.encounter
 info.clearance??={}
 info.clearance[row.mode]={...stats,seeds}
 if(summary.conditions.waves)row.eligible=true
}
function hint(x){
 if(!x?.nextWave)return ''
 const previous=x.waves[x.nextWave-2],next=x.waves[x.nextWave-1]
 if(x.refreshIn){
  if(x.refreshIn>previous.defeated-previous.arrival)return '即使上一波在登场帧击破也来不及刷新，请核对限时和间隔。'
  return '若刷新间隔保持不变，上一波至少要提前 '+x.refreshIn+' 帧击破才能让下一波在截止前登场。'
 }
 if(x.reason==='全队倒下')return '请先检查倒下前的受击和治疗记录。'
 if(next.firstHit==null)return '第 '+x.nextWave+' 波从 F'+next.arrival+' 起未受到伤害，请核对出生点、触达范围和动作时刻。'
 if(x.lastHit!=null&&x.lastHit<x.limit)return '请从最后一次扣血 F'+x.lastHit+' 起检查剩余 '+(x.limit-x.lastHit)+' 帧的动作和命中。'
 return ''
}
function explain(ctx,focus){
 if(!requested(ctx))return
 const {summary,plan}=ctx
 const c=focus.clearance
 if(!c){
  summary.notes.push('当前目标没有可核对的通关判定。无限生命木桩可改用“两波木桩，每波 2 万血，间隔 30 帧，通关率”。')
  return
 }
 const label=summary.encounter.name
 const course=waves.isCourse(plan)
 const failed=c.trials.find(x=>!x.won)
 const note=failed?failure(failed)+'。':''
 const line=label+'，'+(course?'':focus.action+'，')+format(c)+'。'+note+hint(failed)
 if(course){
  summary.advice=line
  if(summary.conditions.waves)summary.notes.push('可另存首种子 '+focus.seed+' 的关卡副本，包含原排轴和上述木桩。')
 }else{
  const other=ctx.rows.filter(r=>r!==focus&&r.clearance).map(r=>r.action+'，'+format(r.clearance)+'。').join('')
  const original=summary.advice.replace(label+'，','').replace('只列当前样本','只复测当前模式')
  summary.advice=line+other+(other&&c.samples>1?'首种子 '+focus.seed+' 下，':'')+original
 }
 if(c.samples>1)summary.notes.push((ctx.rows.length>1?'各模式复用相同种子。':'')+'通关时间只统计成功样本，通关率只描述本轮 '+c.samples+' 个种子。'+
  (ctx.rows.some(r=>r.survival?.walk?.tried)?'走位逐种子核对，其他受击和冲刺数据取首种子。':'其余实战数据取首种子。'))
 const {before,after}=c.trials[0].inputs
 if(before.energy||after.energy)summary.notes.push('首种子'+(before.energy?'遇到充能等待，':'仅在通关后遇到充能等待，')+
  inputLine(before.energy||after.energy)+'。通关仅按击破判定，完整排轴的执行状态另见输入记录。')
}
module.exports={collect,explain,distribution,sample,objective,observe,seedList}
