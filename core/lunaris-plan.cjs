'use strict'
const {actions}=require('./lunaris-actions.cjs')
const replayHp=require('./lunaris-hp.cjs')
const {infer}=require('./lunaris-rolls.cjs')
const primary={'HP':'hp%','HP%':'hp%',ATK:'atk%','ATK%':'atk%',DEF:'def%','DEF%':'def%', 'Crit Rate':'cr','Crit DMG':'cd',
  'Elemental Mastery':'em','Energy Recharge':'er','Healing Bonus':'heal','Physical DMG':'phys%',
  ...Object.fromEntries(['Pyro','Hydro','Cryo','Electro','Anemo','Dendro','Geo'].map(s=>[s+' DMG',s.toLowerCase()+'%']))}
const labels=['HP','ATK','DEF','Elemental Mastery','Crit Rate','Crit DMG','Energy Recharge']
const round=x=>+x.toFixed(4)
const cap=(level,max)=>[20,40,50,60,70,80,90,95,100].find(x=>level<=x&&x<=max)
const recSlot=['sands','goblet','circlet']
const clone=structuredClone
function pieces(api,m){
  const assigned=['',''],main=['hp','atk']
  for(const slot of recSlot){
    const s=m.mainStats.find(x=>x.slot===slot)
    if(!s||!Object.hasOwn(primary,s.stat)||!api.mains[main.length].includes(primary[s.stat]))
      throw Error('缺少可用的主词条 '+slot+' '+(s?.stat||''))
    main.push(primary[s.stat])
    const part=s.icon.match(/^UI_RelicIcon_(\d+)_\d+$/)
    assigned.push(part?api.IDS.s[part[1]]||'':'')
  }
  for(const set of m.sets){
    const k=api.IDS.s[set.setId]
    if(!k||!api.sets[k])throw Error('本地缺少圣遗物套装 #'+set.setId)
    let needed=set.pieces-assigned.filter(x=>x===k).length
    if(needed<0)throw Error('主词条图标和套装件数不一致')
    for(let i=0;i<5&&needed;i++)if(!assigned[i]&&(!api.isCircletSet(k)||i===4)){assigned[i]=k;needed--}
    if(needed)throw Error('无法按套装件数分配部位')
  }
  return main.map((k,i)=>({set:assigned[i],main:k,value:api.maxMain[k]??46.6,literalStats:true,subs:Array.from({length:4},()=>['',0])}))
}
function loadTeam(api,record,report,options,notes){
  const preferred=options.prefer??'auto'
  if(!['auto','V2','V3','native'].includes(preferred))throw Error('未知的角色版本')
  const guessed={'7.3.50':'V2','7.3.51':'V2','7.3.52':'V3'}[record.gameVersion]
  if(record.gameVersion==='7.3.50')notes.add('此记录早于 V2。现有 V2 或 V3 蓝图只能近似复测，无法代表原测试版。')
  const available=options.actors??[]
  if(!Array.isArray(available)||available.length>32)throw Error('本地角色候选数量无效')
  const eligible=new Set(['胡桃','钟离','萍末','青枰','甘雨','魈','重云','闲云','烟绯','申鹤','夜兰','刻晴'])
  const needs=report.roles.filter(r=>r.slot>=0&&eligible.has(r.name))
  const complete=v=>needs.every(r=>available.some(a=>a?.name===r.name+' · 7.4 '+v))
  let requested=preferred==='auto'?guessed||'native':preferred
  if(preferred==='auto'&&guessed&&!complete(guessed)){
    const alternative=guessed==='V3'?'V2':'V3'
    if(complete(alternative))requested=alternative
  }
  if(guessed&&requested!==guessed)notes.add('本次选用'+(requested==='native'?'内置角色':requested)+'，与原记录的版本不同，请按跨版本对照解读。')
  const missing=[], selected=[]
  const team=record.team.map((m,i)=>{
    const {name,key}=report.roles[i]
    try{
      if(!key&&![10000142,10000144].includes(m.avatarId))throw Error('未知角色编号 #'+m.avatarId)
      const candidate=v=>available.filter(a=>a?.name===name+' · 7.4 '+v)
      const kind=requested!=='native'&&eligible.has(name)?requested:null
      const matches=kind?candidate(kind):[]
      if(matches.length>1)throw Error('已启用多个同名 '+kind+' 快照，请保留一个后重试')
      const avatar=matches[0]
      if(!avatar&&kind)throw Error('缺少 '+kind+' 蓝图，请启用后重试或更换版本')
      if(!avatar&&!key)throw Error('缺少角色蓝图，请启用对应的启玄角色包')
      const base=avatar?api.avatarMember(avatar):api.member(key)
      const weapon=api.IDS.w[m.weapon?.id]
      if(!weapon||!api.weapons[weapon])throw Error('本地没有对应武器 '+(m.weapon?.id||''))
      if(api.weapons[weapon].type!==(avatar?.type||api.chars[key].type))throw Error('武器类型与角色不符')
      if(m.weapon.level>90||m.talents.length<3)throw Error('武器或天赋等级资料不足')
      if(m.talents.slice(0,3).some(t=>t.level>10))notes.add(name+'的天赋超过 10 级，已限制为基础 10 级，须核对命座。')
      const out={...base,weapon,wl:m.weapon.level,wcap:cap(m.weapon.level,90),refine:m.weapon.refinement,
        level:m.level,cap:cap(m.level,100),cons:m.constellation,talents:m.talents.slice(0,3).map(t=>Math.min(t.level,10)),
        hp:100,energy:-1,pieces:pieces(api,m),params:'',wp:''}
      selected.push(name+' '+(kind||'内置'))
      return out
    }catch(err){missing.push(name+' · '+err.message);return null}
  })
  return {team,selected,missing}
}
function panel(r){
  if(!r.frames?.[0]?.[7])throw Error('无法读取开场面板')
  return r.frames[0][7].map(s=>[1,8,9,10,12,13,11].map(k=>s[k]))
}
// Infer a distribution of *aggregate* substats. The run does not identify any
// inventory piece. Reserve space for every type before spreading the residual.
function distribute(m,values){
  for(const p of m.pieces)p.subs=[]
  const pairs=Object.entries(values).filter(([,v])=>v>.0005).sort((a,b)=>
     m.pieces.filter(p=>p.main===b[0]).length-m.pieces.filter(p=>p.main===a[0]).length)
  const left=new Map()
  for(const [key,total]of pairs){
    const pieces=m.pieces.filter(p=>p.main!==key&&p.subs.length<4).sort((a,b)=>a.subs.length-b.subs.length)
    if(!pieces.length)continue
    pieces[0].subs.push([key,0])
    left.set(key,total)
  }
  const weight={atk:19.45,hp:298.75,def:23.15,'hp%':5.83,'atk%':5.83,'def%':7.29,cr:3.89,cd:7.77,er:6.48,em:23.31}
  for(let n=0;n<20;n++){
    let best=null,value=.85
    for(const [key,total]of left){
      const choices=m.pieces.filter(p=>p.main!==key&&p.subs.length<4&&!p.subs.some(s=>s[0]===key)).sort((a,b)=>a.subs.length-b.subs.length)
      const pieces=m.pieces.filter(p=>p.subs.some(s=>s[0]===key)).length
      const cost=total/weight[key]/pieces
      if(choices.length&&cost>value){best={key,p:choices[0]};value=cost}
    }
    if(!best)break
    best.p.subs.push([best.key,0])
  }
  for(const [key,total]of left){
    const rows=m.pieces.flatMap(p=>p.subs.filter(x=>x[0]===key)),v=round(total/rows.length)
    for(const row of rows)row[1]=v
    rows[0][1]=Math.max(0,round(total-v*(rows.length-1)))
  }
  for(const p of m.pieces)while(p.subs.length<4)p.subs.push(['',0])
}
function fit(api,execute,p,record,report,notes,options){
  const probe=team=>panel(execute({cmd:'run',plan:{...p,team,duration:1,iterations:1,steps:[{who:0,key:'wait',times:59,params:'',zone:1}]},spatial:false,decisions:false}))
  const baseline=probe(p.team)
  // Finite differences account for the weapon and the exact snapshot's level
  // curve, including HP→ATK conversion, with no hard-coded character base HP.
  const test=clone(p.team)
  for(const m of test){
    m.pieces[1].subs=[['hp%',100],['def%',100],['',0],['',0]]
    m.pieces[0].subs=[['atk%',100],['',0],['',0],['',0]]
  }
  const raised=probe(test)
  const targets=record.team.map(m=>labels.map(k=>{
    const stat=m.stats.find(v=>v.label===k)
    return !stat?null:stat.value*(stat.percent?100:1)
  }))
  // Lunaris HP is the observed in-battle maximum. The baseline already has
  // resonance, passives and weapon effects. A low teammate is not evidence
  // that an attainable target needs *another* Hydro or Yelan bonus.
  const doubleHydro=replayHp.roster(p.team,api.chars)
  const differences=[],adjusted=[],fallback=new Map()
  for(const [i,m]of p.team.entries()){
    const base=baseline[i], n=targets[i], delta=raised[i].map((v,j)=>v-base[j])
    const lack=j=>n[j]==null?0:n[j]-base[j]
    const name=report.roles[i].name
    const share=delta[0]*.25
    const compensate=!!doubleHydro&&options.matchRecordedHp!==false&&n[0]>0&&
      lack(0)<-1&&lack(0)>=-share-1
    if(compensate)adjusted.push(i)
    const offset=compensate?share:0
    const hp=Math.max(0,lack(0)+offset)
    const hpAtk=m.weapon==='staffofhoma'?(.006+.002*m.refine):0
    const atkBase=delta[1]-delta[0]*hpAtk
    const conditional=m.weapon==='deathmatch'?atkBase*(.18+.06*m.refine):0
    const atk=n[1]==null?0:Math.max(0,lack(1)-hpAtk*(hp-offset)+conditional)
    const def=Math.max(0,lack(2))
    const val={em:lack(3),cr:lack(4),cd:lack(5),er:lack(6)}
    if(delta[0]>1&&hp>900)val['hp%']=hp*100/delta[0];else val.hp=hp
    if(atkBase>1&&atk>115)val['atk%']=atk*100/atkBase;else val.atk=atk
    if(delta[2]>1&&def>115)val['def%']=def*100/delta[2];else val.def=def
    if(n.some(v=>v==null))notes.add(report.roles[i].name+'的面板不完整，仅匹配有记录的属性。')
    distribute(m,val)
    // Test one complete legal assignment against the actual engine. Keep the
    // aggregate fit for partial records or when a passive changes the result.
    const required=[lack(0)+offset,lack(1)-hpAtk*(hp-offset)+conditional,...[2,3,4,5,6].map(lack)]
    const candidate=n.every(Number.isFinite)&&infer(m.pieces,required,[delta[0],atkBase,delta[2]])
    if(candidate){
      fallback.set(i,m.pieces)
      m.pieces=candidate
    }
    differences.push({name,expected:n,hpFloor:base[0],hpOffset:round(-offset),hpSubstats:round(hp),legal:false})
  }
  if(adjusted.length){
    replayHp.bind(p,api.chars,adjusted)
    notes.add(adjusted.map(i=>differences[i].name).join('、')+'的记录生命低于本地满主词条下限。仅在这份复现方案中为这些角色抵消一份双水加成，单独计入生命校准，不写进装备。换队或更改对应配装后不再应用。')
  }
  let fitted=probe(p.team),retry=false
  for(const [i,pieces] of fallback){
    const d=differences[i]
    if(!d.expected.every((v,j)=>{
      const precision=j>=4?100:1
      return Math.round(v*precision)===Math.round(fitted[i][j]*precision)
    })){
      p.team[i].pieces=pieces
      retry=true
      continue
    }
    d.legal=true
    const total=k=>round(p.team[i].pieces.flatMap(a=>a.subs).reduce((s,[key,v])=>key===k?s+v:s,0))
    d.hpFlat=total('hp')
    d.hpPercent=total('hp%')
    d.hpSubstats=round(d.hpFlat+d.hpPercent*(raised[i][0]-baseline[i][0])/100)
  }
  if(retry){
    replayHp.bind(p,api.chars,adjusted)
    fitted=probe(p.team)
  }
  const legal=differences.filter(d=>d.legal).map(d=>d.name)
  if(legal.length)notes.add(legal.join('、')+'的候选副词条通过了五星 +20 强化与七项面板显示值核对，无法据此确定原件。')
  const approximate=differences.filter(d=>!d.legal).map(d=>d.name)
  if(approximate.length)notes.add(approximate.join('、')+'只按属性总量估算，未能确认五件可行的强化组合。')
  differences.forEach((d,i)=>{d.actual=fitted[i];d.delta=d.actual.map((v,j)=>d.expected[j]==null?null:round(v-d.expected[j]))})
  if(differences.some(d=>d.delta.some((v,j)=>Math.abs(v)>(j>=4?.05:1))))notes.add('部分开场属性和记录不一致，详见面板差值。保留本地被动与面板下限，不写入负词条。')
  return differences
}

// Align actions against observable field changes and attacks. Waiting in the
// editor overlaps recovery, so use the actual animation locks and remeasure.
// Never use DPS or the random critical results to choose waits.
function retime(execute,p,schedule,record,notes){
  const n=schedule.steps.length
  if(n>220||p.duration>180){
    notes.add('长记录仅还原动作顺序，未插入等待。')
    return schedule
  }
  const waits=Array(n).fill(0)
  const materialize=()=>{
    const steps=[],evidence=[]
    for(let i=0;i<n;i++){
      if(waits[i]&&steps.length+n-i<300){
        steps.push({who:schedule.steps[i-1].who,key:'wait',times:waits[i],params:'',zone:1})
        evidence.push({time:schedule.evidence[i].time,reason:'为对齐观测时点估计等待帧',inferred:true})
      }
      steps.push(schedule.steps[i]);evidence.push(schedule.evidence[i])
    }
    return {steps,evidence}
  }
  if(n<2)return schedule
  let best=null,score=Infinity
  const seen=new Set()
  for(let pass=0;pass<6;pass++){
    const proposal=materialize(),{steps}=proposal
    const key=waits.join(',')
    if(seen.has(key))break
    seen.add(key)
    const r=execute({cmd:'run',plan:{...p,steps,duration:Math.min(600,p.duration+8),iterations:1},spatial:false,decisions:true})
    // A single editor row can produce multiple bars (e.g. Xiao E ×2).
    // The scheduler retains original indices even after automatic swaps.
    const timings=new Map(),requests=new Map(),contacts=new Map(),locks=new Map()
    for(const act of r.why?.actions??[]){
      const row=steps[act.index]
      if(!row||act.state!=='executed'||timings.has(row))continue
      const gap=act.waits.filter(w=>['swap_cd','skill_cd','burst_cd','animation'].includes(w.code)).reduce((v,w)=>v+w.to-w.from,0)
      locks.set(row,(locks.get(row)||0)+gap)
      if(row.key!==act.key||row.who!==act.actor)continue
      timings.set(row,act.start)
      requests.set(act.seq,row)
    }
    for(const hit of r.why?.contacts??[]){
      const row=requests.get(hit.request)
      if(!row||hit.kind!=='damage'||hit.actor!==row.who||!hit.damage||contacts.has(row))continue
      if(row.key==='high_plunge'&&!hit.label.includes('坠地'))continue
      contacts.set(row,hit.frame)
    }
    const origin=record.hits[0]?.[0]===0?r.hits[0]?.[0]||1:1
    let previous=0,changed=false,cost=0
    const anchors=[]
    for(let i=0;i<n;i++){
      const el=schedule.steps[i],start=timings.get(el),prev=schedule.steps[i-1]
      if(start==null){cost+=120;continue}
      if(!i||el.key==='walk'||el.key==='dash'||el.key==='high_plunge'||el.key==='charge'||prev.key==='jump')continue
      const e=schedule.evidence[i]
      const impact=contacts.get(el.key==='jump'?schedule.steps[i+1]:el)
      const anchor=e.impact!=null&&impact!=null?e.impact*60-impact:e.time*60-start
      cost+=Math.min(120,Math.abs(anchor+origin))*(e.impact==null?1:3)
      anchors.push({i,start,shift:anchor+origin,impact:e.impact!=null,who:el.who,key:el.key})
    }
    for(const [position,item]of anchors.entries()){
      const {i}=item
      // Cancel windows within a short string of normals may be longer in the
      // local engine. Use the middle offset across that string, not the delay
      // to the very first input if it makes every later impact late.
      let shift=item.shift
      if(item.key==='skill'&&anchors[position+1]?.key==='attack'&&anchors[position+1].who===item.who){
        const offsets=[shift]
        for(const next of anchors.slice(position+1,position+10)){
          if(next.who!==item.who||next.key!=='attack'||!next.impact||waits[next.i]||next.shift>shift+6)break
          offsets.push(next.shift)
        }
        if(offsets.length>=4)shift=Math.min(shift,offsets.sort((a,b)=>a-b)[Math.floor(offsets.length/2)])
      }
      const residual=Math.round(shift)-previous
      if(residual<=3&&(!waits[i]||residual>=-3))continue
      const lock=residual>0?locks.get(schedule.steps[i])||0:0
      const next=Math.max(0,Math.min(3600,waits[i]+residual+lock))
      previous+=next-waits[i]-lock;changed||=next!==waits[i];waits[i]=next
    }
    if(cost<score){
      score=cost
      const final=schedule.steps.at(-1)
      const lastHit=contacts.get(final),lastStamp=schedule.evidence.at(-1).impact??(final.key==='high_plunge'?schedule.evidence.at(-2)?.impact:null)
      best={...proposal,origin,lastHit:lastStamp!=null&&Math.abs(record.result.elapsed-lastStamp)<.1?lastHit:null}
    }
    if(!changed)break
  }
  return best||schedule
}
// Compare on the chosen draft, not two independently fitted builds. This is
// an explicit desktop operation. Runtime programs come only from local actors.
function compareVersions(api,execute,record,report,options,p){
  const pair=['V2','V3'].map(prefer=>loadTeam(api,record,report,{...options,prefer},new Set()))
  const missing=pair.flatMap(t=>t.missing)
  if(missing.length)return {missing}
  const slots=p.team.map((_,i)=>i).filter(i=>pair[0].team[i].avatar&&pair[1].team[i].avatar)
  if(!slots.length)return {missing:['这支队伍没有可用于 V2 和 V3 对照的启玄角色。']}
  const all=slots.reduce((n,i)=>n|(1<<i),0), cache=new Map()
  function score(mask){
    if(cache.has(mask))return cache.get(mask)
    const team=p.team.map((m,i)=>{
      if(!(all&(1<<i)))return m
      const replacement=pair[(mask>>i)&1].team[i]
      return {...m,id:replacement.id,avatar:replacement.avatar}
    })
    const plan={...p,team}
    api.validate(plan)
    const r=execute({cmd:'run',plan,spatial:false,decisions:false})
    const item={dps:r.dps,teams:r.teams,counts:team.map((_,i)=>r.hits.filter(h=>h[1]===i).length),
      hits:r.hits.length,warnings:r.warnings.slice(0,8)}
    cache.set(mask,item)
    return item
  }
  const v2=score(0),v3=score(all)
  const alone=p.team.map((_,i)=>slots.includes(i)?score(1<<i).dps-v2.dps:null)
  const warnings=[...new Set([...cache.values()].flatMap(r=>r.warnings))]
  return {v2,v3,alone,warnings,missing:[],runs:cache.size}
}
function draft(api,execute,record,report,options){
  const notes=new Set(report.notes)
  const {team,selected,missing}=loadTeam(api,record,report,options,notes)
  const schedule=actions(record,report)
  for(const t of schedule.notes)notes.add(t)
  if(record.result.elapsed<1||record.result.elapsed>600)missing.push('排轴模拟支持 1 到 600 秒，此记录可只读查看。')
  if(!schedule.steps.length)missing.push('没有可还原的前台动作。')
  if(schedule.steps.length>300)missing.push('推测动作超过 300 步，请分段复核。')
  if(missing.length)return {missing,selected,notes:[...notes],evidence:schedule.evidence.slice(0,300)}
  for(const s of schedule.steps)if(s.params==='collision=1'&&!team[s.who].avatar?.moves?.high_plunge?.argumentHints?.collision){
    s.params=''
    notes.add('当前角色缺少可用的下落碰撞参数，仅保留落地。')
  }
  const enemy=options.enemy??90,res=options.res??10
  const p={...api.preset(3),title:('Lunaris · '+report.roles.slice(0,team.length).map(r=>r.name).join(' / ')+' · 估算').slice(0,60),
    steps:schedule.steps,team,duration:record.result.elapsed,delay:3,iterations:100,cycles:1,simulateDisplacement:false,
    ignore:options.ignoreEnergy===true,hitlag:true,particles:0,hurt:0,custom:false,script:'',fixedSeed:7741,enemy,res,
    overrides:record.enemy.monsterId===24010101?{physical:70}:{}}
  api.validate(p)
  if(p.ignore)notes.add('诊断模式已忽略爆发能量限制。此结果不能用于判断循环能否续上。')
  p.lunaris=record
  const panels=fit(api,execute,p,record,report,notes,options)
  const {steps,evidence,origin,lastHit}=options.timing===false?schedule:retime(execute,p,schedule,record,notes)
  p.steps=steps
  const includeStartup=options.includeStartup!==false&&record.hits[0]?.[0]===0&&origin>1
  if(includeStartup){
    const end=Math.ceil((p.duration*60+origin)-1e-7)
    const tail=lastHit>=end&&lastHit-end<6?lastHit+1-end:0
    const seconds=(end+tail)/60
    if(seconds<=600){
      p.duration=+seconds.toFixed(6)
      notes.add('原记录第 0 秒已有命中。按本地首击 F'+origin+' 补入起手，模拟时长为 '+p.duration.toFixed(3)+' 秒。DPS 分母包含起手。')
      if(tail)notes.add('为覆盖原记录最后 0.1 秒内的对应命中，末尾延长了 '+tail+' 帧。')
    }
  }
  api.validate(p)
  notes.add('副词条按总面板估算，花羽与主词条按满强化处理。导入不会写入个人练度。')
  notes.add('记录只给出命中和触发。起手、打断、漏击和反应需复核，默认满血满能、单目标、保留本地元素反应。')
  const sim=execute({cmd:'run',plan:p,spatial:false,decisions:true})
  const trace=sim.why?.actions??[]
  const firstStop=trace.find(a=>a.state!=='executed'&&a.state!=='cancelled')
  const observed=evidence.map(e=>({...e,status:'未执行',frame:null}))
  for(const a of trace){
    const e=observed[a.index]
    if(!e)continue
    if(a.key!=='swap'||steps[a.index].key==='swap'){
       e.frame??=a.start
       e.status=a.state==='executed'?'已执行':a.label||'未执行'
    }
    for(const w of a.waits??[]){
       if(!['swap_cd','insufficient_energy','skill_cd','burst_cd'].includes(w.code))continue
       const issue=w.reason+' '+(w.to-w.from)+' 帧'
       if(!e.warning?.includes(issue))e.warning=[e.warning,issue].filter(Boolean).join('，')
    }
  }
  if(firstStop)notes.add('样本中第 '+(firstStop.index+1)+' 步（'+report.roles[firstStop.actor]?.name+'）未执行。'+(observed[firstStop.index]?.warning||firstStop.reason||'请核对时间和可用能量。'))
  const counts=team.map((_,i)=>sim.hits.filter(h=>h[1]===i).length)
  const result={total:sim.total,dps:sim.dps,seconds:sim.seconds,iterations:sim.iterations,health:sim.lunarisHealth,
     startup:p.duration-record.result.elapsed,
     counts,teams:sim.teams,hitCount:sim.hits.length,warnings:sim.warnings.slice(0,12),
     sample:sim.hits.map(h=>[h[0],h[1],h[7]]),
     reactions:sim.hits.filter(h=>h[4]&&h[4]!=='—').length}
  if(result.warnings.length)notes.add('本地试跑提示　'+result.warnings.join('、'))
  let comparison
  if(options.compareVersions===true){
    try{comparison=compareVersions(api,execute,record,report,options,p)}
    catch(e){comparison={missing:['版本对照未完成。'+e.message]}}
  }
  return {plan:p,notes:[...notes],selected,missing,panels,evidence:observed,local:result,comparison}
}
module.exports={pieces,loadTeam,distribute,draft}
