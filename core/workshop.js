'use strict';
const techniques=[
 ['neuvillette','转圈重击','E → 环扫重击','短轴起手，用 E 产球。按理想转向覆盖半径 15 米内的目标，保留各段间隔和独立命中判定。多目标时对比普通重击。','E spin'],
 ['neuvillette','仅转圈 · 已有水滴','环扫重击','全角度覆盖。仍需正常蓄力或吸收源水之滴。','spin'],
 ['neuvillette','定向重击对照','E → Z','使用原版矩形判定，适合与转圈重击对比。','E Z'],
 ['mavuika','双码头 / 双玛头','Q → ZSZSZZP','两次重击接冲刺取消，接两段循环重击和终结斩。此处 S 表示冲刺，P 表示终结斩。需要足够战意。','Q Z cdc Z cdc Z2 end'],
 ['mavuika','仅双码头 · 已骑乘','ZSZSZZP','需要在骑乘状态开始，冲刺按碰撞命中计算。','Z cdc Z cdc Z2 end'],
 ['mavuika','分段转圈','Q → C2D C3D C4','在两圈、三圈后分别冲刺，最后四圈自然收尾。','Q Z2 D Z3 D Z4'],
 ['hutao','重击跳取消','E → 6 × N1CJ','用跳跃取消后摇，保留体力开销。','E '+('A Z J '.repeat(6))],
 ['hutao','重击闪取消','E → 6 × N2CD','推荐一命，连续冲刺受冷却限制。','E '+('A2 Z D '.repeat(6))],
 ['raidenshogun','梦想一心连段','Q → 3 × N3C → N1C','爆发后接三轮普重和一次短普重。','Q A3 Z A3 Z A3 Z A Z'],
 ['xiao','下落穿插普重','Q → 3 × N1CJP','普重接跳跃、高空下落，按贴身擦伤计算。','Q '+('A Z J plunge '.repeat(3))],
 ['kaedeharakazuha','长按双扩散准备','长 E → 下落 → Q','需要在此前安排好目标附着和自身染色，实际扩散以日志为准。','hold plunge Q'],
 ['bennett','班香接球','班尼特 E → 香菱切入','切人帧数与产球时机均参与计算。','E funnel']
];
function techniqueSteps(p,i){
  const [id,,, ,seq]=techniques[i],j=p.team.findIndex(c=>c.id===id);
  if(j<0)throw Error('请先加入'+chars[id].name);
  return seq.trim().split(/\s+/).map(code=>{
    if(code==='funnel'){let k=p.team.findIndex(c=>c.id==='xiangling');if(k<0)throw Error('需要香菱在队内');return step(k,'swap')}
    const special={spin:['charge','spin=1'],cdc:['dash','charge_cancel=1'],end:['charge','final=1'],hold:['skill','hold=1'],plunge:['high_plunge','collision=1']};
    if(special[code])return step(j,special[code][0],1,special[code][1]);
    return step(j,Object.keys(actions).find(k=>actions[k][0]===code[0]),+code.slice(1)||1);
  });
}
function defaultMonster(i,difficulty='N6'){
 const e=enemies[i],db=profiles[i],world=i>=29;
 const mode=world||db.w9&&difficulty==='W9'?'W9':difficulty==='N5'?'N5':'N6';
 const hp=world?db.hp[0]:db[mode.toLowerCase()];
 const tuned={4:{gate:Math.round(.0885*hp)},11:{gate:Math.round(.45*hp),weak:70},21:{gate:Math.round(.045*hp)},71:{gate:Math.round(.06*hp)},23:{gate:Math.round(.225*hp)},2:{armor:150}};
 return {id:i,difficulty:mode,hp,targetHP:world?[...db.hp]:[hp],gate:e.gate,armor:e.armor,weak:e.weak,back:e.back,start:e.start,period:e.period,window:e.window,manual:e.manual,hurt:0,...tuned[i],...(i===9?duckSettings(mode,hp):{})};
}
function validateMonster(m){
  if(!m)return;
  if(m.targetHP&&(!Array.isArray(m.targetHP)||m.targetHP.length>(m.id===9?6:5)||m.targetHP.some(v=>!Number.isSafeInteger(v)||v<1||v>999999999)))throw Error('目标生命值无效');
  if(!Number.isInteger(m.id)||!enemies[m.id])throw Error('怪物编号无效');
  for(let [k,min,max] of [['hp',1,999999999],['gate',.1,99999999],['armor',-100,500],['weak',0,200],['back',0,500],['start',0,180],['period',.1,600],['window',.1,300],['hurt',0,999999]]){
    if(!Number.isFinite(m[k])||m[k]<min||m[k]>max)throw Error('怪物参数越界 · '+min+' ～ '+max);
  }
  if(typeof m.manual!=='string'||m.manual.length>390||m.manual.trim()&&!/^\s*\d+(\.\d+)?(\s*[,，]\s*\d+(\.\d+)?)*\s*$/.test(m.manual))throw Error('交互时间请用逗号分隔的秒数');
}
function monsterConfig(m,env={}){
  m=bossConfig(m);
  let e=enemies[m.id];
  return '#lab '+JSON.stringify({...env,Name:e.name,Phase:e.phase,Rule:e.rule,Mode:m.id>=29||profiles[m.id].w9&&m.difficulty==="W9"?"W9":m.difficulty==="N5"?"N5":"N6",HP:m.hp,TargetHP:m.targetHP,Gate:m.gate,Armor:m.armor/100,Weak:m.weak/100,Return:m.back/100,Hurt:m.hurt,Start:Math.round(m.start*60),Period:Math.round(m.period*60),Window:Math.round(m.window*60),Manual:m.manual.trim()?m.manual.split(/[,，]/).map(x=>Math.round(+x*60)).filter(v=>v>=0&&v<=maxPlanSeconds*60).sort((a,b)=>a-b):[]});
}
function chooseMonster(p,i,difficulty){
  delete p.enemyBlueprint;
  if(p.enemyBehavior?.graph)delete p.enemyBehavior.graph;
  delete p.dummyLayout;
  if(p.interactive)delete p.interactive.placement;
  if(i<0){delete p.monster;p.targets=1;p.res=10;p.overrides={};p.freeze=0;p.enemy=100;return}
  p.monster=defaultMonster(i,difficulty);p.targets=enemies[i].targets;p.res=10;p.enemy=p.monster.difficulty==="W9"?103:p.monster.difficulty==="N5"?105:110;
  const r=archetypes[i][2];p.freeze=100*(r.freeze||0);p.overrides={};
  for(let k in elements)if(r[k]!=null&&r[k]!==.1)p.overrides[k]=Math.round(100*r[k]);
  if([17,48].includes(i))p.overrides.physical=50;
  if(profiles[i].res&&(i<29||Object.keys(profiles[i].res).length))p.overrides=Object.fromEntries(Object.entries(profiles[i].res).filter(([,v])=>v!==10));
  if(i===17)p.overrides.electro=70;
  if(i===23)p.overrides.cryo=70;
  if(i===27)p.overrides.anemo=50;
  if(i===3)p.overrides.geo=70;
  if(i===14)p.overrides.anemo=p.overrides.electro=50;
  if(p.targets>1&&i!==9){p.radius=1;p.distance=1.6}
}
