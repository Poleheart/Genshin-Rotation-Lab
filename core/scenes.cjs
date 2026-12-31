'use strict'
// All shipped examples are assembled from the same declarations, expressions
// and execution nodes as a user graph. No preset id reaches the simulator.
const ids=[77,47,38,39,37,54,83]
const read=(op,ref,key)=>({op,...(ref?{ref}:{}),...(key?{key}:{})})
const lit=value=>typeof value==='number'?{op:'literal',value}:value
const calc=(op,a,b)=>({op,a:lit(a),b:lit(b)})
const op=(op,ref,value,key)=>({op,...(ref?{ref}:{}),...(value!=null?{value:lit(value)}:{}),...(key?{key}:{})})
const clock=(key,t,ref)=>op('timer',ref,t,key)
const cancel=(key,ref)=>op('cancel',ref,null,key)
const stage=(name,id)=>({...op('stage',null,id),name})
const when=(a,cmp='gt',b=0)=>op('require',null,calc(cmp,a,b))
const set=(key,t)=>op('set',null,t,key)
const add=(key,t=1)=>op('add',null,t,key)
const value=key=>read('counter',null,key)
const atStage=n=>when(read('stage'),'eq',n)
const half=ref=>when(read('hp',ref),'lte',calc('multiply',read('maxHP',ref),.5))
const names={37:['移即','天虞'],38:['柯塔娜','缪格雷'],39:['安洁莉卡','弥多洛'],47:['西多连科','诺莫科诺夫','瓦西里'],54:['战羊','铁爪'],83:['瓦尔瓦拉','斯塔夫罗金','维尔霍文斯基']}
const hydro={dendro:2,cryo:1,pyro:.5,electro:.4,geo:.5,anemo:.5}
const ward=(ref,key,amt,rates,extras={})=>({...op('ward',ref,amt,key),ward:{rates,...extras}})
const clocks={normal:1.5,charged:1.8,skill:3.5,burst:4,plunge:1.5,ranged:6,other:2}
function make(api,id,options={},legacy){
 if(!ids.includes(id))throw Error('此敌人暂时只有原版规则')
 const before={};api.chooseMonster(before,id)
 const m=legacy?.id===id?legacy:before.monster
 const hp=before.monster.targetHP.map((n,i)=>i===0&&m.hp!==before.monster.hp?m.hp:m.targetHP?.[i]??n)
 const first=options.first??0
 const scene={units:[],links:[],reach:{...clocks,...options.reach}}
 const body=(id,name,health,x,y,reserve=false,role='敌人',radius=1,height=0)=>scene.units.push({
  node:'unit_'+id,id,name,role,hp:health,x,y,radius,height,reserve})
 const group=(id,name,members,action)=>scene.links.push({node:'group_'+id,id,name,members,...(action?{action}:{})})
 const events=[]
 function event(on,ref,actions,tag){
  const node='e'+(events.length+1)
  events.push({node,on,...(ref?{ref}:{}),...(tag?{tag}:{}),actions:actions.map((a,i)=>({...a,node:node+'_a'+(i+1)}))})
 }
 const start=(...a)=>event('begin',null,a)
 const due=(key,...a)=>event('due',null,a,key)
 const name=api.enemies[id].name.split(' · ')[0]
 const notes=[]
 switch(id){
 case 77:{
  const film=options.data!=='table'
  const changed=hp[0]!==before.monster.hp
  body('boss',name,changed?hp[0]:film?4991401:5484159,0,7,false,'首领',1.6)
  const weak=options.weak??(film?840:780)
  const ports=['eye1','eye2','eye3','eye4']
  const points=[[-3,4],[3,4],[-3,10],[3,10]]
  ports.forEach((k,i)=>body(k,'探侦机关 '+(i+1),1,...points[i],true,'机关',.6,options.height??2.6))
  group('eyes','本轮探侦机关',ports)
  const raise=()=>[op('wave'),stage('镇压力场',2),op('clearWard','boss'),op('resist','boss',200),
   op('appear','eyes',100),ward('eyes','hydro',options.units??6,hydro,{breakFrozen:true}),
   clock('吸收',options.timeout??1200),clock('力场',options.period??2700)]
  start(clock('力场',options.start??1500))
  due('力场',when(read('live','boss')),when(read('stage'),'neq',2),...raise())
  event('impact','boss',[when(read('wave'),'eq',0),half('boss'),...raise()])
  event('wardBreak','eyes',[op('retire','self')])
  event('down','eyes',[atStage(2),when(read('broken','eyes'),'eq',read('count','eyes')),
   cancel('吸收'),stage('瘫痪',3),op('resist','boss',-50),clock('恢复',weak)])
  due('恢复',atStage(3),stage('常态',1),op('resist','boss',0))
  due('吸收',atStage(2),set('吸收数量',read('live','eyes')),
   op('recall','eyes'),stage('吸收机关 · 水元素盾',4),op('resist','boss',0),
   ward('boss','hydro',calc('add',12,calc('multiply',6,value('吸收数量'))),hydro))
  event('wardBreak','boss',[atStage(4),stage('常态',1)])
  event('down','boss',[cancel('力场'),cancel('恢复'),cancel('吸收'),op('recall','eyes'),stage('已击败',5)])
  notes.push('默认约 25 秒或首次半血展开力场。20 秒内击破全部机关进入瘫痪，否则吸收剩余机关。','每台水盾独立计算。冰冻后可触发超导、融化、冰扩散、冰结晶或碎冰直接破坏。',
   (changed?'沿用自填生命。':film?'采用影片生命。':'采用资料表生命。')+'瘫痪 '+weak+' 帧。位置、高度、消耗系数与时刻近似。')
  break
 }
 case 47:{
  const slots=['ice','thunder','fire']
  const arm=i=>{
   const rates=Object.fromEntries(['cryo','electro','pyro','hydro','dendro','anemo','geo'].map(k=>[k,.1]))
   const key=['cryo','electro','pyro'][i]
   rates[key]=0;rates[['pyro','cryo','hydro'][i]]=[2,1,.5][i]
   return [ward(slots[i],key,options.units??8,rates,{armor:true}),op('resist',slots[i],100)]
  }
  slots.forEach((k,i)=>body(k,names[id][i],hp[i],(i-1)*3,4))
  start(clock('披甲',options.start??120))
  due('披甲',...slots.flatMap((_,i)=>arm(i)))
  event('wardBreak','all',[op('resist','self',0),add('破甲次数'),set('最近破甲',read('sourceSlot')),clock('复甲',options.rearm??720,'self')])
  slots.forEach((k,i)=>event('due',k,arm(i),'复甲'))
  event('down','all',[add('败退数量'),set('间隔帧',calc('subtract',read('frame'),value('上一击破帧'))),set('上一击破帧',read('frame')),set('最后击破',read('sourceSlot'))])
  event('down','thunder',[cancel('复甲','ice'),cancel('复甲','fire'),...arm(0),...arm(2)])
  event('down','fire',[op('attackUp','others',200)])
  notes.push('火、冰、水分别针对冰、雷、火装甲。雷锤倒下刷新其余护甲，火铳倒下提升其余攻击力。装甲仍能承伤。','复甲与消耗系数近似。启用敌人行为可演练冰雾、雷场和主动攻击。')
  break
 }
 case 37:{
  const pair=['left','right']
  pair.forEach((k,i)=>body(k,names[id][i],hp[i],(i?1:-1)*2,3))
  scene.units.forEach((u,i)=>{u.baseRes={...api.profiles[id].memberRes[i]}})
  start(stage('双生',1))
  pair.forEach((k,i)=>{
   const other=pair[1-i]
   event('down',k,[cancel('复苏'+other),when(read('live',other)),stage('限时击破',2),clock('复苏'+k,options.window??600)])
   due('复苏'+k,when(read('live',other)),op('appear',k,options.revive??25),stage('双生',1))
  })
  event('down','all',[when(read('live','all'),'eq',0),stage('已击败',3)])
  notes.push('第一只倒下后开始倒计时。到期帧先复苏再接受本帧命中。持续时间与复苏比例可调。')
  break
 }
 case 38:
 case 39:{
  body('left',names[id][0],hp[0],-2,4)
  body('right',names[id][1],hp[1],2,4)
  group('rope','斩断连线',['left','right'],'cut')
  start(clock('牵线',options.start??60))
  due('牵线',when(read('live','rope'),'eq',2),stage('连线',2),op('open','rope'),clock('收线',options.window??300),clock('牵线',options.period??600))
  due('收线',stage('常态',1),op('close','rope'))
  event('use','rope',[stage('连线已断',3),op('harmPct','rope',options.loss??20)])
  event('down','all',[cancel('牵线'),cancel('收线'),op('close','rope'),stage('连线结束',4)])
  notes.push('仅关系接受切断。窗口内人工指定猎刀鳐水刃，每次连线只结算一次。','交互周期与扣血比例近似，未模拟完整水下操作。')
  break
 }
 case 54:{
  body('goat','战羊',hp[0],-2,4);body('claw','铁爪',hp[1],2,4)
  group('ram','引导碰撞',['goat','claw'],'ram')
  start(clock('突击',options.start??180))
  due('突击',when(read('live','ram'),'eq',2),stage('蛮骑突击',2),op('open','ram'),clock('错过',options.window??360))
  due('错过',op('close','ram'),set('连续碰撞',0),stage('常态',1),clock('突击',options.rest??900))
  event('use','ram',[cancel('错过'),add('连续碰撞'),clock('突击',options.gap??90),when(value('连续碰撞'),'gte',3),
   cancel('突击'),set('连续碰撞',0),stage('双双瘫痪',3),op('harmPct','ram',options.loss??20),clock('起身',options.weak??360)])
  due('起身',when(read('live','ram'),'eq',2),stage('常态',1),clock('突击',options.rest??900))
  event('down','all',[cancel('突击'),cancel('错过'),cancel('起身'),op('close','ram'),stage('突击结束',4)])
  notes.push('三次有效碰撞才扣血。可手动指定，也可启用敌人行为后引导突进。相邻两次有冷却，错过本轮会清零。','碰撞间隔、冷却与瘫痪时长为演练参数。')
  break
 }
 case 83:{
  if(![0,1,2].includes(first))throw Error('请指定首位敌人')
  const all=[first,...[0,1,2].filter(i=>i!==first)], roster=['leader','extraA','extraB']
  all.forEach((i,j)=>body(roster[j],names[id][i],hp[i],[0,-3,3][j],4,!!j,j?'援军':'首领'))
  all.forEach((i,j)=>{scene.units[j].baseRes={...api.profiles[id].memberRes[i]}})
  group('extras','援军',roster.slice(1))
  const shield=first===2?op('ward','leader',calc('multiply',.3,read('maxHP','leader')),'hp'):
   ward('leader','hydro',options.units??48,hydro,{stellar:4})
  const allOpen=[],allClose=[]
  for(const k of roster){
   const name=scene.units.find(s=>s.id===k).name
   const key='cast_'+k
   group(key,'打断'+name,[k],'use')
   allOpen.push(op('open',key));allClose.push(op('close',key))
   event('use',key,[add(name+'受阻'),clock('恢复招式'+k,options.cooldown??300,k)])
   event('due',k,[atStage(2),op('open',key)],'恢复招式'+k)
  }
  start(op('floor','leader',1))
  event('impact','leader',[atStage(1),half('leader'),op('floor','leader',0),stage('情谊佑助',2),op('appear','extras',100),shield,op('share','extras',null,'leader'),
   ...allOpen,clock('佑助结束',options.timeout??1800)])
  event('wardBreak','leader',[atStage(2),cancel('佑助结束'),...allClose,stage('全员虚弱',3),op('resist','all',-50),clock('恢复',options.weak??900)])
  due('恢复',stage('佑助已破',4),op('resist','all',0))
  due('佑助结束',atStage(2),...allClose,op('clearWard','leader'),stage('佑助完成',5),op('healPct','all',options.heal??20),op('attackUp','all',options.attack??20))
  notes.push('50% 生命触发招援。'+(first===2?'维尔霍文斯基使用 30% 生命吸收盾。':'本轮使用 48 单位水盾。')+'共享护盾只统计一次。','局部打断与破盾相互独立。各自打断冷却、共享方式、超时回复和攻击提升均为演练参数。')
  break
 }
 }
 const program={version:1,id:'scene_'+id+(id===83?'_'+first:''),name:name+' · 遭遇',hp:scene.units[0].hp,scene,events}
 return {id,program,notes,oldHP:m.hp,seconds:m.manual||'',adjusted:hp,environment:{
  targets:scene.units.length,enemy:before.enemy,res:before.res,overrides:before.overrides,freeze:before.freeze,radius:before.radius,distance:before.distance}}
}
// Inputs, including manual overrides, remain local to the rotation. Do not
// insert them into a workshop asset or change its hash on save.
function program(p){
 const pkg=p.enemyBlueprint,g=pkg?.program
 if(!g?.scene)return g
 const run=pkg.rehearsal??{}
 if(run.manual!=null&&typeof run.manual!=='boolean'||run.inputs!=null&&!Array.isArray(run.inputs))throw Error('遭遇交互记录无效')
 // Base resistances are emitted as ordinary target lines by config(). They
 // stay attached to scene members in the plan, not to the phase interpreter.
 const units=g.scene.units.map(({baseRes,...unit})=>unit)
 return {...g,scene:{...g.scene,units,manual:run.manual===true,inputs:run.inputs??[]}}
}
function bind(api,p,id,options={},rehearsal={}){
 const dest=structuredClone(p)
 const legacy=dest.monster
 if(legacy?.id!==id)api.chooseMonster(dest,id)
 const data=make(api,id,options,dest.monster)
 delete dest.monster;delete dest.dummyAuras
 dest.targets=data.program.scene.units.length
 if(dest.hurtEnemy>dest.targets)dest.hurtEnemy=0
 dest.enemyBlueprint={program:data.program,rehearsal}
 return dest
}
function request(api,q){
 if(q.id==null)return ids.map(id=>({id,name:api.enemies[id].name}))
 const result=make(api,q.id,q.options??{},q.plan?.monster)
 // Keep the legacy phase program byte-compatible. The editor imports
 // these as ordinary nodes when a new editable encounter is requested.
 result.profiles=require('./enemy-actions.cjs').forEncounter(q.id,api.enemies[q.id].name,result.program.scene)
 return result
}
function summary(p,frames,seconds){
 if(!p.enemyBlueprint?.program?.scene)return {}
 const rows=frames.at(-1)?.[8]||[]
 let main=0,extra=0,feedback=0,shaved=0,absorbed=0
 const members=rows.map((t,i)=>{
  const data=t[18]??{}
  if(i===0)main+=t[17];else extra+=t[17]
  feedback+=data.feedback||0
  shaved+=data.shaved||0
  absorbed+=t[16]
  return {slot:i+1,name:t[10],key:t[0],damage:t[17],absorbed:t[16],hp:t[2],maxHP:t[12],shield:t[3],alive:t[11],...data}
 })
 const d=Math.max(seconds||p.duration,1/60)
 const waves=require('./encounter-waves.cjs')
 const frame=waves.isCourse(p)?waves.finalDefeat(frames):null
 return {encounter:{main,extra,feedback,shaved,absorbed,primaryDPS:main/d,fieldDPS:(main+extra)/d,seconds:d,members},
  ...(frame!=null?{enemyDefeat:{frame,seconds:frame/60}}:{})}
}
// Shared labels for a frame in the optimizer and the corresponding curve.
// The array index is a stable slot. A combat instance can change on respawn.
function labels(scene,slot,path){
 const u=scene.units[slot]
 const group='目标 '+(slot+1)+' · '+(u?.name??'未登记')
 const [col,key,id,part]=path
 const metric=['实例编号','元素附着','剩余生命值','剩余盾量','阶段','无敌剩余帧','免疫','阶段编号','累计计量','类型','名称','在场','生命值上限','横坐标','纵坐标','所属目标','护盾累计吸收量','累计扣血']
 const extra={slot:'槽位编号',generation:'登场代次',height:'最低触达高度',attackUp:'攻击力提高 %',defeated:'已击破',broken:'已破盾',armor:'装甲',resist:'抗性修正 %',shaved:'累计削盾',feedback:'机制返伤',healed:'累计回复',wave:'轮次',stage:'阶段编号',since:'本阶段起始帧',shared:'共用持有者编号',sharedShield:'共用护盾剩余量'}
 let label=metric[col]||extra[key]||key
 if(key==='links'){
  const title=scene.links.find(l=>l.id===id)?.name??id
  label=title+' · '+({open:'已开放',generation:'开放代次',uses:'触发次数'}[part]??part)
 }else if(key==='counters')label='计数器 · '+id
 else if(key==='clocks')label=id+' · 剩余帧'
 return {group,label}
}
module.exports={program,summary,make,bind,request,ids,labels}
