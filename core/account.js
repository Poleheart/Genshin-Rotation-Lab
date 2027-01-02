'use strict';
// Conversion is kept independent of UI and networking for regression tests.
const propKeys={
  HP:'hp',HP_PERCENT:'hp%',ATTACK:'atk',ATTACK_PERCENT:'atk%',DEFENSE:'def',DEFENSE_PERCENT:'def%',
  CRITICAL:'cr',CRITICAL_HURT:'cd',CHARGE_EFFICIENCY:'er',ELEMENT_MASTERY:'em',HEAL_ADD:'heal',
  PHYSICAL_ADD_HURT:'phys%',FIRE_ADD_HURT:'pyro%',WATER_ADD_HURT:'hydro%',ICE_ADD_HURT:'cryo%',
  ELEC_ADD_HURT:'electro%',GRASS_ADD_HURT:'dendro%',WIND_ADD_HURT:'anemo%',ROCK_ADD_HURT:'geo%'
};
const propNames={'生命值':'hp','生命值百分比':'hp%','攻击力':'atk','攻击力百分比':'atk%','防御力':'def','防御力百分比':'def%','元素精通':'em','暴击率':'cr','暴击伤害':'cd','治疗加成':'heal','元素充能效率':'er','物理伤害加成':'phys%'};
for(let [k,v] of Object.entries(elements))if(k!=='physical')propNames[v+'元素伤害加成']=k+'%';
const ascCaps=[20,40,50,60,70,80,90,95,100];
function ascCap(n,v){
  return Math.max(ascCaps.find(x=>x>=n)??100,ascCaps[v]||0);
}
function property([id,name='',value]){
  const str=String(value??'').replaceAll(',','').replaceAll('，','');
  let k=propNames[name.replace(/\s|%|％/g,'')]||propKeys[String(id).replace('FIGHT_PROP_','')]||
    ({2:'hp',3:'hp%',5:'atk',6:'atk%',8:'def',9:'def%',20:'cr',22:'cd',23:'er',26:'heal',28:'em',30:'phys%',40:'pyro%',41:'electro%',42:'hydro%',43:'dendro%',44:'anemo%',45:'geo%',46:'cryo%'})[id];
  if(['hp','atk','def'].includes(k)&&/[%％]/.test(str))k+='%';
  return [k,parseFloat(str)];
}
function enkaRow(x){
  let equips=x.equipList||[],w=equips.find(e=>e.weapon),relics=equips.filter(e=>e.reliquary);
  return {id:x.avatarId,depot:x.skillDepotId,level:+(x.propMap?.[4001]?.val??x.propMap?.[4001]?.ival),promote_level:+x.propMap?.[1002]?.ival||0,
    actived_constellation_num:x.talentIdList?.length||0,skills:Object.entries(x.skillLevelMap||{}).map(([k,v])=>[+k,v]),
    weapon:w?{id:w.itemId,level:w.weapon.level,promote_level:w.weapon.promoteLevel??0,affix_level:1+(Object.values(w.weapon.affixMap||{})[0]||0)}:{},
    relics:relics.map(({flat:f})=>({pos:1+['BRACER','NECKLACE','SHOES','RING','DRESS'].indexOf(f.equipType.replace('EQUIP_','')),
      set:f.setId||f.icon.match(/_(\d+)_/)?.[1],main:[f.reliquaryMainstat.mainPropId,'',f.reliquaryMainstat.statValue],
      subs:(f.reliquarySubstats||[]).map(v=>[v.appendPropId,'',v.statValue])}))};
}
// Keep only the display totals returned by the showcase. They are not base
// stats, and must never be added to the equipment used in a simulation.
function showcasePanel(props){
  if(!props)return null;
  const values=[2000,2001,2002,28,20,22,23].map(k=>props[k]);
  if(!values.every(Number.isFinite)||values[0]<=0||values[1]<=0||values[2]<=0)return null;
  const [hp,atk,def,em,cr,cd,er]=values;
  return {hp,atk,def,em,cr:cr*100,cd:cd*100,er:er*100};
}
function buildRecord(raw,showcase=false,subtract=false){
  let a=showcase?enkaRow(raw):raw;
  const el={fire:'pyro',electric:'electro',water:'hydro',wind:'anemo',grass:'dendro',rock:'geo',ice:'cryo'}[String(a.element).toLowerCase()]||String(a.element).toLowerCase();
  let matches=Object.keys(IDS.c).filter(k=>IDS.c[k][0]===+a.id);
  let id=matches.length===1?matches[0]:matches.find(k=>IDS.c[k][1]===+a.depot||chars[k].el===el)??Object.keys(chars).find(k=>chars[k].name===a.name);
  if(!id)return {unknown:a.name||'ID '+a.id};
  let c=member(id),notes=[],w=a.weapon||{};
  c.level=+a.level;c.cap=ascCap(c.level,a.promote_level);c.cons=Number(a.actived_constellation_num||0);
  if(a.promote_level==null&&ascCaps.includes(c.level)&&c.level<90)notes.push('核对突破上限');
  let weap=IDS.w[w.id]||Object.keys(weapons).find(k=>weapons[k].name===w.name);
  if(weap&&weapons[weap].type===chars[id].type){
    c.weapon=weap;c.wl=+w.level;c.wcap=ascCap(c.wl,w.promote_level);c.refine=+w.affix_level||1;
  }else notes.push('武器未识别，临时用西风系列');
  let [, ,skillIds,bonus]=IDS.c[id];
  if(matches.length>1)bonus=['pyro','hydro','dendro'].includes(chars[id].el)?[0,3,5]:[0,5,3];
  const found=new Map(a.skills.map(([k,v])=>[+k,+v]));
  let levels=skillIds.map(k=>found.get(k)),extra=!showcase&&(subtract||levels.some(n=>n>10));
  if(levels.some(n=>!n))notes.push('缺少的天赋设为 1 级');
  if(extra)notes.push('已扣除命座天赋加成');
  c.talents=levels.map((n,i)=>Math.max(1,Math.min(10,(n||1)-(extra&&bonus[i]&&c.cons>=bonus[i]?3:0))));
  c.pieces=c.pieces.map(a=>({...a,set:'',value:0,subs:Array.from({length:4},()=>['',0])}));
  let count=0;
  for(let art of a.relics){
    let i=parts.indexOf(art.position);if(i<0)i=art.pos-1;
    let set=IDS.s[art.set]||Object.keys(sets).find(k=>sets[k]===art.setName)||'';
    let [main,value]=property(art.main);
    if(!mains[i]?.includes(main)||!Number.isFinite(value)){notes.push('未识别的圣遗物已忽略');continue}
    if(!set)notes.push('未知套装按散件计算');
    let item=c.pieces[i];Object.assign(item,{main,value,set});count++;
    art.subs.slice(0,4).forEach((p,j)=>{
      let [key,v]=property(p);
      if(subKeys.includes(key)&&Number.isFinite(v))item.subs[j]=[key,v];
      else notes.push('部分副词条未识别');
    });
  }
  if(count<5)notes.push('空部位按零属性计算');
  const test=preset(3);test.team=[c];validate(test);
  const panel=showcase&&showcasePanel(raw.fightPropMap);
  return {c,notes:[...new Set(notes)],count,...(panel?{panel}:{})};
}
