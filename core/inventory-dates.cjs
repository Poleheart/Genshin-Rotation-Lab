'use strict'
const {check,ownerKey,own}=require('./inventory-read.cjs')

// Join dates by character identity only after the equipment and character snapshot has
// been resolved. An obtained file alone must never create a character or trigger a census.
function addObtained(state,docs,rows,changes,options,scope){
  const side=docs.filter(d=>d.meta.format==='obtained')
  const inline=rows.filter(r=>r.kind==='characters'&&r.obtained)
  if(!side.length&&!inline.length)return null
  const main=docs.filter(d=>d.meta.sections.characters!=null)
  const grouped=docs.filter(d=>d.meta.source==='Inventory_Kamera'&&d.meta.format==='good')
  for(const d of side){
    const paired=grouped.filter(m=>m.group!=null&&d.group!=null&&m.group===d.group)
    if(grouped.length&&d.group!=null&&grouped.some(m=>m.group!=null)){
      check(paired.length===1&&grouped.length===1,'获取日期与主文件不属于同一批。请只选同一目录、同一时间的一套文件，或为当前档案单独导入日期。')
    }
  }
  check(side.length<=1,'请只选择一份角色获取日期文件')
  const enabled=scope.includes('characters')&&options.includeDates!==false
  const selected=new Map(),members=new Map(),old=new Map()
  for(const x of state.items)if(x.kind==='characters'&&!x.missing)old.set(x.key,x)
  const writes=new Map(changes.filter(r=>r.item.kind==='characters').map(r=>[r.item.key,r]))
  function include(item){
    if(!item||item.missing)return
    const owner=ownerKey(item.key)
    if(!members.has(owner))members.set(owner,new Map())
    members.get(owner).set(item.key,item)
  }
  for(const r of rows){
    if(r.kind!=='characters'||!r.item||r.file==null||!['新增','更新','沿用','重复'].includes(r.status))continue
    selected.set(r.token,r.item)
    include(writes.get(r.item.key)?.item??old.get(r.item.key))
  }
  if(!main.length)for(const x of old.values())include(x)
  const index=new Map(),list=[]
  function add(x,source){
    // Do not use a filename, UI display name or position as a join key.
    const key=x.key||'unknown.'+list.length
    let r=index.get(key)
    if(!r){
      r={key,name:x.name,main:[],side:[],existing:[],error:''}
      list.push(r);index.set(key,r)
    }
    if(x.error)r.error=x.error
    if(x.day&&!r[source].includes(x.day))r[source].push(x.day)
  }
  for(const r of inline)if(selected.has(r.token))add(r.obtained,'main')
  for(const doc of side)for(const x of doc.dates)add(x,'side')
  for(const [key,targets] of members){
    if(!index.has(key))add({key,name:key==='traveler'?'旅行者':targets.values().next().value.name},'main')
  }
  let changed=0,unmatched=0,missing=0,review=0,unchanged=0,paired=0,skipped=0
  const decisions=options.dateChoices??{}
  for(const r of list){
    const targets=[...(members.get(r.key)?.values()??[])]
    r.existing=[...new Set(targets.map(x=>x.obtained).filter(Boolean))]
    const values=[...new Set([...r.main,...r.side])]
    r.choices=values
    const choice=own(decisions,r.key)
    if(choice!=null)check(choice==='keep'||values.includes(choice),'只能选取当前文件中存在的获取日期')
    if(!enabled){r.status='未选择';skipped++;continue}
    if(choice==='keep'){r.status='保留原状';skipped++;continue}
    if(!targets.length){
      r.status='未匹配';r.error=r.error||(main.length?'本次角色主表中没有该角色':'档案中没有该角色')
      unmatched++;continue
    }
    if(r.main.length===1&&r.side.length===1&&r.main[0]===r.side[0])paired++
    if(!choice&&(r.error||values.length>1||values.length===1&&r.existing.some(v=>v!==values[0]))){
      r.status='待核对';r.error||=values.length>1?'导出文件中的日期不一致':'与已保存的获取日期不同'
      review++;continue
    }
    if(!values.length){r.status='未提供';missing++;continue}
    const day=choice||values[0]
    r.day=day
    if(targets.every(x=>x.obtained===day)){r.status='沿用';unchanged++;continue}
    r.status=r.existing.length?'改日期':'补日期';changed++
    for(const x of targets){
      if(x.obtained===day)continue
      const change=writes.get(x.key)
      if(change)change.item.obtained=day
      else changes.push({status:'补录获取日期',dateOnly:true,item:{...x,obtained:day}})
    }
  }
  return {enabled,changed,unmatched,missing,review,unchanged,paired,skipped,rows:list}
}
module.exports={addObtained}
