'use strict'
// This clock is an independent warning channel. Do not fill missing
// seconds, speed-correct PTS, or assume missing OCR means normal speed.
const median=v=>{
 const s=[...v].sort((a,b)=>a-b),i=s.length>>1
 return Math.round((s[i]+s[s.length-1-i])/2)
}
function read(runs){
 if(runs==null)return null
 if(!Array.isArray(runs)||!runs.length||runs.length>1600)throw Error('请提供 1 至 1600 个倒计时读数区间')
 let prev=null,tick=null,started=false,reset=false,problem=null,streak=[],stop=null
 const periods=[]
 function caution(ms,why){
  if(!problem)problem={ms,why}
 }
 for(const r of runs){
  if(!r||typeof r!=='object'||Object.keys(r).some(k=>!['firstMs','lastMs','remaining'].includes(k))||
   ![r.firstMs,r.lastMs,r.remaining].every(Number.isSafeInteger)||r.firstMs<0||r.firstMs<=prev?.lastMs||
   r.lastMs-r.firstMs<50||r.lastMs>10800000||r.remaining<0||r.remaining>5999)
   throw Error('请按时间提交每个连续倒计时的起止毫秒及剩余秒数')
  if(!r.remaining){
   // A stable terminal zero can mark manual end or timeout. It cannot
   // identify a kill. An idle zero before combat is not a stop.
   if(prev?.remaining>0&&periods.length>=3&&r.firstMs-prev.lastMs<=450&&r.lastMs-r.firstMs>=250)
    stop={ms:r.firstMs,lastActiveMs:prev.lastMs,previous:prev.remaining}
   if(started)reset=true
   tick=null;streak=[];prev=r;continue
  }
  if(reset)caution(r.firstMs,'同一片段内计时器清零后重新开始')
  started=true
  const contiguous=prev?.remaining>0&&r.firstMs-prev.lastMs<=235
  const change=prev?.remaining-r.remaining
  if(contiguous&&change===1){
   const ms=Math.round((r.firstMs+prev.lastMs)/2)
   if(tick!=null){
    const duration=ms-tick
    periods.push(duration)
    streak.push(duration)
    if(streak.length>3)streak.shift()
    if(streak.length===3){
     const typical=median(streak)
     if(streak.every(v=>v<820)||streak.every(v=>v>1180)){
      const first=ms-streak.reduce((a,b)=>a+b,0)
      caution(first,'连续倒计时每秒约占 '+typical+' 毫秒，可能有变速')
     }
    }
   }
   tick=ms
  }else{
   if(contiguous&&change!==0)caution(r.firstMs,'倒计时不连续，可能有剪切、重置或误读')
   tick=null;streak=[]
  }
  if(r.lastMs-r.firstMs>2700)caution(r.firstMs,'倒计时长时间停留，请核对暂停或慢放')
  prev=r
 }
 const periodMs=periods.length?median(periods):null
 const status=problem?'需核对计时':periods.length<3?'连续读数不足':'已对照跳秒'
 const text=problem?(problem.ms/1000).toFixed(3)+' 秒附近'+problem.why+'。请选原速连续片段重扫。':
  periods.length<3?'连续跳秒不足，无法判断录像速度。':
  '对照 '+periods.length+' 个跳秒间隔，中位数 '+periodMs+' 毫秒。'
 if(problem||prev?.remaining)stop=null
 return {status,periodMs,count:periods.length,issue:problem,...(stop?{stop}:{}),
  text:text+(stop?'约 '+(stop.ms/1000).toFixed(3)+' 秒计时归零。':'')}
}
// Offer an opt-in cut only for a full countdown with a visible idle lead-in
// and a single candidate start. Do not throw away setup or input attempts.
function battle(runs,clock,rows){
 if(!clock?.stop||clock.issue||rows.some(r=>r.evidence==='input'&&r.status!=='已忽略'))return
 const i=runs.findIndex(r=>r.remaining>0)
 if(i<=0)return
 const {firstMs,remaining}=runs[i],endMs=clock.stop.ms
 const first=rows.find(r=>r.candidate)
 if(!first||first.key==='swap'||first.evidence==='estimate'||first.source!=='hud'||
    remaining<5||remaining>600||runs[i-1].lastMs<firstMs-500||runs[i-1].lastMs>=first.ms||
    Math.abs(first.ms-firstMs)>200||Math.abs(endMs-first.ms-remaining*1000)>100)return
 const startMs=first.ms
 if(rows.some(r=>r.ms<startMs&&r.status!=='已忽略'&&
   (r.evidence==='hit'||r.evidence==='damage'||r.evidence==='estimate'||r.evidence==='active'&&r.slot!==first.slot)))return
 const before=rows.filter(r=>r.ms<startMs&&r.status!=='已忽略').length
 const after=rows.filter(r=>r.ms>=endMs&&r.status!=='已忽略').length
 return {startMs,endMs,duration:remaining,before,after,applied:!before&&!after}
}
function wantsBattle(goal){
 const cut=/(?:只取|只看|仅取|仅看|仅还原|只还原|只分析|仅分析)(?:木桩)?(?:计时段|计时内|倒计时内)/
 const words=goal.replace(/\s+/g,'')
 return cut.test(words)&&!new RegExp('(?:不要|不用|无需|不必|别|不)'+cut.source).test(words)
}
module.exports={read,battle,wantsBattle}
