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
module.exports={derived,frameValue,hitTags,motionLabel,stellarLabels,stellarRow}
