'use strict'
// 仅对候选副本记账。一个候选中的全部角色、武器和队伍共享同一组余额。
const {data,caps,talentCaps,check,int}=require('./inventory-read.cjs')
const {api}=require('./bridge.cjs')
const books=[['HerosWit',20000],['AdventurersExperience',5000],['WanderersAdvice',1000]]
const ores=[['MysticEnhancementOre',10000],['FineEnhancementOre',2000],['EnhancementOre',400]]
const tier=(level,asc)=>Math.max(asc,caps.findIndex(x=>x>=level))
function addCosts(out,bundle){
  check(bundle&&Object.keys(bundle).length>0,'此等级缺少经核对的升级成本')
  for(const [key,count] of Object.entries(bundle)){
    check(Object.hasOwn(data.materials,key)&&Number.isSafeInteger(count)&&count>0,'升级成本缺失或道具未匹配')
    out[key]=(out[key]||0)+count
  }
}
function intervals(cost,curve,start,end,kind){
  let first=start
  for(const endCap of caps){
    const last=Math.min(endCap,end)
    if(first>=last)continue
    check(Number.isFinite(curve?.[last])&&curve[last]>curve[first],'经验表缺少当前等级')
    cost.xp.push({kind,from:first,to:last,count:curve[last]-curve[first]})
    first=last
  }
}
function upgrade(plan,who,target,owned){
  const c=plan.team[who]
  const request={cost:{},xp:[],steps:[]}
  const from=caps.indexOf(c.cap),weaponAsc=caps.indexOf(c.wcap)
  if(target.level)check(caps.includes(target.level),'等级预算只支持到下一个或更高的突破等级')
  if(target.weaponLevel)check(caps.includes(target.weaponLevel),'武器预算只支持到下一个或更高的突破等级')
  const level=target.level||c.level, skills=target.talents??[0,0,0]
  check(Array.isArray(skills)&&skills.length===3,'天赋需要三项基础等级')
  if(level!==c.level||skills.some(x=>x>0)||target.ascend){
    check(owned.character,'需要选用档案中的角色练度后才能预算角色升级')
    check(level===c.level||level<=90,'90 级以上突破暂不估价')
    int(level,c.level,100,'目标角色等级')
    const asc=from===-1?6:from
    const wanted=target.ascend?int(target.ascend,asc,6,'角色突破阶数'):asc
    const to=level>90?6:tier(level,wanted)
    check(level>=(caps[to-1]??1),'需先达到角色突破等级')
    const [promote,talents]=data.characters[c.id]||[]
    check(promote&&talents,'未收录该角色的培养成本')
    if(level!==c.level){
      intervals(request,data.characterXP,c.level,level,'character')
      request.steps.push({kind:'level',from:c.level,to:level})
      c.level=level
    }
    if(to>asc){
      for(let i=asc;i<to;i++)addCosts(request.cost,promote[i])
      request.steps.push({kind:'ascension',from:asc,to});c.cap=caps[to]
    }
    for(const [i,n] of skills.entries()){
      if(n===0||n===c.talents[i])continue
      int(n,c.talents[i],talentCaps[to],'目标基础天赋')
      for(let v=c.talents[i];v<n;v++)addCosts(request.cost,talents[v-1])
      request.steps.push({kind:['auto','skill','burst'][i],from:c.talents[i],to:n})
      c.talents[i]=n
    }
  }
  if(target.weaponLevel||target.weaponAscend){
    check(owned.weapon,'必须选择背包武器才能计算武器升级')
    const star=api.weapons[c.weapon]?.star
    check(star&&weaponAsc>=0,'没有可用的武器经验表')
    const max=star<=2?4:6
    const wanted=target.weaponAscend?int(target.weaponAscend,weaponAsc,max,'武器突破阶数'):weaponAsc
    const level=int(target.weaponLevel||c.wl,c.wl,caps[max],'目标武器等级')
    const to=tier(level,wanted)
    check(level>=(caps[to-1]??1),'需先达到武器突破等级')
    if(level!==c.wl){
      intervals(request,data.weaponXP[star],c.wl,level,'weapon')
      request.steps.push({kind:'weaponLevel',from:c.wl,to:level})
      c.wl=level
    }
    if(to>weaponAsc){
      for(let i=weaponAsc;i<to;i++)addCosts(request.cost,data.weapons[c.weapon]?.[i])
      request.steps.push({kind:'weaponAscension',from:weaponAsc,to})
      c.wcap=caps[to]
    }
  }
  return request
}
function pay(state,requests,options={}){
  const owned=new Map(),reserved=new Map()
  for(const item of state.items){
    if(item.kind!=='materials'||item.missing||item.state==='expected')continue
    const stock=item.state==='reserved'?reserved:owned
    check(!stock.has(item.key),'材料快照中同一库存性质重复')
    stock.set(item.key,item.count)
  }
  const limit=options.moraLimit==null?null:int(options.moraLimit,0,2147483647,'摩拉上限')
  const accounts=new Map(),crafts=[],experience=[]
  function account(key){
    if(!accounts.has(key)){
      const m=data.materials[key]
      check(m,'没有匹配到预算中的道具')
      const actual=owned.get(key)??null
      const held=reserved.has(key)?reserved.get(key):0
      let available=actual==null||held==null?null:Math.max(0,actual-held)
      if(key==='Mora'&&limit!=null&&available!=null)available=Math.min(limit,available)
      accounts.set(key,{key,name:m[0],actual,held,available,need:0,used:0,made:0,left:available,gap:available==null?null:0})
    }
    return accounts.get(key)
  }
  function capacity(key,depth){
    check(depth<8,'配方存在循环，无法确认预算')
    const base=account(key).left??0
    if(!options.craft||account(key).held==null||!Object.hasOwn(data.recipes,key))return base
    const [low,n]=data.recipes[key]
    return base+Math.floor(capacity(low,depth+1)/n)
  }
  function take(key,count,depth=0){
    check(depth<8,'合成配方存在循环')
    if(!count)return
    const a=account(key)
    a.need+=count
    const used=Math.min(a.left??0,count)
    if(a.left!=null)a.left-=used
    a.used+=used
    let gap=count-used
    if(gap&&a.held!=null&&options.craft&&Object.hasOwn(data.recipes,key)){
      const [low,n,fee]=data.recipes[key]
      const qty=Math.min(gap,Math.floor(capacity(low,0)/n))
      if(qty){
        take(low,qty*n,depth+1)
        take('Mora',fee*qty,depth+1)
        a.made+=qty
        crafts.push({key,qty,low,count:qty*n,mora:fee*qty})
        gap-=qty
      }
    }
    if(!gap){if(a.made===a.need&&a.gap===null)a.gap=0}
    else if(a.left!=null)a.gap=(a.gap??0)+gap
    else a.gap=null
  }
  function spendXP(segment,role){
    const isWeapon=segment.kind==='weapon'
    const sources=isWeapon?ores:books
    let rest=segment.count,spent=0
    const use=(key,n,per)=>{
      if(!n)return
      take(key,n);rest-=n*per;spent+=n*per
    }
    // 先用不超额的大份，再选能填满本段的最小一份。突破时不跨段复用余量。
    for(const [key,per] of sources){
      const n=Math.min(account(key).left??0,Math.floor(rest/per))
      if(n>0)use(key,n,per)
    }
    if(rest>0)for(const [key,per] of sources.slice().reverse()){
      if((account(key).left??0)>0){use(key,1,per);break}
    }
    const unknown=rest>0&&sources.some(([key])=>account(key).left==null)
    const mora=Math.ceil(Math.max(spent,segment.count)/(isWeapon?10:5))
    take('Mora',mora)
    experience.push({...segment,role,spent,mora,uncovered:Math.max(0,rest),unknown})
  }
  for(const req of requests){
    for(const [key,value] of Object.entries(req.cost))take(key,value)
    for(const part of req.xp)spendXP(part,req.role)
  }
  const lines=[...accounts.values()].filter(a=>a.need>0)
  const ok=lines.every(a=>a.gap===0)&&experience.every(x=>x.uncovered===0)
  return {ok,lines,crafts,experience,limit,version:data.version}
}
function nextSteps(plans,roles){
  const targets=[]
  for(const r of roles){
    const c=plans[r.team].team[r.who]
    const add=v=>targets.push([{role:r.ref,...v}])
    if(r.character){
      const asc=caps.indexOf(c.cap)
      if(asc>=0&&c.level<90)add(c.level<c.cap?{level:c.cap}:{ascend:asc+1})
      for(let i=0;i<3;i++)if(c.talents[i]<talentCaps[asc<0?6:asc]){
        const skills=[0,0,0];skills[i]=c.talents[i]+1;add({talents:skills})
      }
    }
    if(r.slots.includes(5)){
      const asc=caps.indexOf(c.wcap)
      if(c.wl<c.wcap)add({weaponLevel:c.wcap})
      else if(asc<(api.weapons[c.weapon].star<3?4:6))add({weaponAscend:asc+1})
    }
  }
  return targets
}
module.exports={upgrade,pay,nextSteps,books,ores}
