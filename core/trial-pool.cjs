'use strict'
// Only independent, complete simulations run in parallel. Proposals,
// ranking, progress and the decision to save stay on the caller's thread.
const os=require('node:os')
const {Worker,isMainThread,workerData,MessageChannel,receiveMessageOnPort}=require('node:worker_threads')
const {cpuLimit}=require('./compute.cjs')
const GB=2**30
function replay(plan){
 return require('./bridge.cjs').execute({cmd:'run',plan,spatial:false,decisions:false,series:false,survival:false})
}
function capacity(plan,count,{cpus,free=Math.min(os.freemem(),process.availableMemory?.()??Infinity),env=process.env,cap,minSeconds=30}={}){
 // Each lane holds a native sample and the expanded desktop report.
 // Reserve 2 GiB for the editor and OS, at least 1.5 GiB per lane and
 // one GiB per minute for long samples. A local cap may only lower it.
 const {available,manual}=cpuLimit(cpus,env)
 if(!(available>=6&&free>0)||!(plan.duration>=minSeconds&&plan.duration<=180)||!(count>=4)||plan.targets>4||plan.enemyBlueprint||plan.rules?.trace)return 1
 const limit=/^[1-6]$/.test(cap)?Number(cap):6
 const ram=Math.floor((free/GB-2)/Math.max(1.5,plan.duration/60))
 return Math.max(1,Math.min(limit,manual??limit,count,Math.floor(available/3),ram))
}
function notify(signal){
 Atomics.add(signal,0,1)
 Atomics.notify(signal,0)
}
function serve(run){
 if(isMainThread||!workerData?.localTrials)return
 const {port,signal}=workerData
 const send=value=>{port.postMessage(value);notify(signal)}
 let closed=false
 process.on('exit',()=>{
  if(!closed){
   Atomics.store(signal,1,1)
   notify(signal)
  }
 })
 require('./bridge.cjs')
 port.on('message',job=>{
  if(!job){closed=true;port.close();return}
  const {payload,count,counter}=job
  try{
   while(!Atomics.load(signal,1)){
    const index=Atomics.add(counter,0,1)
    if(index>=count)break
    send({index,result:run(payload,index)})
   }
  }catch{
   Atomics.store(signal,1,1)
   notify(signal)
  }
 })
 send({ready:true})
}
function parallel(lanes,filename,title){
 if(!isMainThread||lanes<2)return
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
   if(Atomics.load(signal,1)||performance.now()-last>timeout)throw Error(title+'进程停止或超时')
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
  // Account for the outer replay pool before starting any child engines.
  const {available,manual}=cpuLimit()
  const limit=Math.max(1,Math.min(Math.floor(Math.min(available,manual??available)/lanes),4))
  for(let i=0;i<lanes;i++){
   const {port1,port2}=new MessageChannel()
   const worker=new Worker(filename,{workerData:{localTrials:true,port:port2,signal},transferList:[port2],
    env:{...process.env,GOMAXPROCS:String(limit)}})
   worker.on('error',()=>{Atomics.store(signal,1,1);notify(signal)})
   ports.push(port1)
  }
  receive(lanes,10000,m=>{if(!m.ready)throw Error(title+'未就绪')})
 }catch{
  // No simulation has begun. Worker creation can be disabled by the host.
  close()
  return
 }
 function batch(payload,count,accept){
  if(!count)return
  const seen=new Uint8Array(count)
  const counter=new Int32Array(new SharedArrayBuffer(4))
  try{
   for(const port of ports)port.postMessage({payload,count,counter})
   receive(count,165000,message=>{
    const i=message.index
    if(!Number.isInteger(i)||i<0||i>=count||seen[i])throw Error(title+'返回了无效或重复的样本')
    seen[i]=1
    accept(message)
   })
  }catch(err){
   close()
   throw err
  }
 }
 return {batch,close}
}
module.exports={capacity,parallel,serve,replay}
