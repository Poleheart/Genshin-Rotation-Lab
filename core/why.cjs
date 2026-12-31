'use strict'
// Associate requests with editor rows only while we match the exact rotation.
// A script, custom track or changed parser can never silently select a different row.
function* expected(plan) {
 for(const zone of [0,1,2]){
  const steps=plan.steps.map((s,index)=>({...s,index})).filter(s=>(s.zone??1)===zone)
  if(!steps.length)continue
  for(let cycle=1; cycle<=(zone===1?plan.cycles||1:1);cycle++) for(const s of steps){
   const count=['wait','returnpos'].includes(s.key)?1:s.times
   for(let repeat=1;repeat<=count;repeat++){
    const item={index:s.index,cycle,repeat,who:s.who,key:s.key==='returnpos'?'walk':s.key}
    yield item
    if(s.key==='charge'&&s.dashAfter===true&&plan.team[s.who].id==='nefer')yield {...item,key:'dash',after:true}
   }
  }
 }
}
const limits={swap_cd:'切换角色冷却',skill_cd:'元素战技冷却',burst_cd:'元素爆发冷却',insufficient_energy:'元素能量不足',insufficient_stamina:'体力不足',character_deceased:'角色倒下',dash_cd:'冲刺冷却',graph_blocked:'蓝图施放条件未满足',insufficient_dew:'草露不足',action_interval:'动作间隔',swap:'切换角色中',animation:'前一动作尚未开放接招',entry:'入场限制',control:'角色受控',blocked:'角色施放条件未满足',delay:'输入延迟',queue:'等待前一条输入',rejected:'动作被拒绝',invalid:'输入无效',noop:'无需重复施放',expired:'输入缓冲过期',end:'超出模拟时长'}
const reason=code=>limits[code]||code||'暂不可施放'
const resource=code=>!['animation','entry','delay','swap','queue'].includes(code)
function actionsFor(p,r,end){
 const actions=[],bySeq=new Map(),byID=new Map(),open=new Map()
 const match=!p.custom&&!(p.interactive&&p.interactive.enabled!==false)
 const rows=match?expected(p):null
 let next=rows?.next().value,aligned=match
 const close=(a,f)=>{
  const wait=open.get(a)
  if(!wait)return
  open.delete(a)
  if(f<=wait.from)return
  wait.to=f
  a.waits.push(wait)
  if(resource(wait.code))a.blocked+=f-wait.from
 }
 const wait=(a,f,code)=>open.set(a,{from:f,code,reason:reason(code)})
 for(const e of r.flow){
  const {seq,state,frame}=e
  if(state==='request'){
   const a={seq,index:-1,actor:e.who||0,key:e.key,requested:e.at??0,ready:null,start:null,waits:[],state:'pending',blocked:0,hits:0,misses:0}
   if(e.id){a.id=e.id;byID.set(e.id,a)}
   if(aligned){
    if(!next&&a.key==='wait')continue // simulator's terminal wait
    if(next&&a.key==='swap'&&next.key!=='swap'&&next.who===a.actor){
     a.auto=true
    }else if(next&&next.key===a.key&&(a.key==='wait'||a.actor===next.who)){
     if(next.after)a.after=true
    }else aligned=false
    if(aligned){
     a.index=next.index;a.cycle=next.cycle;a.repeat=next.repeat
     if(!a.auto)next=rows.next().value
    }
   }
   bySeq.set(seq,a);actions.push(a)
   if(frame>a.requested)wait(a,a.requested,'queue')
   continue
  }
  const a=bySeq.get(seq)
  if(!a)continue
  close(a,frame)
  if(state==='waiting')wait(a,frame,e.reason)
  else if(state==='ready')a.ready??=frame
  else if(state==='cancelled')a.cancelled=frame
  else if(state==='recast')a.recast=frame
  else{
   a.state=state
   if(state==='executed')a.start=frame
   else{a.reason=reason(e.reason||state);a.ended=frame}
  }
 }
 for(const l of r.events){
  const v=l.msg==='lab.input'&&l.logs?.input
  if(v&&v.status==='expired'&&!byID.has(v.id)){
   const a={seq:-1-actions.length,id:v.id,index:-1,actor:v.who||0,key:v.key,requested:v.at||0,ready:null,start:null,state:'expired',ended:l.frame,reason:reason(v.reason||'expired'),waits:[],blocked:0,hits:0,misses:0}
   actions.push(a);byID.set(v.id,a)
   wait(a,a.requested,'queue');close(a,l.frame)
  }
  const m=l.msg==='lab.marker'&&l.logs?.marker
  if(m?.kind==='interrupted'&&m.id&&byID.has(m.id)){
   const a=byID.get(m.id)
   a.cancelled=l.frame;a.interrupted=true
  }
 }
 for(const a of actions){
  close(a,end)
  if(a.state==='pending'){a.state='truncated';a.ended=end;a.reason=limits.end}
 }
 actions.sort((a,b)=>a.requested-b.requested||a.seq-b.seq)
 // Rows behind an unfinished input never received a request. Keep that distinction.
 const requested=new Set(actions.filter(a=>!a.auto).map(a=>a.index))
 const unrequested=aligned&&next?p.steps.map((s,i)=>i).filter(i=>!requested.has(i)):[]
 return {actions,bySeq,unrequested,aligned}
}
function explain(p,r,hits,events,display){
 const end=Math.max(0,r.frames.length-1)
 const {actions,bySeq,unrequested,aligned}=actionsFor(p,r,end)
 const contacts=[],seen=new Set()
 const missKey=(f,req,node)=>[f,req||0,node].join('/')
 function push(v){
  const a=bySeq.get(v.request)
  if(v.kind==='miss'){
   if(a)a.misses++
   if(v.node)seen.add(missKey(v.frame,v.request,v.node))
   v.state='未命中'
  }else{
   if(a){
    if(v.kind==='aura')a.applications=(a.applications||0)+1
    else a.hits++
   }
   v.state=v.duckDamage!=null?'冲鸭机关承伤':v.immune?'免疫':v.shielded||v.absorbed>0?'护盾吸收':v.suppressed==='rules'?'附着被规则拦截':v.suppressed?'附着冷却':
    v.kind==='aura'?(v.applied>0?'仅附着':'未附着'):v.applied>0?'伤害与附着':v.intended>0?'未附着':'仅伤害'
  }
  contacts.push(v)
 }
 let i=0
 r.events.forEach((l,event)=>{
  const a=l.logs||{},d=a.lab_detail,frame=l.frame,actor=l.char_index
  if(a.lab_object){
   const {node,publisher,slot,request,cast}=a.lab_object
   const state=({spawn:'创建',field:'展开',dismissed:'主动结束',expired:'自然到期',replaced:'被替换'})[a.object_event]||a.object_event
   contacts.push({node,publisher,slot,request,cast,frame,event,actor,index:-1,kind:'object',label:l.msg,state,instance:a.object_instance,born:a.object_born})
  }else if(l.event==='damage'){
   const index=i++,h=hits[index]
   if(!d)return
   const {ability,element,...facts}=d
   push({...facts,frame,event,actor,index,kind:'damage',target:a.target,label:h[2],element:h[3],reaction:h[4],crit:h[5],damage:h[7],
     settled:a.lab_strike?.row?.[0]??frame,launched:a.source_frame,absorbed:a.shield_absorbed||undefined,...(a.duck_damage!=null?{duckDamage:a.duck_damage}:{}),phase:a.phase_at_hit||a.phase_label,
     modifiers:a.lab_contributions})
  }else if(d&&l.msg.startsWith('蓝图命中 · ')){
   const miss=a.target<0
   push({...d,frame,event,actor,target:a.target,index:-1,kind:miss?'miss':'aura',label:miss?d.ability||'攻击':'单独附着',element:display.cnEle(d.element,true)})
  }else if(l.msg==='蓝图攻击 · 拒绝'){
   push({frame,event,actor,index:-1,kind:'miss',target:-1,node:a.node,label:'蓝图攻击被拒绝',reason:a.reason})
  }
 })
 for(const e of r.misses){
  if(e.node&&seen.has(missKey(e.frame,e.request,e.node)))continue
  push({...e,index:-1,kind:'miss',target:-1,label:e.ability})
 }
 contacts.sort((a,b)=>a.frame-b.frame)
 for(const a of actions){
  if(a.start==null)a.label='未执行'
  else if(a.cancelled!=null)a.label=a.hits||a.applications?'已取消后续':'已取消'
  else if(a.misses&&!a.hits&&!a.applications)a.label='已施放未命中'
  else a.label=a.blocked?'等待 '+a.blocked+' 帧':'已执行'
 }
 return {actions,contacts,unrequested,aligned,end}
}
module.exports={actionsFor,explain}
