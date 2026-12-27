'use strict'
// One display row per original log row. Preserve raw indices for trace navigation.
const actions={skill:'元素战技',burst:'元素爆发',attack:'普通攻击',charge:'重击',aim:'瞄准射击',dash:'冲刺',jump:'跳跃',walk:'行走',low_plunge:'低空下落攻击',high_plunge:'高空下落攻击',swap:'切换角色',wait:'等待'}
const states={requested:'请求',queued:'进入动作队列',waiting:'等待',expired:'缓冲过期',noop:'无需重复',swap:'自动换人',rejected:'未执行',executed:'已执行'}
const labels={encounter:'遭遇机制',ward:'护盾判定',height:'高度判定',refused:'交互失败',aim:'方向与目标',lost:'目标失效',pause:'目标失效',move:'移动',stop:'移动',blocked:'移动受阻',interrupted:'施放中断',shot:'发射',contact:'接触判定',interval:'接触判定',duplicate:'接触判定'}
const short=n=>Math.round((n||0)*1000)/1000
function inputLog(l){
 const a=l.logs.input,key=actions[a.key]||a.key,title=states[a.status]||a.status
 const data=['动作编号 '+a.id,'请求帧 F'+a.at,a.reason].filter(Boolean)
 if(a.status==='executed'||a.status==='expired')data.push('距请求 '+Math.max(0,l.frame-a.at)+' 帧')
 return [l.frame,a.who,'动作输入',key+' · '+title+(a.reason?' · '+a.reason:''),data.join('\n')]
}
function markerLog(l){
 const m=l.logs.marker,where=[m.slot?'目标 '+m.slot:'',m.instance?'实例 #'+m.instance:''].filter(Boolean).join(' · ')
 const data=[where,m.id?'记录编号 '+m.id:'']
 if(['aim','shot','contact','interval','duplicate'].includes(m.kind))data.push('方向 '+short(m.angle)+'°')
 if(m.kind==='move')data.push('移动方向 ('+short(m.x)+', '+short(m.y)+')','速度 '+short(m.value)+' 米/秒')
 if(m.kind==='stop')data.push('已移动 '+short(m.value)+' 米')
 if(['contact','stop','shot'].includes(m.kind))data.push('坐标 ('+short(m.x)+', '+short(m.y)+')')
 if(['shot','contact','interval','duplicate'].includes(m.kind)&&m.value>0)data.push('第 '+m.value+' 束')
 if(m.kind==='interrupted')data.push('消耗韧性 '+short(m.value))
 return [l.frame,l.char_index,labels[m.kind]||'战场标记',m.text+(where?' · '+where:''),data.filter(Boolean).join('\n')||m.text,...(m.instance?[{instance:m.instance,slot:m.slot||0}]:[])]
}
module.exports={inputLog,markerLog}
