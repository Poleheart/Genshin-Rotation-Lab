'use strict'
// Time series are built only for a desktop result that requested them. All
// times below are integer frames of the sample already on the timeline.
const {actionMetrics,derived,hitTags,motionLabel,stellarLabels,stellarRow}=require('./measure.cjs')
const elementTools=require('./element-rules.cjs')
const {labels:sceneLabels}=require('./scenes.cjs')
const ruleMetrics=require('./rule-observations.cjs')
const numeric=Number.isFinite
const key=(prefix,path)=>prefix+':'+JSON.stringify(path)
function leaves(o,path,visit){
  if(numeric(o))visit(path,o)
  else if(o&&typeof o==='object'){
    const array=Array.isArray(o)
    for(const k of Object.keys(o))leaves(o[k],path.concat(array?Number(k):k),visit)
  }
}
function step(t,f,v){
  if(!numeric(v))return
  const a=t.data
  // Late appearance and expiration of a buff, an aura or a shield follow
  // optimizer semantics: an absent value within the run contributes zero.
  let last=a.length?a[a.length-1]:0
  if(last!==0&&t.last+1<f){a.push(t.last+1,0);last=0}
  if(v!==last)a.push(f,v)
  t.last=f
}
function impulse(t,f,v,sum=true){
  const a=t.data
  if(a.length&&a.at(-2)===f)a[a.length-1]=sum?a.at(-1)+v:v
  else a.push(f,v)
}
function compress(t,end){
  const d=t.data
  if(d.length&&t.last<end&&d.at(-1)!==0)d.push(t.last+1,0)
  delete t.last
  if(d.length<16)return
  // Only combine exact integer runs, e.g. cooldown from 600 to 0.
  // A sampled HP or damage value is never rounded for compression.
  const out=[]
  for(let j=0;j<d.length;j+=2){
    const f=d[j],v=d[j+1]
    let delta=0
    if(j+5<d.length&&d[j+2]===f+1&&d[j+4]===f+2&&Number.isSafeInteger(v)&&Number.isSafeInteger(d[j+1+2])){
      const dx=d[j+3]-v
      if(Math.abs(dx)<=10000&&d[j+5]===v+2*dx){
        let k=j+4
        while(k+2<d.length&&d[k+2]===d[k]+1&&d[k+3]===v+(d[k+2]-f)*dx)k+=2
        // Keep the last point as an explicit constant until the next change.
        if(k>=j+6){delta=dx;j=k-2}
      }
    }
    out.push(f,v,delta)
  }
  if(out.length<d.length){t.kind='ramp';t.data=out}
}
class Catalog{
  constructor(end){this.end=end;this.rows=new Map()}
  get(id,area,group,name,unit='',who=-1,kind='step',hint=''){
    let t=this.rows.get(id)
    if(t)return t
    t={id,area,group,name,unit,who,kind,data:[]}
    if(hint)t.hint=hint
    this.rows.set(id,t)
    return t
  }
  frame(path,...meta){return this.get(key('f',path),...meta)}
  extra(path,...meta){return this.get(key('x',path),...meta)}
  finish(){
    for(const t of this.rows.values()){
      if(t.kind==='step')compress(t,this.end)
      if(t.kind==='bucket'&&t.data.length===0)throw Error('空区间数据 '+t.id)
    }
    return [...this.rows.values()]
  }
}
const base=[
  ['生命值','生命值'],['生命值上限','生命值'],['元素能量','能量'],['元素能量上限','能量'],
  ['元素战技冷却','帧'],['元素爆发冷却','帧'],['元素战技可用次数','次'],['生命之契','生命值'],
  ['攻击力','攻击力'],['防御力','防御力'],['元素精通','元素精通'],['元素充能效率','%'],['暴击率','%'],['暴击伤害','%']
]
const hudValues={charges:'当前战技可用次数',maxCharges:'战技次数上限',nextCharge:'下次恢复战技剩余帧',burstCD:'爆发实际冷却帧',
  burstCost:'爆发资源门槛',value:'爆发资源当前值',limit:'爆发资源上限'}
const duckValues={live:'冲鸭机关在场数量',feedback:'累计撞击返伤',direct:'直接承伤',charged:'已积累干扰',needed:'干扰上限',wave:'歼灭轮次',
  childDamage:'累计机关承伤',collisionIn:'撞击倒计时帧',pending:'正在冲撞的机关数',since:'召出帧',recorded:'本轮机关承伤'}
const anchorValues={shield:'蓝盾剩余吸收量',shieldMax:'蓝盾初始吸收量',cap:'豪胆上限',stun:'麻痹积累',stunMax:'麻痹阈值',
  drinkIn:'下次饮用剩余帧',drinking:'本次饮用剩余帧',stunned:'麻痹剩余帧'}
const enemyCols=['编号','附着','剩余生命值','阶段计量','阶段','阶段剩余帧','免疫','阶段编号','累计计量','类型','名称','在场','生命值上限','横坐标','纵坐标','所属目标','护盾累计吸收量','累计扣血']
const extras={generation:'生成代次',slot:'位置编号',x:'横坐标',y:'纵坐标',weight:'牵引重量',hp:'生命值',
  counters:'计数器',live:'在场增援数',taken:'受到伤害修正',transitions:'阶段切换次数',
  duration:'持续帧数',born:'创建帧',durationFrames:'持续帧数',key:'编号',owner:'所属目标',radius:'半径',created:'创建帧'}
function unitOf(s){
  if(/[%％]|充能效率|暴击率|^暴击伤害$|生命值比例/.test(s))return '%'
  if(/帧|冷却/.test(s))return '帧'
  if(/次数/.test(s))return '次'
  if(/层数/.test(s))return '层'
  if(/生命值|扣血|生命之契/.test(s))return '生命值'
  if(/吸收量/.test(s))return '护盾'
  if(/横坐标|纵坐标|半径|触达高度/.test(s))return '米'
  if(/编号|代次/.test(s))return '编号'
  return ''
}
const ratio=(v,cap)=>cap?100*v/cap:0
function frames(c,r,api,strikes){
  const one=(i,name,u)=>c.frame([i],'team','战斗状态',name,u)
  const active=one(0,'前台角色编号','编号'),stamina=one(1,'体力','体力'),swap=one(2,'切换角色冷却','帧')
  const since=one(4,'当前动作起始帧','帧'),total=c.frame([5],'team','伤害','累计伤害','伤害')
  const shield=c.frame([10,'shield'],'team','护盾','剩余吸收量合计','护盾')
  const elapsed=c.frame([10,'elapsed'],'team','战斗状态','当前动作经过帧','帧')
  const team=(id,name,u)=>c.extra([id],'team','伤害',name,u)
  const dps=team('mean','截至当前秒伤','DPS'),recent=team('recent','近 1 秒伤害','伤害')
  const frameNo=c.extra(['frame'],'team','时间','模拟帧','帧'),seconds=c.extra(['seconds'],'team','时间','时间','秒')
  const role=(i,id,name,unit,group='生命与能量')=>c.extra(['role',i,id],'role',group,name,unit,i)
  const totals=Array.from({length:r.team.length+1},()=>({damage:new Float64Array(c.end+1),count:new Uint32Array(c.end+1),crit:new Uint32Array(c.end+1)}))
  for(const {row:h} of strikes){
    const f=h[0]
    if(f<0||f>c.end)continue
    const add=t=>{t.damage[f]+=h[6];t.count[f]++;if(h[4])t.crit[f]++}
    add(totals[0])
    if(h[1]>=0&&h[1]<r.team.length)add(totals[h[1]+1])
  }
  const flow=totals.map((t,j)=>{
    const curve=(id,name,u)=>j?role(j-1,id,name,u,'伤害与命中'):team(id,name,u)
    return {...t,hit:curve('damage','当帧伤害','伤害'),times:curve('count','当帧命中','次'),
      crits:curve('crit','当帧暴击','次'),counts:curve('counts','累计命中','次'),
      running:j?curve('sum','累计伤害','伤害'):null,avg:j?curve('mean','截至当前秒伤','DPS'):null,
      window:j?curve('recent','近 1 秒伤害','伤害'):null,n:0,v:0,w:0}
  })
  const people=r.team.map((_,i)=>({
    values:base.map(([name,u],k)=>c.frame([6,i,k],'role',k>=8?'战斗属性':k>=4&&k<=6?'技能冷却':'生命与能量',name,u,i)),
    front:role(i,'front','在场','开关','在场与动作'),time:role(i,'time','累计站场时间','秒','在场与动作'),
    hp:role(i,'hp','生命值比例','%'),energy:role(i,'energy','能量比例','%'),n:0,
    mods:new Map(),activeMods:[],resources:new Map(),actions:new Map()
  }))
  for(let f=0;f<=c.end;f++){
    const x=r.frames[f]
    if(!x)continue
    step(frameNo,f,f);step(seconds,f,f/60);step(active,f,x.active);step(stamina,f,x.stamina);step(swap,f,x.swap)
    step(since,f,x.since);step(total,f,x.total);step(dps,f,f?x.total*60/f:0)
    step(recent,f,x.total-(f>=60?r.frames[f-60]?.total??0:0))
    for(const a of flow){
      a.n+=a.count[f];a.v+=a.damage[f];a.w+=a.damage[f]-(f>=60?a.damage[f-60]:0)
      step(a.hit,f,a.damage[f]);step(a.times,f,a.count[f]);step(a.crits,f,a.crit[f]);step(a.counts,f,a.n)
      if(a.running){
        step(a.running,f,a.v);step(a.avg,f,f?a.v*60/f:0)
        step(a.window,f,Math.abs(a.w)<1e-8?0:a.w)
      }
    }
    const extra=derived(f,x.since,x.targets,x.shields)
    step(shield,f,extra.shield);step(elapsed,f,extra.elapsed)
    for(let i=0;i<x.party.length;i++){
      const a=x.party[i],p=people[i],front=x.active===i
      if(!p)continue
      for(let k=0;k<p.values.length;k++)step(p.values[k],f,a[k])
      step(p.hp,f,ratio(a[0],a[1]));step(p.energy,f,ratio(a[2],a[3]))
      step(p.front,f,+front);step(p.time,f,p.n/60);if(front)p.n++
      if(front&&x.state){
        let track=p.actions.get(x.state)
        if(!track){
          const label=api.cnAction(r.team[i].id,x.state)
          track=c.extra(['act',i,x.state],'role','在场与动作',label&&label!=='—'?label:x.state,'开关',i,'step',x.state)
          p.actions.set(x.state,track)
        }
        step(track,f,1)
      }
      // makeReport keeps the same immutable dictionary between modifier
      // changes. Bind tracks once per change, still sample every duration.
      if(p.modSet!==a[14]){
        p.modSet=a[14]
        p.activeMods.length=0
        for(const [k,end] of Object.entries(a[14]||{})){
          let m=p.mods.get(k)
          if(!m){
            const label=a[16]?.[k]||api.cnEffect(r.team[i].id,k)||k
            m=[c.frame([6,i,14,k],'role','效果到期帧',label,'帧',i,'step',k+' · 常驻为 −1'),
               c.extra(['buff',i,k],'role','效果生效状态',label,'开关',i,'step',k),
               c.extra(['remain',i,k],'role','效果剩余帧',label,'帧',i,'step',k+' · 常驻为 −1')]
            p.mods.set(k,m)
          }
          p.activeMods.push({m,end})
        }
      }
      for(const {m,end} of p.activeMods){
        step(m[0],f,end);step(m[1],f,1);step(m[2],f,end<0?-1:Math.max(0,end-f))
      }
      if(a[17]){
        const buttons=a[17],field=(k,label,u)=>c.extra(['hud',i,k],'role','交互技能状态',label,u,i)
        for(const [k,title] of Object.entries(hudValues)){
          const u=k==='maxCharges'?'次':unitOf(title)
          step(field(k,title,u),f,buttons[k])
        }
        step(field('ignoreEnergy','爆发免资源限制','开关'),f,+buttons.ignoreEnergy)
        const n=buttons.normal
        if(n){
          const write=(key,name,u,v)=>step(c.extra(['normal',i,key],'role','交互普攻',name,u,i),f,v)
          write('count','普攻累计出手次数','次',n.count)
          write('next','下次普攻段位','段',n.next)
          write('max','普攻总段数','段',n.max)
          write('recovery','接普攻剩余动作帧','帧',n.recovery)
          write('index','最近普攻段位','段',n.last?.index||0)
          write('hits','最近普攻已命中次数','次',n.last?.hits||0)
          write('targets','最近普攻已命中目标数','个',n.last?.targets||0)
        }
      }
      if(a[15])for(const [k,v]of Object.entries(a[15])){
        if(!numeric(v))continue
        if(!p.resources.has(k))p.resources.set(k,c.frame([6,i,15,k],'role','角色资源与状态',k,unitOf(k),i))
        step(p.resources.get(k),f,v)
      }
    }
    for(const [j,row]of x.targets.entries()){
      const scene=r.plan.enemyBlueprint?.program?.scene
      const duck=row[18]?.duck===true,anchor=row[18]?.drinkIn!=null&&row[18]?.cap!=null
      const target=duck?row[10]:anchor?'浪涛锚定者 '+(j+1):scene?sceneLabels(scene,j,[]).group:(r.plan.enemyBlueprint?(j<r.plan.targets?'首领 ':'增援 '):'敌人 ')+(j+1)
      const label=k=>duck&&k===3?(j?'剩余干扰量':'在场机关数'):duck&&k===8?'本轮记录伤害':
        anchor&&k===3?'当前豪胆':anchor&&k===8?'待结算反噬':r.plan.enemyBlueprint&&k===3?'护盾剩余吸收量':r.plan.enemyBlueprint&&k===5?'无敌剩余帧':enemyCols[k]
      leaves(row,[],(path,v)=>{
        if(path[0]===19&&actionMetrics[path[1]]){
          const [title,unit]=actionMetrics[path[1]]
          step(c.frame([7,j,...path],'enemy',target+' · 行动',title,unit,-1,'step','敌人 '+(j+1)+' · 生命损失与护盾吸收以我方为准，包含留场区域'),f,v)
          return
        }
        const name=scene?sceneLabels(scene,j,path).label:path.length===1?label(path[0])||'状态 '+path[0]:path.slice(1).map(n=>extras[n]||n).join(' · ')
        const [family,seat]=path.slice(1)
        const actor=family==='controls'||family==='permits'
        const special=path[0]===18&&(duck?duckValues[family]:anchor?anchorValues[family]:null)
        const caption=special|| (actor?'队员 '+(seat+1)+' · '+(family==='controls'?'控制剩余帧':'临时爆发剩余帧'):name)
        step(c.frame([7,j,...path],'enemy',target,caption,family==='taken'?'比例':unitOf(caption)),f,v)
      })
      if(anchor)step(c.extra(['anchor',j,'interference'],'enemy',target,'已受星烁干扰','开关'),f,+!!row[18].interference)
      if(scene&&row[18]){
        const meta=row[18]
        for(const k of ['broken','defeated','armor'])step(c.extra(['scene',j,k],'enemy',target,sceneLabels(scene,j,[18,k]).label,'开关'),f,+!!meta[k])
        for(const [id,t]of Object.entries(meta.links??{}))step(c.extra(['scene',j,'open',id],'enemy',target,sceneLabels(scene,j,[18,'links',id,'open']).label,'开关'),f,+!!t.open)
      }
      if(typeof row[11]==='boolean')step(c.extra(['alive',j],'enemy',target,'在场','开关'),f,+row[11])
      if(row[12]>0)step(c.extra(['hp',j],'enemy',target,'生命值比例','%'),f,ratio(row[2],row[12]))
      if(row[4])step(c.extra(['phase',j,row[4]],'enemy',target,'阶段 · '+row[4],'开关'),f,1)
      if(row[6])step(c.extra(['immune',j,row[6]],'enemy',target,'免疫 · '+api.cnEle(row[6],true),'开关'),f,1)
      for(const [k,u]of Object.entries(extra.auras[row[0]]||{})){
        const t=c.frame([10,'auras',String(row[0]),k],'enemy',target+' · 附着',api.cnEle(k,true)+'附着量','U',-1,'step','目标编号 '+row[0]+' · '+k)
        step(t,f,u)
      }
    }
    x.shields.forEach((row,j)=>{
      const label='护盾 '+(j+1)
      const names=['名称','剩余吸收量','到期帧','目标编号']
      for(let k=1;k<row.length;k++)if(numeric(row[k]))step(c.frame([8,j,k],'team',label,names[k]||'状态 '+k,k===1?'护盾':unitOf(names[k])),f,row[k])
      step(c.extra(['shield',j,row[0]],'team',label,api.cnShield(row[0])+' · 吸收量','护盾'),f,row[1])
    })
    x.stellar.forEach((row,j)=>{
      const field=row[0]==='field',label='星烁反应 '+(j+1)
      const names=stellarLabels
      row=stellarRow(row)
      for(let k=1;k<row.length;k++)if(numeric(row[k]))step(c.frame([9,j,k],'team',label,names[k]||'状态 '+k,k===8||k===10?'倍率':unitOf(names[k])),f,row[k])
      step(c.extra(['stellar',j,row[0]],'team',label,field?'极星辉域':'风旋','开关'),f,1)
      step(c.extra(['inside',j,row[0]],'team',label,field?'角色位于辉域内':'游荡风旋','开关'),f,+!!row[field?6:4])
    })
    x.motion.forEach((row,j)=>row.forEach((v,k)=>{
      if(numeric(v)){
        const [group,name]=motionLabel(j,k).split(' · ')
        step(c.frame([10,j,k],'enemy',group,name,unitOf(name)),f,v)
      }
    }))
  }
}

const statTitles={
  iterations:'模拟次数',duration:'战斗时长',total_damage:'累计伤害',dps:'全队秒伤',rps:'每秒反应次数',
  eps:'每秒恢复能量',shp:'平均有效护盾量',hps:'每秒治疗量',failed_actions:'动作等待',element_dps:'元素秒伤',
  target_dps:'目标秒伤',character_dps:'角色秒伤',dps_by_element:'角色元素秒伤',dps_by_target:'角色分目标秒伤',
  source_dps:'伤害来源秒伤',source_damage_instances:'各来源伤害次数',damage_buckets:'区间伤害',
  cumu_damage_contrib:'累计伤害占比',cumu_damage:'分目标累计伤害',shields:'护盾',
  field_time:'站场时间',total_source_energy:'元素能量来源',source_reactions:'反应次数',character_actions:'动作次数',
  target_aura_uptime:'附着覆盖率',end_stats:'结束状态',dev_debug:'各样本秒伤'
}
const statUnits={
  duration:'秒',iterations:'次',total_damage:'伤害',rps:'次/秒',eps:'能量/秒',hps:'治疗量/秒',shp:'护盾',
  failed_actions:'秒',source_damage_instances:'次',damage_buckets:'伤害',cumu_damage:'伤害',cumu_damage_contrib:'比例',
  shields:'护盾',field_time:'秒',total_source_energy:'能量',source_reactions:'次',character_actions:'次',
  target_aura_uptime:'%',end_stats:'能量',dev_debug:'DPS'
}
const labels={bucket_size:'区间长度',mean:'平均值',min:'最小值',max:'最大值',sd:'标准差',q1:'下四分位数',
  q2:'中位数',q3:'上四分位数',ending_energy:'结束时元素能量',effective:'有效护盾',hp:'吸收量',
  normalized:'等效',uptime:'覆盖率',insufficient_energy:'元素能量不足',insufficient_stamina:'体力不足',
  skill_cd:'元素战技冷却',burst_cd:'元素爆发冷却',swap_cd:'切换角色冷却',dash_cd:'冲刺冷却',insufficient_dew:'草露不足',action_interval:'动作间隔'}
const actorMetrics=new Set(['character_dps','dps_by_element','dps_by_target','field_time','source_damage_instances',
  'source_dps','total_source_energy','source_reactions','character_actions','failed_actions','end_stats'])
function describeStat(path,r,api){
  const [k,b,m,s]=path
  const title=statTitles[k]||k
  const group=title
  const cn=x=>Object.hasOwn(labels,x)?labels[x]:String(x)
  const unit=statUnits[k]??(k.includes('dps')?'DPS':'')
  const leaf=cn(path.at(-1))
  const label=x=>x?x+' · '+leaf:leaf
  if(path.length===1)return ['全程统计',title,unit]
  if(b==='bucket_size')return ['时间区间',title+' · 区间长度','帧']
  if(b==='histogram')return ['样本分布',title+' · 第 '+(m+1)+' 组','次']
  if(k==='dev_debug'&&b==='seeded_dps')return [group,'样本 '+(m+1)+' · 秒伤','DPS']
  if(k==='damage_buckets')return [group,label(title),unit]
  if(k==='cumu_damage_contrib')return [group,leaf,unit,m,'占比按 0 至 1 记录']
  if(k==='cumu_damage'){
    const mode=s==='overall'?'全队秒伤':'目标秒伤'
    return [group,'敌人 '+m+' · '+mode+'排序 · '+cn(path[4]),unit,-1,'按最终'+mode+'选出的样本累计伤害']
  }
  if(actorMetrics.has(k)){
    const id=r.team[b]?.id
    let name=''
    if(m==='elements')name=api.cnEle(s,true)
    else if(m==='targets')name='敌人 '+s
    else if(m==='sources'){
      if(k==='source_dps'||k==='source_damage_instances')name=api.cnAggregate(r,b,s)
      else if(k==='source_reactions')name=api.cnReaction(s)||s
      else if(k==='character_actions')name=api.cnAction(id,s)||s
      else name=api.cnEffect(id,s)||s
    }else if(path.length>3)name=cn(m)
    return [group,label(name||title),unit,b]
  }
  if(k==='target_dps')return [group,label('敌人 '+b),unit]
  if(k==='element_dps')return [group,label(api.cnEle(b,true)),unit]
  if(k==='target_aura_uptime')return [group,label('敌人 '+(b+1)+' · '+api.cnEle(s,true)),unit]
  if(k==='shields')return [group,label(path.slice(1,-1).map((x,i)=>Object.hasOwn(api.elements,x)?api.cnEle(x,true):
    i===0&&x!=='effective'?api.cnShield(x):cn(x)).join(' · ')),path.includes('uptime')?'比例':unit]
  return [path.length===2?'全程统计':group,[title,...path.slice(1).map(cn)].join(' · '),unit]
}
function statistics(c,r,api){
  // Normally proto3 omits just this default. lab-eval requests explicit
  // defaults, so a recorded zero-DPS run must keep its sample number.
  const stats={...r.st},samples=stats.dev_debug?.seeded_dps
  if(samples)stats.dev_debug={...stats.dev_debug,seeded_dps:samples.map(x=>({dps:0,...x}))}
  leaves(stats,[],(p,v)=>{
    const k=p[0]
    const bucket=k==='damage_buckets'?2:k==='cumu_damage_contrib'?4:k==='cumu_damage'?5:-1
    const slice=bucket>0&&typeof p[bucket]==='number'
    const i=slice?p[bucket]:0
    if(slice)p[bucket]='*'
    const id=key('s',p)
    let t=c.rows.get(id)
    if(!t){
      const [group,name,unit,who=-1,hint]=describeStat(p,r,api)
      t=c.get(id,'stats',group,name,unit,who,slice?'bucket':'flat',hint)
      if(slice)t.span=stats[k].bucket_size
    }
    t.data[i]=v
  })
}

const journal={
  'attack-tag':'伤害类型编号',attack_tag:'伤害类型编号',amt:'数值',count:'次数',char:'队员编号',factor:'系数',target:'目标编号',
  cur_count:'当前次数',orig_count:'原次数',stacks:'层数',next_tick:'下次触发帧',new_stacks:'当前层数',old_stacks:'原层数',
  talent:'技能倍率',total_scaling:'倍率计算基础值',amount:'数值','received amount':'实际受治疗量',base_atk:'基础攻击力',base_def:'基础防御力',
  base_hp:'基础生命值',flat_atk:'固定攻击力',flat_def:'固定防御力',flat_hp:'固定生命值',ele_per:'元素伤害加成',elevation_bonus:'擢升',
  pre_amp_dmg:'增幅前伤害',react_base_dmg_bonus:'反应基础伤害加成',current_hp_ratio:'当前生命比例',previous_hp_ratio:'原生命比例',
  previous_hp_debt:'原生命之契',damage_grp_mult:'伤害组倍率',avg_crit_dmg_react:'反应后期望伤害',dmg_if_crit_react:'反应后暴击伤害',
  dmg_if_crit:'暴击伤害值',atk_per:'攻击力加成',def_per:'防御力加成',hp_per:'生命值加成',em_bonus:'元素精通加成',
  ignore_def:'无视防御力',def_adj:'防御调整值',react_bonus:'反应加成',react_mult:'反应倍率',phase_slot:'目标槽位',
  display_damage:'画面数值',duck_damage:'机关承伤',duck_slot:'冲鸭机关槽位',duck_wave:'歼灭轮次',contact_x:'命中横坐标',contact_y:'命中纵坐标',
  barrier_hp:'蓝盾剩余吸收量',pending_backlash:'待结算反噬',courage_max:'豪胆上限',
  hp_before:'扣血前生命值',hp_lost:'实际扣血',phase_generation:'生成代次',phase_owner:'所属目标',shield_absorbed:'护盾吸收量',
  field_id:'领域编号',field_frames:'领域剩余帧',core_id:'草原核编号',object_value:'效果值',object_before:'效果原值',object_instance:'实例编号',
  object_member:'成员编号',stam_post:'剩余体力',swap_cd_post:'切换角色冷却',srcX:'来源横坐标',srcY:'来源纵坐标',
  trgX:'目标横坐标',trgY:'目标纵坐标',delay:'延迟帧',src:'来源编号',durability:'元素量',dur:'元素量',chance:'概率',
  contact:'命中编号',cast:'施放编号',units:'附着量',parent:'父命中编号',after:'结算后',before:'结算前',dealt:'实际伤害',value:'数值'
}
const fraction=/^(?:er|ER|cr|cd|talent|res|hp_per|atk_per|def_per|bonus_dmg|ele_per|current_hp_ratio|previous_hp_ratio|chance)$/

const journalExtra={
  'src target key':'来源目标编号','enemy key':'敌人编号',cursor:'动作时间轴游标帧',input:'输入帧',local:'动作内帧',from:'来源位置',id:'编号',to:'目标位置',
  'char_base.ascension':'角色突破阶段','char_base.cons':'命之座层数','char_base.level':'角色等级','char_base.max_level':'角色等级上限',
  'char_base.rarity':'角色星级','weap_base.level':'武器等级','weap_base.max_level':'武器等级上限','weap_base.refine':'武器精炼等阶',
  starting_hp:'初始生命值',starting_hp_ratio:'初始生命值比例','current status':'当前状态','expected end':'预计结束帧',
  'next expected tick':'预计下次触发帧','new expiry':'新到期帧',final:'变更后数值',previous:'变更前数值',icd:'触发间隔帧',state:'状态编号',
  threshold:'触发阈值',increase:'增加量','next expected':'预计下次触发帧',cooldown:'冷却帧',seed_id:'草种子编号',radius_assumption:'判定半径',
  'em snapshot':'快照元素精通',until:'结束帧',talisman_expiry:'度厄真符到期帧',party_elements:'队伍元素种类数',object_frames:'对象剩余帧',
  actual_loss:'实际生命值损耗',loss_id:'生命值损耗编号',protected_loss:'免除的生命值损耗',requested_loss:'请求生命值损耗',
  icd_group:'元素附着冷却组编号',icd_tag:'附着标签编号',mult:'倍率',frozen_frames:'命中停顿帧数',frozen_for:'命中停顿剩余帧',
  expiry_frame:'到期帧',extension:'延长帧数',grp:'附着组编号',reset:'重置帧',tag:'附着标签编号',val:'附着序列值',ele:'元素类型编号',
  pre_crit_dmg_react:'反应后暴击前伤害',polestar_applied:'极星辉域生效层数',stellar_mult:'星烁反应倍率',total_atk_def:'攻击或防御结算值',
  electro:'雷元素附着量',hydro:'水元素附着量',earliest_pickup:'最早拾取帧',dendro_core_char:'草原核生成者编号',dendro_core_src:'草原核来源编号',
  max:'上限',base_damage_bonus:'基础伤害加成',elevation:'擢升',vortex_id:'风旋编号',ext:'延长帧数',
  'expiry (without hitlag)':'到期帧（不含命中停顿）','icd (without hitlag)':'触发间隔帧（不含命中停顿）','current stacks':'当前层数',
  party_count:'队伍人数',"rec'd":'获得元素能量',type:'种类编号',burst_def_pct:'元素爆发防御力倍率',damage_added:'附加伤害',
  stacks_remaining_for_char:'该角色剩余层数',addition:'附加值',effect_ends_at:'效果结束帧',quill_left:'剩余生效次数',
  dash_cd_expiration:'冲刺冷却结束帧',actor:'行为来源编号',formula:'公式计算伤害',frame:'当前帧',hit:'命中序号',hpDelta:'生命值变化',
  snapshotFrame:'快照帧',sourceFrame:'释放帧',tagId:'攻击类型编号',originY:'起点纵坐标',attackId:'攻击编号',contactId:'命中编号',
  castId:'施放编号',damageSource:'伤害来源编号',originX:'起点横坐标',damage_pre_shield:'护盾吸收前伤害',index:'位置编号',
  phase_stage:'阶段编号',phase_until:'免疫剩余帧',phase_value:'阶段计量变化',phase_hit:'机制修正后伤害',phase_rate:'受到伤害修正',
  'alyosha-ssc':'叶洛亚·星超导','torrentsofspring-danica-damage':'春潮·侍者的律准（达妮卡）'
}
const nextAction={aim:'瞄准',attack:'普通攻击',burst:'元素爆发',charge:'重击',dash:'冲刺',high_plunge:'高空下落攻击',
  invalid:'默认动作',jump:'跳跃',low_plunge:'低空下落攻击',skill:'元素战技',special_skill:'特殊元素战技',swap:'切换角色',wait:'等待',walk:'行走'}
function recordName(type,k,api){
  if(type==='hitlag'&&Object.hasOwn(nextAction,k))return '可衔接'+nextAction[k]+'的帧数'
  if(type==='hurt'&&k==='amount')return '受到伤害'
  if(type==='self'&&k==='damage')return '受到伤害'
  if(type==='status'&&k==='amt')return '调整量'
  if(type==='pre_damage_mods'&&k==='amt')return '修正值'
  if(type==='hitlag'&&k==='expiry')return '原剩余帧'
  if(k==='target')return '目标编号'
  for(const labels of [api.cnFields,journal,journalExtra,extras])if(Object.hasOwn(labels,k))return labels[k]
  if(type==='pre_damage_mods')return api.stellarSourceName(k)
  return k
}
const fractions=new Set(['mult','phase_rate','burst_def_pct','base_damage_bonus','elevation','elevation_bonus','starting_hp_ratio',
  'react_bonus','em_bonus','def_adj','ignore_def','heal','healinc','shield','atk%','def%','hp%','dmg%','bonus'])
function recordUnit(type,k,name){
  if(k==='durability'||k==='dur'||k==='electro'||k==='hydro')return '元素量'
  if(k==='units')return 'U'
  if(k==='mult'||k==='talent'||k==='stellar_mult'||k==='amp_mult_total'||k==='damage_grp_mult')return '倍率'
  if(fraction.test(k)||fractions.has(k)||k.endsWith('%')||type==='pre_damage_mods'&&k.includes('-'))return '比例'
  if(type==='rules'&&['formula','after','before','dealt'].includes(k))return '伤害'
  if(type==='energy'&&['amt',"rec'd",'pre_drain','post_drain','pre_recovery','post_recovery','max_energy'].includes(k))return '能量'
  if(k==='stam_post')return '体力'
  if(k==='em'||k==='em snapshot')return '元素精通'
  if(k==='base_atk'||k==='flat_atk'||k==='atk')return '攻击力'
  if(k==='base_def'||k==='flat_def'||k==='def')return '防御力'
  if(/伤害$|伤害值$/.test(name))return '伤害'
  if(/治疗量$/.test(name))return '治疗量'
  return unitOf(name)
}
function records(c,r,api,ruleHits){
  // A journal field is a sampled impulse. Combining same-frame damage/healing
  // is additive. For a measurement such as attack power show its final value.
  function record(type,actor,frame,k,v){
    if(!numeric(v)||frame<0||frame>c.end)return
    const sum=k==='damage'||k==='display_damage'||k==='duck_damage'||k==='hp_lost'||k==='shield_absorbed'||type==='heal'&&['base amount','final amount','overheal','received amount'].includes(k)
    const group=type==='self'?'自身受到伤害':type==='rules'?'战斗规则':api.eventNames[type]||type
    const name=recordName(type,k,api),u=recordUnit(type,k,name)
    const t=c.get(key('e',[type,actor,k]),'log',group,name,u,actor,'pulse',k+' · '+(sum?'同帧合计':'同帧取末次'))
    impulse(t,frame,v,sum)
  }
  for(const e of r.events){
    const {logs:a={},frame,char_index:actor=-1}=e
    if(a.element_step){
      if(frame>=0&&frame<=c.end)elementTools.visit(a.element_step,(path,v,sum)=>{
        const id=key('f',[10,'elementRules',...path])
        let t=c.rows.get(id)
        if(!t){
          const row=elementTools.label(api,r.plan,...path)
          t=c.get(id,'log',row.group,row.name,row.unit,row.actor,'pulse','元素与反应 · '+path[3]+' · '+path[4]+' · '+(sum?'同帧合计':'同帧取末次'))
        }
        impulse(t,frame,v,sum)
      })
      continue
    }
    const type=e.event==='damage'&&a.target===0?'self':e.event
    for(const [k,v]of Object.entries(a)){
      if(numeric(v))record(type,actor,frame,k,v)
      else if(k==='char_base'||k==='weap_base'){
        for(const [field,x]of Object.entries(v||{}))record(type,actor,frame,k+'.'+field,x)
      }
    }
  }
  const frames=new Map()
  for(const row of ruleHits){
    const h=r.hits[row.index]
    if(h)for(const [k,v]of Object.entries(row))if(k!=='index')record('rules',h.char_index,h.frame,k,v)
    if(!(row.frame>=0&&row.frame<=c.end))continue
    if(!frames.has(row.frame))frames.set(row.frame,{})
    ruleMetrics.write(frames.get(row.frame),row)
  }
  for(const [f,entries] of [...frames].sort((a,b)=>a[0]-b[0])){
    leaves(entries.rules,[],(path,v)=>{
      const id=key('f',[10,'rules',...path])
      let t=c.rows.get(id)
      if(!t){
        const group=path[3]==='ports'?'战斗规则 · 端口贡献':path[3]==='nodes'?'战斗规则 · 节点计算':'战斗规则 · 逐帧结算'
        const end=path.at(-1)
        const unit=['remaining','before','hits','applied','crit','used','offers'].includes(end)?'次':
          ['formula','after','dealt','hpDelta','preview'].includes(end)?'伤害':''
        t=c.get(id,'log',group,ruleMetrics.label(api,r.plan,...path),unit,+path[0],'pulse',
          path[3]==='nodes'||end==='remaining'?'同帧取末次':end==='before'?'同帧取首次':'同帧合计')
      }
      impulse(t,f,v)
    })
  }
}
function collect(r,api,ruleHits=[]){
  const c=new Catalog(r.frames.length-1)
  const strikes=[]
  for(const h of r.hits){
    const hit=h.logs.lab_strike
    if(!hit)continue // e.g. bloom self-damage, or a contact after the last settlement
    const row=hit.row.concat(hitTags(api,r.plan,hit.row))
    strikes.push({contact:hit.contact,slot:hit.slot,row})
  }
  frames(c,r,api,strikes)
  statistics(c,r,api)
  records(c,r,api,ruleHits)
  return {version:1,targets:api.enemySlots(r.plan),items:c.finish(),strikes}
}
module.exports={collect}
