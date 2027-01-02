'use strict'
// Only use signals inside a continuous field interval. A hit may come from a
// projectile or summon. For example, a die firing in the background is not Q.
const special={xiao:10000026,ganyu:10000037,hutao:10000046,zhongli:10000030,yelan:10000060,
  xianyun:10000093,shenhe:10000063,keqing:10000042,chongyun:10000036,qingping:10000144,
  pingmo:10000142,iansan:10000110,escoffier:10000112,faruzan:10000076}
const group=(rows,sec)=>rows.filter((h,i)=>!i||h[0]-rows[i-1][0]>sec)
const frame=t=>Math.round(t*60)
const bounded=(n,lo,hi)=>Math.max(lo,Math.min(hi,n))
function actions(record,report){
 const windows=report.windows, steps=[], evidence=[], notes=new Set()
 const {hits,abilities,triggers,dashes}=record
 const queued=[...dashes].sort((a,b)=>a-b)
 const pending=record.team.map(m=>[...(triggers[m.avatarId]||[])].sort((x,y)=>y[0]-x[0]))
 const last=new Map()
 let a=0,b=0
 const note=s=>notes.add(s)
 for(const [wi,w] of windows.entries()){
   const {slot,active,start,end}=w,id=record.team[slot].avatarId
   const inside=t=>t>=start&&(t<end||wi===windows.length-1&&t===end)
   const field=[],signals=[],queue=pending[slot]
   while(queue.length&&(queue.at(-1)[0]<end||wi===windows.length-1)){
     const signal=queue.pop()
     if(inside(signal[0]))signals.push(signal)
   }
   while(a<hits.length&&(hits[a][0]<end||wi===windows.length-1)){
     if(hits[a][1]===id&&inside(hits[a][0]))field.push(hits[a])
     a++
   }
   const rows=[],first=(re)=>field.find(h=>re.test(abilities[h[5]]))
   const emit=(t,key,reason,times=1,params='',inferred=false,impact=null)=>{
      if(times<1||!Number.isFinite(t))return
      rows.push({who:slot,key,times,params,zone:1,time:Math.max(start,t),reason,inferred,impact})
   }
   const at=kind=>signals.filter(s=>s[1].startsWith('Skill_'+kind+'_'))
   const skill=at('S'),burst=at('E'),normal=at('A')
   const span=end-start
   const S=key=>id===special[key]
   const skillRow=first(/_ElementalArt(?:_Other)?$|_ElementalArt_TriggerCollision|_Electrans_Click|_ElementalArt_Attack/)
   const previous=last.get(slot)||[]
   const inferRepeat=(key,sec)=>previous.some(r=>r.key===key&&start-r.time>=sec)
   const cast=(t,key,why,params='',uncertain=false)=>emit(t,key,why,1,params,uncertain)
   if(S('zhongli')){
     if(skill[0]||first(/Zhongli_RockShield/)||inferRepeat('skill',11))
       cast(skill[0]?.[0]??start,'skill','护盾、岩脊与切人段，推测长按','hold=1',true)
     if(burst[0])cast(burst[0][0],'burst','前台爆发标记')
   } else if(S('pingmo')){
     // Manifestations also use the E/Q icons. Require a fresh E hit, or an
     // early trigger in a sufficiently separated field window.
     const ownSkill=skillRow&&/Pingmo_ElementalArt/.test(abilities[skillRow[5]])
     const e=ownSkill?(skill.find(x=>x[0]<=skillRow[0])?.[0]??Math.max(start,skillRow[0]-.48)):
       (!previous.length&&skill[0]&&skill[0][0]<start+.75?skill[0][0]:null)
     if(e!=null)cast(e,'skill','战技命中或起手触发','',!skill.some(x=>x[0]===e))
     const q=burst.find(x=>e==null||x[0]>e+.08)
     if(q&&(!previous.length||inferRepeat('burst',14)||!previous.some(x=>x.key==='burst')))
       cast(q[0],'burst','前台爆发触发，显化可能共用标记','',true)
     else if(span>1.5&&inferRepeat('burst',15))cast(e==null?start+.15:e+.8,'burst','连续轮次与驻场时长推测，需核对','',true)
   } else if(S('xiao')){
     const q=burst[0]?.[0]??end
     const prep=group(field.filter(h=>h[0]<q&&h[4]==='Anemo'&&/Xiao_NormalAttack_DamageHandler/.test(abilities[h[5]])),.16)
     if(skill[0]||prep.length)emit(skill[0]?.[0]??start,'skill','爆发前风伤与战技触发，段数待核',bounded(prep.length,1,3),'',true)
     if(burst[0])cast(q,'burst','前台爆发标记')
     const falling=field.filter(h=>/Xiao_FallingAnthem/.test(abilities[h[5]]))
     for(let j=0;j<falling.length;j++){
       const first=falling[j],next=falling[j+1]
       const pair=next&&next[0]-first[0]<.45
       const impact=pair?falling[++j][0]:first[0]
       emit(impact-.93,'jump','按下落命中补跳跃',1,'',true,impact)
       cast(impact-.78,'high_plunge',pair?'同次下落有两段命中，推测碰撞和落地':'单段下落，按落地处理',pair?'collision=1':'',true)
     }
   } else if(S('xianyun')){
     if(skill[0]||skillRow)cast(skill[0]?.[0]??start,'skill','前台战技，连续踏步合并')
     const drop=first(/ExtraFallingAttack/)
     if(drop)cast(drop[0]-.25,'high_plunge','闲云战技后下落','',true)
     if(burst[0])cast(burst[0][0],'burst','前台爆发标记')
   } else if(S('ganyu')){
     if(burst[0])cast(burst[0][0],'burst','前台爆发标记')
     for(const s of group(skill,3))cast(s[0],'skill','前台冰莲标记')
     for(const h of group(field.filter(h=>/Ganyu_ShootArrow_Aiming/.test(abilities[h[5]])),.65))
       emit(h[0]-1.85,'aim','霜华矢与绽发归为一箭',1,'',true,h[0])
   } else if(S('hutao')){
     if(skill[0]||first(/CrimsonPlum/))cast(skill[0]?.[0]??start,'skill','战技与彼岸蝶舞接触','',!skill.length)
     if(burst[0])cast(burst[0][0],'burst','前台爆发标记')
     const groups=[]
     for(const h of field){
       const label=abilities[h[5]], time=h[0], prior=groups.at(-1)
       if(!h[2])continue
       if(/Hutao_ExtraAttack/.test(label)){
         if(prior&&!prior.c&&time-prior.end<=.55)prior.c=time
         else groups.push({t:time,end:time,n:0,c:time})
       }else if(/Hutao_NormalAttack|Dive_JellyfishBomb_Trigger/.test(label)&&['Pyro','Physical'].includes(h[4])){
         if(prior&&!prior.c&&time-prior.end<=.36&&prior.n<2){prior.end=time;prior.n++}
         else groups.push({t:time,end:time,n:1})
         if(/Jellyfish/.test(label))note('胡桃部分火伤的标识是 JellyfishBomb。按前台时序推断普攻，原标识保留在逐击表。')
       }
     }
     for(const [j,g]of groups.entries()){
       const next=groups[j+1]
       if(g.n)emit(g.t-.20,'attack','按相邻命中分组，未命中段不可见',g.n,'',true,g.t)
       if(g.c){
         cast(g.c-.05,'charge','血梅香重击创建标记','',true)
         if(!dashes.length)cast(g.c+.02,'dash','推测取消后摇，文件未记录这次冲刺','',true)
       }else if(next){
         const gap=bounded(frame(next.t-g.t)-(g.n===1?25:40),1,60)
         cast(g.end+.1,'walk','根据再次起手估计普攻重置','f='+(gap<=6?1:gap),true)
       }
     }
     if(!groups.length&&normal[0])cast(normal[0][0],'attack','只有普攻起点，段数待补','',true)
   } else {
     const e=skill[0]?.[0]
     if(S('keqing')){
       for(const s of group(skill,.42))cast(s[0],'skill','雷楔释放或再施放','',true)
     }else if(e!=null||skillRow){
       cast(e??start,'skill',e!=null?'前台战技标记':'按前台战技命中推测','',e==null)
     }else if(S('escoffier')&&inferRepeat('skill',13)&&span>=.45)
       cast(start,'skill','重复出场，推测重放战技','',true)
     if(burst[0])cast(burst[0][0],'burst','前台爆发标记')
     else if(S('shenhe')&&span>1.8&&inferRepeat('burst',15)&&first(/Shenhe_ElementalBurst/))
       cast(start+.8,'burst','前台爆发命中，核对施放时间','',true)
     if(S('chongyun')){
       const attacks=field.filter(h=>/Relic_CriticUpAgainstIceAndFro|Chongyun_NormalAttack/.test(abilities[h[5]])&&h[2])
       for(const t of group(attacks,.2))cast(t[0]-.35,'attack','按冰伤命中重建，可能混有被动','',true)
       if(!attacks.length)for(const t of normal)cast(t[0],'attack','普攻触发，段数不完整','',true)
     }else if(S('keqing')){
       for(const h of group(field.filter(h=>/Dive_JellyfishBomb_Trigger|Relic_DamageUpAgainstElectric/.test(abilities[h[5]])&&h[2]),.18))
         cast(h[0]-.18,'attack','连续雷伤合并同帧多段，普重顺序待核','',true)
       note('刻晴的雷伤、追击和重击标识有复用。仅估计前台出手，需核对普重顺序。')
     }else if(S('qingping')){
       for(const h of group(field.filter(h=>/Qingping_NormalAttackManager|Qingping_ExtraAttack/.test(abilities[h[5]])),.33))
         cast(h[0]-.22,/ExtraAttack/.test(abilities[h[5]])?'charge':'attack','由青枰普攻或额外攻击标记估计','',true)
     }else if(!S('yelan')&&!S('faruzan')){
       for(const t of group(normal,.18))cast(t[0],'attack','普攻触发，段数不完整','',true)
     }
   }
   while(b<queued.length&&(queued[b]<end||wi===windows.length-1)){const t=queued[b++];if(inside(t))cast(t,'dash','记录中的冲刺')}
   if(!rows.length){
     cast(start,'swap','仅能确认切人，后续动作待补','',true)
     note(active+'在 '+start+' 秒只有切人证据。')
   }
   rows.sort((x,y)=>x.time-y.time)
   last.set(slot,rows)
   for(const row of rows){
     const {time,reason,inferred,impact,...step}=row
     const prev=steps.at(-1)
     if(step.key==='attack'&&prev?.who===slot&&prev.key===step.key&&prev.times+step.times<=50){
        prev.times+=step.times;continue
     }
     steps.push(step);evidence.push({time:+time.toFixed(3),reason,inferred,impact})
   }
 }
 return {steps,evidence,notes:[...notes]}
}
module.exports={actions}
