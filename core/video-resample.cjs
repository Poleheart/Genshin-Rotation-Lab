'use strict'
const {isMainThread}=require('node:worker_threads')
const paired=require('./video-paired-damage.cjs')
const trials=require('./trial-pool.cjs')
const {replay}=trials
function capacity(plan,count,options={}){
 const {env=process.env,cap=env.ROTATION_VIDEO_WORKERS}=options
 return trials.capacity(plan,count,{...options,cap})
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
function withBatch({run,plan,check,count},compute){
 const native=isMainThread&&run===replay&&check===require('./video-reliability.cjs').check
 const pool=native&&trials.parallel(capacity(plan,count),__filename,'录像复测')
 if(!pool)return compute(serial(run,check))
 function batch(seeds,variants,accept){
  pool.batch({seeds,variants},seeds.length*variants.length,ordered(seeds,variants.length,accept))
 }
 try{return compute(batch)}finally{pool.close()}
}
if(require.main===module)trials.serve(({variants,seeds},index)=>{
 const seed=seeds[Math.floor(index/variants.length)]
 return sample(variants[index%variants.length],seed,replay,require('./video-reliability.cjs').check)
})
module.exports={replay,withBatch,serial,capacity,ordered}
