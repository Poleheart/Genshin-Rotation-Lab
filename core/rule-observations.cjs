'use strict'
// Translate lab-eval's optional rule tape into the same sparse frame data as
// element reactions. Reading a measurement never schedules another attack.
const child=(o,k)=>o[k]??=Object.create(null)
function sum(o,k,n){if(Number.isFinite(n))o[k]=(o[k]??0)+n}
function contribution(o,c,chosen){
 sum(o,'offered',c.value)
 sum(o,'selected',chosen?c.value:0)
 sum(o,'used',+chosen)
 sum(o,'offers',1)
}
function write(row,r){
 if(!row)return
 let a=child(row,'rules')
 for(const field of [r.actor,r.target,r.ability||'—'])a=child(a,field)
 sum(a,'hits',1);sum(a,'applied',+r.applied);sum(a,'crit',+r.crit)
 for(const k of ['formula','after','dealt','hpDelta'])sum(a,k,r[k])
 if(r.preview)sum(a,'preview',r.preview.value)
 for(const [id,v] of Object.entries(r.preview?.values||{})){
  if(Number.isFinite(v))child(a,'nodes')[id]=v
 }
 const used=new Set(r.preview?.used)
 for(const [i,c] of (r.contributions||[]).entries()){
  const port=child(child(a,'ports'),c.port),chosen=used.has(i)
  contribution(port,c,chosen)
  const part=child(child(port,'sources'),JSON.stringify([c.mount||'',c.source||'',c.key||'',c.slot||'',c.owner]))
  contribution(part,c,chosen)
  if(Number.isFinite(c.before))part.before??=c.before
  if(Number.isFinite(c.after))part.remaining=c.after
 }
}
const titles={hits:'命中次数',applied:'规则接管次数',crit:'暴击次数',formula:'公式伤害合计',after:'处理后伤害合计',dealt:'实际伤害合计',
 hpDelta:'生命变化合计',preview:'规则计算值合计',offered:'提交值合计',selected:'公式选用值合计',used:'选用次数',offers:'提交次数',
 before:'首次使用前次数',remaining:'本帧最后一次结算后剩余次数'}
function label(api,plan,who,target,ability,group,id,field,source,key){
 const rules=plan.rules?.package?.source
 const prefix=[api.chars[plan.team[who]?.id]?.name,'目标 '+target,ability]
 if(group==='ports'){
  const port=rules?.ports?.find(p=>p.id===id)
  prefix.push(port?.name||id)
  if(field==='sources')prefix.push(...JSON.parse(source).slice(0,4))
  prefix.push(titles[key||field]||key||field)
 }else if(group==='nodes')prefix.push('本帧最后一次计算',id)
 else prefix.push(titles[group]||group)
 return prefix.filter(Boolean).join(' · ')
}
module.exports={write,label}
