'use strict'
// Compile an observed action stream to finite, paired inputs. No OS access.
// The renderer receives neither a plan nor a string of executable commands.
const track=require('./interactive.cjs')
const audit=require('./macro-audit.cjs')
const check=(v,m)=>{if(!v)throw Error(m)}
const int=(v,a,b,name)=>{check(Number.isSafeInteger(v)&&v>=a&&v<=b,name+'须为 '+a+' 至 '+b+' 的整数');return v}
const own=(o,k)=>Object.prototype.hasOwnProperty.call(o,k)
const defaults={skill:'E',burst:'Q',attack:'MouseLeft',charge:'MouseLeft',aim:'MouseLeft',dash:'MouseRight',jump:'Space',plunge:'MouseLeft',walk:'W',swap1:'1',swap2:'2',swap3:'3',swap4:'4'}
const labels={skill:'元素战技',burst:'元素爆发',attack:'普通攻击',charge:'重击',aim:'瞄准射击',dash:'冲刺',jump:'跳跃',plunge:'下落攻击',walk:'步行',swap1:'切人 1',swap2:'切人 2',swap3:'切人 3',swap4:'切人 4'}
// Only parameters documented as frame counts may be treated as durations.
// Some characters encode charge level or a boolean in the very same field.
const holdCaps={aino:600,amber:36000,beidou:180,chevreuse:301,charlotte:809,jean:300,keqing:600,kinich:301,kirara:600,lanyan:610,lynette:150,nahida:300,navia:241,sayu:600,skirk:184,varka:60}
const extraHold=new Set(['aino','amber','charlotte','dahlia','gorou','keqing','kinich','navia','skirk','varka','yelan'])
const ms=f=>Math.round(f*1000/60)
const labelsFor=k=>k==='wait'?'等待':k==='returnpos'?'回位':k==='high_plunge'?'高空下落攻击':k==='low_plunge'?'低空下落攻击':labels[k]
const setting=(obj,key,def)=>obj!=null&&own(obj,key)?obj[key]:def
function actionKind(key,actor){
 if(key==='swap')return 'swap'+(actor+1)
 if(key==='low_plunge'||key==='high_plunge')return 'plunge'
 return key
}
function duration(s,row,member){
 const key=row.kind
 const args=Object.fromEntries((s.params||'').split(',').filter(Boolean).map(pair=>{const [k,v]=pair.split('=');return [k,Number(v)]}))
 const long=key==='charge'||key==='aim'||key==='skill'&&(args.hold>0||args.short_hold>0||args.hold_length>0||args.hold_ticks>0||args.hold_frames>0)
 if(row.auto||row.after)return {}
 if(member==='nefer'&&key==='charge'&&args.continue_hold===1)
  return {skip:'本步假设攻击键从前一招持续按住，无法据此推定按下与松开时刻。请手动核对'}
 if(key==='attack'&&args.restart_gap>0)return {notice:'本步假设第三枪后重起。只导出一次普攻，实际能否重起需核对录像'}
 if(key==='walk'){
  if(s.key==='returnpos'||args.return_origin||args.orbit)return {skip:'这段走位依赖场上位置，保留时间，请手动走位'}
  if(args.f>0)return {hold:ms(args.f),basis:'步行帧数',notice:'按前进键估算步行，方向请手动调整'}
  return {skip:'步行没有明确持续帧，保留时间，请手动走位'}
 }
 if(key==='wait')return {wait:true,frames:s.times}
 const manual=Number.isInteger(s.press)&&Number.isInteger(s.release)&&s.release>s.press
 if(manual)return {hold:ms(s.release-s.press),basis:'录制按住时长'}
 if(!long)return {notice:key==='plunge'?'只按攻击键，需要提前处于空中':args.special===1?'只按对应的动作键，特殊状态需要自行保持':undefined}
 const gesture=key==='charge'?'charge':key==='aim'?'aim':'hold'
 if(gesture==='hold'){
  if(member==='alyosha'){
   const f=args.hold_frames>0?Math.max(28,Math.min(600,args.hold_frames)):94
   return {hold:ms(f),basis:'战技松手帧',notice:'长按瞄准至第 '+f+' 帧，朝向需自行控制'}
  }
  let f=args.hold_frames||args.hold_length||(own(holdCaps,member)?Math.min(holdCaps[member],args.hold||0):0)
  if(member==='charlotte'&&args.short_hold>0)f=Math.min(80,args.short_hold)
  if(f>0){
   if(extraHold.has(member)){
    // An "extra aim" of one frame, for example, is still a long press.
    return {gesture,extra:ms(f),basis:'额外长按估算',notice:'额外延长 '+f+' 帧，基础长按时长请按设备校准'}
   }
   return {hold:ms(f),basis:'战技长按帧'}
  }
 }
 if(gesture==='charge'&&member==='sandrone'&&args.frames>0)
  return {hold:ms(args.frames),basis:'射线持续帧',notice:'按射线持续时间估算长按，瞄准方向需手动调整'}
 const notice=gesture==='aim'?'只按住攻击键，蓄力与瞄准需自行校准':gesture==='charge'?'按重击默认值估算，实际按住时长请校准':'长按档位没有对应时长，按长按默认值估算'
 return {gesture,notice}
}
// Only events attributed to this input count. Background ticks on the same
// frame and other actors' attacks are not evidence for its hit timing.
function marksByRequest(why){
 const byRequest=new Map()
 for(const c of why?.contacts||[]){
  if(c.kind!=='damage'||!Number.isSafeInteger(c.frame)||!(c.request>0))continue
  const key=c.actor+'-'+c.request
  const times=byRequest.get(key)||[]
  if(!times.length)byRequest.set(key,times)
  times.push(c.frame)
 }
 return a=>{
  const times=byRequest.get(a.actor+'-'+a.seq)
  if(!times||!Number.isInteger(a.start))return
  const f=[...new Set(times.filter(x=>x>=a.start))].sort((a,b)=>a-b)
  if(!f.length)return
  const sampled=f.length<=12?f:[...f.slice(0,11),f.at(-1)]
  return {frames:sampled.map(n=>n-a.start),count:f.length}
 }
}
function prepare(p,r){
 check(p&&Array.isArray(p.steps)&&p.steps.length,'请先在动作编辑器添加动作')
 check(!p.custom,'自定义脚本无法逐步对应。请切换到动作编辑器后再导出')
 const t=track.active(p),why=r?.why
 check(Array.isArray(why?.actions)&&(t||why.aligned),'这次施放与编辑器步骤未能逐一对应，请重新模拟')
 check(why.actions.length<=100000,'施放记录过多，请缩短模拟或减少循环次数')
 const initial=int(r.initial??r.frames?.[0]?.[0]??0,0,3,'初始队员'),end=int(why.end,0,36000,'结束帧')
 const marks=marksByRequest(why)
 const ids=new Map()
 if(t)track.compile(p,ids)
 const rows=[],missing=[],warnings=[],reps=new Map(),raw=[]
 const add=(a,index,cycle,repeat,auto,after)=>{
  const s=p.steps[index]
  check(s&&(a.key==='wait'||a.actor===s.who),'第 '+(index+1)+' 步的角色与出手记录不符，请重新模拟')
  const key=a.key,kind=actionKind(key,a.actor)
  check(auto?key==='swap':after?key==='dash':key===(s.key==='returnpos'?'walk':s.key),'第 '+(index+1)+' 步的动作与本次记录不同，请重新模拟')
  const zone=s.zone??1,place={index,cycle,repeat,zone,auto,after}
  if(a.state!=='executed'||!Number.isInteger(a.start)){
   missing.push({...place,message:a.reason||a.label||'该次未执行'});return
  }
  int(a.start,0,end,'施放帧')
  check(kind==='wait'||own(defaults,kind),'不支持的动作，请检查第 '+(index+1)+' 步')
  const label=auto?'自动切人':after?'重击后冲刺':labelsFor(s.key==='returnpos'?'returnpos':kind==='plunge'?s.key:kind)
  const title=a.motion??r.frames?.[a.start]?.[1]
  const stage=!auto&&key==='skill'&&typeof title==='string'&&title.includes('裁灭')?
   ['六命','一段','二段','三段'].find(s=>title.endsWith(s)):null
  const row={...place,actor:a.actor,kind,frame:a.start,label:stage?'裁灭 · '+stage:label,
   originKey:key,request:a.requested??a.start,ready:a.ready??a.start,hits:a.hits??0}
  const contact=marks(a)
  if(contact)row.contacts=contact
  if(stage)row.stage=stage
  if(key==='attack'&&typeof title==='string'&&title.includes('德戈梅诺')){
   const n=Number(title.match(/第([1-5])段/)?.[1])
   if(n)row.lance=n
  }
  if(key==='burst'&&typeof title==='string'&&title.includes('永夜将明'))row.glory=true
  if(!p.ignore&&kind==='burst'&&a.start>0){
   const prev=a.powerBefore??r.frames?.[a.start-1]?.[7]?.[a.actor]
   const at=a.powerOnPress??r.frames?.[a.start]?.[7]?.[a.actor]
   if(prev?.[3]>0&&prev[2]<prev[3]&&at?.[3]>0&&at[2]>=at[3])row.energyEdge=true
  }
  const d=duration(s,row,p.team[s.who]?.id)
  if(a.cancelled!=null){
   row.cancelled=a.cancelled
   if(a.interrupted)row.interrupted=true
   d.notice='F'+a.cancelled+' 动作中断'+(d.notice?'。'+d.notice:'')
  }
  raw.push({...row,...d})
 }
 const source=a=>{
  if(!t)return a
  const x=ids.get(a.id)
  check(x,'交互输入无法定位到动作行，请重新模拟')
  return x
 }
 for(const a of why.actions){
  const {index,cycle,repeat,auto=false,after=false}=source(a)
  add(a,index,cycle,repeat,auto,after)
  if(!auto&&!after)reps.set(index,1+(reps.get(index)||0))
 }
 if(t){
  for(const v of r.inputs||[])if(v.status==='swap'){
   const {index,cycle,repeat}=source(v)
   add({state:'executed',actor:v.who,key:'swap',start:v.frame},index,cycle,repeat,true,false)
  }
  const input=p.interactive
  if(['moves','targets','facing','turns','aims'].some(k=>input[k]?.length)||input.sweep&&input.sweep.mode!=='original')
   warnings.push('移动、朝向、锁定或扫动轨道只参与模拟，请自行控制走位和瞄准')
 }
 const gaps=[]
 p.steps.forEach((s,index)=>{
  const per=s.key==='wait'||s.key==='returnpos'?1:s.times,cycles=(s.zone??1)===1?p.cycles||1:1
  const got=reps.get(index)||0
  if(got<per*cycles)gaps.push({index,zone:s.zone??1,per,cycles,got})
 })
 raw.sort((a,b)=>a.frame-b.frame||Number(b.auto)-Number(a.auto))
 let active=initial
 for(const [i,a] of raw.entries()){
  // Skill graphs end the running animation on a legal early follow-up.
  // Keep the cancellation on record, but distinguish a deliberate link
  // from losing the committed hit or a forced interruption.
  const next=raw[i+1]
  if((a.lance||a.stage)&&a.cancelled!=null&&!a.interrupted&&a.contacts&&next?.frame===a.cancelled&&
    !next.wait&&!next.skip&&(a.actor===next.actor||next.kind.startsWith('swap'))){
   a.linked=true
   a.notice='F'+a.cancelled+' 接下一招，已记录关联命中'
  }
  // Resolve proximity on the full cast history, before the preview is
  // filtered by selected rows. A hidden dash must not count as a direct link.
  const prev=raw[i-1]
  if(a.stage==='二段'&&prev?.lance===3&&prev.actor===a.actor&&!prev.interrupted){
   const s=p.steps[a.index]
   a.timingTrial=s.times!==1||a.zone===1&&p.cycles>1?'repeated':!a.contacts?'missing':'verdict2'
  }
  rows.push({...a,active,ordinal:rows.length})
  if(a.kind.startsWith('swap'))active=a.actor
  else if(a.kind!=='wait'&&a.actor!==active){
   rows[rows.length-1].notice='此处前台已变化，需先核对上场角色'
   active=a.actor
  }
 }
 return {version:1,initial,end,measured04:measuredRows(rows).size>0,interactive:!!t,stepCount:p.steps.length,cycles:p.cycles||1,rows,missing,gaps,warnings}
}

// All timestamps are counted from the same origin. Rounding each interval
// independently accumulates a visible error on long rotations.
const exportBindings=Object.entries(defaults).map(([id,button])=>({id,label:labels[id],button}))
const format='rotation-lab/keys-1'
const supported=['MouseLeft','MouseRight','MouseMiddle','Space',...'1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZ']
const keyLabel=k=>({MouseLeft:'鼠标左键',MouseRight:'鼠标右键',MouseMiddle:'鼠标中键',Space:'空格'})[k]||k
const codebook=supported.map(id=>({id,label:keyLabel(id)}))
function select(tape,options){
 check(tape?.version===1&&Array.isArray(tape.rows)&&tape.rows.length<=100000,'请刷新施放记录后再导出')
 const scope=options.scope??'all'
 const cycle=int(options.cycle??0,0,tape.cycles,'循环轮次')
 const selected=new Set(options.selection??[])
 check(['all','selected','open','loop','end'].includes(scope),'请选择要导出的分区')
 if(scope==='selected'){
  check(selected.size>0,'请先在动作编辑器选择一行或多行')
  for(const i of selected)int(i,0,tape.stepCount-1,'选中步骤')
 }
 const take=a=>scope==='selected'?selected.has(a.index):scope==='all'||a.zone===['open','loop','end'].indexOf(scope)
 const which=a=>take(a)&&(!cycle||a.zone!==1||cycle===a.cycle)
 const warnings=new Set(tape.warnings),notice=(index,m)=>warnings.add('第 '+(index+1)+' 步 · '+m)
 let absent=0
 for(const m of tape.missing)if(which(m)){
  absent++
  notice(m.index,'未执行 · '+m.message)
 }
 for(const g of tape.gaps)if(take(g)){
  const amount=cycle&&g.zone===1?Math.min(g.per,Math.max(0,g.per*cycle-g.got)):g.per*g.cycles-g.got
  if(amount>0){absent+=amount;notice(g.index,'轴内未发起 '+amount+' 次，请检查前置动作和模拟时长')}
 }
 const rows=tape.rows.filter(which)
 const first=rows.find(a=>!a.wait&&!a.skip)
 let last
 for(let i=rows.length-1;i>=0;i--)if(!rows[i].wait&&!rows[i].skip){last=rows[i];break}
 if(first&&last&&scope!=='all'&&tape.rows.some(a=>!which(a)&&!a.wait&&a.frame>first.frame&&a.frame<last.frame))
  warnings.add('选区之间有其他动作，未选中的动作只保留时间。需要完整连招时请选择连续步骤或单轮。')
 return {rows,first,notice,warnings,absent}
}
// The 04 test was Q -> N3 -> dash -> N3 -> first verdict. Match the
// actual motions, not editor indices. Gaps in a selection, a different
// actor, a swap or a repeated cycle cannot complete a partial match.
function measuredRows(rows){
 const found=new Set()
 for(let i=0;i<rows.length;i++){
  const q=rows[i]
  if(!q.glory)continue
  const keys=[q]
  for(let j=i+1;j<rows.length&&keys.length<9;j++){
   const a=rows[j]
   if(a.actor!==q.actor||a.zone!==q.zone||a.cycle!==q.cycle||a.skip||a.cancelled!=null&&!a.linked||
    a.ordinal!==rows[j-1].ordinal+1)break
   if(!a.wait)keys.push(a)
  }
  if(keys.length===9&&keys[4].kind==='dash'&&keys[8].stage==='一段'&&
   [1,2,3].every(n=>keys[n].lance===n&&keys[n+4].lance===n)){
    found.add(keys[4]);found.add(keys[8])
  }
 }
 return found
}
// These are export presets, not changes to the game's cooldowns.
const reference={afterQ:378,dash:24,observed:359,normal:{'一段':44,'二段':47,'三段':108}}
function allowance(prev,row,scale,mode){
 const gap=prev?(row.frame-prev.frame)*100/scale:0
 const swap=prev?.kind?.startsWith('swap')&&gap>0
 const edge=row.energyEdge
 let frames=0,reason=''
 if(mode!=='original'&&prev&&gap>0){
  const measured=mode==='measured',relaxed=mode==='relaxed'
  if(swap){
   const minimum=relaxed||measured?20:15
   frames=Math.max(0,Math.ceil(minimum-gap))
   if(frames)reason='切人后补至 '+minimum+' 帧'
  }else if(relaxed||measured){
   if(prev.stage){
    // Normal follow-ups in the measured profile have an absolute minimum
    // below. Do not add another skill allowance on top of that minimum.
    if(!measured||row.kind!=='attack'||!reference.normal[prev.stage]){
     frames=prev.stage==='一段'?4:6
     reason='裁灭'+prev.stage+'后接招'
    }
   }else if(prev.kind==='skill'||prev.kind==='burst'){
    frames=4;reason=(prev.kind==='skill'?'战技':'爆发')+'后接招'
   }else if(measured&&row.kind==='burst'){frames=5;reason='接爆发'}
   else if(row.stage){frames=3;reason='接裁灭'+row.stage}
   else if(row.kind?.startsWith('swap')){frames=3;reason='接切人'}
  }
  if(!measured&&edge&&frames<(relaxed?5:1)){
   frames=relaxed?5:1;reason='能量刚满'
  }
 }
 const details=[]
 if(swap)details.push('切人后原间隔 '+(row.frame-prev.frame)+' 帧')
 if(edge)details.push('原样本在按 Q 当帧充满能量')
 if(frames)details.push(reason+' +'+frames+' 帧')
 return {pad:frames,timing:details.join('，')}
}
// Floors use the generated key-down clock. An earlier delay, a wait or
// slower export already counts. Explicit per-key corrections apply last.
function guard({row,prev,last,mode,options,at,first,base,match}){
 let {pad,timing}=base
 const measured=mode==='measured'
 const floor=(from,min,title)=>{
  if(from==null||!min)return
  const more=Math.max(0,min-(at-from))
  if(more>pad){
   pad=more
   timing=(timing?timing+'，':'')+title+'至少 '+min+' 帧，合计补 '+pad+' 帧'
  }
 }
 if(prev&&(prev.actor===row.actor||row.kind.startsWith('swap'))&&last&&row.frame>prev.frame){
  if(prev.lance===3&&row.kind==='dash'){
   floor(last.tryAt,options.lanceDash||(mode==='relaxed'||measured&&match?reference.dash:mode==='short'?12:0),'第三枪接闪避')
  }
  const normal=measured&&row.kind==='attack'?reference.normal[prev.stage]:0
  if(prev.stage==='一段'&&row.kind==='attack')floor(last.tryAt,options.firstNormal||normal,'一段接普攻')
  if(prev.stage==='二段'){
   const nextE=row.stage==='三段'
   const bound=nextE?options.secondSkill:options.secondOther
   floor(last.tryAt,bound||normal||(mode==='relaxed'?51:0),nextE?'二段接三段':'二段接其他动作')
  }
  if(prev.stage==='三段')floor(last.tryAt,options.thirdNext||normal,'三段后接招')
 }
 if(row.stage==='一段')floor(first,options.firstAfterQ||(measured&&match?reference.afterQ:0),'爆发接首次裁灭')
 return {pad,timing}
}
function assess(row,prev,match,at,last,burst){
 const details=[]
 let risk=''
 if(prev?.lance===3&&row.kind==='dash'&&prev.actor===row.actor){
  const gap=at-last.tryAt
  details.push('第三枪后 '+gap+' 帧闪避')
  if(match&&gap<reference.dash)risk='第三枪后 '+gap+' 帧闪避，04 起手用 '+reference.dash+' 帧保留第三枪'
  else if(gap<12)details.push('可能少一次命中')
 }
 if(row.stage==='一段'&&burst!=null){
  const gap=at-burst
  details.push('Q 后 '+gap+' 帧，需先解封')
  if(match&&gap<reference.afterQ){
   risk='Q 后 '+gap+' 帧按 E，'+(gap<=reference.observed?'可能还没解封':'解封余量较少')+'。04 录像最迟 '+reference.observed+' 帧亮起，已打完的起手留 '+reference.afterQ+' 帧'
  }
 }
 if(prev?.stage&&row.kind==='attack'&&prev.actor===row.actor)
  details.push('裁灭'+prev.stage+'后 '+(at-last.tryAt)+' 帧接普攻')
 return {detail:details.join('，'),risk}
}
function timeline(tape,options={}){
 const mode=options.pacing??'original'
 check(['original','short','relaxed','measured'].includes(mode),'请选择有效的衔接方案')
 const {rows,first,notice,warnings,absent}=select(tape,options)
 const matches=measuredRows(rows),measured=mode==='measured'
 if(measured){
  check(matches.size||measuredRows(tape.rows).size,'04 实测起手适用于永夜将明后两组三段枪击，中间一次闪避，再接首次裁灭')
  if(!matches.size)warnings.add('所选范围缺少完整的爆发到首次裁灭，未补解封等待')
 }
 const royal={},bursts=new Map()
 for(const k of ['lanceDash','firstAfterQ','firstNormal','secondSkill','secondOther','thirdNext'])
  royal[k]=int(options[k]??0,0,k==='firstAfterQ'?840:240,'裁灭衔接帧')
 const pre=int(options.pre??(measured?300:0),0,60000,'开始前等待毫秒')
 const scale=int(options.speed??100,25,200,'速度百分比')
 const tap=int(options.tap??(measured?55:45),1,2000,'点按毫秒')
 const hold=int(options.hold??500,1,30000,'长按毫秒')
 const charge=int(options.charge??350,1,30000,'重击毫秒')
 const aim=int(options.aim??1000,1,30000,'蓄力瞄准毫秒')
 const origin=options.keepLead?0:rows[0]?.frame??0
 // Corrections are in real 60 Hz frames. A correction changes only one
 // interval; later events follow it without repeated integer rounding.
 const margins={}
 for(const key of ['skill','burst','swap'])margins[key]=int(options[key+'Gap']??0,0,120,'额外衔接帧')
 const keepHolds=options.keepHolds??false
 check(typeof keepHolds==='boolean','请明确是否保留按住时长')
 let drift=0,previous=null,heldUntil=0
 const start=frame=>pre+Math.round(((frame-origin)*100/scale+drift)*1000/60)
 const strokes=[],seen=new Map(),assignments={}
 let active=first?.active??tape.initial
 let terminalWait=0
 const errors=new Set()
 const bindings=exportBindings.map(b=>{
  const button=setting(options.bind,b.id,b.button)
  check(supported.includes(button),'“'+b.label+'”键位无效')
  return {...b,button}
 })
 const controls=Object.fromEntries(bindings.map(k=>[k.id,k.button]))
 let manual=0,risks=0
 for(const a of rows){
  if(a.wait){
   terminalWait=Math.max(terminalWait,start(Math.min(a.frame+a.frames,tape.end)))
   if(a.frame+a.frames>tape.end)notice(a.index,'等待在样本末尾截断')
   continue
  }
  if(a.skip){notice(a.index,a.skip);manual++;continue}
  if(!own(defaults,a.kind))throw Error('没有对应的动作键位')
  const button=controls[a.kind],step=String(a.index)
  const adj=!a.auto&&!a.after?setting(options.adjust,step,0):0
  int(adj,0,600000,'第 '+(a.index+1)+' 步的按住毫秒')
  if(a.kind.startsWith('swap'))active=a.actor
  else if(active!==a.actor)notice(a.index,'选区缺少切人，需先切到队伍 '+(a.actor+1)+' 号位')
  const span=adj||a.hold||((({hold,charge,aim})[a.gesture]||tap)+(a.extra||0))
  int(span,1,600000,'按住时长')
  const fine=int(setting(options.nudge,String(a.ordinal),0),-120,600,'单次间隔修正帧')
  const lastKind=previous?.kind?.startsWith('swap')?'swap':previous?.kind
  const margin=previous&&own(margins,lastKind)?margins[lastKind]:0
  const base=allowance(previous,a,scale,mode)
  const at=origin+Math.round((start(a.frame)-pre)*.06)
  const last=strokes.at(-1),match=matches.has(a),q=bursts.get(a.actor)
  const burst=q&&q.zone===a.zone&&q.cycle===a.cycle?q.at:null
  const {pad,timing:reason}=guard({row:a,prev:previous,last,mode,options:royal,at,match,first:burst,base})
  drift+=pad+margin+fine
  let intended=start(int(a.frame,0,tape.end,'施放帧'))
  const minDown=strokes.at(-1)?.down??0
  if(intended<minDown||previous&&intended===minDown&&a.frame!==previous.frame){
   errors.add('第 '+(a.index+1)+' 步 · 修正后会早于或碰到前一次按键，请增大间隔')
  }
  if(intended<pre)errors.add('第 '+(a.index+1)+' 步 · 不能早于开始等待，请减小提前量')
  // Preserve explicit simultaneous inputs on different keys. Otherwise
  // extend the gap by the minimum number of full 60 Hz frames, including
  // the longest of the keys pressed together. Recompute the risk and
  // trial frame from the absolute clock, without accumulating rounding.
  let holdPad=0
  if(keepHolds&&last&&intended>minDown&&intended<=heldUntil){
   holdPad=Math.max(1,Math.floor((heldUntil+1-intended)*.06))
   drift+=holdPad
   while(start(a.frame)<=heldUntil){drift++;holdPad++}
   intended=start(a.frame)
  }
  const down=Math.max(pre,minDown,intended)
  const tryAt=origin+Math.round((down-pre)*.06)
  const {detail,risk}=assess(a,previous,match,tryAt,last,burst)
  const timing=[reason,detail].filter(Boolean).join('，')
  if(risk){
   if(++risks===1)notice(a.index,(a.zone===1?'第 '+a.cycle+' 轮 · ':'')+risk)
  }
  if(a.kind.startsWith('swap')||a.kind==='burst')bursts.clear()
  if(a.glory)bursts.set(a.actor,{at:tryAt,zone:a.zone,cycle:a.cycle})
  if(a.stage==='一段')bursts.delete(a.actor)
  previous=a
  const duration=adj?adj:Math.max(1,Math.round(span*100/scale))
  const gesture=adj?'手动校准':a.basis||({hold:'长按估算',charge:'重击估算',aim:'瞄准估算'})[a.gesture]||'点按'
  const note=(adj&&a.gesture&&!a.cancelled&&a.gesture!=='aim')?'':a.notice
  if(note)notice(a.index,note)
  if(!seen.has(button))seen.set(button,new Set())
  const family=['plunge','aim','attack','charge'].includes(a.kind)?'attack':a.kind
  seen.get(button).add(family)
  const key=keyLabel(button)
  const prev=assignments[button]
  if(prev&&down<=prev.down)errors.add('第 '+(a.index+1)+' 步 · '+key+' 与前一次按下同时发生，请调整键位或排轴')
  const stroke={index:a.index,actor:a.actor,cycle:a.cycle,zone:a.zone,repeat:a.repeat,auto:a.auto,after:a.after,
   label:a.label,frame:a.frame,button,key,down,up:down+duration,gesture,requested:duration,note:note||'',
   ordinal:a.ordinal,kind:a.kind,originKey:a.originKey,request:a.request,ready:a.ready,hits:a.hits,stage:a.stage,
   pad,timing,risk,linked:a.linked,contacts:a.contacts,lance:a.lance,energyEdge:a.energyEdge,margin,fine,drift,tryAt}
  if(holdPad){
   stroke.holdPad=holdPad
   stroke.note=[stroke.note,'为保留前一组按住时间，顺延 '+holdPad+' 帧'].filter(Boolean).join('。')
  }
  heldUntil=Math.max(heldUntil,stroke.up)
  if(a.timingTrial)stroke.timingTrial=a.timingTrial
  strokes.push(stroke)
  assignments[button]=stroke
 }
 for(const [button,groups] of seen)if(groups.size>1)
  errors.add(keyLabel(button)+' 同时分给了 '+Array.from(groups,g=>labels[g]).join('、')+'，请调整键位')
 // Release a previous input before the next commitment. Overlapping actions
 // on different keys are legal at exactly the same timestamp.
 let j=0
 for(let i=0;i<strokes.length;i++){
  const s=strokes[i]
  while(j<strokes.length&&strokes[j].down===s.down)j++
  const next=strokes[j]
  if(next&&next.down>s.down&&s.up>=next.down){
   const adjusted=next.down-(next.down-s.down>1?1:0)
   if(adjusted<s.up){
    s.up=adjusted
    s.note=[s.note,'为接下一步缩短至 '+(s.up-s.down)+' 毫秒'].filter(Boolean).join('。')
    notice(s.index,'原定按住时间超过相邻间隔，已提前松开')
   }
  }
  if(s.up<=s.down)errors.add('相邻输入过近，无法完整按下和松开')
 }
 if(!strokes.length)errors.add('所选范围没有可导出的按键，请检查范围、实际施放和模拟时长')
 if(strokes.length>4096)errors.add('当前超过 4,096 次按键，请分区或选择单轮导出')
 if(strokes.length>500)warnings.add('按键较多，请先分段试导入并核对事件总数')
 if(strokes.length&&first!==rows[0]&&rows[0].skip)warnings.add('首个按键之前的走位只保留时间')
 const events=[]
 for(const s of strokes){
  events.push({at:s.down,button:s.button,pressed:true},{at:s.up,button:s.button,pressed:false})
 }
 events.sort((a,b)=>a.at-b.at||Number(a.pressed)-Number(b.pressed))
 const total=Math.max(events.at(-1)?.at??0,terminalWait)
 const beyond=strokes.filter(s=>s.tryAt>tape.end)
 const overFrames=Math.max(0,(strokes.at(-1)?.tryAt||0)-tape.end)
 if(beyond.length)warnings.add('第 '+(beyond[0].index+1)+' 步起有 '+beyond.length+' 次按键超出原模拟时长，最后一键超出 '+overFrames+' 帧。已全部保留')
 const edgeCount=strokes.filter(s=>s.energyEdge).length
 if(risks>1)warnings.add(`共有 ${risks} 处衔接早于 04 起手参考，试按后可逐项查看`)
 const padded=strokes.filter(s=>s.pad>0).length
 const out={format,strokes,events,total,manual,absent,drift,pacing:mode,risks,padded,edgeCount,beyond:beyond.length,overFrames,initial:first?.active??tape.initial,origin,tail:Math.max(0,total-(events.at(-1)?.at??0)),errors:[...errors],warnings:[...warnings],bindings,codebook}
 out.audit=audit.summary(tape,rows,out,pre,scale,keepHolds)
 if(out.audit.preserved)out.warnings.push('保留按住时长，已顺延 '+out.audit.preserved+' 处，共 '+out.audit.addedFrames+' 帧。请重新核对后续衔接')
 if(out.audit.roundingMs!=null&&out.audit.roundingMs>.501)out.errors.push('换算误差超过半毫秒，请核对时序')
 return out
}
function render(tape,options={},save){
 const out=timeline(tape,options)
 if(save){
  check(!out.errors.length,out.errors[0])
  check(!out.warnings.length||save.confirm===true,'请先查看并确认所有提示')
  if(save.format==='timing')out.file=require('./macro-files.cjs').timing(out)
  else if(save.format==='synapse4')out.file=require('./macro-files.cjs').razer(out,save.name,save.id)
  else throw Error('请选择可用的宏格式')
  out.verified=require('./macro-files.cjs').verify(out,out.file,save.format)
 }
 delete out.events
 return out
}
module.exports={prepare,timeline,render,defaults,marksByRequest}
