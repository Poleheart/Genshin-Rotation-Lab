'use strict';
const freshFilters=()=>({el:'',type:'',rarity:'',region:'',kind:'',order:'name'});
let pickFilter=freshFilters(),ownFilter={...freshFilters(),order:'level'};
const actorMeta=id=>rosterInfo[IDS.c[id][0]];
const actorKind=id=>chars[id].model||'正式版';
const rosterAliases={anastasya:'女皇 冰神 至冬女皇 安娜斯塔夏 安娜丝塔夏 tsaritsa',danica:'达尼卡 达妮卡 danika 至冬女仆',nefer:'奈菲尔 奈芙尓',mavuika:'火神',neuvillette:'水龙 水龙王',furina:'水神 芙芙',nahida:'草神 纳西妲',raidenshogun:'雷神 影 雷电将军',zhongli:'岩神 钟离',venti:'风神',kaedeharakazuha:'万叶',hutao:'胡桃'};
function matchActor(id,f,q=''){
  const c=chars[id],[star,region]=actorMeta(id);
  const text=[c.name,id,rosterAliases[id],elements[c.el],types[c.type],star+'星',region,actorKind(id)].join(' ').toLowerCase();
  return (!f.el||c.el===f.el)&&(!f.type||c.type===f.type)&&(!f.rarity||+f.rarity===star)&&(!f.region||f.region===region)&&(!f.kind||actorKind(id)===f.kind)&&q.trim().toLowerCase().split(/\s+/).every(x=>text.includes(x));
}
