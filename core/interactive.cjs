'use strict'
// Immutable compiler for confirmed input. Never serialize a replay result as input.
const idPattern=/^[-a-zA-Z0-9_:.]{1,64}$/
function check(ok,why){if(!ok)throw Error(why)}
function integer(x,min,max,field){
 check(Number.isSafeInteger(x)&&x>=min&&x<=max,field+' 应为 '+min+' 至 '+max+' 的整数')
 return x
}
function args(text){
 const result=Object.create(null)
 for(const part of (text||'').split(',').filter(Boolean)){
  const [key,value]=part.split('=')
  check(!Object.hasOwn(result,key),'动作参数重复 '+key)
  result[key]=integer(Number(value),-2147483648,2147483647,'动作参数 '+key)
 }
 return result
}
const active=p=>!!p.interactive&&p.interactive.enabled!==false
function compile(p,origins){
 if(!active(p))return null
 const t=p.interactive
 check(t.version===1,'交互轨道的格式版本不受支持')
 check(!p.custom,'自定义脚本只能只读回放。请先将可转换的动作另存为副本')
 integer(p.fixedSeed,1,4294967295,'交互录制的固定种子')
 integer(t.initial??0,0,p.team.length-1,'初始上场位')
 const stride=integer(t.cycleFrames??0,0,36000,'循环间隔')
 const actions=[],ids=new Set(),bindings=new Map()
 p.steps.forEach((s,i)=>{
  const id=s.sid??('row_'+i)
  check(idPattern.test(id)&&!ids.has(id),'动作编号无效或重复 · 第 '+(i+1)+' 步')
  ids.add(id);bindings.set(id,[])
  integer(s.at??0,0,36000,'第 '+(i+1)+' 步的请求帧')
  integer(s.buffer??-1,-1,36000,'输入缓冲')
  if(s.press!=null||s.release!=null){
   integer(s.press,0,36000,'按下帧')
   integer(s.release,s.press,36000,'松开帧')
  }
 })
 function emit(zone,round){
  p.steps.forEach((s,i)=>{
   if((s.zone??1)!==zone)return
   const sid=s.sid??('row_'+i)
   const frameCount=['returnpos','wait'].includes(s.key)
   const key=s.key==='returnpos'?'walk':s.key
   const params=frameCount?{f:s.times,...(s.key==='returnpos'?{return_origin:1}:{})}:args(s.params)
   const nefer=s.dashAfter===true&&key==='charge'&&p.team[s.who].id==='nefer'
   for(let j=0;j<(frameCount?1:s.times);j++){
    const id=round===0&&j===0?sid:sid+':'+round+':'+j
    const at=!j&&s.at?s.at+round*stride:0
    if(origins){
     const source={index:i,cycle:round+1,repeat:j+1}
     origins.set(id,source)
     if(nefer)origins.set(id+':dash',{...source,after:true})
    }
    if(!j)bindings.get(sid).push({id,at,round})
    check(actions.length<100000&&at<=360000,'展开后动作过多，请减少循环')
    actions.push({id,who:s.who,key,at,buffer:s.buffer??-1,params:nefer&&s.lateDash?{...params,late_dash:1,...(j?{buffer:1}:{})}:params})
    if(nefer)actions.push({id:id+':dash',who:s.who,key:'dash',at:0,buffer:-1})
   }
  })
 }
 emit(0,0)
 for(let i=0;i<p.cycles;i++)emit(1,i)
 emit(2,0)
 check(new Set(actions.map(a=>a.id)).size===actions.length,'展开后出现重复动作编号')
 const program={version:1,actions,gestures:gestures(t,bindings)}
 if(t.sweep&&t.sweep.mode!=='original'){
  const s=t.sweep
  check(['sample','swept'].includes(s.mode),'未知的扫动模式')
  const opts=program.sweep={mode:s.mode}
  for(const k of ['fire','beam','overdrive'])opts[k]=integer(s[k]??1,1,60,'有效帧数')
  opts.waterInterval=integer(s.waterInterval??24,1,600,'同目标受击间隔')
  for(const k of ['originalOffset','perWave','waterFinish'])opts[k]=s[k]===true
  check(!opts.perWave||!opts.waterFinish,'逐段取样与自然收招判定不能同时启用')
  opts.width=finite(s.width??3,0.1,30,'射线宽度')
  // Let each emitter retain its own range unless a trial overrides it.
  // The old centered box used a common 15 m length.
  if(s.length!=null)opts.length=finite(s.length,0.1,100,'射线长度')
  else if(opts.originalOffset)opts.length=15
  check(!actions.some(a=>a.key==='charge'&&a.params.spin&&
   (p.team[a.who].id==='neuvillette'||p.team[a.who].avatar?.effectIdentity==='neuvillette')),'理想环扫 spin=1 与实验扫动互斥，请保留其中一种')
 }
 if(t.sight!=null){
  const a=t.sight
  check(a&&typeof a==='object'&&!Array.isArray(a),'取景设置无效')
  check(['','sample','swept'].includes(a.mark??'')&&['','fixed','dynamic'].includes(a.stream??''),'取景方式无效')
  check(a.volley==null||typeof a.volley==='boolean','击发时锁定须为开关')
  if(a.mark||a.volley||a.stream)program.sight={
   mark:a.mark||'',stream:a.stream||'',volley:a.volley===true,
   markRadius:finite(a.markRadius??25,.1,120,'取景半径'),markAngle:finite(a.markAngle??50,.1,360,'取景视角'),
   volleyRadius:finite(a.volleyRadius??10,.1,120,'多重瞄准半径'),volleyAngle:finite(a.volleyAngle??60,.1,360,'多重瞄准视角')}
 }
 const raw=JSON.stringify(program)
 check(Buffer.byteLength(raw)<=16*1024*1024,'交互输入超过 16 MiB，请拆分录制')
 return program
}
module.exports={compile,active,args}

function finite(n,lo,hi,field){
 check(Number.isFinite(n)&&n>=lo&&n<=hi,field+' 应为 '+lo+' 至 '+hi)
 return n
}
function placement(p,i){
 const list=p.interactive?.placement
 if(!active(p)||list==null)return null
 const duck=p.monster?.id===9&&!p.enemyBlueprint
 check(Array.isArray(list)&&list.length<=(duck?6:5),duck?'重拳出击鸭最多支持本体和五只机关':'独立位置最多支持五个目标')
 if(!list[i])return null
 const v=list[i]
 return {x:finite(v.x,-200,200,'位置 X'),y:finite(v.y,-200,200,'位置 Y'),radius:finite(v.radius??p.radius,0.1,10,'碰撞半径')}
}
function gestures(t,bindings){
 const all=[],seen=new Set()
 for(const [field,prefix] of [['moves','m'],['aims','a']]){
  const rows=t[field]??[]
  check(Array.isArray(rows)&&rows.length<=100000,'轨道数据过多')
  rows.forEach((g,i)=>{
   const id=g.id??prefix+'_'+i
   check(idPattern.test(id)&&!seen.has(id),'轨道编号无效或重复')
   seen.add(id)
   const at=integer(g.at??0,g.bind?0:1,36000,'输入开始帧')
   const duration=integer(g.duration??0,0,36000,'输入时长')
   const v={id,at,duration,kind:g.kind??(field==='moves'?'move':'manual')}
   if(field==='moves'){
    check(['move','stop'].includes(v.kind),'移动轨操作无效')
    if(v.kind==='move'){
     v.mode=g.mode??'walk'
     check(['walk','dash'].includes(v.mode),'移动方式无效')
     v.speed=finite(g.speed??(v.mode==='dash'?10:5),0.01,30,'基础速度')
     v.x=finite(g.x,-10000,10000,'移动 X')
     v.y=finite(g.y,-10000,10000,'移动 Y')
     check(duration&&Math.hypot(v.x,v.y)>1e-9,'行走方向和帧数不能为空')
    }
   }else{
    check(['manual','auto','target','relative'].includes(v.kind),'方向轨操作无效')
    v.angle=finite(g.angle??0,-360000,360000,'起始朝向')
    v.turn=finite(g.turn??0,-36000,36000,'转动角度')
    v.limit=finite(g.limit??0,0,3600,'每帧最大角度')
    check(!v.turn||duration,'请填写转动需要的帧数')
    if(v.kind==='target'||v.kind==='relative'){
     v.target=integer(g.target,1,256,'目标槽')
     v.instance=integer(g.instance??0,0,2147483647,'目标实例')
     v.loss=g.loss??'pause'
     check(['pause','nearest','hold','skip'].includes(v.loss),'目标失效策略无效')
    }
   }
   if(g.bind){
    const source=bindings.get(g.bind)
    check(source?.length,'找不到轨道绑定的动作，可能已被删除')
    for(const b of source)all.push({...v,id:b.round?id+':'+b.round:id,bind:b.id,offset:integer(g.offset??0,0,36000,'绑定偏移')})
   }else all.push(v)
  })
 }
 check(all.length<=100000,'展开后移动与方向记录超过十万条')
 return all
}
module.exports.placement=placement
