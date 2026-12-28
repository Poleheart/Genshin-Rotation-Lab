'use strict';
const eventNames={enemy:'怪物阶段',hurt:'受击',action:'动作',damage:'伤害',calc:'伤害计算',energy:'元素能量',warning:'提示',cooldown:'冷却',element:'元素附着',sim:'动作等待',status:'状态',shield:'护盾',heal:'治疗',player:'玩家',hitlag:'动作与命中停顿',weapon:'武器',artifact:'圣遗物',character:'角色',snapshot:'属性记录',icd:'元素附着冷却',user:'脚本',construct:'创造物',debug:'调试',pre_damage_mods:'伤害修正'};
const problems={insufficient_energy:'元素能量不足',insufficient_stamina:'体力不足',skill_cd:'元素战技冷却',burst_cd:'元素爆发冷却',dash_cd:'冲刺冷却',action_interval:'动作间隔',swap_cd:'切换角色冷却',target_overlap:'目标重叠',ignore_burst_energy:'忽略爆发能量'};
const rx=k=>cnReaction(k)||'—';
const round2=v=>Number(v.toFixed(2));
function makeReport(plan,out,sample){
  const frames=[],mods=[],logs=[],flow=[],misses=[];
  for(const l of sample.logs){
    if(l.msg!=='lab.frame'||l.event!=='debug'||!l.logs?.v){logs.push(l);continue}
    const [active,stamina,swap,state,since,total,party,targets,shields,stellar,motion]=l.logs.v;
    for(const action of l.logs.actions||[])flow.push({...action,frame:l.frame});
    for(const seq of l.logs.cancelled||[])flow.push({seq,frame:l.frame,state:l.logs.recasts?.includes(seq)?'recast':'cancelled'});
    for(const miss of l.logs.misses||[])misses.push({...miss,frame:l.frame});
    for(let j=0;j<party.length;j++){
      if(party[j][14])mods[j]=party[j][14];
      party[j][14]=mods[j]||{};
    }
    frames[l.frame]={active,stamina,swap,state,since,total,party,targets:targets||[],shields:shields||[],stellar:stellar||[],motion:motion||[],damage:0,events:[]};
  }
  sample.logs=logs;
  const st=out.statistics,team=out.character_details.map(x=>({id:x.name})),duration=st.duration.mean;
  const sourceTags=team.map(()=>new Map()),hits=[],blocks=[],events=[],buckets=Array.from({length:Math.ceil(duration*2)},()=>team.map(()=>0));
  const calc=new Map(),key=x=>[x.char_index,x.frame,x.logs.target,x.logs.abil,Math.round(x.logs.raw_hit??x.logs.damage)].join('|');
  for(let l of logs)if(l.event==='calc'){
    if(!calc.has(key(l)))calc.set(key(l),[]);
    calc.get(key(l)).push(l.logs);
  }
  let next=0;
  for(let l of logs){
    let a=l.logs||{},j=l.char_index,t=l.frame/60;
    if(l.event==='damage'){
      l.calc=calc.get(key(l))?.shift();hits.push(l);sourceTags[j]?.set(a.abil,a['attack-tag']);
      if(team[j]&&buckets[Math.floor(t*2)])buckets[Math.floor(t*2)][j]+=a.damage;
    }
    if(l.event==='action'&&a.action&&a.action!=='swap'&&team[j]){
      let prev=blocks.at(-1);
      if(prev)prev.end=Math.min(prev.end,l.frame);
      const anim=logs.slice(Math.max(0,next-10),next+3).find(x=>x.event==='hitlag'&&x.frame===l.frame&&x.char_index===j&&x.ended>l.frame);
      let end=Math.min(duration*60,anim?.ended??(l.frame+28));
      if(prev&&prev.key==='attack'&&prev.who===j&&a.action==='attack'&&l.frame-prev.end<=8){prev.n++;prev.end=end}
      else blocks.push({who:j,key:a.action,n:1,start:l.frame,end,idx:next,msg:l.msg});
    }
    if(frames[l.frame]){
      frames[l.frame].events.push(next);
      if(l.event==='damage')frames[l.frame].damage+=a.damage;
    }
    events.push(l);next++;
  }
  let reactionsAll={};
  for(let row of st.source_reactions||[])for(let [k,v] of Object.entries(row.sources||{}))reactionsAll[k]=(reactionsAll[k]||0)+v.mean;
  assignNeferCharges(team,events,blocks,frames);
  assignActionLabels(events,blocks,frames);
  return {flow,misses,plan,out,st,sample,team,duration,hits,events,buckets,blocks,reactionsAll,frames,sourceTags};
}
