'use strict';
// The plan contains a frozen executable definition. No file or account lookups
// during a simulation. Re-create the runtime catalog before each plan.
const actorId=/^labactor[0-9a-f]{32}$/;
const actorLevels=[1,20,40,50,60,70,80,90,95,100];
const actorRuntime=new Set();
function actorSlots(a){
 return [...Array.from({length:a.normals},(_,i)=>'attack'+(i+1)),'charge','low_plunge','high_plunge','skill','burst',...['dash','aim','walk','jump'].filter(k=>Object.hasOwn(a.moves??{},k))];
}
function newAvatar(id,base=''){
 const a={version:1,revision:1,id,base,name:'新角色',stars:5,el:'cryo',type:'CATALYST',asc:'cr',charges:1,energy:60,stamina:50,particleDelay:100,normals:3,
   passives:{},moves:{},curve:actorLevels.map((lv,i)=>[900+125*(lv-1),20+3*(lv-1),50+8*(lv-1),[0,0,0,4.8,9.6,9.6,14.4,19.2,19.2,19.2][i]])};
 if(base){
  if(!Object.hasOwn(chars,base)||actorRuntime.has(base))throw Error('原型角色无效');
  const c=chars[base];
  return {version:1,revision:1,id,base,name:c.name+' · 副本',stars:+actorMeta(base)[0],el:c.el,type:c.type,passives:{}};
 }
 for(const slot of actorSlots({...a,normals:6})){
  const n=slot.startsWith('attack')?+slot.at(-1):0,e=slot==='skill',q=slot==='burst';
  a.moves[slot]={name:n?'普通攻击·第'+n+'段':actions[slot][1],frames:n?30:q?90:60,hit:n?10:20,
    ratio:n?70+10*n:q?400:180,growth:n?5:10,element:a.el,units:1,cd:e?360:q?720:0,recovery:e?15:0};
 }
 return a;
}
function checkAvatar(a){
 const check=(x,s)=>{if(!x)throw Error('角色「'+(a?.name||'未命名')+'」'+s)};
 const valid=(x,lo,hi,int=false)=>Number.isFinite(x)&&x>=lo&&x<=hi&&(!int||Number.isInteger(x));
 const named=s=>typeof s==='string'&&s.trim().length>0&&s.length<=60&&!/[\x00-\x1f]/.test(s);
 check(a?.version===1&&valid(a.revision,1,2147483647,true),'版本不兼容，请恢复当前格式的角色包');
 check(typeof a.id==='string'&&actorId.test(a.id)&&named(a.name),'编号或名称无效');
 check(Object.hasOwn(types,a.type)&&Object.hasOwn(elements,a.el)&&a.el!=='physical'&&[4,5].includes(a.stars),'元素、星级或武器类型无效');
 const slots=new Set();
 if(a.traitSlots!==undefined){
  check(Array.isArray(a.traitSlots),'天赋与命之座列表无效');
  for(const s of a.traitSlots){
   check(s&&typeof s.id==='string'&&/^(innate|a1|a4|p[0-9a-f]{12}|c[1-6])$/.test(s.id)&&!slots.has(s.id),'天赋或命之座编号无效或重复');
   check(typeof s.name==='string'&&s.name.trim()&&[...s.name].length<=80&&!/[\x00-\x1f]/.test(s.name),'天赋或命之座名称无效');
   check(s.id.startsWith('c')?s.cons===+s.id[1]&&s.ascension===0:s.cons===0&&valid(s.ascension,0,6,true),'解锁条件无效 '+s.id);
   slots.add(s.id);
  }
 }
 const allowed=k=>a.traitSlots===undefined?/^(innate|a1|a4|c[1-6])$/.test(k):slots.has(k);
 for(const [k,s] of Object.entries(a.passives||{}))check(allowed(k)&&s?.id&&s.name&&!s.character&&!s.weapon,'天赋或命座节点组无效 '+k);
 for(const [k,groups] of Object.entries(a.traitGroups||{}))check(allowed(k)&&Array.isArray(groups),'天赋挂载列表无效 '+k);
 if(a.traits){
  check(!a.base,'原型副本不支持覆盖原生天赋');
  for(const [slot,s] of Object.entries(a.traits))check(allowed(slot)&&!a.passives?.[slot]&&s?.rules&&s?.variables&&!s.motion&&!s.timeline,slot+' 天赋图版本或入口无效');
 }
 if(a.poiseClass!==undefined)check(!a.base&&['','melee','ranged'].includes(a.poiseClass),'韧性类型须为近战、远程或跟随武器，原型角色不可覆盖');
 if(a.effectIdentity!==undefined)check(!a.base&&typeof a.effectIdentity==='string'&&
  (a.effectIdentity==='self'||a.effectIdentity===''||Object.hasOwn(chars,a.effectIdentity)&&!actorId.test(a.effectIdentity)),'效果判定身份须为内置角色或自身，原型角色不可覆盖');
 if(a.base){
  const src=Object.hasOwn(chars,a.base)&&!actorId.test(a.base)&&chars[a.base];
  check(src&&src.el===a.el&&src.type===a.type&&+actorMeta(a.base)[0]===a.stars,'原型丢失或类型不一致，请恢复原角色');
  return;
 }
 check(a.particleDelay===undefined||valid(a.particleDelay,0,36000,true),'微粒默认飞行时间须为 0 至 36000 帧的整数');
 check(a.baseEM===undefined||valid(a.baseEM,0,1e5),'基础元素精通应在 0 至 100000 之间');
 check(valid(a.normals,1,6,true)&&valid(a.energy,0,200)&&valid(a.charges,1,9,true)&&valid(a.stamina,0,240),'普攻段数、元素能量、战技次数或体力无效');
 check(['hp%','atk%','def%','em','cr','cd','er','heal','pyro%','cryo%','hydro%','electro%','dendro%','geo%','anemo%','phys%'].includes(a.asc)&&Array.isArray(a.curve)&&a.curve.length===actorLevels.length,'成长数据不完整');
 a.curve.forEach((r,i)=>check(Array.isArray(r)&&r.length===4&&r.every((v,j)=>valid(v,j===3?0:0.000001,1e7)),'等级 '+actorLevels[i]+' 的成长数值无效'));
 if(a.growth||a.promotion)check(['four','five'].includes(a.growth)&&Array.isArray(a.promotion)&&a.promotion.length===7&&a.promotion.every(r=>Array.isArray(r)&&r.length===3&&r.every(v=>valid(v,0,1e7))),'突破成长表无效')
 const shared=new Map()
 for(const slot of actorSlots(a)){
  const m=a.moves?.[slot];
  check(named(m?.name)&&Object.hasOwn(elements,m.element)&&valid(m.frames,2,3600,true)&&valid(m.hit,0,m.frames-1,true)&&
    valid(m.cd,0,36000,true)&&valid(m.ratio,0,1e6)&&valid(m.growth,0,1e6)&&valid(m.units,0,4)&&valid(m.recovery,0,200),slot+' 动作参数错误，命中帧应小于总帧数');
  if(m.graph!=null)check(Array.isArray(m.graph.rules)||Array.isArray(m.graph.timeline),slot+' 的已编译技能图缺失');
  if(slot==='dash'||slot==='aim'||slot==='walk'||slot==='jump')check(m.graph,slot+' 缺少技能蓝图，请重新挂载或解除挂载')
  if(m.graph?.motion?.inputs?.supportA!=null||m.graph?.motion?.inputs?.supportB!=null)check(slot==='attack1','协同攻击起始延迟仅从普通攻击第一段读取')
  if(m.graph?.motion?.inputs?.stamina!=null)check(slot==='charge'||slot==='dash','体力消耗仅可接入重击和冲刺动作')
  if(m.graph?.motion?.inputs?.defaultMove!=null)check(['dash','jump','walk'].includes(slot),'仅冲刺、行走和跳跃可以切回通用动作')
  if(m.graph?.motion?.inputs?.ignoreDashCD!=null)check(slot==='dash','连续冲刺冷却仅可接入冲刺动作')
  if(m.graph?.motion?.channel)check(slot==='charge','持续段数只能设置在重击图')
 }
 for(const [slot,g] of [...actorSlots(a).map(k=>[k,a.moves[k]?.graph]),...Object.entries(a.traits||{})]){
  if(g?.realm!=null){
   const d=g.realm;
   const key=s=>typeof s==='string'&&s!==''&&s.trim()===s&&!/[\x00-\x1f\x7f-\x9f]/.test(s)&&Buffer.byteLength(s,'utf8')<=160;
   check(slot==='burst','独占境界只能挂在元素爆发，当前为 '+slot);
   check(key(d.node)&&key(d.name)&&key(d.key)&&key(d.group)&&valid(d.duration,1,36000,true),'独占境界名称、槽位、互斥组或持续帧无效');
   if(d.resource||(d.cost??0)!==0){
    const v=g.variables?.find(v=>v.id===d.resource&&v.shared);
    check(v&&valid(d.cost,1,v.max,true),'境界「'+d.name+'」需使用已声明的角色共享变量，消耗量应为不超过上限的正整数');
   }
  }
  for(const v of g?.variables||[]){
   if(!v.shared)continue;
   const prev=shared.get(v.id);
   const label=slot+' 的共享变量「'+v.id+'」'
   check(!v.perCast&&valid(v.max,1,100000000,true)&&valid(v.initial??0,0,v.max,true),label+'需为整数，初值在 0 到上限之间，上限为 1 至 100000000，不能每次施放时重置');
   check(!prev||((prev.initial??0)===(v.initial??0)&&prev.max===v.max&&!!prev.real===!!v.real&&!!prev.hidden===!!v.hidden),label+'初值、上限、精度或显示设置不一致');
   shared.set(v.id,v);
  }
 }
}
// The engine prefixes contributions with the source party slot. A team buff
// is logged on the recipient, whose own talent list cannot name that effect.
let actorEffectSources=[];
function activateAvatars(team){
 actorEffectSources=team.map(m=>m.avatar||null);
 for(const id of actorRuntime)delete chars[id];
 actorRuntime.clear();
 for(const c of team){
  if(!c.avatar&&!actorId.test(c.id))continue;
  if(!c.avatar||c.avatar.id!==c.id)throw Error('自定义角色 '+c.id+' 缺少对应版本的定义，请重新选用角色');
  const a=c.avatar;checkAvatar(a);
  const src=a.base?chars[a.base]:{p:{},a:['attack','charge','skill','burst','low_plunge','high_plunge',...(a.moves?.aim?.graph?['aim']:[]),'dash','jump','walk']};
  chars[a.id]={...src,name:a.name,type:a.type,el:a.el,model:'自定义',avatar:a};
  actorRuntime.add(a.id);
 }
}
function avatarMember(a){
 activateAvatars([{id:a.id,avatar:a}]);
 return {...member(a.id),avatar:structuredClone(a)};
}
function boundActorGraph(a,slot,spec){
 const binding=a.publicInputs?.[slot];
 return binding?boundSpec({spec,inputs:binding.inputs}):spec;
}
function avatarPrograms(team){
 return team.filter(c=>c.avatar).map(c=>{
  const a=c.avatar;
  const {passives,moves,traitNames,traitGroups,publicInputs,...rest}=a;
  if(a.base)return rest;
  // Only resolved programs cross the engine boundary. Experiments use the
  // same binding path as a normal replay of the saved plan.
  if(rest.traits&&publicInputs)rest.traits=Object.fromEntries(Object.entries(rest.traits).map(([k,g])=>[k,boundActorGraph(a,k,g)]));
  return {...rest,moves:Object.fromEntries(actorSlots(a).map(k=>{
    const {argumentHints,...move}=moves[k];
    if(move.graph&&publicInputs)move.graph=boundActorGraph(a,k,move.graph);
    return [k,move];
  }))};
 });
}
function activeTrait(c,slot){
 const desc=c.avatar.traitSlots?.find(s=>s.id===slot),caps=[1,40,50,60,70,80,90];
 return desc?c.cap>=caps[desc.ascension]&&c.cons>=desc.cons:
   slot==='innate'||(slot==='a1'?c.cap>=40:slot==='a4'?c.cap>=70:c.cons>=+slot[1]);
}
function appendPassives(c,items,appendGroups){
 const a=c.avatar;
 const keys=[...new Set([...Object.keys(a.passives||{}),...Object.keys(a.traitGroups||{})])].sort((x,y)=>x.localeCompare(y));
 for(const slot of keys){
  if(!activeTrait(c,slot))continue;
  const spec=a.passives?.[slot];
  if(spec)items.push({kind:'modifier',who:c.id,spec:{...boundActorGraph(a,slot,spec),id:'actor_'+slot+'_'+spec.id}});
  if(a.traitGroups?.[slot]?.length)appendGroups(a.traitGroups[slot],'trait.'+slot,0,[],'trait.'+slot+'.');
 }
}
