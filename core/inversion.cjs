'use strict'
// Stage 07. One request owns its snapshots, candidate grid, and all its seeds.
// No test-axis evaluation takes place until the training result has been frozen.
const {parameters,grid,digest}=require('./parameters.cjs')
const {api}=require('./bridge.cjs')
const check=(ok,message)=>{if(!ok)throw Error(message)}
const whole=(n,lo,hi)=>Number.isInteger(n)&&n>=lo&&n<=hi
function batch(n,seed){
 check(whole(n,1,1000)&&whole(seed,1,4294967295),'样本数应为 1 至 1000，随机种子应为 1 至 4294967295。')
 return {samples:n,seed}
}
function targets(list,plan,validate,reading=false){
 check(Array.isArray(list)&&whole(list.length,1,128),'每条排轴需要 1 至 128 项观测。')
 return list.map((g,i)=>{
  check(g&&typeof g==='object'&&(g.mode==null||g.mode==='target'),'参数反演需要指定实测目标值。')
  const value=reading?0:g.value,weight=g.weight??1,scale=g.scale??1
  const label=g.label||'观测 '+(i+1)
  check(Number.isFinite(value),label+' 缺少实测值。')
  check(Number.isFinite(scale)&&scale>0&&Number.isFinite(weight)&&weight>0,label+' 误差尺度和权重须为正数。')
  check((g.optional==null||typeof g.optional==='boolean')&&(g.filter==null||typeof g.filter==='string'),label+' 缺省选项或命中过滤条件无效。')
  const target={...g,label,weight,scale,value,mode:'target'}
  validate(target,plan)
  return target
 })
}
function score(goals,prediction){
 const rows=goals.map((g,i)=>{
  const actual=prediction[i],error=actual-g.value,absolute=Math.abs(error)
  const relative=g.value===0?null:absolute/Math.abs(g.value)
  const normalized=error/g.scale
  check([actual,error,normalized].every(Number.isFinite),'观测值或误差超出可计算范围　'+g.label)
  return {label:g.label,expected:g.value,actual,error,absolute,relative:Number.isFinite(relative)?relative:null,
   normalized,scale:g.scale,weight:g.weight,within:absolute<=g.scale}
 })
 const total=goals.reduce((s,g)=>s+g.weight,0)
 const residuals=rows.map(x=>x.normalized*Math.sqrt(x.weight/total))
 const loss=Math.hypot(...residuals)
 check(Number.isFinite(total)&&Number.isFinite(loss),'权重或误差过大。')
 return {loss,rows,residuals,within:rows.filter(r=>r.within).length}
}
function coordinates(binding,vars){
 check(Array.isArray(vars)&&whole(vars.length,1,32),'请选择 1 至 32 个已公开的数值参数。')
 check(new Set(vars.map(x=>x?.id)).size===vars.length,'同一个输入只能设一组上下限。')
 return vars.map(v=>{
  check(v&&typeof v.id==='string'&&Object.keys(v).every(k=>['id','min','max','step'].includes(k)),'仅可指定公开输入编号、上下限和步长。')
  const {meta}=binding.lookup(v.id)
  return {...grid(v,meta),meta}
 })
}
function order(a,b){
 return a.loss-b.loss||a.distance-b.distance||a.seq-b.seq
}
function enumerate(axes,budget,seed,probe){
 const size=axes.reduce((n,v)=>n*BigInt(v.size),1n)
 const limit=Number(size<BigInt(budget)?size:BigInt(budget)),exhaustive=size===BigInt(limit)
 const last=axes.map(a=>a.size-1),origin=axes.map(a=>a.nearest(a.meta.value))
 const at=index=>axes.map(a=>{const n=BigInt(a.size),i=Number(index%n);index/=n;return i})
 let best=null
 const seen=new Set()
 function attempt(z){
  if(seen.size>=limit)return
  const key=z.join(',')
  if(seen.has(key))return
  seen.add(key)
  const distance=Math.hypot(...z.map((i,d)=>(i-origin[d])/(last[d]||1)))
  const row=probe(z,seen.size,limit,distance)
  if(row&&(!best||order(row,best)<0))best=row
  return row
 }
 // Fit a line to the vector of residuals along a segment. Project to the
 // nearest grid point, then run a real simulation: estimates never score.
 function project(a,b){
  if(!a||!b||a===b)return
  const delta=b.residuals.map((r,i)=>r-a.residuals[i])
  const dot=(x,y)=>x.reduce((n,v,i)=>n+v*y[i],0)
  const t=-dot(a.residuals,delta)/dot(delta,delta)
  if(!Number.isFinite(t))return
  const z=a.z.map((x,i)=>Math.min(last[i],Math.max(0,Math.round(x+t*(b.z[i]-x)))))
  attempt(z)
 }
 if(!exhaustive){
  let state=seed>>>0
  const rand=()=>((state=Math.imul(1664525,state)+1013904223>>>0)/4294967296)
  const initial=attempt(origin)
  const lower=attempt(last.map(()=>0))
  const upper=attempt(last)
  project(lower||initial,upper||initial)
  attempt(last.map(v=>Math.round(v/2)))
  let stride=4
  while(seen.size<limit){
   const previous=seen.size
   for(const [i,n] of last.entries()){
    if(n===0||seen.size>=limit)continue
    const pivot=best,z=pivot?.z||origin,h=Math.max(1,Math.ceil(n/stride))
    for(const sign of [-1,1]){
     const x=z.slice()
     x[i]=Math.min(n,Math.max(0,x[i]+sign*h))
     project(pivot,attempt(x))
    }
   }
   // Nonmonotonic responses and disjoint valid regions need fresh points
   // even after local fit reaches a plateau.
   for(let k=0;k<Math.min(8,axes.length+2)&&seen.size<limit;k++){
    const anchor=best
    project(anchor,attempt(axes.map(a=>Math.floor(rand()*a.size))))
   }
   if(previous===seen.size)break
   stride=stride>=Math.max(...last)?4:stride*2
  }
 }
 // Also fills the end of a nearly exhausted grid without rejection loops.
 for(let i=0n;seen.size<limit&&i<size;i++)attempt(at(i))
 return {size:String(size),count:seen.size,exhaustive}
}
function rotationKey(p){
 // Compare the actual action stream, including generated dash/cancel steps
 // and loops. Reformatting or copying this stream to the script tab does not
 // make it a different validation axis. Whitespace inside strings matters.
 const active=p.custom?0:p.steps.find(s=>s.key!=='wait'&&s.key!=='returnpos')?.who??0
 const tokens=api.rotationScript(p).match(/"(?:\\.|[^"\\])*"|#[^\n]*|\/\/[^\n]*|[a-zA-Z0-9_.]+|\S/g)||[]
 return digest([p.team[active]?.id,tokens.filter(k=>!k.startsWith('#')&&!k.startsWith('//'))])
}
function snapshot(plan,run){
 return {...structuredClone(plan),iterations:run.samples,fixedSeed:run.seed}
}
function summary(data){
 if(!data)return null
 if(data.error)return {error:data.error,rows:[]}
 const {loss,rows,within}=data
 return {loss,rows,within}
}
function run(q,progress,dir,ops){
 const {evaluate,metric,validateGoal}=ops
 const s=q.settings||{}
 check(!('pieces' in s)&&!('pieces' in q),'实验模式不能同时修改圣遗物副词条。')
 const train=parameters(q.plan)
 if(q.cmd==='fit-catalog'){
  if(!q.validation)return {parameters:train.catalog}
  const other=parameters(q.validation.plan)
  const shared=new Set(other.catalog.map(x=>x.id))
  return {parameters:train.catalog.map(x=>({...x,compatible:shared.has(x.id)})),
    same:rotationKey(train.plan)===rotationKey(other.plan)}
 }
 const batch1=batch(s.samples,s.seed)
 const read=(plan,goals,b)=>{
  const out=evaluate(plan,goals,b.samples,b.seed,dir)
  const values=goals.map(g=>metric(out,g,'all'))
  check(values.every(Number.isFinite),'样本缺少可用的数值。')
  return values
 }
 if(q.cmd==='fit-measure'){
  const goals=targets(s.goals,train.plan,validateGoal,true)
  let source=train.plan
  if(q.reference){
   source=parameters(q.reference).plan
   check(rotationKey(source)===rotationKey(train.plan)&&source.duration===train.plan.duration&&
    source.targets===train.plan.targets&&digest(source.team.map(c=>c.id))===digest(train.plan.team.map(c=>c.id)),
    '参考方案的队伍、动作、时长或敌人数量不同。请用相同排轴取值。')
  }
  return {...batch1,values:read(source,goals,batch1)}
 }
 check(q.cmd==='fit','未知的实验请求。')
 check(whole(s.budget,1,5000),'搜索预算应为 1 至 5000 组参数。')
 const axes=coordinates(train,s.variables),ids=axes.map(x=>x.meta.id)
 const goals=targets(s.goals,train.plan,validateGoal)
 const trainHash=digest(train.plan)
 const baseline=axes.map(x=>x.meta.value)
 const initial={...batch1,hash:trainHash,title:train.plan.title,goals}
 let holdout
 if(q.validation){
  const v=q.validation
  check(v.plan,'请载入独立验证排轴。')
  const binding=parameters(v.plan)
  check(rotationKey(q.plan)!==rotationKey(v.plan),'验证需要另一条排轴，请调整动作、顺序或次数。')
  for(const a of axes){
   try{binding.lookup(a.meta.id)}catch{throw Error('验证排轴缺少同版本公开输入　'+a.meta.group+' · '+a.meta.name)}
  }
  const b=batch(v.samples??batch1.samples,v.seed??((batch1.seed+2147483647)%4294967295+1))
  holdout={binding,b,goals:targets(v.goals,binding.plan,validateGoal),hash:digest(binding.plan)}
 }
 progress({stage:'测量拟合基准',done:0,limit:s.budget})
 const evaluateAt=(casePlan,items,b)=>score(items,read(casePlan,items,b))
 // A baseline can legitimately lack a timed event. Record that fact and
 // allow other points on the grid, without turning missing data into zero.
 function tryMeasure(p,g,b){
  try{return evaluateAt(p,g,b)}
  catch(e){
   if(e.code||/超时|当前引擎缺少/.test(e.message))throw e
   return {error:e.message.slice(0,480)}
  }
 }
 const base=tryMeasure(train.plan,goals,batch1)
 const valid=[],failures=[]
 let failed=0,best
 const search=enumerate(axes,s.budget,s.seed,(z,seq,limit,distance)=>{
  const values=z.map((v,i)=>axes[i].value(v))
  let row
  try{
   const data=values.every((v,i)=>v===baseline[i])?base:evaluateAt(train.write(ids,values),goals,batch1)
   if(data.error)throw Error(data.error)
   row={z,values,distance,seq,loss:data.loss,residuals:data.residuals}
   valid.push(row)
   if(!best||order(row,best)<0)best=row
  }catch(e){
   if(e.code)throw e
   failed++
   if(failures.length<8)failures.push({values,message:e.message.slice(0,480)})
  }
  progress({stage:'拟合公开参数',done:seq,limit,loss:best?.loss,failed})
  return row
 })
 check(best,'没有可评分的候选。'+(failures[0]?.message||''))
 valid.sort(order)
 const tied=valid.filter(x=>x.loss-best.loss<=1e-10*Math.max(1,best.loss))
 const warnings=[]
 if(base.error)warnings.push('拟合基准无有效观测，未计分。'+base.error)
 if(!search.exhaustive)warnings.push('已达到搜索预算，最优值仅针对已测候选。')
 if(failed)warnings.push(failed+' 组失败候选未参与评分。')
 if(tied.length>1)warnings.push(tied.length+' 组候选误差相同或极接近，请增加能区分它们的观测。')
 if(valid.length>1&&tied.length===valid.length)warnings.push('已测试的有效参数对这些观测没有可区分的影响。')
 if(valid.length===1)warnings.push('只有一组有效候选，无法比较其他参数。')
 if(goals.length<axes.filter(a=>a.size>1).length)warnings.push('观测项少于可变参数数目，建议补充独立观测。')
 const variables=axes.map((a,i)=>{
  const v=best.values[i],boundary=v===a.min||v===a.last
  const alternative=tied.map(x=>x.values[i])
  if(a.last!==a.max)warnings.push(a.meta.name+' 从下限按步长最多取到 '+a.last+'。')
  if(a.size>1&&boundary)warnings.push(a.meta.name+' 最优值位于搜索边界。')
  return {...a.meta,lower:a.min,upper:a.max,step:a.step,last:a.last,size:a.size,best:v,boundary,
   tiedMin:Math.min(...alternative),tiedMax:Math.max(...alternative)}
 })
 progress({stage:'同种子复算',done:0,limit:1})
 const trainPlan=snapshot(train.write(ids,best.values),batch1)
 const repeated=evaluateAt(trainPlan,goals,batch1)
 check(repeated.residuals.every((x,i)=>Math.abs(x-best.residuals[i])<=1e-9*Math.max(1,Math.abs(x))),
  '最优候选复算不一致，已停止生成报告。请检查随机源和规则快照。')
 const training={...initial,base:summary(base),fit:summary(repeated),reproduced:true}
 let validation=null,validationPlan=null
 if(holdout){
  const {binding,b,goals:checks,hash}=holdout
  progress({stage:'独立排轴验证',done:0,limit:1})
  const reference=tryMeasure(binding.plan,checks,b)
  validationPlan=snapshot(binding.write(ids,best.values),b)
  const data=tryMeasure(validationPlan,checks,b)
  validation={...b,hash,title:binding.plan.title,goals:checks,base:summary(reference),fit:summary(data)}
  if(reference.error)warnings.push('验证基准无有效观测。'+reference.error)
  if(data.error)warnings.push('验证失败，未计分。'+data.error)
  else if(data.within<checks.length)warnings.push('验证排轴有 '+(checks.length-data.within)+' 项偏差超出所设尺度，验证结果未用于调参。')
 }else warnings.push('尚未用另一条排轴验证。')
 const report={format:'genshin-rotation/inversion-report',version:1,algorithm:search.exhaustive?'grid':'adaptive',
  ...search,valid:valid.length,failed,failures,ties:tied.length,budget:s.budget,variables,
  leaders:valid.slice(0,8).map(x=>({values:x.values,loss:x.loss})),bestTrial:best.seq,
  trials:valid.map(x=>[x.seq,x.loss,...x.values]).sort((a,b)=>a[0]-b[0]),training,validation,warnings}
 progress({stage:'完成',done:1,limit:1,loss:best.loss,failed})
 return {report,trainPlan,validationPlan}
}
module.exports={run,enumerate,score}
