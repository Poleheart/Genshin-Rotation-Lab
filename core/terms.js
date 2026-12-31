'use strict';
// Presentation only. Keep all source keys intact for matching, math and scripts.
const cnKey=s=>String(s??'').toLowerCase().replace(/[^a-z0-9]/g,'');
const cnNumber=(x,d=2)=>Number.isFinite(+x)?String(Number(Number(x).toFixed(d))):'—';
const cnPart=n=>('〇一二三四五六七八九十'[+n]||String(n))+'段';
const cnActor=x=>chars[x]?.name||chars[lexCN.actors[cnKey(x)]]?.name||'队伍';
const cnTalent=(id,i)=>lexCN.talents[id]?.[i]||['普通攻击','元素战技','元素爆发','固有天赋','固有天赋'][i]||'角色效果';
const cnTalentFull=(id,i)=>['普通攻击','元素战技','元素爆发'][i]+(lexCN.talents[id]?.[i]?'·'+cnTalent(id,i):'');
const cnTypes={none:'无元素',physical:'物理',neutral:'无元素',frozen:'冻结',freeze:'冻结',quicken:'原激化',quickened:'原激化',burning:'燃烧',electrocharged:'感电',ec:'感电',lc:'月感电',dendrocore:'草原核',hydroelectro:'感电'};
function cnEle(k,full=false){
  const s=String(k??'').toLowerCase();
  return elements[s]?elements[s]+(s==='physical'||!full?'':'元素'):cnTypes[s]||'无元素';
}
function cnAura(value){
  const [k,n]=String(value).split(/:\s*/);
  return cnEle(k,true)+(n==null?'':' '+cnNumber(+n/25,3)+' U');
}
function cnReaction(raw){
  const k=String(raw??'').trim().toLowerCase(),v=cnKey(k);
  if(!v||['none','invalid','false','0'].includes(v))return '';
  let m=v.match(/^(swirl|crystallize)(hydro|pyro|cryo|electro)$/);
  if(m)return (m[1]==='swirl'?'扩散':'结晶')+'（'+cnEle(m[2])+'）';
  return reactions[k]||reactions[v]||({vape:'蒸发',ec:'感电',frozen:'冻结',burn:'燃烧',swirl:'扩散',crystallize:'结晶',overloaded:'超载',superconducted:'超导',stellarswirl:'星扩散',stellarconduct:'星超导',lunarcharge:'月感电',lunarcrystallization:'月结晶',lunarcrystallise:'月结晶',bountifulcore:'丰穰之核',bountifulbloom:'丰穰之核',directlunarbloom:'月绽放',directlunarcharged:'月感电',directlunarcrystallize:'月结晶',directstellarswirl:'星扩散',directstellarconduct:'星超导'})[v]||'';
}
const cnAttackTypes=['其他伤害','普通攻击','重击','下落攻击','元素战技','元素战技·长按','元素爆发','圣遗物效果','武器效果','泡影破裂','夜魂性质伤害','迴猎贯鳞炮','特殊攻击','普通攻击','重击','光束伤害','其他伤害','超载','超导','感电','碎冰','扩散（火）','扩散（水）','扩散（冰）','扩散（雷）','燃烧','绽放','丰穰之核','烈绽放','超绽放','月感电','月结晶','月感电','月绽放','月结晶','星扩散','星超导','星扩散'];
const cnHitRx=l=>cnReaction(l.logs.amp)||cnReaction(l.logs.cata)||cnReaction(l.calc?.reaction_type)||cnReaction(l.logs.abil)||(l.logs['attack-tag']>=17?cnAttackTypes[l.logs['attack-tag']]:'')||'—';
const cnAction=(id,raw)=>{
  const k=String(raw||'').split('[')[0].toLowerCase();
  return ({skill:cnTalentFull(id,1),burst:cnTalentFull(id,2),attack:cnTalentFull(id,0),normal:cnTalentFull(id,0),special_skill:'特殊元素战技',low_plunge:'低空下落攻击',high_plunge:'高空下落攻击',plunge:'下落攻击',swap:'切换角色',aim:'瞄准射击',idle:'待机'})[k]||actions[k]?.[1]||'动作';
};
const cnExact={
 'Halberd Proc':'钺矛','Messenger Proc':'信使','Fillet Blade Proc':'吃虎鱼刀','Ash-Graven Drinking Horn Proc':'苍纹角杯','Sequence of Solitude Proc':'冷寂迸音',
 'Prototype Archaic Proc':'试作古华','Luxurious Sea-Lord Proc':'衔珠海皇','Kagotsurube Isshin Proc':'笼钓瓶一心','Skyward Harp Proc':'天空之翼',
 'Debate Club Proc':'以理服人','Flute Proc':'笛剑','Dragonspine Proc':'龙脊长枪','Starsilver Proc':'雪葬的星银','Frostbearer Proc':'忍冬之果',
 'Sunfire Arrow':'阳炎矢',
 'Skyward Blade Proc':'破空之势','Crescent Pike Proc':'注能之针','Skyward Spine Proc':'真空刃 · 天空之脊',
 'Viridescent':'苍翠之风','Sword of Narzissenkreuz':'原始能量迸发','Sword of Descension Proc':'降临之剑',
 'End of the Line Proc':'竭泽',"King's Squire Proc":'王下近侍','Skyward Atlas Proc':'天空之卷',
 'Skyward Pride Proc':'真空刃','Sea-Dyed Foam':'海染泡沫','Eye of Preception Proc':'昭心法球',
 'Stellar Swirl':'星扩散·风元素伤害','Stellar Swirl Detonation':'星扩散·风旋引爆',
 'Tranquility Aura':'净天水环','Dance of Haftkarsvar':'七域舞步','Lingering Aeon':'永世流沔','Dance of Abzendegi: Distant Dreams, Listening Spring':'浮莲舞步·远梦聆泉',
 'Gossamer Sprite: Splice.':'游丝徵灵·切','Frostpierce Star':'栗烈寒星','Chisel-Light Mirror: Projection Attack 1':'琢光镜·1枚光幕攻击','Chisel-Light Mirror: Projection Attack 2':'琢光镜·2枚光幕攻击','Chisel-Light Mirror: Projection Attack 3':'琢光镜·3枚光幕攻击','Chillwater Bomblets':'冷冻炸弹','Icy Paw':'猫爪冻冻·猫爪','Lumidouce Case (Summon)':'柔灯之匣·召唤','Special-Grade Frozen Parfait':'特级冻霜芭菲','Cometh the Night (Initial)':'旧仪·夜客致访·初始伤害','Cometh the Night (Mid)':'旧仪·夜客致访·中间段月感电','Cometh the Night (Final)':'旧仪·夜客致访·最终段月感电','Punishment Edit':'惩戒敕谕','Punishment Edict':'惩戒敕谕','Hyouka':'神里流·冰华','Soumetsu (Bloom)':'神里流·霜灭·绽放','Soumetsu (Cutting)':'神里流·霜灭·切割','Mini-Frostflake Seki no To (Bloom)':'小型霜见雪关扉·绽放','Mini-Frostflake Seki no To (Cutting)':'小型霜见雪关扉·切割','Pyrotechnic Strike: Reprised':'礼花术弹·重奏','Illusory Bubble (Break)':'泡影破裂','Normal (Right)':'普通攻击·右侧','Normal (Left)':'普通攻击·左侧','Condensed Cluster Beam':'集束型冷凝射线','Radish (Skill)':'月桂·抛掷型·白玉萝卜','Radish (Burst)':'桂子仙机·白玉萝卜','Aurous Blaze (Initial)':'琉金火光·初始伤害','Lumi Pound-Pound Pummeler':'露米捶捶乱打','Sink With Thee':'终奏·伴尔沉沦',
 "Baizhu's C2: Healing":"动静精明·治疗（命之座第2层）","Alyosha":"阿罗夏","Balemoon Bloodfire":"厄月血火","Melody Loop":"歌声之环","Let the Show Begin♪ (Melody Loop)":"演唱，开始♪·歌声之环","Verification":"定格·全方位确证·治疗","Still Photo: Kamera":"定格·全方位确证·相机","Burning Shadowhunt Shell":"焕光追影弹","Fluttering Hasode (Upward Sweep)":"羽袖一触·上挑攻击","Fluttering Hasode (Tamato)":"羽袖一触·袖","Fluttering Hasode (Kinu)":"羽袖一触·绢","Drunken Mist":"最烈特调·酒雾","Denial of Darkness":"转变·黑度之否","As the Stars Smolder":"黑度法·如星阴燃","Lumidouce Case (Level 2)":"柔灯之匣·二阶攻击","Lumidouce Case (Level 3)":"柔灯之匣·三阶攻击","Cleardew Cologne":"清露香氛","Pressurized Collapse":"风压坍陷风涡","Fully-Charged Aimed Shot (Hurricane Arrow)":"飓烈箭","Arcane Light (0 dmg)":"幽焰显迹（无伤害）","Salon Solitaire: Ousia Bubble":"孤心沙龙·荒性泡沫","Salon Member: Surintendante Chevalmarin":"海薇玛夫人","Salon Member: Mademoiselle Crabaletta":"谢贝蕾妲小姐","Salon Member: Gentilhomme Usher":"乌瑟勋爵","Furina C6 Ousia Heal":"荒性·治疗（命之座第6层）","Charge Ousia":"重击·荒性","Singer of Many Waters":"众水的歌者","Ice Lotus":"冰莲","Crystal Collapse":"岩晶崩破","Warming Up":"热身效应","Additional Healing":"额外治疗","Dandelion Field":"蒲公英领域","Dandelion Breeze (In/Out)":"蒲公英之风·进出领域","Starward Sword (Consecutive Slash)":"天街巡游·连斩","Thunderclap Slash":"雷暴连斩","Jumpy Dumpty (Bounce)":"蹦蹦炸弹·弹跳","Swallow-Wisp Pinion Dance: Detect":"凤缕随翦舞·命中判定","Starlight Slug":"星光弹","Prop Surplus":"隐具余数","Eagleplume":"鹰翎","Mirror Reflection of Doom (Explode)":"水中幻愿·虚影破裂","Illusory Bubble":"泡影","Arcane Projection: Unity":"奥迹造影·协同攻击","Arcane Projection":"奥迹造影","Normal (Twirl)":"普通攻击·旋转","Starshatter (Jade Screen Gems)":"天权崩玉·璇玑屏宝石","Breastplate (Attack)":"护心铠·命中治疗","Hypersense":"显象超感","Fortune-Preserving Talisman":"度厄真符","Herald of Frost (Attack)":"寒病鬼差·命中治疗","Fortune-Preserving Talisman (Talisman application)":"度厄真符·施加","Bombardment":"轰炸","Sweeping Fire":"扫射","Condensed Beam":"重击·冷凝射线","Ceremonial Garment":"仪来羽衣","Bolstering Bubblebalm Healing":"激愈水球·治疗","Charged Attack (Follow-Up Strike)":"重击·追击","Chilling Penalty":"严寒的惩裁","Radish C6":"超厉害·大萝卜","Mega Radish":"超厉害·大萝卜","Snack Pick-Up Lowest Heal (C4)":"拾取点心·治疗（命之座第4层）","Snack Pick-Up":"拾取点心","Dreamdrifter Continuous Attack":"梦浮·持续攻击","Horn of Spring's Call":"唤春角笛",
 'stats-check':'角色属性结算','Eye of Stormy Judgement':'神变·恶曜开眼','Eye of Stormy Judgement (Strike)':'恶曜之眼·协同攻击','Musou Shinsetsu':'奥义·梦想真说·梦想一刀',
 'Guhua Sword: Raincutter':'古华剑·裁雨留虹·剑雨','Xingqiu Orbital':'雨帘剑·水元素附着','Guoba':'锅巴出击·喷火','Pyronado':'旋火轮',
 'Stone Stele (Hold)':'地心·长按','Stone Stele (Initial)':'地心·岩脊生成','Stone Stele (Tick)':'地心·岩脊共鸣','Stone Stele':'地心·岩脊','Exquisite Throw':'玄掷玲珑·协同攻击','Depth-Clarion Dice':'渊图玲珑骰','Breakthrough Barb':'破局矢',
 'Paramita (0 dmg)':'蝶引来生·彼岸蝶舞（无伤害）','Paramita Papilio':'蝶引来生','Blood Blossom':'血梅香','Spirit Soother (Low HP)':'安神秘法·低生命值',
 'Tri-Karma Purification':'灭净三业','Tri-Karma Purification: Karmic Oblivion':'灭净三业·业障除','Grass Ring of Sanctification':'越祓草轮','Grass Ring of Sanctification Healing':'越祓草轮·治疗','Sanctifying Ring':'越祓雷草之轮','Thundergrass Mark':'雷草标',
 'Hymn of Hunting':'圣言述咏·终宵永眠','Frostgrove Sanctuary':'霜林圣域','Normal C6 Pale Hymn':'苍色祷歌·普通攻击（命之座第6层）',
 'Universal Diagnosis Healing':'太素诊要·治疗','Seamless Shield Healing':'无郤气护盾·治疗','Spiritvein Damage':'灵气脉','Seamless Shield':'无郤气护盾','Zhongli Skill':'玉璋护盾','ZhongliSkill':'岩脊',
 'Charged Attack: Equitable Judgment':'重击·衡平推裁','Sourcewater Droplets Healing':'源水之滴·治疗','O Tides, I Have Returned: Skill DMG':'潮水啊，我已归来·技能伤害','O Tides, I Have Returned: Waterfall DMG':'潮水啊，我已归来·水瀑',
 'Spiritbreath Thorn':'灵息之刺','Surging Blade':'流涌之刃','Sunfell Slice':'燔天之时·坠日斩','Rings of Searing Radiance':'焚曜之环','Flamestrider':'驰轮车','Flamestrider Sprint':'驰轮车·冲刺','Flamestrider Charged Attack (Cyclic)':'驰轮车·重击循环','Flamestrider Charged Attack (Final)':'驰轮车·重击终结',
 'Kazuha Slash (DoT)':'万叶之一刀·流风秋野持续伤害','Kazuha Slash (Absorb DoT)':'万叶之一刀·附加元素伤害','High Plunge':'下落攻击·高空坠地冲击','Low Plunge':'下落攻击·低空坠地冲击','Plunge Collision':'下落攻击·下坠期间','Plunge':'下落攻击',
 'Fully-Charged Aimed Shot':'满蓄力瞄准射击','Aimed Shot':'瞄准射击','Charge Attack':'重击','Charge':'重击','Charged Attack':'重击','Normal Attack':'普通攻击','Turbo Twirly':'冲天转转','Talisman Spirit':'箓灵','Starwicker Heal':'竹星·治疗',
 'Lea Lotus Lamp':'草灯莲','Falling Thunder':'威光落雷','Baron Bunny':'兔兔伯爵','Fiery Collapse':'炽火崩破','Bake-Kurage':'化海月','Sesshou Sakura Tick':'杀生樱','Tenko Thunderbolt':'天狐霆雷','Frostgnaw':'霜袭','Glacial Waltz':'凛冽轮舞','Cold-Blooded Strike':'冷血之剑',
 'Oz':'奥兹','Shrine of Maya':'摩耶之殿','Gust Surge':'风息激荡','Chihayaburu':'千早振','Lemniscatic Wind Cycling':'风轮两立','Bane of All Evil':'靖妖傩舞',
 'Boom-Boom Strike':'嘭嘭轰击','Windsunder Arrow':'飓风箭','Windsunder Arrow (C1)':'弦发的苍风·追踪箭',
 'Skyward Sonnett':'高天之歌','Prism Shot':'棱晶弹','Jade Screen':'璇玑屏','Starshatter':'天权崩玉','Clusterbloom Arrow':'藏蕴花矢','Spiritvein':'灵气脉','Healing':'治疗','Bloom Damage':'绽放','Bountiful Core':'丰穰之核','Shatter':'碎冰',
 'Charged Attack: Equitable Judgment (C6)':'重击·衡平推裁·洪流（命之座第6层）','System':'系统','Hurt':'受到伤害','Enemy Attack':'敌人攻击','Physical':'物理伤害',
};
const cnSuffix={windfavored:'优风倾姿',enhanced:'强化',press:'点按',tap:'点按',hold:'长按',initial:'初始伤害',tick:'持续伤害',dot:'持续伤害',absorb:'附加元素伤害',absorbed:'附加元素伤害',absorbdot:'附加元素持续伤害',strike:'协同攻击',slash:'斩击',final:'终结',finisher:'终结',explosion:'爆炸',blossom:'生灭之花',heal:'治疗',healing:'治疗',lowhp:'低生命值',highhp:'高生命值',skill:'元素战技',burst:'元素爆发',statssnapshot:'属性记录',statsnapshot:'属性记录',normal:'普通攻击',charged:'重击',chargedattack:'重击',normalattack:'普通攻击',hit:'命中',start:'起手',auracheck:'元素附着判定',left:'左侧',right:'右侧',strong:'强化',summon:'召唤',coordinatedattack:'协同攻击'};
const cnById={
 nilou:{'Dance of Haftkarsvar':'七域舞步','Dance of Abzendegi: Distant Dreams, Listening Spring':'浮莲舞步·远梦聆泉',
   'Luminous Illusion':'水月','Water Wheel':'水轮','Tranquility Aura':'净天水环','Lingering Aeon':'永世流沔'},
 columbina:{'Skill (DoT)':'引力涟漪·持续伤害','Skill':'万古潮汐','Burst':'她的乡愁'},
 xiao:{'High Plunge':'卷积微尘·高空坠地冲击','Low Plunge':'卷积微尘·低空坠地冲击'},

};
const cnLookup=(id,s)=>{
 const k=cnKey(s);
 return cnById[id]?.[s]||cnExact[s]||cnReaction(s)||lexCN.local[id]?.[k]||lexCN.global[k]||lexCN.gear[k]||lexCN.art[k]||'';
};
function cnSource(id,raw,tag,depth=0){
 const avatar=chars[id]?.avatar;
 if(avatar?.base)return cnSource(avatar.base,raw,tag,depth);
 if(avatar&&Object.values(avatar.moves).some(m=>m.name===raw))return raw;
 if(id==='sandrone'&&raw==='Power Overdrive')return '重击·功率过载';
 if(id==='sandrone'&&raw==='Convective Inhibition Ray')return '负温聚能光束';
 let s=String(raw??'').trim(),m,zh;
 if(depth>6)return '其他效果';
 const sub=v=>cnSource(id,v,tag,depth+1);
 if(!s)return cnAttackTypes[tag]||'其他效果';
 if(s==='元素战技'||s==='元素爆发')return cnTalent(id,s==='元素战技'?1:2);
 if(/^[^a-zA-Z]+$/.test(s))return s;
 if((zh=cnLookup(id,s)))return zh;
 // These two character implementations already number their normal hits
 // from one. Both contacts of the third attack share a single stage.
 if((id==='nefer'||id==='kachina')&&(m=s.match(/^Normal ([1-9]\d*)$/)))return '普通攻击'+cnPart(+m[1]);
 if(id==='lauma'&&s==='Hymn of Eternal Rest (Hold)')return cnTalent(id,1)+'·长按';
 if((m=s.match(/^(.*) \(([^()]+)\)$/))&&cnReaction(m[2])&&!m[1].includes('Gravity Interference'))return sub(m[1])+'（'+cnReaction(m[2])+'）';
 if(s==='Fatal Blossom (C2)')return '显生之宙·生灭之花';
 if((m=s.match(/^Phantasm Performance \((Nefer|Shade) (\d+)\)$/)))return '幻戏·'+(m[1]==='Shade'?'虚影':'自身')+cnPart(m[2]);
 if((m=s.match(/^Gravity Interference \(([^)]+)\)/)))return '引力干涉·'+(cnReaction(m[1])||'月曜反应');
 if((m=s.match(/^(Pactsworn Pathclearer|Fiery Passion|Sturm und Drang)(?: Normal)? (\d+|Charge)$/)))return ({'Pactsworn Pathclearer':'启途誓使','Fiery Passion':'炽热激情','Sturm und Drang':'狂飙突进'})[m[1]]+'·'+(m[2]==='Charge'?'重击':'普通攻击'+cnPart(+m[2]+1));
 if((m=s.match(/^Kindling \(C6\) - N(\d+)/)))return '焰硝矢·普通攻击'+cnPart(+m[1]+1)+'（命之座第6层）';
 if((m=s.match(/^Musou Isshin \(Charge Attack (\d+)\)/)))return '梦想一心·重击'+cnPart(+m[1]+1);
 if((m=s.match(/^Musou Isshin (\d+)(?:[-.](\d+))?/)))return '梦想一心·普通攻击'+cnPart(+m[1]+1)+(m[2]?'·第'+(+m[2]+1)+'击':'');
 if(id==='nilou'&&(m=s.match(/^(Sword Dance|Whirling Steps) (\d+)$/)))return (m[1]==='Sword Dance'?'剑舞步':'旋舞步')+'·第'+cnPart(+m[2]+1);
 if((m=s.match(/^Pyronado Hit (\d+)/)))return '旋火轮·'+cnPart(m[1])+'挥舞';
 if((m=s.match(/^Guhua Sword: Fatal Rainscreen (\d+)/)))return '古华剑·画雨笼山·'+cnPart(+m[1]+1);
 if((m=s.match(/^(?:Normal(?: Attack)?|Attack|Charge(?:d)?(?: Attack)?)(?: \(Skill\))? (\d+)(?:[.-](\d+))?$/i)))return (s.includes('(Skill)')?cnTalent(id,1)+'·':'')+(/charge/i.test(m[0])?'重击':'普通攻击')+cnPart(+m[1]+1)+(m[2]!=null?'·第'+(+m[2]+1)+'击':'');
 // These native names carry a zero-based combo step, not a one-based hit ordinal.
 if((m=s.match(/^(Blade Roller|Dusk Bolt|Shunsuiken|Loop Shot|Swift Hunt \((?:Normal shot|Piercing Shot)\)) (\d+)$/)))return sub(m[1])+'·第'+(+m[2]+1)+'击';
 if((m=s.match(/^Flamestrider Normal (\d+)/)))return '驰轮车·普通攻击'+cnPart(+m[1]+1);
 if((m=s.match(/^(.*?)(?: \(| )(C[1-6]|A[14])\)?$/i)))return sub(m[1])+'（'+(/c/i.test(m[2])?'命之座第'+m[2][1]+'层':cnTalent(id,m[2][1]==='1'?3:4))+'）';
 if((m=s.match(/^(.+?) \(([^()]+)\)$/))){
   let k=cnKey(m[2]),p=cnSuffix[k]||cnReaction(k)||cnLookup(id,m[2]);
   if(chars[k])return sub(m[1]);
   if(/^(?:hit|strike)\d+$/.test(k))p=cnPart(k.replace(/\D/g,''));
   if(/^(?:initial|tick)\d+$/.test(k))p=(k.startsWith('initial')?'初始伤害':'持续伤害')+cnPart(k.replace(/\D/g,''));
   if(p)return sub(m[1])+'·'+p;
 }
 if((m=s.match(/^(.+?) (?:Hit )?(\d+)$/i)))return sub(m[1])+'·第'+(+m[2]||1)+'击';
 if((m=s.match(/^(.+?)(?:: | )(Healing|Heal|DMG|Initial Damage|Skill Damage|Coordinated Attack|Damage)$/i)))return sub(m[1])+(/heal/i.test(m[2])?'·治疗':/coordinated/i.test(m[2])?'·协同攻击':'');
 if(/^skill$|^elemental skill$|^元素战技$/i.test(s))return cnTalent(id,1);
 if(/^burst$|^elemental burst$|^元素爆发$/i.test(s))return cnTalent(id,2);
 if(/^normal$/i.test(s))return '普通攻击';
 if(/^charge[d]?$/i.test(s))return '重击';
 if(/^低|[\u4e00-\u9fa5]/.test(s))return s;
 if(tag===4||tag===5||/skill|elemental art/i.test(s))return cnTalent(id,1)+(tag===5?'·长按':'');
 if(tag===6||/burst/i.test(s))return cnTalent(id,2);
 if(tag===1||/normal/i.test(s))return cnTalentFull(id,0);
 if(tag===2||/charge/i.test(s))return '重击';
 if(tag===3||/plunge/i.test(s))return '下落攻击';
 return cnAttackTypes[tag]||'角色效果';
}
const cnEffects={
 'polestar-field':'极星辉域','polestar-field-cryo':'极星辉域·冰元素伤害加成','polestar-field-electro':'极星辉域·雷元素伤害加成','polestar-field-phys-shred':'极星辉域·物理抗性降低','polestar-field-icd':'极星辉域·冻存间隔','radiance-stellar-swirl':'辉映·星扩散',
 'alhaitham-projection':'琢光镜·光幕攻击','aloy-coil':'线圈','alyosha-hunters-precision-atkp':'弋猎·攻击力提升','alyosha-ssc':'阿罗夏·星超导','alyosha-hunters-mark':'弋猎印记','alyosha-hunters-precision':'阿罗夏·弋猎','arlecchino-passive':'阿蕾奇诺·固有天赋','directive':'血偿勒令','directive-limit':'血偿勒令·上限','masque-of-the-red-death':'红死之宴','chev':'夏沃蕾','chev-arkhe':'流涌之刃','opal-fire-state':'伊兹帕帕·白燧','c4-skull':'宿灵之髑·黑星','dahlia-favonian-favor':'西风之眷','dahlia-na-stack':'西风之眷·普通攻击叠层','durin-essential-transformation':'肇象熔炼','denial-of-darkness':'转变·黑度之否',
 'lumidouce-arkhe':'灵息之刺','lumidouce-case':'柔灯之匣','lumidouce-scent-reset':'柔灯之匣·香韵重置','skill':'元素战技','escoffier-aligned':'流涌之刃','oz-active':'奥兹','manifest-flame':'幽焰显迹','center-of-attention':'万众瞩目','furina-fanfare-debounce':'气氛值·触发间隔','ganyu-field':'降众天华·领域','warming-up':'热身效应','precise-movement':'标准动作','tonicshot-tap-healing':'援护射击·治疗','haunted-night-oriole-song':'夜莺之歌','jahoda-shadow-pursuit':'掠影追袭','jean-base':'风压剑','jean-extra':'风压剑·额外','keqingstiletto':'雷楔','kirara-kick':'呜喵町飞足','kirara-cardamoms-expired':'猫草豆蔻·消失','a1-spark':'爆裂火花','kleeq':'轰轰火花','sara-attack-buff':'乌羽·攻击力提升','leap-back':'向后腾跃','lauma-spirit-envoy':'灵使化形','layla-particle-icd-1':'飞星·元素微粒生成间隔一','layla-particle-icd-2':'飞星·元素微粒生成间隔二',
 'lynette-aligned':'流涌之刃','lyney-grinmalkinhat':'怪笑猫猫帽','lyney-aligned':'灵息之刺','mavuika-fighting-spirit-na':'普通攻击命中积攒战意','soulwind':'灵风','detector-buff':'侦明·物理伤害加成','eagleplume':'鹰翎','mona-omen':'星异','mona-bubble':'泡影','omen-debuff':'星异·受到伤害提升','silent-contemplation':'默观颂祷','odette-dance-double':'独舞倒影','odette-snow-swans-dream':'雪鹄之梦','supersonic-oculus':'超音灵眼','qiqi-revelation-ssc':'七七·星超导','qiqi-revelation-ssw':'七七·星扩散','qiqi-talisman':'度厄真符','kokomi-passive':'庙算无遗','shenhe-quill':'冰翎','sigewinne-bubble-tier':'激愈水球·层级','sigewinne-convalescence':'静养计数','sigewinne-aligned':'流涌之刃','vijnanasuffusion':'通塞识','rainbow-crash':'虹色坠击','follow-up':'逐击','diligent-refinement':'精进勇猛','windfavored-state':'优风倾姿','wriothesley-lose-hp':'强化斥逐拳·消耗生命值','wriothesley-ousia':'流涌之刃',
 'cloud-transmogrification':'鹤云幻化','xianyun-airborne-buff':'闲云·空中增益','yae_oldest_totem_expiry':'杀生樱·最早消失时间','yanfei-seal':'丹火印','yuegui':'月桂','aurous-blaze':'琉金火光','mizuki-revelation-share-em':'梦见月瑞希·元素精通加成','mizuki-swirl-buff':'梦浮·扩散伤害提升','dreamdrifter-state':'梦浮','kachina-turbo-twirly':'冲天转转','kachina-turbo-drill-field':'超级钻钻领域','linnea-super-power':'露米·超厉害形态','lohen-strategy':'奇谋','anastasya-medal':'荣勋','anastasya-new-world':'致新世界','anastasya-stellar-base':'星耀祝礼·无染复临','danica-protection':'净世卫仪·御前护卫','danica-servant':'应是扫除之日','danica-conduct':'净世卫仪·清扫者','danica-stellar-base':'星耀祝礼·纤毫不遗','danica-electro-shred':'古海浪的咏歌·雷','danica-radiant-shred':'古海浪的咏歌·辉映','danica-cryo-shred':'古海浪的咏歌·冰','adventurer-2pc':'冒险家·二件套','luckydog-2pc':'幸运儿·二件套','travelingdoctor-2pc':'游医·二件套','travelingdoctor-4pc':'游医·四件套','tinymiracle-2pc':'奇迹·二件套','tinymiracle-4pc':'奇迹·四件套','prayersforillumination-1pc':'祭火之人·附着时间缩短','prayersfordestiny-1pc':'祭水之人·附着时间缩短','prayersforwisdom-1pc':'祭雷之人·附着时间缩短','prayerstospringtime-1pc':'祭冰之人·附着时间缩短','epochaladvent-2pc':'肇史之遗·二件套','epochaladvent-4pc':'肇史之遗·星火','empyreansojourn-2pc':'遥天奉翠华引·二件套','empyreansojourn-4pc':'遥天奉翠华引·四件套','vesna-formation':'巡风列装','mitya-overload':'超载模式',
 'na-ca-on-hit':'普通攻击或重击命中',
 'pyro-res':'元素共鸣·热诚之火','hydro-res':'元素共鸣·愈疗之水','geo-res':'元素共鸣·坚定之岩','cryo-res':'元素共鸣·粉碎之冰','dendro-res':'元素共鸣·蔓生之草','electro-res':'元素共鸣·强能之雷','anemo-res':'元素共鸣·迅捷之风',
 'raiden-e':'恶曜之眼','raidenburst':'梦想一心','xingqiu-orbital':'雨帘剑','bennett-field':'鼓舞领域','xianglingguoba':'锅巴','xlc6':'大龙卷旋火轮','paramita':'彼岸蝶舞','blood-blossom':'血梅香','kuki-e':'越祓草轮','nahida-e':'蕴种印','nahida-q':'摩耶之殿','nahida-q-within':'摩耶之殿·领域内','utility-dash':'冲刺','engulfing-er':'薙草之稻光·元素充能效率','homa':'护摩之杖','favonius':'西风系列·顺风而行','sacrificial':'祭礼系列·气定神闲',
 'columbina-gravity':'引力干涉','columbina-q':'月之领域','columbina-skill':'引力涟漪','moonridge-dew':'山月草露','ascendant-gleam':'月兆·满辉','nefer-shadow-dance':'影舞','nefer-seed-window':'诳言之核','nefer-veil-em-buff':'伪秘之帷·元素精通','nefer-burst-veil-bonus':'伪秘之帷·元素爆发伤害提升','nefer-a4-dew-rate':'尘沙的女儿·草露生成速度','nefer-a4-dew-window':'尘沙的女儿·草露生成时间','lauma-pale-hymn-burst':'苍色祷歌','lauma-frostgrove-sanctuary':'霜林圣域','light-for-the-frosty-night':'奉向霜夜的明光','lauma-skill-shred-dendro':'霜林圣域·草元素抗性降低','lauma-skill-shred-hydro':'霜林圣域·水元素抗性降低','gleaming-moon-intent':'穹境示现之夜','gleaming-moon-devotion':'纺月的夜歌','reliquary-cr':'真语秘匣·暴击率','reliquary-secretoflies':'真语秘匣·伪言之秘','reliquary-moonoftruth':'真语秘匣·真识之月','nightsoul-blessing':'夜魂加持','nightsoul-burst':'夜魂迸发','mavuika-cdc-lockout':'驰轮车·重击衔接限制','neuvillette-aligned':'灵息之刺','traveler-story-quest-buffs':'旅行者·任务强化','abundance-amulet':'丰穰勾玉','baizhu-a1-heal-bonus':'五运终天·治疗加成','baizhu-a1-dendro-dmg':'五运终天·草元素伤害加成',
};
const cnSets={nob:'昔日宗室之仪',noblesse:'昔日宗室之仪',tom:'千岩牢固',gd:'饰金之梦',dm:'深林的记忆',crimson:'炽烈的炎之魔女',crimsonwitch:'炽烈的炎之魔女',emblem:'绝缘之旗印',vv:'翠绿之影',cw:'炽烈的炎之魔女',mh:'逐影猎人',gt:'黄金剧团'};
const cnActorAliases={yae:'yaemiko',xl:'xiangling',amc:'aetheranemo',dmc:'aetherdendro',gmc:'aethergeo',emc:'aetherelectro',geotraveler:'aethergeo'};

// The recipient of a team effect is often not its source. Resolve the
// declared status before interpreting generic suffixes like -a1 or -cd.
const cnStatusNames={
 'sourcewater-droplet':'源水之滴',
 'nilou-a1':'折旋落英之庭·金杯的丰馈','nilou-a1-em':'金杯的丰馈·元素精通提升',
 'nilou-a4':'翩舞永世之梦·丰穰之核伤害提升','nilou-c2-hydro':'星天的花雨·水元素抗性降低',
 'nilou-c2-dendro':'星天的花雨·草元素抗性降低','nilou-c6-cr':'断霜的弦歌·暴击率','nilou-c6-cd':'断霜的弦歌·暴击伤害',
 pirouette:'七域舞步·翩转',lunarprayer:'七域舞步·祷月',tranquilityaura:'七域舞步·净天水环',lingeringaeon:'永世流沔',
 'nilou-initial':'七域舞步·起舞','nilou-pirouette':'七域舞步·翩转',
 'bennett-inspiration':'鼓舞领域','chongyun-field':'重华叠霜领域','dehya-field-status':'净焰剑狱',
 'dehya-gold-forged':'熔金铸躯','dehya-jump-kick-window':'炎啸狮子咬·衔接焚落踢',
 'columbina-q-buff':'月之领域·月曜反应伤害提升','furina-burst-damage-buff':'万众狂欢·气氛值·伤害提升',
 'furina-burst-heal-buff':'万众狂欢·气氛值·受治疗加成','xingqiu-unbreakable':'裁雨留虹·雨帘剑维持最大数量',
 'xingqiu-shatter':'雨帘剑·破碎','xilonen-samplers-activated':'源音采样·激活',
 'albedo-empowered-blossoms':'刹那之花·强化','albedo-generate':'魔导秘仪·炼成瑰银',
 'albedo-silver-bonus':'瑰银·魔导角色伤害提升','albedo-silver-jump':'瑰银·下落攻击强化','albedo-solar-bonus':'魔导秘仪·阳华加成',
 'aloy-frozen-wilds':'冰尘雪野','aloy-rushing-ice':'冰驰',rushingice:'冰驰','aloy-strong-strike':'强力攻击',
 'anastasya-particle':'极星圣裁·元素微粒生成间隔','bond-consume':'生命之契·消耗',soukaikanka:'泷廻鉴花',
 'chiori-seize-the-moment':'量体裁衣·当意即妙','clorinde-night-watch':'夜巡',
 'clorinde-arkhe':'狩夜之巡·流涌之刃',glimbrighticdkey:'明烛之影·触发间隔',
 'cyno-together-we-rise':'赛诺·元素精通共享','diluc-keep-normal':'逆焰之刃·保留普通攻击段数',
 'diona-drunkards-farce':'滑稽百出的醉相','diona-revelation':'迪奥娜·魔女的谕示',
 'confirmation-of-purity':'肯定之白','lumidouce-scent':'柔灯之匣·香韵',
 'eula-grimheart':'冷酷之心','eula-grimheart-def':'冷酷之心·防御力提升','eula-grimheart-duration':'冷酷之心·持续时间',
 'eula-icewhirl-shred-phys':'冰涡之剑·物理抗性降低','eula-icewhirl-shred-cryo':'冰涡之剑·冰元素抗性降低',
 'fischl-hexerei-atkp':'魔导秘仪·攻击力提升','fischl-hexerei-em':'魔导秘仪·元素精通提升',
 spearstorm:'北国枪阵','freminet-aligned':'浮冰增压·灵息之刺','freminet-pers-time':'佩伊刻计',
 'freminet-particle-icd-thrust':'浮冰增压·突进·元素微粒生成间隔','freminet-particle-icd-lv4':'高压粉碎·四阶·元素微粒生成间隔',
 'freminet-stalking':'猎影潜袭·潜猎','gaming-man-chai':'猊兽·文仔','jahoda-meowball':'软绒绒猫猫球',
 'jahoda-meowball-flat-energy':'软绒绒猫猫球·恢复元素能量',keqinginfuse:'抵天雷罚·雷元素附魔',
 ajaw:'伟大圣龙库胡勒阿乔',desolation:'噩地的代价','hunters-experience':'猎人心得','kirara-roll':'猫箱急件·冲撞',
 'klee-normal-badge':'魔导秘仪·普通攻击强化','klee-spark-2':'爆裂火花·第2枚','klee-spark-3':'爆裂火花·第3枚',
 'lohen-blade':'破邪之刃','lohen-hexerei':'洛恩·魔导秘仪','lohen-rank':'乘兴','lohen-refund':'欢歌·待返还能量',
 'vesna-shift':'变移','vesna-winter':'理典·冬之凯风','mitya-em':'侦测炉心·元素精通提升',
 'lauma-pale-hymn-moonsong':'月咏·苍色祷歌','linnea-standard-power':'露米·普通形态','lisa-charging':'苍雷·长按蓄力',
 'dreamdrifter-buff':'梦浮·扩散伤害提升','mona-astral-glow':'星辉','mona-bubble-first-ec':'泡影·首次感电',
 'mona-hexerei-astral-glow-vaporize':'星辉·蒸发伤害提升','mona-omen-refresh':'星异·刷新',
 'marked-as-prey':'猎物标记','mualani-guide':'纳塔最好的向导','mualani-momentum':'浪势充能','mualani-surfing':'踏鲨破浪·鲨鲨冲浪板',
 'navia-arkhe':'典仪式晶火·流涌之刃','navia-artillery':'如霰澄天的鸣礼·支援炮击','navia-lcr-shrapnel':'月结晶·裂晶弹片',
 'nefer-slither':'影舞·蛇行','ning-screen':'璇玑屏','odette-dance-double-upgrade':'独舞倒影·强化',
 'prune-hex-self-buff':'魔导秘仪·自身加成','prune-hex-team-buff':'魔导秘仪·队伍加成','prune-tolling-rally':'振铃同心',
 'razor-hexerei':'雷泽·魔导秘仪','razor-sigil':'雷之印','sayu-kick':'风风轮舞踢','sayu-roll':'风风轮',
 'skirk-sever-defense':'至源·受击减伤',riptide:'断流','riptide-flash':'断流·闪',tartagliamelee:'魔王武装·近战状态',
 'tighnari-field-linger':'识果种雷·领域残留','apex-drive':'炽热激情',
 'venti-extension':'风眼·延长','venti-homing':'飓风箭·追踪','venti-secret-rite':'温迪·魔导秘仪',
 'venti-stormeye':'风神之诗·风眼','venti-wherever-a-breeze-blows':'风起之时',
 'yae-revelation':'杀生樱·启示强化','yelan-lifeline-recovery':'络命丝·收束','yelan-lifeline-running':'络命丝·疾走',
 'zibai-radiance-na':'天地忽然身·普通攻击','zibai-radiance-lcr':'天地忽然身·月结晶'
};
// Resolve the compiled command once per actor version without changing any
// matching keys. A new plan can reuse the same slots with different graphs.
const cnEffectNodes=new WeakMap();
function cnNodeLabel(actor,slot,node){
 if(!actor)return '';
 let commands=cnEffectNodes.get(actor);
 if(!commands){
   commands=new Map();
   const collect=(part,x)=>{
     if(!x||typeof x!=='object')return;
     if(x.node&&x.command?.key)commands.set(part+'-'+x.node,x.command.key);
     for(const child of Object.values(x))if(child&&typeof child==='object')collect(part,child);
   };
   for(const [key,v] of Object.entries(actor.traits||{}))collect(key,v);
   for(const [key,v] of Object.entries(actor.moves||{}))collect(key,v.graph);
   cnEffectNodes.set(actor,commands);
 }
 return commands.get(slot+'-'+node)||actor.traitNames?.[slot]||actor.moves?.[slot]?.name||'';
}
function cnEffect(id,key){
 const raw=String(key||'');
 const mark=raw.match(/^(?:blueprint\.jumpAssist\.)?blueprint\.member\.\d+\.\d+\.\d+::(.+)$/);
 if(mark)return mark[1];
 const status=raw.match(/^(?:heal-(?:restriction|conversion)-)?actor-(\d+)-(.+)$/);
 if(status){
   const part=status[2];
   if(raw.startsWith('heal-'))return part+(raw.startsWith('heal-conversion')?'·治疗转化':'·治疗限制');
   const source=actorEffectSources[Number(status[1])];
   const ref=part.match(/^([a-zA-Z0-9_]+)-(.+)$/);
   const label=ref&&cnNodeLabel(source,ref[1],ref[2]);
   if(label)return label;
   if(/[\u3400-\u9fff]/.test(part))return part;
   if(source&&ref)return (source.name||'角色')+'·'+(source.traitNames?.[ref[1]]||'蓝图效果');
 }
 if(/^bp\.mod\.\d+\|/.test(key)){
   const [,step,stat,tag]=key.split('|');
   const name=({ 'heal.received':'受治疗加成','heal.given':'治疗加成','reaction.bonus':'元素反应伤害加成' })[step];
   if(name)return name;
   const attr=stats[stat]||cnFields[stat]||(elements[stat]?cnEle(stat,true)+'伤害加成':'属性修正');
   const action=({normal:'普通攻击',charge:'重击',skill:'元素战技',burst:'元素爆发',plunge:'下落攻击',beam:'冷凝射线'})[tag];
   return (step==='hit.stat'?(action||'命中'):'面板')+'·'+attr.replace(/ %$/,'');
 }
 if(/^whitelake-frostfeather-atk-/.test(key))return '白湖冬羽·攻击力';
 const gear=({'whitelake-frostfeather-stellar':'白湖冬羽·星烁反应暴击伤害','whitelake-frostfeather-energy':'白湖冬羽·恢复元素能量','whitelake-frostfeather-stack-icd':'白湖冬羽·叠层间隔','whitelake-frostfeather-energy-icd':'白湖冬羽·回能间隔',
 'nocturnes-curtain-call-buff-cd':'帷间夜曲·月曜反应暴击伤害','a-teaspoon-of-transcendence-atk':'超越之匙·攻击力','a-teaspoon-of-transcendence-stellar':'超越之匙·星烁反应伤害','a-teaspoon-of-transcendence-stack-icd':'超越之匙·叠层间隔',
 'silverdawn-atk':'白冕的遗礼·攻击力','silverdawn-cd':'白冕的遗礼·星烁反应暴击伤害','silverdawn-energy':'银昼·元素能量','torrentsofspring-atk':'破浪的雷响','torrentsofspring-boost':'侍者的律准·攻击力','torrentsofspring-hit':'侍者的律准·命中强化','torrentsofspring-damage':'侍者的律准·星超导反应伤害','blazinglionfang-atk':'焕生星火·攻击力',
 'starsealededict-cd':'秘星典谕·暴击伤害','starsealededict-crystal':'秘星典谕·晶质调合','starsealededict-stellar':'秘星典谕·星超导暴击伤害','whirlinghymn-heal':'漩流颂歌·治疗加成','whirlinghymn-hp':'漩流颂歌·生命值上限','whirlinghymn-boost':'漩流颂歌·效果提升'})[key];
 if(gear)return gear;
 if(/^whirlinghymn-atk-/.test(key))return '漩流颂歌·攻击力';
 if(/^whirlinghymn-stack-/.test(key))return '漩流颂歌·告真的蜜酿';
 if(/^flower-4pc-buff-/.test(key))return '乐园遗落之花·四件套叠层';
 const s=String(key||'').toLowerCase().trim().replaceAll(' ','-'),k=cnKey(s);
 if(!k&&s)return s;
 let m,base=cnStatusNames[s]||cnEffects[s]||lexCN.gear[k]||lexCN.art[k];
 if(base)return base;
 if(s.endsWith('-plunge-available'))return '可施放下落攻击';
 if(s==='a1')return cnTalent(id,3);
 if(s.startsWith('traveler')&&chars['aether'+s.slice(8)])return cnActor('aether'+s.slice(8));
 if(s==='travelerelectroburst')return cnTalent('aetherelectro',2);
 if((m=s.match(/^(.+?)-?(2|4)pc(.*)/))){
   const p=cnKey(m[1]);return (cnSets[p]||lexCN.art[p]||'圣遗物')+'·'+m[2]+'件套'+(/icd/.test(m[3])?'·触发间隔':/stack/.test(m[3])?'·层数':'');
 }
 if((m=s.match(/^(\w+-res)-(\d+|hpp)$/)))return cnEffect(id,m[1])+(/^\d/.test(m[2])?'·元素精通 +'+m[2]:'');
 if((m=s.match(/^(.+?)-party-\w+$/)))return cnEffect(id,m[1])+'·队伍加成';
 if((m=s.match(/^(.+?)-(particle-icd|ball-icd|icd|cd|timer|hp|er|em|cr|dmg|atk-buff|buff|reaction|stacks)$/))){
   const suffix={'particle-icd':'元素微粒生成间隔','ball-icd':'元素微粒生成间隔',icd:'触发间隔',cd:'冷却时间',timer:'持续时间',hp:'生命值上限',er:'元素充能效率',em:'元素精通',cr:'暴击率',dmg:'伤害提升','atk-buff':'攻击力提升',buff:'增益',reaction:'元素反应加成',stacks:'层数'};
   return cnEffect(id,m[1])+'·'+suffix[m[2]];
 }
 if((m=s.match(/^(.+?)(?:-?(burst|skill|(?<=-)e|(?<=-)q|a1|a4|c[1-6]|press|hold|pyro|cryo|hydro|dendro|electro|anemo|geo|physical))(?:-(.*))?$/i))){
   if(!s.includes("-")&&!lexCN.actors[cnKey(m[1])]&&!cnActorAliases[cnKey(m[1])])return cnLookup(id,s)||cnActor(id)+"·角色效果";
   let who=lexCN.actors[cnKey(m[1])]||cnActorAliases[cnKey(m[1])]||(chars[cnKey(m[1])]?cnKey(m[1]):id),v=m[2],extra=m[3]||'';
   if(elements[v])return (who==='zhongli'?'玉璋护盾':cnActor(who))+'·'+cnEle(v,true)+'抗性降低';
   if(v[0]==='c')return cnTalent(who,7+Number(v[1]))+'（命之座第'+v[1]+'层）'+(/^\d-stack/.test(extra)?'·'+extra[0]+'层':'');
   return cnTalent(who,({a1:3,a4:4,e:1,skill:1,q:2,burst:2})[v]||1)+(({press:'·点按',hold:'·长按'})[v]||'');
 }
 if(k.endsWith('icd'))return cnEffect(id,s.slice(0,-3))+'·触发间隔';
 if(lexCN.actors[k]||chars[k]||cnActorAliases[k])return cnActor(cnActorAliases[k]||k);
 return cnLookup(id,s)||cnSets[k]||(id?cnActor(id)+'·角色效果':'战斗效果');
}
function cnShield(name){
 if(typeof name==='string'&&/[\u3400-\u9fff]/u.test(name))return name;
 const k=cnKey(name),el=k.match(/(pyro|hydro|electro|cryo)/);
 return ({baizhuseamlessshield:'无郤气护盾',icypawsshield:'猫爪护盾',frozenkissshield:'极寒的轻吻',openingflourishshield:'旋云开相',sacredriteheronssanctumshield:'圣仪·苍鹭庇卫',tidecallershield:'捉浪',xinyanskill:'热情拂扫',swallowwisppiniondanceshield:'凤缕护盾',opticalflowshieldbarrier:'光流屏障护盾',devotionshield:'全心全意',radiantpsaltershield:'纯耀的祷咏',dawnfrostdarkstarshield:'白曜护盾',seabeastsscourgeshield:'鱼龙沉四方',zhongliskill:'玉璋护盾',noelleskill:'护心铠',dionaskill:'猫爪护盾',baizhuburst:'无郤气护盾',laylaskill:'安眠帷幕',thomaskill:'炽火大铠',yanfeic4:'丹书金铁券',crystallize:'结晶护盾'})[k]||(el?cnEle(el[1],true)+'结晶护盾':cnLookup('',name)||'护盾');
}
function cnAggregate(r,i,key){
 const base=key.replace(/ \((?:vaporize|melt|aggravate|spread)\)$/i,'');
 return cnSource(r.team[i]?.id,key,r.sourceTags[i]?.get(base));
}
const cnCharEvents={
 "travelerelectro Q proc'd":"雷轰电转·威光落雷","travelerelectro Q (active) on icd":"威光落雷·触发冷却中","geo-traveler field ticking":"岩潮叠嶂·领域效果判定","Mirror count is 0, omitting reduction":"没有可消耗的琢光镜","mirror decrease ignored, src diff":"琢光镜已刷新，本次不减少","nightsoul ended, falling":"夜魂加持结束，开始下落","kinu spawned":"唤出简易自动制御人形·绢","kinu killed on attack":"绢攻击后退场","scent generated":"产生香韵","scent reset":"香韵重置","Oz not removed, src changed":"奥兹已重新召唤","No valid aura detected, omiting sedation mark":"元素附着不满足条件，未施加镇静标记","jean self swirling":"自身触发扩散","Lynette Bogglecat Box added":"召唤惊奇猫猫盒","Lyney Grin-Malkin Hat added":"生成怪笑猫猫帽","Lyney Grin-Malkin Hat removed":"怪笑猫猫帽退场","switching to ring state":"切换至焚曜之环","mona bubble on target":"对敌人施加泡影","adding star jade":"获得星璇","CA started with Decode (0.00)":"施放重击·解算功率为零","Skill Tick Debug":"元素战技持续效果判定","No valid aura detected, omiting iris":"元素附着不满足触发条件","adding delay due to falling":"下落导致动作延后","sky kitsune tick at level":"杀生樱·当前位阶判定","sky kitsune thunderbolt":"天狐霆雷降下","yanfei gained max seals":"获得最大数量的丹火印","yanfei gained a seal from normal attack":"普通攻击命中，获得丹火印","yanfei charge attack consumed seals":"重击消耗丹火印","Yuegui (Throwing) summoned":"召唤月桂·抛掷型","Yuegui (Jumping) summoned":"召唤月桂·弹跳型","Yuegui (Jumping) removed":"月桂·弹跳型退场","breakthrough state deleted":"破局状态结束","cloud task":"梦见风名物点心·生成判定","Snack spawned":"生成梦见风名物点心","Picked up snack":"拾取梦见风名物点心",
 'breakthrough state added':'进入破局状态',
 'starting hp set':'设定初始生命值','Applying orbital':'生成雨帘剑','orbital applied':'雨帘剑生效','orbital checking tick':'雨帘剑·水元素附着判定','orbital ticked':'雨帘剑·水元素附着','orbital duration extended':'延长雨帘剑持续时间','resolve stacks gained':'积攒愿力','resolve stacks':'诸愿百眼之轮·愿力','a4 energy restore stacks':'殊胜之御体·元素能量恢复加成','bennett field ticking':'鼓舞领域·效果判定','bennett field - adding attack':'鼓舞领域·提升攻击力','Stele added':'创造岩脊','Stele checking for tick':'岩脊·共鸣判定','Stele ticked':'岩脊引发共鸣','marked by Lifeline':'络命丝标记敌人','damaging marked target':'络命丝引爆标记','burst activated':'元素爆发生效','Blood Blossom checking for tick':'血梅香·伤害判定','Blood Blossom ticked':'血梅香造成伤害','tri-karma cd reduced':'灭净三业触发间隔缩短','Bell activated':'生成越祓草轮','Bell ticking':'越祓草轮·持续效果',
 'nefer seed of deceit created':'生成诳言之核','nefer seeds of deceit absorbed':'吸收诳言之核','nefer adding lunarbloom base damage':'奈芙尔·提升月绽放基础伤害','lauma adding lunarbloom base damage':'菈乌玛·提升月绽放基础伤害','lauma pale hymn consumed':'消耗苍色祷歌','columbina adding lunar base damage':'哥伦比娅·提升月曜反应基础伤害','Adding columbina burst react bonus':'月之领域·提升月曜反应伤害','moonridge dew timer reset':'山月草露·重置生成计时','fighting spirit consumed':'消耗战意','switching to bike state':'切换至驰轮车','enter nightsoul blessing':'进入夜魂加持状态','exit nightsoul blessing':'退出夜魂加持状态','consume nightsoul points':'消耗夜魂值','generate nightsoul points':'获得夜魂值','clear nightsoul points':'清空夜魂值','Mav cancelled charge cancel':'驰轮车·重击衔接判定','xiao burst damage bonus':'靖妖傩舞·伤害提升','gained grounded':'落地','Bond of Life changed':'生命之契变化','infusion added':'获得元素附魔','performing CA':'施放重击','Oz activated':'召唤奥兹','Oz ticked':'奥兹发动攻击','Summoned Salon Solitaire':'召唤沙龙成员','Summoned Singer of Many Waters':'召唤众水的歌者','Gained Fanfare':'获得气氛值','mirror overflowed':'琢光镜数量已达上限','amber exploding bunny':'兔兔伯爵爆炸','travelerelectro abundance amulet generated':'生成丰穰勾玉','barbara heal and wet ticking':'演唱，开始♪·治疗并附着水元素','barbara melody loop ticking':'歌声之环·效果判定','sara attack buff applied':'乌羽·提升攻击力','spawning doll':'唤出人偶','doll attacking':'人偶发动攻击','adding stars':'生成晚星','bullet loaded':'完成装填',
};

// Input, resource consumption and contact can fall on different frames.
// Resolve from the engine's selected branch, never from the current dew count or a later hit.
const cnNeferPhase={
  phantasm_windup:'幻戏·起手',phantasm:'幻戏',held_windup:'长按重击·起手',
  slither:'蛇行',basic:'普通重击',unavailable:'幻戏·未能施放'
};
function cnNeferReason(a){
  if(!a.shadow_dance)return '未处于影舞状态';
  if(!a.remaining)return '幻戏次数已用尽';
  if(a.dew+a.moon_dew===0)return '没有可用草露';
  return '';
}
function cnNeferEvent(a){
  const phase=a.phase,reason=cnNeferReason(a);
  const desc=cnNeferPhase[phase]||'重击';
  if(phase==='phantasm')return '施放幻戏　剩余 '+a.remaining+' 次';
  if(phase==='phantasm_windup')return desc+'　草露 '+a.dew+' · 山月草露 '+a.moon_dew+' · 剩余幻戏 '+a.remaining;
  return desc+(reason?'（'+reason+'）':'');
}
function cnFrameAction(r,x){
  return x.actionPhase||cnNeferPhase[x.chargePhase]||cnAction(r.team[x.active]?.id,x.state);
}
// Keep display labels separate from the action/state used by the simulator.
// Associate a label with the actor and the individual input, including normals
// that are later combined into a single block in the timeline.
function assignActionLabels(events,blocks,frames){
  const byStart=new Map();
  for(const l of events){
    if(l.event!=='character'||(l.msg!=='blueprint action label'&&l.msg!=='native action label'))continue;
    const a=l.logs, key=l.char_index+'-'+a.input_frame;
    if(!byStart.has(key))byStart.set(key,[]);
    byStart.get(key).push(l);
  }
  if(!byStart.size)return;
  for(const changes of byStart.values()){
    const who=changes[0].char_index,start=changes[0].logs.input_frame;
    const block=blocks.find(b=>b.who===who&&b.start===start);
    const first=changes[0].logs;
    if(block?.n>1&&first.short&&(changes[0].msg==='native action label'||/^attack\d+$/.test(first.slot))){
      block.actionShort=changes[0].logs.short+'×'+block.n;
      block.actionInfo=changes[0].logs.phase.replace(/ · 第\d+段$/,'')+' · 连续攻击 '+block.n+' 段';
    }
    if(block&&block.n===1){
      block.actionShort=changes.at(-1).logs.short;
      block.actionInfo=changes.map((c,j)=>{
        const length=changes[j+1]?.frame-c.frame;
        return c.logs.phase+(length>0?' '+length+' 帧':'');
      }).join(' → ');
    }
    let stage=-1;
    for(let i=start;i<frames.length;i++){
      const x=frames[i];
      if(!x||x.active!==who||x.since!==start)break;
      while(stage+1<changes.length&&changes[stage+1].frame<=i)stage++;
      if(stage>=0)x.actionPhase=changes[stage].logs.phase;
    }
  }
}
function assignNeferCharges(team,events,blocks,frames){
  const who=team.findIndex(c=>c.id==='nefer');
  if(who<0)return;
  const byStart=new Map();
  for(const l of events){
    if(l.char_index!==who||l.event!=='character'||l.msg!=='nefer charge phase')continue;
    const a=l.logs;
    if(!byStart.has(a.input_frame))byStart.set(a.input_frame,[]);
    byStart.get(a.input_frame).push(l);
  }
  for(const block of blocks){
    if(block.who!==who||block.key!=='charge')continue;
    const changes=byStart.get(block.start);
    if(!changes)continue;
    const final=changes.at(-1).logs,first=changes[0].logs;
    block.chargeName=cnNeferPhase[final.phase]||'重击';
    if(final.phase==='phantasm_windup')block.chargeName='幻戏·仅起手';
    const reason=cnNeferReason(final);
    block.chargeInfo=(first.phase==='held_windup'&&final.phase==='phantasm'&&changes.at(-1).frame>changes[1].frame?'蛇行 '+(changes.at(-1).frame-changes[1].frame)+' 帧 → ':'')+block.chargeName+
      (['basic','unavailable'].includes(final.phase)&&reason?'（'+reason+'）':'');
    block.inputLabel=cnNeferPhase[first.phase];
    let stage=0;
    for(let i=block.start;i<frames.length;i++){
      const x=frames[i];
      if(!x||x.active!==who||x.state!=='charge'||x.since!==block.start)break;
      while(stage+1<changes.length&&changes[stage+1].frame<=i)stage++;
      const a=changes[stage].logs;
      x.chargePhase=a.phase;
      if(a.phase==='basic'||a.phase==='unavailable')x.chargeReason=cnNeferReason(a);
    }
  }
}
function cnEvent(r,l){
 if(l.msg==='blueprint action label'||l.msg==='native action label')return '动作阶段 · '+l.logs.phase;
 const a=l.logs||{},id=r.team[l.char_index]?.id,s=l.msg||'',k=l.event,act=x=>cnAction(id,x),src=x=>cnSource(id,x,a['attack-tag']??a.attack_tag),n=cnNumber;
 let m;
 if(a.swap_phase){
   const who=i=>i<1?'未指定':i+' 号位';
   return s+' #'+a.swap_request+' · '+who(a.swap_from)+' → '+who(a.swap_target)+(a.swap_reason==='成功'?'':' · '+a.swap_reason);
 }
 if(a.object_event){
   if(a.object_event==='blocked')return s;
   const text={entryGate:'限制上场',claim:'展开境界',spawn:'召唤',cycle:'启动周期',completed:'达到次数上限',actionEnd:'随动作停止',field:'展开领域',join:'成员进入',leave:'成员离开',grant:'授予领域效果',
     depleted:'生命值耗尽',command:'执行召唤指令',finishing:'退场前',revoke:'撤销领域效果',purge:'驱散领域效果',restore:'补发领域效果',update:'更新领域效果',lost:'失去依附对象',retime:'重排周期',renew:'刷新',expired:'自然到期',replaced:'替换',dismissed:'主动结束'}[a.object_event]||'状态变化';
   return text+' · '+s+' #'+a.object_instance+(a.object_frames>0?(a.object_event==='leave'?' · 宽限 ':' · 剩余 ')+a.object_frames+' 帧':'');
 }
 if(s.startsWith('stellar swirl contributor '))return '星扩散·第 '+s.split(' ').pop()+' 位伤害贡献者';
 if(s==='polestar field created'||s==='polestar field refreshed')return (s.endsWith('created')?'展开':'刷新')+'极星辉域 #'+a.field_id+(a.target!=null?' · 目标 '+a.target:'')+' · 持续 '+(a.field_frames??360)+' 帧';
 if(s==='polestar field ended')return '极星辉域 #'+a.field_id+' 消失 · 清空冻存和加成';
 if(s==='Adding polestar field stored stacks')return '极星辉域 #'+a.field_id+' · 冻存 '+a.new_stacks+'/'+(a.stack_limit??12);
 if(s==='Updating polestar field buff stacks'){
   const bonus=a.stack_bonus!=null?a.stack_bonus*100:a.new_stacks?28+a.new_stacks:20;
   const mult=a.stack_mult??(a.new_stacks?1.4+.05*a.new_stacks:1);
   return '极星辉域 #'+a.field_id+' · 释放 '+a.new_stacks+' 层 · 冰雷伤害加成 '+(+bonus.toFixed(6))+'% · 星超导系数 ×'+mult.toFixed(6).replace(/(\.\d\d\d*?)0+$/,'$1');
 }
 if(s==='stellar vortex converted')return '星辉风旋 #'+a.vortex_id+' 转化为流荡风旋';
 if(s==='stellar vortex charged'||s==='stellar vortex detonated'){
   const kind=a.wandering?'流荡风旋':'星辉风旋';
   const limit=a.stack_limit??6;
   const verb=s.endsWith('charged')?(a.stacks===1?'生成':'强化'):(a.stacks>=limit?'满层引爆':a.remaining>0?'提前引爆':'到期引爆');
   const spec=a.stack_radius!=null?'引爆倍率 ×'+(+a.stack_mult.toFixed(6))+' · 半径 '+(+a.stack_radius.toFixed(6))+' 米':a.stacks>=3?'大风旋':'小风旋';
   return verb+kind+' #'+a.vortex_id+' · '+a.stacks+'/'+limit+' · '+spec;
 }
 if(s==='training target aura')return '木桩 '+a.target+' · '+(a.first?(a.fixed?'持续附着':'开局附着'):'补充附着')+' · '+(a.after||[]).map(cnAura).join('、');
 if(s==='dendro core spawned')return '生成草原核'+(a.core_id!=null?' #'+a.core_id:'')+(a.ability?' · '+src(a.ability):'')+(a.target!=null?' · 目标 '+a.target:'');
 if(s==='bountiful core created')return '草原核转化为丰穰之核 #'+a.core_id;
 if(s==='bountiful core burst')return '丰穰之核迸发 #'+a.core_id;
 if(s==='blueprint dendro core')return ({convertCore:'转化草原核',takeCore:'移除草原核',detonateCore:'引爆草原核'}[a.operation]||'草原核')+' #'+a.core_id+(a.operation==='convertCore'?' · 持续 '+a.duration+' 帧':'');
 if(s==='nefer seed of deceit created')return '草原核 #'+a.core_id+' 转化为诳言之核 #'+a.seed_id;
 if(s==='nefer seeds of deceit absorbed')return '吸收诳言之核 × '+a.absorbed+' · 伪秘之帷 '+a.veil+' 层';
 if(s==='dendro core killed'||s==='dendro core expired')return '草原核迸发'+(s.endsWith('expired')?'（持续时间结束）':'（提前触发）');
 if(s==='hyperbloom triggered'||s==='burgeon triggered')return '草原核触发'+(s[0]==='h'?'超绽放':'烈绽放');
 if(k==='enemy')return s.replace(/\b(?:pyro|electro|hydro|cryo|geo|dendro|anemo|physical)\b/gi,v=>cnEle(v,true));
 if(k==='user')return s;
 if(k==='character'&&s==='nefer charge phase')return cnNeferEvent(a);
 if(k==='action'){
   if(s==='return origin skipped')return '回位 · 没有待返回的起点，已跳过';
   if(a.action==='walk'&&/\breturn_origin=1\b/.test(s))return '回位 · '+s.match(/\bf=(\d+)/)?.[1]+' 帧';
   if(id==='nefer'&&a.action==='charge'){
     const b=r.blocks.find(b=>b.start===l.frame&&b.who===l.char_index&&b.key==='charge');
     if(b?.inputLabel)return b.inputLabel;
   }
   if((m=s.match(/swapping (\w+) to (\w+)/)))return cnActor(m[1])+' → '+cnActor(m[2])+'上场';
   return act(a.action||s.replace(/^executed /,''))+(/hold=1/.test(s)?'·长按':/spin=1/.test(s)?'·转圈':'');
 }
 if(k==='damage'||k==='calc'||k==='snapshot'||k==='pre_damage_mods'){
   if(/ascendant gleam/i.test(s))return '月兆·满辉·月曜反应伤害提升';
   return src(a.abil||s.replace(/ \[React Bonus\]$/,''))+(k==='pre_damage_mods'?'·反应伤害加成':'');
 }
 if(k==='energy'){
   if((m=s.match(/([+-][\d.]+) serpent's subtlety, next: ([\d.]+)/)))return '蛇之狡谋 '+m[1]+'　剩余 '+m[2];
   let start=a.pre_recovery??a.pre_drain,end=a.post_recovery??a.post_drain;
   const by=a.source||'',who=cnActor(by),p=by.replace(/-burst-energy-drain$/,'');
   let desc=s==='particle'?(who==='队伍'?(/favonius/.test(by)?'西风系列·':''):who+'·')+cnEle(a.ele,true)+'微粒 × '+n(a.count):a.pre_drain!=null?cnTalent(lexCN.actors[cnKey(p)]||id,2)+'·消耗元素能量':(by?cnEffect(id,by)+'·':'')+'恢复元素能量';
   return desc+(end==null?'':'　'+n(start)+' → '+n(end));
 }
 if(k==='element'||k==='player'){
   if(s==='application')return '目标 '+a.target+' · '+src(a.abil)+' · 施加'+cnEle(a.applied_ele,true)+' '+cnNumber(+a.dur/25,3)+' U　'+(a.existing?.length?a.existing.map(cnAura).join('、'):'无附着')+' → '+(a.after?.length?a.after.map(cnAura).join('、'):'无附着');
   if((m=s.match(/self infusion applied: (\w+)/)))return '自身附着'+cnEle(m[1],true);
   if((m=s.match(/(\w+) crystallize shard spawned/)))return '生成'+cnEle(m[1],true)+'晶片';
   if((m=s.match(/(?:(\d+) )?(moonridge|verdant) dew (gained|consumed): (\d+)/)))return (m[3]==='gained'?'获得':'消耗'+m[1]+'枚')+(m[2]==='moonridge'?'山月草露':'草露')+'　当前 '+m[4]+' 枚';
   if((m=s.match(/^(.+) triggered/)))return '触发'+(cnReaction(m[1])||'元素反应');
   return ({'moonridge dew set to 0':'山月草露消失','ec wane':'感电·消耗元素量','ec expired':'感电结束','guoba self infusion applied':'锅巴自身附着火元素','dendro core spawned':'生成草原核','verdant dew generation stopped':'停止生成草露'})[s]||'元素附着变化';
 }
 if(k==='status')return cnEffect(id,a.key)+'·'+(/refreshed/.test(s)?'刷新':/extended/.test(s)?'延长':/removed|expired/.test(s)?'结束':'生效')+(a.expiry>=0?'　至第 '+a.expiry+' 帧':'');
 if(k==='icd')return ({'damage reset timer set':'开始计算伤害触发间隔','ele app reset timer set':'开始计算元素附着间隔','ele icd check':a.val?'可施加元素附着':'元素附着冷却中','damage counter reset':'重置伤害命中计数','ele app counter reset':'重置元素附着命中计数'})[s]||'元素附着判定';
 if(k==='cooldown'){
   if(s.startsWith('dash lockout'))return '冲刺·判定下次可用时间';
   return act(s.split(' ')[0])+'·'+(/reset/.test(s)?'重置冷却时间':/reduced/.test(s)?'缩短冷却时间':/ready/.test(s)?'冷却完毕':'进入冷却');
 }
 if(k==='hitlag'){
   if((m=s.match(/^(\w+) started/)))return act(m[1])+'·开始';
   if((m=s.match(/^(\w+) from (\d+) ended, time passed: (\d+) \(actual: (\d+)/)))return act(m[1])+'·结束　实际用时 '+m[4]+' 帧';
   if((m=s.match(/^(.*?) applying hitlag: ([\d.]+)/)))return src(m[1])+'·命中停顿 '+n(m[2])+' 帧';
   if((m=s.match(/hitlag applied to char: ([\d.]+)/)))return '角色动作停顿 '+n(m[1])+' 帧';
   return /skipping tick/.test(s)?'敌人动作暂停':/dash/.test(s)?'延长冲刺冷却时间':/enemy/.test(s)?'延长敌人身上的效果时间':'命中停顿';
 }
 if(k==='sim'||k==='warning'){
   if(/insufficient stam/.test(s))return '体力不足，暂时无法冲刺';
   if(/dash on cooldown/.test(s))return '冲刺冷却中';
   if((m=s.match(/execute (\w+)/)))return '等待'+act(m[1])+'就绪';
   return /energy/.test(s)?'元素能量不足':'动作条件未满足';
 }
 if(k==='shield')return cnShield(a.name)+'·'+(/expired|dismissed/.test(s)?'消失':/broken/.test(s)?'破裂':/taking damage/.test(s)?'吸收伤害':/overridden/.test(s)?'替换':'生成')+(a.hp!=null?'　伤害吸收量 '+n(a.hp):'');
 if(k==='construct')return (({ZhongliSkill:'岩脊',TravellerSkill:'荒星',TravellerBurst:'岩嶂',AlbedoSkill:'阳华',IttoSkill:'阿丑',NingSkill:'璇玑屏'})[s.split(': ')[1]]||'岩元素创造物')+(/destroyed/.test(s)?'消失':'生成');
 if(k==='artifact'||k==='weapon')return cnEffect(id,s.replace(/ (proc.*|adding stack|snapshot)$/,''))+(/adding stack/.test(s)?'·叠加层数':/snapshot/.test(s)?'·记录属性':'·触发效果');
 if(k==='heal'||k==='hurt')return src(a.abil||s).replace(/·治疗$/,'')+(k==='heal'?'·治疗':'·生命值降低')+(a.current_hp!=null?'　'+n(a.previous_hp)+' → '+n(a.current_hp):a.amount!=null?' '+n(Math.abs(a.amount)):'');
 if(k==='character'){
   if(s==='封存'||s==='解封'){
     const targets=(a.targets||[]).map(j=>cnActor(r.team[j]?.id)).join('、');
     return (s==='封存'?'封存 · '+targets:'解封 · 解封战技就绪')+(a.until!=null?'（'+(a.until-l.frame)+' 帧）':'');
   }
   if(s.includes('stat calc done'))return '计算角色属性';
   if(s.endsWith('final stats'))return '角色最终属性';
   if(s==='Exit Overdrive')return '法洁欧退出功率过载';
   if(s==='Enter Overdrive')return '法洁欧进入功率过载';
   if(cnCharEvents[s]){
     let value=a.final!=null?'　'+n(a.previous??a['previous points'])+' → '+n(a.final):a.veil!=null?' × '+a.absorbed+'　伪秘之帷 '+a.veil+' 层':a.remaining!=null?'　剩余 '+a.remaining:a.bonus!=null?' +'+n(100*a.bonus)+'%':a.increase!=null?' +'+n(100*a.increase)+'%':a.amount!=null?' '+n(a.amount):a.stacks!=null?' '+n(a.stacks):a.points!=null?'　夜魂值 '+n(a.points):'';
     return cnCharEvents[s]+value;
   }
   if((m=s.match(/^(xingqiu|yelan) burst/)))return (m[1]==='xingqiu'?'剑雨':'玄掷玲珑')+'·'+(/on icd/.test(s)?'协同攻击冷却中':/wrong state/.test(s)?'未满足协同攻击条件':'发动协同攻击');
   if((m=s.match(/(Spawned|Picked up) (\d+) droplets/)))return (m[1]==='Spawned'?'生成':'吸收')+'源水之滴 × '+m[2];
   if((m=s.match(/^(Gained|Consumed) (\d+) mirror/)))return (m[1]==='Gained'?'获得':'消耗')+'琢光镜 × '+m[2];
   if((m=s.match(/^(Gained|Reduced) ([\d.]+) Decode \(([\d.]+)\)/)))return '解算功率 '+(m[1]==='Gained'?'+':'−')+m[2]+'　当前 '+m[3];
   if((m=s.match(/^(.*?) hit by (.*)$/)))return (({'dmc lamp':'草灯莲','baron bunny':'兔兔伯爵','lynette bogglecat box':'惊奇猫猫盒'})[m[1]]||'召唤物')+'受到'+src(m[2])+'攻击';
   if(/SSS stacks/.test(s))return '乱神之怪力·'+(/lost/.test(s)?'消耗层数':/gained/.test(s)?'获得层数':'当前层数');
   if(/adding lunarcharged/.test(s))return '提升月感电基础伤害';
   if((m=s.match(/\b([ca][1-6])\b/i)))return cnEffect(id,id+'-'+m[1])+'·'+(/cooldown/.test(s)?'缩短冷却时间':/energy/.test(s)?'恢复元素能量':/not implemented/.test(s)?'暂未实现':/stack/.test(s)?'层数变化':'效果判定');
   return cnActor(id)+'·'+(/heal/.test(s)?'治疗效果':/stack/.test(s)?'层数变化':/skill/.test(s)?cnTalent(id,1):/burst/.test(s)?cnTalent(id,2):'天赋效果判定');
 }
 if(k==='debug'){
   if((m=s.match(/^skipped (.*?) (?:intersect|target)/)))return src(m[1])+'·未命中该目标';
   if(/burst delay/.test(s))return cnTalent(id,2)+'·协同攻击延迟';
   if(/ascendant gleam/.test(s))return '更新月兆·满辉反应加成';
   if(/random energy/.test(s))return '普通攻击·随机恢复元素能量';
   if(/direction/.test(s))return /closest/.test(s)?'朝向最近敌人':/temporary/.test(s)?'临时调整朝向':'设定攻击方向';
 }
 return eventNames[k]||'战斗事件';
}

const cnFields={
 aura_requested_frames:'原设附着帧数',
 'movespd%':'移动速度加成','taken%':'受到伤害变化','atkspd%':'攻击速度',
 input_frame:'动作起手帧',dew:'草露',moon_dew:'山月草露',
 target:'目标',source_frame:'释放帧',src_frame:'释放帧',char_lvl:'角色等级',target_lvl:'敌人等级',level:'等级',cons:'命之座层数',ascension:'突破阶段',refine:'精炼等阶',talent:'技能倍率',total_scaling:'倍率计算基础值',base_dmg:'基础伤害',flat_dmg:'附加伤害',bonus_dmg:'伤害加成',res:'敌人抗性',def_mod:'防御系数',res_mod:'抗性系数',amp_mult_total:'增幅反应倍率',cr:'暴击率',cd:'暴击伤害',em:'元素精通',avg_crit_dmg:'反应前期望伤害',pre_crit_dmg:'暴击前伤害',damage:'造成伤害',raw_hit:'机制结算前伤害',enemy_hp:'目标剩余生命值',enemy_gauge:'阶段计量',
 swap_phase:'换人结果',swap_request:'换人请求编号',swap_from:'原队员编号',swap_target:'目标队员编号',swap_reason:'换人原因',
 previous_hp:'原生命值',current_hp:'当前生命值',max_hp:'生命值上限',current_hp_debt:'生命之契','base amount':'基础治疗量','final amount':'治疗量',overheal:'溢出治疗量',hp:'生命值',expiry:'到期帧',original_cd:'原冷却时间（帧）',modified_cd_by_cdr:'实际冷却时间（帧）',charges_remain:'可用次数',AnimationLength:'动作时长（帧）',CanQueueAfter:'可预输入帧',duration:'持续帧数',max_energy:'元素能量上限',post_recovery:'恢复后元素能量',pre_recovery:'恢复前元素能量',pre_drain:'消耗前元素能量',post_drain:'消耗后元素能量',ER:'元素充能效率',amt:'元素能量恢复量',stam_post:'剩余体力',swap_cd_post:'切换角色冷却（帧）',counter:'命中计数',dur:'元素附着量',durability:'元素附着量',stacks:'层数',veil:'伪秘之帷层数',absorbed:'吸收数量',points:'夜魂值',bonus:'加成系数',remaining:'剩余数量',gauge:'阶段计量',base_hp:'基础生命值',base_atk:'基础攻击力',base_def:'基础防御力',atk:'攻击力',def:'防御力',er:'元素充能效率','atk%':'攻击力','hp%':'生命值上限','def%':'防御力','dmg%':'伤害加成',heal:'治疗加成',healinc:'受治疗加成',shield:'护盾强效'
};
function cnValue(k,v){
 if(k==='dur'||k==='durability')return cnNumber(v/25,3)+' U';
 if(k==='expiry'&&v<0)return '常驻';
 if(/^(?:cr|cd|bonus_dmg|talent|res|er|ER|heal|healinc|shield)$|%$/.test(k))return cnNumber(100*v)+'%';
 return cnNumber(v,4);
}
function stellarSourceName(key){
 if(key.startsWith('label:'))return key.slice(6).replace(/\s+/g,' ').trim()||'蓝图·元素反应伤害加成';
 const spring=key.match(/^torrentsofspring-(.+)-damage$/);
 if(spring)return '春潮·侍者的律准'+(chars[spring[1]]?'（'+cnActor(spring[1])+'）':'');
 if(key==='furnace-4pc-react')return '炉火融炼之心·四件套';
 if(key==='anastasya-new-world')return '安娜丝塔夏·致新世界';
 if(key==='danica-conduct')return '达妮卡·侍者形态';
 if(key.startsWith('bp.'))return '蓝图·元素反应伤害加成';
 return cnEffect('',key);
}
function cnData(l){
 const a=l.logs||{},rows=[];
 if(a.ele&&typeof a.ele==='string')rows.push([l.event==='damage'?'伤害元素':'元素类型',cnEle(a.ele,true)]);
 if(l.event==='damage'){
  if(a.duck_damage!=null)rows.push(['冲鸭机关',a.duck_slot-1],['召唤波次',a.duck_wave],['机关承伤（本体另计）',round2(a.duck_damage)])
  else if(a.display_damage!=null)rows.push(['护盾吸收',round2(a.display_damage)],['本体扣血',round2(a.damage)])
  if(a.barrier_hp!=null)rows.push(['剩余蓝盾',round2(a.barrier_hp)],['消耗豪胆',round2(a.courage_spent)],['待结算反噬',round2(a.pending_backlash)])
  if(a.encounter_feedback)rows.push(['机制扣血',round2(a.hp_lost)],['归属','按贡献分摊，不触发角色追击'])
 }
 if(l.event==='damage'&&a.phase_role){
   rows.push(['目标类型',a.phase_role],['结算阶段',a.phase_at_hit||a.phase_label]);
   if(a.phase_rate!=null)rows.push(['受到伤害修正',cnNumber(100*a.phase_rate)+'%'],['修正后伤害',cnNumber(a.phase_hit,4)]);
   rows.push(['护盾吸收',round2(a.shield_absorbed)],
     ['扣血前生命值',round2(a.hp_before)],['实际扣血',round2(a.hp_lost)]);
 }
 if(l.event==='damage')rows.push(['元素反应',cnHitRx(l)],['暴击',a.crit?'是':'否']);
 if(a.applied_ele)rows.push(['施加元素',cnEle(a.applied_ele,true)]);
 if(a.is_active!=null)rows.push(['角色位置',a.is_active?'前台':'后台']);
 if(a.existing||a.after)rows.push(['原有附着',a.existing?.map(cnAura).join('、')||'无'],['剩余附着',a.after?.map(cnAura).join('、')||'无']);
 if(a.weap_base)rows.push(['武器',lexCN.gear[cnKey(a.weap_base.key)]||'装备武器'],['武器等级',a.weap_base.level],['精炼等阶',a.weap_base.refine]);
 for(let obj of [a,a.char_base])if(obj)for(let k of Object.keys(cnFields)){
   if(typeof obj[k]!=='number'&&!(typeof obj[k]==='string'&&Number.isFinite(+obj[k]))||k==='amp_mult_total'&&!obj[k])continue;
   if(k==='avg_crit_dmg'&&Number.isFinite(a.stellar_mult)){
     rows.push(['暴击期望伤害',cnValue(k,obj[k])]);
     continue;
   }
   if(k==='bonus_dmg'&&Number.isFinite(a.stellar_mult)){
     // Use the multiplier captured at contact. A later hit can change the
     // field or the character's stats before this frame is exported.
     const conduct=Number.isFinite(a.polestar_applied),name=conduct?'星超导':'星扩散';
     const pct=v=>cnNumber(v*100,4)+'%';
     if(conduct)rows.push(['极星辉域生效层数',a.polestar_applied]);
     rows.push([name+'倍率',cnNumber(a.stellar_mult,4)+' 倍'],
       ['基础伤害提升',pct(a.react_base_dmg_bonus)],
       ['元素精通提升的伤害',pct(a.em_bonus)],
       [name+'伤害提升',pct(a.react_bonus)]);
     for(const [key,value] of Object.entries(a.stellar_sources||{}).sort(([x],[y])=>x<y?-1:x>y?1:0)){
       rows.push(['　└ '+stellarSourceName(key),pct(value)]);
     }
     rows.push(['擢升',pct(a.elevation_bonus)]);
     continue;
   }
   const title=a.courage_before!=null&&k==='enemy_gauge'?'豪胆':a.duck_slot>1&&k==='enemy_gauge'?'还需感电次数':a.aura_requested_frames!=null&&k==='duration'?'附着剩余帧数':a.phase_role&&k==='enemy_gauge'?'剩余护盾':l.phaseFormula&&k==='damage'?'公式伤害':cnFields[k];
   rows.push([title,cnValue(k,obj[k])]);
 }
 for(let el of Object.keys(elements)){
   const k=el==='physical'?'phys%':el+'%';
   if(a[k]!=null)rows.push([cnEle(el,true)+'伤害加成',cnValue(k,a[k])]);
 }
 return rows;
}
function cnMods(id,a){
 const rows=[];
 function add(k,v){
   if(!Array.isArray(v)||typeof v[0]!=='string')return;
   if(k!=='final_stats'&&!v[0].startsWith('status:'))return;
   if(/ignored|expired|inactive|skipped/.test(v[0]))return;
   let vals=[];
   for(let line of v){
     if(typeof line!=='string')continue;
     let [stat,value]=line.split(': '),el=stat.replace('%','');
     let name=cnFields[stat]||(elements[el]?cnEle(el,true)+'伤害加成':null);
     if(name&&stat!=='expiry'&&Number.isFinite(+value))vals.push(name+' '+cnValue(stat,+value));
   }
   if(vals.length)rows.push([k==='final_stats'?'属性记录':cnEffect(id,k),vals.join('　')]);
 }
 for(let [k,v] of Object.entries(a))add(k,v);
 const mods=a.pre_damage_mods;
 if(Array.isArray(mods))for(let j=0;j<mods.length;j+=2)add(mods[j],mods[j+1]);
 return rows;
}
function cnExportEvent(r,l){
 const id=r.team[l.char_index]?.id;
 return {帧:l.frame,归属:id?cnActor(id):'系统',事件:eventNames[l.event]||'战斗事件',说明:cnEvent(r,l),详情:Object.fromEntries(cnData(l)),属性与增益:cnMods(id,l.logs||{})};
}
function cnParameter(k){
 if(k==='continue_hold')return '战技期间持续长按（幻戏试验）';
 if(k==='verdict2_hit')return '裁灭二段命中帧（第三枪接二段，试验）';
 if(k==='restart_gap')return '第三枪后重起间隔帧（录像假设）';
 if(/^ice(?:[1-9]|1[0-7])$/.test(k))return '第'+k.slice(3)+'次冰棱接触帧';
 return ({gosoythoth:'剧情战 · 对抗古斯托特（1 开启）',true_moon_story_buff:'真实之月 · 剧情强化（0 关闭）',airborne:'击飞帧数',advance:'龙卷前进距离（米）',aim_cm:'指定前方距离（厘米）',hold_frames:'额外长按帧数',bubble_radius:'浮水泡沫接触半径（厘米）',pop:'泡影等待上限（帧）',spirit:'本次消耗战意',point_blank:'贴身双击',tutorial:'试用教学切换',guard:'护持之志',sweep:'荡除之志',special:'解封战技',hold:'长按',hold_length:'额外疾走帧数',hold_ticks:'长按段数',travel:'飞行时间',amulet_delay:'丰穰勾玉拾取延迟',hits:'命中次数',windup:'起手帧数',max_amulets:'丰穰勾玉数量上限',no_meteorite:'不生成荒星',short_hold:'短暂长按',construct_limit:'创造物上限',pickup_droplets:'吸收源水之滴',collision:'下坠期间命中',short:'缩短动作',weakspot:'命中要害',bomb_delay:'首个间隔前额外等待帧（默认 0）',bomb_interval:'冷冻炸弹间隔帧（含首枚，默认 6，0 同时爆炸）',bomblets:'冷冻炸弹命中数（0 至 6，默认 2）',bunny:'兔兔伯爵',rise:'抬升帧数（夜魂加持期间 1 至 120，默认 15）',diagonal:'抬升方向（0 垂直、1 斜上、2 视角朝上）',miss:'突进未触敌（1 强制扑空）',slide_cm:'移步基础距离（厘米，默认估计 580，0 原地，最多 1000）',slide_dir:'移步方向（0 后、1 前、2 左、3 右）',rush_cm:'战技基础位移（厘米，0 原地施放，范围按角色区分）',reach_cm:'前方判定长度（厘米）',sprint_frames:'突驰烈进帧数（正数自动长按，长按时 0 跑至耗尽）',return_cm:'飞叶轮回程命中点距施放位置（厘米，默认 0，最多 1500）',c6_window:'魈六命免冷却帧数（默认 72，可填 60 按 1 秒计算）',retreat_cm:'战技后退基础距离（厘米，默认 0，最多 500）',wreath_weakspot:'藏蕴花矢命中弱点（含六命额外一枚，0 否、1 是）',c2_stacks:'二命初始集意专注（0 至 3 层）',pyrotechnic_travel:'礼花术弹飞行帧（默认 36，战技引爆固定 13）',hat_dmg:'猫猫帽单次受伤（默认 0）',hat_frame:'猫猫帽生成后受击帧（默认 60，至少 1）',hat_slot:'受击槽位（0 全部、1 甲、2 乙）',ushihit:'阿丑受击次数（0 至 3）',ushiframe:'阿丑首次受击帧（0 随机，1 至 359，后续间隔 120 帧）',ushidmg:'阿丑单次受伤（实际扣除耐久）',prestack:'预先叠层',early_cancel:'提前取消',counter:'反击',hold_c4:'命之座第4层长按',perfect:'完美弹反',bullets:'弹药数量',c2_travel:'命之座第2层飞行时间',recast:'再次施放',man_chai_delay:'文仔延迟',enter:'进入范围',enter_delay:'进入延迟',glide_cancel:'滑翔取消',f:'帧数',illusion_delay:'虚影延迟',direction:'方向','c6-travel':'命之座第6层飞行时间',mine_delay:'诡雷延迟',bounce:'弹跳',mine:'诡雷',release:'释放',vivid_travel:'飞行时间',c6_travel:'命之座第6层飞行时间',buffered:'预输入',final:'终结攻击',charge_cancel:'取消重击',ticks:'持续段数',noscreen:'无璇玑屏',jade:'星璇',screen:'璇玑屏',no_limit:'取消限制',extend:'延长秒数（诺艾尔六命留空自动，填 0 至 10 固定）',nobehind:'非背后命中',beams:'冷凝射线数量',frames:'帧数',hitWeakPoint:'命中要害',wreath:'花筥箭',a4_delay:'固有天赋触发延迟',marked:'已标记',kindling_travel:'焰硝矢飞行时间',skip_ticks:'跳过段数',hold_nostele:'长按且不生成岩脊',points:'点数',shells:'重弹次数',spin:'转圈'})[k]||'动作参数';
}
