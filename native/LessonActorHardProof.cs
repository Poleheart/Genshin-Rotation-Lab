using System.Globalization;

namespace Rotation;

sealed partial class FrostTrials {
  internal static readonly int[] Pulses=[31,91,151,211,271];

  internal static J[] Events(J report,string type,string marker="",int who=0)=>
      report["events"].AsArray().Where(e=>e[1].I()==who&&e[2].Str()==type&&e[3].Str().Contains(marker)).ToArray();
  static int Count(J d,string marker,int f,int who=0)=>Events(d,"召唤物与领域",marker,who).Count(e=>e[0].I()==f);

  internal async Task VerifyD(string id,J package,CancellationToken ct){
    var member=await ActorLibrary.Compile(package);
    ct.ThrowIfCancellationRequested();
    Proof.Slot="burst";
    switch(id){
      case "D1":await CheckTable(package,ct);break;
      case "D2":await CheckCost(package,member,ct);break;
      case "D3":await CheckZone(package,member,ct);break;
      case "D4":await CheckMembers(package,member,ct);break;
      case "D5":await CheckForms(package,member,ct);break;
      case "D6":await CheckTraits(package,member,ct);break;
      case "D7":await CheckPublicPulse(package,member,ct);break;
      default:throw new InvalidDataException("困难练习编号无效。");
    }
  }

  async Task CheckTable(J package,CancellationToken ct){
    // Reload the exact draft as a new object before looking up its slots.
    var fresh=J.Parse(package.ToJsonString());
    var player=await ActorLibrary.Compile(fresh);
    foreach(var slot in FrostGraphs.Slots){
      Proof.Slot=slot;
      if(slot is "a1" or "a4"||slot.Length==2&&slot.StartsWith("c")){
        var row=ActorLayout.Definition(fresh,slot);
        Proof.Equal(!string.IsNullOrWhiteSpace(row?["name"].Str())?"已登记":"缺少","已登记",slot+" · 天赋或命座");
        if(slot.StartsWith("c"))Proof.Equal(row["cons"].I(),slot[1]-'0',slot+" · 所需命之座层数");
        else Proof.Equal(row["ascension"].I(),slot=="a1"?1:4,slot+" · 所需突破阶数");
      }else{
        var graph=FrostGraphs.Read(fresh,slot);
        var move=fresh["actor"]["moves"][slot];
        Proof.Equal(move["name"].Str(),graph.Name,slot+" · 动作与来源");
        Proof.Equal(move["frames"].I()>0?"已填写":"未填写","已填写",slot+" · 动作总帧");
      }
    }
    Proof.Slot="burst";
    Proof.Equal(fresh["actor"]["energy"].I(),60,"元素能量上限");
    Proof.Equal(fresh["actor"]["moves"]["burst"]["cd"].I(),720,"爆发冷却");
    Proof.Slot="low_plunge";
    var d=await Measure("低空下落攻击 → 高空下落攻击",TestPlan(player,Step("low_plunge"),Step("high_plunge")),ct,0);
    HitSequence(d,1,23,96);
    Proof.Slot="high_plunge";
    Proof.Near(Uncrit(d,Hits(d)[1]),Uncrit(d,Hits(d)[0])*160/120,"高空倍率 160% 与低空倍率 120%",96,.05);
    Proof.Message="重开草稿后找到了八个动作槽和八个天赋、命座槽。高低空的发射时间与倍率比都正确。";
  }
  void ZoneLifetime(J d,int start=1,int who=0){
    Proof.Equal(Count(d,"展开领域",start,who),1,"结界登记次数",start);
    Proof.Equal(Count(d,"自然到期",start+300,who),1,"结界存续 300 帧",start+300);
    Proof.Equal(Count(d,"失去依附对象",start+300,who),1,"周期随结界一起停止",start+300);
  }
  async Task CheckCost(J package,J member,CancellationToken ct){
    J Start(double energy){
      var plan=TestPlan(member,Step("burst"));
      plan["team"][0]["energy"]=energy;return plan;
    }
    var empty=await Measure("59 点能量 · 不忽略消耗",Start(59),ct,0,1,60,301);
    Proof.Equal(Hits(empty).Count,0,"能量不足时出伤次数");
    Proof.Equal(Events(empty,"召唤物与领域").Length,0,"能量不足时创建对象数",1);
    Proof.Near(Unit(empty,301)[2].D(),59,"未扣费",301);
    Proof.Equal(Unit(empty,301)[5].I(),0,"未进入冷却",301);
    var d=await Measure("60 点重试 · 成功登记",Start(60),ct,0,1,300,301);
    Primary=LastPlan.Copy();
    Proof.Near(Unit(d,0)[2].D(),60,"初值",0);
    Proof.Near(Unit(d,1)[2].D(),0,"爆发消耗",1);
    Proof.Equal(Events(d,"元素能量","消耗元素能量").Length,1,"只扣费一次",1);
    Proof.Equal(Unit(d,1)[5].I(),720,"进入冷却",1);
    Proof.Equal(Unit(d,301)[5].I(),420,"冷却继续计时",301);
    ZoneLifetime(d);
    var canceled=package.Copy();
    var q=FrostGraphs.Read(canceled,"burst");
    var motion=q.Nodes.FirstOrDefault(n=>n.Type=="skillMotion")??throw new InvalidDataException("爆发需要衔接设置。");
    motion.Timing.Queue=29;motion.Timing.Cancel["dash"]=30;
    ActorLibrary.Bind(canceled,"burst",q);
    var retry=await Measure("测试副本 · 30 帧取消 → 再请求 Q",TestPlan(await ActorLibrary.Compile(canceled),Step("burst"),Step("dash"),Step("burst")),ct,31,52,301);
    Proof.Equal(retry["bars"][1][0].I(),31,"取消窗口内成功衔接",31);
    Proof.Equal(Events(retry,"召唤物与领域","展开领域").Length,1,"冷却中重试不重复登记",82);
    Proof.Equal(Events(retry,"元素能量","消耗元素能量").Length,1,"冷却中重试不重复扣费",82);
    ZoneLifetime(retry);
    var switchPlan=Pair(TestPlan(member,Step("burst"),Step("attack",1,1)));
    var swapped=await Measure("Q 后切换到乙 · 原结界保留",switchPlan,ct,73,301);
    ZoneLifetime(swapped);
    Proof.Equal(Count(swapped,"成员进入",73),1,"切人后新成员进入",73);
    var walk=await Measure("前台移至 12 米 · 结界留在原位",await Moved(package,false),ct,120,121);
    Proof.Equal(Count(walk,"成员离开",121),1,"离开固定锚点",121);
    foreach(var (distance,leave) in new[]{(5.9,0),(6.8,1)}){
      var probe=package.Copy();FrostGraphs.Relocate(probe,120,false,0,distance);
      var edge=await Measure("前台移至 "+distance+" 米",TestPlan(await ActorLibrary.Compile(probe),Step("burst")),ct,121);
      Proof.Equal(Count(edge,"成员离开",121),leave,"结界半径 · "+distance+" 米",121);
    }
    Proof.Message="59 点没有扣费、冷却和任务。60 点成功扣费一次，F301 结界和周期一起结束。";
  }

  internal async Task<J> Moved(J package,bool enemy,params J[] actions){
    var probe=package.Copy();
    FrostGraphs.Relocate(probe,120,enemy,0,enemy?3:12);
    var p=TestPlan(await ActorLibrary.Compile(probe),actions.Length>0?actions:[Step("burst")]);
    p["distance"]=enemy?12:3;
    return p;
  }
  async Task CheckZone(J package,J member,CancellationToken ct){
    var p=TestPlan(member,Step("burst"));
    var single=await Measure("单桩 · 静止",p,ct,0,1,30,300,301,331);
    HitSequence(single,1,Pulses);ZoneLifetime(single);
    Proof.Near(HitNumber(Hits(single)[0],"技能倍率"),100,"1 级脉冲倍率",31);
    foreach(var h in Hits(single))Proof.Equal(h[3].Str(),"冰元素","脉冲伤害元素",h[0].I());
    var duo=await Measure("双桩 · 一轮两击",Change(p,"targets",2),ct,1,301);
    HitSequence(duo,2,Pulses);
    var enter=await Measure("F121 从 12 米移至 3 米",await Moved(package,true),ct,31,91,120,121,301);
    HitSequence(enter,1,151,211,271);
    foreach(var edge in new[]{(6d,1),(6.2,0)}){
      var d=await Measure("小木桩 · "+edge.Item1+" 米",Change(Change(p,"radius",.1),"distance",edge.Item1),ct,31);
      HitSequence(d,edge.Item2,Pulses);
    }
    var away=await Measure("前台 F121 出圈 · 锚点不动",await Moved(package,false),ct,120,121,301);
    HitSequence(away,1,Pulses);
    Proof.Message="五轮脉冲都重新选取目标。F121 入圈只受到后三轮伤害，前台移动不会拖走结界。";
  }
  async Task CheckMembers(J package,J member,CancellationToken ct){
    var duo=Pair(TestPlan(member,Step("burst"),Step("attack",1,1)));
    var swap=await Measure("甲 Q → 乙普攻 · 转移受益人",duo,ct,0,1,60,73,74,300,301);
    var a=Unit(swap,0)[10].D();var b=Unit(swap,0,1)[10].D();
    Em(swap,0,(1,a+80),(60,a+80),(73,a),(301,a));
    Em(swap,1,(1,b),(73,b+80),(300,b+80),(301,b));
    var overlap=Pair(TestPlan(member,Step("burst"),Step("burst",1,1)));
    var both=await Measure("甲 Q → 乙 Q · 两个来源重叠",overlap,ct,0,1,73,300,301,372,373);
    Em(both,0,(1,a+80),(73,a),(301,a));
    Em(both,1,(1,b),(73,b+160),(300,b+160),(301,b+80),(372,b+80),(373,b));
    ZoneLifetime(both);ZoneLifetime(both,73,1);
    var away=await Measure("F121 前台出圈 · 撤回当前实例",await Moved(package,false),ct,1,120,121,301);
    Em(away,0,(120,a+80),(121,a),(301,a));
    Proof.Equal(Count(away,"撤销领域效果",121),1,"按来源撤销",121);
    Proof.Message="甲乙各自创建的结界可同时生效。F301 只失去甲的 80 点，F373 乙的贡献才结束。";
  }

  async Task CheckForms(J package,J member,CancellationToken ct){
    Proof.Slot="attack1";
    var ordinary=await Measure("普通连段 · A1 至 A3",TestPlan(member,Step("attack",3)),ct,0);
    Proof.Equal(Hits(ordinary).Count,3,"普通连段命中数");
    var values=Hits(ordinary).Select(h=>Uncrit(ordinary,h)).ToArray();
    int first=Hits(ordinary).First()[0].I()-1;
    var enhanced=await Measure("Q → 三段普攻",TestPlan(member,Step("burst"),Step("attack",3)),ct,1,61);
    Primary=LastPlan.Copy();
    var normalHits=Hits(enhanced).Where(h=>!Pulses.Contains(h[0].I())).ToArray();
    Proof.Equal(normalHits.Length,3,"强化连段命中数");
    for(int i=0;i<3;i++){
      Proof.Slot="attack"+(i+1);
      Proof.Near(Uncrit(enhanced,normalHits[i]),values[i]*1.5,"强化连段第 "+(i+1)+" 段",normalHits[i][0].I(),.05);
    }
    Proof.Slot="attack1";
    foreach(int f in new[]{300,301}){
      var start=await Measure("F"+f+" 起手 → 再普攻",TestPlan(member,Step("burst"),Step("wait",f-60),Step("attack",2)),ct,299,300,301);
      var last=Hits(start).Where(h=>h[0].I()>271).ToArray();
      Proof.Equal(last.Length,2,"只发射两次普攻",f);
      Proof.Equal(last[0][0].I(),f+first,"第一段发射时间",f+first);
      Proof.Near(Uncrit(start,last[0]),values[0]*(f==300?1.5:1),"起手锁定本段倍率",f+first,.05);
      Proof.Near(Uncrit(start,last[1]),values[f==300?0:1],"换式后段数",last[1][0].I(),.05);
    }
    var canceled=await Measure("Q → A1 → 冲刺取消",TestPlan(member,Step("burst"),Step("attack"),Step("dash")),ct,61,81);
    Proof.Equal(canceled["bars"][2][0].I(),81,"普攻后第 20 帧衔接冲刺",81);
    var outside=package.Copy();FrostGraphs.Relocate(outside,120,false,0,7.5);
    var exitPlan=TestPlan(await ActorLibrary.Compile(outside),Step("burst"),Step("wait",90),Step("attack"));
    foreach(bool movement in new[]{false,true}){
      exitPlan["simulateDisplacement"]=movement;
      var away=await Measure("出圈后普攻 · 强制位移"+(movement?"开启":"关闭"),exitPlan,ct,120,121,150);
      var after=Hits(away).Where(h=>!Pulses.Contains(h[0].I())).ToArray();
      Proof.Equal(after.Length,1,"出圈后普攻命中数",150+first);
      Proof.Equal(Count(away,"成员离开",121),movement?1:0,"强制位移开关决定前台是否实际出圈",121);
      Proof.Near(Uncrit(away,after[0]),values[0]*(movement?1:1.5),movement?"出圈后使用普通倍率":"不移动时保留强化",after[0][0].I(),.05);
      Proof.Equal(Hits(away).Count,6,"固定锚点保留五次脉冲");
    }
    Proof.Message="F300 起手的普攻在 F301 后仍按强化结算。F301 起手、出圈或结束后的下一段都回到普通形态。";
  }

  static double HitNumber(J hit,string label){
    var line=hit[8].Str().Split('\n').FirstOrDefault(x=>x.StartsWith(label+"  "))??"";
    if(line.Length<label.Length)return 0;
    return double.TryParse(line[label.Length..].Trim().TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out double n)?n:0;
  }
  async Task CheckTraits(J package,J member,CancellationToken ct){
    foreach(string slot in new[]{"a1","a4","c1","c2","c3","c4","c5","c6"}){
      Proof.Slot=slot;
      Proof.Equal(package["sources"]?[slot]==null?"未挂载":"源图已挂载","源图已挂载",slot+" · 独立挂载");
    }
    var a=0d;
    for(int c=0;c<=6;c++){
      var p=Grade(TestPlan(member,Step("burst"),Step("skill",2),Step("charge",2)),c);
      p["targets"]=2;
      var d=await Measure("双桩 "+c+" 命 · Q → E → E → Z → Z",p,ct,0,1,30,31,80,140,200,212,214,300,301);
      Proof.Slot=c==0?"a1":"c"+c;
      if(c==0)a=Unit(d,0)[10].D();
      Em(d,0,(0,a+(c>0?60:0)));
      var cap=c>=2?4:3;
      Stacks(d,0,(0,0),(30,0),(31,1),(80,1),(81,3),(141,cap),(200,cap),(201,cap-1),(213,cap-1),(261,cap-2),(271,cap-2));
      Proof.Near(Unit(d,31)[2].D(),c>=4?8:0,"首次有效脉冲回复能量",31);
      Proof.Near(Unit(d,200)[2].D(),c>=4?8:0,"后续脉冲不再回能",200);
      HitSequence(d,2,c==6?[31,81,91,141,151,201,211,213,261,271]:[31,81,91,141,151,201,211,261,271]);
      foreach(var h in Hits(d)){
        int f=h[0].I();
        if(f==31)Proof.Near(HitNumber(h,"技能倍率"),c>=5?130:100,"爆发倍率",f);
        if(f==81)Proof.Near(HitNumber(h,"技能倍率"),c>=3?210:180,"战技倍率",f);
        if(f is 201 or 261)Proof.Near(HitNumber(h,"附加伤害"),f==201?100:0,"满层强化重击附加值",f);
        if(f==213)Proof.Near(HitNumber(h,"技能倍率"),80,"六命追击倍率",f);
      }
    }
    Proof.Slot="a1";
    var p2=Grade(await Moved(package,true),4);
    var late=await Measure("四命 · 迟到的首个有效目标",p2,ct,30,31,91,120,121,150,151,271);
    HitSequence(late,1,151,211,271);
    Stacks(late,0,(31,0),(91,0),(150,0),(151,1),(271,1));
    Proof.Near(Unit(late,150)[2].D(),0,"落空时不回能",150);
    Proof.Near(Unit(late,151)[2].D(),8,"首次有效目标才回复",151);
    var again=TestPlan(member,Step("burst"),Step("wait",661),Step("burst"));
    again["duration"]=19;again["ignore"]=true;
    var replay=await Measure("仅此项忽略能量 · 同一人重开结界",again,ct,31,301,721,750,751,991,1021);
    Stacks(replay,0,(31,1),(301,1),(750,1),(751,2),(991,2));
    ZoneLifetime(replay,721);
    Proof.Message="七档命座已分别测试。双目标只回复一次能量，满层重击只多发一次，重新登记领域后可再次获取首轮霜印。";
  }

  async Task CheckPublicPulse(J package,J member,CancellationToken ct){
    const string slot="burst",radius=FrostGraphs.ZoneRadius,first=FrostGraphs.Initial,every=FrostGraphs.Every,rate=FrostGraphs.Power;
    Exposed(package,member,slot,radius,"number",6);
    Exposed(package,member,slot,first,"integer",30);
    Exposed(package,member,slot,every,"integer",60);
    Exposed(package,member,slot,rate,"percent",100);
    var groups=FrostGraphs.Read(package,slot).Groups;
    Proof.Require(groups.Count>=4,"拆分职责","至少四组",string.Join("、",groups.Select(g=>g.Name)));
    var d=await Measure("默认 · 核对 F301 后的所有命中",TestPlan(member,Step(slot)),ct,30,31,300,301,331);
    HitSequence(d,1,Pulses);ZoneLifetime(d);
    J Adjust(string name,double v){
      var clone=ReleaseInputs.NewMember(member.Copy());ReleaseInputs.Set(Input(clone,slot,name),v);
      return TestPlan(clone,Step(slot));
    }
    var changed=await Measure("只改首次延迟为 45 帧",Adjust(first,45),ct,30,31,45,46,301,331);
    HitSequence(changed,1,46,106,166,226,286);
    var slower=await Measure("只改间隔为 75 帧",Adjust(every,75),ct,30,31,301);
    HitSequence(slower,1,31,106,181,256);
    var far=await Measure("只缩小半径到 3 米 · 木桩在 5 米",Change(Adjust(radius,3),"distance",5),ct,31,91);
    HitSequence(far,0,Pulses);
    var power=await Measure("只改倍率为 120%",Adjust(rate,120),ct,30,31);
    HitSequence(power,1,Pulses);
    Proof.Near(Uncrit(power,Hits(power)[0]),Uncrit(d,Hits(d)[0])*1.2,"倍率输入独立生效",31,.05);
    Proof.Message="四项公开参数独立生效。仅把首次延迟改为 45 帧，第一处差异在 F31，后续仍每 60 帧一轮。";
  }
}
