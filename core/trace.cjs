'use strict';
// Debug settings never become a combat option or an optimizer variable.
const {createHash,randomInt}=require('node:crypto')
function setup(request,plan){
 if(!plan||!Array.isArray(plan.team))throw Error('没有可调试的队伍')
 const {start=0,end,actor,port='',limit=50000,sample=1,values=true}=request||{}
 const integer=(v,a,b,label)=>{if(!Number.isSafeInteger(v)||v<a||v>b)throw Error(label+'应在 '+a+' 至 '+b+' 之间')}
 const max=Math.min(36000,Math.floor(plan.duration*60))
 integer(sample,1,plan.iterations,'样本序号')
 integer(start,0,max,'起始帧')
 if(end!=null)integer(end,start,max,'结束帧')
 if(actor!=null)integer(actor,0,plan.team.length-1,'队员编号')
 integer(limit,1,200000,'记录上限')
 if(typeof port!=='string'||Buffer.byteLength(port)>160||typeof values!=='boolean')throw Error('追踪设置无效')
 return {plan:{...plan,fixedSeed:plan.fixedSeed??randomInt(1,2147483648)},query:{sample,start,end,actor,port,limit,values},items:new Map()}
}
function assets(doc,debug){
 const table={},paths=new WeakMap()
 // Store a reference into the unbound snapshot. Two mounts may have the
 // same published id and revision but different parameter overrides.
 function walk(value,path){
  if(!value||typeof value!=='object'||paths.has(value))return
  paths.set(value,path)
  for(const [key,child] of Object.entries(value))if(key!=='spec')walk(child,path.concat(Array.isArray(value)?+key:key))
 }
 walk(debug.plan,[])
 for(const [i,item] of doc.items.entries()){
  const m=debug.items.get(i)
  const spec=item.spec
  const info={who:item.who,kind:item.kind,id:m?.id||spec.id,revision:m?.revision,name:spec.name,slot:spec.slot,mount:spec.mount||spec.id}
  if(m)info.source=paths.get(m)
  else if(spec.id?.startsWith('actor_'))info.passive=spec.id.split('_')[1]
  table['item/'+i]=info
 }
 if(doc.enemy){
  const {id,name}=doc.enemy
  table['enemy/'+id]={id,name,kind:'enemy',revision:debug.plan.enemyBlueprint.revision}
 }
 for(const a of doc.avatars||[]){
  for(const key of [...Object.keys(a.moves||{}),...Object.keys(a.traits||{})]){
   if(a.moves?.[key]?.graph||a.traits?.[key])table[a.id+'/'+key]={who:a.id,id:a.id,revision:a.revision,kind:'move',name:a.name,slot:key}
  }
 }
 // The archived graph stays at authoring defaults. Show the values the
 // binder used in this particular replay separately from that source.
 for(const entry of Object.values(table)){
  const slot=entry.passive??(entry.kind==='move'?entry.slot:null)
  if(!slot)continue
  const inputs=debug.plan.team.find(c=>c.id===entry.who)?.avatar?.publicInputs?.[slot]?.inputs
  const changed=inputs?.filter(p=>p.value!==p.default).map(({id,name,unit,value,default:d})=>({id,name,unit,value,default:d}))
  if(changed?.length)entry.overrides=changed
 }
 return table
}
function attach(report,sample,raw,out,doc,debug,tape,conf){
 if(tape.format!=='rotation-trace/1'||tape.seed!==sample.seed||!Array.isArray(tape.entries))throw Error('调试记录与本次样本不一致')
 const map=[-1],hitIndexes=new Map()
 let i=0,h=0
 for(const row of raw){
  if(row.msg==='lab.frame'&&row.event==='debug'&&row.logs?.v){map.push(-1);continue}
  if(row.event==='damage')hitIndexes.set(i,h++)
  map.push(i++)
 }
 if(h!==report.hits.length||i!==report.events.length)throw Error('战斗日志索引不一致')
 const links=new Map()
 for(const [rawIndex,event] of tape.links||[])if(map[rawIndex]>=0)links.set(map[rawIndex],event)
 const names=new Map()
 for(const [rawIndex,hit] of tape.hitLogs||[]){
  const log=map[rawIndex],index=hitIndexes.get(log)
  if(index==null||names.has(hit))throw Error("命中记录索引不一致")
  names.set(hit,{index,name:report.hits[index][2],log})
 }
 delete tape.hitLogs
 for(const row of tape.entries){
  if(row.log!=null){
   row.log=map[row.log]
   const ev=report.events[row.log]
   if(!ev||ev[0]!==row.frame)throw Error('调试位置偏移，日志事件 '+row.log)
   if(!links.has(row.log))links.set(row.log,row.event)
   if(row.key==='damage'){
    const index=hitIndexes.get(row.log),hit=report.hits[index]
    if(!hit)throw Error('缺少逐击记录')
    if(names.get(row.hit)?.log!==row.log)delete row.hit
    row.hitIndex=index
    row.target=hit[6]
    row.value=hit[7]
    row.unit='damage'
   }
  }
 }
 for(const row of tape.entries){
  if(!row.hit)continue
  const match=names.get(row.hit)
  if(match){
   row.hitIndex=match.index
   const frame=report.hits[match.index][0]
   if(row.frame!==frame)row.hitFrame=frame
   if(row.kind==='hit')row.key=match.name
  }
 }
 const hash=v=>createHash('sha256').update(v).digest('hex')
 tape.links=Array.from(links)
 tape.assets=assets(doc,debug)
 tape.totalFrames=report.frames.length-1
 tape.batchSeed=debug.plan.fixedSeed
 tape.iterations=debug.plan.iterations
 tape.planHash=hash(conf+'\n'+JSON.stringify(doc))
 tape.engine='gcsim '+(out.sim_version||out.simVersion||'local').slice(0,10)+(out.modified?' + 工作区':'')
 tape.ruleHash=doc.rules?.package?.hash||''
 if(report.ruleRun)report.ruleRun.sample=tape.query.sample
 report.trace=tape
 return report
}
module.exports={setup,attach}
