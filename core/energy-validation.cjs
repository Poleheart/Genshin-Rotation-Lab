'use strict'
const {read,id}=require('./energy-evidence.cjs')
const {comparePair}=require('./energy-trials.cjs')
const round=n=>Math.round(n*100)/100

// "5 组种子，另验 8 组种子" allocates two disjoint populations.
// Never feed outcomes of the second pass back into the search.
function validationGoal(goal){
 const pattern=/(不要|不用|无需|不必|不)?\s*(?:另验|再验|另外复验|额外复验|追加复验|换种子复验)(?:证(?=\s*[+−\d零〇一二两三四五六七八九十-]))?\s*(?:([+−-]?\d+(?:\.\d+)?|[零〇一二两三四五六七八九十]+)\s*组(?:新)?(?:种子|样本|复测|对照)?|(?=$|[，。？！,!?]))/g
 let groups
 const selection=goal.replace(pattern,(_,no,n)=>{
  if(no)return ' '
  if(groups!=null)throw Error('请只指定一次额外复验组数。')
  const digit='〇一二三四五六七八九'
  if(!n)groups=8
  else if(/^\d+$/.test(n))groups=Number(n)
  else if(n==='两')groups=2
  else if(n.length===1&&digit.includes(n))groups=digit.indexOf(n)
  else if(/^十[一二三四五六七八九]?$/.test(n))groups=10+(n.length>1?digit.indexOf(n[1]):0)
  else groups=NaN
  return ' '
 })
 return {groups,selection}
}

function checkPair(base,after,scope,edits){
 const actors=new Set(edits.map(e=>e.actor))
 const pair=comparePair(base,after,scope,{actors,lower:true,verify:true},edits)
 let expected=0,before=0,actual=0,late=0,missing
 for(const i of actors)expected+=scope.planned[i]
 for(const [key,a] of base.bursts){
  if(!actors.has(a.actor)||!scope.selected(a)||!a.cast)continue
  before++
  const b=after.bursts.get(key)
  if(b?.cast&&b.start>a.start)late++
 }
 for(const b of after.bursts.values())if(actors.has(b.actor)&&scope.selected(b)&&b.cast)actual++
 // A baseline may already stop before the selected burst. Even if the
 // candidate also stops, that seed cannot certify the proposed reduction.
 if(before<expected){
  for(const x of scope.expected()){
   if(actors.has(x.actor)&&!base.bursts.get(id(x))?.cast){
    missing={step:x.index+1,cycle:x.cycle,repeat:x.repeat};break
   }
  }
 }
 const regression=!!(pair.risks.length||pair.newBlock||late||actual<before)
 const first=pair.firstRisk||pair.newBlock||missing||pair.first
 return {seed:base.seed,expected,before,actual,late,regression,baselineIncomplete:before!==expected,
  safe:!regression&&before===expected&&actual===expected,risks:pair.risks,first,
  baseDps:round(base.dps),trialDps:round(after.dps),deltaDps:pair.deltaDps}
}

function summarize(requested,changes,pairs){
 const tested=pairs.length,stable=pairs.filter(p=>p.safe).length
 return {requested,tested,changes,pairs,stable,passed:stable===requested,
  regressions:pairs.filter(p=>p.regression).length,
  incomplete:pairs.filter(p=>p.baselineIncomplete).length,
  lowerSamples:pairs.filter(p=>p.deltaDps<0).length,
  deltaDps:round(pairs.reduce((s,p)=>s+p.deltaDps,0)/tested),
  worstDelta:Math.min(...pairs.map(p=>p.deltaDps))}
}
function verify(ctx,scope,e){
 const {plan,options:o,run,progress}=ctx
 if(!e.lower)return
 const requested=o.validateEnergy
 const changes=e.team.filter(m=>m.points<0).map(({slot,points})=>({slot,points}))
 // Count both replays per new seed against the existing candidate cap.
 const left=Math.max(0,Math.floor((120-e.candidates*e.seeds.length)/2))
 const reason=!changes.length?'noCandidate':changes.length>1&&!e.joint?'notCombined':
  changes.length>1&&!e.joint.passed?'combinationFailed':!left?'budget':null
 if(!requested){
  if(!reason)e.verificationLimit=Math.min(16,left)
  return
 }
 if(reason){e.validation={requested,tested:0,passed:false,reason};return}
 const edits=changes.map(m=>({actor:m.slot-1,points:m.points}))
 const limit=Math.min(requested,left),pairs=[]
 for(let i=0;i<limit;i++){
  const fixedSeed=(plan.fixedSeed-1+(i+e.seeds.length)*104729)%4294967295+1
  const p={...plan,fixedSeed}
  progress({stage:'新种子核对原轴',done:i*2,limit:limit*2})
  const before=read(p,run(p),scope,fixedSeed)
  progress({stage:'新种子复验降档',done:i*2+1,limit:limit*2})
  const after=read(p,run(p,edits),scope,fixedSeed)
  pairs.push(checkPair(before,after,scope,edits))
 }
 e.validation=summarize(requested,changes,pairs)
}

function describe(v){
 if(!v.tested)return '未另验。'+({noCandidate:'没有已通过的降档。',budget:'本次 120 次额外模拟已用尽，或不够跑完一对。',
  notCombined:'多人的档位尚未一起试算。',combinationFailed:'多人同时下调未通过，保留原面板。'})[v.reason]
 const issue=v.pairs.find(p=>p.regression)||v.pairs.find(p=>p.baselineIncomplete)
 const when=issue?.first
 const reason=issue?.risks[0]||(issue?.baselineIncomplete?'原轴未完整施放':'出现新的阻塞')
 return '另验 '+v.tested+' 组，'+v.stable+' 组保住原轴。'+
  (v.tested<v.requested?'预算内未跑满 '+v.requested+' 组。':'')+
  (issue?'种子 '+issue.seed+(when?' 第 '+when.step+' 步'+(when.cycle>1?' 第 '+when.cycle+' 轮':''):'')+'，'+reason+'。':'')+
  (v.regressions?'有 '+v.regressions+' 组出现退步，暂不建议照搬降档。':'')+
  (v.incomplete?'有 '+v.incomplete+' 组原轴就没放全。':'')+
  (v.lowerSamples?v.lowerSamples+' 组 DPS 下降，最差 '+v.worstDelta+'。':'')
}
module.exports={validationGoal,verify,describe,checkPair,summarize}
