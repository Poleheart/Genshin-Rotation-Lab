'use strict'
// Distances in metres from actor centres. All timings are 60 Hz estimates,
// not datamined or frame-confirmed. One move can own several contact windows.
// Generated profiles are plain editable IR, shared with the enemy editor.
const phys='physical',fire='pyro',water='hydro',ice='cryo',thunder='electro',grass='dendro',wind='anemo',rock='geo'
const arc=(name,element=phys,reach=3.5,angle=125,more={})=>({name,element,reach,shape:'fan',max:reach-.25,angle,windup:39,active:5,power:1,...more})
const pulse=(name,element,reach,more={})=>({name,element,reach,shape:'circle',max:reach,windup:61,active:7,power:1.1,...more})
const site=(name,element,reach,more={})=>({name,element,reach,shape:'site',max:22,windup:58,active:5,power:1,...more})
const line=(name,element,reach,width,more={})=>({name,element,reach,width,shape:'box',max:reach,windup:53,active:6,power:1.15,...more})
const shot=(name,element,reach,width,more={})=>line(name,element,reach,width,{shape:'shot',windup:38,active:Math.ceil(reach*3.5),...more})
const charge=(name,element,reach,width,more={})=>line(name,element,reach,width,{shape:'charge',windup:62,active:Math.ceil(reach*3),power:1.25,...more})
const ring=(name,element,reach,width=1.25,more={})=>line(name,element,reach,width,{shape:'ring',windup:61,active:Math.ceil(reach*4),...more})
const sweep=(name,element,reach,width,angle,more={})=>line(name,element,reach,width,{shape:'sweep',angle,windup:52,active:80,power:1,...more})
const chain=(hits,gap,more={})=>({hits,gap,reaim:true,...more})
const heavy={power:1.6,windup:76,poise:40}
const close={speed:3.2,turn:360,near:0,far:2.25}
const ranged={speed:2.3,turn:300,near:4,far:8}
const guard={speed:0,turn:240,near:0,far:0}
const beast={speed:4.6,turn:420,near:0,far:2.6}
// Editable estimates only. A new cast of the same move shares its interval
// with the previous cast, but not with a different enemy or with a field.
function gauge(element){
 return [fire,water,thunder,ice,grass].includes(element)?{aura:1,auraICD:150,reactive:true}:{}
}
function actor(name,slot,style,actions){
 const index=slot||1, node='actor'+index
 const profile={node,name,slot,delay:24+(index-1)*16,sight:34,leash:28,stopOnBreak:true,...style}
 let first=profile.delay
 const moves=actions.map((entry,i)=>{
  const x={node:node+'_move'+(i+1),first,lock:Math.max(0,entry.windup-17),hits:1,recovery:52,cooldown:180,poise:22,...gauge(entry.element),...entry}
  const n=x.windup+x.active+(x.hits-1)*(x.gap||0)+x.recovery
  first+=Math.max(n+12,x.cooldown,138)
  return x
 })
 for(const x of moves)x.every??=first-profile.delay
 return {...profile,moves}
}
function training(name){
 return [actor(name,0,{...close,tauntRange:5},[arc('横扫',phys,3.4,115),line('直刺',phys,5.5,1.6)])]
}

const field=(name,element,radius,power,interval,count)=>({name,element,radius,power,interval,count,...gauge(element)})
const keep={stopOnBreak:false}
const special={gate:'mechanism',priority:2,cooldown:420}
const remote={min:4}
const slow={...close,speed:1.4,turn:180}
// Several legends share an enemy type with the Stygian Onslaught variant.
// Keep separate schedules and reaction conditions on the instance.
// Provisional human/elites training set. Bosses, environmental trials and
// unverified special encounters keep their normal target by default.
const lurable=new Set([21,22,23,27,31,32,33,34,47,49,50,52])
function forEncounter(id,name,scene){
 const group=encounterMoves(id,name,scene)
 if(lurable.has(id))for(const a of group)a.tauntRange=5
 return group
}
function encounterMoves(id,name,scene){
 const solo=(style,...moves)=>[actor(name,1,style,moves)]
 switch(id){
 case 0:return solo({...ranged,near:2},
  arc('尾部横扫',phys,5,215),shot('追踪炮弹',phys,21,1.6,chain(2,81,remote)),
  site('元素洪流',phys,3,chain(3,29,{...special,windup:86})))
 case 1:return solo(guard,
  shot('元素弹',phys,21,1.8),ring('元素之环',phys,10,1.3,{gate:'mechanism'}),
  site('咏唱轰击',phys,2.8,chain(3,34)))
 case 2:return solo(slow,
  arc('炽热双钳',fire,5.4,158),shot('熔火球',fire,18,2.6,remote),
  pulse('烈焰砸击',fire,7,{...heavy,...special}))
 case 3:return solo(guard,
  ring('低重力冲击',rock,16,1.4,chain(3,76,{...special,power:.9})),
  site('落石',rock,2.1,chain(3,27)),pulse('震地',phys,6))
 case 4:return solo({...close,speed:2},
  arc('水锤拍击',water,5.6,172),line('水枪突刺',water,12,2.8),
  shot('水矛投掷',water,22,1.8,chain(3,80,remote)),
  site('半幻人协击',water,2.8,{...special,...heavy}))
 case 5:return solo(guard,
  sweep('秘源射线',thunder,21,2.1,98),
  site('蓄能轰炸',thunder,2.7,chain(3,40,special)),shot('闪电弹',thunder,20,1.8))
 case 6:return solo({...slow,turn:330},
  arc('拟态·横挥',phys,5,192),line('拟态·贯穿',phys,14,3.4),
  site('深邃拟态',phys,3.2,chain(2,42,special)))
 case 7:return solo(slow,
  arc('岩拳挥扫',rock,5.8,142),line('熔流喷发',fire,13,3.5,{...special,active:42}),
  pulse('热岩重击',fire,6.8,{...heavy,gate:'mechanism'}),site('岩石坠击',rock,2.9,remote))
 case 8:return solo({...guard,turn:185},
  sweep('高压喷流',water,18,2.8,135),site('水弹落点',water,2.3,chain(3,28)),
  ring('动量释放',water,16,2,{...special,...heavy}))
 case 9:return solo(slow,
  arc('鸭锤',phys,5.2,164),charge('冲鸭',phys,10,3,{min:3.8}),
  pulse('旋转碾压',phys,4.5,chain(4,29,{...special,power:.68})))
 case 10:return solo({...beast,far:3.1},
  arc('霜夜扫击',ice,5,153),shot('霜羽',ice,19,1.9,remote),
  site('晦隐追击',ice,2.6,chain(3,32,special)))
 case 11:return solo(close,
  arc('深黯甩尾',phys,5.2,240),charge('魇语冲击',phys,9,3.2,chain(2,74,{min:3})),
  site('钓客投掷',water,2.6,{gate:'mechanism'}))
 case 12:return solo(beast,
  arc('尾击',rock,4.6,170),line('岩刺',rock,13,2.6,chain(2,32)),
  site('光茧落击',rock,3.4,{...heavy,...special}))
 case 13:return solo(guard,
  line('瞳光直射',phys,18,3),sweep('开眼扫射',phys,18,2.6,140,{...special,active:88}),
  site('监测落点',phys,2.9))
 case 14:return solo({...beast,turn:300},
  arc('翼爪',wind,4.8,137),charge('滑翔冲击',wind,12,3.4,remote),
  sweep('滑翔扫射',wind,20,2.2,113,chain(2,108,special)))
 case 15:return solo(close,
  arc('护刃横斩',ice,4.4,160),line('游雪斩击',ice,12,2.5),
  site('冰棺落击',ice,3,{...heavy,...special}))
 case 16:return solo({...close,speed:2.6},
  arc('挥锚',water,4.6,170),line('浪涛冲击',water,14,3.2),
  pulse('豪胆重砸',water,6.5,{...special,...heavy}))
 case 17:case 48:return solo({...slow,speed:1.1},
  arc('旋尾',phys,3.9,190),charge('缩壳冲撞',phys,9,2.8,{min:3.4}),
  pulse('雷棘放电',thunder,4.5,{gate:'shield',cooldown:id===48?330:445}))
 case 18:return solo(ranged,
  site('寒冰爆破',ice,2.7),arc('寒冰音波',ice,12,60,chain(2,33)),
  pulse('冰霜震荡',ice,5.1,{gate:'mechanism'}))
 case 19:case 56:return solo(ranged,
  shot('飞帽',phys,16,2.3,chain(id===19?2:3,67)),
  site('帽子落点',thunder,2.8,{gate:'mechanism'}),arc('近身推击',phys,3.3,117))
 case 20:case 70:return solo({...slow,far:3.5},
  arc('巨钳夹击',phys,5,123),site('岩弹轰击',rock,2.7,chain(id===20?2:3,41)),
  ring('岩壳震击',rock,11,1.3,{gate:'mechanism'}))
 case 21:case 71:return solo(close,
  arc('火刃连斩',fire,4.1,146,chain(2,29)),charge('突击',fire,9,2.5,remote),
  line(id===21?'电弧斩':'赤焰斩',id===21?thunder:fire,8.5,2.4,{gate:'shield'}))
 case 22:case 69:return solo(ranged,
  line('雷光放射',thunder,14,2.6),site('幽徒协击',thunder,2.4,chain(id===22?2:3,38,special)),
  pulse('执灯人·雷环',thunder,5))
 case 23:case 33:{
  const veteran=id===23
  const hunt=veteran?{...special,confirmFirst:true}:{priority:2,cooldown:1200,power:.4,partPowers:[{part:2,power:.5},{part:3,power:1}]}
  return solo({...close,speed:4.1},
   charge('猎杀·连续突刺',ice,8.8,1.9,chain(veteran?4:3,74,{power:.82,...hunt,debtPct:16,bleedFrames:60,debtMulti:2.5})),
   arc('刃舞',ice,3.8,128,chain(2,22,{debtMulti:2.5})),line('冰刺',ice,8,1.6,{debtMulti:2.5}))
 }
 case 27:case 34:{
  const veteran=id===27
  // The sword stays where it landed. A later dash can leave its area.
  return solo({...close,speed:4.1},
   site('猎杀·落剑',wind,2.5,chain(veteran?3:2,42,{...(veteran?{...special,confirmFirst:true}:{priority:2,cooldown:1200}),reaim:false,debtPct:16,bleedFrames:60,debtMulti:2.5})),
   pulse('下坠攻击',wind,3.8,chain(2,36,{reaim:false,debtMulti:2.5})),shot('风刃',wind,18,2,{...remote,debtMulti:2.5}))
 }
 case 24:case 72:return solo({...ranged,near:3},
  pulse('孢子喷发',grass,4.8),site('分裂孢子',grass,2.3,chain(id===24?3:2,37,special)),
  shot('草弹',grass,15,1.6))
 case 25:case 74:return solo(beast,
  arc('凛爪',ice,4.1,125),charge('扑袭',ice,10,2.2,remote),
  line('狼魂追击',ice,11,2,chain(id===25?2:3,33,{...special,power:.75})))
 case 26:case 77:return solo({...guard,restStage:scene?3:0},
  shot('水弹列阵',water,21,1.9,chain(2,84)),site('镇压落点',water,3.5,{...heavy,...special}),
  sweep('秘源水束',water,17,2.5,108))
 case 28:case 79:return solo(ranged,
  shot('冰锥',ice,20,1.6,chain(2,74)),line('霜精炮',ice,19,3.1,{...special,...heavy}),
  site('冰雕碎裂',ice,2.7))

 case 29:return solo({...slow,...keep},
  arc('浊水挥击',water,5.6,152),line('浪涌',water,14,3,chain(2,42)),
  pulse('浊水迸发',water,6,{...heavy,cooldown:390}))
 case 30:return solo({...ranged,...keep},
  site('浊水喷柱',water,2.9,chain(3,41)),shot('水弹',water,21,2.4),pulse('水浪震荡',water,5))
 case 31:return solo({...ranged,...keep},
  site('投掷·火弹',fire,2.8,{windup:55,aura:1,field:field('燃烧区域',fire,2.8,.45,45,5)}),
  site('投掷·雷弹',thunder,2.8,{windup:60,aura:1,field:field('放电区域',thunder,2.8,.45,45,5)}))
 case 32:return solo({...close,...keep},
  arc('右平勾拳',phys,3,110,{windup:28}),
  arc('左侧二连',phys,3.2,125,chain(2,24,{power:.77})),
  pulse('彻天裂石',phys,5,{...heavy,hpBelow:80,priority:1,cooldown:385}))
 case 35:return solo(guard,
  ring('重力震波',rock,16,1.6,chain(3,75,special)),pulse('震荡',rock,6),
  site('重力落点',phys,2.6,chain(2,30)))
 case 36:return solo({...slow,speed:1.8},
  arc('浊水横扫',water,5.8,168),line('浊水冲击',water,16,3.6),
  pulse('浊水重压',water,7,{...heavy,...special}))
 case 37:return [
  actor('移即',1,beast,[arc('龙蜥甩尾',phys,5,195),shot('火弹',fire,18,2.1),charge('烈焰冲锋',fire,10,2.9,remote)]),
  actor('天虞',2,{...ranged,near:3},[site('寒冰爆发',ice,2.5),shot('冰弹',ice,18,2.2),arc('寒爪',ice,4.2,141)])]
 case 38:case 39:return (id===38?['柯塔娜','缪格雷']:['安洁莉卡','弥多洛']).map((n,i)=>
  actor(n,i+1,{...ranged,restStage:scene?3:0},[
   shot('水刃',water,17,2,{active:49}),
   line('连线蓄力·水刃',water,20,3.4,{...special,...heavy,windup:148,lock:126,stage:scene?2:0}),
   site('水球',water,2.4,{gate:'normal'})]))
 case 40:case 41:return solo({...slow,speed:id===40?1.5:1.2},
  shot('重甲蟹投掷',phys,17,2.2,{active:78}),charge('重甲冲撞',phys,9,3),arc('巨钳挥击',phys,4,130))
 case 42:case 43:return solo({...ranged,speed:2.9},
  ring('声波',water,13,1.2,chain(id===42?2:3,66)),line('隐匿冲击',water,15,2.5,{gate:'mechanism'}))
 case 44:return solo({...ranged,speed:1.3},
  shot('水泡',water,16,2.8,{active:113}),pulse('水泡炸裂',water,6),site('弱点投弹',water,3))
 case 45:case 46:return solo({...ranged,speed:1.1},
  shot('缓速水滴',water,16,2.7,{active:138}),site('水泡阵',water,3,chain(id===45?3:2,36)))
 case 47:return [
  actor('西多连科',1,{...slow,...keep,defeat:field('冰铳遗留·冰雾',ice,4.8,1.7,39,7)},[
   arc('冰铳喷射',ice,9,70,chain(5,22,{power:.5})),arc('铳托猛击',phys,3.6,125)]),
  actor('诺莫科诺夫',2,{...close,...keep,defeat:field('雷锤遗留·雷场',thunder,4.8,1.7,39,7)},[
   arc('雷锤横扫',thunder,4.8,157),charge('雷锤突进',thunder,11,2.6,remote),pulse('落锤',thunder,4.6,heavy)]),
  actor('瓦西里',3,{...ranged,...keep,near:5,far:11},[
   shot('火铳点射',fire,23,1.4,{active:48}),shot('火铳连发',fire,23,1.3,chain(3,52,{active:45,power:.8,gate:'shield'}))])]
 case 49:return solo(ranged,
  shot('彩弹',water,18,1.6,chain(2,66)),arc('近身击退',phys,3.5,126),site('冰霜喷罐',ice,2.4,{gate:'mechanism'}))
 case 50:return solo({...close,speed:4.8},
  arc('刃斩',fire,4,142),line('刃影突击',fire,13,1.9,chain(3,34,special)),charge('真身突刺',fire,9,2.5,remote))
 case 51:return solo({...beast,turn:306},
  charge('加速撞击',phys,13,3.8),arc('扫尾',phys,5.2,228),site('核心轰击',phys,3.2,{gate:'mechanism'}))
 case 52:return solo(ranged,
  site('冰弹',ice,2.2,chain(2,32)),site('冰霜轰炸',ice,2.9,chain(5,38,{...special,home:true})),
  pulse('蓄力爆炸',ice,10,{...heavy,home:true,hpBelow:60,priority:1,cooldown:672}))
 case 53:return solo({...beast,speed:2.8},
  arc('头槌',rock,4.4,122),ring('蓄力践踏',rock,13,2,{...special,...heavy}),charge('突进',phys,11,3.2,remote))
 case 54:{
  const common={...beast,far:3.3,restStage:scene?3:0}
  const ram=(label,warmup)=>charge(label,phys,11,2.5,{...special,stage:scene?2:0,windup:warmup,home:true,ram:true,cooldown:118,recovery:28,max:18})
  return [
   actor('战羊',1,common,[arc('顶撞',phys,3.6,100),ram('蛮骑突击',48)]),
   actor('铁爪',2,{...common,speed:3.2},[arc('爪击',phys,3.7,124),ram('铁爪扑击',56)])]
 }
 case 55:return solo(slow,
  shot('投石',rock,17,2.7),arc('挥击',phys,4.9,132),ring('地面冲击',rock,11,1.5,heavy))
 case 57:return solo(ranged,
  shot('钩索射击',phys,19,1.6),site('悬空齐射',grass,2.3,chain(4,32,special)),arc('防身挥击',phys,3.2,127))
 case 58:return solo(beast,
  arc('撕咬',phys,3.5,120),charge('蓄力三连撞',phys,11,2.7,chain(3,76,{...heavy,...special})))
 case 59:return solo({...close,speed:4},
  arc('挥砍',phys,4.3,132),line('闪光斩',phys,12,2.7,{...special,...heavy,lock:52}),
  charge('突进斩',phys,9,2.2,remote))
 case 60:return solo(guard,
  site('夜魂战士',grass,2.6,chain(3,32,special)),shot('草元素投射',grass,18,2.1),ring('庇护震荡',grass,12))
 case 61:return solo({...slow,speed:2},
  arc('水形扑击',water,5,143),shot('水造物',water,17,2.8,{...special,active:120}),pulse('水花迸发',water,5.7))
 case 62:return solo(close,
  arc('横斩',phys,3.8,135),line('强力斩击',phys,7,2.2,{...heavy,...special}),charge('追身斩',phys,8,2.1,remote))
 case 63:return solo({...ranged,near:2},
  shot('冰锥',ice,18,1.7),pulse('寒冰风暴',ice,12,chain(3,49,{...special,power:.7})),site('冰环',ice,2.7))
 case 64:return solo(guard,
  shot('敌灵身·冰弹',ice,19,2.3),site('敌灵身·冰爆',ice,2.8,chain(3,52)))
 case 65:return solo(guard,
  site('焚燃天火',fire,3.7,chain(3,45,{...special,...heavy})),line('火焰冲击',fire,16,2.5),
  pulse('近身喷发',fire,5.5))
 case 66:return solo(close,
  arc('重锤',rock,4.2,145),site('熔裂突刺',fire,2.7,special),charge('前冲砸击',rock,8.8,2.8,remote))
 case 67:return solo({...ranged,near:2.5},
  shot('连射',phys,18,1.3,chain(3,46,{active:41,power:.8})),shot('重弹',phys,18,1.9,{...special,active:53}))
 case 68:return solo(guard,
  site('落雷',thunder,2.8),ring('晶球雷波',thunder,13,1.4),line('电弧',thunder,17,2.6,{gate:'normal'}))
 case 73:return solo({...ranged,speed:1.6},
  shot('装甲射击',phys,20,1.5),shot('装甲连射',phys,20,1.4,chain(3,62,{...special,active:54,power:.72})))
 case 75:return solo({...close,speed:2.5},
  arc('石拳',rock,4.3,157),shot('火球投掷',fire,17,2.1),pulse('锅边震击',fire,5.2,{...special,...heavy}))
 case 76:return solo({...beast,speed:3.7},
  arc('爪击',grass,4.2,123),charge('活化猛冲',grass,10,2.8,{gate:'mechanism'}),site('孢子弹',grass,2.8))
 case 78:return solo({...slow,speed:2.3},
  site('跳跃落击',phys,2.8),pulse('膨胀冲击',phys,6.5,{...heavy,...special}),shot('虹色光弹',phys,17,2.6))
 case 80:return solo(slow,
  arc('重拳',thunder,4.8,139),line('巨大态·雷拳',thunder,13,4.2,{...heavy,...special}),pulse('雷震',thunder,6.2))
 case 81:return solo(ranged,
  site('流天箭雨',grass,2.6,chain(4,32)),line('根须穿刺',grass,14,2.5,{gate:'mechanism'}))
 case 82:return solo(guard,
  shot('连续红晶',phys,22,1.7,chain(3,73,{min:5,active:68})),pulse('根部挥击',grass,5.1))

 case 83:{
  // Match by identity before assigning slots. The guest list is re-ordered
  // when the leader changes. Unspawned guests have no clock.
  const order=['瓦尔瓦拉','斯塔夫罗金','维尔霍文斯基']
  return (scene?.units.map(u=>u.name)||order).map((n,i)=>{
   const who=order.indexOf(n)
   const style={...(who===2?ranged:close),restStage:scene?3:0,interrupt:90}
   if(who===0)return actor(n,i+1,style,[arc('快斩',phys,3.6,122),pulse('旋风斩',phys,4.6,chain(5,27,{...special,power:.65}))])
   if(who===1)return actor(n,i+1,style,[arc('挥击',phys,4.2,152),arc('三段连击',phys,5,161,chain(3,34,special))])
   return actor(n,i+1,style,[shot('水弹',water,19,2.3),site('佑助水炮',water,3,chain(2,48,special))])
  })
 }
 case 84:return solo({...slow,speed:1.1},
  arc('摆尾',phys,4.6,175),pulse('岩棘炸裂',rock,6.4,{...heavy,...special}),line('尖刺',rock,13,2.3))
 default:throw Error('敌人尚无行为预设')
 }
}
module.exports={training,forEncounter}
