'use strict'
// The table is a separate diagnostic clock. Do not use its increments to
// add commands, choose random seeds, tune damage multipliers or retime hits.
const MAX=1600
function read(rows,size){
 if(rows==null)return null
 if(!Array.isArray(rows)||!rows.length||rows.length>MAX||!Number.isInteger(size)||size<1||size>4)
  throw Error('请提供 1 至 1600 组木桩累计伤害')
 let last=-1
 for(const r of rows){
  if(!r||typeof r!=='object'||Object.keys(r).some(k=>!['firstMs','lastMs','values'].includes(k))||
   !Number.isSafeInteger(r.firstMs)||!Number.isSafeInteger(r.lastMs)||r.firstMs<=last||
   r.lastMs-r.firstMs<50||r.lastMs>10800000||!Array.isArray(r.values)||r.values.length!==size||
   r.values.some(x=>!Number.isSafeInteger(x)||x<0||x>999999999))
   throw Error('木桩伤害需按录像时间排列，逐人提供同一时段内的非负整数累计值')
  last=r.lastMs
 }
 return rows
}
const sum=xs=>xs.reduce((a,b)=>a+b,0)
const total=(observed,simulated)=>({observed,simulated,delta:simulated-observed,
 percent:observed?Math.round((simulated-observed)/observed*10000)/100:null})
function compare(rows,video,verified){
 const count=rows.length,first=rows[0],clock=video.timer,start=video.startMs
 const skip=(why,extra={})=>({count,compared:false,text:'木桩伤害未对照。'+why,...extra})
 if(clock?.issue)return skip('请先核对计时、暂停或剪辑。')
 if(!clock?.stop)return skip('未确认计时归零。请保留倒计时结束后的画面。')
 const end=clock.stop.ms
 // Use a single stable plateau across timeout, not the largest score.
 // A late hit, restart, or hidden final table makes the endpoint unsafe.
 const stop=rows.find(r=>r.firstMs<=end&&r.lastMs>=end)
 if(!stop||stop.lastMs-stop.firstMs<175)return skip('归零时四人的累计值没有同时稳定显示。')
 const observations=rows.filter(r=>r.firstMs<=end)
 if(observations.some((r,i)=>i&&r.values.some((v,j)=>v<observations[i-1].values[j])))
  return skip('读数中途下降，可能重置、遮挡或识别错误，建议缩短片段。')
 if(!sum(stop.values)||sum(first.values)||first.firstMs>start+600||first.lastMs<start-550||
   !Number.isInteger(start)||end<=start)return skip('开场零伤害或有效战斗区间不完整。')
 const observed=sum(stop.values),info={observed,values:stop.values,startMs:start,endMs:end}
 if(!verified||!Array.isArray(verified.hits))return skip('录像末尾累计 '+observed+'。请先完成无缓冲复算。',info)
 const frame=ms=>Math.max(0,Math.round((ms-start)*.06))
 const clockAligned=clock.battle?.applied&&clock.battle.duration===verified.duration&&
  Math.abs(end-start-verified.duration*1000)<=100
 const to=clockAligned?verified.duration*60:frame(end)
 if(to>verified.duration*60||to<=0)return skip('模拟时长没有覆盖归零时刻。',info)
 const size=stop.values.length
 const ledger=verified.hits.filter(h=>h[6]>0&&h[7]>0&&h[0]<=to).sort((a,b)=>a[0]-b[0])
 if(ledger.some(h=>!Number.isInteger(h[1])||h[1]<0||h[1]>=size||!Number.isFinite(h[7])))
  return skip('存在未归属的模拟伤害。',info)
 // Pick real, stable plateaus near 10-second boundaries. Missing plateaus
 // create a longer section. Do not interpolate an unseen scoreboard.
 const marks=[]
 const period=Math.max(10000,Math.ceil((end-start)/24000)*1000)
 const mid=r=>Math.round((r.firstMs+r.lastMs)/2)
 for(let t=start+period;t<end-period*.4;t+=period){
  const near=observations.filter(r=>r!==stop&&r!==first&&Math.abs(mid(r)-t)<=1250)
   .sort((a,b)=>Math.abs(mid(a)-t)-Math.abs(mid(b)-t))[0]
  if(near)marks.push({ms:mid(near),values:near.values})
 }
 marks.push({ms:end,values:stop.values})
 const segments=[],acc=Array(size).fill(0)
 let k=0,old=Array(size).fill(0),previous=first.values,fromMs=start
 for(const mark of marks){
  const f=mark.ms===end?to:frame(mark.ms)
  // Combat frames start at 1. At elapsed t compare the completed frames
  // of [0,t). Target 0 is self-damage (for example, a Bloom recoil).
  while(k<ledger.length&&ledger[k][0]<=f){
   const h=ledger[k++];acc[h[1]]+=h[7]
  }
  const now=acc.map(Math.round)
  const members=now.map((v,i)=>({slot:i+1,...total(mark.values[i]-previous[i],v-old[i])}))
  segments.push({fromMs,toMs:mark.ms,frame:f,...total(sum(mark.values)-sum(previous),sum(now)-sum(old)),members})
  old=now;previous=mark.values;fromMs=mark.ms
 }
 const members=old.map((v,i)=>({slot:i+1,...total(stop.values[i],v)}))
 const worst=members.reduce((a,b)=>Math.abs(a.delta)>=Math.abs(b.delta)?a:b)
 const index=segments.reduce((i,s,j)=>Math.abs(segments[i].delta)>=Math.abs(s.delta)?i:j,0)
 const model=total(observed,sum(old)),max=segments[index]
 const label=model.delta===0?'累计相同':(model.delta>0?'高':'低')+Math.abs(model.percent)+'%'
 const text='木桩累计 '+observed+'，模拟 '+model.simulated+'，'+label+'。'+(worst.delta===0?'各队员累计相同。':
  '差额最大的是 '+worst.slot+' 号位。')+(max.delta?'优先核对录像 '+(max.fromMs/1000).toFixed(2)+' 至 '+(max.toMs/1000).toFixed(2)+' 秒。':'')
 return {...info,...model,count,compared:true,frames:to,clockDeltaFrames:frame(end)-to,mode:verified.mode,members,segments,largestSlot:worst.slot,
  largestSegment:index+1,text,note:'与同一时间范围内对敌人的伤害比较。暴击、命中、接球、漏招和显示延迟都可能造成偏差，差额不能直接当成可提升伤害。'}
}
module.exports={read,compare}
