namespace Rotation;

sealed partial class AtomicActors {
  const string Dance="影舞",Mirage="剩余幻戏",Veil="伪秘之帷",VeilGain="获得伪秘之帷",Snake="蛇行中",
    VeilMode="二命 · 延长伪秘之帷",SeedWindow="诳言之核转化期",BloomWindow="月绽放后的五秒",
    ShadeBonus="一命 · 虚影倍率提升",FinalShade="六命 · 终幕",MoonBurst="爆发消耗的伪秘之帷";
  static string VeilSlot(int index)=>Veil+" · 第 "+index+" 层";
  static BlueprintNode FullMoon(SkillCanvas g)=>g.Op("ge",g.Query("moonsign"),g.Const(2),"月兆 · 满辉");
  static BlueprintNode VeilCount(SkillCanvas g){
    var levels=new Queue<BlueprintNode>();
    for(int i=1;i<=5;i++)levels.Enqueue(g.Choose(Has(g,VeilSlot(i)),g.Const(1),g.Const(0),"第 "+i+" 层"));
    while(levels.Count>1)levels.Enqueue(g.Op("add",levels.Dequeue(),levels.Dequeue(),"当前层数"));
    return levels.Dequeue();
  }
  static BlueprintNode ScreenSet(SkillCanvas g,string key,double radius,string title,bool overlap=false){
    var filter=g.N("filterSet",title,n=>{n.Element="any";n.Text="player";n.Status="stable";n.Overlap=overlap;});
    var area=g.N("skillRange","距角色 "+radius+" 米",n=>{n.Text="circle";n.BoxW=radius;n.Num=0;});
    Target(g,filter,key,"input");g.Wire(area,filter,"area","area");return filter;
  }
  static BlueprintNode ConvertSeed(SkillCanvas g,BlueprintNode set){
    var convert=g.Cmd("skillConvertCore","转化为诳言之核",fallback:2,configure:n=>n.Duration=720);
    g.Wire(set,convert,"objects","objects");return convert;
  }
  static BlueprintNode AbsorbSeed(SkillCanvas g){
    var set=ScreenSet(g,"ownCores",6,"可吸收的诳言之核");
    var count=g.N("summarize","范围内的诳言之核数量",n=>n.Text="count");
    g.Wire(set,count,"objects","objects");
    var remove=g.N("skillTakeCore","吸收诳言之核");
    g.Wire(set,remove,"objects","objects");
    return Steps(g,g.Test(g.Op("gt",count,g.Const(0)),"找到诳言之核"),g.Change(VeilGain,count),remove);
  }
  static void WeaveVeil(SkillCanvas g,int max,int frames){
    // Refilling at the cap replaces the shortest remaining timer. Earlier
    // sockets win when several layers were applied in one frame.
    var left=Enumerable.Range(1,max).Select(i=>g.Query("status",VeilSlot(i),VeilSlot(i)+"剩余帧")).ToArray();
    var active=Enumerable.Range(1,max).Select(i=>Has(g,VeilSlot(i))).ToArray();
    BlueprintNode pick=null;
    for(int i=max-1;i>=0;i--){
      var write=HaltStatus(g,VeilSlot(i+1),frames-1);
      if(i==max-1){pick=write;continue;}
      var free=g.Op("not",active[i]);
      BlueprintNode oldest=active[i];
      for(int j=i+1;j<max;j++)
        oldest=g.Op("and",oldest,g.Op("and",active[j],g.Op("le",left[i],left[j],"较早获得")));
      pick=If(g,g.Op("or",free,oldest),"空槽优先，满层时刷新最早一层",write,pick);
    }
    var amount=max==5?200:100;
    var effect=g.Cmd("skillStat",Veil+" · 元素精通提升",Veil+" · 满层",amount,configure:n=>{
      n.Stat="em";n.Duration=480;n.Hitlag=true;
    });
    Seq(g,pick,If(g,g.Op("ge",VeilCount(g),g.Const(max)),"达到 "+max+" 层",effect),"增加一层，再检查精通加成");
  }
  static void VeilInnate(J pkg){
    var g=new SkillCanvas("月兆 · 伪秘之帷");
    g.Resource(Mirage,3);g.Resource(VeilGain,1000000);g.Resource(VeilMode,1);
    var moon=g.Cmd("skillEnable","提供一级月兆","moonsign");
    var bloom=g.Cmd("skillEnable","启用月绽放","lunarbloom");
    var baseBonus=g.Op("min",Scale(g,g.Query("em"),.000175,"每点元素精通提供的基础伤害加成"),g.Const(.14),"上限 14%");
    var mod=g.Cmd("skillBaseBonus","提高手段造成的月绽放基础伤害","月绽放基础伤害",value:baseBonus,configure:n=>{
      n.Who="team";n.HitTag="lunarbloom";n.Duration=0;
    });
    g.Chain(g.Entry("角色初始化","init"),moon,bloom,mod);
    WeaveVeil(g.Group("three","伪秘之帷 · 至多三层"),3,540);
    WeaveVeil(g.Group("five","伪秘之帷 · 至多五层"),5,840);
    var add=If(g,Is(g,VeilMode),"二命改变上限与时间",g.Invoke("five"),g.Invoke("three"));
    var change=g.Entry("每次获得伪秘之帷","change",variable:VeilGain);
    var gain=g.Clock("difference");
    g.Chain(change,g.Test(g.Op("gt",gain,g.Const(0)),"新增层数"),Repeat(g,gain,add,"逐层处理"));
    g.Chain(g.Entry("退场清除影舞","swap"),Status(g,Dance,0),g.Set(Mirage,0));
    g.Observe(Veil,VeilCount(g));
    g.Observe("草露",g.Query("verdantDew"));g.Observe("山月草露",g.Query("moonridgeDew"));
    g.Observe("草露进度%",g.Query("dewProgress"));g.Observe("草露生成剩余帧",g.Query("dewFrames"));
    AddTalent(pkg,"innate",g);
    var a=new SkillCanvas("诳言之核");
    var core=Watch(a,"dendroCore","普通草原核实际生成时");
    a.Chain(core,a.Test(Has(a,SeedWindow),"处于转化期"),ConvertSeed(a,Members(a,"target")));
    AddTalent(pkg,"a1",a);
  }
}
