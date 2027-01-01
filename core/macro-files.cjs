'use strict'
// Native Synapse 4 XML. Delays are separate Type 0 events measured in
// decimal seconds. Makecode is the virtual key, ScanCode the physical key.
const scan=new Map([['Space',57]])
for(const [row,base] of [['1234567890',2],['QWERTYUIOP',16],['ASDFGHJKL',30],['ZXCVBNM',44]]){
 for(let i=0;i<row.length;i++)scan.set(row[i],base+i)
}
const mouse=new Map([['MouseLeft',0],['MouseRight',1],['MouseMiddle',2]])
const escape=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'","&apos;")
function title(name){
 if(typeof name!=='string'||!name.trim()||name.trim().length>60||/[\u0000-\u001f\u007f-\u009f\ufffe\uffff\ud800-\udfff]/u.test(name))throw Error('请填写 1 至 60 个字符的宏名称，不能包含控制字符')
 return escape(name.trim())
}
function razer(tape,name,uuid){
 if(typeof uuid!=='string'||!/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(uuid))throw Error('无法建立宏编号，请重新保存')
 const lines=['<Macro>','   <Name>'+title(name)+'</Name>','   <MacroEvents>']
 const event=(...fields)=>lines.push('      <MacroEvent>',...fields.map(v=>'         '+v),'      </MacroEvent>')
 const selected='<selected>false</selected>',pairing='<isPairing>false</isPairing>'
 event('<Type>actionBar</Type>','<recordProfile/>',selected)
 const pressed=new Set()
 let at=0,id=Date.now()
 function delay(delta){
  if(!Number.isInteger(delta)||delta<0||delta>3600000)throw Error('按键间隔无效，请核对动作时序')
  if(delta)event('<Type>0</Type>','<Number>'+delta/1000+'</Number>',selected)
 }
 for(const e of tape.events){
  delay(e.at-at)
  at=e.at
  const k=e.button
  if(pressed.has(k)===e.pressed)throw Error('按键没有成对松开，请检查相邻动作')
  if(e.pressed)pressed.add(k);else pressed.delete(k)
  const identity='<Id>'+(id++)+'</Id>',state='   <State>'+(e.pressed?0:1)+'</State>'
  if(mouse.has(k)){
   event('<Type>2</Type>',identity,'<MouseEvent>','   <MouseButton>'+mouse.get(k)+'</MouseButton>',state,
    '</MouseEvent>','<flag/>',selected,pairing)
  }else if(scan.has(k)){
   event('<Type>1</Type>',identity,'<KeyEvent>','   <Makecode>'+(k==='Space'?32:k.charCodeAt(0))+'</Makecode>',state,
    '</KeyEvent>','<flag>0</flag>',selected,pairing,'<ScanCode>'+scan.get(k)+'</ScanCode>')
  }else throw Error('当前键位无法输出为雷蛇按键')
 }
 if(!tape.events.length||pressed.size)throw Error('宏缺少有效的按下与松开事件')
 delay(tape.total-at)
 lines.push('   </MacroEvents>','   <DelaySetting>0</DelaySetting>','   <Guid>'+uuid.toLowerCase()+'</Guid>','   <Version>4</Version>','   <MouseMoveType>none</MouseMoveType>','</Macro>')
 return lines.join('\n')
}
function timing(tape){
 // Only ordinal and numeric fields plus the same bounded key list as XML.
 const rows=['步骤,分区,轮次,次数,队伍槽,施放帧,按键,按下毫秒,松开毫秒,按住毫秒,距上次按下毫秒,末尾等待毫秒']
 let prev=0
 for(const s of tape.strokes){
  const row=[s.index+1,['起手','循环','收尾'][s.zone],s.cycle,s.repeat,s.actor+1,s.frame,s.button,s.down,s.up,s.up-s.down,s.down-prev,s===tape.strokes.at(-1)?tape.tail:0]
  if(row.some((v,i)=>i===1?typeof v!=='string':i===6?!scan.has(v)&&!mouse.has(v):!Number.isSafeInteger(v)||v<0))throw Error('按键表字段无效，请重新计算')
  rows.push(row.join(','))
  prev=s.down
 }
 return '\ufeff'+rows.join('\r\n')+'\r\n'
}
const verify=(out,file,format)=>require('./macro-audit.cjs').verify(out,file,format,scan,mouse)
module.exports={razer,timing,verify}
