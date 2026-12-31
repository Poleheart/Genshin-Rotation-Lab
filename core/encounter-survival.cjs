'use strict'
// Optional projection of the original single-sample log. End-of-frame HP can
// hide a lethal hit followed by a revive, as well as a heal after a hit.
const interactive=require('./interactive.cjs')
const finite=Number.isFinite
const round=n=>Math.round(n*100)/100
function observations(events){
 const rows=[]
 for(const e of events){
  const x=e.logs
  if(!x)continue
  const frame=e.frame,slot=e.char_index>=0?e.char_index+1:null
  if(x.actor_fallen)rows.push({frame,slot,kind:'fall'})
  else if(x.revived_by!=null)rows.push({frame,slot,kind:'revive',source:x.revived_by+1,hp:x.hp})
  else if(e.event==='shield'&&e.msg==='shield broken')rows.push({frame,kind:'break',shield:x.name})
  else if(e.msg==='lab.marker'&&x.marker?.kind==='interrupted')
   rows.push({frame,slot,kind:'interrupt',id:x.marker.id,reason:x.marker.text})
  else if(slot&&finite(x.previous_hp)&&finite(x.current_hp)){
   const hp={frame,slot,before:x.previous_hp,after:x.current_hp,max:x.max_hp}
   if(e.event==='hurt'&&hp.after<hp.before)rows.push({...hp,kind:'loss',amount:hp.before-hp.after})
   if(e.event==='heal'&&finite(x.overheal)){
    // "received amount" still includes overheal. Debt repayment, blocked
    // healing and restoration on revive must not inflate either figure.
    rows.push({...hp,kind:'heal',effective:Math.max(0,hp.after-hp.before),overflow:Math.max(0,x.overheal),
     debtPaid:Math.max(0,(x.previous_hp_debt??0)-(x.current_hp_debt??0))})
   }
  }
 }
 return rows
}

// Keep output-side protection, misses and the period after the final KO
// disjoint. Never classify a zero-damage aura as a shield or immunity.
function outgoing(r){
 const end=r.enemyDefeat?.frame
 const counts={afterDefeat:0,immune:0,shielded:0,mechanism:0,missed:0}
 const first={}
 for(const x of r.why?.contacts||[]){
  if(x.kind!=='damage'&&x.kind!=='miss')continue
  const key=end!=null&&x.frame>end&&!x.damage?'afterDefeat':x.kind==='miss'?'missed':
   x.duckDamage!=null?'mechanism':x.immune?'immune':x.shielded||x.absorbed>0?'shielded':null
  if(!key)continue
  counts[key]++
  first[key]??={frame:x.frame,slot:x.actor+1,label:x.label}
 }
 return {...counts,first}
}

const contact=new Set(['命中','仅判定','护盾吸收'])
const adverse=new Set([...contact,'规避','落空','反应伤害','生命流失'])
const incomingValues=['lost','absorbed','contacts','evaded','dash','burst','missed','testOnly','freezeCount']
const vitalValues=['loggedLoss','heals','effective','overflow','debtPaid','falls','revives','interruptions']
const counters=[...incomingValues,...vitalValues,'controlInputs','controlWait','rejectedFallen']
function member(id,index,api){
 return {slot:index+1,name:api.chars[id]?.name||('队员 '+(index+1)),activeFrames:0,
  ...Object.fromEntries(counters.map(k=>[k,0]))}
}
function low(a,hp,max,frame){
 if(!finite(hp)||!(max>0))return
 const pct=100*hp/max
 // Party frame samples have already been rounded to three decimal places.
 if(a.minPercent==null||a.minPercent-pct>1e-5||pct===0&&a.minPercent>0)
  Object.assign(a,{minPercent:pct,minFrame:frame,minHP:hp})
}
function actionInfo(x,origins){
 const src=x.index>=0?x:origins.get(x.id)
 return {slot:x.actor+1,step:src?src.index+1:null,cycle:src?.cycle,repeat:src?.repeat,key:x.key,
  requested:x.requested,start:x.start,state:x.state}
}
function inputEffects(r,plan,actors,events){
 const origins=new Map()
 if(interactive.active(plan))interactive.compile(plan,origins)
 const fall=events.find(e=>e.kind==='fall')
 for(const x of r.why?.actions||[]){
  const a=actors[x.actor]
  if(!a)continue
  if(fall&&x.state==='executed'&&x.start>fall.frame&&x.key!=='wait'){
   if(!fall.next||x.start<fall.next.start)fall.next=actionInfo(x,origins)
   if(x.key!=='swap'&&(!fall.resume||x.start<fall.resume.start))fall.resume=actionInfo(x,origins)
  }
  if(x.state==='rejected'&&x.reason==='角色倒下'){
   a.rejectedFallen++
   events.push({...actionInfo(x,origins),kind:'rejected',frame:x.ended??x.requested})
  }
  // Animation, queue and cooldown can overlap a freeze. Attribute only
  // the wait explicitly identified as crowd control by the action engine.
  const waits=(x.waits||[]).filter(w=>w.code==='control'&&w.to>w.from)
  if(!waits.length)continue
  const frames=waits.reduce((sum,w)=>sum+w.to-w.from,0)
  a.controlInputs++
  a.controlWait+=frames
  events.push({...actionInfo(x,origins),kind:'control',frame:waits[0].from,frames})
 }
}
function incoming(r,actors,events){
 for(const x of r.enemyActions||[]){
  const a=actors[x.actor]
  if(!a||!adverse.has(x.state))continue
  const {frame,state,name,part,why}=x
  if(contact.has(state))a.contacts++
  if(state==='仅判定')a.testOnly++
  if(state==='规避'){
   a.evaded++
   if(why==='闪避')a.dash++
   if(why==='元素爆发无敌')a.burst++
  }
  if(state==='落空')a.missed++
  if(x.contact?.frozen>0)a.freezeCount++
  // extraShield and extraLost are subtotals, already in the verdict.
  a.lost+=x.lost||0
  a.absorbed+=x.absorbed||0
  events.push({kind:'incoming',frame,slot:a.slot,enemySlot:x.slot,name,part,state,why,
   reaction:x.contact?.name,frozen:x.contact?.frozen,lost:round(x.lost||0),absorbed:round(x.absorbed||0)})
 }
}
function vitals(r,actors,events,api){
 let breaks=0
 for(const x of r.survivalEvents||[]){
  if(x.kind==='break'){
   // Breaking a shield is explicit. Natural expiry and replacement do not
   // count, and the shield event does not identify its wearer's slot.
   breaks++
   events.push({...x,shield:api.cnShield(x.shield)})
   continue
  }
  const a=actors[x.slot-1]
  if(!a)continue
  if(x.kind==='loss'){
   a.loggedLoss+=x.amount
   low(a,x.after,x.max,x.frame)
   events.push({kind:'loss',frame:x.frame,slot:x.slot,amount:round(x.amount),hp:round(x.after)})
  }else if(x.kind==='heal'){
   a.heals++
   a.effective+=x.effective
   a.overflow+=x.overflow
   a.debtPaid+=x.debtPaid
   events.push({kind:'heal',frame:x.frame,slot:x.slot,effective:round(x.effective),
    overflow:round(x.overflow),debtPaid:round(x.debtPaid)})
  }else{
   if(x.kind==='fall')a.falls++
   if(x.kind==='revive')a.revives++
   if(x.kind==='interrupt')a.interruptions++
   events.push({...x,...(finite(x.hp)?{hp:round(x.hp)}:{})})
  }
 }
 return breaks
}

const keyName={attack:'普攻',charge:'重击',skill:'战技',burst:'爆发',swap:'切人',dash:'冲刺',jump:'跳跃'}
const where=x=>'F'+x.frame+' '+x.slot+' 号位'
const which=x=>(x.step?'第 '+x.step+' 步':'')+(keyName[x.key]||x.key)
function advice(s){
 const e=s.first
 if(e.rejected){
  const down=e.rejected.fallenAt
  return {frame:down??e.rejected.frame,tip:(down!=null?'F'+down+' '+e.rejected.slot+' 号位倒下，F'+e.rejected.frame:where(e.rejected)+'因倒下')+
   '无法执行'+which(e.rejected)+'。检查此前能否开盾、闪避或提前换人。'}
 }
 if(e.interrupt)return {frame:e.interrupt.frame,tip:where(e.interrupt)+'重击被打断。尝试提前开盾或把重击移到下一次收招后。'}
 if(e.fall)return {frame:e.fall.frame,tip:where(e.fall)+'倒下。检查此前的受击、护盾和治疗时点。'}
 if(e.control)return {frame:e.control.frame,tip:where(e.control)+'的'+which(e.control)+'因受控等待 '+e.control.frames+' 帧'+
  (e.control.state==='expired'?'后输入过期':'')+'。检查受控前的规避窗口。'}
 if(e.break)return {frame:e.break.frame,tip:'F'+e.break.frame+' '+e.break.shield+'破裂。检查下次受击前能否补盾。'}
 if(e.hurt)return {frame:e.hurt.frame,tip:where(e.hurt)+'被「'+e.hurt.name+'」扣血 '+e.hurt.lost+'。'+
  (e.hurt.state==='生命流失'?'检查生命流失的触发条件和治疗时点。':'检查此前的护盾和闪避窗口。')}
 if(e.evaded)return {frame:e.evaded.frame,tip:where(e.evaded)+'通过'+(e.evaded.why||'规避')+'避开「'+e.evaded.name+'」。'}
 if(e.shield)return {frame:e.shield.frame,tip:where(e.shield)+'的护盾吸收 '+e.shield.absorbed+'。'}
 if(e.loss)return {frame:e.loss.frame,tip:where(e.loss)+'有扣血记录，缺少可对应的敌方招式。'}
 return {frame:null,tip:''}
}
function describe(s){
 const t=s.totals,e=s.first,o=s.outgoing
 const lines=[]
 if(!s.evidence.vitals)lines.push('缺少原始生命日志，治疗、破盾、倒下和复苏未核实。')
 if(!s.evidence.incoming)lines.push('没有敌人行动日志。生命变化可能包含角色自身消耗或环境扣血。')
 else lines.push('闪避 '+t.dash+' 次，爆发无敌 '+t.burst+' 次，落空 '+t.missed+' 次，仅判定 '+t.testOnly+' 次。')
 for(const a of s.actors){
  const health=a.minFrame==null?'生命未知':'生命 '+a.startHP+' → '+a.endHP+'，最低 '+a.minPercent+'%（F'+a.minFrame+'）'
  lines.push(a.slot+' '+a.name+'　'+health+(s.evidence.incoming?'，吸收 '+a.absorbed+'，敌方扣血 '+a.lost:'')+
   (a.loggedLoss&&a.loggedLoss!==a.lost?'，全部扣血记录 '+a.loggedLoss:'')+
   (a.heals?'，回血 '+a.effective+'，溢出 '+a.overflow+(a.debtPaid?'，抵消生命之契 '+a.debtPaid:''):'')+
   (a.falls||a.revives?'，倒下 '+a.falls+' 次，复苏 '+a.revives+' 次':''))
 }
 if(e.break)lines.push('护盾破裂 '+t.shieldBreaks+' 次，首次 F'+e.break.frame+' '+e.break.shield+'。')
 if(e.freeze)lines.push(where(e.freeze)+'受到「'+e.freeze.name+'」冻结 '+e.freeze.frozen+' 帧。')
 if(e.control)lines.push(t.controlInputs+' 条动作因受控共等待 '+t.controlWait+' 帧，首次 '+where(e.control)+' '+which(e.control)+
  (e.control.start!=null?'在 F'+e.control.start+' 执行。':e.control.state==='expired'?'输入过期。':'未执行。'))
 if(e.interrupt)lines.push(where(e.interrupt)+' '+e.interrupt.reason+'。')
 if(e.fall)lines.push(where(e.fall)+'首次倒下。')
 if(e.revive)lines.push(where(e.revive)+'复苏，来源 '+e.revive.source+' 号位。')
 if(e.rejected)lines.push('因倒下拒绝 '+t.rejectedFallen+' 条动作，首次 '+where(e.rejected)+' '+which(e.rejected)+'。')
 if(e.fall?.next){
  const {next,resume}=e.fall
  const label=x=>'F'+x.start+' '+x.slot+' 号位 '+which(x)
  lines.push('首次倒下后执行 '+label(next)+(resume&&next.key==='swap'?'，随后 '+label(resume):'')+'。')
 }
 if(o.afterDefeat||o.immune||o.shielded||o.missed||o.mechanism)
  lines.push('我方出手记录　击破后无伤 '+o.afterDefeat+'，敌人免疫 '+o.immune+'，敌盾吸收 '+o.shielded+'，机关承伤 '+o.mechanism+'，未命中 '+o.missed+'。')
 return lines.join('\n')
}
function analyze(r,plan,api){
 const actors=r.ids.map((id,i)=>member(id,i,api)),events=[]
 for(let f=0;f<r.frames.length;f++){
  const row=r.frames[f],party=row[7]
  for(const [i,a] of actors.entries()){
   const hp=party[i]?.[0],max=party[i]?.[1]
   if(!finite(hp))continue
   a.startHP??=hp
   a.endHP=hp
   if(row[0]===i&&f>0)a.activeFrames++
   low(a,hp,max,f)
  }
 }
 const evidence={vitals:Array.isArray(r.survivalEvents),incoming:Array.isArray(r.enemyActions)}
 const totals={shieldBreaks:vitals(r,actors,events,api)}
 incoming(r,actors,events)
 inputEffects(r,plan,actors,events)
 for(const k of counters)totals[k]=round(actors.reduce((v,a)=>v+a[k],0))
 for(const a of actors)for(const k of Object.keys(a))if(finite(a[k]))a[k]=round(a[k])
 // Absence of a channel is not a measured zero. Some old or legacy runs
 // have health data but do not carry structured enemy action receipts.
 if(!evidence.vitals)totals.shieldBreaks=null
 for(const a of [totals,...actors]){
  if(!evidence.vitals)for(const k of vitalValues)a[k]=null
  if(!evidence.incoming)for(const k of incomingValues)a[k]=null
 }
 events.sort((a,b)=>a.frame-b.frame)
 const first={},fallen=new Map()
 for(const e of events){
  if(e.kind==='fall')fallen.set(e.slot,e.frame)
  if(e.kind==='revive')fallen.delete(e.slot)
  if(e.kind==='rejected')e.fallenAt=fallen.get(e.slot)
  if(e.kind!=='incoming'){first[e.kind]??=e;continue}
  if(e.lost>0)first.hurt??=e
  if(e.absorbed>0)first.shield??=e
  if(e.frozen)first.freeze??=e
  if(e.state==='规避')first.evaded??=e
 }
 // The full timeline stays in the run. Keep early examples of every class
 // separately, so a long fight cannot hide the first late casualty.
 const s={actors,totals,evidence,outgoing:outgoing(r),first,eventCount:events.length,events:events.slice(0,40)}
 return {...s,...advice(s),text:describe(s)}
}
module.exports={observations,analyze}
