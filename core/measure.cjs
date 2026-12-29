'use strict'
// Shared numeric observations. Keep saved optimizer paths intact: the optional
// position array can occupy column 10, shifting the derived values to 11.
function derived(f,since,targets,shields){
  const auras=Object.create(null)
  for(const [id,list]of targets||[])for(const item of list||[]){
    const [element,n]=item.split(':')
    if(Number.isFinite(Number(n)))(auras[id]??=Object.create(null))[element]=Number(n)/25
  }
  return {shield:(shields||[]).reduce((n,x)=>n+x[1],0),auras,elapsed:f-since}
}
function frameValue(row,path){
  if(!row)return
  let i=0
  if((path[0]===10||path[0]===11)&&['shield','elapsed','auras','elementRules','rules'].includes(path[1])){
    row=row.at(-1)
    i=1
  }
  for(;i<path.length;i++){
    if(row==null||!Object.hasOwn(row,path[i]))return
    row=row[path[i]]
  }
  return row
}
function hitTags(api,plan,h){
  const id=plan.team[h[1]]?.id
  return [api.cnSource(id,h[2],h[7]),api.cnHitRx({logs:{abil:h[2],'attack-tag':h[7],amp:h[8],cata:h[9]}}),api.cnEle(h[3],true)]
}
function motionLabel(i,k){
  return '敌人移动 '+(i+1)+' · '+(['目标编号','横坐标','纵坐标','牵引重量','攻击力倍率','石化剩余帧'][k]||'状态')
}
// The engine sends an extension only when the selected curve differs from
// the built-in table. Keep paths stable between old, edited and restored rows.
const stellarLabels=['类型','编号','剩余帧','积累层数','生效层数','释放剩余帧','角色在领域内','层数上限','星超导倍率','冰雷伤害加成 %','风旋引爆倍率','风旋引爆半径']
function stellarRow(row){
  const field=row[0]==='field'
  if(row[7]!=null)return row
  if(field){
    const n=row[4]
    return row.concat(12,n?(140+n*5)/100:1,n?28+n:20)
  }
  const n=row[3]
  return row.concat(null,null,6,null,null,n?n>=3?3:2:0,n?n>=3?8:6:0)
}
// Mirrors enemy/behavior_observe.go column 19. Time windows use exclusive
// end frames. The cumulative totals also include detached danger zones.
const actionMetrics=[
 ['本体横坐标','米'],['本体纵坐标','米'],['距前台角色','米'],
 ['正在瞄准','开关'],['已锁定待出手','开关'],['处于判定窗','开关'],['正在收招','开关'],['当前段数','段'],
 ['距锁定','帧'],['距判定开始','帧'],['判定窗剩余时长','帧'],['瞄准点横坐标','米'],['瞄准点纵坐标','米'],
 ['起手次数','次'],['接触次数','次'],['落空次数','次'],['规避次数','次'],['被中断次数','次'],['成员碰撞次数','次'],['留场危险区域数','个'],
 ['当帧生命损失','生命值'],['当帧护盾吸收','护盾'],['累计生命损失','生命值'],['累计护盾吸收','护盾']
]
module.exports={actionMetrics,derived,frameValue,hitTags,motionLabel,stellarLabels,stellarRow}
