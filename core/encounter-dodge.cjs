'use strict'
// Attempt one isolated counterfactual in a fully timestamped interactive
// track. Never convert ordinary rotations or shift their original inputs.
const {active}=require('./interactive.cjs')
const round=n=>Math.round(n*100)/100
function candidate(plan,r,o){
 if(!active(plan)||plan.cycles!==1||!o.dashFrames||!plan.steps.length)return
 const steps=plan.steps.map((s,i)=>({...s,sid:s.sid??('row_'+i)}))
 // A zero timestamp, a repeated row or a second zone could place a new
 // command inside an implicitly queued group. Keep those for manual review.
 if(steps.some((s,i)=>!(s.at>0)||s.times!==1&&!['wait','returnpos'].includes(s.key)||s.dashAfter||i&&
  (s.at<=steps[i-1].at||(s.zone??1)!==(steps[i-1].zone??1))))return
 const hit=r.enemyActions?.find(a=>a.state==='命中'&&a.lost>0&&!a.field)
 if(!hit)return
 const at=hit.frame-o.dashStart-Math.floor((o.dashFrames-1)/2)
 if(at<1||r.frames[at]?.[0]!==hit.actor||steps.some(s=>s.at===at))return
 let id='advice_dodge'
 while(steps.some(s=>s.sid===id))id+='_'
 if(id.length>64)return
 const index=steps.filter(s=>s.at<at).length
 steps.splice(index,0,{who:hit.actor,key:'dash',times:1,params:'',sid:id,at,buffer:0,zone:steps[0].zone??1})
 return {id,index,at,hit,plan:{...plan,steps}}
}
function check(probe,before,after){
 const {id,index,at,hit}=probe
 const dash=after.why.actions.find(x=>x.id===id)
 const title='F'+at+' 插入 '+(hit.actor+1)+' 号位冲刺'
 const item={slot:hit.actor+1,insertAfter:index,at,frame:hit.frame,enemySlot:hit.slot,name:hit.name,
  start:hit.start,part:hit.part,verified:false}
 if(dash?.start!==at)return {...item,text:title+'未按时生效，未验证闪避。'}
 const same=after.enemyActions?.find(x=>x.state==='规避'&&x.why==='闪避'&&
  ['target','slot','node','actor','part','start','frame','field'].every(k=>x[k]===hit[k]))
 if(!same)return {...item,text:title+'后，未能确认避开同一击。'}
 const later=new Map(after.why.actions.map(x=>[x.id,x]))
 let dropped=0,delayed=0
 for(const prior of before.why.actions){
  if(prior.state!=='executed')continue
  const next=later.get(prior.id)
  if(next?.state!=='executed')dropped++
  else if(next.start>prior.start)delayed++
 }
 const falls=r=>r.survivalEvents.filter(x=>x.kind==='fall').length
 const deltaFalls=falls(after)-falls(before)
 const deltaLost=round(after.enemySummary.lost-before.enemySummary.lost)
 const deltaDps=round(after.dps-before.dps)
 const defeated=before.enemyDefeat?.frame
 const slower=defeated!=null&&(after.enemyDefeat?.frame??Infinity)>defeated
 const tradeoff=!!(dropped||delayed||deltaFalls>0||deltaLost>0||deltaDps<0||slower)
 const signed=n=>n>0?'+'+n:String(n)
 return {...item,verified:true,tradeoff,dropped,delayed,deltaFalls,deltaLost,deltaDps,
  text:title+'，复算避开 F'+hit.frame+'「'+hit.name+'」第 '+hit.part+' 段。敌方扣血变化 '+signed(deltaLost)+
   '，倒下次数变化 '+signed(deltaFalls)+'，DPS 变化 '+signed(deltaDps)+'。'+
   (dropped||delayed?'原先执行的动作中，'+dropped+' 条未执行，'+delayed+' 条推迟。':'')+
   (slower?'击破推迟或未击破。':'')+(tradeoff?'这次闪避有代价。':'仅供本种子对照。')}
}
module.exports={candidate,check}
