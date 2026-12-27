'use strict'

// Display dictionaries are plan-local. Opening a plan, comparing two runs
// or sampling an optimizer must not mutate the built-in element catalogue.
const paths={
 'element.apply':'元素附着','reaction.amplify':'增幅原击','reaction.add':'追加基础伤害','reaction.strike':'独立伤害','reaction.product':'延时产物',
 'original.apply':'原版附着','original.match':'原版匹配与倍率','original.consume':'原版匹配与消耗','original.product':'状态与产物',
 'native.amplify':'原生增幅','native.catalyze':'激化','native.transform':'剧变','native.direct':'直接月与星反应','native.special':'间接月与星反应'
}
const kinds={
 stock:'规则命中',stockSkip:'跳过规则',hit:'命中',permit:'允许附着',blocked:'附着被拦截',attach:'元素附着',expire:'附着消退',candidate:'检查反应',unmatched:'未触发反应',
 reaction:'触发反应',nativeMatch:'原生反应',nativeGauge:'附着变化',native:'反应公式',spawn:'生成反应产物',cancel:'产物失效',
 detonate:'反应产物结算',settle:'伤害结算',coreBirth:'生成草原核',coreEnd:'草原核退场'
}
const reasons={disabled:'入口已禁用',gate:'许可条件不满足',icd:'原生附着冷却',cooldown:'元素独立冷却',noAura:'目标没有对应附着',targetGone:'原目标已退场',
 noDamage:'仅附着，没有可修正的原击',bloom:'绽放',bountiful:'丰穰之核',expired:'自然到期',killed:'被移除',burgeon:'烈绽放',hyperbloom:'超绽放'}
const format=n=>Number.isFinite(n)?String(n!==0&&Math.abs(n)<1e-6?+n.toPrecision(6):+n.toFixed(6)):'—'
const isActive=plan=>!!plan?.elementRules&&plan.elementRules.mode!=='native'

function view(api,plan){
 if(!isActive(plan))return api
 const set=plan.elementRules.package?.source
 if(!set)throw Error('元素规则集缺少源图，请重新发布')
 const elements=new Map((set.elements||[]).map(e=>[e.id,e.name]))
 const rx=new Map((set.reactions||[]).map(e=>[e.id,e.name]))
 const rules=new Map((set.original?.reactions||[]).map(r=>[r.id,r]))
 const base=new Map((set.original?.elements||[]).map(e=>[e.id,e.name]))
 const stockTitle=id=>rules.get(id)?.name
 const stockName=id=>base.get(id)||({quicken:'原激化',frozen:'冻结',core:'草原核',burning:'燃烧','dendro-fuel':'燃料'})[id]||cnEle(id)
 const independent=new Set((set.reactions||[]).filter(r=>['reaction.strike','reaction.product'].includes(r.path)).map(r=>r.name))
 const cnEle=(id,full=false)=>elements.has(id)?elements.get(id)+(full?'元素':''):api.cnEle(id,full)
 const cnReaction=k=>rx.get(k)||api.cnReaction(k)
 const cnAura=s=>{
  const [id,x]=String(s).split(/:\s*/)
  return elements.has(id)?cnEle(id,true)+' '+format(+x/25)+' U':api.cnAura(s)
 }
 function request(a){return a['attack-tag']===16&&independent.has(a.abil)}
 function cnHitRx(h){
  const a=h.logs
  return rx.get(a.amp)||rx.get(a.cata)||(request(a)?a.abil:api.cnHitRx(h))
 }
 function cnEvent(r,l){
  const a=l.logs||{}
  if(l.event==='damage'&&request(a))return a.abil
  if(l.msg==='application'&&(elements.has(a.applied_ele)||[...(a.existing||[]),...(a.after||[])].some(x=>elements.has(x.split(':')[0])))){
   const list=v=>v?.map(cnAura).join('、')||'无附着'
   return '目标 '+a.target+' · 施加'+cnEle(a.applied_ele,true)+' '+format(+a.dur/25)+' U　'+list(a.existing)+' → '+list(a.after)
  }
  return api.cnEvent(r,l)
 }
 // Read exactly the conditions visited by the evaluator. The values of
 // short-circuited conditions and unchosen branches must remain unknown.
 const byOwner=new Map()
 function gateReason(r){
  if(!r.preview?.stops?.length)return ''
  const id=r.rule?'original.'+r.rule:r.path?.startsWith('native.')?r.path:r.reaction||r.element
  const code=plan.elementRules.package.code?.[id]
  if(!code)return ''
  if(!byOwner.has(id))byOwner.set(id,new Map(code.map(row=>[row.node,row])))
  const nodes=byOwner.get(id),v=r.preview.values
  function value(op){
   const raw=v[op.node]
   if(op.unit==='boolean')return raw?'是':'否'
   return format(raw)
  }
  function term(n){
   const op=code[n]
   if(op.op==='input'){
    const text=op.ref==='existingRaw'&&r.aura?stockName(r.aura)+'附着量':context[op.ref]||op.ref
    return text+' '+value(op)
   }
   return value(op)
  }
  return r.preview.stops.map(k=>{
   const op=nodes.get(k)
   if(!op)return ''
   if(op.op==='input')return (context[op.ref]||op.ref)+'为'+value(op)
   const symbol=({ge:'≥',gt:'>',le:'≤',lt:'<',eq:'='})[op.op]
   if(symbol)return term(op.args[0])+' '+symbol+' '+term(op.args[1])+'　'+(v[k]?'成立，经过取反':'不成立')
   return k+' 为'+value(op)
  }).filter(Boolean).join('，')
 }
 return {...api,cnEle,cnReaction,cnAura,cnEvent,cnHitRx,stockTitle,stockName,gateReason,
  cnSource:(id,k,t)=>(t===16&&independent.has(k))?k:api.cnSource(id,k,t),
  cnAggregate:(r,i,k)=>independent.has(k)?k:api.cnAggregate(r,i,k)}
}

// Original attachment graphs take raw durability in points. All top-level
// attachment metrics and event descriptions use U, including forecasts.
const displayValue=x=>x.path==='original.apply'?x.value/25:x.value
function describe(api,row,name){
 const x=row,k=x.kind
 const stock=api.stockTitle?.(x.rule)
 const what=stock||(x.reaction?api.cnReaction(x.reaction)||x.reaction:'')||paths[x.path]||''
 const element=x.element?(x.rule?api.stockName(x.element):api.cnEle(x.element,true)):''
 const title=[kinds[k]||k,x.path==='original.apply'?element:what||element,stock?element+' → '+api.stockName(x.aura):'',x.reverse?'反向':''].filter(Boolean).join(' · ')
 const detail=['目标 '+x.target,x.hit?'命中 #'+x.hit:'',x.parent?'源命中 #'+x.parent:'',x.object?'对象 #'+x.object:'',
  x.owner?'归属 '+name(x.owner-1):'',x.only?'仅附着':'',x.reason?reasons[x.reason]||x.reason:'',
  x.from&&x.from!==x.element?api.cnEle(x.from,true)+' → '+element:what?element:'',
  x.incoming?'来量 '+format(x.incoming)+' U':'']
 if(x.aura!=='core'&&(x.aura||k==='attach'||k==='expire')){
  detail.push((x.aura?api.stockName(x.aura):'附着量')+' '+format(x.before||0)+' → '+format(x.after)+' U')
  if(x.spent)detail.push('消耗 '+format(x.spent)+' U')
 }
 if(k==='stock'){
  if(x.aura!=='core')detail.push((x.reaction==='shatter'?'扣除冻结量 ':'消耗系数 ')+format(x.value))
  if(x.path==='original.match')detail.push('效果系数 '+format(x.coefficient||0))
 }
 if(x.reason==='gate')detail.push(api.gateReason?.(x))
 if(x.rule)detail.push('规则 '+x.rule)
 if(k==='attach'&&x.path==='original.apply')detail.push('本次附着 '+format(displayValue(x))+' U')
 if(k==='permit'){
  detail.push('预计附着 '+format(displayValue(x))+' U')
  if(x.path==='original.apply'&&x.preview?.aux)detail.push('衰减时长 '+format(x.preview.aux)+' 帧')
 }
 if(k==='native')detail.push('原生 '+format(x.native),'公式 '+format(x.value),x.applied?'已采用':'仅对照')
 if(['reaction','settle','spawn','detonate'].includes(k))detail.push((x.path==='reaction.amplify'&&k==='reaction'?'增幅倍率 ':k==='settle'?'实际伤害 ':'请求值 ')+format(x.value))
 if(x.due)detail.push((k==='blocked'?'冷却结束':k==='attach'||k==='permit'||k==='coreBirth'?'预计到期':'结算帧')+' F'+x.due)
 return [x.frame,x.actor,'元素与反应',title,detail.filter(Boolean).join('　')]
}
function report(plan,events,seed){
 if(!isActive(plan))return {}
 const {mode,trace,package:pkg}=plan.elementRules
 const records=events.map(e=>e.logs?.element_step).filter(Boolean)
 const counts=Object.create(null)
 for(const v of records)counts[v.kind]=(counts[v.kind]||0)+1
 const first=records.find(x=>x.kind==='native'&&x.preview?.allowed!==false&&x.value!==x.native)
 return {elementRun:{id:pkg.source.id,hash:pkg.hash,name:pkg.source.name,revision:pkg.source.revision,order:pkg.order,
  seed,mode,trace:!!trace,counts,first:first?.seq??null,records}}
}

// A separate, fixed-seed experiment can exercise an entire custom matrix.
// A read-only binding by itself never creates an aura, damage or an object.
function compare(execute,p){
 if(!isActive(p))throw Error('请先选择需要对照的元素规则集')
 const fixedSeed=p.fixedSeed??90317
 const plan={...p,fixedSeed,iterations:1}
 const run=elementRules=>execute({cmd:'run',plan:{...plan,elementRules}})
 const ref=run(null),local=run({...p.elementRules,mode:'local',trace:true})
 const diff=(xs,ys,key)=>{
  for(let i=0;i<Math.max(xs.length,ys.length);i++){
   const a=xs[i],b=ys[i]
   if(!a||!b||JSON.stringify(key(a))!==JSON.stringify(key(b)))return {index:i,native:a?key(a):null,local:b?key(b):null}
  }
  return null
 }
 const describe=r=>({dps:r.dps,total:r.total,hits:r.hits.length,seconds:r.seconds})
 return {fixedSeed,native:describe(ref),local:describe(local),
  hit:diff(ref.hits,local.hits,x=>x.slice(0,8)),
  damage:diff(ref.frames,local.frames,x=>[x[5],x[6]]),
  aura:diff(ref.frames,local.frames,x=>x[8].map(a=>a.slice(0,2))),
  counts:local.elementRun.counts,first:local.elementRun.records.find(x=>x.seq===local.elementRun.first)||null}
}
// Event metrics are impulses. The identity is independent of display names
// and of the sequence number assigned to a particular sample's contact.
function visit(x,fn){
 if(x.kind==='candidate'||x.kind==='unmatched'||x.kind==='stockSkip')return
 const key=x.kind==='native'?x.path:x.rule||x.reaction||x.aura||x.element||'none'
 const base=[String(x.actor),String(x.target),x.kind,key]
 const emit=(metric,v,sum=false)=>{if(Number.isFinite(v))fn([...base,metric],v,sum)}
 emit('count',1,true)
 if(x.incoming!=null)emit('incoming',x.incoming,true)
 if(x.spent!=null)emit('spent',x.spent,true)
 if(['reaction','attach','nativeGauge','expire','stock'].includes(x.kind)&&x.aura!=='core'){
  emit('before',x.before||0)
  emit('after',x.after)
 }
 if(x.kind==='stock'){
  if(x.aura!=='core')emit('drain',x.value)
  if(x.path==='original.match')emit('coefficient',x.coefficient||0)
 }
 if(x.native!=null){emit('native',x.native);emit('delta',x.value-x.native)}
 if(x.due)emit('remaining',x.due-x.frame)
 if(['reaction','native','settle','spawn','detonate','permit'].includes(x.kind))emit('value',displayValue(x),x.kind==='settle')
 if(x.preview){
  emit('allowed',+x.preview.allowed)
  if(x.preview.aux&&x.kind!=='stock')emit('aux',x.preview.aux)
  for(const [id,v]of Object.entries(x.preview.values||{}))emit('node.'+id,v)
  for(const [id,v]of Object.entries(x.inputs||{}))emit('input.'+id,v)
 }
}
function write(row,x){
 if(!row)return
 visit(x,(path,v,sum)=>{
  let o=row.elementRules??=Object.create(null)
  for(const k of path.slice(0,-1))o=o[k]??=Object.create(null)
  const k=path.at(-1)
  o[k]=sum?(o[k]||0)+v:v
 })
}
const fields={drain:'消耗系数',coefficient:'效果系数',count:'次数',incoming:'来量',before:'原附着量',after:'剩余附着量',spent:'消耗量',native:'原生值',delta:'公式与原生之差',
 remaining:'距到期或结算',value:'公式输出',allowed:'许可结果',aux:'请求消耗量'}
const context={epsilon:'最小有效量',incomingRaw:'来量（点）',existingRaw:'已有附着（点）',poise:'削韧值',reacted:'已经反应',converted:'已转化反应',
 pyro:'火附着量',hydro:'水附着量',dendro:'草附着量',electro:'雷附着量',cryo:'冰附着量',quicken:'原激化量',burning:'燃烧量',frozen:'冻结量',fuel:'燃料量',
 bountiful:'丰穰之核',blunt:'钝击',rock:'岩攻击',ready:'结晶冷却结束',frame:'当前帧',actor:'触发者队位',target:'目标编号',actorLevel:'角色等级',em:'元素精通',tag:'伤害类型编号',element:'元素数码',
 levelBase:'等级系数',incoming:'来量',existing:'已有附着量',auraCount:'附着种类数',cooldown:'独立冷却剩余帧',sourceFrame:'来源帧',hit:'命中编号',
 icdGroup:'冷却组编号',icdTag:'附着标签编号',reverse:'反向触发',aura:'附着元素数码',owner:'附着者队位',reactBonus:'反应加成',
 multiplier:'反应倍率',baseBonus:'基础伤害加成',flat:'基础伤害附加值',scaling:'基础属性',talent:'天赋倍率',elevation:'伤害擢升'}
function label(api,plan,actor,target,kind,id,metric){
 const set=plan.elementRules.package.source
 const stock=kind==='stock'?set.original?.reactions?.find(r=>r.id===id):null
 const base=set.original?.elements?.find(e=>e.id===id)
 const reaction=stock||set.reactions?.find(r=>r.id===id)
 const def=kind==='native'?set.native?.find(f=>f.steps[0].id===id):reaction?.formula||base?.formula||set.elements?.find(e=>e.id===id)?.formula
 const lookup=k=>api.stockName?.(k)||set.original?.elements?.find(e=>e.id===k)?.name||({core:'草原核',quicken:'原激化',frozen:'冻结',impact:'冲击'})[k]||k
 const title=stock?stock.name+' · '+lookup(stock.trigger.split('.')[0])+' → '+lookup(stock.aura):(kind==='native'?paths[id]:base?.name||reaction?.name||api.cnReaction(id)||api.cnEle(id,true))||id
 const group='目标 '+target+' · '+title+' · '+(kinds[kind]||kind)
 let name=fields[metric]||metric,unit=''
 if(['before','after','spent','incoming','aux'].includes(metric))unit='U'
 if(metric==='remaining')unit='帧'
 if(metric==='count')unit='次'
 if(metric==='allowed')unit='开关'
 if(metric==='drain'&&stock?.reaction==='shatter'){name='扣除冻结量';unit='点'}
 if(metric==='aux'&&(kind==='permit'||kind==='attach'&&base)){name='持续帧';unit='帧'}
 if(metric==='value'){
  if(kind==='settle'){name='实际伤害';unit='伤害'}
  else if(kind==='permit'){name='预计附着量';unit='U'}
  else if([id,reaction?.path].some(x=>['native.amplify','reaction.amplify'].includes(x))){name='增幅倍率';unit='倍率'}
  else unit='伤害'
 }
 if(metric.startsWith('input.'))name='输入 · '+(context[metric.slice(6)]||metric.slice(6))
 if(metric.startsWith('node.')){
  const key=metric.slice(5)
  const group=def?.groups.find(g=>g.nodes?.some(n=>n.id===key))
  name='节点 · '+(group?group.name+' · '+group.nodes.find(n=>n.id===key).name:key)
 }
 return {name,unit,group,actor:+actor}
}
module.exports={view,report,compare,describe,paths,kinds,isActive,visit,write,label}
