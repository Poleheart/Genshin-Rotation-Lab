'use strict'
// A Lunaris run is an observation, not a trusted plan. Select data fields before
// allowing a record to travel with a saved draft. Never accept commands, paths,
// runtime definitions, IDs for local mods or executable action parameters from it.
const MAX_BYTES=8*1024*1024, MAX_HITS=50000
const check=(v,s)=>{if(!v)throw Error('Lunaris · '+s)}
function object(v,label){
  check(v&&typeof v==='object'&&!Array.isArray(v),label+' 应为对象')
  return v
}
function list(v,label,max,min=0){
  check(Array.isArray(v)&&v.length>=min&&v.length<=max,label+' 条数应为 '+min+' ～ '+max)
  return v
}
function num(v,label,max=1e13,min=0,int=false){
  check(Number.isFinite(v)&&v>=min&&v<=max&&(!int||Number.isSafeInteger(v)),label+' 数值无效')
  return v
}
function text(v,label,max=180){
  check(typeof v==='string'&&v.length<=max&&!/[\u0000-\u001f\u007f]/.test(v),label+' 文本无效')
  return v
}
const id=(v,l,zero=false)=>num(v,l,2147483647,zero?0:1,true)
function member(m,i){
  const l='队员 '+(i+1)
  object(m,l)
  const weapon=m.weapon==null?null:object(m.weapon,l+' 武器')
  const sets=list(m.sets??[],l+' 套装',5).map(s=>({
    setId:id(s?.setId,l+' 套装编号'),pieces:num(s.pieces,l+' 套装件数',5,1,true)
  }))
  const mainStats=list(m.mainStats??[],l+' 主词条',5).map(s=>({
    slot:text(s?.slot,l+' 部位',24),icon:text(s.icon??'',l+' 套装图标',100),stat:text(s.stat,l+' 主词条',60)
  }))
  const stats=list(m.stats??[],l+' 面板',64).map(s=>{
    check(typeof s?.percent==='boolean',l+' 面板缺少百分比标志')
    return {label:text(s.label,l+' 属性',64),value:num(s.value,l+' 面板',1e8,-1e8),percent:s.percent}
  })
  const talents=list(m.talents??[],l+' 天赋',12).map(t=>({
    icon:text(t?.icon??'',l+' 天赋图标',100),level:num(t.level,l+' 天赋',20,1,true)
  }))
  return {avatarId:id(m.avatarId,l+' 编号'),name:text(m.name??'',l+' 名称',90),element:text(m.element??'',l+' 元素',26),
    level:num(m.level,l+' 等级',100,1,true),constellation:num(m.constellation,l+' 命座',6,0,true),
    total:num(m.total,l+' 总伤'),weapon:weapon&&{id:id(weapon.id,l+' 武器编号'),level:num(weapon.level,l+' 武器等级',100,1,true),
      refinement:num(weapon.refinement,l+' 精炼',5,1,true)},talents,sets,mainStats,stats}
}
function parse(input){
  if(typeof input==='string'){
    check(Buffer.byteLength(input)<=MAX_BYTES,'记录超过 8 MiB')
    try{input=JSON.parse(input.replace(/^\uFEFF/,''))}catch{throw Error('Lunaris · 不是有效的 JSON 文件')}
  }
  const a=object(input,'文件')
  check(a.version===1,'目前支持格式版本 1，请导出完整战斗记录')
  const gameVersion=text(a.gameVersion,'游戏版本',40)
  check(/^\d+\.\d+(?:\.\d+)?(?:[-_+.][\da-zA-Z.]+)?$/.test(gameVersion),'游戏版本无效')
  const t=object(a.result,'战斗结果'),elapsed=num(t.elapsed,'时长',3600,0.001)
  const result={elapsed,totalDamage:num(t.totalDamage,'总伤'),dps:num(t.dps,'DPS',1e15),hits:num(t.hits,'命中条数',MAX_HITS,0,true)}
  const team=list(a.team,'队伍',4,1).map(member)
  const ids=new Set(team.map(m=>m.avatarId))
  check(ids.size===team.length,'队内角色编号重复')
  const enemy=object(a.enemy,'敌人')
  const abilities=list(a.abilities,'技能表',4096).map(s=>text(s,'技能名称',300))
  const info=list(a.abilityInfo??[],'技能分类',4096)
  const abilityInfo=abilities.map((_,i)=>({kind:text(info[i]?.kind??'other','技能类型',40),icon:text(info[i]?.icon??'','技能图标',100)}))
  const time=(v,l)=>num(v,l,elapsed+.011)
  let prev=-1
  const hits=list(a.hits,'逐击记录',MAX_HITS).map((h,i)=>{
    const l='第 '+(i+1)+' 条命中'
    list(h,l,6,6)
    const t=time(h[0],l+' 时间')
    check(t>=prev,l+' 时间倒序')
    prev=t
    const owner=id(h[1],l+' 角色',true)
    check(owner===0||ids.has(owner),l+' 的角色不在队伍中')
    return [t,owner,num(h[2],l+' 伤害'),num(h[3],l+' 暴击标记',1,0,true),
      text(h[4],l+' 元素',32),num(h[5],l+' 技能索引',abilities.length-1,0,true)]
  })
  check(result.hits===hits.length,'逐击条数与报告不符，记录可能不完整')
  prev=-1
  const swaps=list(a.swaps??[],'切人',3600).map((s,i)=>{
    const l='第 '+(i+1)+' 次切人'
    list(s,l,2,2)
    const t=time(s[0],l)
    check(t>=prev&&ids.has(s[1]),l+' 时间倒序或角色不在队伍中')
    prev=t
    return [t,s[1]]
  })
  const dashes=list(a.dashes??[],'冲刺',7200).map(t=>time(t,'冲刺'))
  const triggers={}
  for(const [key,rows]of Object.entries(object(a.triggers??{},'技能触发'))){
    check(key==='0'||(ids.has(+key)&&key===String(+key)),'技能触发的角色不在队伍中')
    triggers[key]=list(rows,'技能触发',10000).map(s=>{
      list(s,'技能触发',2,2)
      return [time(s[0],'触发时间'),text(s[1],'触发标识',150)]
    })
  }
  let timeline=null
  if(a.timeline!=null){
    const bins=(x)=>list(x,'时间分桶',36000).map(v=>num(v,'分桶伤害'))
    const team=bins(a.timeline.team),perCharacter={}
    for(const [key,row]of Object.entries(object(a.timeline.perCharacter??{},'角色时间分桶'))){
      check(key==='0'||(ids.has(+key)&&key===String(+key)),'时间分桶的角色不在队伍中')
      perCharacter[key]=bins(row)
      check(perCharacter[key].length===team.length,'角色与队伍时间分桶长度不一致')
    }
    timeline={team,perCharacter,bucketSeconds:num(a.timeline.bucketSeconds,'分桶时长',3600,.00001)}
  }
  const out={version:1,gameVersion,createdAt:text(a.createdAt??'','生成时间',70),
    enemy:{monsterId:id(enemy.monsterId,'敌人编号',true),name:text(enemy.name??'','敌人名称',160)},
    result,team,others:num(a.others??0,'其他来源'),timeline,hits,swaps,dashes,triggers,abilities,abilityInfo}
  check(Buffer.byteLength(JSON.stringify(out))<=MAX_BYTES,'记录超过 8 MiB')
  return out
}

const element={Fire:'pyro',Water:'hydro',Ice:'cryo',Wind:'anemo',Rock:'geo',Electric:'electro',Grass:'dendro'}
const newActor={10000142:'萍末',10000144:'青枰'}
function identity(api,m){
  const keys=Object.keys(api.IDS.c).filter(k=>api.IDS.c[k][0]===m.avatarId&&api.chars[k])
  const key=keys.length===1?keys[0]:keys.find(k=>api.chars[k].el===element[m.element])
  const name=api.chars[key]?.name||newActor[m.avatarId]||m.name||('#'+m.avatarId)
  return {key:key||'',name}
}
function summary(api,a){
  const {team,hits,swaps,timeline,result}=a
  const notes=[]
  const roles=team.map((m,i)=>{
    const x=identity(api,m)
    const er=m.stats.find(s=>s.label==='Energy Recharge')
    if(er&&er.value*(er.percent?100:1)<99.995)
      notes.push(x.name+'的原始充能为 '+(er.value*(er.percent?100:1)).toFixed(2)+'%，低于常规初始值。请检查自定义面板。')
    return {...x,slot:i,avatarId:m.avatarId,level:m.level,cons:m.constellation,total:m.total,
      weapon:api.weapons[api.IDS.w[m.weapon?.id]]?.name||(m.weapon?'#'+m.weapon.id:'未提供'),
      sets:m.sets.map(s=>(api.sets[api.IDS.s[s.setId]]||'#'+s.setId)+' ×'+s.pieces),
      count:0,zeros:0,crits:0,hitTotal:0}
  })
  const other={slot:-1,avatarId:0,name:'其他来源',total:a.others,count:0,zeros:0,crits:0,hitTotal:0}
  const role=new Map([...roles,other].map(r=>[r.avatarId,r]))
  const windows=swaps.map(([t,id],i)=>({slot:role.get(id).slot,start:t,end:swaps[i+1]?.[0]??result.elapsed,
    active:role.get(id).name,count:0,total:0,own:0}))
  const groups=new Map()
  let hitTotal=0,index=-1,zeros=0
  for(const [t,id,value,crit,el,key] of hits){
    const r=role.get(id)
    r.count++;r.hitTotal+=value;hitTotal+=value
    if(!value){zeros++;r.zeros++}else r.crits+=crit
    while(index+1<windows.length&&windows[index+1].start<=t)index++
    if(index>=0){
      const w=windows[index]
      w.count++;w.total+=value;if(w.slot===r.slot)w.own+=value
    }
    const k=id+'/'+key+'/'+el
    if(!groups.has(k))groups.set(k,{slot:r.slot,key,el,count:0,crits:0,total:0,first:t,last:t})
    const g=groups.get(k)
    g.count++;g.total+=value;g.last=t;if(value)g.crits+=crit
  }
  const bucketSeconds=timeline?.team.length?timeline.bucketSeconds*timeline.team.length:null
  const precise=bucketSeconds&&Math.abs(bucketSeconds-result.elapsed)<=.011?bucketSeconds:result.elapsed
  const sums={hits:hitTotal,party:roles.reduce((n,r)=>n+r.total,a.others),buckets:timeline?.team.reduce((n,x)=>n+x,0)??null}
  const limits={hits:hits.length,party:team.length+1,buckets:timeline?.team.length||0}
  for (const [k,n] of Object.entries(sums))if(n!=null&&Math.abs(n-result.totalDamage)>(limits[k]+1)/2+.01)
    notes.push(({hits:'逐击',party:'角色和其他来源',buckets:'时间分桶'})[k]+'加总与总伤的差值超过整数取整范围，请检查记录。')
  if(bucketSeconds!=null&&Math.abs(bucketSeconds-result.elapsed)>.011)notes.push('时间分桶覆盖时长与报告不符。')
  if(Math.abs(precise*result.dps-result.totalDamage)>Math.max(1,result.dps*.006))notes.push('报告 DPS 与总伤和时长不一致，保留原始数值。')
  if(!swaps.length)notes.push('缺少切人时间，无法确定前台顺序。')
  else if(swaps[0][0]>0)notes.push('首次切人前没有前台信息，保留这段伤害，未猜测出手角色。')
  if(other.count||other.total)roles.push(other)
  return {gameVersion:a.gameVersion,createdAt:a.createdAt,enemy:a.enemy,...result,precise,zeros,sums,roles,
    groups:[...groups.values()].sort((x,y)=>y.total-x.total),windows,notes}
}
function handle(api,execute,q){
  const record=parse(q.record)
  const report=summary(api,record)
  if(q.mode==='draft')return require('./lunaris-plan.cjs').draft(api,execute,record,report,q)
  if(q.mode!=='inspect'&&q.mode!=null)throw Error('未知的 Lunaris 操作')
  return {record,report}
}
// Limit the size of each MCP response. This path has no simulation, workspace
// lookup, file names, paths or code defined by the caller.
function page(api,{record,section='summary',offset=0,limit=50}){
  const clean=parse(record)
  const {groups,windows,...header}=summary(api,clean)
  const rows={groups,windows,hits:clean.hits,team:clean.team}
  const counts={groups:groups.length,windows:windows.length,hits:clean.hits.length,team:clean.team.length}
  if(section==='summary')return {...header,counts}
  check(Object.hasOwn(rows,section),'没有这一类记录')
  const slice=rows[section].slice(offset,offset+limit)
  const ability=k=>clean.abilities[k]
  const items=section==='hits'?slice.map(([time,actor,damage,crit,element,key])=>
      ({time,actor,damage,crit:!!crit,element,key,ability:ability(key)})):
    section==='groups'?slice.map(g=>({...g,ability:ability(g.key)})):slice
  return {section,offset,total:counts[section],next:offset+items.length<counts[section]?offset+items.length:null,items}
}
module.exports={parse,summary,identity,handle,page,MAX_BYTES}
