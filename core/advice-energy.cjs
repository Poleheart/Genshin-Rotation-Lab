'use strict'
const ev=require('./energy-evidence.cjs')
const validation=require('./energy-validation.cjs')
const {runTrials}=require('./energy-trials.cjs')
const round=n=>Math.round(n*100)/100
const signed=n=>(n>0?'+':'')+n
const dpsChange=n=>n?'平均 DPS 变化 '+signed(n)+'。':'平均 DPS 不变。'
const tradeoff=t=>t?.lowerSamples?'其中 '+t.lowerSamples+' 组 DPS 下降，最差一组 '+t.worstDelta+'。':''
const count=(items,predicate)=>items.filter(predicate).length
function requested(goal){
 const text=goal.replace(/(?:零|0)\s*(?:初始|起始|开局)?能量/g,'')
 return /充能|卡[大Q]|等球|缺球|产球|接球|回能|缺(?:多少|几[点格])?(?:元素)?能量|(?:元素)?能量(?:诊断|缺口|够|不够|不足|差|卡|还差|循环|来源|攒|满|为什么)|(?:爆发|大招|\bQ\b).{0,9}(?:放不|开不|没放|没开|不出|开得|卡住|循环|冷却|被卡|够不够)|(?:开不出|放不出|没放出|没开出|卡住|卡了).{0,5}(?:大招|爆发|\bQ\b)|energy|recharge/i.test(text)
}
function configure(o,s){
 const goal=o.goal
 o.lower=/充能.{0,8}(?:余量|富余|溢出|过高|太高|少带|减|省|降|压低|下调)|(?:减|省|降|压低|下调|少堆|少带|少要).{0,7}充能/.test(goal)
 const zh='〇一二三四五六七八九十'
 const val=m=>!m?undefined:/^\d+$/.test(m[1])?Number(m[1]):zh.indexOf(m[1])
 if(s.cycle==null)o.cycle=val(/第\s*(\d+|[一二三四五六七八九十])\s*轮/.exec(goal))
 if(s.slot==null)o.slot=val(/(\d+|[一二三四])\s*号位/.exec(goal))
 if(s.repeat==null)o.repeat=val(/步(?:的)?\s*第\s*(\d+|[一二三四五六七八九十])\s*次/.exec(goal))
}
function prepare(plan,summary){
 if(!plan.ignore)return plan
 summary.conditions.checkEnergy=true
 summary.notes.push('原方案忽略爆发能量，本次仅在副本开启能量检查。')
 return {...plan,ignore:false}
}
function where(x,plan){
 return ((x.zone===1&&plan.cycles>1)?'第 '+x.cycle+' 轮':'')+'第 '+(x.index+1)+' 步'+
  (plan.steps[x.index].times>1?'第 '+x.repeat+' 次':'')
}
function status(x){
 if(!x)return '未轮到'
 if(x.blocked&&!x.ordinary)return x.custom?'蓝图条件':'专属资源'
 if(x.cdMasked)return x.cast?'等冷却':'冷却未放'
 if(x.shortage&&(x.cast||x.energyFailure))return x.cast?'等能量':'缺能未放'
 if(x.cdFrames)return x.cast?'等冷却':'冷却未放'
 if(!x.cast)return x.state==='expired'?'输入过期':'未施放'
 if(x.interrupted)return '出手后中断'
 if(x.waived)return '免能量'
 return '已施放'
}
function amount(x){return x>0&&x<.01?(x<.00001?'<0.00001':+x.toFixed(5)):round(x)}
function reading(x){
 const value=x.gap>0&&round(x.value)===round(x.cost)?(+x.value.toFixed(5)===x.cost?'<'+x.cost:+x.value.toFixed(5)):amount(x.value)
 return value+' / '+amount(x.cost)+(x.gap>0?'，差 '+amount(x.gap)+' 点':'')
}
function describe(x){
 let text='F'+x.frame+' '
 if(x.custom)text+='按蓝图判定，未套用默认消耗。'
 else if(x.waived)text+='本次免能量检查。'
 else if(x.value!=null)text+=x.resource+' '+reading(x)+'。'
 if(x.shortage&&x.cooldown>0)text+='此时冷却还剩 '+x.cooldown+' 帧。'
 if(x.energyFrames)text+=(x.ordinary?'缺能':x.custom?'蓝图条件受限':x.resource+'不足')+' '+x.energyFrames+' 帧。'
 if(x.cdFrames)text+=(x.cdMasked?'F'+x.endFrame+' 已回满，再等冷却 ':'另等冷却 ')+x.cdFrames+' 帧。'
 if(x.cast)text+=(x.start!==x.frame?'F'+x.start+' ':'')+'已施放。'
 else{
  if(x.endFrame>x.frame&&x.endGap>0)text+='到 F'+x.endFrame+' 仍差 '+amount(x.endGap)+' 点。'
  text+=x.state==='expired'?'输入已过期。':x.state==='truncated'?'模拟结束仍未施放。':(x.stateReason||'未施放')+'。'
 }
 return text
}
function receipts(x){
 const a=x.endIncome
 if(!a)return ''
 const tail=a.last?'最近一次是 F'+a.last.frame+' '+a.last.source+'，实收 '+amount(a.last.amount)+' 点。':''
 return (a.from?'自 F'+a.from+' 扣能后':'自开局')+'，前台接球 '+amount(a.active)+'，后台接球 '+amount(a.off)+
  '，其他回能 '+amount(a.other)+(a.overflow?'，溢出 '+amount(a.overflow):'')+(a.spent?'，额外消耗 '+amount(a.spent):'')+'。'+tail
}

function severity(x){
 if(!x)return 5
 if(!x.cast)return x.energyFailure?0:1
 return x.shortage?2:x.blocked||x.cdFrames||x.interrupted?3:4
}
function burstRow(plan,scope,bases,entry){
 const samples=bases.map(b=>b.bursts.get(ev.id(entry))),list=samples.filter(Boolean)
 const x=list.sort((a,b)=>severity(a)-severity(b)||b.energyFrames-a.energyFrames||b.cdFrames-a.cdFrames)[0]
 const missed=samples.findIndex(a=>!a),stop=bases[missed]?.stop
 const detail=x?describe(x):stop?'第 '+stop.step+' 步受阻（'+stop.reason+'），尚未请求本次爆发。':'模拟结束前没有收到本次爆发请求。'
 const confirmed=count(list,y=>y.cast),lacks=count(list,y=>y.shortage)
 const reasons=samples.map((v,i)=>({seed:bases[i].seed,state:v?.state??'unrequested',
  start:v?.start??null,frame:v?.frame,energyFrames:v?.energyFrames,cdFrames:v?.cdFrames,
  value:v?.value,cost:v?.cost,gap:v?.gap,resource:v?.resource,status:status(v)}))
 const label=x?'施放 '+confirmed+'/'+bases.length+' 组'+(lacks?' · 缺能 '+lacks+' 组':''):'未请求 '+bases.length+' 组'
 const selected=x?{seed:bases[samples.indexOf(x)].seed,frame:x.frame,resource:x.resource,value:x.value,cost:x.cost,gap:x.gap,
  income:x.endIncome,ordinary:x.ordinary,waived:x.waived,custom:x.custom,cdMasked:x.cdMasked,endFrame:x.endFrame,endGap:x.endGap,cdFrames:x.cdFrames,cooldown:x.cooldown,
  energyFrames:x.energyFrames,requested:x.requested,start:x.start,state:x.state}:null
 const hint=x?.cast&&x.shortage&&x.income.per100===0&&x.endIncome.particle>0?'判定前还没接到球。可尝试更早产球或调整接球顺序。':
  x?.shortage&&x.cooldown>0?'判定时冷却也没结束，不能把全部缺能帧数当成可节省时间。':''
 return {kind:'energy',step:entry.index+1,cycle:entry.cycle,repeat:entry.repeat,slot:entry.actor+1,
  action:scope.names[entry.actor]+' · 爆发'+(plan.steps[entry.index].times>1?' #'+entry.repeat:''),
  basis:label,status:status(x),detail,explanation:(x?receipts(x):'')+hint,
  samples:reasons,observed:selected,eligible:false}
}
function infoTrial(g,t,scope){
 const first=t.pairs.find(p=>p.first),c=first?.first
 const note=c?'种子 '+first.seed+' 第 '+c.step+' 步'+(c.cycle>1?' 第 '+c.cycle+' 轮':'')+'，'+
  (c.before==null?'未放':'F'+c.before)+' → '+(c.after==null?'未放':'F'+c.after)+'。'+
  (c.gap>0?'F'+c.frame+' 能量 '+reading(c)+'。':''):''
 const delta=dpsChange(t.deltaDps)
 const result=g.lower?(t.passed?'原有爆发没有推迟。':''):
  (t.restored?'补放 '+t.restored+' 次。':'')+(t.earlier?'提前 '+t.earlier+' 次。':'')+
  (t.waiting&&t.passed?'仍有 '+t.waiting+' 次等能量。':'')
 const risk=t.risks.length?t.risks.join('、')+'。':t.unresolved?t.unresolved+' 次仍未放出。':''
 const trade=t.next?'新推进至第 '+t.next.step+' 步时，仍有未放出的爆发。':''
 const ok=g.best===t
 return {kind:'energy',trial:true,slot:g.actor+1,step:c?.step,cycle:c?.cycle,repeat:c?.repeat,points:t.points,
  action:scope.names[g.actor]+' · 充能 '+signed(t.points),basis:g.er+'% → '+t.panel+'%',
  status:t.passed&&t.lowerSamples?'掉伤风险':ok?(t.next?'局部改善':g.lower?'可试降':'可试加'):t.passed?'通过':t.risks.length?'有代价':t.unresolved?'仍未放':'未提前',
  detail:risk+result+trade+delta+tradeoff(t),explanation:note+'每次只改一人的充能百分点，未计入实际换装会损失的词条。',
  panel:t.panel,deltaDps:t.deltaDps,lowerSamples:t.lowerSamples,worstDelta:t.worstDelta,restored:t.restored,earlier:t.earlier,waiting:t.waiting,risks:t.risks,next:t.next,
  pairs:t.pairs,passed:t.passed,preferred:ok,eligible:false}
}
function recommendation(g,scope){
 const n=scope.names[g.actor],b=g.best
 if(g.skip)return n+'，'+g.skip
 if(!b)return g.tests.length?n+'，已试档位中没有找到'+(g.lower?'能保住原轴时点的降充能方案。':'兼顾原动作的改善方案。'):
  (g.more?n+'，预算不足，尚未试算。':'')
 return n+' 充能 '+g.er+'% → '+b.panel+'%（'+signed(b.points)+' 个百分点）'+
  (g.lower?'，原有爆发均未推迟。':'，'+[b.restored?'补放 '+b.restored+' 次':'',b.earlier?'提前 '+b.earlier+' 次':'',
  b.waiting?'仍有 '+b.waiting+' 次等能量':''].filter(Boolean).join('，')+'。')+
  (b.lowerSamples?dpsChange(b.deltaDps)+tradeoff(b):'')+
  (b.next?'下一处未施放在第 '+b.next.step+' 步。':'')
}

function analyze(ctx){
 const {plan,options:o,summary:s,api,rows,progress,run}=ctx
 const scope=ev.scope(plan,o,api)
 const seeds=Array.from({length:o.samples},(_,i)=>(plan.fixedSeed-1+i*104729)%4294967295+1)
 const bases=seeds.map((fixedSeed,i)=>{
  if(i)progress({stage:'核对爆发',done:i,limit:seeds.length*(o.budget+1)})
  return ev.read(plan,i?run({...plan,fixedSeed}):ctx.base,scope,fixedSeed)
 })
 const total=scope.planned.reduce((a,b)=>a+b,0)*seeds.length
 const list=bases.flatMap(b=>[...b.bursts.values()].filter(x=>scope.selected(x)))
 const missed=total-list.length,failed=count(list,x=>!x.cast),lacks=count(list,x=>x.shortage)
 const affected=list.filter(x=>x.shortage||!x.cast||x.cdFrames||x.blocked||x.interrupted)
 const e=s.energy={seeds,lower:o.lower,baseDps:round(bases.reduce((n,b)=>n+b.dps,0)/bases.length),
  planned:total,requested:list.length,cast:list.length-failed,unrequested:missed,failed,
  shortages:lacks,noEnergy:count(list,x=>x.energyFailure),cooldowns:count(list,x=>x.cdFrames>0),
  energyFrames:list.reduce((n,x)=>n+(x.shortage?x.energyFrames:0),0),
  special:count(list,x=>x.blocked&&!x.ordinary),candidates:0,team:[],
  unplanned:scope.slots.filter(i=>!scope.planned[i]).map(i=>({slot:i+1,name:scope.names[i],level:plan.team[i].level}))}
 if(!total){
  s.advice=plan.steps.some(a=>a.key==='burst')?'所选范围内没有元素爆发，请检查步骤、队员或轮次。':'当前排轴没有元素爆发，请先添加大招。'
  return
 }
 const {groups,tested,joint}=runTrials(ctx,bases,scope,seeds)
 e.candidates=tested
 for(const g of groups){
  const checks=list.filter(x=>x.actor===g.actor)
  e.team.push({slot:g.actor+1,name:scope.names[g.actor],level:plan.team[g.actor].level,initialER:g.er,planned:scope.planned[g.actor]*seeds.length,
   requested:checks.length,cast:count(checks,x=>x.cast),shortages:count(checks,x=>x.shortage),noEnergy:g.lost,
   tested:g.tests.map(t=>t.points),points:g.best?.points,trialER:g.best?.panel,
   deltaDps:g.best?.deltaDps,lowerSamples:g.best?.lowerSamples,worstDelta:g.best?.worstDelta,advice:recommendation(g,scope)})
 }
 const selected=new Map()
 for(const x of list){
  const k=ev.id(x)
  if(!selected.has(k)||severity(x)<severity(selected.get(k)))selected.set(k,x)
 }
 const ordered=[...selected.values()].sort((a,b)=>severity(a)-severity(b)||ev.order(a,b))
 const detailLimit=128
 if(missed&&ordered.length<detailLimit)for(const x of scope.expected()){
  if(!selected.has(ev.id(x)))ordered.push(x)
  if(ordered.length>=detailLimit)break
 }
 const bursts=ordered.slice(0,detailLimit).map(x=>burstRow(plan,scope,bases,x))
 const tests=groups.flatMap(g=>g.tests.map(t=>infoTrial(g,t,scope)))
 const key=bursts.filter(x=>!['已施放','免能量','未轮到'].includes(x.status))
 let jointAdvice=''
 if(joint){
  e.joint=joint
  jointAdvice=joint.changes.length+' 人同时下调，'+(joint.passed?'原有爆发均未推迟。':
   '未通过复测，'+(joint.risks[0]??'仍有后续爆发未施放')+'。')+dpsChange(joint.deltaDps)+tradeoff(joint)
  rows.push({kind:'energy',trial:true,joint:true,action:'同时试降 '+joint.changes.length+' 人',basis:seeds.length+' 组配对复算',
   status:joint.passed?(joint.lowerSamples?'掉伤风险':'一起通过'):'勿合用',detail:jointAdvice,
   passed:joint.passed,lowerSamples:joint.lowerSamples,worstDelta:joint.worstDelta,deltaDps:joint.deltaDps,
   explanation:joint.changes.map(c=>c.name+' '+c.points+' 个百分点').join('，')+'。',pairs:joint.pairs,eligible:false})
 }else if(groups.filter(g=>g.best).length>1){
  s.notes.push('未同时复测，不能将多个队员的单项结果直接合用。')
 }
 rows.push(...key,...tests.filter(x=>x.preferred),...bursts.filter(x=>!key.includes(x)),...tests.filter(x=>!x.preferred))
 const problem=affected.sort((a,b)=>severity(a)-severity(b)||ev.order(a,b))[0]
 const headline=problem?.shortage&&!problem.cdMasked&&(problem.cast||problem.energyFailure)?(problem.cast?'等能量后放出':'缺能未放出')+
  '，判定时差 '+amount(problem.gap)+' 点'+(problem.endGap>0&&amount(problem.endGap)!==amount(problem.gap)?'，最后差 '+amount(problem.endGap)+' 点':''):
  problem?status(problem):''
 const caption=problem?scope.names[problem.actor]+' '+where(problem,plan)+headline+'。':
  missed?bursts.find(x=>x.status==='未轮到')?.detail||'部分爆发尚未轮到。':'已请求的爆发都成功施放，未发现缺能或冷却等待。'
 const advice=e.team.slice().sort((a,b)=>Number(b.slot===problem?.actor+1)-Number(a.slot===problem?.actor+1)).map(x=>x.advice).filter(Boolean)
 s.advice=jointAdvice||caption+(advice[0]??'')
 if(jointAdvice&&problem)s.notes.push(caption)
 s.notes.push(...advice.slice(jointAdvice?0:1))
 s.notes.unshift(seeds.length+' 组共 '+total+' 次计划爆发，施放 '+e.cast+' 次，缺能未放 '+e.noEnergy+' 次，未轮到 '+missed+' 次。')
 if(e.unplanned.length)s.notes.push(e.unplanned.map(m=>m.name).join('、')+'在所选范围没有爆发，不估算充能。')
 if(tested)s.notes.push('只改充能，未扣其他词条。结果仅代表已测档位和种子，换装后需复核。')
 validation.verify(ctx,scope,e)
 if(e.validation){
  const label=validation.describe(e.validation)
  if(!e.validation.passed||e.validation.lowerSamples){
   s.notes.unshift('选档时的结果。'+s.advice)
   s.advice=label
  }else s.advice+=label
  if(e.validation.tested)s.notes.push('固定已选档位，用未参与选档的种子分别重跑原轴与降档。仅对已测条件有效。')
 }
 if(scope.planned.some((n,i)=>n&&plan.team[i].energy===-1))s.notes.push('部分队员默认满能开局，检查续航时建议多排一轮。')
 if(bursts.length<total/seeds.length)s.notes.push('明细优先展示前 '+detailLimit+' 条问题与施放记录，统计覆盖全部所选爆发。')
 if(seeds.length===1)s.notes.push('只核对了一个种子，建议多组复测。')
}
module.exports={requested,configure,prepare,analyze,validationGoal:validation.validationGoal}
