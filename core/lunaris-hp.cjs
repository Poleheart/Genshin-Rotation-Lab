'use strict'
// A replay can have less HP than even zero substats allow in a live party.
// Only the importer creates this marker. It never travels with a library piece.
// No amounts, actor keys or expressions from the source run enter the config.
const identity=(m,chars)=>[chars[m.id].name.replace(/ · 7\.4 V[23]$/,''),chars[m.id].el]
function roster(team,chars){
  if(team.length!==4||team.filter(m=>chars[m.id].el==='hydro').length<2)return null
  return JSON.stringify(team.map(m=>JSON.stringify(identity(m,chars))).sort())
}
function build(m,chars){
  return JSON.stringify([identity(m,chars),m.level,m.cap,m.cons,m.weapon,m.wl,m.wcap,m.refine,m.wp,m.params,
    m.pieces.map(p=>[p.main,p.value,p.set,!!p.literalStats,p.subs])])
}
function bind(plan,chars,slots){
  const party=roster(plan.team,chars)
  if(party&&slots.length)plan.lunarisHp={party,builds:slots.map(i=>build(plan.team[i],chars))}
}
function active(plan,chars){
  const saved=plan.lunarisHp
  if(!saved||plan.lunaris?.version!==1||!Array.isArray(saved.builds)||saved.builds.length>4||
     !saved.party||saved.party!==roster(plan.team,chars))return []
  return plan.team.flatMap((m,i)=>saved.builds.includes(build(m,chars))?[i]:[])
}
// Report only changes visible in a whole-number health bar. The simulation
// retains its unrounded values (including the 50% trigger).
function health(plan,chars,{frames,events,hits}){
  const adjusted=active(plan,chars)
  const byFrame=new Map()
  const hpEffects=new Set()
  for(const hit of hits){
    const lines=hit[8]
    if(typeof lines!=='string'||!lines.includes('生命值上限'))continue
    for(const m of lines.matchAll(/^(.+?)  生命值上限 +[-+\d.]+%/gm))hpEffects.add(m[1])
  }
  for(const [f,i,kind,text] of events){
    const key=f*4+i
    if(i<0||i>3||!text)continue
    if(kind==='状态'&&hpEffects.has(text.split(/·生效|·结束|·移除/)[0]))byFrame.set(key,text.split('　')[0])
    else if((kind==='受击'||kind==='治疗')&&text.includes('生命值'))byFrame.set(key,text.split('　')[0])
  }
  return plan.team.map((_,i)=>{
    const changes=[]
    let count=0,previous,max,low=Infinity,high=-Infinity
    for(let f=0;f<frames.length;f++){
      const state=frames[f][7][i]
      const hp=Math.round(state[0]),cap=Math.round(state[1])
      if(hp===previous&&cap===max)continue
      low=Math.min(low,cap)
      high=Math.max(high,cap)
      const point={frame:f,hp,max:cap,delta:hp-(previous??hp),capDelta:cap-(max??cap),
        event:f===0?'开场':byFrame.get(f*4+i)||(frames[f][0]===i?frames[f][1]:'')}
      // A long attrition trial must not turn the overview into a frame dump.
      if(count<64)changes.push(point)
      else changes[63]=point
      count++
      previous=hp;max=cap
    }
    return {adjusted:adjusted.includes(i),changes,count,low,high,initial:[1,8,9,10,12,13,11].map(k=>frames[0][7][i][k])}
  })
}
module.exports={roster,bind,active,health}
