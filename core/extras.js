// Metadata from genshin-db and gcsim. See README.md.
Object.assign(DB.character,{
  "anastasya": {
    "name": "安娜丝塔夏",
    "type": "BOW",
    "el": "cryo",
    "cost": 50,
    "a": [
      "attack",
      "aim",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "attack": [
        "restart_gap"
      ],
      "low_plunge": [
        "collision"
      ],
      "high_plunge": [
        "collision"
      ],
      "skill": [
        "hold",
        "special",
        "verdict2_hit"
      ],
      "aim": [
        "hold",
        "weakspot",
        "travel"
      ],
      "charge": [
        "hold",
        "weakspot",
        "travel"
      ]
    },
    "model": "校准中"
  },
  "danica": {
    "name": "达妮卡",
    "type": "CLAYMORE",
    "el": "electro",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "low_plunge": [
        "collision"
      ],
      "high_plunge": [
        "collision"
      ],
      "skill": [
        "guard",
        "sweep"
      ],
      "burst": [
        "tutorial"
      ],
      "charge": [
        "hits"
      ]
    },
    "model": "校准中"
  },
  "kachina": {
    "name": "卡齐娜",
    "type": "POLE",
    "el": "geo",
    "cost": 70,
    "a": [
      "attack",
      "charge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "skill": [
        "hold",
        "recast"
      ]
    },
    "model": "社区测试"
  },
  "linnea": {
    "name": "莉奈娅",
    "type": "BOW",
    "el": "geo",
    "cost": 60,
    "a": [
      "attack",
      "aim",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "attack": [
        "travel"
      ],
      "aim": [
        "hold",
        "travel",
        "weakspot"
      ]
    },
    "model": "社区测试"
  },
  "lohen": {
    "name": "洛恩",
    "type": "POLE",
    "el": "cryo",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "skill": [
        "points"
      ],
      "burst": [
        "points"
      ]
    },
    "model": "基础"
  },
  "mitya": {
    "name": "米提亚",
    "type": "CATALYST",
    "el": "electro",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "skill": [
        "hold"
      ],
      "charge": [
        "hold",
        "count",
        "c6"
      ]
    },
    "model": "基础"
  },
  "nefer": {
    "name": "奈芙尔",
    "type": "CATALYST",
    "el": "dendro",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "charge": [
        "hold",
        "early_cancel",
        "continue_hold"
      ],
      "skill": [
        "rush_cm"
      ]
    },
    "model": "社区测试"
  },
  "valeriy": {
    "name": "瓦列里",
    "type": "SWORD_ONE_HAND",
    "el": "electro",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "burst": [
        "shells"
      ]
    },
    "model": "基础"
  },
  "vesna": {
    "name": "薇斯纳",
    "type": "SWORD_ONE_HAND",
    "el": "anemo",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "low_plunge",
      "high_plunge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {},
    "model": "基础"
  },
  "vodyanitsa": {
    "name": "沃雅妮莎",
    "type": "CATALYST",
    "el": "hydro",
    "cost": 60,
    "a": [
      "attack",
      "charge",
      "skill",
      "burst",
      "dash",
      "jump",
      "walk",
      "swap"
    ],
    "p": {
      "attack": [
        "travel"
      ],
      "charge": [
        "travel"
      ]
    },
    "model": "社区测试"
  }
});
for (const id of ["alyosha","chevreuse","flins","iansan","illuga","ineffa","kachina","mika","shenhe","thoma","yaoyao","yunjin","zhongli"]) {
  const actor=DB.character[id];
  if(!actor.a.includes("low_plunge"))actor.a.splice(actor.a.indexOf("skill"),0,"low_plunge");
  actor.p.low_plunge=["collision"];
}
for (const id of ["ganyu","mona","diona"]) {
  const params=DB.character[id].p;
  params.skill=[...new Set([...(params.skill||[]),"retreat_cm"])];
}
DB.character.bennett.p.skill=["hold","hold_c4","knockback_cm"];
DB.character.shenhe.p.skill=["hold","rush_cm"];
for(const id of ["xiao","cyno","iansan","varesa","clorinde","yelan"]){
  const options=DB.character[id].p;
  options.skill=[...new Set([...(options.skill||[]),"rush_cm","reach_cm"])];
}
for(const id of ["xilonen","wriothesley","valeriy","sayu","arlecchino","rosaria","gaming","xianyun"]){
  const options=DB.character[id].p;
  options.skill=[...new Set([...(options.skill||[]),"rush_cm"])];
}
for(const id of ["chiori","alhaitham","varka","lanyan"]){
  const options=DB.character[id].p;
  options.skill=[...new Set([...(options.skill||[]),"rush_cm","aim_deg"])];
}
DB.character.gaming.p.skill.push("miss","man_chai_delay");
DB.character.varka.p.skill.push("hold");
DB.character.lanyan.p.skill.push("retreat_cm");
DB.character.yelan.p.skill.push("hold_length");
DB.character.yaemiko.p.skill=["slide_cm","slide_dir"];
DB.character.kamisatoayato.p.skill=["illusion_delay","illusion_range_cm","slide_cm","slide_dir"];
DB.character.kaeya.p.burst=Array.from({length:17},(_,i)=>"ice"+(i+1));
Object.assign(IDS.c,{
  "anastasya": [
    10000149,
    14901,
    [
      11491,
      11492,
      11495
    ],
    [
      0,
      5,
      3
    ]
  ],
  "danica": [
    10000147,
    14701,
    [
      11471,
      11472,
      11475
    ],
    [
      0,
      5,
      3
    ]
  ],
  "kachina": [
    10000100,
    10001,
    [
      11001,
      11002,
      11005
    ],
    [
      0,
      3,
      5
    ]
  ],
  "linnea": [
    10000130,
    13001,
    [
      11301,
      11302,
      11305
    ],
    [
      0,
      3,
      5
    ]
  ],
  "lohen": [
    10000129,
    12901,
    [
      11291,
      11292,
      11295
    ],
    [
      0,
      3,
      5
    ]
  ],
  "mitya": [
    10000136,
    13601,
    [
      11361,
      11362,
      11365
    ],
    [
      5,
      3,
      0
    ]
  ],
  "nefer": [
    10000122,
    12201,
    [
      11221,
      11222,
      11225
    ],
    [
      0,
      3,
      5
    ]
  ],
  "valeriy": [
    10000137,
    13701,
    [
      11371,
      11372,
      11375
    ],
    [
      3,
      5,
      0
    ]
  ],
  "vesna": [
    10000143,
    14301,
    [
      11431,
      11432,
      11435
    ],
    [
      0,
      3,
      5
    ]
  ],
  "vodyanitsa": [
    10000140,
    14001,
    [
      11401,
      11402,
      11405
    ],
    [
      0,
      3,
      5
    ]
  ]
});
const rosterInfo={
 "10000149": [
   5,
   "至冬"
 ],
 "10000147": [
   5,
   "至冬"
 ],
 "10000005": [
  5,
  "旅行者"
 ],
 "10000121": [
  4,
  "挪德卡莱"
 ],
 "10000038": [
  5,
  "蒙德"
 ],
 "10000078": [
  5,
  "须弥"
 ],
 "10000062": [
  5,
  "其他"
 ],
 "10000148": [
  4,
  "至冬"
 ],
 "10000021": [
  4,
  "蒙德"
 ],
 "10000057": [
  5,
  "稻妻"
 ],
 "10000096": [
  5,
  "至冬"
 ],
 "10000082": [
  5,
  "璃月"
 ],
 "10000014": [
  4,
  "蒙德"
 ],
 "10000024": [
  4,
  "璃月"
 ],
 "10000032": [
  4,
  "蒙德"
 ],
 "10000072": [
  4,
  "须弥"
 ],
 "10000088": [
  4,
  "枫丹"
 ],
 "10000104": [
  5,
  "纳塔"
 ],
 "10000090": [
  4,
  "枫丹"
 ],
 "10000094": [
  5,
  "稻妻"
 ],
 "10000036": [
  4,
  "璃月"
 ],
 "10000107": [
  5,
  "纳塔"
 ],
 "10000098": [
  5,
  "枫丹"
 ],
 "10000067": [
  4,
  "须弥"
 ],
 "10000125": [
  5,
  "挪德卡莱"
 ],
 "10000071": [
  5,
  "须弥"
 ],
 "10000115": [
  4,
  "蒙德"
 ],
 "10000079": [
  5,
  "须弥"
 ],
 "10000016": [
  5,
  "蒙德"
 ],
 "10000039": [
  4,
  "蒙德"
 ],
 "10000068": [
  4,
  "须弥"
 ],
 "10000123": [
  5,
  "蒙德"
 ],
 "10000099": [
  5,
  "枫丹"
 ],
 "10000112": [
  5,
  "枫丹"
 ],
 "10000051": [
  5,
  "蒙德"
 ],
 "10000076": [
  4,
  "须弥"
 ],
 "10000031": [
  4,
  "蒙德"
 ],
 "10000120": [
  5,
  "挪德卡莱"
 ],
 "10000085": [
  4,
  "枫丹"
 ],
 "10000089": [
  5,
  "枫丹"
 ],
 "10000092": [
  4,
  "璃月"
 ],
 "10000037": [
  5,
  "璃月"
 ],
 "10000055": [
  4,
  "稻妻"
 ],
 "10000046": [
  5,
  "璃月"
 ],
 "10000110": [
  4,
  "纳塔"
 ],
 "10000113": [
  4,
  "纳塔"
 ],
 "10000127": [
  4,
  "挪德卡莱"
 ],
 "10000116": [
  5,
  "挪德卡莱"
 ],
 "10000124": [
  4,
  "挪德卡莱"
 ],
 "10000003": [
  5,
  "蒙德"
 ],
 "10000100": [
  4,
  "纳塔"
 ],
 "10000047": [
  5,
  "稻妻"
 ],
 "10000015": [
  4,
  "蒙德"
 ],
 "10000002": [
  5,
  "稻妻"
 ],
 "10000066": [
  5,
  "稻妻"
 ],
 "10000081": [
  4,
  "须弥"
 ],
 "10000042": [
  5,
  "璃月"
 ],
 "10000101": [
  5,
  "纳塔"
 ],
 "10000061": [
  4,
  "稻妻"
 ],
 "10000029": [
  5,
  "蒙德"
 ],
 "10000056": [
  4,
  "稻妻"
 ],
 "10000065": [
  4,
  "稻妻"
 ],
 "10000108": [
  4,
  "璃月"
 ],
 "10000119": [
  5,
  "挪德卡莱"
 ],
 "10000074": [
  4,
  "须弥"
 ],
 "10000130": [
  5,
  "挪德卡莱"
 ],
 "10000006": [
  4,
  "蒙德"
 ],
 "10000129": [
  5,
  "蒙德"
 ],
 "10000007": [
  5,
  "旅行者"
 ],
 "10000083": [
  4,
  "枫丹"
 ],
 "10000084": [
  5,
  "枫丹"
 ],
 "10000117": [
  5,
  "其他"
 ],
 "10000118": [
  5,
  "其他"
 ],
 "10000106": [
  5,
  "纳塔"
 ],
 "10000080": [
  4,
  "蒙德"
 ],
 "10000136": [
  5,
  "至冬"
 ],
 "10000041": [
  5,
  "蒙德"
 ],
 "10000102": [
  5,
  "纳塔"
 ],
 "10000073": [
  5,
  "须弥"
 ],
 "10000091": [
  5,
  "枫丹"
 ],
 "10000122": [
  5,
  "挪德卡莱"
 ],
 "10000087": [
  5,
  "枫丹"
 ],
 "10000131": [
  5,
  "其他"
 ],
 "10000070": [
  5,
  "须弥"
 ],
 "10000027": [
  4,
  "璃月"
 ],
 "10000034": [
  4,
  "蒙德"
 ],
 "10000150": [
  5,
  "至冬"
 ],
 "10000105": [
  4,
  "纳塔"
 ],
 "10000132": [
  4,
  "蒙德"
 ],
 "10000035": [
  5,
  "璃月"
 ],
 "10000052": [
  5,
  "稻妻"
 ],
 "10000020": [
  4,
  "蒙德"
 ],
 "10000045": [
  4,
  "蒙德"
 ],
 "10000133": [
  5,
  "至冬"
 ],
 "10000054": [
  5,
  "稻妻"
 ],
 "10000053": [
  4,
  "稻妻"
 ],
 "10000097": [
  4,
  "须弥"
 ],
 "10000063": [
  5,
  "璃月"
 ],
 "10000059": [
  4,
  "稻妻"
 ],
 "10000095": [
  5,
  "枫丹"
 ],
 "10000114": [
  5,
  "其他"
 ],
 "10000043": [
  4,
  "蒙德"
 ],
 "10000033": [
  5,
  "至冬"
 ],
 "10000050": [
  4,
  "稻妻"
 ],
 "10000069": [
  5,
  "须弥"
 ],
 "10000137": [
  4,
  "至冬"
 ],
 "10000111": [
  5,
  "纳塔"
 ],
 "10000128": [
  5,
  "蒙德"
 ],
 "10000022": [
  5,
  "蒙德"
 ],
 "10000143": [
  5,
  "至冬"
 ],
 "10000140": [
  5,
  "至冬"
 ],
 "10000075": [
  5,
  "须弥"
 ],
 "10000086": [
  5,
  "枫丹"
 ],
 "10000023": [
  4,
  "璃月"
 ],
 "10000093": [
  5,
  "璃月"
 ],
 "10000026": [
  5,
  "璃月"
 ],
 "10000103": [
  5,
  "纳塔"
 ],
 "10000025": [
  4,
  "璃月"
 ],
 "10000044": [
  4,
  "璃月"
 ],
 "10000058": [
  5,
  "稻妻"
 ],
 "10000048": [
  4,
  "璃月"
 ],
 "10000077": [
  4,
  "璃月"
 ],
 "10000060": [
  5,
  "璃月"
 ],
 "10000049": [
  5,
  "稻妻"
 ],
 "10000109": [
  5,
  "稻妻"
 ],
 "10000064": [
  4,
  "璃月"
 ],
 "10000030": [
  5,
  "璃月"
 ],
 "10000126": [
  5,
  "璃月"
 ]
};
