'use strict'
// Windup is not a promise that walking will work. Require a real lock, a
// spatial track and the original enemy's final out-of-range verdict.
const {active}=require('./interactive.cjs')
const clearance=require('./encounter-clearance.cjs')
const requested=goal=>/走位|侧移|横移|躲避|躲技能|后撤|避让|绕开/.test(goal)
const round=x=>Math.round(x*100)/100
const signed=x=>x>0?'+'+x:String(x)
const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y)
const keys=['target','slot','node','start']
const cast=(x,y)=>keys.every(k=>x[k]===y[k])
const sameLock=(x,y)=>cast(x,y)&&['state','part','frame','actor','x','y','aimX','aimY'].every(k=>x[k]===y[k])
function windows(p,r,profiles){
 const track=p.interactive
 const prior=track.moves??[]
 const taken=new Set([...prior,...(track.aims??[])].map(g=>g.id))
 const unique=prefix=>{
  let n=0
  while(taken.has(prefix+n))n++
  return prefix+n
 }
 const out=unique('trial_out_'),back=unique('trial_back_')
 const moves=profiles.flatMap(a=>a.moves.map(m=>({slot:a.slot,m})))
 const locks=[]
 const results=[]
 for(const hit of r.enemyActions||[]){
  if(hit.state==='锁定'){locks.push(hit);continue}
  if(hit.state!=='命中'||!(hit.lost>0)||hit.field)continue
  const lock=locks.findLast(x=>cast(x,hit)&&x.part<=hit.part)
  if(!lock)continue
  const move=moves.find(x=>(!x.slot||x.slot===hit.slot)&&x.m.node===hit.node)?.m
  if(!move)continue
  const dx=lock.aimX-lock.x,dy=lock.aimY-lock.y,n=Math.hypot(dx,dy)
  if(!Number.isFinite(n))continue
  const ux=n?dx/n:0,uy=n?dy/n:-1
  const dirs=[['横移',-uy,ux],['反向横移',uy,-ux],['后撤',ux,uy]]
  const available=hit.frame-lock.frame-1
  const returnAt=hit.frame+Math.max(1,move.active||1)+1
  if(available<4||returnAt+4>=r.frames.length)continue
  for(const [label,x,y] of dirs){
   const span=move.shape==='site'?move.reach+.45:label==='后撤'?Math.max(.9,move.reach-n+.45):2.5
   const duration=Math.min(available,Math.ceil(span*12),45,r.frames.length-returnAt-1)
   if(!Number.isFinite(duration)||duration<4)continue
   // Always append. Never displace an existing move, stop or bound gesture.
   const at=hit.frame-duration,end=returnAt+duration
   if(prior.some(m=>m.at<=end&&m.at+(m.duration||0)>=at))continue
   if(r.frames[at]?.[0]!==hit.actor)continue
   const walk={kind:'move',mode:'walk',speed:5,duration}
   const extra=[{...walk,id:out,at,x:x||0,y:y||0},{...walk,id:back,at:returnAt,x:-x||0,y:-y||0}]
   results.push({label,hit,lock,extra,end,plan:{...p,interactive:{...track,moves:[...prior,...extra]}}})
  }
  if(results.length)break
 }
 return results
}
// Input receipts do not attribute every off-field hit to an action.
// Also check lost positive hits by source, even when total DPS went up.
function lostHits(before,after){
 const counts=new Map()
 for(const [report,sign] of [[before,1],[after,-1]])for(const h of report.hits){
  if(!(h[7]>0))continue
  const key=JSON.stringify([h[1],h[2],h[6]])
  counts.set(key,(counts.get(key)||0)+sign)
 }
 return [...counts.values()].reduce((n,x)=>n+Math.max(x,0),0)
}
function compare(before,after){
 const map=new Map(after.why.actions.map(a=>[a.id,a]))
 let dropped=0,delayed=0,fewerHits=0
 for(const old of before.why.actions){
  if(old.state!=='executed')continue
  const current=map.get(old.id)
  if(current?.state!=='executed'){dropped++;continue}
  if(current.start>old.start)delayed++
  if(current.hits<old.hits)fewerHits+=old.hits-current.hits
 }
 fewerHits=Math.max(fewerHits,lostHits(before,after))
 const count=(r,kind)=>r.survivalEvents.filter(x=>x.kind===kind).length
 const total=r=>r.frames.at(-1)[7].reduce((sum,a)=>sum+a[0],0)
 const deltaFalls=count(after,'fall')-count(before,'fall')
 const deltaInterrupts=count(after,'interrupt')-count(before,'interrupt')
 const deltaHP=round(total(after)-total(before))
 const deltaLost=round(after.enemySummary.lost-before.enemySummary.lost)
 const deltaDps=round(after.dps-before.dps)
 const worsened=[]
 for(const [i,member] of before.frames.at(-1)[7].entries()){
  const changed=after.frames.at(-1)[7][i]
  const hp=round(changed[0]-member[0]),energy=round(changed[2]-member[2])
  if(hp<0||energy<0)worsened.push({slot:i+1,hp,energy})
 }
 const first=before.enemyDefeat?.frame??null,last=after.enemyDefeat?.frame??null
 const slower=first!=null&&(last??Infinity)>first
 const newWarnings=(after.warnings||[]).filter(x=>!before.warnings?.includes(x))
 const tradeoff=!!(dropped||delayed||fewerHits||slower||newWarnings.length||worsened.length||
  deltaFalls>0||deltaInterrupts>0||deltaHP<0||deltaLost>0||deltaDps<0)
 return {dropped,delayed,fewerHits,deltaFalls,deltaInterrupts,deltaHP,deltaLost,deltaDps,
  beforeDefeat:first,afterDefeat:last,slower,newWarnings,worsened,tradeoff}
}
function inspect(probe,before,after){
 const {label,hit,lock,extra,end}=probe
 const [out,back]=extra
 const point=f=>after.spatial?.tracks.find(t=>t.kind==='player')?.steps.findLast(t=>t.f<=f)
 const from=point(out.at-1),turn=point(hit.frame-1),to=point(end)
 if(!from||!turn||!to)return
 const trigger=m=>after.markers?.some(x=>x.id===m.id&&x.kind==='move'&&x.frame===m.at)&&
   after.markers.some(x=>x.id===m.id&&x.kind==='stop'&&x.frame===m.at+m.duration&&x.value>0)
 if(!trigger(out)||!trigger(back))return
 const travel=distance(from,turn),offset=distance(from,to)
 if(travel<.1||!after.enemyActions.some(x=>sameLock(x,lock)))return
 const miss=after.enemyActions.find(x=>cast(x,hit)&&x.part===hit.part&&x.actor===hit.actor&&
  !x.field&&x.state==='落空'&&x.why==='判定范围外'&&x.frame>=hit.frame&&x.frame<back.at)
 if(!miss)return
 const changes=compare(before,after)
 const returned=offset<=.05
 return {...changes,label,verified:true,returned,travel:round(travel),offset:round(offset),
  frame:hit.frame,miss:miss.frame,slot:hit.actor+1,enemySlot:hit.slot,instance:hit.target,
  node:hit.node,name:hit.name,part:hit.part,start:hit.start,lock:lock.frame,moves:extra}
}
function description(a){
 const [m,b]=a.moves
 const position='F'+m.at+' '+a.label+' '+m.duration+' 帧，方向 ('+round(m.x)+', '+round(m.y)+
  ')，速度 5 米/秒。F'+b.at+' 反向走 '+b.duration+' 帧。'
 return position+'同一招「'+a.name+'」第 '+a.part+' 段 F'+a.lock+' 锁定，原 F'+a.frame+' 命中，复算 F'+a.miss+
  ' 判定范围外。实移 '+a.travel+' 米，回位偏差 '+a.offset+' 米。敌方扣血变化 '+signed(a.deltaLost)+
  '，倒下次数变化 '+signed(a.deltaFalls)+'，结束时全队生命变化 '+signed(a.deltaHP)+'，DPS 变化 '+signed(a.deltaDps)+'。'+
  (a.dropped||a.delayed||a.fewerHits?'原动作少执行 '+a.dropped+' 条，推迟 '+a.delayed+' 条，少命中 '+a.fewerHits+' 次。':'')+
  (a.deltaInterrupts>0?'额外中断 '+a.deltaInterrupts+' 次。':'')+
  a.worsened.map(v=>v.slot+' 号位结束时'+(v.hp<0?'生命减少 '+(-v.hp)+' ':'')+
   (v.energy<0?'能量减少 '+(-v.energy):'')+'。').join('')+
  (a.slower?'击破推迟或未击破。':'')+(a.newWarnings.length?'新增提示 '+a.newWarnings.join('、')+'。':'')+
  (a.eligible?'本种子可另存走位副本。':a.tradeoff?'这次走位存在代价。':!a.returned?'回位偏差超过 0.05 米。':
    a.deltaLost>=0?'整场敌方扣血未减少。':'本次试算已切换敌人，仅供对照。')
}
function study(ctx,focus,plan,before,profiles,spent){
 const meta={seed:plan.fixedSeed,mode:focus.mode,verified:false,eligible:false,tried:0}
 const unavailable=text=>({...meta,text})
 if(!active(plan))return unavailable('走位复算需要交互排轴，当前动作表没有启用移动轨。')
 if(plan.interactive.moves?.some(g=>g.bind))return unavailable('原移动轨含动作绑定，未尝试改写走位。')
 if(!before.enemyActions?.some(x=>x.state==='命中'&&x.lost>0&&!x.field))
  return unavailable('未记录到可对照的直接攻击扣血，未尝试走位。')
 const budget=Math.min(3,ctx.options.budget-spent)
 if(budget<1)return unavailable('当前预算已用于行为或冲刺对照，未复测步行。')
 const probes=windows(plan,before,profiles)
 if(!probes.length)return unavailable('没有可在锁定后插入横移和回位的空闲时段。')
 const conditions=ctx.summary.conditions
 const good=[],reference=clearance.observe(ctx,before,true)
 let failed=0
 for(const probe of probes.slice(0,budget)){
  ctx.progress({stage:'核对'+probe.label+'与回位',done:spent+1+meta.tried,limit:ctx.options.budget+1})
  meta.tried++
  let after
  try{after=ctx.execute({cmd:'run',plan:probe.plan,spatial:true,decisions:false,series:false,survival:true})}
  catch{failed++;continue}
  const item=inspect(probe,reference,clearance.observe(ctx,after,true))
  if(!item)continue
  item.eligible=item.returned&&!item.tradeoff&&item.deltaLost<0&&!conditions.enemy&&!conditions.waves
  good.push(item)
 }
 const best=good.sort((a,b)=>Number(b.eligible)-Number(a.eligible)||Number(a.tradeoff)-Number(b.tradeoff)||
  a.deltaFalls-b.deltaFalls||a.deltaLost-b.deltaLost||b.deltaDps-a.deltaDps)[0]
 if(!best)return unavailable('核对 '+meta.tried+' 个走位方案，'+(failed?failed+' 个复算失败，':'')+'未确认同一段攻击落空。')
 return {...meta,...best,text:description(best)}
}
module.exports={requested,study}
