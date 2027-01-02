'use strict'
// A recorded panel is rounded and rarely identifies a unique build. Look for
// one feasible +20 assignment, without treating the result as owned gear.
const {rolls,levels,values,allowedStars}=require('./rolls.cjs')
const tiers=values[5].rolls
const sum=a=>a.reduce((x,y)=>x+y,0)
const min=(k,n)=>tiers[k][0]*n/100
const max=(k,n)=>tiers[k].at(-1)*n/100
const accepts=(p,k)=>p.main!==k

// Keep only the closest total for each pair of counts. Every breakdown with
// the same counts consumes the same slots when distributed among the pieces.
function choices(pieces,key,amount,base=0){
  const scale=base/100,other=key+'%',eps=['cr','cd','er'].includes(key) ? .005 : .5
  if(!Number.isFinite(amount)||amount < -eps)return []
  const cap=k=>6*pieces.filter(p=>accepts(p,k)).length
  const na=cap(key),nb=scale>0?cap(other):0,out=[]
  for(let a=0;a<=na&&min(key,a)<=amount+eps;a++){
    for(let b=0;b<=nb;b++){
      const lo=b?scale*min(other,b):0,hi=b?scale*max(other,b):0
      if(min(key,a)+lo>amount+eps)break
      if(max(key,a)+hi<amount-eps)continue
      const flat=rolls(5,key,a,true),percent=b?rolls(5,other,b,true):[{value:0,rolls:[]}]
      let right=percent.length-1,best
      for(const left of flat){
        const error=i=>Math.abs(left.value+scale*percent[i].value-amount)
        while(right>0&&error(right-1)<=error(right))right--
        const distance=error(right)
        if(distance>eps||best&&best.cost<=distance/eps)continue
        const parts=[]
        if(a)parts.push({key,steps:left.rolls})
        if(b)parts.push({key:other,steps:percent[right].rolls})
        best={n:a+b,cost:distance/eps,parts}
      }
      if(best)out.push(best)
    }
  }
  return out.sort((a,b)=>a.cost-b.cost||a.n-b.n)
}

// Each piece has four distinct rows and 8 or 9 rolls, counting the initial
// values. Distribute entire roll counts before allocating the individual tiers.
function pack(pieces,stats,total,budget){
  const eligible=k=>pieces.filter(p=>accepts(p,k)).length
  stats.sort((a,b)=>b.steps.length/eligible(b.key)-a.steps.length/eligible(a.key))
  const mains=pieces.map(p=>p.main)
  const options=stats.map(({key})=>mains.map(m=>m!==key))
  const room=stats.map((_,i)=>mains.map((_,slot)=>options.slice(i).filter(pass=>pass[slot]).length))
  const count=stats.map(x=>x.steps.length),n=count.length
  if(sum(stats.map(s=>Math.min(s.steps.length,eligible(s.key))))<20)return
  const distribution=Array.from({length:n},()=>Array(5).fill(0))
  const free=[4,4,4,4,4],capacity=[]
  const failed=new Set()
  function place(i){
    if(i===n)return free.every(x=>!x)&&capacity.every(x=>!x)
    if(--budget.left<0)return false
    const state=i+':'+capacity.join('')+':'+free.join('')
    if(failed.has(state))return false
    const lower=[],upper=[]
    for(let j=0;j<5;j++){
      if(free[j]>room[i][j])return false
      const need=options[i][j]&&free[j]>0&&room[i][j]===free[j]
      lower[j]=need?(free[j]===1?capacity[j]:1):0
      upper[j]=free[j]>0&&options[i][j]?capacity[j]-free[j]+1:0
    }
    if(sum(lower)>count[i]||sum(upper)<count[i])return false
    function take(j,left){
      if(j===5)return left===0&&place(i+1)
      if(--budget.left<0)return false
      const lo=Math.max(lower[j],left-sum(upper.slice(j+1)))
      const hi=Math.min(upper[j],left-sum(lower.slice(j+1)))
      if(lo>hi)return false
      const mean=left/Math.max(1,upper.slice(j).filter(Boolean).length)
      const order=[]
      for(let x=lo;x<=hi;x++)if(!x||free[j]>1||capacity[j]===x)order.push(x)
      order.sort((x,y)=>Math.abs(x-mean)-Math.abs(y-mean))
      for(const x of order){
        if(x){free[j]--;capacity[j]-=x}
        distribution[i][j]=x
        if(take(j+1,left-x))return true
        if(x){free[j]++;capacity[j]+=x}
        if(budget.left<=0)break
      }
      return false
    }
    if(take(0,count[i]))return true
    failed.add(state);return false
  }
  for(let mask=0;mask<32&&budget.left>0;mask++){
    for(let j=0;j<5;j++)capacity[j]=8+((mask>>j)&1)
    if(sum(capacity)!==total||!place(0))continue
    const result=pieces.map(({set,main,value})=>({set,main,value,star:5,level:20,subs:[]}))
    stats.forEach(({key,steps},i)=>{
      let at=0
      distribution[i].forEach((x,j)=>{
        if(!x)return
        const value=sum(steps.slice(at,at+x))
        at+=x
        result[j].subs.push([key,Math.round(value*100)/100])
      })
    })
    if(result.every(p=>levels(p).some(l=>l.star===5&&l.level===20&&l.possible.length)))return result
    return
  }
}

function infer(pieces,required,bases){
  if(pieces.length!==5||pieces.some(p=>!allowedStars(p).includes(5))||required.length!==7||bases.length!==3||
    !required.every(Number.isFinite)||!bases.every(x=>x>0&&Number.isFinite(x)))return null
  const keys=['hp','atk','def','em','cr','cd','er']
  const groups=[]
  for(const i of [4,5,6,3,0,1,2]){
    const group=choices(pieces,keys[i],required[i],bases[i])
    if(!group.length)return null
    groups.push(group)
  }
  const low=groups.map(g=>Math.min(...g.map(x=>x.n))),high=groups.map(g=>Math.max(...g.map(x=>x.n)))
  const budget={left:65000},chosen=[]
  function visit(i,total){
    if(--budget.left<0||total+sum(low.slice(i))>45||total+sum(high.slice(i))<40)return
    if(i===groups.length)return pack(pieces,chosen.flatMap(choice=>choice.parts),total,budget)
    for(const choice of groups[i]){
      chosen[i]=choice
      const candidate=visit(i+1,total+choice.n)
      if(candidate)return candidate
      if(budget.left<=0)return
    }
  }
  return visit(0,0)||null
}
module.exports={infer}
