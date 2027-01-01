'use strict'
// Only independent, complete simulations run in parallel. Proposals,
// ranking, progress and the decision to save stay on the caller's thread.
const os=require('node:os')
const {Worker,isMainThread,workerData,MessageChannel,receiveMessageOnPort}=require('node:worker_threads')
const paired=require('./video-paired-damage.cjs')
const GB=2**30
function replay(plan){
 return require('./bridge.cjs').execute({cmd:'run',plan,spatial:false,decisions:false,series:false,survival:false})
}
function capacity(plan,count,{cpus=os.availableParallelism(),free=Math.min(os.freemem(),process.availableMemory?.()??Infinity),cap=process.env.ROTATION_VIDEO_WORKERS}={}){
 // Each lane holds a native sample and the expanded desktop report.
 // Reserve 2 GiB for the editor and OS, at least 1.5 GiB per lane and
 // one GiB per minute for long samples. A local cap may only lower it.
 if(!(cpus>=6&&free>0)||!(plan.duration>=30&&plan.duration<=180)||!(count>=4)||plan.targets>4||plan.enemyBlueprint||plan.rules?.trace)return 1
 const limit=/^[1-6]$/.test(cap)?Number(cap):6
 const ram=Math.floor((free/GB-2)/Math.max(1.5,plan.duration/60))
 return Math.max(1,Math.min(limit,count,Math.floor(cpus/3),ram))
}
function sample({plan,rows,timed=true,probes},seed,run,check){
 const current={...plan,fixedSeed:seed},report=run(current),fault=check(rows,current,report,timed)
 const result={seed,fault,score:paired.snapshot(current,report)}
 if(probes?.length){
  const {energyWindow}=require('./video-reliability.cjs')
  result.readings=probes.map(({step,frame})=>{
   if(fault&&fault.step<step||(plan.steps[step-2]?.at??0)>=frame)return
   return energyWindow(current,report,step-1,frame)
  })
 }
 return result
}
function serial(run,check){
 return (seeds,variants,accept)=>{
  seeds.forEach((seed,i)=>accept(variants.map(v=>sample(v,seed,run,check)),i))
 }
}
function notify(signal){
 Atomics.add(signal,0,1)
 Atomics.notify(signal,0)
}
function serve({port,signal}){
 const send=value=>{port.postMessage(value);notify(signal)}
 let closed=false
 process.on('exit',()=>{
  if(!closed){
   Atomics.store(signal,1,1)
   notify(signal)
  }
 })
 const {check}=require('./video-reliability.cjs')
 require('./bridge.cjs')
 port.on('message',job=>{
  if(!job){closed=true;port.close();return}
  const {seeds,variants,counter}=job
  try{
   while(!Atomics.load(signal,1)){
    const index=Atomics.add(counter,0,1)
    if(index>=seeds.length*variants.length)break
    const seed=seeds[Math.floor(index/variants.length)]
    send({index,result:sample(variants[index%variants.length],seed,replay,check)})
   }
  }catch{
   Atomics.store(signal,1,1)
   notify(signal)
  }
 })
 send({ready:true})
}
function ordered(seeds,width,accept){
 const size=seeds.length*width,results=Array(size)
 let next=0
 return ({index,result})=>{
  if(!Number.isInteger(index)||index<0||index>=size||results[index]||
     !result||result.seed!==seeds[Math.floor(index/width)]||
     result.fault!==null&&(!Number.isSafeInteger(result.fault?.step)||result.fault.step<1)||
     result.score?.seed!==result.seed)
   throw Error('录像复测的种子或版次不一致')
  results[index]=result
  while(next<size&&results[next]){
   next++
   if(next%width===0)accept(results.slice(next-width,next),next/width-1)
  }
 }
}
function parallel(lanes){
 const signal=new Int32Array(new SharedArrayBuffer(8)),ports=[]
 function close(){
  Atomics.store(signal,1,1)
  for(const port of ports){port.postMessage(null);port.close()}
  ports.length=0
 }
 // The bridge is synchronous in both desktop and MCP. Sleep until a
 // small result arrives. Workers never send frame arrays or process logs.
 function receive(count,timeout,consume){
  let last=performance.now()
  while(count>0){
   const seen=Atomics.load(signal,0)
   if(Atomics.load(signal,1)||performance.now()-last>timeout)throw Error('录像复算进程停止或超时')
   for(const port of ports){
    let item
    while((item=receiveMessageOnPort(port))){
     consume(item.message)
     last=performance.now()
     count--
    }
   }
   if(count>0)Atomics.wait(signal,0,seen,500)
  }
 }
 try{
  const gomax=Math.min(Math.floor(os.availableParallelism()/lanes),4)
  const existing=Number(process.env.GOMAXPROCS)
  const limit=Number.isSafeInteger(existing)&&existing>0?Math.min(gomax,existing):gomax
  for(let i=0;i<lanes;i++){
   const {port1,port2}=new MessageChannel()
   const worker=new Worker(__filename,{workerData:{videoBatch:true,port:port2,signal},transferList:[port2],
    env:{...process.env,GOMAXPROCS:String(limit)}})
   worker.on('error',()=>{Atomics.store(signal,1,1);notify(signal)})
   ports.push(port1)
  }
  receive(lanes,10000,m=>{if(!m.ready)throw Error('录像复测未就绪')})
 }catch{
  // No simulation has begun. Worker creation can be disabled by the host.
  close()
  return
 }
 function batch(seeds,variants,accept){
  if(!seeds.length||!variants.length)return
  const counter=new Int32Array(new SharedArrayBuffer(4))
  try{
   for(const port of ports)port.postMessage({seeds,variants,counter})
   receive(seeds.length*variants.length,165000,ordered(seeds,variants.length,accept))
  }catch(err){
   close()
   throw err
  }
 }
 return {batch,close}
}
function withBatch({run,plan,check,count},compute){
 let pool
 const local=serial(run,check)
 const native=isMainThread&&run===replay&&check===require('./video-reliability.cjs').check
 const lanes=native?capacity(plan,count):1
 if(lanes>1)pool=parallel(lanes)
 try{return compute(pool?.batch??local)}finally{pool?.close()}
}
if(!isMainThread&&workerData?.videoBatch===true)serve(workerData)
module.exports={replay,withBatch,serial,capacity,ordered}
