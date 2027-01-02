'use strict'
const plans=require('./advice-pairs.cjs')
const energy=require('./advice-energy.cjs')
const {runTiming}=require('./advice-timing.cjs')
const {runDamage,runEncounter,facts}=require('./advice-comparison.cjs')
function check(test,message){if(!test)throw Error(message)}
function number(n,low,high,title){
 check(Number.isSafeInteger(n)&&n>=low&&n<=high,title+' 应在 '+low+' 至 '+high+' 之间')
 return n
}
function classify(goal,events){
 if(events||/录像|录屏|视频|校准|复刻|footage|video/i.test(goal))return 'video'
 if(require('./encounter-walk.cjs').requested(goal)||/生存|受击|受控|倒下|复苏|复起|治疗|护盾|被冻|敌人打断|怪物打断|通关|过关|清场|多波|换波|[一二两三四五六七八九十\d]\s*波/.test(goal))return 'encounter'
 if(energy.requested(goal))return 'energy'
 if(require('./advice-window.cjs').requested(goal))return 'timing'
 if(/丢招|漏招|容错|输入|接招|首枪|断招|会断|中断|后摇|衔接|断轴|手感|断普攻|普[攻击工].{0,5}断|timing|margin/i.test(goal))return 'timing'
 if(/实战|自主|怪物|敌人|首领|击破|生存|受击|受控|命中范围|破盾|机关|机制|锚定|出击鸭|boss|encounter/i.test(goal))return 'encounter'
 if(plans.requested(goal))return 'damage'
 if(/dps|掉伤|伤害|总伤|秒伤/i.test(goal))return 'damage'
 if(/闪避|僵直|帧|打断|稳定|稳不稳|裁灭|特殊\s*E/i.test(goal))return 'timing'
 return 'damage'
}
function readTarget(goal){
 // Only absolute targets with an explicit unit or metric. "提高 10%" and
 // "少了 2 万 DPS" are changes, not a request to reach an absolute value.
 const subject='(dps|秒伤|总伤害?)',amount='([0-9]+(?:[.,][0-9]+)*)\\s*(亿|万|[wWkK千])?'
 const want='(?:目标(?:是|为)?|达到|提到|做到|提高到|到达|至少|上到|超过|打到|打出|冲到|到|为|≥|>=|=)'
 const after=new RegExp(subject+'\\s*'+want+'?\\s*'+amount,'i').exec(goal)
 const before=new RegExp('(?:^|'+want+')\\s*'+amount+'\\s*'+subject,'i').exec(goal)
 if(!after&&!before)return
 const [,metric,num,unit]=after||[null,before[3],before[1],before[2]]
 const match=after||before
 if(/^\s*[%％秒帧步组次]/.test(goal.slice(match.index+match[0].length)))return
 const value=Number(num.replaceAll(',',''))*({亿:1e8,万:1e4,w:1e4,W:1e4,k:1e3,K:1e3,千:1e3}[unit]||1)
 check(value>0&&value<=1e13&&Number.isFinite(value),'请核对伤害目标的数值与单位')
 return {metric:metric.startsWith('总')?'damage':'dps',value}
}
function targetAdvice(ctx){
 const {summary:s,options:o,rows}=ctx
 const t=o.target
 if(!t)return
 const dps=t.metric==='dps',label=dps?'DPS':'总伤'
 const comparison=s.comparison
 const base=comparison?(dps?comparison.baseDps:comparison.baseDamage):s.baseline[t.metric]
 const best=rows.find(r=>r.eligible&&r[t.metric]>base)
 const top=best?.[t.metric]??base
 const gap=x=>Math.max(0,Math.round((t.value-x)*100)/100)
 s.target={...t,baseline:base,remaining:gap(base),best:top,bestRemaining:gap(top),step:best?.step??null}
 if(best?.changes)s.target.steps=best.changes.map(c=>c.step)
 if(best&&best.reached!=null){
  s.target.reached=best.reached;s.target.samples=o.samples
  s.notes.push('推荐候选在 '+best.reached+' / '+o.samples+' 组达到目标。')
 }
 s.advice=label+' 目标 '+t.value+'，基线 '+base+(gap(base)>0?'，还差 '+gap(base):'，本次已达到')+'。'+
  (best&&gap(base)>0?(gap(top)?'当前候选还差 '+gap(top):'候选均值可达到目标')+'。':'')+s.advice
}
function prepareConditions(p,o,api,s){
 const plan={...p,iterations:1,fixedSeed:o.seed}
 if(o.focus==='video')return plan
 const notes=s.notes,goal=o.goal
 const zero=/(?:零|\b0)\s*(?:初始|起始|开局)?能量/.test(goal)&&!/(?:非|不要|不用)(?:零|0)能量/.test(goal)
 if(zero&&(plan.ignore||plan.team.some(m=>m.energy!==0))){
  plan.ignore=false;plan.team=p.team.map(m=>({...m,energy:0}))
  s.conditions.zeroEnergy=true
  notes.push('本次副本按全队零初始能量、检查爆发能量限制复算。')
 }
 const sec=goal.match(/(?:模拟|时长|全程|限时|时限)\s*(\d+)\s*秒|(\d+)\s*秒(?:内|轴|输出|循环|模拟|的?总伤)/)
 if(sec){
  const duration=number(+(sec[1]||sec[2]),5,600,'目标时长')
  if(duration!==p.duration){
   plan.duration=duration;s.conditions.duration=duration
   notes.push('仅将本次副本的时长从 '+p.duration+' 秒改为 '+duration+' 秒。')
  }
 }
 if(o.focus==='encounter'){
  const matches=api.enemies.map((e,i)=>({name:e.name,id:i})).filter(e=>goal.includes(e.name)&&e.name.length>2)
  const bosses=matches.filter(e=>!matches.some(b=>b!==e&&b.name.includes(e.name)))
  check(bosses.length<=1,'对照一次只模拟一个敌人，请分别指定首领')
  const id=bosses[0]?.id??p.monster?.id
  const raw=goal.match(/(?:N\d+|W\d+|无畏|幽境·?绝境|绝境|世界等级\s*9)/i)?.[0]?.toUpperCase()
  const tier=raw==='无畏'?'N5':raw?.includes('绝境')?'N6':raw?.includes('世界')?'W9':raw
  if(tier)check(['N5','N6','W9'].includes(tier)&&id!=null,'请指定图鉴敌人和已支持的难度 N5、N6 或 W9')
  if(id!=null&&(id!==p.monster?.id||tier&&tier!==p.monster?.difficulty)){
   // chooseMonster also resets placement and graph data, so detach every nested field.
   const alt=structuredClone(plan)
   api.chooseMonster(alt,id,tier)
   check(!tier||alt.monster.difficulty===tier,'该图鉴敌人不支持指定难度')
   s.conditions.enemy={id,name:api.enemies[id].name,difficulty:alt.monster.difficulty}
   notes.push('试算副本采用图鉴 '+api.enemies[id].name+' '+alt.monster.difficulty+'，使用图鉴的生命、抗性和目标设置。')
   return alt
  }
 }
 return plan
}
function parse(p,s,recording=false){
 check(s&&typeof s==='object'&&!Array.isArray(s),'缺少分析设置')
 const goal=typeof s.goal==='string'?s.goal.trim():''
 check(goal&&goal.length<=300,'请用 1 至 300 字描述分析目标')
 // A user-selected recording is revision-bound. Route a question about a
 // visible failed attempt to it, without hijacking a normal timing/DPS job.
 const visible=recording&&/裁灭|特殊\s*E|解封/i.test(goal)&&
  /图标|回显|解封|可见出手|没打|没放|没出|放不出|打不出|按早/.test(goal)&&
  !/容错|试算|模拟|优化|提前\d|推迟|偏移|DPS|伤害|通关|实战环境|怪物/i.test(goal)
 const delay=require('./video-delay.cjs')
 // A named video task may override the saved selection for this run only.
 // A timing/DPS question about the live editor must keep its original scope.
 const selected=recording&&(require('./video-fit-trial.cjs').requested(goal)||require('./video-wait-sequence.cjs').requested(goal)||
  /校时版|从首招(?:开始|起)?(?:复算|计算)?\s*\d+\s*秒/.test(goal)||
  /顺序版/.test(goal)&&!/当前轴|编辑器/.test(goal)&&require('./video-paired-damage.cjs').requested(goal)||
  require('./video-clock.cjs').wantsBattle(goal)||delay.requested(goal)&&
  !s.offsets&&!/\d\s*帧|容错|偏移|DPS|伤害|当前轴|编辑器|实战|怪物/i.test(goal))
 const focus=!s.focus||s.focus==='auto'?classify(goal,s.events||visible||selected):s.focus
 check(['damage','timing','energy','encounter','video'].includes(focus),'未知分析方向')
 const explicitStep=goal.match(/第\s*(\d+)\s*步/)
 const prefix=goal.match(/前\s*(\d+)\s*步/)
 const paired=focus==='damage'&&plans.requested(goal)
 const selectedSteps=paired?plans.steps(goal):undefined
 const step=s.step??(!selectedSteps&&explicitStep?+explicitStep[1]:undefined)
 if(selectedSteps)check(step==null&&selectedSteps.length>=2,'组合试排需要不同步骤，请勿再指定单步')
 const endStep=s.endStep??(prefix?+prefix[1]:undefined)
 const validation=focus==='video'?require('./video-wait-sequence.cjs').expansion(goal):
  focus==='energy'?energy.validationGoal(goal):null
 const samples=/(\d+|[一二三四五])\s*组(?:种子|样本|复测|对照)/.exec(validation?.selection??goal)?.[1]
 const count=samples==null?undefined:/^\d+$/.test(samples)?Number(samples):'〇一二三四五'.indexOf(samples)
 const tries=paired||focus==='energy'?3:focus==='encounter'&&(/通关率|过关率/.test(goal)||require('./encounter-walk.cjs').requested(goal))?3:1
 const o={goal,focus,seed:number(s.seed??p.fixedSeed??74581,1,4294967295,'种子'),
  budget:number(s.budget??(focus==='video'&&count!=null?number(count,1,32,'录像复测种子数'):undefined)??(focus==='energy'?9:focus==='timing'||focus==='video'?8:6),1,96,'试算预算'),
  samples:number(s.samples??(['damage','energy','encounter'].includes(focus)?s.damageSamples??count??tries:1),1,5,'复测种子数'),pacing:s.pacing??'auto',
  shiftMode:s.shiftMode??'both',offsets:s.offsets??[-1,1,-3,3],events:s.events,reference:s.reference}
 if(validation?.expand)o.expand=true
 if(s.reference!=null)check(focus==='video'&&typeof s.reference==='boolean','录像参照开关只用于录像还原')
 if(s.videoDuration!=null){
  check(focus==='video','录像复算时长只用于录像还原')
  o.videoDuration=number(s.videoDuration,5,600,'录像复算时长')
 }else if(focus==='video'){
  // "第 20 秒" or "120 秒的录像" can be descriptive. Require an
  // explicit replay length, not merely a number anywhere in the goal.
  const length=goal.match(/(?:^|[，。；、\s]|录像|视频|录屏)(?:复算时长|模拟时长|还原时长|从首招(?:开始|起)?(?:复算|计算)?|只复算前|仅复算前)\s*(\d+)\s*秒/)
  if(length)o.videoDuration=number(+length[1],5,600,'录像复算时长')
 }
 if(s.validationEvents!=null){
  check(focus==='video'&&s.events?.length,'复验记录需要同时提供主录像观察')
  o.validationEvents=s.validationEvents
 }
 if(s.timerRuns!=null||s.validationTimerRuns!=null){
  check(focus==='video'&&s.events?.length&&(s.validationTimerRuns==null||s.validationEvents?.length),'倒计时需随对应录像记录提供')
  o.timerRuns=s.timerRuns
  o.validationTimerRuns=s.validationTimerRuns
 }
 if(s.damageTotals!=null){
  check(focus==='video'&&s.events?.length,'木桩累计伤害需随主录像记录提供')
  o.damageTotals=s.damageTotals
 }
 if(focus==='damage')o.target=readTarget(goal)
 if(!['damage','energy','encounter'].includes(focus))check(o.samples===1,'只有 DPS 候选、充能诊断和实战对照支持多种子')
 check(['both','single','tail'].includes(o.shiftMode),'请选择单键、整段或两者')
 check(['original','short','relaxed','measured','auto'].includes(o.pacing),'未知时序方案')
 require('./advice-window.cjs').configure(o,s)
 check(Array.isArray(o.offsets)&&o.offsets.length>=1&&o.offsets.length<=(o.continuous&&s.offsets==null?120:20)&&new Set(o.offsets).size===o.offsets.length&&
  o.offsets.every(x=>Number.isInteger(x)&&x!==0&&Math.abs(x)<=60),'偏移量应为不重复的非零整数，范围为正负 60 帧，最多 20 个')
 // A recording can be analyzed against an empty editor. Its draft step
 // numbers refer to individual attempts, not compressed editor rows.
 const limit=focus==='video'?512:p.steps.length
 if(step!=null)o.step=number(step,1,limit,'指定步骤')
 if(endStep!=null)o.endStep=number(endStep,step??1,limit,'末步')
 if(paired){
  o.paired=true;o.robust=plans.stable(goal)
  if(selectedSteps)o.selectedSteps=selectedSteps.map(n=>number(n,1,o.endStep??limit,'组合步骤'))
 }
 if(focus==='energy'){
  energy.configure(o,s)
  if(validation?.groups!=null){
   check(o.lower,'另验只用于已试降的充能档位，请在目标中说明想降低充能。')
   o.validateEnergy=number(validation.groups,1,16,'充能另验组数')
  }
 }
 if((s.repeat??o.repeat)!=null)o.repeat=number(s.repeat??o.repeat,1,50,'动作次数')
 if((s.cycle??o.cycle)!=null)o.cycle=number(s.cycle??o.cycle,1,p.cycles||1,'轮次')
 if((s.slot??o.slot)!=null)o.slot=number(s.slot??o.slot,1,p.team.length,'队员位置')
 return o
}
function main(q,progress=()=>{}){
 const {api,execute}=require('./bridge.cjs')
 const p=q.plan
 check(p&&!p.custom&&Array.isArray(p.team)&&Array.isArray(p.steps),'请使用动作编辑器中的结构化方案')
 const options=parse(p,q.settings,!!q.desktopRecording)
 if((!q.settings.focus||q.settings.focus==='auto')&&options.focus==='damage'&&api.enemies.some(e=>e.name.length>2&&options.goal.includes(e.name)))
  options.focus='encounter'
 const summary={goal:options.goal,focus:options.focus,seed:options.seed,conditions:{},budget:options.budget,
  samples:options.samples,notes:[],previewOnly:true}
 if(options.focus==='video'&&options.events==null&&q.desktopRecording){
  const clip=q.desktopRecording
  options.events=clip.events
  if(options.videoDuration==null&&clip.videoDuration!=null)
   options.desktopDuration=number(clip.videoDuration,5,600,'录像复算时长')
  options.validationEvents=clip.validationEvents
  options.timerRuns=clip.timerRuns
  options.damageTotals=clip.damageTotals
  options.validationTimerRuns=clip.validationTimerRuns
  options.reference??=clip.reference
  summary.desktopRecording=true
  summary.notes.push('使用当前桌面明确选定的观察记录。未读取录像文件。')
 }
 let plan=prepareConditions(p,options,api,summary)
 if(options.focus==='energy')plan=energy.prepare(plan,summary)
 if(options.focus==='encounter')plan=require('./encounter-waves.cjs').prepare(plan,options,api,summary)
 if(options.focus==='damage'&&!options.paired&&!/dps|伤害|输出|秒伤|总伤|提高|优化|损失|提升|等待|普攻|少打|减伤|补招/i.test(options.goal))
  summary.notes.push('目标未识别到明确方向，本次按等待和普攻次数对比 DPS，其他要求尚未验证。')
 if(options.focus==='damage'&&(options.cycle||options.repeat))
  summary.notes.push('次数调整作用于整行，循环区每轮一起修改。未单独修改指定轮次或某一次输入。')
 Object.assign(summary,{duration:plan.duration,ignoreEnergy:!!plan.ignore,initialEnergy:plan.team.map(m=>m.energy??0)})
 if(['damage','energy'].includes(options.focus)&&options.budget*options.samples>120){
  summary.budget=options.budget=Math.floor(120/options.samples)
  summary.notes.push('按 120 次候选复算上限，本轮最多比较 '+options.budget+' 个候选。')
 }
 if(options.focus!=='video'&&!plan.steps.length)throw Error('当前没有动作，请先打开排轴或导入录像。')
 const rows=[]
 const run=options.focus==='energy'?require('./bridge.cjs').energyReplay:
  options.focus==='damage'?require('./bridge.cjs').damageReplay:
  options.focus==='video'?require('./trial-pool.cjs').replay:
  plan=>execute({cmd:'run',plan,spatial:false,decisions:false,series:false,survival:options.focus==='encounter'})
 progress({stage:'基线',done:0,limit:options.budget+1})
 const ctx={options,plan,api,execute,summary,rows,run,progress}
 if(options.focus==='video')require('./video-rotation.cjs').analyze(ctx)
 else{
  ctx.base=run(plan)
  summary.baseline=facts(ctx.base)
  if(plan.ignore)summary.notes.push('当前忽略爆发能量限制，无法验证实战充能循环。')
  const warnings=(ctx.base.warnings??[]).filter(x=>options.focus!=='energy'||!['元素能量不足','元素爆发冷却'].includes(x))
  if(warnings.length)summary.notes.push('基线模拟有 '+warnings.length+' 条提示，请复核战斗日志。')
  if(options.focus==='energy')energy.analyze(ctx)
  if(options.focus==='timing')runTiming(ctx)
  if(options.focus==='damage'){runDamage(ctx);targetAdvice(ctx)}
  if(options.focus==='encounter')runEncounter(ctx)
 }
 summary.rows=rows.length
 progress({stage:'完成',done:1,limit:1})
 return {summary,rows}
}
module.exports={main,parse,classify,readTarget,prepareConditions}
