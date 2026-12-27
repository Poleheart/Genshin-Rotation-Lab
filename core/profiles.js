// Single player HP. Sources and estimates attached to each row.
const profiles=[
 {
  "n5": 6004430,
  "n6": 13909263,
  "source": "https://alioth.wiki/gi/stygian?id=3",
  "resNote": "主伤害元素抗性额外+200个百分点；核心不能击破清抗"
 },
 {
  "n5": 5213725,
  "n6": 10902915,
  "source": "https://alioth.wiki/gi/stygian?id=5",
  "resNote": "雷12→火18→水18单位元素护罩轮换"
 },
 {
  "n5": 8552749,
  "n6": 14042886,
  "source": "https://alioth.wiki/gi/stygian?id=6",
  "resNote": "火60% → 火210%、全抗160%"
 },
 {
  "n5": 13231421,
  "n6": 23020735,
  "source": "https://alioth.wiki/gi/stygian?id=5",
  "resNote": "岩70%"
 },
 {
  "n5": 7658830,
  "n6": 17095623,
  "source": "https://alioth.wiki/gi/stygian?id=9",
  "resNote": "全抗10% → 全抗210%"
 },
 {
  "n5": 8121788,
  "n6": 23114492,
  "source": "https://alioth.wiki/gi/stygian?id=10",
  "resNote": "全抗10% → 全抗110% → 全抗-30%"
 },
 {
  "n5": 6419728,
  "n6": 11168065,
  "source": "https://alioth.wiki/gi/stygian?id=8",
  "resNote": "全抗10% → 全抗-50%"
 },
 {
  "n5": 5690636,
  "n6": 11183933,
  "source": "https://alioth.wiki/gi/stygian?id=1",
  "resNote": "全抗200% → 火200%、全抗45% → 全抗10%"
 },
 {
  "n5": 7606010,
  "n6": 14743274,
  "source": "https://alioth.wiki/gi/stygian?id=12",
  "resNote": "全抗270% → 全抗30%、冰-30% → 全抗110%"
 },
 {
  "n5": 13114774,
  "n6": 25925714,
  "source": "https://alioth.wiki/gi/stygian?id=11",
  "resNote": "全抗210% → 全抗-50%、雷-110% → 雷-50%"
 },
 {
  "n5": 7246473,
  "n6": 12855409,
  "source": "https://alioth.wiki/gi/stygian?id=8",
  "resNote": "全抗10% → 全抗130%"
 },
 {
  "n5": 12437830,
  "n6": 23658108,
  "source": "https://alioth.wiki/gi/stygian?id=10",
  "resNote": "全抗10% → 全抗-60%"
 },
 {
  "n5": 10253199,
  "n6": 20950073,
  "source": "https://alioth.wiki/gi/stygian?id=8",
  "resNote": "全抗10% → 全抗70%"
 },
 {
  "n5": 13402598,
  "n6": 28135428,
  "source": "https://alioth.wiki/gi/stygian?id=9",
  "resNote": "全抗10% → 全抗80%"
 },
 {
  "n5": 10748445,
  "n6": 23349702,
  "source": "https://alioth.wiki/gi/stygian?id=11",
  "resNote": "雷/风50% → 全抗-60%、冰/风-120%"
 },
 {
  "n5": 10335042,
  "n6": 21871490,
  "source": "https://alioth.wiki/gi/stygian?id=12",
  "resNote": "全抗10% → 全抗-40%"
 },
 {
  "n5": 15310194,
  "n6": 33517380,
  "source": "https://alioth.wiki/gi/stygian?id=13",
  "resNote": "奋勇期间雷抗10%，其他抗性提高60%"
 },
 {
  "n5": 6350004,
  "n6": 13283708,
  "source": "https://alioth.wiki/gi/stygian?id=2",
  "resNote": "雷70%"
 },
 {
  "n5": 4344257,
  "n6": 7972064,
  "source": "https://alioth.wiki/gi/stygian?id=5",
  "resNote": "冰110%、全抗70%"
 },
 {
  "n5": 6254996,
  "n6": 10200306,
  "source": "https://alioth.wiki/gi/stygian?id=2",
  "resNote": "全抗10% → 全抗135%、水/雷10% → 全抗-90%"
 },
 {
  "n5": 5833715,
  "n6": 10053990,
  "source": "https://alioth.wiki/gi/stygian?id=3",
  "resNote": "全抗10% → 全抗-30% → 全抗80%"
 },
 {
  "n5": 9232639,
  "n6": 17195518,
  "source": "https://alioth.wiki/gi/stygian?id=6",
  "resNote": "全抗70%、雷10% → 全抗-40% → 雷-50%"
 },
 {
  "n5": 3307214,
  "n6": 8109043,
  "source": "https://alioth.wiki/gi/stygian?id=4",
  "resNote": "狂猎→失色哀恸；后阶段伤害用于削减生命上限"
 },
 {
  "n5": 7135813,
  "n6": 13969549,
  "source": "https://alioth.wiki/gi/stygian?id=4",
  "resNote": "冰70%"
 },
 {
  "n5": 6408249,
  "n6": 11896648,
  "source": "https://alioth.wiki/gi/stygian?id=7",
  "resNote": "草435%、全抗310% → 草135%、风-40%"
 },
 {
  "n5": 9996869,
  "n6": 20201855,
  "source": "https://alioth.wiki/gi/stygian?id=9",
  "resNote": "风50% → 风-20%、全抗-60%"
 },
 {
  "n5": 8268035,
  "n6": 16743004,
  "source": "https://alioth.wiki/gi/stygian?id=10",
  "resNote": "全抗10% → 全抗135%、雷/冰10% → 全抗-40%"
 },
 {
  "n5": 8068957,
  "n6": 17506999,
  "source": "https://alioth.wiki/gi/stygian?id=11",
  "resNote": "风50%"
 },
 {
  "n5": 13581624,
  "n6": 32706475,
  "source": "https://alioth.wiki/gi/stygian?id=12",
  "resNote": "全抗90% → 全抗50%、风40% → 全抗30%、风15%"
 },
 {
  "hp": [
   4448263
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/湖畔的尼尼安涅"
 },
 {
  "hp": [
   3972969
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/湖畔的维维安涅"
 },
 {
  "hp": [
   3717042
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/利亚姆"
 },
 {
  "hp": [
   3899847
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/罗基·艾威尔森"
 },
 {
  "hp": [
   4021717
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 50,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/以索忒"
 },
 {
  "hp": [
   3814538
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 50,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/雪奈茨芙娜的蝶安奈拉"
 },
 {
  "hp": [
   2315534
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/自律超算型场力发生装置"
 },
 {
  "hp": [
   3290496
  ],
  "res": {
   "pyro": 10,
   "hydro": 90,
   "anemo": 70,
   "electro": 160,
   "dendro": 10,
   "cryo": 90,
   "geo": 10,
   "physical": 90
  },
  "source": "https://wiki.biligame.com/ys/西尼阿斯"
 },
 {
  "hp": [
   2912698,
   2912698
  ],
  "res": {
   "pyro": 70,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 50,
   "physical": 30
  },
  "source": "https://wiki.biligame.com/ys/赤璋巡岳府君·移即"
 },
 {
  "hp": [
   2937463,
   2937463
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「深谷之剑」"
 },
 {
  "hp": [
   2937463,
   2937463
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「双生妖精骑士」"
 },
 {
  "hp": [
   3172460
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/海原巡回法官"
 },
 {
  "hp": [
   3172460
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/铁皮子爵"
 },
 {
  "hp": [
   704991
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/隐者王·多尔库"
 },
 {
  "hp": [
   704991
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「渐渐隐去的老兵」"
 },
 {
  "hp": [
   3172460
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/极彩的露珂菈"
 },
 {
  "hp": [
   3172460
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/夏萨尼翁"
 },
 {
  "hp": [
   3172460
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/魔剑柯鲁日"
 },
 {
  "hp": [
   2254599,
   2010859,
   1828053
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/异色三连星·西多连科"
 },
 {
  "hp": [
   2681145
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 70,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 50
  },
  "source": "https://wiki.biligame.com/ys/科西霍"
 },
 {
  "hp": [
   4570133
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/「海浪中的莎孚」"
 },
 {
  "hp": [
   2120542
  ],
  "res": {
   "pyro": 70,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/「巴拉奇科」"
 },
 {
  "hp": [
   2924885
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/「铜锁」"
 },
 {
  "hp": [
   4692003
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/莉莱"
 },
 {
  "hp": [
   3851099
  ],
  "res": {
   "pyro": 50,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/尖峰"
 },
 {
  "hp": [
   5313541,
   5313541
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/「战羊」与「铁爪」"
 },
 {
  "hp": [
   4265457
  ],
  "res": {
   "pyro": 310,
   "hydro": 310,
   "anemo": 310,
   "electro": 310,
   "dendro": 310,
   "cryo": 310,
   "geo": 310,
   "physical": 310
  },
  "source": "https://wiki.biligame.com/ys/微末"
 },
 {
  "hp": [
   5118549
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/最后的特诺奇兹托克人"
 },
 {
  "hp": [
   3229561
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/嵌合神骨的蛇姬"
 },
 {
  "hp": [
   5240419
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「不死」"
 },
 {
  "hp": [
   1828053
  ],
  "res": {
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/「特拉扎库伊洛特尔」"
 },
 {
  "hp": [
   6702862
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 50,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「依奇卡胡伊皮利的庇护」"
 },
 {
  "hp": [
   2193664
  ],
  "res": {
   "pyro": 10,
   "hydro": 50,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「切玛利的遮荫」"
 },
 {
  "hp": [
   1340572
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 50,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「阿特拉托的佑助」"
 },
 {
  "hp": [
   5508534
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 50,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/陨落的晨星之灵"
 },
 {
  "hp": [
   9262136
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 50,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/波塔波的声援"
 },
 {
  "hp": [
   5313541
  ],
  "res": {
   "pyro": 50,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/图帕尧的协辅"
 },
 {
  "hp": [
   5642591
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/铁须"
 },
 {
  "hp": [
   5666965
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/雷吉"
 },
 {
  "hp": [
   6215381
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 50,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「图普的繁茂」"
 },
 {
  "hp": [
   2742080
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/西格德"
 },
 {
  "hp": [
   6410373
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「蟹沙皇」"
 },
 {
  "hp": [
   5861957
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/拉斯科尔尼科夫"
 },
 {
  "hp": [
   3899847
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 135,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/十六倍曼陀草"
 },
 {
  "hp": [
   6337251
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 10,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": -20
  },
  "source": "https://wiki.biligame.com/ys/海捷德"
 },
 {
  "hp": [
   6410373
  ],
  "res": {
   "pyro": 10,
   "hydro": 10,
   "anemo": 50,
   "electro": 10,
   "dendro": 10,
   "cryo": 10,
   "geo": 10,
   "physical": 10
  },
  "source": "https://wiki.biligame.com/ys/「望乡的孤狼」"
 },
 {
  "hp": [
   4874809
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/丘尔德里克"
 },
 {
  "hp": [
   5374476
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/「摩诃婆苏提婆耶弗太子」"
 },
 {
  "hp": [
   5484160
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/「穆什特希尔」"
 },
 {
  "hp": [
   7507205
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/虹彩史莱姆"
 },
 {
  "hp": [
   6337251
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/丘林"
 },
 {
  "hp": [
   4631068
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/斑劫"
 },
 {
  "hp": [
   6702862
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/弗瑞奥萨"
 },
 {
  "hp": [
   5484160
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/厄生古树种"
 },
 {
  "hp": [
   3473301,
   3838912,
   4752938
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/喧闹兽众·瓦尔瓦拉"
 },
 {
  "hp": [
   7677823
  ],
  "res": {},
  "source": "https://wiki.biligame.com/ys/太古硬猬兽"
 }
];
