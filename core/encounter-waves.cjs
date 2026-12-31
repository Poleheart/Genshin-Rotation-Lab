'use strict'
// Expand explicit training waves into one ordinary scene. The simulator
// owns the clock, party state, active objects and every target instance.
const lit=value=>({op:'literal',value})
const stage=(name,value)=>({op:'stage',name,value:lit(value)})
const slots=id=>'wave_'+id
function make(hp,gap,spots,drops=0){
 const events=[],units=[]
 function on(type,ref,actions,tag){
  const node='event_'+(events.length+1)
  events.push({node,on:type,...(ref?{ref}:{}),...(tag?{tag}:{}),actions:actions.map((a,i)=>({...a,node:node+'_'+i}))})
 }
 on('begin',null,[{op:'wave'},stage('第 1 波',1)])
 hp.forEach((v,i)=>{
  const id=slots(i+1)
  units.push({node:'body_'+id,id,name:'第 '+(i+1)+' 波木桩',role:'木桩',hp:v,...spots[i],reserve:i>0,
   ...(drops?{defeatParticles:drops}:{})})
  if(i===hp.length-1)on('down',id,[stage('完成全部波次',hp.length+1)])
  else{
   const key='next_'+(i+2)
   on('down',id,[stage('等待第 '+(i+2)+' 波',hp.length+i+2),{op:'timer',key,value:lit(gap)}])
   on('due',null,[{op:'wave'},stage('第 '+(i+2)+' 波',i+2),{op:'appear',ref:slots(i+2),value:lit(100)}],key)
  }
 })
 return {id:'practice_waves_v1',version:1,name:hp.length+' 波木桩',hp:hp[0],scene:{units,links:[]},events,behaviors:[]}
}
function coordinates(plan,goal,count){
 const pattern=/[（(]\s*(-?\d+(?:\.\d+)?)\s*[,，]\s*(-?\d+(?:\.\d+)?)\s*[)）]/g
 const points=goal.includes('出生点')?Array.from(goal.split('出生点')[1].matchAll(pattern),m=>({x:+m[1],y:+m[2]})):null
 if(points&&points.length!==count)throw Error('请为每一波提供一个出生点，如 出生点 (0,2)、(3,4)')
 return Array.from({length:count},(_,i)=>{
  const prior=plan.dummyLayout?.[i]??(plan.interactive?.enabled!==false?plan.interactive?.placement?.[i]:null)
  const {x=0,y=plan.distance}=points?.[i]??prior??{}
  const radius=prior?.radius??plan.radius
  if(!Number.isFinite(x)||!Number.isFinite(y)||Math.max(Math.abs(x),Math.abs(y))>100)
   throw Error('第 '+(i+1)+' 波出生点超出场景范围，横纵坐标需在 -100 到 100 米之间')
  if(!Number.isFinite(radius)||radius<.1||radius>10)throw Error('第 '+(i+1)+' 波目标半径应在 0.1 到 10 米之间')
  return {x,y,radius}
 })
}
function health(raw){
 const v=raw.trim().match(/^((?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d+)?)\s*(千|万|亿|[wWkK])?$/)
 const n=v?Number(v[1].replaceAll(',',''))*({千:1e3,万:1e4,亿:1e8,w:1e4,W:1e4,k:1e3,K:1e3}[v[2]]??1):0
 const hp=Math.round(n)
 if(!Number.isSafeInteger(hp)||Math.abs(n-hp)>1e-6||hp<1||hp>999999999)
  throw Error('每波生命值应为 1 到 999999999 的整数，可使用万或亿')
 return hp
}
const counts={一:1,二:2,两:2,三:3,四:4,五:5}
function hitPoints(goal,count){
 const indexed=Array.from(goal.matchAll(/第\s*([一二两三四五六七八九十]+|\d+)\s*波\s*(?:生命值?|血量)?\s*[为=：:]?\s*((?:[\d.千万亿wWkK ]|,(?=\d))+)/g))
 if(indexed.length){
  const hp=[]
  if(/每波|各波|每只|单只/.test(goal))throw Error('请在统一生命和逐波生命中选择一种写法')
  for(const m of indexed){
   const i=(counts[m[1]]??Number(m[1]))-1
   if(!Number.isInteger(i)||i<0||i>=count||hp[i]!=null)throw Error('逐波生命的编号重复或超出波次数')
   hp[i]=health(m[2])
  }
  if(indexed.length!==count)throw Error('逐波生命需要写全每一波，如 第一波 1万，第二波 2万')
  return hp
 }
 const value=goal.match(/(?:每波|每只|单只|各波|各(?=\s*\d)|生命值?|血量)\s*(?:生命值?|血量)?\s*[为=：:]?\s*((?:[\d.千万亿wWkK/／ ]|,(?=\d))+)/)
 if(!value&&/(?:每波|每只|单只|各波|生命|血量|\d\s*[千万亿wWkK]?\s*血)/.test(goal))
  throw Error('请注明每波生命，如 每波 2 万血 或 各波 1万/2万')
 if(value&&/^(?!HP)[a-zA-Z+%％倍百十]/i.test(goal.slice(value.index+value[0].length)))throw Error('请核对木桩生命值及单位')
 const list=value?value[1].split(/[/／]/).map(health):[100000]
 if(list.length!==1&&list.length!==count)throw Error('各波血量数量与波次数不一致')
 return list.length===1?Array(count).fill(list[0]):list
}
function prepare(plan,o,api,summary){
 const {goal}=o
 const match=goal.match(/([一二两三四五六七八九十]+|-?[\d.]+)\s*波\s*木桩/)
 if(!match)return plan
 const count=counts[match[1]]??Number(match[1])
 if(!Number.isInteger(count)||count<2||count>5)throw Error('木桩演练支持 2 至 5 波，每波一个目标')
 if(api.enemies.some(e=>goal.includes(e.name)))throw Error('木桩演练和图鉴敌人请分别试算')
 const hp=hitPoints(goal,count)
 const delay=goal.match(/间隔\s*[为=：:]?\s*(\d+(?:\.\d+)?)\s*(帧|秒)/)
 if((!delay&&goal.includes('间隔'))||(delay?.[2]==='帧'&&!Number.isInteger(+delay[1])))
  throw Error('请使用整数帧或秒指定刷新间隔，如 间隔 30 帧')
 const gap=delay?Math.round(Number(delay[1])*(delay[2]==='秒'?60:1)):30
 if(gap<1||gap>3600000)throw Error('刷新间隔应为 1 到 3600000 帧')
 const particles=goal.match(/(?:击破|击杀)产球\s*[为=：:]?\s*([\d.]+)/)
 const drops=particles?Number(particles[1]):0
 if((!particles&&/产球/.test(goal))||!Number.isInteger(drops)||drops<0||drops>100)
  throw Error('请指定击破掉落的无元素微粒数，如 击破产球 2，范围 0 到 100')
 const spots=coordinates(plan,goal,count)
 const program=make(hp,gap,spots,drops)
 const p={...plan,targets:count,enemyBlueprint:{program},enemyBehavior:{mode:'legacy'},hurtEnemy:0}
 delete p.monster
 delete p.dummyAuras
 delete p.dummyLayout
 if(p.interactive?.placement){
  p.interactive={...p.interactive}
  delete p.interactive.placement
 }
 summary.conditions.waves={name:program.name,count,hp,gap,spots,drops,level:p.enemy,limit:Math.floor(p.duration*60),seed:p.fixedSeed,enemyBlueprint:p.enemyBlueprint}
 summary.notes.push('试算 '+count+' 波 '+p.enemy+' 级木桩，生命 '+hp.join(' / ')+'，击破后 '+gap+' 帧刷新，限时 '+p.duration+' 秒。保留本队、排轴和环境抗性，替换敌人、常驻附着及原行为。'+
  (drops?'每次击破产生 '+drops+' 个无元素微粒，延后 100 帧按拾取时的前后台和充能结算。':'未设置击破产球。'))
 return p
}
function isCourse(plan){
 const program=plan.enemyBlueprint?.program,units=program?.scene?.units
 return program?.id==='practice_waves_v1'&&Array.isArray(units)&&units.length>=2&&units.length<=5&&
  units.every((u,i)=>u.id===slots(i+1)&&!!u.reserve===(i>0))
}
function finalDefeat(frames){
 // A reserve begins with zero HP. Require its actual arrival and the
 // final retirement of every instance, never an empty inter-wave frame.
 function done(row){
  return row[8].length>0&&row[8].every(t=>t[18]?.generation>0&&t[11]===false&&t[2]===0&&t[4]==='已击破')
 }
 let f=frames.length-1
 if(f<0||!done(frames[f]))return null
 while(f>0&&done(frames[f-1]))f--
 return f
}
function party(row){
 return {active:row[0]+1,hp:row[7].map(c=>c[0]),energy:row[7].map(c=>c[2])}
}
function trace(plan,r){
 const stages=plan.enemyBlueprint.program.scene.units.map((u,i)=>({
  slot:i+1,hp:u.hp,x:u.x,y:u.y,key:null,arrival:null,firstHit:null,defeated:null,remaining:u.hp,
  lateHits:0,damage:0,particles:0,pickedUp:0
 }))
 for(let f=0;f<r.frames.length;f++){
  const row=r.frames[f]
  for(const w of stages){
   const t=row[8][w.slot-1]
   if(!t[18]?.generation||w.defeated!=null)continue
   if(w.arrival==null){
    w.arrival=f
    w.key=t[0]
    w.entry=party(row)
    if(f>0)w.before=party(r.frames[f-1])
   }
   w.remaining=t[2]
   if(t[11]===false&&t[2]===0&&t[18].defeated){
    w.defeated=f
    w.exit=party(row)
   }
  }
 }
 const byKey=new Map(stages.filter(x=>x.key!=null).map(x=>[x.key,x]))
 for(const h of r.why.contacts){
  if(h.kind!=='damage'||!(h.damage>0))continue
  const w=byKey.get(h.target)
  if(!w)continue
  w.firstHit??=h.frame
  w.damage+=h.damage
  // These include eligible field or area hits. The source frame alone
  // cannot identify a projectile, a summon or an attempted retarget.
  if(h.launched>=0&&h.launched<w.arrival){
   w.lateHits++
   w.firstLate??={frame:h.frame,launched:h.launched,slot:h.actor+1,name:h.label}
  }
 }
 for(const m of r.markers||[]){
  const w=byKey.get(m.instance)
  if(!w||m.kind!=='encounter')continue
  if(m.id==='defeat_drop')w.particles+=m.value
  if(m.id==='defeat_pickup'){
   w.pickedUp+=m.value
   w.pickupFrame=m.frame
   w.receiver=r.frames[m.frame]?.[0]+1
  }
 }
 for(const w of stages){
  w.remaining=+w.remaining.toFixed(2)
  w.damage=+w.damage.toFixed(2)
 }
 return stages
}
module.exports={prepare,make,isCourse,finalDefeat,trace}
