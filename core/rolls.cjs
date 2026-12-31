'use strict';
// Static main values and integer hundredths for individual substat rolls.
// Source: AnimeGameData/ExcelBinOutput/Reliquary{Level,Affix}ExcelConfigData.json.
const values=require('./artifact-values.json');
const sets=require('./inventory-data.json').sets;
// Keep hand-authored hypothetical plans valid for ordinary simulation. The
// upgrade search may only use the tiers available to this particular set.
const setStars=Object.fromEntries(Object.entries(sets).map(([id,[,stars]])=>[id,stars]));
function allowedStars(piece,mod){
 if(mod)return [1,2,3,4,5].filter(s=>s>=mod.minStar&&s<=mod.star);
 return Object.hasOwn(setStars,piece.set)?setStars[piece.set]:[1,2,3,4,5];
}
const flat=new Set(['hp','atk','def','em']);
const show=(k,cents)=>flat.has(k)?Math.round(cents/100):Math.round(cents/10)/10;
function check(ok,message){if(!ok)throw Error(message)}
const cache=new Map();
function rolls(star,k,count,exact=false){
 const id=star+':'+k+':'+count+(exact?':exact':'');
 if(cache.has(id))return cache.get(id);
 const out=new Map(),tiers=values[star].rolls[k];
 function append(left,at,total,steps){
  if(!left){
   const value=exact?total/100:show(k,total);
   if(!out.has(value))out.set(value,{value,rolls:steps});
   return;
  }
  for(let i=at;i<tiers.length;i++)append(left-1,i,total+tiers[i],steps.concat(tiers[i]/100));
 }
 append(count,0,0,[]);
 const list=[...out.values()].sort((a,b)=>a.value-b.value);
 cache.set(id,list);return list;
}
const match=(v,p)=>Math.abs(v-p)<1e-6;
// An imported total can be the raw sum of hundredths or the rounded
// in-game display. Keep one proof per locked value and roll count.
function fixedRoll(star,k,n,value){
 return rolls(star,k,n,true).find(r=>match(r.value,value))||
        rolls(star,k,n).find(r=>match(r.value,value));
}
function levels(piece,mod){
 const key=piece.main.endsWith('%')&&!['atk%','def%','hp%','phys%'].includes(piece.main)?'elemental':piece.main;
 const list=[],supported=allowedStars(piece,mod);
 for(let star=5;star>=1;star--){
  if(!supported.includes(star))continue;
  const t=values[star];
  (t.main[key]||[]).forEach((v,level)=>{
   if(match(piece.value,v)||match(piece.value,show(key,Math.round(v*100)))){
    const possible=t.start.filter(initial=>fits(piece,star,initial+Math.floor(level/4)));
    list.push({star,level,initial:possible.length===1?possible[0]:-1,possible});
   }
  });
 }
 return list.sort((a,b)=>Number(!!b.possible.length)-Number(!!a.possible.length));
}
function fits(p,star,n){
 const used=new Set([p.main]);let counts=new Set([0]);
 for(const [k,v] of p.subs){
  if(!k)continue;
  if(used.has(k)||!values[star].rolls[k])return false;
  used.add(k);
  const next=new Set();
  for(let i=1;i<=Math.max(1,n-3);i++)if(fixedRoll(star,k,i,v))
   for(const c of counts)if(c+i<=n)next.add(c+i);
  counts=next;
 }
 return used.size-1===Math.min(n,4)&&counts.has(n);
}
// Count completions by consumed rolls and used stat mask. No enumeration of the cartesian product.
function space(plan,s,api){
 const c=plan.team[s.who],p=c?.pieces[s.slot];
 check(p&&Number.isInteger(s.who)&&Number.isInteger(s.slot),'请选择有效的角色和部位');
 const title=api.chars[c.id].name+' · '+api.parts[s.slot];
 const insist=(ok,m)=>check(ok,title+'　'+m);
 const mod=c.equipment?.[p.set];
 const allowed=allowedStars(p,mod);
 insist(!s.star||allowed.includes(s.star),'该套装仅支持 '+allowed.join('、')+' 星，请核对星级。');
 const candidates=levels(p,mod);
 const found=candidates.find(l=>(!s.star||s.star===l.star)&&(s.level==null||s.level<0||s.level===l.level));
 insist(found,'主词条数值与星级、等级不符，请核对该部位的套装和主词条。');
 const {star,level}=found,t=values[star];
 let initial=s.initial??-1;
 const inferred=initial===-1;
 if(inferred)initial=found.possible[0]??t.start[0];
 insist(t.start.includes(initial),'初始副词条数量不符合星级。');
 const total=initial+Math.floor(level/4),fields=Math.min(4,total);
 const vars=new Map(),keys=Object.keys(t.rolls);
 for(const v of s.vars){
  insist(Number.isInteger(v.row)&&v.row>=0&&v.row<4&&!vars.has(v.row),'副词条行号无效或重复。');
  insist(Number.isFinite(v.min)&&Number.isFinite(v.max)&&v.min>=0&&v.min<=v.max,'请检查第 '+(v.row+1)+' 条的上下限。');
  vars.set(v.row,v);
 }
 insist(vars.size>0,'请选择要调整的副词条。');
 const groups=[];
 for(let row=0;row<4;row++){
  const [original,value]=p.subs[row],v=vars.get(row),choices=[];
  const key=v?.key||original;
  if(!v&&!original){insist(value===0,'空白副词条的数值必须为 0。');groups.push([{key:'',bit:0,count:0,list:[{value:0,rolls:[]}]}]);continue}
  for(const k of key==='*'?keys:[key]){
   if(!keys.includes(k)||k===p.main)continue;
   for(let n=1;n<=1+total-fields;n++){
    const list=!v||v.min===v.max?[fixedRoll(star,k,n,v?v.min:value)].filter(Boolean):
      rolls(star,k,n).filter(r=>r.value>=v.min&&r.value<=v.max);
    if(list.length)choices.push({key:k,bit:1<<keys.indexOf(k),count:n,list});
   }
  }
  insist(choices.length,'第 '+(row+1)+' 条'+(v?'没有满足范围的合法档位，或与主词条冲突。':'锁定值无法由合法强化得到，请勾选该条或核对数值。'));
  groups.push(choices);
 }
 insist(groups.filter(g=>g[0].count>0).length===fields,'应有 '+fields+' 条副词条，请检查空白行和初始条数。');
 const memo=new Map();
 function ways(i,left,mask){
  if(i===4)return Number(left===0);
  const code=(i*10+left)*1024+mask;
  if(!memo.has(code)){
   let size=0;
   for(const g of groups[i])if(!(mask&g.bit)&&g.count<=left)size+=g.list.length*ways(i+1,left-g.count,mask|g.bit);
   memo.set(code,size);
  }
  return memo.get(code);
 }
 const size=ways(0,total,0);
 insist(size,'没有可行的强化分配。请检查重复属性、锁定值、范围和初始条数。');
 // Walk only feasible prefixes to report true marginal ranges, including locked rows.
 function ranges(){
  const reached=new Set(),out=groups.map(()=>new Map());
  function visit(i,left,mask){
   const code=(i*10+left)*1024+mask;
   if(i===4||reached.has(code))return;
   reached.add(code);
   for(const g of groups[i])if(!(mask&g.bit)&&g.count<=left&&ways(i+1,left-g.count,mask|g.bit)){
    const m=out[i].get(g.key)||{key:g.key,min:Infinity,max:0};
    m.min=Math.min(m.min,g.list[0].value);m.max=Math.max(m.max,g.list.at(-1).value);
    out[i].set(g.key,m);visit(i+1,left-g.count,mask|g.bit);
   }
  }
  visit(0,total,0);return out.map(row=>[...row.values()]);
 }
 function draw(index,random,prefer,focus=-1){
  const subs=[],proof=[];let mask=0,left=total;
  for(let i=0;i<4;i++){
   let options=[];
   for(const g of groups[i])if(!(mask&g.bit)&&g.count<=left){
    const count=ways(i+1,left-g.count,mask|g.bit);
    if(count)options.push({g,count});
   }
   let g,r;
   if(!random){
    for(const opt of options){
     const len=opt.count*opt.g.list.length;
     if(index>=len){index-=len;continue}
     g=opt.g;r=g.list[Math.floor(index/opt.count)];index%=opt.count;break;
    }
   }else{
    // Try a legal extreme for each selected stat before stochastic mutation.
    if(focus>=0){
     const fixedKey=p.subs[i][0];
     const same=options.filter(o=>o.g.key===fixedKey);
     if(same.length)options=same;
     g=(i===focus?options.at(-1):options[0]).g;
     r=g.list.at(-1);
    }else{
    const old=prefer?.[i]??p.subs[i],mode=prefer&&random()<.6?'near':random()<.45?'max':'random';
    if(mode==='near'){
     let best=Infinity;
     for(const opt of options)for(const x of opt.g.list){
      const dist=(opt.g.key===old[0]?0:1e6)+Math.abs(x.value-old[1]);
      if(dist<best){g=opt.g;r=x;best=dist}
     }
    }else{
     g=options[Math.floor(random()*options.length)].g;
     r=g.list[mode==='max'?g.list.length-1:Math.floor(random()*g.list.length)];
    }
   }
   }
   mask|=g.bit;left-=g.count;subs.push(vars.has(i)?[g.key,r.value]:p.subs[i].slice());proof.push(r.rolls);
  }
  return {who:s.who,slot:s.slot,subs,proof};
 }
 const note=inferred&&found.possible.length!==1?(found.possible.length?'初始条数有多解，按较少条数':'原件不能精确还原，按最低初始条数'):'';
 return {size,draw,ranges,meta:{title,star,level,initial,total,size,note:note+((!s.star&&candidates.length>1)?' 主词条有多种星级，请核对':'')}};
}
// The plan stores what the player sees. Recover a *complete* legal piece
// for evaluation only. Individual nearest rolls may spend too many upgrades.
function settlePiece(p,mod,visitGroup){
 const rows=[[p.main,p.value],...p.subs.filter(([k])=>k)].map(([key,input])=>({key,input,value:input}));
 const keep=mode=>({mode,rows});
 if(p.literalStats===true)return keep('literal');
 const found=levels(p,mod).filter(l=>l.possible.length&&
   (p.star==null||p.star===l.star)&&(p.rarity==null||p.rarity===l.star)&&
   (p.level==null||p.level===l.level));
 if(found.length!==1)return keep(found.length?'unclear':'custom');
 const {star,level,possible}=found[0],t=values[star],gains=Math.floor(level/4);
 const main=(t.main[p.main]||t.main.elemental)[level];
 const subs=rows.slice(1),maxRolls=Math.max(...possible)+gains-subs.length+1;
 const options=subs.map(({key,input})=>{
   const choices=[];
   for(let n=1;n<=maxRolls;n++){
     const sums=rolls(star,key,n,true).map(r=>Math.round(r.value*100))
       .filter(v=>match(input,v/100)||match(input,show(key,v)));
     if(!sums.length)continue;
     const distance=v=>Math.abs(v-Math.round(input*100));
     sums.sort((a,b)=>distance(a)-distance(b)||a-b);
     // Measure in hundredths of a displayed unit, for flat and percent stats.
     choices.push({n,sums,cost:distance(sums[0])*(flat.has(key)?1:10)});
   }
   return choices;
 });
 const candidates=subs.map(()=>new Set()),picked=[];
 let best=null;
 function visit(i,left,cost){
   if(i===subs.length){
     if(left!==0)return;
     if(visitGroup)visitGroup(picked.map(x=>x.sums));
     for(let j=0;j<i;j++)for(const v of picked[j].sums)candidates[j].add(v);
     if(!best||cost<best.cost)best={cost,values:picked.map(c=>c.sums[0]/100)};
     return;
   }
   for(const choice of options[i]){
     if(choice.n>left-(subs.length-i-1))continue;
     picked[i]=choice;
     visit(i+1,left-choice.n,cost+choice.cost);
   }
 }
 for(const initial of possible)visit(0,initial+gains,0);
 if(!best)return keep('custom');
 rows[0].value=main;
 for(let i=0;i<subs.length;i++){
   subs[i].value=best.values[i];
   if(candidates[i].size>1)subs[i].candidates=[...candidates[i]].sort((a,b)=>a-b).map(c=>c/100);
 }
 return {mode:subs.some(x=>x.candidates)?'estimate':'resolved',star,level,rows};
}
function inspectPiece(p,mod,stats){
 if(mod)check(Number.isInteger(mod.minStar)&&Number.isInteger(mod.star)&&mod.minStar>0&&mod.minStar<=mod.star&&mod.star<=5,'套装星级范围无效');
 check(p&&typeof p.main==='string'&&Object.hasOwn(stats,p.main)&&Number.isFinite(p.value)&&
   Array.isArray(p.subs)&&p.subs.length===4&&p.subs.every(r=>Array.isArray(r)&&typeof r[0]==='string'&&
     (!r[0]||Object.hasOwn(values[5].rolls,r[0]))&&Number.isFinite(r[1])),'请核对圣遗物的主词条和四行副词条。');
 const result=settlePiece(p,mod);
 const label={literal:'已关闭档位还原，按录入值计算。',custom:'自定义配装或强化次数不符，整件按录入值计算。',
   unclear:'无法确定唯一的星级和强化等级，整件按录入值计算。',
   resolved:'整件符合强化规则，以下为模拟采用的数值。',
   estimate:'部分词条有多种可能，采用最接近录入值的合法组合估算。'};
 const text=result.rows.map(({key,input,value,candidates})=>{
   const unit=flat.has(key)?'':'%';
   const list=candidates?'  （可取 '+candidates.map(n=>n+unit).join('、')+'）':'';
   return stats[key].replace(/ %$/,'')+'　'+input+unit+(match(input,value)?'':' → '+value+unit)+list;
 });
 const title=result.star?result.star+' 星 +'+result.level+'　':'';
 return {...result,summary:title+label[result.mode]+'\n\n'+text.join('\n')};
}
module.exports={allowedStars,setStars,space,levels,rolls,values,settlePiece,inspectPiece};
