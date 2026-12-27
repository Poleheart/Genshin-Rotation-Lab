namespace Rotation;

sealed partial class FrostTrials {
  internal static readonly int[] Markers=[0,20,21,80,81,140,141,200,201];
  internal static J[] Axis()=>[Step("skill"),Step("skill"),Step("charge"),Step("charge")];
  internal static J Pair(J p){
    var mate=p["team"][0].Copy();
    var id=ActorLibrary.NewId();
    mate["id"]=id;mate["avatar"]["id"]=id;
    p["team"].AsArray().Add(mate);return p;
  }
  internal static J Grade(J p,int c){
    p["team"][0]["cons"]=c;return p;
  }
  static J[] Expand(IEnumerable<J> steps)=>steps.SelectMany(x=>Enumerable.Repeat(x,Math.Clamp(x["times"].I(),1,20))).ToArray();
  void Stacks(J d,int who,params (int At,int Expected)[] points){
    foreach(var (f,n) in points)Proof.Equal(Seal(d,f,who),n,"队员 "+(who+1)+" · 霜印",f);
  }
  void Em(J d,int who,params (int At,double Expected)[] points){
    foreach(var (f,n) in points)Proof.Near(Unit(d,f,who)[10].D(),n,"队员 "+(who+1)+" · 元素精通",f);
  }
  void HitSequence(J d,int targets,params int[] frames){
    var hits=Hits(d);
    foreach(var f in frames){
      var here=hits.Where(x=>x[0].I()==f).ToList();
      Proof.Equal(here.Count,targets,"本帧出伤次数",f);
      Proof.Equal(here.Select(x=>x[6].I()).Distinct().Count(),targets,"独立命中目标",f);
    }
    Proof.Equal(hits.Count,frames.Length*targets,"全轴命中数",hits.FirstOrDefault(x=>!frames.Contains(x[0].I()))?[0].I()??-1);
  }
  async Task CheckCombo(J package,J member,CancellationToken ct){
    Proof.Slot="attack1";
    var d=await Measure("A1 → A2 → A3",TestPlan(member,Step("attack",3)),ct,0);
    var h=Hits(d);
    Proof.Equal(h.Count,3,"普攻连段命中数");
    var starts=d["bars"][0][0].I();
    var offsets=new List<int>();var ratios=new List<double>();
    var next=package.Copy();
    for(int i=0;i<3;i++){
      var slot="attack"+(i+1);
      Proof.Slot=slot;
      var doc=FrostGraphs.Read(package,slot);
      offsets.Add(h[i][0].I()-starts);
      int duration=package["actor"]["moves"][slot]["frames"].I();
      Proof.Equal(duration,30,"普攻第 "+(i+1)+" 段时长");
      starts+=duration;
      ratios.Add(Math.Round(Uncrit(d,h[i]),2));
      var group=doc.Groups.FirstOrDefault(g=>g.Nodes.Any(n=>n.Type=="input")&&g.Nodes.Any(n=>n.Type=="output"));
      Proof.Require(group!=null,ActorLayout.Label(package,slot)+" · 可复用接口","提供输入和输出的组",group?.Name??"缺少组接口");
      if(i==1){
        var ratio=group.Nodes.First(n=>n.Type=="input");ratio.Value*=1.25;
        ActorLibrary.Bind(next,slot,doc);
      }
    }
    Proof.Equal(offsets.Distinct().Count(),3,"三个不同的命中偏移");
    Proof.Equal(ratios.Distinct().Count(),3,"三个不同的倍率");
    Proof.Slot="attack2";
    var changed=await Measure("仅把 A2 输入提高 25%",TestPlan(await ActorLibrary.Compile(next),Step("attack",3)),ct);
    Proof.Equal(Hits(changed).Count,3,"改数后命中数");
    for(int i=0;i<3;i++){
      Proof.Near(Uncrit(changed,Hits(changed)[i]),ratios[i]*(i==1?1.25:1),"独立倍率 · A"+(i+1),h[i][0].I(),.05);
    }
    var canceled=await Measure("普攻 → 冲刺取消 → 普攻",TestPlan(member,Step("attack"),Step("dash"),Step("attack")),ct);
    Proof.Equal(Hits(canceled).Count,2,"冲刺后命中数");
    var swap=await Measure("A2 后切人再切回",Pair(TestPlan(member,Step("attack",2),Step("attack",1,1),Step("attack"))),ct);
    Proof.Equal(Hits(swap).Count,4,"切换后命中数");
    foreach(var test in new[]{canceled,swap}){
      var last=Hits(test).Last();
      Proof.Near(Uncrit(test,last),ratios[0],"重新从第一段开始",last[0].I(),.05);
    }
    Proof.Message="三段各自命中。取消或切回后从 A1 开始，单改 A2 不影响 A1 和 A3。";
  }

  async Task CheckCounter(J member,J[] axis,CancellationToken ct,bool exercise){
    Proof.Slot="skill";
    var d=await Measure("单木桩 · 资源逐帧表",TestPlan(member,axis),ct,Markers);
    Stacks(d,0,(0,0),(20,0),(21,2),(80,2),(81,3));
    Proof.Slot="charge";
    Stacks(d,0,(140,3),(141,2),(200,2),(201,1));
    HitSequence(d,1,21,81,141,201);
    if(exercise){
      for(int f=0;f<=201;f++){
        int count=Seal(d,f);
        if(f==0||f==201||count!=Proof.Curve[^1].Units)Proof.Curve.Add(new(f,count));
      }
      var doubleHit=await Measure("双木桩 · 每次施放只结算一次",Change(TestPlan(member,axis),"targets",2),ct,Markers);
      HitSequence(doubleHit,2,21,81,141,201);
      foreach(int f in Markers)Stacks(doubleHit,0,(f,Seal(d,f)));
      var miss=await Measure("远桩 · 12 米",Change(TestPlan(member,axis),"distance",12),ct,Markers);
      Proof.Equal(Hits(miss).Count,0,"全部落空");
      foreach(int f in Markers)Stacks(miss,0,(f,0));
    }
    var switched=await Measure("甲 E → 乙 E → 甲 Z",Pair(TestPlan(member,Step("skill"),Step("skill",1,1),Step("charge"))),ct,0,21,93,165);
    HitSequence(switched,1,21,93,165);
    Stacks(switched,0,(21,2),(93,2),(165,1));
    Stacks(switched,1,(21,0),(93,2),(165,2));
    Proof.Message=exercise?"单桩与双桩的资源变化一致。远桩落空，切人后各自持有霜印。":"同一角色的 E 和 Z 共用霜印。换到另一名同模板队员时独立计数。";
  }

  async Task CheckBranch(J package,J member,CancellationToken ct){
    Proof.Slot="charge";
    var d=await Measure("E → Z → Z → Z · 一层与零层对照",TestPlan(member,Step("skill"),Step("charge",3)),ct,0,20,80,140,200);
    Stacks(d,0,(21,2),(80,2),(81,1),(140,1),(141,0),(201,0));
    HitSequence(d,1,21,81,141,201);
    var hits=Hits(d);
    var baseHit=Uncrit(d,hits[3]);var boosted=Uncrit(d,hits[2]);
    Proof.Near(boosted,1.5*baseHit,"一层重击 · 普通重击的 150%",141,.05);
    Proof.Near(Uncrit(d,hits[1]),boosted,"有层数即强化",81,.05);
    var duo=await Measure("双木桩 · E → Z",Change(TestPlan(member,Step("skill"),Step("charge")),"targets",2),ct,80);
    HitSequence(duo,2,21,81);Stacks(duo,0,(21,2),(81,1));
    foreach(var h in Hits(duo).Skip(2))Proof.Near(Uncrit(duo,h),boosted,"双目标均强化",81,.05);
    var spent=package.Copy();var cast=FrostGraphs.Read(spent,"charge");
    var g=SkillCanvas.LessonPart(cast);
    g.Chain(g.Entry("注入 · 起手后失去霜印","begin"),g.Timer(10,"仅检验起手锁定",g.Set(FrostGraphs.SealName,0),"owner","中途清除"));
    ActorLibrary.Bind(spent,"charge",cast);
    var delayed=await Measure("F71 清层 · 保留起手时已经确定的强化",TestPlan(await ActorLibrary.Compile(spent),Step("skill"),Step("charge")),ct,61,71,81);
    HitSequence(delayed,1,21,81);
    Stacks(delayed,0,(61,2),(71,0),(81,0));
    Proof.Near(Uncrit(delayed,Hits(delayed)[1]),boosted,"已确定的强化不重新判断",81,.05);
    var away=package.Copy();var z=FrostGraphs.Read(away,"charge");
    foreach(var n in FrostGraphs.Nodes(z).Where(n=>n.Type=="skillRange"))n.BoxW=.1;
    ActorLibrary.Bind(away,"charge",z);
    var miss=await Measure("仅缩小 Z 范围 · 有层落空",TestPlan(await ActorLibrary.Compile(away),Step("skill"),Step("charge")),ct,80,81,121);
    HitSequence(miss,1,21);Stacks(miss,0,(21,2),(81,2),(121,2));
    Proof.Message="有层时强化，零层时普通重击照常发射。命中两个目标只扣一层，落空保留。";
  }

  async Task CheckLife(J member,CancellationToken ct){
    Proof.Slot="c1";
    var p=TestPlan(member,Step("skill"));
    var c0=await Measure("零命 · 战技",p,ct,0,1,90,91);
    var baseEm=Unit(c0,0)[10].D();
    Em(c0,0,(1,baseEm),(90,baseEm),(91,baseEm));
    var c1=await Measure("一命 · 自然到期",Grade(p.Copy(),1),ct,0,1,90,91);
    var normal=baseEm+60;var boosted=normal+30;
    Em(c1,0,(0,normal));
    Proof.Slot="skill";
    Em(c1,0,(1,boosted),(90,boosted),(91,normal));
    var again=await Measure("一命 · 重新施放",Grade(TestPlan(member,Step("skill",2)),1),ct,60,61,90,91,150,151);
    Em(again,0,(60,boosted),(61,boosted),(91,boosted),(150,boosted),(151,normal));
    var clean=await Measure("一命 · 第二次 E 输入 clear=1",Grade(TestPlan(member,Step("skill"),Step("skill",1,0,"clear=1")),1),ct,60,61,90,91);
    Em(clean,0,(60,boosted),(61,normal),(91,normal));
    Proof.Message="一命常驻增加 60 点元素精通。额外 30 点持续 90 帧，刷新不叠加，主动清除只撤销第二份。";
  }

  internal static J Host(J member,string slot)=>member["avatar"]?["publicInputs"]?[slot];
  internal static J Input(J member,string slot,string title)=>
      (Host(member,slot)?["inputs"] as Arr)?.FirstOrDefault(a=>a["name"].Str()==title)
      ??throw new InvalidDataException("请在「"+slot+"」公开「"+title+"」。");
  internal void Exposed(J package,J member,string slot,string title,string unit,double expected){
    Proof.Slot=slot;
    var info=Input(member,slot,title);
    static string UnitName(string u)=>u switch{"integer"=>"整数","percent"=>"百分比","number"=>"无量纲",_=>u};
    Proof.Equal(UnitName(info["integer"].Yes()?"integer":info["unit"].Str()),UnitName(unit),title+" · 单位");
    Proof.Near(info["default"].D(),expected,title+" · 默认值");
    var input=FrostGraphs.Read(package,slot).Nodes.FirstOrDefault(n=>n.Id==info["id"].Str());
    Proof.Require(input?.ParameterHint?.Length>0,title+" · 输入说明","有说明",input?.ParameterHint??"未填写");
  }
  async Task CheckInputs(J package,J member,CancellationToken ct){
    const string E=FrostGraphs.BaseRatio,G=FrostGraphs.Gain,Z=FrostGraphs.Extra;
    Exposed(package,member,"skill",E,"percent",180);
    Exposed(package,member,"skill",G,"integer",2);
    Exposed(package,member,"charge",Z,"percent",150);
    var main=ReleaseInputs.NewMember(member.Copy());var other=ReleaseInputs.NewMember(member.Copy());
    ReleaseInputs.Set(Input(other,"skill",E),225);
    ReleaseInputs.Set(Input(other,"skill",G),1);
    ReleaseInputs.Set(Input(other,"charge",Z),180);
    J Sequence(J m)=>TestPlan(m,Step("skill"),Step("charge",2));
    var before=await Measure("默认挂载 · 180% / 2 / 150%",Sequence(main),ct,21,81,141);
    HitSequence(before,1,21,81,141);Stacks(before,0,(21,2),(81,1),(141,0));
    var after=await Measure("独立覆盖 · 225% / 1 / 180%",Sequence(other),ct,21,81,141);
    HitSequence(after,1,21,81,141);Stacks(after,0,(21,1),(81,0),(141,0));
    double V(J d,int i)=>Uncrit(d,Hits(d)[i]);
    Proof.Slot="skill";
    Proof.Near(V(after,0),V(before,0)*1.25,"单独提高 E 倍率",21,.05);
    Proof.Slot="charge";
    Proof.Near(V(before,1),V(after,2)*1.5,"默认强化倍率",81,.05);
    Proof.Near(V(after,1),V(after,2)*1.8,"覆盖强化倍率",81,.05);
    var altered=package.Copy();
    var skill=FrostGraphs.Read(altered,"skill");
    skill.Nodes.Single(n=>n.Id==Input(member,"skill",E)["id"].Str()).Value=200;
    ActorLibrary.Bind(altered,"skill",skill);
    var fresh=ReleaseInputs.NewMember(await ActorLibrary.Compile(altered));
    var fresh2=fresh.Copy();
    ReleaseInputs.Merge(Host(main,"skill"),Host(fresh,"skill"),"凝霜");
    ReleaseInputs.Merge(Host(other,"skill"),Host(fresh2,"skill"),"凝霜");
    Proof.Slot="skill";
    Proof.Near(Input(fresh,"skill",E)["value"].D(),200,"跟随新默认");
    Proof.Near(Input(fresh2,"skill",E)["value"].D(),225,"保留显式覆盖");
    Proof.Near(Input(main,"skill",E)["value"].D(),180,"旧快照值");
    Proof.Message="两份挂载的倍率和层数彼此独立。默认改成 200% 后，显式覆盖仍是 225%，旧队伍保留 180%。";
  }

  internal async Task VerifyM(string id,J package,CancellationToken ct,J[] actions=null){
    var member=await ActorLibrary.Compile(package);
    ct.ThrowIfCancellationRequested();
    switch(id){
      case "M1": await CheckCombo(package,member,ct);break;
      case "M2": await CheckCounter(member,Axis(),ct,false);break;
      case "M3": await CheckBranch(package,member,ct);break;
      case "M4": await CheckLife(member,ct);break;
      case "M5": await CheckInputs(package,member,ct);break;
      case "M6":{
        var steps=actions??[];
        Proof.Equal(string.Join(" → ",Expand(steps).Select(s=>s["key"].Str() switch{"skill"=>"E","charge"=>"Z","burst"=>"Q","attack"=>"A",_=>"?"})),"E → E → Z → Z","自主编排");
        await CheckCounter(member,steps,ct,true);break;
      }
      default:throw new InvalidDataException("中等练习编号无效。");
    }
  }
}
