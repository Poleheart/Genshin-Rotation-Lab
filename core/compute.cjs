'use strict'
const os=require('node:os')

// Only local process settings affect scheduling. Do not persist host capacity
// in a plan, exported config, trace digest or release comparison.
function cpuLimit(cpus=os.availableParallelism(),env=process.env){
 const inherited=Number(env.GOMAXPROCS)
 const available=Math.max(1,Math.min(cpus,Number.isSafeInteger(inherited)&&inherited>0?inherited:cpus))
 const requested=Number(env.ROTATION_WORKERS)
 const manual=Number.isSafeInteger(requested)&&requested>=1&&requested<=32?requested:undefined
 return {available,manual}
}
function budget(samples,{cpus,env=process.env}={}){
 const {available,manual}=cpuLimit(cpus,env)
 // Beyond eight workers the desktop benchmark mostly added GC pressure.
 // Leave headroom on small machines. A parent (e.g. video trials) can
 // impose a lower ceiling; never expand its CPU budget.
 const limit=manual??Math.max(1,Math.min(8,available-1))
 const workers=Math.min(available,limit,Number.isSafeInteger(samples)&&samples>0?samples:1)
 const procs=Math.min(available,limit,Math.max(4,workers))
 return {workers,env:{...env,GOMAXPROCS:String(procs)}}
}
module.exports={budget,cpuLimit}
