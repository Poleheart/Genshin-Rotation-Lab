'use strict'
// Compare two virtual copies of the *same* authored action. Never infer an
// animation gate from a damage timestamp or alter the key margins to match it.
const {prepare,timeline}=require('./action-macro.cjs')
const {args}=require('./interactive.cjs')
const check=(v,reason)=>{if(!v)throw Error(reason)}
const field='verdict2_hit'
const normal=23

function compare(execute,q){
 const {plan,action,candidate}=q
 check(plan&&!plan.custom&&Array.isArray(plan.steps),'请在动作编辑器打开方案')
 check(Number.isInteger(candidate)&&candidate>=1&&candidate<=600,'候选命中帧须是 1 至 600 的整数')
 const index=action?.index
 const step=plan.steps[index]
 check(Number.isInteger(index)&&step?.key==='skill'&&action.actor===step.who&&action.stage==='二段'&&
  !action.auto&&!action.after&&Number.isInteger(action.ordinal),'请重新选中第二段裁灭')
 check(step.times===1&&((step.zone??1)!==1||(plan.cycles||1)===1),
  '这一步会重复施放。请先在排轴里把本次二段单独拆成一步，移到只执行一次的分区')
 // The step parameter is deliberately the only editable value. Preserve
 // unrelated arguments byte-for-byte, including their original order.
 const parts=(step.params||'').split(',').filter(Boolean)
 check(parts.every(t=>/^[a-zA-Z0-9_]+=-?\d+$/.test(t)),'请先检查该步的动作参数')
 const parsed=args(step.params),current=parsed[field]||normal
 const base=parts.filter(t=>!t.startsWith(field+'='))
 const seed=plan.fixedSeed>0?plan.fixedSeed:74581
 const options={...q.options,scope:'all',cycle:0,selection:[]}
 function one(offset){
  const params=(offset===normal?base:[...base,field+'='+offset]).join(',')
  const steps=plan.steps.slice()
  steps[index]={...step,params}
  const sample={...plan,steps,iterations:1,fixedSeed:seed}
  const r=execute({cmd:'run',plan:sample,decisions:false,spatial:false,series:false})
  const tape=prepare(sample,r)
  const casts=tape.rows.filter(x=>x.index===index&&!x.auto&&!x.after)
  check(casts.length===1,'该步在对照样本里没有唯一一次施放，请检查轮次、模拟时长及可用状态')
  const x=casts[0],next=tape.rows[x.ordinal+1]
  check(x.ordinal===action.ordinal&&x.actor===action.actor&&x.stage==='二段'&&
   x.timingTrial&&x.timingTrial!=='repeated'&&
   x.cycle===action.cycle&&x.repeat===action.repeat,
   '完整排轴中未找到对应的第三枪接二段裁灭。直接连按 E 或截掉中间动作不适用')
  const first=x.contacts?.frames?.[0]
  const keys=timeline(tape,options)
  const stroke=keys.strokes.find(s=>s.ordinal===x.ordinal)
  check(stroke,'缺少该步的完整按键记录')
  return {params,keys:keys.strokes,summary:{start:x.frame,delay:first??null,
   hit:first==null?null:x.frame+first,contacts:x.contacts?.count??0,next:next?.frame??null,
   nextLabel:next?.label??'',press:stroke.tryAt,strokes:keys.strokes.length,errors:keys.errors.length,
   damage:r.total,hits:r.hits.length,dps:r.dps}}
 }
 const left=one(normal)
 check(left.summary.delay!=null,'默认组没有关联伤害。请检查目标、命中范围和本次动作是否被打断')
 check(left.summary.delay===normal,'默认组的首击不是 23 帧，可能使用了不同的技能模组、弹道或额外伤害。请先核对该步')
 const right=candidate===normal?left:one(candidate)
 let changed=0,firstDiff=null
 const n=Math.max(left.keys.length,right.keys.length)
 for(let i=0;i<n;i++){
  const a=left.keys[i],b=right.keys[i]
  if(!a||!b||a.down!==b.down||a.up!==b.up||a.button!==b.button){
   if(!changed)firstDiff=i+1
   changed++
  }
 }
 const before=left.summary,after=right.summary
 const issue=after.delay==null?'候选组未记录本次伤害，检查命中目标、取消动作和模拟时长':
  after.delay!==candidate?'候选首击未落在指定帧，请核对命中归属或重新生成支持该参数的角色蓝图':
  before.start!==after.start?'本次起手帧也发生变化，无法隔离命中时序':
  right.params===(step.params||'')?'当前排轴已经使用该参数，无需重复另存':''
 return {index,seed,current,candidate,params:right.params,before,after,changed,firstDiff,
  issue,canSave:!issue,seeded:plan.fixedSeed===seed,damageDelta:after.damage-before.damage}
}
module.exports={compare}
