namespace Rotation;

sealed partial class AtomicActors {
  const string Chant="苍色祷歌",Chorus="月咏",Poem="众心为月",SongApplied="本次爆发已转化月咏",
    MoonlitPrayer="月咏 · 苍色祷歌",BurstPrayer="元素爆发 · 苍色祷歌",SnowPrayer="霜林圣域 · 苍色祷歌",
    SongHeal="一命 · 唱诵",SnowC1="延长灵使形态",SnowC2="二命 · 提高祷歌倍率",SnowC4="四命 · 回能",SnowC6="六命 · 额外月绽放",
    HymnWindow="圣言述咏 · 反应暴击窗口";
  static readonly string[] HymnKeys=[SnowPrayer,MoonlitPrayer,BurstPrayer];
  static void HymnVars(SkillCanvas g){
    foreach(string key in HymnKeys)g.Resource(key,key==SnowPrayer?4096:18);
  }
  static BlueprintNode HymnAmount(SkillCanvas g,string key)=>
    g.Choose(Has(g,key),g.Get(key),g.Const(0),key+"剩余次数");
  static BlueprintNode HymnCount(SkillCanvas g)=>HymnKeys.Select(k=>HymnAmount(g,k)).Aggregate((a,b)=>g.Op("add",a,b,"祷歌总次数"));
  static BlueprintNode UseHymn(SkillCanvas g){
    BlueprintNode consume=null;
    foreach(string key in HymnKeys.Reverse()){
      var has=g.Op("gt",HymnAmount(g,key),g.Const(0));
      consume=If(g,has,"消耗 "+key,g.Add(key,-1),consume);
    }
    return consume;
  }
  static BlueprintNode SongToHymn(SkillCanvas g){
    var ready=g.Op("and",Has(g,Poem),g.Op("not",Has(g,SongApplied)),"爆发期间尚未转化过月咏");
    var convert=g.Op("multiply",HymnAmount(g,Chorus),g.Const(6),"每层月咏转化为六次");
    var grant=Steps(g,g.Write(MoonlitPrayer,convert),HaltStatus(g,MoonlitPrayer,899),HaltStatus(g,SongApplied,900),g.Set(Chorus,0),Status(g,Chorus,0));
    return If(g,g.Op("and",ready,Has(g,Chorus)),"转化月咏为苍色祷歌",grant);
  }
  static BlueprintNode FieldNumber(SkillCanvas g,BlueprintNode trigger,string key,string title){
    var value=g.N("add",title);g.Wire(trigger,value,"a","field."+key);g.Data(g.Const(0),value,"b");return value;
  }
  static BlueprintNode OwnSource(SkillCanvas g,BlueprintNode trigger)=>
    g.Op("eq",Property(g,trigger,"id","source"),new AtomicEffects(g).Actor("id"),"来源为自身");
  static BlueprintNode TypeIs(SkillCanvas g,params string[] tags)=>tags.Select(tag=>
    g.N("eventTag",ModSignature.TagLabels.GetValueOrDefault(tag,tag),n=>n.HitTag=tag)).Aggregate((a,b)=>g.Op("or",a,b));
  BlueprintNode TalentBy(SkillCanvas g,int track,int row,string title){
    var r=Ratio(g,track,row,title);
    g.Data(g.Query(track==1?"rankSkill":track==2?"rankBurst":"rankAttack"),r,"level");return r;
  }
  static BlueprintNode MoonBoost(SkillCanvas g,string title,string tag,BlueprintNode value)=>
    g.Cmd("skillBaseBonus",title,title,value:value,configure:n=>{n.Who="team";n.HitTag=tag;n.Duration=0;});
  void HymnTalent(J pkg){
    var g=new SkillCanvas("月兆 · 苍色祷歌");
    HymnVars(g);g.Resource(SnowC2,1);
    var mod=MoonBoost(g,"月绽放基础伤害","lunarbloom",g.Op("min",Scale(g,g.Query("em"),.000175),g.Const(.14),"至多提高 14%"));
    g.Chain(g.Entry("角色初始化","init"),g.Cmd("skillEnable","贡献一级月兆","moonsign"),g.Cmd("skillEnable","启用月绽放","lunarbloom"),mod);
    var ev=Watch(g,"beforeHit","命中结算前 · 每个目标分别检查");
    var lunar=TypeIs(g,"lunarbloom");
    var bloom=TypeIs(g,"bloom","hyperbloom","burgeon","bountiful");
    var ok=g.Op("and",g.Op("or",lunar,bloom),g.Op("gt",HymnCount(g),g.Const(0)),"存在可用的苍色祷歌");
    var baseRate=g.Choose(lunar,TalentBy(g,2,1,"月绽放倍率"),TalentBy(g,2,0,"绽放系列倍率"),"按反应选择倍率");
    var extra=g.Choose(Is(g,SnowC2),g.Choose(lunar,g.Const(4),g.Const(5)),g.Const(0),"二命增加倍率");
    var value=g.Op("multiply",g.Query("em"),g.Op("add",baseRate,extra),"施放者实时元素精通折算");
    var apply=g.Cmd("skillHitFlat","提高本次反应伤害",value:value);
    var special=g.Op("eq",FieldNumber(g,ev,"attackPayload","本次攻击携带值"),g.Const(611,"霜林圣域六命追击标记"));
    var free=g.Op("and",OwnSource(g,ev),g.Op("and",lunar,special),"自身六命追击不消耗次数");
    g.Chain(ev,g.Test(ok,"苍色祷歌生效"),apply,If(g,g.Op("not",free),"扣除一次祷歌",UseHymn(g)));
    g.Observe(Chant,HymnCount(g));AddTalent(pkg,"innate",g);
  }
  BlueprintNode HymnNormal(SkillCanvas g,BlueprintNode ordinary,HitData h){
    var ready=g.Op("and",Is(g,SnowC6),g.Op("gt",HymnCount(g),g.Const(0)),"六命持有苍色祷歌");
    var extra=ActionHit(g,"苍色祷歌 · 普通攻击",h with{Units=0,ICD="none",Scaling="em",IgnoreDefense=1},
      "lunarbloom","月绽放",rate:g.Const(1.5,"精通倍率"));
    return If(g,ready,"转为月绽放伤害",Seq(g,UseHymn(g),extra),ordinary);
  }
  void HymnBurst(J pkg){
    var g=new SkillCanvas(Title(2));HymnVars(g);g.Resource(Chorus,3);g.Resource(SnowC1,1);
    var m=g.Motion(109,new(){["attack"]=111,["charge"]=110,["skill"]=110,["dash"]=111,["walk"]=111,["swap"]=109});
    m.Timing.EnergyDelay=8;m.Timing.LiveCancel=true;
    g.Data(g.Choose(SpiritReady(g),g.Const(115),g.Const(110),"灵使就绪时的重击衔接"),m,"after_charge");
    g.Chain(g.Entry("施放众心为月","begin"),Status(g,Poem,0),Status(g,SongApplied,0));
    var h=g.Cue("hymn","获得苍色祷歌",96,true,"chorus","苍色祷歌与月咏");
    var light=If(h,Is(h,SnowC1),"一命 · 开启治疗",HaltStatus(h,SongHeal,1200));
    h.Chain(h.Set(BurstPrayer,18),HaltStatus(h,BurstPrayer,899),HaltStatus(h,Poem,900),Seq(h,SongToHymn(h),light));
    Bind(pkg,"burst",g,115,900);
  }
}
