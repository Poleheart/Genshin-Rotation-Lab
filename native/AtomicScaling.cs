namespace Rotation;

static partial class AtomicCatalog {
  static void ScalingWeapons(Action<Recipe> add){
    void Weapon(string id,string label,Action<AtomicEffects> make)=>add(new("weapon",id,label,false,[new(label,0,make)]));
    void Life(string id,bool low){
      Part hp=new("生命值上限",0,a=>a.Define(ModSignature.Panel,"hp%",a.Refined(20,5,"生命值上限")));
      Part atk=new("按生命值转化攻击力",0,a=>{
        var ratio=a.Refined(low?0.8:1.2,low?0.2:0.3,"攻击力转化比例");
        if(low){
          a.ConvertedAttribute();
          var below=a.Op("le",a.Actor("hpRatio"),a.Percent(50,"生命值门槛"),"生命值不超过门槛");
          var extra=a.When(below,a.Refined(1,0.2,"额外转化比例"),a.Percent(0,"常规额外值"),"低生命值额外转化");
          ratio=a.Op("add",ratio,extra,"合计转化比例");
        }
        var gain=a.Op("multiply",a.Actor("maxHP"),ratio,"攻击力增加值");
        a.Define(ModSignature.Panel,"atk",a.AsAmount(gain),null,true);
      });
      add(new("weapon",id,"生命值上限，按生命值转化攻击力"+(low?"，低生命值追加转化":""),false,[hp,atk]));
    }
    Life("primordialjadecutter",false);Life("staffofhoma",true);
    Weapon("calamityofeshu","护盾庇护时普攻与重击增伤、暴击率",a=>{
      var gate=a.All(a.Actor("shielded"),a.Tag("normal","charge"));
      a.Attack("dmg%",20,5,gate);a.Attack("cr",8,2,gate);
    });
    Weapon("moonweaversdawn","按元素爆发能量需求分档增伤",a=>{
      var cost=a.Actor("maxEnergy");
      var middle=a.When(a.Op("le",cost,a.Number(60,"中档上限"),"符合中档"),a.Refined(16,4,"中档加成"),a.Percent(0,"额外加成"),"检查中档");
      var amount=a.When(a.Op("le",cost,a.Number(40,"低档上限"),"符合低档"),a.Refined(28,7,"低档加成"),middle,"检查低档");
      var total=a.Op("add",a.Refined(20,5,"基础加成"),amount,"合计爆发加成");
      a.Define(ModSignature.Attack,"dmg%",a.AsPercent(total),a.Tag("burst"));
    });
    foreach(string id in new[]{"wavebreakersfin","mouunsmoon","akuoumaru"})
      Weapon(id,"按全队能量上限之和提高元素爆发伤害",a=>{
        a.AfterTeamReady();
        var total=a.Team("sum","maxEnergy","全队能量上限合计");
        var bonus=a.Op("multiply",total,a.Refined(0.12,0.03,"每点能量增伤"),"按能量折算");
        var gain=a.Op("min",bonus,a.Refined(40,10,"伤害加成上限"),"限制总加成");
        a.Define(ModSignature.Attack,"dmg%",a.AsPercent(gain),a.Tag("burst"));
      });
    Weapon("balladofthefjords","队伍元素类型不少于三种时提高元素精通",a=>{
      var kinds=a.Team("distinct","element","队伍中不同元素的数量");
      var gate=a.Op("ge",kinds,a.Number(3,"元素类型门槛"),"满足队伍要求");
      a.Define(ModSignature.Panel,"em",a.AsAmount(a.Flat(120,30,"元素精通")),gate);
    });
    Weapon("sharpshootersoath","命中弱点时增伤",a=>a.Attack("dmg%",24,6,a.Event("weakPoint")));
    Weapon("amosbow","普攻与重击增伤，按箭矢飞行帧数追加",a=>{
      var period=a.Op("max",a.Number(1,"最短间隔"),a.Number(6,"每层飞行帧"),"有效间隔");
      var age=a.Op("divide",a.Event("travelFrames"),period,"飞行时段");
      var whole=a.Op("toNumber",a.Op("floor",age,null,"完整时段"),null,"完整时段数");
      var stacks=a.Op("min",whole,a.Number(5,"叠加上限"),"有效层数");
      var extra=a.Op("multiply",stacks,a.Refined(8,2,"每层增伤"),"飞行时间增伤");
      var total=a.Op("add",a.Refined(12,3,"基础增伤"),extra,"总伤害加成");
      a.Define(ModSignature.Attack,"dmg%",a.AsPercent(total),a.Tag("normal","charge"),true);
    });
    Weapon("ultimateoverlordsmegamagicsword","基础攻击力加成与帮助美露莘的数量（配装或组输入）",a=>{
      var cap=a.Op("max",a.Number(6,"计数上限"),a.Number(1,"最小上限"),"有效上限");
      var positive=a.Op("max",a.WeaponArg("melusines",6,"帮助过的美露莘"),a.Number(0,"最低计数"),"不低于零");
      var count=a.Op("min",positive,cap,"有效数量");
      var bonus=a.Op("divide",count,cap,"帮助进度");
      var factor=a.Op("add",a.Number(1,"基础倍率"),bonus,"合计倍率");
      a.Define(ModSignature.Panel,"atk%",a.AsPercent(a.Op("multiply",factor,a.Refined(12,3,"攻击力加成"),"合计攻击力加成")));
    });
  }
}
