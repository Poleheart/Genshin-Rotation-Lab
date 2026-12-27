namespace Rotation;

sealed partial class AtomicActors {
  void RifleVolley(SkillCanvas root){
    var fire=root.Group("fire","反向击发 · 已装填部分");
    var flow=new List<BlueprintNode>{fire.Test(Is(fire,SpiritAim),"同一轮只能击发一次"),fire.Set(SpiritAim,0)};
    for(int i=0;i<6;i++){
      string key="bullet"+i;
      var g=root.Group(key,"依次发射 · 第 "+(i+1)+" 枚");
      var fallback=EnemiesIn(g,"十米内的目标",10);fallback.Overlap=true;
      var list=g.N("readScan","击发时确定名单",n=>n.Text="volley");
      g.Wire(fallback,list,"input","objects");
      var index=g.Op("subtract",g.Get(SpiritCount),g.Const(i),"从最后一枚开始");
      var value=g.Const(0,"首枚总是风元素");
      for(int j=2;j<=6;j++)value=g.Choose(g.Op("eq",index,g.Const(j)),g.Get(LoadedSlot(j)),value,"第 "+j+" 枚");
      var el=ShellElement(g,value);
      var boosted=g.Op("gt",value,g.Const(0),"本发焕光追影弹");
      var pieces=NumberOf(g,ShadowPool(g,true),"可转化元素种类");
      var count=g.Op("add",pieces,g.Get(ShadowC2),"二命额外获得一层");
      var bonus=g.Choose(HasAsc(g,1),ByTier(g,count,"子弹的戏法",.15,.35,.65),g.Const(0));
      BlueprintNode Launch(bool shine){
        string kind=shine?"ChascaShining":"ChascaShadowhunt";
        string title=shine?"焕光追影弹":"追影弹";
        var h=Spell(1,shine?1:0,"anemo",.1,0,0,kind:"none",icd:"pair",center:"current")
          with{Nightsoul=true,IcdTag=kind,IcdGroup=kind,Factor=.01};
        var hit=ActionHit(g,title,h,"charge",title,rate:TalentBy(g,1,shine?1:0,title+"倍率"),snapshotFrames:g.Const(0),
          candidates:Members(g,"current"),elementChoice:shine?el:null,keepCallbacks:true);
        var nodes=root.Doc.Groups.Single(v=>v.Id==key).Nodes;
        if(shine)g.Data(bonus,nodes.Last(n=>n.Type=="skillDamage"),"bonus");
        g.Data(Scale(g,g.Get(SpiritLoad),1.2,"快速装填 · 提高 120% 暴击伤害"),nodes.Last(n=>n.Type=="skillSnapshot"),"snapshotCD");
        var energy=Steps(g,g.Test(Same(g,SpiritOrb,0),"本次加持中首次命中"),g.Set(SpiritOrb,1),
          g.Cmd("skillParticle","产生五枚风元素微粒",SpiritOrb,5,configure:n=>n.Element="anemo"));
        if(shine){
          var extra=Steps(g,g.Test(AllTrue(g,Is(g,ShadowC2),Same(g,SpiritFlare,0)),"二命 · 每轮至多一次"),
            g.Set(SpiritFlare,1),ShellBlast(g,el,ShadowC2));
          energy=Seq(g,energy,extra);
        }
        FirstResponse(g,hit,energy);
        return hit;
      }
      var shot=If(g,boosted,"按装填元素选择弹种",Launch(true),Launch(false));
      var delay=g.Timer(4+3*i,"发射后依次命中",shot,"independentCharacter");
      RoundTarget(g,list,i,delay);
      flow.Add(If(fire,fire.Op("gt",fire.Get(SpiritCount),fire.Const(i)),"本发已装填",fire.Invoke(key)));
    }
    fire.Chain(flow[0],flow[1],ChainParts(fire,[..flow.Skip(2)]));
  }
}
