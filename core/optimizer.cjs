'use strict';
const fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {spawnSync}=require('node:child_process');
const {api,blueprintArgs}=require('./bridge.cjs');
const elementTools=require('./element-rules.cjs');
const {actionMetrics,derived,frameValue,hitTags,motionLabel,stellarLabels,stellarRow}=require('./measure.cjs');
const {space,levels}=require('./rolls.cjs');
const ruleMetrics=require('./rule-observations.cjs');
const assert=(ok,m)=>{if(!ok)throw Error(m)};
const fixed=(s,min,max)=>Number.isInteger(s)&&s>=min&&s<=max;
const at=(obj,path)=>path.reduce((v,k)=>v!=null&&Object.hasOwn(v,k)?v[k]:undefined,obj);
const mean=a=>a.reduce((v,w)=>v+w,0)/a.length;
function evaluate(p,goals,n,seed,dir){
 const {workers,env}=require('./compute.cjs').budget(n)
 const config=api.config({...p,iterations:n},undefined,undefined,workers);
 const frames=[...new Set(goals.filter(g=>g.kind==='frame').map(g=>g.frame))];
 const hits=goals.some(g=>g.kind==='hit');
 const ruleTrace=!!p.rules&&p.rules.mode!=='native'&&goals.some(g=>g.kind==='frame'&&(g.path?g.path[1]==='rules':p.rules.trace||g.inspectRules));
 const elementSteps=elementTools.isActive(p)&&goals.some(g=>g.kind==='frame'&&(!g.path||g.path[1]==='elementRules'));
 fs.writeFileSync(path.join(dir,'case.txt'),config);
 const run=spawnSync(path.resolve(__dirname,'../engine/gcsim.exe'),['-c','case.txt','-lab-eval',...(p.interactive?.enabled!==false&&p.interactive?['-lab-track']:[]),...blueprintArgs(p,dir)],{
   cwd:dir,env,windowsHide:true,encoding:'utf8',timeout:180000,maxBuffer:256*1024*1024,input:JSON.stringify({seed,frames,hits,elementSteps,ruleTrace})});
 if(run.error)throw run.error;
 assert(run.status===0,'模拟失败，检查动作和参数。\n'+(run.stderr+run.stdout).slice(0,420));
 const out=JSON.parse(run.stdout);
 assert(out.samples?.length===n,'模拟返回的样本数量与请求不符。');
 const display=hits?elementTools.view(api,p):api;
 for(const trace of out.samples){
  for(const f of frames)assert(trace.frames[f],'该次模拟未产生 F'+f+'，请检查模拟时长。');
  for(const f of frames){
   const row=trace.frames[f];
   if(row[9]?.length)row[9]=row[9].map(stellarRow);
   row.push(derived(f,row[4],row[7],row[8]));
  }
  if(elementSteps)for(const v of trace.elementSteps||[])elementTools.write(trace.frames[v.frame].at(-1),v);
  if(ruleTrace)for(const v of trace.rules||[])ruleMetrics.write(trace.frames[v.frame]?.at(-1),v);
  if(hits)for(const h of trace.hits||[])h.push(...hitTags(display,p,h));
 }
 return out;
}
function metric(out,g,strict=false){
 if(g.kind==='stat'||g.kind==='frame'){
  const objs=g.kind==='stat'?[out.stats]:out.samples.map(s=>s.frames[g.frame]);
  const vals=objs.map(o=>g.kind==='frame'?frameValue(o,g.path):at(o,g.path));
  const missing=vals.every(v=>v==null);
  const label=g.label||g.path.join('.');
  assert(!strict||g.optional||(strict==='all'?vals.every(v=>v!=null):!missing),'当前排轴没有可用数据　'+label);
  assert(vals.every(v=>v==null||Number.isFinite(v)),label+' 不是数值。');
  // A resource, source or shield that is absent at a given frame contributes zero.
  return mean(vals.map(v=>v??0));
 }
 return mean(out.samples.map(s=>{
  let total=0,count=0,peak=0,crit=0,first=null,last=null;
  const hits=s.hits||[];
  if(g.clock==='contact'&&hits.length)assert(s.contacts?.length===hits.length,'当前引擎缺少命中帧记录。');
  for(let i=0;i<hits.length;i++){
   const h=hits[i],frame=g.clock==='contact'?s.contacts[i]:h[0],slot=s.targetSlots?.[i]??h[5];
   if(frame<g.from||frame>g.to||g.who>=0&&h[1]!==g.who||g.target>0&&g.target!==slot)continue;
   if(g.filter&&![h[14],h[15],h[16],h[2]].some(x=>x?.includes(g.filter)))continue;
   const v=h[g.index??6];total+=v;peak=Math.max(peak,v);count++;if(h[4])crit++;
   if(first==null||frame<first)first=frame;if(last==null||frame>last)last=frame;
  }
  assert(strict!=='all'||count||g.optional||g.op==='count'||g.op==='crit','指定条件未找到命中　'+(g.label||g.filter||g.op));
  if(strict==='all'&&!count&&g.optional)return 0;
  return {sum:total,count,peak,crit,avg:count?total/count:0,first:first??g.to+1,last:last??g.to+1}[g.op];
 }));
}
function validateGoal(g,p){
 assert(['max','min','target','ge','le'].includes(g.mode)&&Number.isFinite(g.weight)&&g.weight>0&&Number.isFinite(g.value),'请检查目标方向、目标值及权重。');
 const end=Math.floor(p.duration*60);
 if(g.kind==='stat'||g.kind==='frame'){
  assert(Array.isArray(g.path)&&g.path.length>0&&g.path.every(k=>typeof k==='string'||Number.isInteger(k)),'目标字段无效。');
  if(g.kind==='frame')assert(fixed(g.frame,0,end),'目标帧应在 F0 至 F'+end+' 内。');
 }else{
  assert(g.clock==null||['contact','settled'].includes(g.clock),'逐击时间须选择命中帧或结算帧。');
  assert(g.kind==='hit'&&['sum','count','peak','crit','avg','first','last'].includes(g.op)&&[6,10,11,12,13].includes(g.index??6),'逐击指标无效。');
  assert(fixed(g.who,-1,p.team.length-1)&&fixed(g.target,0,api.enemySlots(p))&&fixed(g.from,0,end)&&fixed(g.to,g.from,end),'请检查角色、敌人和命中帧区间。');
 }
}
function rate(goals,base,vals){
 let score=0,loss=0,weights=0;
 const utility=[];
 for(const [i,g] of goals.entries()){
  const val=vals[i],b=base[i],v=g.value;
  assert(Number.isFinite(val)&&Number.isFinite(b),'目标没有返回有限数值。');
  if(g.mode==='ge'||g.mode==='le'){
   const gap=g.mode==='ge'?v-val:val-v;
   if(gap>1e-12*Math.max(1,Math.abs(v)))loss+=gap/Math.max(1,Math.abs(v),Math.abs(b))*g.weight;
   continue;
  }
  const u=g.mode==='target'?(Math.abs(b-v)-Math.abs(val-v))/Math.max(1,Math.abs(b-v)):
   (g.mode==='max'?1:-1)*(val-b)/Math.max(1,Math.abs(b));
  score+=g.weight*u;weights+=g.weight;utility.push(u);
 }
 return {vals,score:score/(weights||1),loss,utility};
}
const compare=(a,b)=>a.loss-b.loss||b.score-a.score||a.cost-b.cost;
function rank(pool){
 pool.sort(compare);
 for(const a of pool)a.pareto=a.loss===0&&!pool.some(b=>b.loss===0&&b.utility.every((x,i)=>x>=a.utility[i])&&b.utility.some((x,i)=>x>a.utility[i]));
}
function fields(root){
 const list=[];
 function flatten(obj,p){
  if(Number.isFinite(obj))list.push(p);
  else if(obj&&typeof obj==='object')for(const k of Object.keys(obj))flatten(obj[k],p.concat(Array.isArray(obj)?Number(k):k));
 }
 flatten(root,[]);return list;
}
function metricNames(plan,stats,frames){
 const names={iterations:'模拟次数',duration:'时长',dps:'全队秒伤',hps:'每秒治疗量',total_damage:'累计伤害',
  failed_actions:'等待时间（秒）',element_dps:'各元素秒伤',target_dps:'分目标秒伤',character_dps:'角色秒伤',
  dps_by_element:'角色元素秒伤',dps_by_target:'角色分目标秒伤',source_dps:'伤害来源秒伤',
  source_damage_instances:'伤害次数',damage_buckets:'区间伤害',cumu_damage_contrib:'累计伤害贡献',
  cumu_damage:'累计伤害',shields:'护盾',field_time:'站场时间',total_source_energy:'元素能量来源',
  source_reactions:'元素反应',character_actions:'角色动作',target_aura_uptime:'元素附着时间',
  end_stats:'结束状态',ending_energy:'结束时元素能量',mean:'平均值',min:'最小值',max:'最大值',sd:'标准差',
  q1:'下四分位数',q2:'中位数',q3:'上四分位数',histogram:'分布',insufficient_energy:'能量不足',
  insufficient_stamina:'体力不足',skill_cd:'元素战技冷却',burst_cd:'元素爆发冷却',swap_cd:'切换角色冷却',dash_cd:'冲刺冷却',insufficient_dew:'草露不足',action_interval:'动作间隔'};
 const perActor=new Set(['character_dps','failed_actions','dps_by_element','dps_by_target','source_dps',
  'source_damage_instances','field_time','total_source_energy','source_reactions','character_actions','end_stats']);
 const aliases=stats.map(p=>{
  const id=perActor.has(p[0])?plan.team[p[1]]?.id:null;
  const skill=id&&p[2]==='sources'&&typeof p[3]==='string'&&p[0].startsWith('source_d')?api.cnSource(id,p[3]):'';
  return [api.chars[id]?.name,skill,...p.map(x=>Object.hasOwn(names,x)?names[x]:'')].filter(Boolean).join(' · ');
 });
 const display=elementTools.view(api,plan);
 const frameNames=frames.map(([i,j,k,name,...rest])=>{
  if((i===10||i===11)&&j==='rules')return ruleMetrics.label(display,plan,k,name,...rest);
  if((i===10||i===11)&&j==='elementRules'){
   const row=elementTools.label(display,plan,k,name,...rest);
   return [display.chars[plan.team[+k]?.id]?.name,row.group,row.name,row.unit].filter(Boolean).join(' · ');
  }
  if(i===6&&k===14)return api.cnEffect(plan.team[j].id,name);
  if(i===7&&k===19&&actionMetrics[name])return '敌人 '+(j+1)+' · 行动 · '+actionMetrics[name].join(' · ');
  if(i===7&&plan.enemyBlueprint?.program?.scene){
   const entry=require('./scenes.cjs').labels(plan.enemyBlueprint.program.scene,j,[k,name,...rest])
   return entry.group+' · '+entry.label
  }
  if(i===7&&plan.enemyBlueprint)return (j<plan.targets?'首领 ':'增援 ')+(j+1)+' · '+(['编号','附着','剩余生命值','护盾剩余吸收量','阶段','无敌剩余帧','免疫','阶段编号','累计计量','类型','名称','在场','生命值上限','横坐标','纵坐标','所属目标','护盾累计吸收','累计扣血'][k]||'状态');
  if(i===7)return '敌人 '+(j+1)+' · '+(['编号','附着','剩余生命值','阶段计量','阶段','阶段剩余帧','免疫','阶段编号','累计计量'][k]||'状态');
  if(i===8)return '护盾 '+(j+1)+' · '+(['名称','剩余吸收量','到期帧','目标编号'][k]||'状态');
  if(i===9)return '星烁对象 '+(j+1)+' · '+(stellarLabels[k]||'状态');
  if(i===10&&typeof j==='number')return motionLabel(j,k);
  if(i===10||i===11)return j==='auras'?'敌人 '+k+' · '+display.cnEle(name,true)+'附着量 U':j==='shield'?'护盾剩余量合计':'当前动作经过帧';
  return ['前台角色编号','体力','切换角色冷却帧','','当前动作起始帧','累计伤害'][i]||'';
 });
 return {aliases,frameNames};
}
function search(q,progress,dir){
 if(q.cmd==='panel-calibrate')return require('./artifact-panel.cjs').calibrate(q,api,dir,evaluate,progress);
 if(['fit-catalog','fit-measure','fit'].includes(q.cmd))return require('./inversion.cjs').run(q,progress,dir,{evaluate,metric,validateGoal});
 const {plan,settings:s}=q;
 assert(q.cmd==null||['fields','bounds','optimize'].includes(q.cmd),'未知的优化请求。');
 assert(!s?.variables&&!q.variables&&!q.validation,'圣遗物优化只允许合法副词条。公开参数请使用「参数反演」。');
 api.validate(plan);
 if(q.cmd==='fields'){
  const frame=q.frame;
  assert(fixed(frame,0,Math.floor(plan.duration*60)),'目标帧超出范围。');
  const n=q.samples??2,seed=q.seed??1;
  assert(fixed(n,1,1000)&&fixed(seed,1,4294967295),'字段预览的样本数或种子无效。');
  const out=evaluate(plan,[{kind:'frame',frame,inspectRules:true}],n,seed,dir);
  const stats=fields(out.stats);
  const frames=[...new Map(out.samples.flatMap(s=>fields(s.frames[frame])).map(a=>[JSON.stringify(a),a])).values()];
  return {stats,frames,...metricNames(plan,stats,frames)};
 }
 const {goals,pieces,budget,samples,verify,seed}=s;

 assert(Array.isArray(pieces)&&pieces.length>0&&new Set(pieces.map(v=>v.who+':'+v.slot)).size===pieces.length,'请选择副词条，同一部位请合并设置。');
 assert(fixed(budget,1,5000)&&fixed(samples,1,1000)&&fixed(verify,samples,1000)&&fixed(seed,1,2147483647),'检查搜索数量、样本数、复核次数和随机种子。复核次数必须不低于初筛。');
 const spaces=pieces.map(s=>space(plan,s,api));
 if(q.cmd==='bounds')return spaces.map(x=>({...x.meta,ranges:x.ranges()}));
 assert(Array.isArray(goals)&&goals.length>0,'请添加目标。');
 goals.forEach(g=>validateGoal(g,plan));
 const size=spaces.reduce((n,v)=>n*BigInt(v.size),1n),limit=Number(size<BigInt(budget)?size:BigInt(budget));
 const exhaustive=size===BigInt(limit);
 let state=seed;
 const random=()=>((state=Math.imul(1664525,state)+1013904223>>>0)/4294967296);
 const seen=new Set(),pool=[];
 const measure=(patch,n,stageSeed)=>{
   const test=structuredClone(plan);
   for(const m of patch)test.team[m.who].pieces[m.slot].subs=m.subs;
   const out=evaluate(test,goals,n,stageSeed,dir);
   if(plan.interactive&&plan.interactive.enabled!==false)assert(out.inputBatch?.samples===n,'优化候选输入统计与样本数不符，请检查引擎版本。')
   return {vals:goals.map(g=>metric(out,g,patch.length===0)),inputBatch:out.inputBatch};
 };
 const meta=spaces.map(x=>x.meta);
 progress({stage:'基准',done:0,limit,size:String(size),meta});
 let baseline=measure([],samples,seed),base=baseline.vals;
 function indexCase(idx){
  return spaces.map(x=>{const part=Number(idx%BigInt(x.size));idx/=BigInt(x.size);return x.draw(part)});
 }
 let extreme=0;
 function trial(){
  if(!pool.length)return spaces.map(sp=>sp.draw(0,()=>0,[]));
  if(extreme<4){const focus=extreme++;return spaces.map(sp=>sp.draw(0,random,null,focus))}
  const parent=pool[Math.floor(random()*Math.min(5,pool.length))].patch;
  const local=pool.length>3&&random()<.75;
  const which=Math.floor(random()*spaces.length);
  return spaces.map((x,i)=>local&&which!==i&&random()>.18?parent[i]:x.draw(0,random,local?parent[i].subs:null));
 }
 let misses=0,walk=0n;
 while(pool.length<limit){
  let patch;
  if(exhaustive||misses>12){
   if(walk>=size)break;
   patch=indexCase(walk++);
  }else patch=trial();
  const key=JSON.stringify(patch.map(x=>x.subs));
  if(seen.has(key)){misses++;continue}
  seen.add(key);misses=0;
  let cost=0;
  for(const m of patch)m.subs.forEach(([k,v],i)=>{
    const [old,b]=plan.team[m.who].pieces[m.slot].subs[i];
    if(k!==old||v!==b)cost++;
  });
  const test=cost?measure(patch,samples,seed):baseline;
  pool.push({patch,cost,...(test.inputBatch?{inputBatch:test.inputBatch}:{}),...rate(goals,base,test.vals)});
  pool.sort(compare);
  progress({stage:'搜索',done:pool.length,limit,best:pool[0].vals,loss:pool[0].loss});
 }
 rank(pool);
 // Retain trade-offs as well as the weighted leaders for the independent check.
 let finalists=pool.slice(0,5);
 for(const x of pool)if(finalists.length<8&&x.pareto&&!finalists.includes(x))finalists.push(x);
 const evaluationSeed=verify>samples?seed+2147483648:seed;
 if(verify>samples){
  progress({stage:'复核',done:0,limit:finalists.length});
  const next=evaluationSeed;
  baseline=measure([],verify,next);base=baseline.vals;
  for(const [i,x] of finalists.entries()){
   const test=x.cost?measure(x.patch,verify,next):baseline;
   Object.assign(x,rate(goals,base,test.vals));
   if(test.inputBatch)x.inputBatch=test.inputBatch;
   progress({stage:'复核',done:i+1,limit:finalists.length});
  }
 }
 rank(finalists);
 return {base,...(baseline.inputBatch?{baseInputBatch:baseline.inputBatch}:{}),meta,finalists,size:String(size),count:pool.length,exhaustive,verify,evaluationSeed};
}
function main(q,progress=()=>{}){
 if(q.cmd==='rotation-advice')return require('./rotation-advice.cjs').main(q,progress)
 if(q.cmd==='levels')return q.plan.team.map(c=>c.pieces.map(p=>levels(p,c.equipment?.[p.set])));
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'rotation-opt-'));
 try{return search(q,progress,dir)}finally{fs.rmSync(dir,{recursive:true,force:true})}
}
module.exports={main,rate,metric,evaluate};
if(require.main===module){
 const emit=x=>process.stdout.write(JSON.stringify(x)+'\n');
 try{emit({result:main(JSON.parse(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,'')),emit)})}
 catch(e){process.stderr.write(e.message);process.exitCode=1}
}
