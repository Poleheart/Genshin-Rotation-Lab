'use strict'
const {randomUUID}=require('node:crypto')
const {read,rollEvidence,strictJson,convertRow,check,int,kinds,material}=require('./inventory-read.cjs')
const isGear=x=>x.kind==='weapons'||x.kind==='artifacts'
const kindKey=x=>x.kind+'|'+x.key+(x.kind==='materials'?'|'+x.state:x.kind==='artifacts'?'|'+[x.star,x.slot,x.main].join('|'):'')
const sorted=a=>a.slice().sort(([a],[b])=>a.localeCompare(b))
function fingerprint(x){
  if(!isGear(x))return kindKey(x)
  return kindKey(x)+'|'+x.level+'|'+(x.kind==='weapons'?x.refine+'|'+x.cap:JSON.stringify(sorted(x.subs)))
}
const equipped=x=>isGear(x)&&x.location&&!x.missing?x.location+'|'+(x.slot??'weapon'):null
const id=()=>randomUUID().replaceAll('-','')
function index(items,field){
  const map=new Map()
  for(const x of items){
    const key=field(x)
    if(!map.has(key))map.set(key,[])
    map.get(key).push(x)
  }
  return map
}
function matchingReason(a,b){
  if(a.kind==='weapons'){
    if(b.refine>a.refine)return '可能精炼'
    if(b.refine===a.refine&&b.level>=a.level&&b.cap>=a.cap)return '可能升级'
    return ''
  }
  const stats=new Map(b.subs)
  if(b.level<a.level||!a.subs.every(([k])=>stats.has(k)))return ''
  return b.level>a.level&&a.subs.every(([k,v])=>stats.get(k)>=v)?'可能强化':'可能重塑'
}
function eligible(old,next){
  return old&&kindKey(old)===kindKey(next)&&(fingerprint(old)===fingerprint(next)||matchingReason(old,next))
}
// 库存不保留原文、路径、任意字符串或其他分区。纠错历史只留可识别字段的数值。
function observations(raw){
  const result=[]
  function visit(x){
    if(result.length>=24)return
    if(Number.isFinite(x)&&Math.abs(x)<=2147483647)result.push(x)
    if(x&&typeof x==='object')for(const [k,v] of Object.entries(x)){
      if(['mainStatValue','value','initialValue','level','rarity','star','refinement','count','auto','skill','burst'].includes(k)||/^subStat\dValue$/.test(k)){
        if(typeof v==='string'&&/^\d{1,6}(\.\d{1,9})?$/.test(v))visit(+v)
        else if(typeof v==='number')visit(v)
      }else if(/^(?:\d+|substats|normalTags|unactivatedSubstats|mainTag|talent)$/.test(k))visit(v)
    }
  }
  visit(raw)
  return result
}
function mergeItem(old,next,token){
  const out={...old,...next,id:old?.id??token,missing:false}
  for(const k of ['location','lock','astralMark','elixirCrafted','omit','mark','date'])if(next[k]==null&&old?.[k]!=null)out[k]=old[k]
  if(!next.sourceTag)delete out.sourceTag
  if(old&&next.kind==='artifacts'&&fingerprint(old)===fingerprint(next)){
    if(next.totalRolls==null&&old.totalRolls!=null)out.totalRolls=old.totalRolls
    if(!next.initialValues.length&&old.initialValues?.length)out.initialValues=old.initialValues
    if(!next.unactivated.length&&old.unactivated?.length)out.unactivated=old.unactivated
    if(out.initialValues!==next.initialValues||out.totalRolls!==next.totalRolls)
      Object.assign(out,rollEvidence(out.star,out.level,out.main,out.value,out.subs,out.initialValues,out.totalRolls))
  }
  return out
}
function sameFields(a,b){
  if(!a)return false
  const skip=new Set(['source','updated','date','units','derived'])
  return Object.keys(b).filter(k=>!skip.has(k)).every(k=>JSON.stringify(a[k])===JSON.stringify(b[k]))&&(!b.date||b.date===a.date)
}
function review(row,reason,choices=[]){
  row.status='复核'
  row.reason=reason
  row.candidates=choices
  row.apply=false
}
function preview(state,files,options={}){
  check(Array.isArray(state?.items),'背包快照无效')
  const docs=read(files,options), rows=[], scope=options.scope??kinds
  check(Array.isArray(scope)&&scope.length&&scope.every(k=>kinds.includes(k)),'至少选择一个有效分区')
  const byId=new Map(state.items.map(x=>[x.id,x]))
  const exact=index(state.items,fingerprint), families=index(state.items,kindKey)
  const used=new Set(), scanned=new Set(), seenFiles=new Set()
  const completed=new Set(state.receipts??[]), active=new Set()
  const decisions=options.decisions??{}, fixes=options.fixes??{}
  for(const [file,{meta,rows:entries}] of docs.entries()){
    const duplicate=seenFiles.has(meta.digest)
    seenFiles.add(meta.digest)
    for(const k of scope)if(meta.sections[k]!=null)scanned.add(k)
    for(const [n,entry] of entries.entries()){
      const token=file+'.'+n, receipt=meta.digest+'.'+entry.kind
      const decision=decisions[token]||'', correction=fixes[token]
      let converted=entry
      if(correction!=null&&!entry.excluded){
        check(typeof correction==='string'&&correction.length<=16384,'纠错仅接受单行 JSON 记录，最长 16 KiB')
        converted=convertRow({...entry,raw:strictJson(correction)},meta,options)
      }
      const row={...converted,file,token,receipt,entryIndex:n,decision,corrected:correction!=null,apply:false}
      if(correction!=null)row.observed=observations(entry.raw)
      rows.push(row)
      if(!scope.includes(row.kind)||decision==='skip'||row.excluded){row.status='跳过';row.reason=row.error||'未选择这一行或分区';continue}
      if(row.error){row.status='无法识别';row.reason=row.error;continue}
      if(duplicate||(completed.has(receipt)||completed.has(receipt+'.'+n))&&!options.repeat&&!correction&&!decision){
        row.status='重复';row.reason='同一文件的本行或分区已处理';continue
      }
      active.add(row.kind)
      if(row.ignored){row.note='另有 '+row.ignored+' 个未映射字段，仅保留已识别字段'}
      if(row.item.usable===false)row.note='已知套装，引擎暂无此效果。仅保存，不能参与试配'
      if(row.item.omit)row.note='来源已标记忽略，不参与试配'
    }
  }
  // 同一分区可分不同文件导入。相同实例跨文件或同一材料有多份快照时，要求先解决冲突。
  const pending=rows.filter(r=>!r.status)
  for(const group of index(pending,r=>fingerprint(r.item)).values()){
    const mixed=group.some(r=>r.file!==group[0].file)
    if(group.length>1&&(!isGear(group[0].item)||mixed)){
      const explicit=group.filter(r=>r.decision==='new'||r.decision==='accept'||r.decision.startsWith('link:'))
      if(!isGear(group[0].item)&&explicit.length>1)throw Error('同名角色或同一材料只能确认一条快照')
      for(const r of group)if(!explicit.includes(r))review(r,mixed?'多个文件可能重复，请选择要保留的行':'同一角色或材料在本批中重复，请只确认一条')
    }
  }
  // 手动关联优先锁定实例。其余只把装备者作为同指纹候选之间的排序依据。
  for(const row of pending){
    if(!row.decision.startsWith('link:')||row.status)continue
    const existing=byId.get(row.decision.slice(5))
    check(isGear(row.item)&&eligible(existing,row.item)&&!used.has(existing.id),'关联对象已改变、不可达或同一件被重复指定')
    row.target=existing.id;used.add(existing.id)
  }
  const available=index(state.items,x=>fingerprint(x)+'|'+(x.location??''))
  function pair(row,list){
    if(row.status||row.target||row.decision==='new'&&isGear(row.item))return
    let candidate
    while(list?.length){
      const item=list.pop()
      if(!used.has(item.id)){candidate=item;break}
    }
    if(!candidate)return
    row.target=candidate.id
    used.add(candidate.id)
  }
  const paired=new Map([...exact].map(([k,v])=>[k,v.slice()]))
  for(const row of pending)pair(row,available.get(fingerprint(row.item)+'|'+(row.item.location??'')))
  for(const row of pending)pair(row,paired.get(fingerprint(row.item)))
  for(const row of pending){
    if(row.status)continue
    const item=row.item, old=byId.get(row.target)
    if(old&&isGear(item)&&(old.source!==item.source||old.sourceTag!==item.sourceTag)&&!row.decision){
      review(row,'不同来源的词条相同，请确认是否为同一件',[old.id]);continue
    }
    if(!old&&isGear(item)&&row.decision!=='new'){
      const family=families.get(kindKey(item))||[]
      const options=[]
      for(const prev of family){
        if(used.has(prev.id)||!matchingReason(prev,item))continue
        options.push(prev)
        if(options.length===32)break
      }
      if(options.length){
        review(row,matchingReason(options[0],item)+'，请确认关联旧件或作为新件。最多列出 32 件',options.map(x=>x.id))
        continue
      }
    }
    if(item.kind==='materials'){
      if(options.delta){
        check(['add','subtract'].includes(options.delta),'材料流水方向不正确')
        if(item.count==null||old?.count==null||old?.missing){
          review(row,'流水要求现有数量和增减数量均已核实');continue
        }
        item.count=int(old.count+item.count*(options.delta==='add'?1:-1),0,2147483647,'流水后库存')
      }
      if(old?.count!=null&&item.count==null&&!row.decision){
        review(row,'本次未提供数量，确认后才会把已核实库存改为未知');continue
      }
    }
    if(old?.date&&item.date&&item.date<old.date&&!row.decision){
      review(row,'采样日期早于本机记录，请核对');continue
    }
    row.target=old?.id??id()
    row.next=mergeItem(old,item,row.target)
    row.status=!old?'新增':sameFields(old,row.next)?'沿用':'更新'
    row.apply=row.status!=='沿用'
    if(row.status==='沿用'&&row.corrected)row.apply=true
  }
  const candidates=rows.filter(r=>r.next&&equipped(r.next))
  for(const group of index(candidates,r=>equipped(r.next)).values()){
    if(group.length>1){
      for(const row of group)review(row,'同一装备者的部位已被本批另一件占用，请跳过或纠正其中一件')
    }
  }
  const slots=new Map(state.items.filter(equipped).map(x=>[equipped(x),x]))
  // 若某个交换被跳过，重新验证受影响的交换，直至没有一格多件。
  let changed=true
  while(changed){
    changed=false
    const moving=new Set(rows.filter(r=>r.apply).map(r=>r.target))
    for(const row of candidates){
      if(!row.apply)continue
      const prev=slots.get(equipped(row.next))
      if(!prev||prev.id===row.target||moving.has(prev.id))continue
      if(options.takeover?.includes(row.token)){
        row.vacate=prev.id
        continue
      }
      review(row,'原装备仍占用此部位，确认解除旧装备关系才能更新')
      row.occupied=prev.id;changed=true
    }
  }
  for(const row of rows)if(row.apply&&row.vacate)used.add(row.vacate)
  // 重复文件不会参加本次全量盘点。整区都已处理时，避免将旧库存再次列作“未扫描到”。
  const unresolved=new Set(rows.filter(r=>['复核','无法识别','跳过','重复'].includes(r.status)).map(r=>r.kind))
  const repeatedOnly=new Set(scope.filter(k=>rows.some(r=>r.kind===k&&r.status==='重复')&&rows.every(r=>r.kind!==k||r.status==='重复'||r.excluded)))
  const explicitClear=(options.clear||[]).filter(k=>scanned.has(k)&&docs.some(doc=>doc.meta.sections[k]===0)&&docs.every(doc=>!doc.meta.sections[k]))
  for(const prev of state.items){
    if(used.has(prev.id)||prev.missing||!scanned.has(prev.kind)||repeatedOnly.has(prev.kind))continue
    const mark=explicitClear.includes(prev.kind)||!!options.markMissing&&active.has(prev.kind)&&!unresolved.has(prev.kind)
    rows.push({kind:prev.kind,item:prev,status:mark?'标记未找到':'未扫描到',reason:mark?'保留历史，试配及预算不再使用':'保留本机记录',target:prev.id,apply:mark,
      ...(mark?{next:{...prev,missing:true}}:{})})
  }
  const changes=[], counts={}
  for(const r of rows){
    counts[r.status]=(counts[r.status]||0)+1
    if(!r.apply)continue
    if(r.vacate){
      const old=byId.get(r.vacate)
      changes.push({status:'解除占用',item:{...old,location:''}})
    }
    changes.push({status:r.status,item:r.next,corrected:r.corrected??false,...(r.corrected?{observed:r.observed}:{}),
      ...(r.decision?{confirmed:true}:{}),...(r.file!=null?{file:r.file}:{}),...(r.vacate?{takeover:true}:{})})
  }
  const receipts=[]
  const grouped=index(rows.filter(r=>r.receipt&&scope.includes(r.kind)),r=>r.receipt)
  for(const [tag,items] of grouped){
    if(items.every(r=>r.apply||['重复','沿用'].includes(r.status)||r.excluded))receipts.push(tag)
    // 同文件先处理一部分材料，剩余行纠正后再导入，不能让已入账流水重复增减。
    else if(items[0].kind==='materials')for(const r of items)if(r.apply||r.status==='沿用')receipts.push(tag+'.'+r.entryIndex)
  }
  const reviewCount=rows.filter(r=>['复核','无法识别'].includes(r.status)).length
  const coverage=scope.filter(k=>scanned.has(k)&&(active.has(k)||explicitClear.includes(k)))
  return {rows:rows.map(({next,receipt,entryIndex,observed,...rest})=>rest),files:docs.map(doc=>doc.meta),counts,reviewCount,
    batch:{changes,receipts,coverage,scope,delta:options.delta||null,full:!!options.markMissing,clear:explicitClear}}
}
function apply(state,preview,time){
  check(preview.batch?.changes?.length,'没有需要保存的变化')
  const {changes,receipts,coverage}=preview.batch
  const items=new Map(state.items.map(x=>[x.id,x]))
  const affected=new Set()
  for(const {item} of changes){
    check(!affected.has(item.id),'同一实例不能在一次提交中更新多次')
    affected.add(item.id)
    items.set(item.id,{...item,updated:time})
  }
  const occupied=new Set(), singles=new Set()
  for(const item of items.values()){
    const slot=equipped(item)
    if(slot){check(!occupied.has(slot),'同一部位出现两件装备');occupied.add(slot)}
    if(!isGear(item)){
      const key=kindKey(item)
      check(!singles.has(key),'存在重复的角色或材料');singles.add(key)
    }
  }
  const updates={...state.updates}
  for(const k of coverage)updates[k]=time
  return {items:[...items.values()],receipts:[...new Set([...(state.receipts||[]),...receipts])],updates}
}
function exportCsv(state){
  const output=['key,count,state,date,source']
  for(const item of state.items.filter(x=>x.kind==='materials'&&!x.missing)){
    const value=material(item)
    const date=String(item.date||item.updated||'').slice(0,10)
    const source=['GOOD','Inventory_Kamera','Amenoma','yas','展柜','补录','工作台','CSV'].includes(item.source)?item.source:'工作台'
    output.push([value.key,value.count??'',value.state,/^\d{4}-\d\d-\d\d$/.test(date)?date:'',source].join(','))
  }
  return output.join('\r\n')+'\r\n'
}
module.exports={preview,apply,exportCsv,fingerprint,equipped,isGear,kindKey}
