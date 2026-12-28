'use strict'
// 只接收内存中的文件内容。路径、本机档案和读写由桌面端持有，不交给导入文件决定。
const {api}=require('./bridge.cjs')
const {levels,rolls,values}=require('./rolls.cjs')
const data=require('./inventory-data.json')
const {createHash}=require('node:crypto')
const kinds=['characters','weapons','artifacts','materials']
const labels={characters:'角色',weapons:'武器',artifacts:'圣遗物',materials:'材料'}
const caps=[20,40,50,60,70,80,90], talentCaps=[1,1,2,4,6,8,10]
const check=(ok,message)=>{if(!ok)throw Error(message)}
const object=x=>x!==null&&typeof x==='object'&&!Array.isArray(x)
const own=(obj,key)=>Object.hasOwn(obj,key)?obj[key]:undefined
const hash=text=>createHash('sha256').update(text).digest('hex')
const int=(n,a,b,field)=>{
  check(Number.isSafeInteger(n)&&n>=a&&n<=b,field+' 应为 '+a+' 至 '+b+' 的整数')
  return n
}
const flag=(v,key)=>{
  check(v===undefined||typeof v==='boolean',key+' 需要布尔值')
  return v??null
}
const norm=x=>typeof x==='string'?x.replace(/[\s_’'·\-「」]/gu,'').toLowerCase():''
function index(db,get){
  const result=new Map()
  for(const [k,v] of Object.entries(db))for(const label of [k,get(v)])result.set(norm(label),k)
  return result
}
const characters=index(api.chars,v=>v.name), weapons=index(api.weapons,v=>v.name)
const sets=index(data.sets,v=>v[0]), materials=index(data.materials,v=>v[0])
const traveler=/^(?:aether|lumine|traveler)(anemo|geo|electro|dendro|hydro|pyro|cryo)?$/
const isNeutralTraveler=name=>typeof name==='string'&&norm(name).startsWith('traveler')&&traveler.test(norm(name))
const ownerKey=k=>traveler.test(k)?'traveler':k
const aliases=(map,extra)=>{for(const [k,v] of Object.entries(extra))if(map.has(norm(v)))map.set(norm(k),v)}
aliases(sets,{
  thunderSmoother:'thundersoother',gladiatorFinale:'gladiatorsfinale',crimsonWitch:'crimsonwitchofflames',wandererTroupe:'wandererstroupe',
  defenderWill:'defenderswill',exile:'theexile',shimenawaReminiscence:'shimenawasreminiscence',
  blizzard_walker:'blizzardstrayer',prayers_of_destiny:'prayersfordestiny',prayers_of_illumination:'prayersforillumination',
  prayers_of_wisdom:'prayersforwisdom',prayers_of_springtime:'prayerstospringtime',
  seal_of_insulation:'emblemofseveredfate',reminiscence_of_shime:'shimenawasreminiscence',
  divine_chorus:'oceanhuedclam',hunter:'marechausseehunter',flower_of_paradise_list:'flowerofparadiselost',
  角斗士:'gladiatorsfinale',乐团:'wandererstroupe',绝缘:'emblemofseveredfate',追忆:'shimenawasreminiscence',
  如雷:'thunderingfury',魔女:'crimsonwitchofflames',宗室:'noblesseoblige',猎人:'marechausseehunter',
  剧团:'goldentroupe',风套:'viridescentvenerer',冰套:'blizzardstrayer',草套:'deepwoodmemories'
})
aliases(weapons,{HymnOfTheMaelstrom:'whirlinghymn'})
aliases(materials,{UnagiMeat:'EelMeat',大经验书:'HerosWit',紫书:'HerosWit',蓝书:'AdventurersExperience',魔矿:'MysticEnhancementOre'})
for(const [k,v] of Object.entries(data.materials))materials.set(String(v[1]),k)
for(const [id,k] of Object.entries(api.IDS.w))if(weapons.has(k))weapons.set(id,k)
for(const [id,k] of Object.entries(api.IDS.s))if(sets.has(k))sets.set(id,k)
const sensitive=new Set(['primogem','primogems','genesiscrystal','genesiscrystals','stardust','starglitter',
  'acquaintfate','intertwinedfate','originalresin','原石','创世结晶','纠缠之缘','相遇之缘','201','203'])
const slots={good:['flower','plume','sands','goblet','circlet'],mona:['flower','feather','sand','cup','head'],genmo:['flower','plume','eon','goblet','circlet']}
const stats={
  good:{hp:'hp',hp_:'hp%',atk:'atk',atk_:'atk%',def:'def',def_:'def%',eleMas:'em',enerRech_:'er',critRate_:'cr',critDMG_:'cd',heal_:'heal'},
  mona:{lifeStatic:'hp',lifePercentage:'hp%',attackStatic:'atk',attackPercentage:'atk%',defendStatic:'def',defendPercentage:'def%',
    critical:'cr',criticalDamage:'cd',cureEffect:'heal',recharge:'er',elementalMastery:'em',thunderBonus:'electro%',fireBonus:'pyro%',
    waterBonus:'hydro%',iceBonus:'cryo%',windBonus:'anemo%',rockBonus:'geo%',physicalBonus:'phys%',dendroBonus:'dendro%'},
  genmo:{flatHP:'hp',percentHP:'hp%',flatATK:'atk',percentATK:'atk%',flatDEF:'def',percentDEF:'def%',
    critRate:'cr',critDamage:'cd',healing:'heal',energyRecharge:'er',elementalMastery:'em'}
}
const chinese=new Map([['生命值百分比','hp%'],['攻击力百分比','atk%'],['防御力百分比','def%']])
for(const [key,text] of Object.entries(api.stats)) {
  chinese.set(text.replaceAll(' ',''),key)
  if(!['atk%','def%','hp%'].includes(key))chinese.set(text.replace(/[% ]/g,''),key)
}
for(const k of Object.keys(api.elements)){
  const key=(k==='physical'?'phys':k)+'%'
  stats.good[k+'_dmg_']=key
  stats.genmo[k+'Damage']=key
}
const flat=new Set(['hp','atk','def','em'])
function stat(format,key){
  check(typeof key==='string','词条缺少字段名')
  const k=own(stats[format],key)||chinese.get(key.replace(/ /g,'').replace('％','%'))
  check(k,'词条名称未识别')
  return k
}
function number(format,k,v){
  if(format==='genmo'&&typeof v==='string'&&/^\d{1,5}(?:\.\d{1,8})?$/.test(v))v=Number(v)
  check(Number.isFinite(v)&&v>0&&v<=99999,'词条数值超出范围')
  // 莫娜按比例存储。GOOD 和原魔均为显示百分数，与数值大小无关。
  return +(v*(format==='mona'&&!flat.has(k)?100:1)).toFixed(6)
}
function resolveCharacter(name,gender,owner=false){
  if(owner&&(name===''||name==null))return name??null
  const raw=norm(name), travelerMatch=raw.match(traveler)
  let key=characters.get(raw)
  if(owner&&(travelerMatch||['旅行者','空','荧'].includes(raw)))return 'traveler'
  if(!key&&travelerMatch?.[1])key=(gender==='lumine'?'lumine':'aether')+travelerMatch[1]
  check(key&&Object.hasOwn(api.chars,key),owner?'装备者未匹配':'角色未匹配，请核对旅行者元素')
  return owner?ownerKey(key):key
}
function character(x,opt){
  const key=resolveCharacter(x.key,opt.traveler)
  const level=int(x.level,1,100,'level'), ascension=int(x.ascension,0,6,'ascension')
  const cap=level>90?(level>95?100:95):caps[ascension]
  check(level>=(caps[ascension-1]??1)&&level<=cap&&(level<=90||ascension===6),'等级与突破不符')
  const cons=int(x.constellation,0,6,'constellation')
  check(object(x.talent),'缺少 talent')
  const actor=api.chars[key]
  const bonus=ownerKey(key)==='traveler'?(['pyro','hydro','dendro'].includes(actor.el)?[0,3,5]:[0,5,3]):api.IDS.c[key]?.[3]
  const talents=['auto','skill','burst'].map((k,i)=>{
    const value=int(x.talent[k],1,15,'talent.'+k)
    const deduction=opt.subtract&&bonus?.[i]&&cons>=bonus[i]?3:0
    return int(value-deduction,1,talentCaps[ascension],'基础天赋 '+k+'，请核对突破和命座加成')
  })
  return {kind:'characters',key,name:actor.name,element:actor.el,level,ascension,cap,cons,talents,includesBonus:!!opt.subtract}
}
function weapon(x,opt){
  const key=weapons.get(norm(x.key)), w=api.weapons[key]
  check(w,'武器未匹配')
  const low=w.star<=2
  const level=int(x.level,1,low?70:90,'level'),ascension=int(x.ascension,0,low?4:6,'ascension')
  check(level>=(caps[ascension-1]??1)&&level<=caps[ascension],'武器等级与突破不符')
  const refine=int(x.refinement,1,low?1:5,'refinement')
  const location=resolveCharacter(x.location,opt.traveler,true)
  if(location)check((location==='traveler'?'SWORD_ONE_HAND':api.chars[location].type)===w.type,'装备者与武器类型不符')
  return {kind:'weapons',key,name:w.name,type:w.type,star:w.star,level,ascension,cap:caps[ascension],refine,location,lock:flag(x.lock,'lock')}
}
const same=(a,b)=>Math.abs(a-b)<1e-5
const possibleRoll=(star,k,n,v)=>[false,true].some(exact=>rolls(star,k,n,exact).some(x=>same(x.value,v)))
const possibleCache=new Map()
function initialCounts(star,level,main,value,subs){
  const key=JSON.stringify([star,level,main,value,subs])
  if(!possibleCache.has(key)){
    if(possibleCache.size>20000)possibleCache.clear()
    const match=levels({main,value,subs},{minStar:star,star}).find(x=>x.level===level)
    possibleCache.set(key,match?.possible||[])
  }
  return possibleCache.get(key)
}
// 对已激活的四条分配总次数。初始值必须能与后续合法档位相加得到观察值。
// 显示值会舍入，多种可行拆分同时保留，不据此生成更高词条。
class RollEvidenceConflict extends Error {}
function rollEvidence(star,level,main,value,subs,initialValues,totalRolls){
  const choices=initialCounts(star,level,main,value,subs)
  check(choices.length,'无法用合法强化次数及舍入规则还原，保留观察值待核对')
  const gains=Math.floor(level/4)
  if(totalRolls!=null&&!choices.includes(totalRolls-gains))throw new RollEvidenceConflict('totalRolls 与星级和强化值不符')
  const first=new Map(initialValues)
  const counts=subs.map(()=>new Set()),possible=new Set()
  const matches=(key,n,raw)=>same(n,raw)||same(n,flat.has(key)?Math.round(raw):Math.round(raw*10)/10)
  function consistent(key,n,observed){
    if(!first.has(key))return possibleRoll(star,key,n,observed)
    for(const {value:base} of rolls(star,key,1,true)){
      if(!matches(key,first.get(key),base))continue
      for(const {value:add} of rolls(star,key,n-1,true)){
        if(matches(key,observed,Math.round((base+add)*100)/100))return true
      }
    }
    return false
  }
  for(const start of choices){
    const total=start+gains
    if(totalRolls!=null&&totalRolls!==total)continue
    function visit(i,left,taken){
      if(i===subs.length){
        if(left===0){
          possible.add(start)
          taken.forEach((n,j)=>counts[j].add(n))
        }
        return
      }
      const [key,observed]=subs[i]
      for(let n=1;n<=left-(subs.length-i-1);n++)if(consistent(key,n,observed))visit(i+1,left-n,taken.concat(n))
    }
    visit(0,total,[])
  }
  if(!possible.size)throw new RollEvidenceConflict('初始副词条与最终值、强化次数不符')
  return {initial:[...possible],rollCounts:counts.map(nums=>[...nums].sort((a,b)=>a-b))}
}
function artifact(x,format,opt,parentSlot){
  const rawKey=format==='good'?x.setKey:format==='mona'?x.setName:x.asKey
  const key=sets.get(norm(rawKey))
  check(key,'套装未匹配')
  const [name,stars]=data.sets[key]
  const rawSlot=format==='good'?x.slotKey:format==='mona'?x.position:x.slot
  let slot=slots[format].indexOf(rawSlot)
  if(slot<0)slot=api.parts.indexOf(rawSlot)
  check(slot>=0&&(parentSlot==null||parentSlot===slot),'部位未识别或与分栏不符')
  const star=int(format==='mona'?x.star:x.rarity,1,5,'星级')
  check(stars.includes(star),'套装不支持该星级')
  if(key.startsWith('prayers'))check(slot===4,'祭礼系列仅支持理之冠')
  const level=int(x.level,0,values[star].max,'level')
  const rawMain=format==='good'?x.mainStatKey:format==='mona'?x.mainTag?.name:x.mainStat
  const main=stat(format,rawMain)
  check(api.mains[slot].includes(main),'主词条与部位不符')
  const ref=values[star].main[main]??values[star].main.elemental
  const table=ref[level], observed=format==='mona'?x.mainTag?.value:x.mainStatValue
  const value=observed===undefined?(main==='em'?Math.round(table):table):number(format,main,observed)
  check(same(value,table)||(main==='em'&&same(value,Math.round(table))),'主词条与星级、等级不符，请检查百分比单位')
  const raw=format==='good'?x.substats:format==='mona'?x.normalTags:[1,2,3,4].map(i=>({key:x['subStat'+i+'Type'],value:x['subStat'+i+'Value']}))
  const used=new Set([main]),initialValues=[]
  function convert(rows,pending){
    check(Array.isArray(rows)&&rows.length<=4,'副词条须为至多四行的列表')
    const result=[]
    for(const row of rows){
      check(object(row),'副词条行缺失')
      const field=format==='mona'?row.name:row.key
      if(field===''&&row.value===0||format==='genmo'&&field==='flatATK'&&(row.value===0||row.value==='0'))continue
      const k=stat(format,field)
      check(api.subKeys.includes(k)&&!used.has(k),'主副词条冲突、重复或副词条类型不符')
      used.add(k)
      const v=number(format,k,row.value)
      if(pending)check(possibleRoll(star,k,1,v),'未激活词条数值不合法')
      if(row.initialValue!==undefined){
        const first=number(format,k,row.initialValue)
        check(possibleRoll(star,k,1,first),'初始副词条数值不符')
        if(pending)check(rolls(star,k,1,true).some(z=>{
          const show=flat.has(k)?Math.round(z.value):Math.round(z.value*10)/10
          return (same(v,z.value)||same(v,show))&&(same(first,z.value)||same(first,show))
        }),'未激活词条不能已有强化')
        initialValues.push([k,first])
      }
      result.push([k,v])
    }
    return result
  }
  const subs=convert(raw,false),unactivated=convert(x.unactivatedSubstats??[],true)
  check(subs.length+unactivated.length<=4,'已激活与未激活词条合计超过四条')
  const totalRolls=x.totalRolls===undefined?null:int(x.totalRolls,0,9,'totalRolls')
  const {initial,rollCounts}=rollEvidence(star,level,main,value,subs,initialValues,totalRolls)
  const location=resolveCharacter(format==='mona'?x.equip:x.location,opt.traveler,true)
  const mark=['none','lock','ignore','favorite','discard','keep'].includes(x.mark)?x.mark:null
  check(x.mark==null||mark,'原魔标记未知，请核对')
  return {kind:'artifacts',key,name,star,level,slot,main,value,derived:observed===undefined,
    subs,unactivated,initial,rollCounts,initialValues,totalRolls,location,lock:flag(x.lock,'lock'),
    astralMark:flag(x.astralMark,'astralMark'),elixirCrafted:flag(x.elixirCrafted,'elixirCrafted'),omit:flag(x.omit,'omit'),
    mark,usable:Object.hasOwn(api.sets,key),units:format==='mona'?'ratio':'display'}
}
function material(x){
  const key=materials.get(norm(x.key))
  check(key,'材料未匹配')
  const [name,gameId,category]=data.materials[key]
  const state=x.state??'owned'
  check(['owned','reserved','expected'].includes(state),'库存类型需为 owned、reserved 或 expected')
  const count=x.count===null?null:int(x.count,0,2147483647,'数量')
  return {kind:'materials',key,name,gameId,category,state,count,unit:key==='Mora'?'摩拉':'个'}
}

// JSON.parse 默认后值覆盖前值。先扫描引号、键和容器，比较解码后的键，拒绝转义别名重复。
function strictJson(text){
  const stack=[]
  const where=i=>'第 '+(text.slice(0,i).split('\n').length)+' 行'
  try{
    for(let i=0;i<text.length;i++){
      const ch=text[i]
      if(ch==='{'||ch==='['){
        stack.push(ch==='{'?new Set():null)
        if(stack.length>32)throw Error(where(i)+' 嵌套超过 32 层')
      }else if(ch==='}'||ch===']')stack.pop()
      else if(ch==='"'){
        const start=i
        for(i++;i<text.length&&text[i]!=='"';i++)if(text[i]==='\\')i++
        const keys=stack.at(-1)
        if(!keys)continue
        let j=i+1
        while(j<text.length&&/\s/.test(text[j]))j++
        if(text[j]!==':')continue
        if(i-start>512)throw Error(where(i)+' 字段名过长')
        const name=JSON.parse(text.slice(start,i+1))
        if(keys.has(name))throw Error(where(i)+' 有重复字段')
        keys.add(name)
      }
    }
    return JSON.parse(text)
  }catch(e){
    if(e instanceof SyntaxError){
      const line=e.message.match(/line (\d+)/)?.[1]
      throw Error('JSON 损坏，'+(line?'第 '+line+' 行':where(+(e.message.match(/position (\d+)/)?.[1]??text.length))))
    }
    throw e
  }
}
function date(value){
  if(value==null||value==='')return null
  check(typeof value==='string'&&/^\d{4}-\d{2}-\d{2}(?:T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?(?:Z|[+-]\d{2}:\d{2})?)?$/.test(value)
    &&Number.isFinite(Date.parse(value))&&new Date(value.slice(0,10)).toISOString().slice(0,10)===value.slice(0,10),'日期无法识别')
  return value
}
function parseCsv(text){
  const rows=text.split(/\r?\n/)
  check(/^key,count,state,date(?:,source)?$/.test(rows[0]),'需要模板表头 key,count,state,date')
  const hasSource=rows[0].endsWith(',source')
  return rows.slice(1).flatMap((line,i)=>{
    if(!line.trim())return []
    const cells=line.split(',').map(s=>s.trim())
    check(cells.length===(hasSource?5:4),'CSV 第 '+(i+2)+' 行列数有误')
    const [key,count,state,stamp,source]=cells
    check(/^[\p{L}\d][\p{L}\d _’'\-·]{0,99}$/u.test(key)&&/^\d{0,10}$/.test(count),'CSV 第 '+(i+2)+' 行材料名或数量无效，不处理公式')
    check(!source||/^(?:GOOD|Inventory_Kamera|Amenoma|yas|展柜|补录|工作台|CSV)$/.test(source),'CSV 第 '+(i+2)+' 行来源不在模板范围内')
    return [{path:'第 '+(i+2)+' 行',kind:'materials',raw:{key,count:count===''?null:Number(count),state:state||'owned',date:stamp,source:source||'CSV'}}]
  })
}
function parseRoster(roster){
  check(object(roster)&&object(roster.characters),'展柜格式不符')
  const rows=[]
  for(const [id,record] of Object.entries(roster.characters)){
    const c=record?.c
    if(!Object.hasOwn(api.chars,id)||c?.id!==id)continue
    const path='$.characters.'+id
    const add=(kind,raw,suffix,parentSlot)=>rows.push({kind,path:path+suffix,raw,parentSlot})
    add('characters',{key:id,level:c.level,ascension:c.cap>90?6:caps.indexOf(c.cap),constellation:c.cons,
      talent:{auto:c.talents?.[0],skill:c.talents?.[1],burst:c.talents?.[2]}},'')
    if(!record.notes?.some(n=>/武器未识别/.test(n)))add('weapons',{key:c.weapon,level:c.wl,ascension:caps.indexOf(c.wcap),refinement:c.refine,location:id},'.weapon')
    const goodKey=k=>Object.keys(stats.good).find(t=>stats.good[t]===k)||''
    for(const [slot,p] of (c.pieces||[]).entries()){
      if(!p.value)continue
      const candidates=levels(p).filter(v=>v.possible.length&&data.sets[p.set]?.[1].includes(v.star))
      const found=candidates.length===1?candidates[0]:null
      add('artifacts',{setKey:p.set,slotKey:slots.good[slot],mainStatKey:goodKey(p.main),mainStatValue:p.value,
        rarity:found?.star??null,level:found?.level??null,location:id,
        substats:p.subs.filter(([k])=>k).map(([k,v])=>({key:goodKey(k),value:v}))},'.pieces['+slot+']',slot)
    }
  }
  return rows
}
const sourceNames=new Map([['yas','yas'],['amenoma','Amenoma'],['inventorykamera','Inventory_Kamera'],
  ['genshinoptimizer','Genshin Optimizer'],['genshinoptimiser','Genshin Optimizer'],['go','Genshin Optimizer']])
// A date export has no levels. Resolve only known identities. Never store stray keys as names.
function obtainInfo(name,raw){
  let key='',day=null,error=''
  try {key=resolveCharacter(name,undefined,true);check(key,'角色未匹配')}
  catch{error='没有识别到对应角色'}
  try{
    check(typeof raw==='string'&&/^\d{4}-\d{2}-\d{2}$/.test(raw)&&date(raw),'日期格式不符')
    day=raw
  }catch{error='获取日期无效'}
  return {key,day,error,name:key==='traveler'?'旅行者':api.chars[key]?.name||'未识别角色'}
}
function obtainTable(x,hint,part){
  if(!object(x)||Object.hasOwn(x,'format'))return false
  if(part==='dates'||hint==='obtained')return true
  const entries=Object.entries(x)
  return entries.length>0&&entries.length<=512&&entries.every(([k,d])=>/^[A-Za-z0-9_]{1,48}$/.test(k)&&typeof d==='string'&&/^\d{4}-\d\d-\d\d$/.test(d))&&
    entries.some(([k,d])=>obtainInfo(k,d).key)
}
function parseFile(file,opt={}){
  const text=String(file.text??'').replace(/^\uFEFF/,'')
  check(Buffer.byteLength(text)<=16*1024*1024,'单文件限 16 MiB')
  const hint=file.hint||'auto'
  let rows=[],dates=[],format,source,version,tool=null,stamp=null,uid=null,sourceTag=null,extraFields=0
  const sections=Object.fromEntries(kinds.map(k=>[k,null]))
  function add(array,kind,prefix,parentSlot){
    check(Array.isArray(array),prefix+' 应为数组')
    sections[kind]=(sections[kind]??0)+array.length
    check(sections[kind]<=50000,prefix+' 物品过多')
    for(const [n,raw] of array.entries())rows.push({kind,raw,parentSlot,path:prefix+'['+n+']'})
  }
  if(file.roster){
    format='good';source='展柜';version='本地'
    uid=file.roster.uid
    rows=parseRoster(file.roster)
    for(const r of rows)sections[r.kind]=(sections[r.kind]??0)+1
  }else if(text.startsWith('key,count,state,date')||hint==='csv'){
    format='csv';source='CSV';version=1
    rows=parseCsv(text);sections.materials=rows.length
  }else{
    const x=strictJson(text)
    check(object(x)||Array.isArray(x),'$ 应为导出对象或原魔数组')
    if(!Array.isArray(x)){
      if(x.uid!=null||x.UID!=null){
        check(x.uid==null||x.UID==null||String(x.uid)===String(x.UID),'$.uid 与 $.UID 冲突')
        for(const value of [x.uid,x.UID])if(value!=null)check(typeof value==='string'||Number.isSafeInteger(value),'$.uid 类型不正确')
        uid=String(x.uid??x.UID)
        check(/^\d{9,10}$/.test(uid),'$.uid 不是 9 或 10 位 UID')
      }
      if(x.game!=null)check(['genshin','genshinimpact','原神','gi'].includes(norm(x.game)),'$.game 不是原神')
      if(x.scanDate!=null||x.scannedAt!=null)stamp=date(x.scanDate??x.scannedAt)
    }
    if(obtainTable(x,hint,file.kameraPart)){
      const entries=Object.entries(x)
      check(entries.length>0&&entries.length<=512&&entries.every(([k,d])=>/^[A-Za-z][A-Za-z0-9]{0,47}$/.test(k)&&typeof d==='string'&&/^\d{4}-\d\d-\d\d$/.test(d)),'获取日期表应只含角色名称和日期')
      dates=entries.map(([key,raw])=>obtainInfo(key,raw))
      format='obtained';source='Inventory_Kamera';version='获取日期'
    }else if(x.format==='GOOD'){
      format='good'
      check(typeof x.source==='string'&&x.source.trim()&&x.source.length<=100,'$.source 缺少导出来源')
      source=sourceNames.get(norm(x.source))||'GOOD'
      if(source==='GOOD')sourceTag=hash(x.source.trim())
      version=x.version
      const amenoma=version===239&&x.source==='Amenoma'&&object(x.materials)&&kinds.slice(0,3).every(k=>!Object.hasOwn(x,k))
      check([1,2,3].includes(version)||amenoma,'$.version 仅接受 GOOD 1–3 及 Amenoma 独立材料版 239')
      if(source==='Inventory_Kamera'&&typeof x.kamera_version==='string'&&/^\d{1,4}(\.\d{1,4}){1,3}$/.test(x.kamera_version))tool=x.kamera_version
      check(kinds.some(k=>Object.hasOwn(x,k)),'$ 没有可识别的原神分区')
      for(const k of kinds.slice(0,3))if(Object.hasOwn(x,k))add(x[k],k,'$.'+k)
      if(Object.hasOwn(x,'materials')){
        check(object(x.materials),'$.materials 需要材料名称与数量的对象')
        const list=Object.entries(x.materials)
        sections.materials=list.length
        for(const [key,count] of list)rows.push({kind:'materials',raw:{key,count},path:'$.materials.'+key.slice(0,100)})
      }
      extraFields=Object.keys(x).filter(k=>!['format','version','source','game','uid','UID','scanDate','scannedAt','kamera_version',...kinds].includes(k)).length
    }else if(Array.isArray(x)){
      check((x.length===0&&hint==='genmo')||x.some(v=>object(v)&&'asKey' in v&&'mainStat' in v&&'slot' in v&&'subStat1Type' in v),'$ 未识别为原魔格式')
      format='genmo';source='原魔';version='未声明'
      add(x,'artifacts','$')
    }else{
      check(!Object.hasOwn(x,'format')&&slots.mona.some(k=>Object.hasOwn(x,k)),'$ 未识别的格式')
      check(x.version==='1'||x.version===1||x.version==null&&hint==='mona','$.version 未识别，莫娜仅支持 1，缺版本请手动指定')
      format='mona';source='莫娜';version=x.version??'未声明'
      for(const [i,k] of slots.mona.entries())if(Object.hasOwn(x,k))add(x[k],'artifacts','$.'+k,i)
      extraFields=Object.keys(x).filter(k=>!['version','game','uid','UID','scanDate','scannedAt',...slots.mona].includes(k)).length
    }
  }
  check(hint==='auto'||hint===format||hint==='good'&&format==='obtained','指定格式与文件结构不一致')
  if(uid!==null)check(uid===opt.uid,'文件 UID 与目标档案不符，请先选定对应的 UID')
  check(rows.length<=50000,'单文件记录过多')
  const digest=hash(file.roster?JSON.stringify(rows):text)
  const meta={format,source,version,tool,stamp,sections,extraFields,digest,hasUid:!!uid,...(sourceTag?{sourceTag}:{})}
  if(dates.length)meta.dateCount=dates.length
  return {meta,rows,...(dates.length?{dates}:{})}
}
const allowedFields={
  characters:['key','level','constellation','ascension','talent'],
  weapons:['key','level','ascension','location','lock','refinement','id'],
  materials:['key','count','state','date','source'],
  artifacts:['id','slotKey','setKey','mainStatKey','mainStatValue','level','rarity','location','lock','substats','totalRolls','unactivatedSubstats','elixirCrafted','astralMark',
    'setName','position','detailName','star','mainTag','normalTags','equip','omit','asKey','slot','mainStat','mark',...[1,2,3,4].flatMap(n=>['subStat'+n+'Type','subStat'+n+'Value'])]
}
function convertRow(record,meta,opt={}){
  const {kind,parentSlot,path}=record
  let {raw}=record
  const fields=kind==='characters'&&meta.source==='Inventory_Kamera'?[...allowedFields[kind],'obtained']:allowedFields[kind]
  const ignored=object(raw)?Object.keys(raw).filter(k=>!fields.includes(k)).length:0
  if(object(raw))raw=Object.fromEntries(Object.entries(raw).filter(([k])=>fields.includes(k)))
  const preview={kind,path,parentSlot,ignored,raw}
  try{
    check(object(raw),'记录应为对象')
    if(kind==='materials'&&sensitive.has(norm(raw.key)))return {kind,path:'$.materials',excluded:true,error:'敏感项目已忽略'}
    let item
    if(kind==='artifacts')item=artifact(raw,meta.format,opt,parentSlot)
    else if(kind==='characters')item=character(raw,{...opt,subtract:meta.source==='展柜'?false:opt.subtract})
    else if(kind==='weapons')item=weapon(raw,opt)
    else if(kind==='materials')item=material(raw)
    else throw Error('未知分区')
    item.source=meta.format==='csv'&&['GOOD','Inventory_Kamera','Amenoma','yas','展柜','补录','工作台','CSV'].includes(raw.source)?raw.source:meta.source
    if(meta.sourceTag&&['artifacts','weapons'].includes(kind))item.sourceTag=meta.sourceTag
    item.date=kind==='materials'&&meta.format==='csv'?date(raw.date):meta.stamp
    if(kind==='characters'&&raw.obtained!=null)preview.obtained=obtainInfo(raw.key,raw.obtained)
    return {...preview,item}
  }catch(e){return {...preview,error:e.message}}
}
function read(files,opt={}){
  check(Array.isArray(files)&&files.length>0&&files.length<=16,'一次请选择 1 至 16 个文件')
  let bytes=0,count=0
  return files.map((file,index)=>{
    try{
      bytes+=Buffer.byteLength(file.text??'')
      check(bytes<=32*1024*1024,'总大小限 32 MiB')
      const {meta,rows,dates}=parseFile(file,opt)
      count+=rows.length+(dates?.length||0)
      check(count<=50000,'单批限 50,000 条')
      return {meta,rows:rows.map(v=>convertRow(v,meta,opt)),...(dates?{dates}:{}),...(file.kameraBatch?{group:file.kameraBatch}:{})}
    }catch(e){throw Error('文件 '+(index+1)+' · '+e.message)}
  })
}
module.exports={read,isNeutralTraveler,rollEvidence,RollEvidenceConflict,strictJson,convertRow,parseFile,check,int,object,own,labels,kinds,caps,talentCaps,ownerKey,hash,slots,stats,data,material}
