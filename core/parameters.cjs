'use strict'
// Compile a private binding table from the programs that will actually run.
// Callers receive opaque identifiers, never a writable path into a plan.
const {createHash}=require('node:crypto')
const {api}=require('./bridge.cjs')
const check=(ok,message)=>{if(!ok)throw Error(message)}
const digest=value=>createHash('sha256').update(JSON.stringify(value,(_,v)=>{
 if(!v||typeof v!=='object'||Array.isArray(v))return v
 return Object.fromEntries(Object.keys(v).sort().map(k=>[k,v[k]]))
})).digest('hex')
const slotNames={skill:'元素战技',burst:'元素爆发',charge:'重击',low_plunge:'低空下落攻击',high_plunge:'高空下落攻击',dash:'冲刺',walk:'行走',jump:'跳跃',aim:'瞄准',innate:'固有天赋',a1:'突破一',a4:'突破四'}
function slotName(a,k){
 return a?.traitSlots?.find(x=>x.id===k)?.name||slotNames[k]||(k.startsWith('attack')?'普攻第 '+k.slice(6)+' 段':/^c\d$/.test(k)?'命之座 '+k[1]:k)
}
function references(spec,ids=new Set()){
 if(spec&&typeof spec==='object'){
  if(Object.hasOwn(spec,'inputId'))ids.add(spec.inputId)
  else if(Object.hasOwn(spec,'settingId'))ids.add(spec.settingId)
  else for(const v of Object.values(spec))references(v,ids)
 }
 return ids
}
function parameters(source){
 const plan=structuredClone(source)
 api.validate(plan)
 const byId=new Map()
 function include(c,kind,slot,route,host,program,rev){
  if(!host?.inputs?.length||!program)return
  const who=c.avatar?.name||api.chars[c.id].name,refs=references(program)
  const name=host.name||host.id
  let place
  if(kind==='skill'||kind==='trait')place=slotName(c.avatar,slot)
  else if(slot==='weapon')place='武器'
  else if(slot.startsWith('piece'))place=api.parts[+slot.slice(5)]||slot
  else if(slot.startsWith('trait.'))place=slotName(c.avatar,slot.slice(6))
  else place='套装 · '+(c.equipment?.[slot]?.name||slot)
  const mounts=route.filter((_,i)=>i%2===0).map(v=>Number.isInteger(v)?'#'+(v+1):v)
  const group=[who,place,name,...mounts].filter(Boolean).join(' / ')
  let fingerprint
  for(const input of host.inputs){
   if(!refs.has(input.id)||input.choices!=null||!['number','percent'].includes(input.unit))continue
   const integer=!!input.integer,min=input.min??-1e9,max=input.max??1e9
   check(typeof input.id==='string'&&input.id&&[min,max,input.value].every(Number.isFinite)&&min<=max&&
    (!integer||[min,max,input.value].every(Number.isSafeInteger)),group+' 公开参数声明无效。')
   fingerprint??=digest(program)
   const id='param_'+digest([c.id,kind,slot,route,host.id,rev,fingerprint,input.id,input.unit,integer,min,max])
   const label=input.name||input.id
   check(!byId.has(id),'重复公开参数 '+group+' / '+label+'，请检查挂载编号。')
   const meta={id,actor:c.id,who,kind,slot,place,group,name:label,input:input.id,unit:input.unit,integer,min,max,
    value:input.value,default:input.default??input.value,revision:rev,graph:host.id}
   byId.set(id,{meta,input})
  }
 }
 for(const c of plan.team){
  const a=c.avatar
  if(!a?.publicInputs)continue
  const moves=new Set(a.base?[]:api.actorSlots(a))
  for(const [slot,host] of Object.entries(a.publicInputs)){
   const skill=moves.has(slot)
   if(!skill&&!api.activeTrait(c,slot))continue
   const spec=skill?a.moves[slot].graph:(a.traits?.[slot]||a.passives?.[slot])
   include(c,skill?'skill':'trait',slot,[],host,spec,a.revision)
  }
 }
 // Reuse activation tests for disabled descendants, set thresholds, ascension
 // and constellation requirements. Independently mounted copies stay separate.
 api.avatarPrograms(plan.team)
 api.equipmentItems(plan,null,(c,m,scope,route)=>include(c,m.kind,scope,route,m,m.spec,m.revision))
 const catalog=[...byId.values()].map(x=>x.meta)
 function lookup(id){
  const hit=byId.get(id)
  check(hit,'找不到匹配的公开参数，角色、版本、挂载或启用条件可能已改变。请重新选择。')
  return hit
 }
 function write(ids,values){
  check(Array.isArray(values)&&values.length===ids.length,'参数数量不一致。')
  for(const [i,id] of ids.entries()){
   const {input,meta}=lookup(id),v=values[i]
   check(Number.isFinite(v)&&v>=meta.min&&v<=meta.max&&(!meta.integer||Number.isSafeInteger(v)),meta.name+' 超出公开参数定义。')
   input.value=v
   input.overridden=true
  }
  return plan
 }
 return {plan,catalog,lookup,write}
}

// Convert the decimal spellings to one exact lattice. E.g. 0.1 ... 0.3
// includes both bounds. A final partial stride never adds an off-grid point.
function grid(v,meta){
 const {min,max,step}=v,prefix=meta.name+' · '
 check([min,max,step].every(Number.isFinite)&&min<=max&&step>0,prefix+'下限不能超过上限，步长须为正数。')
 check(min>=meta.min&&max<=meta.max,prefix+'允许范围为 '+meta.min+' 至 '+meta.max+'。')
 check(!meta.integer||[min,max,step].every(Number.isSafeInteger),prefix+'界限和步长都须为整数。')
 const parts=[min,max,step].map(n=>{
  const [mantissa,exponent]=String(n).split('e')
  return [BigInt(mantissa.replace('.','')),(mantissa.split('.')[1]?.length||0)-Number(exponent??0)]
 })
 const scale=Math.max(0,...parts.map(p=>p[1]))
 const [lo,hi,dx]=parts.map(([mant,d])=>mant*10n**BigInt(scale-d))
 const count=(hi-lo)/dx+1n
 check(count<=BigInt(Number.MAX_SAFE_INTEGER),prefix+'步长过小，请缩小区间或增大步长。')
 const size=Number(count),value=i=>Number(String(lo+dx*BigInt(i))+'e-'+scale)
 const last=value(size-1)
 check(size===1||value(1)>min&&last>value(size-2),prefix+'步长过小，无法区分相邻数值。')
 const nearest=x=>x<=min?0:x>=last?size-1:Math.min(size-1,Math.max(0,Math.round((x-min)/step)))
 return {size,last,value,nearest,min,max,step}
}
module.exports={parameters,grid,digest}
