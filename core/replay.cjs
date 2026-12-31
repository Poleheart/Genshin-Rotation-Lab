'use strict'
// Portable replays are constructed from allowed data fields. A film is never
// treated as a plan. Only explicit resume resolves inputs in the local catalog.
const fs=require('node:fs'),path=require('node:path')
const {createHash}=require('node:crypto')
const {isDeepStrictEqual:same}=require('node:util')
const scenes=require('./scenes.cjs')
const format='rotation-lab/interactive-replay-1'
const check=(ok,why='回放中的数据无效')=>{if(!ok)throw Error(why)}
const num=x=>{check(Number.isFinite(x)&&Math.abs(x)<1e26);return x}
const int=(x,lo=0,hi=2147483647)=>{check(Number.isInteger(x)&&x>=lo&&x<=hi);return x}
const flag=x=>{check(typeof x==='boolean');return x}
const list=(l,hi=1000000)=>{check(Array.isArray(l)&&l.length<=hi);return l}
const choose=(x,s)=>{check(s.includes(x));return x}
const word=(x,s,alt='')=>s.includes(x)?x:alt
const tokens=s=>s.split(' ')
const targetReasons=tokens('尚未发现目标 失去目标 首次发现目标 重新发现目标 转向诱敌物 结束诱敌 前台角色更换 目标确认完成 改为独立索敌 收到成员指令')
// Export and reopen use the same range and identity checks. A target
// transition during a committed cast need not match that cast's aim.
function targeting(t,d){
 const status=choose(t.status,tokens('未发现 已丢失 确认中 跟踪中'))
 const reason=choose(t.reason,targetReasons)
 const since=int(t.since,d.born,d.frame)
 const ready=int(t.ready,0,since+10800)
 const visible=status==='确认中'||status==='跟踪中'
 check(visible?ready>=since&&(ready>d.frame)===(status==='确认中'):ready===0)
 const distance=(v,max)=>{check(num(v)>=0&&v<=max);return v}
 const safe={status,reason,since,ready,near:distance(t.near,200),far:distance(t.far,200),
  moveMargin:distance(t.moveMargin,100),sightMargin:distance(t.sightMargin,100)}
 check(safe.near<=safe.far&&safe.far<=d.sight)
 if(t.leader!=null){
  safe.leader=int(t.leader,1,6)
  check(visible&&safe.leader!==d.slot)
 }
 check((d.state==='起手'||d.state==='目标变化')===!!t.cast)
 if(t.cast){
  const a=t.cast,start=d.state==='起手'
  const lockAt=int(a.lockAt,start?d.frame:d.born,d.frame+3600)
  const strikeAt=int(a.strikeAt,lockAt,d.frame+3600)
  const locked=flag(a.locked)
  check(start?status==='跟踪中'&&!locked:locked===(lockAt<=d.frame))
  safe.cast={lockAt,strikeAt,locked}
  if(a.aimSlot!=null)safe.cast.aimSlot=int(a.aimSlot,1,4)
  if(start)check(d.focus?!a.aimSlot:a.aimSlot===d.actor+1)
 }
 if(d.state==='重新索敌')check(status==='确认中')
 if(d.state==='目标变化')check(d.why===reason)
 return safe
}
const strategyOutcomes=tokens('被打断 命中 被规避 全部落空 正常收招')
function policy(src,d){
 check(src&&src.history)
 const h=src.history,n=d.frame-d.born
 const history={held:int(h.held,0,n),lastAge:int(h.lastAge,-1,n),age:int(h.age,-1,n),consecutive:int(h.consecutive,0,n+1)}
 if(history.lastAge>=0){
  history.result=choose(h.result,strategyOutcomes)
  check(history.result===d.result&&history.lastAge===d.frame-d.ended)
  check(history.age===-1||history.age>=history.lastAge)
 }else check(h.result==null&&history.age===-1)
 if(history.consecutive)check(history.age>=0&&history.age===history.lastAge)
 const clean={weight:int(src.weight,1,10000),history,...fields(src,'','fallback avoidRepeat filtered inPool')}
 check(!clean.fallback||!clean.avoidRepeat&&!clean.filtered)
 return clean
}
// Preserve the resulting draw and its numbered intervals, never an
// expression, a source node id or an author-supplied trace caption.
function selection(src,d){
 check(src&&d.moves?.length>1&&d.moves.every(m=>m.strategy))
 const safe={ordinal:int(src.ordinal,1,d.frame-d.born+1),total:int(src.total,0,240000),draw:int(src.draw,0,src.total)}
 if(src.fallback!=null)safe.fallback=flag(src.fallback)
 check(d.moves.filter(m=>m.strategy.fallback).length===1&&new Set(d.moves.map(m=>m.node)).size===d.moves.length)
 const pool=d.moves.filter(m=>m.strategy.inPool)
 check(pool.reduce((v,m)=>v+m.strategy.weight,0)===safe.total)
 check((pool.length>1)===(safe.draw!==0))
 check(pool.some(m=>m.strategy.fallback)===!!safe.fallback&&(!safe.fallback||pool.length===1))
 if(pool.length){
  check(['起手','转身','回到场中'].includes(d.state))
  let ticket=safe.draw
  check(pool.find(m=>(ticket-=m.strategy.weight)<=0)?.node===d.node)
 }else check(!['起手','转身','回到场中'].includes(d.state))
 return safe
}
const commandReasons=tokens('指挥者不可用 等待指挥招式 等待响应帧 响应窗口已过 本次已响应')
function command(q,d,m,alias,issued,accepted){
 const leader=int(q.leader,1,6),delay=int(q.delay,1,10800),window=int(q.window,1,10800)
 const state=choose(q.state,[...commandReasons,'可响应'])
 check(typeof q.name==='string'&&q.name.trim().length>0)
 const sent=int(q.sent,-1,d.frame-1),name=alias(q.name)
 check(leader!==d.slot&&delay+window<=10800&&!m.after&&!m.strategy?.fallback)
 if(m.why!=='等待重拳出击鸭冲锋齐射')check(state==='可响应'?!commandReasons.includes(m.why):state===m.why)
 if(sent===-1)check(state==='指挥者不可用'||state==='等待指挥招式')
 else{
  check(sent>=d.born&&issued.get(leader+'/'+sent)===name)
  check((state==='本次已响应')===accepted.has(d.slot+'/'+leader+'/'+sent))
  const age=d.frame-sent
  // A faster sibling can already have spent this order on the same actor.
  if(state!=='本次已响应')check(state===(age<delay?'等待响应帧':age<delay+window?'可响应':'响应窗口已过'))
 }
 return {leader,name,delay,window,sent,state}
}
const poiseReasons=tokens('霸体保护 削韧 破韧硬直 破韧恢复 韧性回满')
function enemyPoise(p,d){
 const why=choose(d.why,poiseReasons),f=d.frame
 const row={before:num(p.before),after:num(p.after),limit:num(p.limit)}
 check(row.limit>0&&row.limit<=100000&&row.before>=0&&row.after>=0&&row.before<=row.limit&&row.after<=row.limit)
 if(why==='破韧恢复'||why==='韧性回满'){
  check(p.source==null&&p.input==null&&row.after===row.limit)
  check(why==='破韧恢复'?row.before===0:row.before>0)
 }else{
  row.source=int(p.source,1,4)
  row.input=num(p.input)
  check(row.input>0&&row.input<=999999999&&row.before>0)
  if(why==='霸体保护'){
   check(row.before===row.after&&d.node)
   row.armorEnd=int(p.armorEnd,f+1,f+10800)
  }else if(why==='破韧硬直'){
   check(row.before<=row.input&&row.after===0)
   row.brokenUntil=int(p.brokenUntil,f+1,f+3600)
  }else check(row.after>0&&row.before>row.input&&Math.abs(row.before-row.input-row.after)<1e-8)
 }
 if(p.regen!=null){
  row.regen=num(p.regen)
  check(row.regen>0&&row.regen<=100000&&row.after>0&&row.after<row.limit)
  if(p.regenAt!=null)row.regenAt=int(p.regenAt,d.born,f+10800)
 }else check(p.regenAt==null)
 if(p.cooldownEnd!=null){
  check(d.node)
  row.cooldownEnd=int(p.cooldownEnd,f+1,f+10800)
 }
 return row
}
function fields(src,numbers='',flags='',words={}){
 const out={}
 for(const k of tokens(numbers))if(k&&src[k]!=null)out[k]=num(src[k])
 for(const k of tokens(flags))if(k&&src[k]!=null)out[k]=flag(src[k])
 for(const [k,choices] of Object.entries(words))if(src[k]!=null)out[k]=choose(src[k],choices)
 return out
}
const elements=tokens('物理 物理伤害 火元素 水元素 冰元素 雷元素 风元素 岩元素 草元素 火 水 冰 雷 风 岩 草')
const reactions=tokens('— 蒸发 融化 扩散 超载 超导 感电 冻结 碎冰 结晶 激化 蔓激化 超激化 原激化 燃烧 绽放 超绽放 烈绽放 月绽放 月结晶 月感电 星烁 星超导 星扩散')
const kinds=tokens('player enemy core field orbit summon construct pickup gadget object danger')
const outcomes=tokens('picked hit aura outside interval duplicate blocked limit excluded dead locked ignored filtered height invulnerable inactive untargetable unselectable miss')
const shapes=tokens('circle box arc fan single set target all point none sector')
function movie(r){
 const s=r.spatial
 check(s?.version===1,'本次模拟没有完整二维战场。请用随包引擎重算。')
 const end=int(s.end,0,36000),cut=s.cut==null?undefined:int(s.cut,1,end+1)
 check(r.frames.length===end+1&&s.tracks.length<=120000,'战场与帧记录长度不一致')
 const numbers=new Map(),attacks=new Map()
 const index=(m,k)=>{if(!m.has(k))m.set(k,m.size+1);return m.get(k)}
 const token=k=>/^[ta][0-9]{1,9}$/.test(k)&&typeof k==='string'?k:'o'+index(numbers,k)
 const name=k=>'攻击 '+index(attacks,k)
 const shape=b=>{
  if(!b)return
  const safe=fields(b,'x y dx dy r width length angle key inner')
  check((safe.inner??0)>=0&&(safe.inner??0)<=(safe.r??0)&&Object.values(safe).every(n=>Math.abs(n)<=1e6)&&['r','width','length'].every(k=>safe[k]==null||safe[k]>=0),'回放中的几何范围无效')
  return {kind:word(b.kind,shapes,'none'),...safe}
 }
 const coords=t=>{let v=fields(t,'x y dx dy r');check((v.r??0)>=0&&Object.values(v).every(x=>Math.abs(x)<=100000));return v}
 // Strip user-defined action names and graph ids. Stable numeric labels
 // retain the visual relationship between a warning and its resolution.
 const intentions=tokens('已击破 石化 冻结 瘫痪 停止行动 无目标 返回出生点 警戒 准备 回到场中 等待固定行动 转身 接近 拉开距离 观察 瞄准 收招 已锁定 判定中 已判定 落空 规避 命中 仅判定 护盾吸收 持续区域 保持距离 重新索敌 破韧硬直')
 // A portable film exposes only that a lure attracted the attack.
 const distracted=i=>i?.focus?{focus:'诱敌物'}:{}
 const moves=new Map()
 const intent=i=>{
  if(!i)return
  const t=fields(i,'start lock strike end part x y inner')
  check(Object.values(t).every(n=>Math.abs(n)<=1e6))
  return {...t,...distracted(i),state:word(i.state,intentions,'观察'),...(i.move?{move:'敌方招式 '+index(moves,i.move)}:{})}
 }
 const sample=p=>({f:int(p.f,0,end),intent:intent(p.intent),...coords(p),primary:!!p.primary,area:shape(p.area),members:p.members&&list(p.members,1024).map(token)})
 let indexed=0
 const spatial={version:1,end,cut,tracks:list(s.tracks).map(t=>{
  const first=int(t.start,0,end)
  const result={id:token(t.id),kind:word(t.kind,kinds,'object'),owner:int(t.owner,-1,3),start:first,end:int(t.end,first,end),
   ...fields(t,'slot generation height'),steps:list(t.steps,36002).map(sample)}
  indexed+=1+Math.floor(result.end/60)-Math.floor(first/60)
  check(indexed<=2000000,'回放中的对象数量超过读取上限')
  check(result.steps.length&&result.steps[0].f<=first&&result.steps.every((p,i,a)=>!i||p.f>=a[i-1].f))
  return result
 })}
 const test=t=>({key:int(t.key,-1),kind:word(t.kind,kinds,'object'),state:word(t.state,outcomes,'miss'),
  ...coords(t),hit:int(t.hit??0),contact:t.contact&&fields(t.contact,'part angle x y')})
 const tests=t=>t?list(t,2048).map(test):[]
 const select=v=>{
  if(!v)return
  let o={...fields(v,'f','only'),checks:tests(v.checks)}
  if(v.sweep){const a=v.sweep
   o.sweep={...fields(a,'number start x y prevX prevY from to','swept'),kind:word(a.kind,tokens('fire beam overdrive water manual'),'manual'),via:list(a.via??[],4096).map(num)}
  }
  if(v.view)o.view={...fields(v.view,'start end radius angle','swept'),seen:list(v.view.seen??[],2048).map(t=>fields(t,'key f part x y originX originY bearing'))}
  return o
 }
 spatial.attacks=list(s.attacks).map(a=>({f:int(a.f,0,end),actor:int(a.actor,-1,3),...fields(a,'source origin','hostile aura locked'),
  name:name(a.name),element:word(a.element,elements,'—'),shape:shape(a.shape)||{kind:'none'},checks:tests(a.checks),selection:select(a.selection)}))
 const hits=list(r.hits).map(h=>{
  const row=[int(h[0],0,end),int(h[1],-1,3),name(h[2]),word(h[3],elements,'—'),word(h[4],reactions,'—'),!!h[5],int(h[6],-1),num(h[7])]
  // No private breakdown/skill text or custom metadata in a shared clip.
  if(h[9]!=null)row.push(null,{kind:choose(h[9].kind,['duck','shield','feedback']),display:num(h[9].display)})
  return row
 })
 const bossPhases=tokens('常态 待命 已击破 过载瘫痪 干扰中 失控冲撞 已撞击 撤回 歼灭鸭 全装甲歼灭鸭 奋勇 奋勇状态·急袭 饮用·小口 饮用·豪饮 雷击麻痹 倒地硬直 豪胆未满')
 const target=(t,i)=>{
  const o=t[18]??{}
  const meta=fields(o,'slot generation height shaved wave stage since feedback healed','armor defeated broken')
  const wave=o.cap!=null&&o.drinkIn!=null
  if(o.duck===true)Object.assign(meta,fields(o,'live pending direct childDamage charged needed recorded collisionIn','duck'))
  if(wave)Object.assign(meta,fields(o,'cap drinkIn drinking shieldMax shield stunned stun stunMax','interference'))
  const hp=typeof t[2]==='number'?num(t[2]):null
  // Keep only recognised element names and gauge values, never a custom label.
  const aura=typeof t[1]==='string'?Array.from(t[1].matchAll(/(水元素|火元素|冰元素|雷元素|风元素|岩元素|草元素|冻结|激化|燃烧) (\d{1,3}(?:\.\d{1,4})?) U/g),m=>m[1]+' '+Number(m[2])+' U').join(' '):''
  const n=k=>typeof t[k]==='number'?num(t[k]):0
  return [n(0),aura,hp,n(3),wave||o.duck===true?word(t[4],bossPhases):'',n(5),'',n(7),wave?n(8):0,'','目标 '+(i+1),t[11]!==false,n(12),n(13),n(14),n(15),n(16),n(17),meta]
 }
 const tasks=tokens('普通攻击 重击 元素战技 元素爆发 下落攻击 瞄准射击 走路 行走 跳跃 闪避 冲刺 切换角色 待机 等待 回位 受击')
 const frames=list(r.frames,36001).map(f=>[int(f[0],0,3),word(String(f[1]).split('·')[0],tasks,'动作'),null,null,null,null,null,null,list(f[8]||[],256).map(target)])
 // Combat text can include custom blueprints or other private labels. Keep
 // only typed results and ordinal names shared with the map. Re-applying the
 // same pass when opening a file rejects added fields, free text or bad slots.
 const film={spatial,hits,frames}
 if(r.enemyActions?.length){
  const states=tokens('起手 锁定 收招完成 中断 仅判定 落空 规避 护盾吸收 命中 区域生成 区域结束 成员碰撞 反应伤害 生命流失')
  const type=tokens('pyro hydro electro dendro cryo anemo geo physical none')
  const rx=tokens('蒸发 融化 冻结 感电 超载 超导')
  film.enemyActions=list(r.enemyActions,150000).map(a=>{
   const item={...distracted(a),frame:int(a.frame,0,end),actor:int(a.actor,-1,3),slot:int(a.slot,1,256),
     state:word(a.state,states,'判定'),name:'敌方招式 '+index(moves,a.name),
     ...fields(a,'part damage absorbed lost debtBefore debtAfter debtMultiplier hitPower','field',{element:type})}
   if(a.aimSlot!=null){check(!a.focus);item.aimSlot=int(a.aimSlot,1,4)}
   if(a.why==='破韧硬直'&&(item.state==='中断'||item.state==='收招完成'))item.why=a.why
   if(a.contact)item.contact=fields(a.contact,'units cooldown before after applied amplify frozen extra extraLost extraShield','',{prior:type,name:rx})
   return item
  })
 }
 if(r.enemyDecisions?.length){
  // Apply the same allow-list and the same anonymous ordinals on export
  // and on reopen. Do not keep user-supplied identifiers, reasons or labels.
  const nodes=new Map(),alias=k=>'敌方招式 '+index(moves,k)
  const trackingStates=tokens('重新索敌 保持距离 目标变化')
  const states=tokens('起手 准备 警戒 返回出生点 转身 回到场中 观察 接近 拉开距离 韧性').concat(trackingStates)
  const verdicts=tokens('被打断 命中 被规避 全部落空 正常收招 造成生命损失 被护盾吸收')
  const choiceWhy=tokens('其余招式均未通过筛选 满足起手条件 前招满足接招条件 等待登场准备结束 自身超出活动范围 目标超出警戒距离 目标超出追击范围 锁定前来不及对准 招式需要回到出生点 等待可用招式 原地行动，等待可用招式 调整到常用距离 进入招式的起手距离 同级按轮转顺序 优先级领先 等待重新确认目标 未越过重新移动边界').concat(targetReasons)
  const rejection=tokens('已选中 先转身再选招 先归位再选招 用于决定走位 前招结果不符 前招不符 优先级较低 同级接招优先 同级按轮转顺序 未到固定帧 前招或结果不符 已过衔接窗口 冷却中 距离过近 距离过远 形态或机制不符 未到生命阈值 选招条件不满足 无法移动回出生点 等待重拳出击鸭冲锋齐射 目标保持不足 收招后间隔中 已达连续上限 无可用招式')
  choiceWhy.push('常规招式均不可用，启用兜底','同级按权重选择','常规招式通过筛选','响应指挥招式',...poiseReasons)
  rejection.push('禁止连续选中','策略条件不满足','常规招式可用','同级权重未选中',...commandReasons)
  const issued=new Map(),accepted=new Set()
  const gate=tokens('any shield clear mechanism normal weak')
  const rows=list(r.enemyDecisions,2049)
  let total=0,last=0
  film.enemyDecisions=rows.map((d,i)=>{
   const frame=int(d.frame,last,end);last=frame
   if(d.slot===0){
    check(i===rows.length-1&&d.state==='记录上限')
    return {frame,slot:0,state:'记录上限',why:'后续选招明细已省略，战斗继续结算'}
   }
   check(i<2048)
   const slot=int(d.slot,1,256),node=k=>'n'+index(nodes,slot+'/'+k)
   const item={frame,slot,actor:int(d.actor,-1,3),target:int(d.target,1),born:int(d.born,0,frame),enemy:'目标 '+slot,
    ...distracted(d),state:word(d.state,states,'观察'),why:word(d.why,choiceWhy,'其他条件'),
    ...fields(d,'distance homeDistance homeOffset sight leash ready')}
   if(d.node)item.node=node(d.node)
   check((item.state==='韧性')===!!d.poise)
   if(d.poise){
    check(!d.selection&&!d.moves&&!d.targeting)
    item.poise=enemyPoise(d.poise,item)
   }
   if(trackingStates.includes(item.state))check(!!d.targeting)
   if(d.targeting)item.targeting=targeting(d.targeting,item)
   if(d.name)item.name=alias(d.name)
   if(d.previous)Object.assign(item,{previous:alias(d.previous),result:word(d.result,verdicts,'已结束'),ended:int(d.ended??0,0,frame)})
   if(d.moves?.length)item.moves=list(d.moves,24).map(a=>{
    check(++total<=8192)
    const move={node:node(a.node),name:alias(a.name),why:word(a.why,rejection,'其他条件'),
     ...fields(a,'priority min max ready window stage hpBelow','home skipped',{gate})}
    if(move.gate==='any')delete move.gate
    if(a.strategy!=null)move.strategy=policy(a.strategy,item)
    if(a.focusFrames||a.restFrames||a.streakLimit||a.streakFrames){
     for(const k of ['focusFrames','restFrames','streakFrames','streakLimit']){
      if(a[k]!=null)move[k]=int(a[k],1,k==='streakLimit'?60:10800)
     }
     check(!!move.streakLimit===!!move.streakFrames)
     if(a.held!=null)move.held=int(a.held,1,frame-item.born)
     if(a.used){
      move.used=flag(a.used)
      const start=int(a.lastStart??0,item.born,frame),end=int(a.lastEnd??0,start,frame)
      if(start)move.lastStart=start
      if(end)move.lastEnd=end
      if(a.streak!=null){
       check(move.streakLimit>0&&frame-end<move.streakFrames)
       move.streak=int(a.streak,1,move.streakLimit)
      }
     }
    }
    if(a.after)move.after=alias(a.after)
    if(a.outcome)move.outcome=word(a.outcome,verdicts,'已结束')
    if(a.command!=null)move.command=command(a.command,item,move,alias,issued,accepted)
    else check(!commandReasons.includes(move.why))
    return move
   })
   if(item.why==='响应指挥招式')check(item.state==='起手'&&item.moves?.some(m=>m.why==='已选中'&&m.command?.state==='可响应'))
   if(item.state==='起手'){
    issued.set(slot+'/'+frame,item.name)
    const order=item.moves?.find(m=>m.why==='已选中')?.command
    if(order)accepted.add(slot+'/'+order.leader+'/'+order.sent)
   }
   if(d.selection!=null)item.selection=selection(d.selection,item)
   else check(!item.moves?.some(m=>m.strategy))
   return item
  })
 }
 return film
}


// Only the bundled exercise number travels with a recognised laboratory actor.
// Neither private object ids nor user-defined graphs are copied to the film.
const exemplars=new Map()
function example(n){
 int(n,9,11)
 if(!exemplars.has(n)){
  const root=path.join(__dirname,'..','examples','交互排轴')
  const file=fs.readdirSync(root).find(k=>k.startsWith(String(n).padStart(2,'0')+' ')&&k.endsWith('.json'))
  check(file,'当前安装中缺少对应的随包练习')
  exemplars.set(n,JSON.parse(fs.readFileSync(path.join(root,file),'utf8').replace(/^\uFEFF/,'')).team[0].avatar)
 }
 return structuredClone(exemplars.get(n))
}
function equalScene(a,b){
 // The editor materialises optional false flags and zero gauge rates.
 const normal=(v,k='')=>{
  if(Array.isArray(v))return v.map(n=>normal(n))
  if(v&&typeof v==='object')return Object.fromEntries(Object.entries(v).filter(([f,x])=>
   !(x===false||x===0&&(k==='rates'||f==='stellar')||f==='links'&&Array.isArray(x)&&!x.length)).map(([f,x])=>[f,normal(x,f)]))
  return v
 }
 const copy={...a,id:b.id,name:b.name}
 return same(normal(copy),normal(b))
}
// A generated course travels only as bounded numbers. Rebuild every
// trigger, label and timer locally, and compare against the full program.
function restoreWaves(rec){
 const points=list(rec.positions,5)
 check(points.length>=2)
 const gap=int(rec.gap,1,3600000)
 const spots=points.map(p=>{
  const spot=fields(p,'x y radius')
  check(Math.abs(spot.x)<=100&&Math.abs(spot.y)<=100&&spot.radius>=.1&&spot.radius<=10)
  return spot
 })
 const hp=points.map(p=>int(p.hp,1,999999999))
 const program=require('./encounter-waves.cjs').make(hp,gap,spots)
 for(const [i,p] of points.entries()){
  if(p.defeatParticles!=null)program.scene.units[i].defeatParticles=int(p.defeatParticles,1,100)
 }
 return {data:{program},run:{manual:false,inputs:[]}}
}
function waveReference(pkg){
 const {program:g,rehearsal:r}=pkg
 check(!r?.manual&&!r?.inputs?.length,'连续波次不能携带额外交互，请导出仅回看')
 const timer=g.events?.find(e=>e.on==='down')?.actions?.find(a=>a.op==='timer')
 const rec={id:g.id,gap:timer?.value?.value,positions:list(g.scene.units,5).map(p=>fields(p,'x y radius hp defeatParticles'))}
 const {data}=restoreWaves(rec)
 // The desktop editor materialises height=0 and omits an empty behavior list.
 const canonical=a=>({...a,behaviors:a.behaviors??[],scene:{...a.scene,units:a.scene.units.map(u=>({height:0,...u}))}})
 check(equalScene(canonical(g),canonical(data.program)),'连续波次与内置规则不符，请导出仅回看')
 return rec
}
function restoreScene(api,rec){
 if(rec.id==='practice_waves_v1')return restoreWaves(rec)
 const options={first:int(rec.first,0,2),data:rec.table?'table':'video'}
 const data=scenes.make(api,choose(rec.id,scenes.ids),options)
 const scene=data.program.scene
 check(rec.positions.length===scene.units.length)
 for(const [i,u] of scene.units.entries()){
  const x=fields(rec.positions[i],'x y radius height hp defeatParticles')
  if(x.defeatParticles!=null)int(x.defeatParticles,0,100)
  check(Math.abs(x.x)<=1e4&&Math.abs(x.y)<=1e4&&x.radius>0&&x.radius<=1e3&&x.height>=0&&x.height<=1e3&&x.hp>=1&&x.hp<=1e12)
  Object.assign(u,x)
 }
 data.program.hp=scene.units[0].hp
 const refs=[...scene.units,...scene.links].map(u=>u.id)
 const run={manual:rec.manual===true,inputs:list(rec.inputs,1024).map((v,i)=>({
  id:'interaction_'+i,...fields(v,'at generation instance','',{action:['break','cut','ram','use'],ref:refs})
 }))}
 return {data,run}
}
// A known encounter can be rebuilt from the shipped library. Never send
// the player's graph, and reject any change in an active numeric parameter.
function standardActions(api,id,program){
 const standard=require('./enemy-actions.cjs').forEncounter(id,api.enemies[id].name,program.scene)
 function norm(x){
  if(Array.isArray(x))return x.map(norm)
  if(!x||typeof x!=='object')return x
  const y={...x}
  delete y.node
  if(y.gate==='any')delete y.gate
  if(y.shape&&!['fan','sweep'].includes(y.shape))delete y.angle
  if(y.shape&&!['box','shot','charge','sweep','ring'].includes(y.shape))delete y.width
  return Object.fromEntries(Object.entries(y).filter(([,v])=>v!==false&&v!==0).map(([k,v])=>[k,norm(v)]))
 }
 return same(norm(program.behaviors),norm(standard))
}
function sceneReference(api,pkg){
 const a=pkg.program
 if(a?.scene&&a.id==='practice_waves_v1')return waveReference(pkg)
 if(a?.scene)for(const id of scenes.ids){
  if(a.scene.units.length!==scenes.make(api,id).program.scene.units.length)continue
  for(const first of id===83?[0,1,2]:[0])for(const table of id===77?[false,true]:[false]){
   const positions=a.scene.units.map(u=>fields(u,'x y radius height hp defeatParticles'))
   const rec={id,first,table,positions,manual:!!pkg.rehearsal?.manual,inputs:[]}
   const {data}=restoreScene(api,rec)
   const {behaviors,...stage}=a
   if(!equalScene(stage,data.program))continue
   if(behaviors!=null&&!standardActions(api,id,a))continue
   const {run}=restoreScene(api,{...rec,inputs:pkg.rehearsal?.inputs??[]})
   rec.inputs=run.inputs
   return rec
  }
 }
 throw Error('敌人蓝图未匹配到随包遭遇，不能携带源图')
}
// StoryArguments and ActionArguments expose these native parameters in the
// desktop editor, outside the character catalog. Keep their actor/action
// scopes and bounds here, including the measured timings of exercise 22.
const nativeParams={
 'anastasya/-':{quick:[0,1]},
 'danica/-':{quick:[0,1],link_travel:[0,120],particle_delay:[0,600],electro_res_delay:[0,600]},
 'odette/skill':{miss:[0,1]},
 'alyosha/burst':{first:[2,600],follow:[1,600]}
}
function params(s,keys,where,scope){
 if(!s)return ''
 const allowed=nativeParams[scope]??{}
 return s.split(',').map(pair=>{
  const [k,v,...tail]=pair.split('=')
  const range=Object.hasOwn(allowed,k)?allowed[k]:null
  check((keys.includes(k)||range)&&/^-?\d{1,7}$/.test(v),where+'含未登记的参数或过长数值')
  if(range)check(tail.length===0&&Number(v)>=range[0]&&Number(v)<=range[1],where+'参数 '+k+' 超出允许范围')
  return k+'='+Number(v)
 }).join(',')
}
const monsterKeys='id hp gate armor weak back start period window hurt'
function clean(api,src){
 check(src.interactive?.version===1&&src.interactive.enabled!==false&&!src.custom,'自定义脚本或普通动作表请使用仅回看')
 check(!src.blueprints?.length&&(!src.rules||src.rules.mode==='native')&&!src.elementRules,'含实验规则、装备或技能覆盖，不能捎带本机规则包')
 api.activateAvatars([])
 const out={...fields(src,'version duration delay cycles particles hurt hurtEvery hurtPoise hurtEnemy pullWeight enemy res targets radius distance freeze fixedSeed polestarPulseFrames polestarFrames',
  'ignore hitlag simulateDisplacement petrifyImmune',{hurtElement:Object.keys(api.elements)}),
  title:'交互排轴 · 可重演副本',iterations:1,custom:false,script:'',overrides:fields(src.overrides,Object.keys(api.elements).join(' '))}
 if(src.enemyBehavior!=null){
  check(!src.enemyBehavior.graph,'独立行动方案含自定义节点。请导出仅回看，或用发布包保留完整行动。')
  out.enemyBehavior=fields(src.enemyBehavior,'damage dashStart dashFrames burstFrames','',{mode:['legacy','fixed','auto']})
 }
 if(src.monster){
  const m=src.monster
  check(typeof m.manual==='string'&&m.manual.length<391&&/^[\s,，.\d]*$/.test(m.manual)&&!/\d{9}/.test(m.manual),'敌人交互帧含未知格式')
  out.monster={...fields(m,monsterKeys,'',{difficulty:['N5','N6','W9']}),manual:m.manual.trim().replace(/\s+/g,'')}
  if(m.targetHP)out.monster.targetHP=list(m.targetHP,m.id===9?6:5).map(num)
 }
 if(src.dummyAuras)out.dummyAuras=list(src.dummyAuras,5).map(u=>fields(u,'units','fixed',{element:['','hydro','pyro','cryo','electro','dendro']}))
 const scene=src.enemyBlueprint?sceneReference(api,src.enemyBlueprint):undefined
 out.team=list(src.team,4).map((c,i)=>{
  const who='第 '+(i+1)+' 位队员'
  let id=c.id,exampleId
  if(c.avatar){
   exampleId=[9,10,11].find(n=>same(c.avatar,example(n)))
   check(exampleId,who+'是本机自制角色，不能携带源图')
   id='exercise'+exampleId
  }else check(typeof id==='string'&&Object.hasOwn(api.chars,id),who+'未匹配到随包角色')
  check(typeof c.weapon==='string'&&Object.hasOwn(api.weapons,c.weapon)&&!c.weapon.startsWith('mod_')&&c.weapon!=='labblueprint',who+'的武器带有本地定义')
  check(!c.wp,who+'含武器自定义参数')
  const pieces=list(c.pieces,5).map((a,j)=>{
   check(a.set===''||typeof a.set==='string'&&Object.hasOwn(api.sets,a.set)&&a.set!=='labblueprintset',who+'的第 '+(j+1)+' 件带有本地套装定义')
   return {set:a.set,main:choose(a.main,api.mains[j]),value:num(a.value),
    subs:list(a.subs,4).map(([k,v])=>[!k?'':choose(k,api.subKeys),num(v)])}
  })
  return {id,...(exampleId?{exampleId}:{}),weapon:c.weapon,...fields(c,'level cap wl wcap refine cons hp energy'),
   talents:list(c.talents,3).map(num),pieces,params:params(c.params,api.chars[id]?.p?.['-']??[],who,id+'/-'),wp:''}
 })
 const ref=new Map()
 out.steps=list(src.steps,300).map((a,i)=>{
  const sid='a'+i;ref.set(a.sid??('row_'+i),sid)
  const key=choose(a.key,Object.keys(api.actions))
  const keys=api.chars[out.team[a.who]?.id]?.p?.[key]??[]
  return {sid,key,...fields(a,'who times zone at press release buffer','dashAfter lateDash'),params:params(a.params,[...keys,'hold','f','ticks','short','spin','beams','buffer','late_dash','travel','frames','retreat_cm','collision','c6','force_c6'],'第 '+(i+1)+' 步',out.team[a.who]?.id+'/'+key)}
 })
 const t=src.interactive,track=out.interactive={version:1,enabled:true,...fields(t,'initial cycleFrames')}
 if(t.sweep)track.sweep=fields(t.sweep,'beam fire overdrive width length waterInterval','originalOffset perWave waterFinish',{mode:['sample','swept','original']})
 if(t.sight)track.sight=fields(t.sight,'markRadius markAngle volleyRadius volleyAngle','volley',{mark:['','swept','sample'],stream:['','dynamic','fixed']})
 if(t.placement)track.placement=list(t.placement,out.monster?.id===9?6:5).map(u=>u&&fields(u,'x y radius'))
 for(const k of ['moves','aims'])track[k]=list(t[k]??[],100000).map((g,i)=>{
  const entry={id:k+i,...fields(g,'at offset duration speed x y angle turn limit target instance','',
   {kind:k==='moves'?['move','stop']:['auto','manual','relative','target'],mode:['walk','dash'],loss:['hold','pause','skip','nearest']})}
  if(g.bind){check(ref.has(g.bind),'找不到操作绑定的动作');entry.bind=ref.get(g.bind)}
  return entry
 })
 return {plan:out,...(scene?{scene}:{})}
}
const digest=data=>createHash('sha256').update(JSON.stringify(data)).digest('hex')
const normalized=x=>JSON.parse(JSON.stringify(x))
function restore(api,input){
 const p=structuredClone(input.plan)
 for(const c of list(p.team,4))if(c.exampleId!=null){
  const a=example(c.exampleId)
  c.avatar=a;c.id=a.id;delete c.exampleId
 }
 let template
 if(input.scene){
  const {data,run}=restoreScene(api,input.scene);template=data
  if(input.scene.id==='practice_waves_v1'){
   check(p.targets===data.program.scene.units.length)
   data.environment={...fields(p,'enemy targets res freeze distance radius'),
    overrides:fields(p.overrides,Object.keys(api.elements).join(' '))}
  }
  p.enemyBlueprint={program:data.program,rehearsal:run}
 }
 const canonical=normalized(clean(api,p))
 check(same(canonical,input),'可重演数据包含未知字段或版本不符')
 api.validate(p);require('./interactive.cjs').compile(p)
 return {plan:p,template}
}
// Digest all combat rows including energy, actions, auras and enemy stages.
// Source ids and labels do not participate in the anonymous film's identity.
function proof(result,film,canonicalId){
 // Only an exact catalog match may pass a canonical id. An editable copy
 // has a random local graph id in the target metadata on every frame.
 const frames=canonicalId?result.frames.map(f=>{
  if(!f[8]?.some(t=>t[18]?.scene&&t[18].scene!==canonicalId))return f
  const row=f.slice()
  row[8]=f[8].map(t=>{
   if(!t[18]?.scene)return t
   const unit=t.slice()
   unit[18]={...t[18],scene:canonicalId}
   return unit
  })
  return row
 }):result.frames
 return digest([film,frames,result.hits.map(h=>h.slice(0,8))])
}
function handle(api,execute,q){
 const simulate=p=>execute({cmd:'run',plan:{...p,iterations:1},spatial:true})
 if(q.op==='verify'){
  const result=simulate(q.plan)
  const clip=movie(result)
  const ok=proof(result,clip)===q.proof
  // Legacy proofs were made before decision diagnostics were available.
  if(!ok&&clip.enemyDecisions)delete clip.enemyDecisions
  check(ok||proof(result,clip)===q.proof,'还原后的蓝图复算不一致，仍可回看')
  return true
 }
 if(q.op==='export'){
  const source=q.plan
  let input
  if(q.editable===true)input=normalized(clean(api,source))
  const result=simulate(source)
  const clip=movie(result)
  const frame=Math.min(int(q.frame??0,0,36000),clip.spatial.end)
  const output={format,frame,clip}
  if(input){
   const resolved=restore(api,input).plan
   const wanted=proof(result,clip,resolved.enemyBlueprint?.program.id)
   const other=simulate(resolved)
   check(wanted===proof(other,movie(other)),'脱敏副本复算与原来的逐帧结果不一致，已停止导出')
   Object.assign(output,{input,proof:wanted})
  }
  check(Buffer.byteLength(JSON.stringify(output))<=96*1024*1024,'回放超过 96 MiB，请缩短排轴')
  return normalized(output)
 }
 const a=q.archive
 check(a?.format===format,'请选择交互排轴导出的回放文件')
 const clip=movie(a.clip),frame=int(a.frame,0,clip.spatial.end)
 check(same(normalized(clip),a.clip),'回放含未知字段、错误编号或无效帧')
 if(q.op==='watch')return {clip:a.clip,frame,editable:!!a.input}
 // Only an explicit resume can ever reach this branch.
 check(q.op==='resume'&&a.input&&/^[a-f0-9]{64}$/.test(a.proof),'此文件没有可重演的输入')
 const revived=restore(api,a.input)
 const result=simulate(revived.plan),again=movie(result)
 if(!clip.enemyDecisions)delete again.enemyDecisions
 check(a.proof===proof(result,again)&&same(normalized(again),a.clip),'当前版本逐帧重演与文件不符，只能回看原记录')
 return {...revived,frame}
}
module.exports={handle,movie}
