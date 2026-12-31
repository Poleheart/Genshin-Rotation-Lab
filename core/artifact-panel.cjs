'use strict'
// Match observations with combinations of real rolls. Never infer a free
// bonus or adjust a character/weapon curve to fit a panel.
const {settlePiece}=require('./rolls.cjs')
const columns=[
 ['hp','生命上限',1,0],['atk','攻击力',8,2],['def','防御力',9,2],
 ['cr','暴击率 %',12,2],['cd','暴击伤害 %',13,2],['er','充能效率 %',11,2],['em','精通',10,0]
]
const limit=256
const check=(ok,message)=>{if(!ok)throw Error(message)}
const round=(v,places)=>Math.round((v+1e-8)*10**places)/10**places
function observations(input,team){
 if(input==null)return team.map(()=>({}))
 check(Array.isArray(input)&&input.length===team.length,'请为每个队员提供一组读数，未测角色可留空。')
 return input.map(row=>{
  check(row&&typeof row==='object'&&!Array.isArray(row),'请检查面板读数。')
  for(const [key,value] of Object.entries(row)){
   const col=columns.find(x=>x[0]===key)
   check(col,'未知的面板项目。')
   check(Number.isFinite(value)&&value>=0&&value<=1e8&&round(value,col[3])===value,
     col[1]+(col[3]?'请填非负数，最多两位小数。':'请填非负整数。'))
  }
  return row
 })
}
function panel(row){
 return Object.fromEntries(columns.map(([key,,index,digits])=>{
  check(Number.isFinite(row?.[index]),'缺少开局角色属性，请检查引擎版本。')
  return [key,round(row[index],digits)]
 }))
}
const agrees=(actual,want)=>Object.keys(want).every(key=>actual[key]===want[key])
function variants(piece,mod){
 const groups=[]
 const resolved=settlePiece(piece,mod,g=>groups.push(g))
 if(resolved.mode!=='estimate')return [[]]
 // Keep one full allocation of roll counts together. A cross-product of
 // all row candidates would accept combinations with too many upgrades.
 const rows=[],seen=new Set(),chosen=[]
 piece.subs.forEach(([key],index)=>{if(key)rows.push({index,key,...resolved.rows[rows.length+1]})})
 const choices=[]
 function visit(group,i){
  if(i===rows.length){
   const hash=chosen.join(',')
   if(!seen.has(hash)){
    seen.add(hash)
    choices.push(rows.flatMap((r,j)=>r.candidates?[{index:r.index,key:r.key,base:r.value,value:chosen[j]/100}]:[]))
   }
   return
  }
  for(const v of group[i]){
   chosen[i]=v
   visit(group,i+1)
  }
 }
 for(const group of groups)visit(group,0)
 return choices
}
function alternatives(member){
 let states=[{patch:[],totals:{},count:1,cost:0}]
 for(const [slot,piece] of member.pieces.entries()){
  const options=variants(piece,member.equipment?.[piece.set])
  if(options.length===1&&!options[0].length)continue
  const next=new Map()
  for(const values of options)for(const state of states){
   const totals={...state.totals},patch=state.patch.slice()
   let cost=state.cost
   for(const item of values){
    const diff=Math.round((item.value-item.base)*100)
    totals[item.key]=(totals[item.key]||0)+diff
    cost+=Math.abs(diff)
    patch.push({...item,slot})
   }
   // The engine sums artifacts by stat before combat. Identical totals
   // always simulate identically even if individual pieces are ambiguous.
   const key=JSON.stringify(totals),prev=next.get(key)
   if(prev&&prev.cost<=cost)prev.count+=state.count
   else next.set(key,{totals,patch,cost,count:state.count+(prev?.count||0)})
   check(next.size<=limit,'候选合计超过 '+limit+' 组。请先将已知的词条填到两位小数后再核对。')
  }
  states=[...next.values()]
 }
 return states.sort((a,b)=>a.cost-b.cost)
}
function apply(member,choice){
 const copy=structuredClone(member)
 // A constraint on one line can change the roll counts available to its
 // neighbours. Try the smallest edit first and check the whole piece.
 const edits=new Set()
 for(const {slot,index,value,base} of choice.patch){
  if(value===base)continue
  copy.pieces[slot].subs[index][1]=value
  edits.add(slot)
 }
 for(const slot of edits){
  const piece=copy.pieces[slot],wanted=choice.patch.filter(x=>x.slot===slot)
  const {rows}=settlePiece(piece,member.equipment?.[piece.set])
  if(wanted.every(x=>rows.some(r=>r.key===x.key&&r.value===x.value)))continue
  for(const {index,value} of wanted)piece.subs[index][1]=value
 }
 return copy
}
function calibrate(q,api,dir,evaluate,progress){
 const source=q.plan
 api.validate(source)
 const plan=structuredClone(source),targets=observations(q.observed,plan.team)
 const seed=plan.fixedSeed??7741
 const read=()=>{
  // The character editor is also available before the first action.
  // Supply a harmless first frame for this probe only. Never export it.
  const probe=!plan.steps.length&&!plan.custom&&(!plan.interactive||plan.interactive.enabled===false)?
    {...plan,steps:[api.step(0,'wait',1)]}:plan
  const out=evaluate(probe,[{kind:'frame',frame:0}],1,seed,dir)
  return out.samples[0].frames[0][6].map(panel)
 }
 const initial=read(),rows=[]
 let success=true,changes=0
 for(const [who,member] of plan.team.entries()){
  const want=targets[who],asked=Object.keys(want).length
  const item={who,name:api.chars[member.id]?.name||member.id,before:initial[who],asked,attempts:0,matches:0,changes:[]}
  rows.push(item)
  if(!asked)continue
  const choices=alternatives(member)
  let selected
  for(const candidate of choices){
   plan.team[who]=apply(member,candidate)
   const frame=read(),observed=frame[who]
   progress({stage:item.name+' · 核对面板',done:++item.attempts,limit:choices.length})
   if(!agrees(observed,want))continue
   item.matches+=candidate.count
   selected??=candidate
  }
  if(!selected){
   success=false
   plan.team[who]=member
   continue
  }
  plan.team[who]=apply(member,selected)
  for(const {slot,key,index,base,value} of selected.patch){
   if(base===value)continue
   const attr=api.stats[key].replace(/ %$/,''),suffix=api.stats[key].endsWith('%')?'%':''
   item.changes.push(api.parts[slot]+' · '+attr+' '+member.pieces[slot].subs[index][1]+suffix+' → '+value+suffix)
   changes++
  }
 }
 const measured=rows.reduce((n,row)=>n+row.asked,0)
 // Recheck all targets at once, including any effects between members.
 const actual=measured?read():initial
 let passed=0
 for(const item of rows){
  const who=item.who,want=targets[who]
  item.after=actual[who]
  item.missed=Object.keys(want).filter(k=>actual[who][k]!==want[k])
  passed+=item.asked-item.missed.length
 }
 const accepted=measured>0&&success&&measured===passed
 const summary=!measured?'填入实测读数，没显示的项目可留空。':
  !accepted?'仅匹配 '+passed+' / '+measured+' 项。请核对等级、装备、前台角色和开局增益。未生成副本。':
  '已核对 '+passed+' / '+measured+' 项。'+(changes?'按候选值另存，原方案保持不变。':'当前模拟已匹配这些读数。')
 const notes=rows.filter(r=>r.asked).map(r=>{
  const status=r.missed.length?'不符 · '+r.missed.map(k=>api.stats[k]).join('、'):
   !r.matches?'未匹配':r.matches===1?'1 种组合可匹配':r.matches+' 种组合可匹配，以下为其中一种'
  return [r.name+'　'+status,...r.changes].join('\n')
 })
 const result={columns:columns.map(([key,label,,digits])=>({key,label,digits})),rows,accepted,summary,notes,passed,measured,changes}
 if(accepted&&changes){
  // Only change measured characters, leaving unrelated data
  // (including actions and random seed) unchanged.
  plan.title=(plan.title||'排轴')+' · 面板校准'
  result.copy=plan
 }
 return result
}
module.exports={calibrate,alternatives}
