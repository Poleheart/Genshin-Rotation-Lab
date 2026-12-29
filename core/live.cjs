'use strict'
// A single stdin/stdout transport for the desktop. Do not
// persist private source plans, open sockets, or receive engine file paths.
const {api,blueprintArgs}=require('./bridge.cjs')
const fs=require('node:fs'),os=require('node:os'),path=require('node:path')
const {spawn}=require('node:child_process')
const {createInterface}=require('node:readline')
const {once}=require('node:events')
function start(plan,id){
 if(!/^[a-zA-Z0-9_-]{1,96}$/.test(id))throw Error('无效的会话编号')
 const p={...plan,iterations:1}
 if(!Number.isSafeInteger(p.fixedSeed))throw Error('启动录制前请选择固定种子')
 const config=api.config(p)
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'rotation-live-'))
 const clean=()=>fs.rmSync(dir,{force:true,recursive:true,maxRetries:3})
 try{
  fs.writeFileSync(path.join(dir,'live.txt'),config)
  const flags=['-c','live.txt','-lab-live',id,'-lab-seed',String(p.fixedSeed),...blueprintArgs(p,dir)]
  const proc=spawn(path.resolve(__dirname,'../engine/gcsim.exe'),flags,{cwd:dir,windowsHide:true,stdio:'pipe'})
  let error=''
  proc.stderr.setEncoding('utf8')
  proc.stderr.on('data',chunk=>{error=(error+chunk).slice(-1800)})
  proc.stdin.on('error',e=>{if(e.code!=='EPIPE')error+=e.message})
  const lines=createInterface({input:proc.stdout,crlfDelay:Infinity})[Symbol.asyncIterator]()
  const done=once(proc,'close').then(([code,signal])=>{
   if(code!==0)throw Error(error.trim()||'引擎意外停止 '+(code??signal))
  }).finally(clean)
  done.catch(()=>{})
  async function next(){
   const {done:ended,value}=await lines.next()
   if(ended){await done;throw Error('会话已结束')}
   let reply
   try{reply=JSON.parse(value)}catch{throw Error('无法读取帧信息 '+value.slice(0,190))}
   if(reply.id!==id)throw Error('引擎返回了其他会话的数据')
   return reply
  }
  return {
   proc,done,id,
   open:next,
   async send(input){
    if(proc.exitCode!=null){await done;throw Error('会话已结束')}
    const packet=JSON.stringify(input)
    if(Buffer.byteLength(packet)>4*1024*1024-2)throw Error('单次输入过长')
    proc.stdin.write(packet+'\n')
    return next()
   },
   async close(){proc.stdin.end();await done}
  }
 }catch(e){clean();throw e}
}
// Live additions pass through the same compiler as a saved recording.
// No target/hit data is accepted as input. The driver enforces seq and frame.
function added(p,delta){
 if(!p.interactive||p.interactive.enabled===false||p.custom)throw Error('未启用交互轨道')
 const t={version:1,initial:p.interactive.initial,moves:delta.moves||[],aims:delta.aims||[],sweep:p.interactive.sweep}
 const q={...p,interactive:t,steps:delta.steps||[],cycles:1}
 for(const s of q.steps){
  if(!s.sid||!Number.isInteger(s.who)||s.who<0||s.who>=q.team.length||!(s.at>0)||!Number.isInteger(s.times)||s.times<1||s.times>36000)throw Error('录入动作不完整')
 }
 const {actions,gestures}=require('./interactive.cjs').compile(q)
 return {actions,gestures,before:delta.before??''}
}
function translate(p,b){
 if(b.row){
  b.state=api.cnFrameAction(p,{active:b.row[0],state:b.row[3]})
  b.auras=(b.row[7]||[]).map(a=>(a[1]||[]).map(api.cnAura).join('、'))
 }
 for(const shot of b.attacks||[]){
  if(!shot.hostile)shot.name=api.cnSource(p.team[shot.actor]?.id,shot.name)
  shot.element=api.cnEle(shot.element,true)
 }
 if(b.hits?.length){
  const display=require('./element-rules.cjs').view(api,p)
  for(const h of b.hits){
   const meta=h[8]
   if(meta){
    const reaction=display.cnHitRx({logs:{amp:meta.amp,cata:meta.cata,'attack-tag':meta.tag,abil:h[2]}})
    if(reaction&&reaction!=='—')meta.reaction=reaction
    delete meta.amp;delete meta.cata;delete meta.tag
   }
   if(meta?.kind!=='feedback')h[2]=api.cnSource(p.team[h[1]]?.id,h[2])
   h[3]=display.cnEle(h[3],true)
  }
 }
 return b
}
async function main(){
 const input=createInterface({input:process.stdin,crlfDelay:Infinity})
 let live,plan
 try{
  for await(const line of input){
   if(line.length>32*1024*1024)throw Error('会话消息过大')
   const query=JSON.parse(line.replace(/^\uFEFF/,''))
   let b
   if(!live){
    plan=query.plan
    live=start(plan,query.id)
    b=await live.open()
   }else{
    if(query.until==='cancel'&&query.id===live.id)break
    if(query.append){
     try{Object.assign(query,added(plan,query.append))}
     catch(e){
      process.stdout.write(JSON.stringify({id:live.id,error:e.message})+'\n')
      continue
     }
     delete query.append
    }
    b=await live.send(query)
   }
   if(!process.stdout.write(JSON.stringify(translate(plan,b))+'\n'))await once(process.stdout,'drain')
   if(b.end)break
  }
 }finally{
  input.close()
  process.stdin.pause()
  if(live)await live.close()
 }
}
module.exports={start,translate,added}
if(require.main===module)main().catch(e=>{process.stderr.write(e.message);process.exitCode=1})
