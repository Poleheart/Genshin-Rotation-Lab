namespace Rotation;

sealed partial class EmberBlueprint {
 static SkillCanvas Passive(){
    var g=new SkillCanvas("承载火种");Vars(g,Fire,Form,Parry,Frenzy);
    var help=Watch(g,"support","收到支援");
    g.Chain(help,g.Test(Property(g,help,"isSelf"),"实际接收人为自己"),TestField(g,help,"first","本次施放首次支援"),
       g.Add(Fire,1),Stat(g,"支援 · 暴击伤害","cd",g.Const(.30),360));
    var check=Watch(g,"beforeLoss","敌方攻击结算前");
    var protect=g.Cmd("skillSurvive","致命攻击保护",value:Scale(g,g.Query("hp"),.25,"保留四分之一生命值"));
    g.Wire(protect,End(g,World));
    var mitigate=If(g,Is(g,Parry),"弑魂之炽生效",g.Cmd("skillMitigate","减免 75%",fallback:.75));
    g.Chain(check,g.Test(Property(g,check,"isSelf"),"保护自身"),TestField(g,check,"external","敌方伤害"),
      g.Test(Is(g,Form),"变身期间"),Seq(g,mitigate,protect,"先减免再检查致命伤害"));
    var loss=Watch(g,"afterLoss","真实受击");
    g.Chain(loss,g.Test(Property(g,loss,"isSelf"),"本人受击"),TestField(g,loss,"external","排除队友消耗生命"),
      g.Test(g.Op("gt",ReadField(g,loss,"actual","实际扣除"),g.Const(0)),"受伤大于零"),
      g.Add(Fire,1),g.Test(Is(g,Parry),"反击窗口内"),g.Add(Frenzy,1));
    return g;
 }
 static SkillCanvas Recovery(){
    var g=new SkillCanvas("长夜尽时");Vars(g,Ember);
    g.Chain(g.Entry("突破一","init"),g.Set(Ember,3));return g;
 }
 static SkillCanvas Aid(){
    var g=new SkillCanvas("同伴的援手");
    var aid=Watch(g,"support","队友施放");
    var kind=ReadField(g,aid,"kind","支援类型");
    g.Chain(aid,g.Test(Property(g,aid,"isSelf"),"作用于自身"),
       g.Test(g.Op("gt",kind,g.Const(1,"属性修正")),"治疗、护盾或能量支援"),
       g.Cmd("skillAttackMod","伤害加成","同伴的援手",.45,configure:n=>{n.Stat="dmg%";n.HitTag="any";n.Duration=480;}));
    return g;
 }
 static SkillCanvas Constellation(int c){
    var g=new SkillCanvas(new[]{"","延烧的晨星","流火未息","负世的尽头","弑魂余烬","无尽的黎明","终焉之外"}[c]);
    var start=g.Entry("命之座生效","init");
    switch(c){
      case 1:
        Vars(g,Form);
        g.Chain(start,Stat(g,"变身暴击伤害","cd",Toggle(g,Form,.5,"变身暴击伤害提高")));
        break;
      case 2:
        Vars(g,Form,Extra);
        g.Chain(start,g.Set(Extra,1));
        var debuff=g.Cmd("skillResist","火元素抗性降低","流火",-.20,configure:n=>{n.Element="pyro";n.Duration=36000;});
        var clear=g.Cmd("skillRevoke","撤销减抗","流火");
        Target(g,debuff,"enemies");Target(g,clear,"enemies");
        g.Chain(g.Entry("形态切换","change",variable:Form),If(g,Is(g,Form),"卡厄斯兰那",debuff,clear));
        break;
      case 3:g.Chain(start,Upgrade(g,"burst"),Upgrade(g,"attack",1));break;
      case 4:Vars(g,Riposte);g.Chain(start,g.Set(Riposte,4));break;
      case 5:g.Chain(start,Upgrade(g,"skill"));break;
      case 6:Vars(g,Fire,Chase);g.Chain(start,g.Add(Fire,6),g.Set(Chase,1));break;
    }
    return g;
 }
 internal static async Task<J> Create(){
    var pkg=await Actor("白厄","CLAYMORE","pyro",4,"cd",60,1180,27.5,61);
    for(int i=0;i<4;i++)
       Bind(pkg,"attack"+(i+1),Basic("normal",i+1,new[]{1.51,1.55,1.85,2.31}[i],new[]{16,17,20,24}[i]),new[]{39,41,49,57}[i]);
    Bind(pkg,"charge",Basic("charge",0,2.0,36),63);
    Bind(pkg,"low_plunge",Basic("plunge",1,2.94,28),64);
    Bind(pkg,"high_plunge",Basic("plunge",2,3.67,38),74);
    Bind(pkg,"skill",Skill(),96);Bind(pkg,"burst",Burst(),75,720);
    Bind(pkg,"innate",Passive());Bind(pkg,"a1",Recovery());Bind(pkg,"a4",Aid());
    for(int c=1;c<=6;c++)Bind(pkg,"c"+c,Constellation(c));
    return pkg;
 }
}
