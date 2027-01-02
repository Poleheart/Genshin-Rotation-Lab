'use strict';
// Headless data adapter. No DOM, browser, remote JavaScript or networking.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),{spawnSync}=require('node:child_process');
const src=['data','ids','model','avatars','extras','roster','account','monsters','enemy-data','profiles','workshop','lexicon','terms','report'].map(x=>fs.readFileSync(path.join(__dirname,x+'.js'),'utf8')).join('\n');
const api=eval(src+'\n;({IDS,config,rotationScript,enemySlots,newAvatar,avatarMember,avatarPrograms,actorSlots,activeTrait,activateAvatars,equipmentItems,preset,member,step,buildRecord,enemies,profiles,rounds,chooseMonster,techniques,techniqueSteps,makeReport,chars,actorMeta,actorKind,rosterAliases,freshFilters,matchActor,cnSource,cnEvent,cnHitRx,cnAggregate,cnAction,cnTalent,cnFrameAction,cnEffect,stellarSourceName,cnMods,cnData,cnEle,cnAura,cnShield,cnParameter,cnTalentFull,cnExportEvent,cnFields,cnReaction,eventNames,problems,reactions,elements,stats,types,sets,isCircletSet,mains,parts,subKeys,maxMain,weapons,actions,validate})');
const {chars,cnAction,cnEffect,cnData}=api;
const elementTools=require('./element-rules.cjs');
const behaviorTools=require('./behavior.cjs')
function calibrationPlans(){
 // Keep the original preset indices stable. A minimal installation without
 // the example folder must still open, even with a partially edited plan.
 const result=[]
 for(const id of ['anastasya-glory','anastasya-mercy','danica-cleaner','danica-guard','danica-trial','anastasya-706k']){
   const file=path.join(__dirname,'../examples/7.3',id+'-plan.json')
   if(!fs.existsSync(file))continue
   try{
     const plan=JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''))
     api.validate(plan)
     result.push(plan)
   }catch(err){console.warn('无法载入校准排轴 '+id+' · '+err.message)}
 }
 return result
}
function parameterHint(key){
 if(key==='restart_gap')return api.cnParameter(key)+' restart_gap=0'
 if(key==='verdict2_hit')return api.cnParameter(key)+' verdict2_hit=31'
 // Contact frames are relative to the burst. A value of 1 would be an
 // invalid example for every icicle. Skipping is valid at either spacing.
 const ice=/^ice(\d+)$/.exec(key)
 if(ice)return api.cnParameter(key)+(+ice[1]>13?'（六命）':'')+' '+key+'=0'
 return api.cnParameter(key)+' '+key+'=1'
}
function catalog(){
 api.activateAvatars([])
 let {elements,types,stats,sets,mains,parts,subKeys,maxMain,weapons,actions,techniques,rounds}=api;
 let people=Object.entries(chars).map(([id,c])=>({id,name:c.name,el:c.el,type:c.type,info:api.actorMeta(id),alias:api.rosterAliases[id]||'',kind:api.actorKind(id),default:api.member(id),talents:[0,1,2].map(i=>api.cnTalentFull(id,i)),cons:Array.from({length:6},(_,i)=>api.cnTalent(id,i+8)),actions:Object.fromEntries(Object.keys(actions).filter(k=>k==='wait'||k==='swap'||k==='returnpos'||c.a.includes(k)).map(k=>[k,cnAction(id,k)])),params:Object.fromEntries(Object.entries(c.p).map(([k,v])=>[k,v.map(parameterHint)])),
   argumentKeys:Object.fromEntries(Object.entries(c.p).map(([k,v])=>[k,Object.fromEntries(v.map(key=>[key,api.cnParameter(key)]))]))}));
 const book=require('./enemy-actions.cjs')
 const monsters=api.enemies.map((e,i)=>({...e,...api.profiles[i],actors:book.forEncounter(i,e.name),modes:Object.fromEntries((i>=29?['W9']:api.profiles[i].w9?['N5','N6','W9']:['N5','N6']).map(mode=>{let p={};api.chooseMonster(p,i,mode);return [mode,p]}))}));
 return {elements,reactions:{...api.reactions,stellarswirl:'星扩散',stellarconduct:'星超导'},types,stats,sets,setStars:require('./rolls.cjs').setStars,mains,parts,subKeys,maxMain,weapons,actions,techniques,rounds,people,monsters,presets:[0,1,2,3,4,5,6].map(i=>api.preset(i)).concat(calibrationPlans())};
}
const seedRx=/^(?:dendro core |blueprint dendro core|bountiful core |nefer seeds? of deceit |hyperbloom triggered|burgeon triggered)/;
const ownAuraElements=['火','水','雷','冰','草'].map(el=>[el,'自身'+el+'元素附着量 U']);
function result(p,sample,out,manifest,series=false,survival=false,traceEnergy=false,damageTrial=false){
 const display=elementTools.view(api,p),{cnEvent,cnHitRx}=display
 const rawEnergy=traceEnergy?sample.logs:null
 const r=api.makeReport(p,out,sample),st=r.st,ids=r.team.map(c=>c.id),name=i=>chars[ids[i]]?.name||'系统';
 const bars=r.blocks.map(b=>[b.start,b.end,b.who,b.actionInfo||b.chargeInfo||cnAction(ids[b.who],b.key),b.actionShort||(b.chargeName==='幻戏'?'幻戏':(api.actions[b.key]?.[0]||'·')+(b.n>1?'×'+b.n:''))]);
 const details=(obj)=>obj.filter(([,v])=>v!=null&&v!=='').map(([k,v])=>k+'  '+v).join('\n');
 const ruleHits=[],coverage=Object.create(null),diagnostics=[];
 const declared=new Set([...(manifest?.steps||[]),...(manifest?.native||[])])
 const duck=p.monster?.id===9
 const instances=p.enemyBlueprint||duck?Object.create(null):null;
 const hits=r.hits.map((h,index)=>{let a=h.logs,i=h.char_index;
  if(instances&&a.phase_generation>0&&!instances[a.target])instances[a.target]={
    name:a.phase_name,role:a.phase_role,owner:a.phase_owner,slot:a.phase_slot,generation:a.phase_generation
  };
  const kind=a.duck_damage!=null?'duck':a.encounter_feedback?'feedback':a.display_damage!=null?'shield':''
  const extra=kind?{kind,display:a.display_damage??a.damage,slot:a.duck_slot,wave:a.duck_wave,x:a.contact_x,y:a.contact_y}:null
  if(duck&&!instances[a.target]){
   const slot=a.duck_slot||1
   instances[a.target]={name:slot>1?'冲鸭机关 '+(slot-1):'重拳出击鸭',role:slot>1?'机关':'首领',owner:slot>1?1:0,slot,generation:a.duck_wave||0}
  }
  const route=a.rule_trace?.kind||a.rule_path
  if(route){
   coverage[route]=(coverage[route]||0)+1
   const why=a.rule_trace?.error||a.rule_error
   if(why||route==='unsupported'||!declared.has(route)){
     diagnostics.push({index,frame:h.frame,kind:route,tag:a.rule_trace?.tagId??a['attack-tag'],name:cnEvent(r,h),reason:why||'未声明的攻击类别，保留原生结算'})
   }
   delete a.rule_path;delete a.rule_error
  }
  if(a.rule_trace){
   const record=a.rule_trace;delete a.rule_trace;
   ruleHits.push({...record,index,label:cnEvent(r,h),character:name(i)});
  }
  const row=[h.frame,i,a.encounter_feedback?h.msg:cnEvent(r,h),display.cnEle(a.ele,true),cnHitRx(h),a.crit,a.target,a.damage]
  if(damageTrial)return row
  row.push(details(cnData(h).concat(h.calc?cnData({logs:h.calc,phaseFormula:!!a.phase_role}):[],api.cnMods(ids[i],a))))
  if(extra)row.push(extra)
  return row
 });
 // Each raw event keeps its index for replay. A core can be changed by
 // another actor in the birth frame. Link by core key, never by clock alone.
 const coreBirths=new Map(),pickups=[]
 const {inputLog,markerLog}=require('./input-report.cjs')
 const defeats=new Map()
 // A private damage comparison only reads deaths from the display log.
 // Keep the complete raw events, including indices for action contacts.
 const events=(damageTrial?r.events.filter(l=>l.logs?.actor_fallen):r.events).map(l=>{
   if(l.logs?.actor_fallen){
     const i=l.char_index
     if(!defeats.has(i))defeats.set(i,'F'+l.frame+' '+name(i)+'倒下，复苏前将跳过该队员的动作。')
     return [l.frame,i,'角色',name(i)+' · 无法战斗','生命值归零。常规治疗无法复苏。']
   }
   if(l.logs?.revived_by!=null)return [l.frame,l.char_index,'角色',name(l.char_index)+' · 复苏','来源 '+name(l.logs.revived_by)+'　生命值 '+(+l.logs.hp).toFixed(2)]
  if(l.msg==='lab.input'&&l.logs?.input)return inputLog(l)
  if(l.msg==='lab.marker'&&l.logs?.marker)return markerLog(l)
  if(l.logs?.enemyAction)return behaviorTools.event(l,name,api.elements)
  if(l.logs?.element_step)return elementTools.describe(display,l.logs.element_step,name)
  let a=l.logs||{},seed=seedRx.test(l.msg),n=cnEvent(r,l),v=api.eventNames[l.event]||'其他';
  // Each pickup is logged once per party member. Only the active recipient
  // represents the pickup itself. Do not count energy restored four times.
  if(l.msg==='particle'&&a.is_active)pickups.push([l.frame,l.char_index,n.split('　')[0].split(' × ')[0],a.ele,a.count]);
  let ext=['damage','calc','snapshot','debug','icd','hitlag'].includes(l.event)?'':details(cnData(l));
  if(l.event==='damage')ext='目标 '+a.target+'　'+display.cnEle(a.ele,true)+'伤害 '+a.damage.toFixed(2)+'　'+cnHitRx(l);
  if(l.event==='damage'&&a.display_damage!=null){
   const target=a.duck_damage!=null?'机关 '+(a.duck_slot-1)+' · 承伤 ':'护盾吸收 '
   ext='目标 '+a.target+'　'+target+a.display_damage.toFixed(1)+'　计入本体 '+a.damage.toFixed(1)+'　'+cnHitRx(l)
  }
  if(l.event==='damage'&&a.encounter_feedback){n=l.msg;ext='目标 '+a.target+'　机制扣血 '+a.damage.toFixed(1)+'　按贡献分摊'}
  if(l.event==='enemy'&&p.monster?.id===16&&a.hp!=null){
   const bar=a.barrier_hp>0?'蓝盾 '+Math.round(a.barrier_hp)+'　待反噬 '+Math.round(a.pending_backlash||0):''
   return [l.frame,l.char_index,'怪物阶段',l.msg,[
    '目标 '+a.target+' · 首领 · 浪涛锚定者','生命 '+a.hp+'　豪胆 '+(+a.gauge.toFixed(2))+' / '+(a.courage_max||600),bar
   ].filter(Boolean).join('\n')]
  }
  if(l.event==='enemy'&&duck&&a.hp!=null){
   const slot=a.duck_slot??(a.target>1?2:1), main=slot===1
   return [l.frame,l.char_index,'怪物阶段',l.msg,[
    '目标 '+a.target+' · '+(main?'首领 · 重拳出击鸭':'机关 · 冲鸭机关 '+(slot-1)),
    '生命 '+a.hp+(a.duck_wave?'　第 '+a.duck_wave+' 波':'')+(a.active?(main?'　待处理 '+a.gauge+' 只':'　还需感电 '+a.gauge+' 次'):'')
   ].join('\n')]
  }
  if(l.event==='enemy'&&a.phase_role){
    const fmt=x=>+x.toFixed(3);
    return [l.frame,l.char_index,'怪物阶段',l.msg,[
      '目标 '+a.target+' · '+a.phase_role+' · '+a.monster,
      a.phase+'　生命值 '+fmt(a.hp)+'　护盾 '+fmt(a.gauge),
      a.phase_until>0?'无敌剩余 '+a.phase_until+' 帧':'',
      l.msg==='位置改变'||l.msg==='增援登场'?'位置 ('+fmt(a.x)+', '+fmt(a.y)+')':a.phase_value?'数值 '+fmt(a.phase_value):''
    ].filter(Boolean).join('\n')];
  }
  if(a.object_event){
    const amount=x=>a.object_unit==='percent'?+(100*x).toFixed(6)+'%':+x.toFixed(6);
    return [l.frame,l.char_index,'召唤物与领域',n,
    [a.object_group?(a.object_member!=null?'效果组 ':'互斥组 ')+a.object_group:'',a.object_instance?'实例 '+a.object_instance:'',
     a.object_member<0?'目标 '+(-1-a.object_member):a.object_member>0?'队员 '+a.object_member:'',
     a.object_group&&a.object_member!=null?amount(a.object_before??0)+' → '+amount(a.object_value??0):''].filter(Boolean).join('　')];
  }
  if(l.msg?.startsWith('蓝图命中 · '))return [l.frame,l.char_index,'蓝图命中',l.msg.slice('蓝图命中 · '.length),
    ['施放 '+a.cast,a.contact?'命中 #'+a.contact:'',a.parent?'源命中 #'+a.parent:'',a.target>=0?'目标 '+a.target:'',a.units?'元素量 '+a.units+' U':''].filter(Boolean).join('　')];
  if(seed){
    const row=[l.frame,l.char_index,'草种子',n,ext]
    if(l.msg==='dendro core spawned'&&a.core_id!=null)coreBirths.set(a.core_id,row)
    const destiny=l.msg==='bountiful core created'?'丰穰之核':
      l.msg==='nefer seed of deceit created'?'诳言之核'+(a.seed_id!=null?' #'+a.seed_id:''):''
    const origin=destiny&&coreBirths.get(a.core_id)
    if(origin&&origin[0]===l.frame){
      origin[3]+=' → '+destiny
      origin[4]=[origin[4].replace(/(^|\n)到期帧/,'$1初始到期帧'),'同帧转化为'+destiny,
        a.expiry==null?'':'转化后到期帧  '+a.expiry].filter(Boolean).join('\n')
    }
    return row
  }
  const dew=/^(nefer charge phase|(?:\d+ )?(?:verdant|moonridge) dew (?:consumed:|gained:|generation stopped|timer reset))/.test(l.msg);
  return [l.frame,l.char_index,dew?'草露与幻戏':/polestar field |^stellar vortex /i.test(l.msg)?'星烁反应':v,n,ext];
 });
 const mods=[],last=[];
 // Count frames, never applications. Replenishment, consumption, switching
 // and the end of the measured window are reflected in the sampled gauge.
 const behavior=behaviorTools.report(p,r.events)
 const collision=behavior.enemyActions?.some(a=>a.state==='成员碰撞')
 const selfAuraFrames=ids.map(()=>({}));
 const frames=damageTrial&&!p.monster?[]:r.frames.map((x,f)=>{
  const u=x.party.map((a,j)=>{
   if(f===0||a[14]!==r.frames[f-1].party[j][14]){
    last[j]=mods.length;mods.push(Object.entries(a[14]).map(([k,v])=>[a[16]?.[k]||cnEffect(ids[j],k),v]));
   }
   if(a[15])for(const [el,key] of ownAuraElements)if(a[15][key]>0){
    const sum=selfAuraFrames[j];sum[el]=(sum[el]||0)+1;
   }
   return a.slice(0,14).concat(last[j],a[15]||null,...(a[17]?[null,a[17]]:[]));
  });
  return [x.active,api.cnFrameAction(r,x)+(x.chargeReason?'（'+x.chargeReason+'）':''),x.since,x.stamina,x.swap,x.damage,x.total,u,x.targets.map(t=>[t[0],(t[1]||[]).map(display.cnAura).join('、'),...t.slice(2,6),t[6]?display.cnEle(t[6],true):'',...t.slice(7)]),x.shields.map(s=>[api.cnShield(s[0]),...s.slice(1)]),x.stellar,...(x.motion?.length?[x.motion]:[])];
 });
 const sources=ids.flatMap((id,i)=>Object.entries(st.source_dps[i]?.sources||{}).map(([k,v])=>[i,display.cnAggregate(r,i,k),v.mean,st.source_damage_instances[i]?.sources?.[k]?.mean||0])).sort((a,b)=>b[2]-a[2]);
 const energy=ids.map((id,i)=>[i,st.field_time[i].mean,st.end_stats[i].ending_energy?.mean||0,...['insufficient_energy','skill_cd','burst_cd','swap_cd','dash_cd','insufficient_stamina','action_interval'].map(k=>st.failed_actions[i][k]?.mean||0)]);
 // The log, timeline and this breakdown all refer to the same sampled run.
 const enemySample=p.enemyBlueprint?frames.at(-1)?.[8]?.map(t=>({
  ...(t[18]?.generation>0?{slot:t[18].slot,generation:t[18].generation,cumulativeBySlot:true}:{}),
  key:t[0],role:t[9],name:t[10],owner:t[15],hp:t[2],maxHP:t[12],state:t[4],shield:t[3],absorbed:t[16],damage:t[17]
 })):null;
 if(instances)for(const t of enemySample||[])if(!instances[t.key])instances[t.key]={name:t.name,role:t.role,owner:t.owner};
 const encounterInfo={}
 if(p.monster&&frames.length){
  const done=t=>t.length>0&&(duck?t[0][2]===0:t.every(row=>row[2]===0))
  const last=frames.at(-1)[8]
  if(done(last)){
   // Look backwards so a temporary KO (e.g. a reviving pair) is never
   // reported as the end of this encounter.
   let f=frames.length-1
   while(f>0&&done(frames[f-1][8]))f--
   encounterInfo.enemyDefeat={frame:f,seconds:f/60}
  }
  if(duck){
   encounterInfo.enemyInstances=instances
   const x=last[0]?.[18]
   if(x?.duck)encounterInfo.duckSample={direct:x.direct,feedback:x.feedback,childDamage:x.childDamage,waves:x.wave,live:x.live}
  }
 }
 let energyTrace
 if(traceEnergy){
  // makeReport removes telemetry rows. The pre-cast boundary still refers
  // to the original log, including the removed rows.
  energyTrace={decisions:r.flow.filter(x=>x.burst),events:[]}
  rawEnergy.forEach((e,index)=>{
   if(e.event==='energy')energyTrace.events.push({index,frame:e.frame,actor:e.char_index,
    type:e.msg,logs:e.logs,title:cnEvent(r,e).split('　')[0].split(' × ')[0]})
  })
 }
 return {...(energyTrace?{energyTrace}:{}),
  ...encounterInfo,...behavior,why:require('./why.cjs').explain(p,r,hits,events,display),...elementTools.report(p,r.events,sample.seed),...(survival?{survivalEvents:require('./encounter-survival.cjs').observations(r.events)}:{}),...(series?{series:require('./series.cjs').collect(r,display,ruleHits)}:{}),...(enemySample?{enemySample,enemyInstances:instances,...require(`./scenes.cjs`).summary(p,frames,r.duration)}:{}),...(p.rules&&p.rules.mode!=='native'?{ruleHits,ruleRun:{
    manifest,coverage,diagnostics,trace:!!p.rules.trace,
    hash:p.rules.package.hash,id:p.rules.package.source.id,revision:p.rules.package.source.revision,
    mode:p.rules.mode,steps:p.rules.steps,seed:sample.seed,batchSeed:p.fixedSeed??null,sample:p.fixedSeed?1:null,
    iterations:st.iterations,duration:p.duration,hitlag:p.hitlag,simulateDisplacement:p.simulateDisplacement!==false,targets:p.targets,engine:'gcsim '+(out.sim_version||out.simVersion||'local').slice(0,10)+(out.modified?' + 工作区':''),buildDate:out.build_date||out.buildDate
 }}:{}),ids,...(selfAuraFrames.some(v=>Object.keys(v).length)?{selfAuraFrames}:{}),dps:st.dps.mean,total:st.total_damage.mean,seconds:r.duration,iterations:st.iterations,teams:st.character_dps.map(c=>c.mean),frames,mods,bars,hits,events,sources,energy,pickups,warnings:[...defeats.values(),...Object.keys(st.warnings||{}).filter(k=>st.warnings[k]).map(k=>k==='target_overlap'&&collision?'敌人判定体曾重叠，本次样本包含成员碰撞。可在「敌人阶段」中搜索“成员碰撞”。':api.problems[k]||'动作受限')]};
}
function documentFor(p,debug){
 const items=api.equipmentItems(p,debug?.items)
 const avatars=api.avatarPrograms(p.team)
 const rules=p.rules&&p.rules.mode!=='native'?p.rules:null
 const enemy=require('./scenes.cjs').program(p)
 const behavior=behaviorTools.program(api,p)
 const elementRules=elementTools.isActive(p)?p.elementRules:null
 return {format:'genshin-rotation/blueprint-ir',version:1,items,...(avatars.length?{avatars}:{}),...(rules?{rules}:{}),...(elementRules?{elementRules}:{}),...(enemy?{enemy}:{}),...(behavior?{behavior}:{})}
}
function blueprintArgs(p,dir,doc=documentFor(p)){
 if(!doc.items.length&&!doc.avatars&&!doc.rules&&!doc.elementRules&&!doc.enemy&&!doc.behavior)return []
 const raw=JSON.stringify(doc)
 if(raw.includes('"inputId":')||raw.includes('"settingId":'))
   throw Error('蓝图的公开输入缺少绑定。请从角色工坊或模组管理器重新选用完整版本。')
 fs.writeFileSync(path.join(dir,'blueprints.json'),raw)
 return ['-blueprint','blueprints.json']
}
function ruleTools(request){
 const t=spawnSync(path.resolve(__dirname,'../engine/gcsim.exe'),['-lab-rules'],{
   encoding:'utf8',input:JSON.stringify(request),timeout:15000,maxBuffer:8388608,windowsHide:true})
 if(t.error)throw t.error
 if(t.status!==0)throw Error((t.stderr+t.stdout).replace(/^\d{4}\/\d+\/\d+ [0-9:]+ /,'').slice(0,1400))
 return JSON.parse(t.stdout)
}
// An internal call only. A plan, replay or JSON command can never opt into
// synthetic stats or request engine-internal event data.
const energyStudy=Symbol('energyStudy')
const damageStudy=Symbol('damageStudy')
function damageReplay(plan){
 // Only the fields consumed by the paired DPS analysis escape this call.
 // Partial panels must never be published as a desktop or MCP replay.
 const {dps,total,hits,why,events,sources,enemyDefeat,warnings}=
  execute({cmd:'run',plan,spatial:false,decisions:false,[damageStudy]:true})
 return {dps,total,hits,why,events,sources,enemyDefeat,warnings}
}
function energyReplay(plan,trial){
 const points=new Map()
 for(const row of trial==null?[]:Array.isArray(trial)?trial:[trial]){
  const member=plan.team[row?.actor]
  if(!member||!Number.isInteger(row.actor)||points.has(member)||!Number.isFinite(row.points)||Math.abs(row.points)>100)
   throw Error('充能试算幅度无效')
  points.set(member,row.points)
 }
 return execute({cmd:'run',plan,spatial:false,decisions:false,[energyStudy]:points})
}
function execute(q){
 if(q.cmd==='capabilities')return {format:'rotationlab/bridge',contract:1,version:'18B.1',runtime:process.versions.node,
  features:['enemy-encounter','interactive-feedback','normal-history','normal-forms','normal-targets','enemy-decisions','enemy-memory','enemy-targeting','enemy-strategy','enemy-poise','enemy-coordination','enemy-contact-windows','scene-defeat-particles','normal-restart'],
  commands:['catalog','run','debug','rules','replay','inventory','track','check','release-proof','enemy-behavior','artifact-stats','panel-calibrate','macro','macro-source','macro-probe','macro-compare','rotation-advice','lunaris']}
 if(q.cmd==='lunaris')return require('./lunaris.cjs').handle(api,execute,q)
 if(q.cmd==='rotation-advice')return require('./rotation-advice.cjs').main(q)
 if(q.cmd==='macro')return require('./action-macro.cjs').render(q.tape,q.options,q.save)
 if(q.cmd==='macro-compare')return require('./macro-compare.cjs').compare(execute,q)
 const probe=q.cmd==='macro-probe'?require('./macro-probe.cjs').setup(q.plan,q.tape,q.options):null
 if(probe)q={...q,plan:probe.plan,spatial:false,series:false,decisions:false}
 if(q.cmd==='macro-source'){
  if(q.plan?.custom)throw Error('自定义脚本无法逐步对应，请先切换到动作编辑器')
  if(q.report)return require('./action-macro.cjs').prepare(q.plan,q.report)
  q={...q,plan:{...q.plan,iterations:1},spatial:false,decisions:false}
 }
 if(q.cmd==='replay')return require('./replay.cjs').handle(api,execute,q)
 if(q.cmd==='inventory')return require('./inventory.cjs').handle(q)
 if(q.cmd==='rules')return ruleTools(q.request)
 if(q.cmd==='element-compare')return elementTools.compare(execute,q.plan)
 const debug=q.cmd==='debug'?require('./trace.cjs').setup(q.debug,q.plan):null
 const p=debug?.plan||q.plan;
 if(q.cmd==='enemy-behavior')return behaviorTools.preview(api,p??{})
 if(q.cmd==='scene')return require('./scenes.cjs').request(api,q);
 if(q.cmd==='track')return require('./interactive.cjs').compile(p);
 if(q.cmd==='newAvatar')return api.newAvatar(q.id,q.base);
 if(q.cmd==='avatarMember')return api.avatarMember(q.avatar);
 if(q.cmd==='catalog')return catalog();
 if(q.cmd==='artifact-stats')return require('./rolls.cjs').inspectPiece(q.piece,q.mod,api.stats);
 if(q.cmd==='panel-calibrate')return require('./optimizer.cjs').main(q);
 if(q.cmd==='mobile-character'){
  const {key,page,subtract}=q, meta=api.IDS.c[key], role=api.chars[key]
  if(!Array.isArray(meta)||!role)throw Error('请指定对应的原神角色。')
  if(!Array.isArray(page.talentLevels)||page.talentLevels.length!==3||!page.talentLevels.every(n=>Number.isInteger(n)&&n>=1&&n<=15))
   throw Error('请核对三项天赋等级。')
  const valid=(n,low,high)=>Number.isInteger(n)&&n>=low&&n<=high
  if(!valid(page.actived_constellation_num,0,6)||!valid(page.weapon?.affix_level,1,5)||!valid(page.level,1,100)||!valid(page.weapon.level,1,90))
   throw Error('请核对命之座、武器精炼与等级。')
  const weapon=Object.entries(api.IDS.w).find(([k,id])=>api.weapons[id]?.name===page.weapon.name&&api.weapons[id].type===role.type)
  if(!weapon)throw Error('武器未识别或与角色不匹配，请核对角色选择和武器名称。')
  const [id,depot,skills]=meta
  const row={id,depot,name:role.name,element:role.el,level:page.level,actived_constellation_num:page.actived_constellation_num,
   weapon:{id:+weapon[0],name:page.weapon.name,level:page.weapon.level,affix_level:page.weapon.affix_level},
   skills:skills.map((id,i)=>[id,page.talentLevels[i]]),relics:page.relics}
  const record=api.buildRecord(row,false,!!subtract)
  if(record.c?.id!==key||record.count!==row.relics.length||record.notes.some(n=>/未识别|未知套装|缺少/.test(n)))
   throw Error('角色或装备字段存在未识别项，本次未加入。')
  return {row,record}
 }
 if(q.cmd==='import')return q.rows.map(x=>{try{return api.buildRecord(x,q.enka,q.subtract)}catch{return {unknown:x.name||'未识别'}}});
 if(q.cmd==='tech')return api.techniqueSteps(p,q.index);
 if(q.cmd==='manifest'||q.cmd==='check'){
  api.validate(p)
  if(p.interactive)require('./interactive.cjs').compile(p)
  const document=documentFor(p)
  if(q.cmd==='manifest')return ruleTools({op:'manifest',document})
  if(document.rules||document.elementRules||document.items.length||document.avatars||document.enemy||document.behavior)ruleTools({op:'manifest',document})
  return true
 }
 if(q.cmd==='release-proof'&&(!Number.isSafeInteger(p.fixedSeed)||p.iterations!==1))throw Error('发布对照需要固定种子和一次样本')
 if(q.cmd==='config')return api.config(p);
 const {workers,env}=require('./compute.cjs').budget(p?.iterations)
 const conf=api.config(p,probe?.actions,q[energyStudy],workers);
 const portable=debug||q.cmd==='release-proof'?api.config(p):null
 const doc=documentFor(p,debug)
 if(q.decisions===false&&doc.behavior?.mode==='auto')doc.behavior.omitDecisions=true
 const manifest=doc.rules?ruleTools({op:'manifest',document:doc}):null
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'rotation-native-'));
 try{
  fs.writeFileSync(path.join(dir,'config.txt'),conf);
  const args=['-c','config.txt',...(p.interactive?.enabled!==false&&p.interactive?['-lab-track']:[]),...(p.fixedSeed!=null?['-lab-seed',String(p.fixedSeed)]:[]),'-out','stats.json','-sample','sample.json',...blueprintArgs(p,dir,doc)];
  if(debug){
   fs.writeFileSync(path.join(dir,'query.json'),JSON.stringify(debug.query))
   args.push('-lab-trace','query.json')
  }
  const invoke=flags=>spawnSync(path.resolve(__dirname,'../engine/gcsim.exe'),flags,{cwd:dir,env,encoding:'utf8',timeout:150000,windowsHide:true,maxBuffer:8388608})
  let spatial=q.spatial===true
  const compact=q[damageStudy]&&!p.enemyBlueprint&&!p.interactive
  let run=invoke(spatial?[...args,'-lab-spatial','spatial.json']:compact?[...args,'-lab-damage-trial']:args)
  // A source build of the desktop may be running alongside the 06 engine.
  // Only retry an explicit flag-parse failure, before simulation starts.
  if(spatial&&!run.error&&run.status===2&&/^flag provided but not defined: -lab-spatial\r?$/m.test(run.stderr)){
   spatial=false
   run=invoke(args)
  }
  if(compact&&!run.error&&run.status===2&&/^flag provided but not defined: -lab-damage-trial\r?$/m.test(run.stderr))run=invoke(args)
  if(run.error)throw run.error;
  if(run.status!==0||!fs.existsSync(path.join(dir,'sample.json'))){
   const details=(run.stderr+run.stdout).trim().slice(0,850)
   if(/unknown field "defeatParticles"/.test(details))throw Error('本关卡含击破产球，请更新模拟引擎后重试。')
   if(/unknown field "(?:poiseLimit|poiseDelay|poiseRegen|poiseBreak|armorFrames)"/.test(details))throw Error('本方案含敌人韧性或霸体设置，请更新模拟引擎后重试。')
   if(/unknown field "command"/.test(details))throw Error('本方案含敌人协同出招，请更新模拟引擎后重试。')
   if(/unknown field "(?:contactFrames|continuousCharge|haltOnHit)"/.test(details))throw Error('本方案含敌人连续突进或连击倍率，请更新模拟引擎后重试。')
   if(/unknown field "strategy"/.test(details))throw Error('本方案含敌人选招策略，请更新模拟引擎后重试。')
   if(/unknown field "(?:sightMargin|moveMargin|reacquireFrames|targetLeader)"/.test(details))throw Error('本方案含敌人追击或协同选敌设置，请更新模拟引擎后重试。')
   if(/unknown field "(?:streakLimit|streakFrames|focusFrames|restFrames)"/.test(details))throw Error('本方案含招式记忆，请更新模拟引擎后重试。')
   const reason=run.signal?'进程信号 '+run.signal:run.status!==0?'引擎退出码 '+run.status:'引擎没有生成单次样本'
   throw Error('模拟失败（'+reason+'）。\n'+(details||'引擎没有输出错误信息。'))
  }
  const read=k=>JSON.parse(fs.readFileSync(path.join(dir,k+'.json'),'utf8'));
  const sample=read('sample'),out=read('stats'),raw=sample.logs
  const report=result(p,sample,out,manifest,q.series===true,q.survival===true,energyStudy in q,compact)
  if(p.lunaris?.version===1&&report.frames.length)report.lunarisHealth=require('./lunaris-hp.cjs').health(p,chars,report)
  if(q.workerInfo===true)report.simulationWorkers=out.simulator_settings?.number_of_workers
  const choices=path.join(dir,'sample.json.decisions')
  if(fs.existsSync(choices)){
   const rows=JSON.parse(fs.readFileSync(choices,'utf8'))
   if(!Array.isArray(rows)||rows.length>2049)throw Error('敌人选招明细格式不正确，请使用与工作台相同版本的引擎')
   report.enemyDecisions=rows
   if(rows.at(-1)?.state==='记录上限')report.warnings.push('选招说明已达上限，后续省略明细，实际战斗继续结算。')
  }
  const victories=path.join(dir,'sample.json.encounter')
  if(p.monster&&fs.existsSync(victories)){
   const summary=JSON.parse(fs.readFileSync(victories,'utf8'))
   if(summary.samples!==p.iterations||!Number.isInteger(summary.defeats)||summary.defeats<0||summary.defeats>summary.samples||
      summary.defeats>0&&!(Number.isFinite(summary.median)&&summary.median>=0&&Number.isFinite(summary.mean)))throw Error('击破统计与本次模拟不符')
   report.enemyBatch=summary
  }
  const interactive=p.interactive?.enabled!==false&&p.interactive
  if(interactive||p.enemyBlueprint?.program?.scene)report.markers=raw.filter(e=>e.msg==='lab.marker').map(e=>e.logs.marker)
  if(interactive){
   const file=path.join(dir,'sample.json.inputs')
   if(fs.existsSync(file)){
    const batch=JSON.parse(fs.readFileSync(file,'utf8'))
    if(batch.samples!==p.iterations)throw Error('输入统计的样本数与本次模拟不符')
    report.inputBatch=batch
   }else report.warnings.push('当前引擎没有返回整批输入统计，请更新同一版本的 engine/gcsim.exe')
   report.inputs=raw.filter(e=>e.msg==='lab.input').map(e=>e.logs.input)
   if(!report.inputBatch&&p.steps.length&&!report.inputs.length&&p.steps[0].at<report.frames.length-1)throw Error('请更新支持交互排轴的引擎')
  }
  if(probe)return require('./macro-probe.cjs').finish(probe,report)
  if(q.cmd==='macro-source')return require('./action-macro.cjs').prepare(p,report)
  if(q.cmd==='release-proof')return require('./release-proof.cjs').proof(p,doc,portable,report,sample)
  if(q.spatial===true&&!spatial){
   report.spatialWarning='当前引擎不支持二维战场，请更新同一版本的 engine/gcsim.exe'
   report.warnings.push(report.spatialWarning)
  }
  if(spatial){
   const scene=read('spatial')
   // Never associate geometry by an approximate frame/name match. Multiple
   // colocated attacks can land on the same target in the same frame.
   if(scene.version!==1||scene.seed!==String(sample.seed)||scene.end!==report.frames.length-1)
     throw Error('二维战场和战斗时间轴的样本不一致')
   const display=elementTools.view(api,p)
   for(const a of scene.attacks){
    let first
    for(const test of a.checks||[]){
     if(!test.hit)continue
     const hit=report.hits[test.hit-1]
     if(!hit||hit[0]!==a.f||hit[6]!==test.key)throw Error('二维战场的逐击编号与伤害记录不一致 · F'+a.f)
     first??=hit
    }
    if(!a.hostile)a.name=first?.[2]||api.cnSource(report.ids[a.actor],a.name)
    a.element=first?.[3]||display.cnEle(a.element,true)
   }
   report.spatial=scene
  }
  if(debug)return require('./trace.cjs').attach(report,sample,raw,out,doc,debug,JSON.parse(fs.readFileSync(path.join(dir,'sample.json.trace'),'utf8')),portable)
  return report;
 }finally{fs.rmSync(dir,{recursive:true,force:true})}
}
module.exports={api,execute,blueprintArgs,ruleTools,energyReplay,damageReplay};
// The desktop can consume the replay while the engine host is still
// formatting it. Keep one JSON value per frame; JSON string escaping
// guarantees that even embedded line breaks are unambiguous. The public
// bridge protocol and sandboxed MCP requests keep their single JSON object.
async function output(){
 const request=JSON.parse(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,''))
 const report=execute(request)
 if(process.argv[2]!=='--desktop-replay'||request.cmd!=='run'||!Array.isArray(report.frames)){
  process.stdout.write(JSON.stringify(report))
  return
 }
 const {once}=require('node:events')
 const frames=report.frames
 if(!process.stdout.write(JSON.stringify({...report,frames:frames.length})+'\n'))await once(process.stdout,'drain')
 for(let i=0;i<frames.length;i+=128){
  const block=frames.slice(i,i+128).map(row=>JSON.stringify(row)).join('\n')+'\n'
  if(!process.stdout.write(block))await once(process.stdout,'drain')
 }
}
if(require.main===module)output().catch(e=>{process.stderr.write(e.message);process.exitCode=1})
