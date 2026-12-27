namespace Rotation;

sealed record FrostMoment(int Frame,int Actor,string Source,string Element,int Target,double Damage,
    string Aura,double Energy,double Em,int Seals,int Active,int Qcd,bool Critical);
sealed record FrostPoint(int Frame,int Units);
sealed record FrostSample(string Name,string Slot,List<FrostMoment> Rows);
sealed record FrostFinding(string Name,int Frame,string Expected,string Actual,bool Ok);
sealed class FrostProof {
  public List<FrostFinding> Criteria {get;set;}=[];
  public List<FrostSample> Samples {get;set;}=[];
  public List<FrostPoint> Curve {get;set;}=[];
  public string Message {get;set;}="";
  public string Slot {get;set;}="";
  public bool Passed {get;set;}
  public string Basis {get;set;}="";
  internal FrostFinding Failure=>Criteria.FirstOrDefault(c=>!c.Ok);

  internal void Require(bool ok,string title,string expected,string actual,int frame=-1){
    Criteria.Add(new(title,frame,expected,actual,ok));
    if(!ok)throw new InvalidDataException((frame>=0?"F"+frame+"  ":"")+title+"　预期 "+expected+"，实际 "+actual+"。");
  }
  internal void Equal<T>(T actual,T expected,string title,int frame=-1)=>
      Require(EqualityComparer<T>.Default.Equals(actual,expected),title,expected?.ToString()??"无",actual?.ToString()??"无",frame);
  internal void Near(double actual,double expected,string title,int frame=-1,double tolerance=.001)=>
      Require(Math.Abs(actual-expected)<tolerance,title,expected.ToString("0.###"),actual.ToString("0.###"),frame);
}

sealed partial class FrostTrials {
  internal readonly FrostProof Proof=new();
  internal J Primary {get;private set;}
  internal J LastPlan {get;private set;}
  internal J LastRun {get;private set;}
  internal void Record(string caption,J report,params int[] frames){
    var rows=new List<FrostMoment>();
    var hits=Hits(report);
    void Add(int frame,int index,J h=null){
      var u=Unit(report,frame,index);int target=h?[6].I()??0;
      var scene=report["frames"][frame];
      var enemy=scene[8].AsArray().FirstOrDefault(x=>x[0].I()==Math.Max(1,target));
      rows.Add(new(frame,index,h?[2].Str()??"帧末",h?[3].Str()??"",target,h?[7].D()??0,
        enemy?[1].Str()??"",u[2].D(),u[10].D(),Seal(report,frame,index),scene[0].I(),u[5].I(),h?[5].Yes()??false));
    }
    var count=report["frames"].AsArray().Count;
    foreach(var h in hits.Take(32))if(h[0].I()>=0&&h[0].I()<count)Add(h[0].I(),h[1].I(),h);
    foreach(int f in frames.Distinct().Where(i=>i>=0&&i<count)){
      for(int j=0;j<report["frames"][f][7].AsArray().Count;j++){
        if(!rows.Any(x=>x.Frame==f&&x.Actor==j))Add(f,j);
      }
    }
    if(rows.Count==0)Add(0,0);
    Proof.Samples.Add(new(caption,Proof.Slot,rows.OrderBy(x=>x.Frame).ToList()));
  }
  internal async Task<J> Measure(string name,J plan,CancellationToken ct,params int[] frames){
    ct.ThrowIfCancellationRequested();
    lab.Tell("正在试排 · "+name);
    J report=await Run(plan,ct);
    Primary??=plan.Copy();
    LastPlan=plan;LastRun=report;Record(name,report,frames);
    return report;
  }
  internal static J Change(J p,string field,double value){
    var next=p.Copy();next[field]=value;return next;
  }
  internal static double Uncrit(J result,J hit){
    double bonus=Unit(result,hit[0].I(),hit[1].I())[13].D();
    return hit[7].D()/(hit[5].Yes()?1+bonus/100:1);
  }
  internal void One(J report,string title,int frame,string element="冰"){
    var hits=Hits(report);
    Proof.Equal(hits.Count,1,title+" · 命中数",frame);
    var hit=hits[0];
    Proof.Equal(hit[0].I(),frame,title+" · 命中帧",Math.Min(frame,hit[0].I()));
    Proof.Equal(hit[1].I(),0,title+" · 伤害来源",frame);
    if(element!=""){
      Proof.Require(hit[3].Str().StartsWith(element),title+" · 伤害元素",element,hit[3].Str(),frame);
      Proof.Require(hit[7].D()>0,title+" · 伤害","正数",hit[7].Str(),frame);
    }
  }
  static IEnumerable<J> DamageRequests(J node){
    if(node is Obj obj){
      if(obj.ContainsKey("tag")&&obj.ContainsKey("mult")&&obj.ContainsKey("label"))yield return obj;
      foreach(var child in obj)foreach(var request in DamageRequests(child.Value))yield return request;
    }else if(node is Arr list){
      foreach(var child in list)foreach(var request in DamageRequests(child))yield return request;
    }
  }
  internal async Task VerifyS(string id,J package,CancellationToken ct,J queued=null,J[] actions=null){
    var a=package["actor"];
    Proof.Slot="skill";
    Proof.Require(a["id"].Str().StartsWith("labactor")&&a["base"].Str()=="","独立角色","自建编号",a["base"].Str()==""?a["id"].Str():"继承 "+a["base"].Str());
    Proof.Equal(a["el"].Str() switch{"cryo"=>"冰元素","hydro"=>"水元素","geo"=>"岩元素","pyro"=>"火元素","dendro"=>"草元素","electro"=>"雷元素","anemo"=>"风元素",_=>"未选择"},"冰元素","角色元素");
    Proof.Equal(a["type"].Str() switch{"SWORD"=>"单手剑","BOW"=>"弓","CATALYST"=>"法器","CLAYMORE"=>"双手剑","POLEARM"=>"长柄武器",_=>"未选择"},"法器","武器类型");
    Proof.Equal(a["charges"].I(),2,"战技初始次数");
    Proof.Equal(a["asc"].Str() switch{"cr"=>"暴击率","em"=>"元素精通","cd"=>"暴击伤害",_=>a["asc"].Str()},"暴击率","突破属性");
    Proof.Equal(a["energy"].I(),60,"元素能量上限");
    Proof.Require(a["name"].Str().Contains("霜印"),"角色名称","含「霜印」",a["name"].Str());
    var validStats=a["curve"].AsArray().All(row=>row.AsArray().Take(3).All(v=>double.IsFinite(v.D())&&v.D()>0));
    Proof.Require(validStats,"等级基础属性","各等级均为有限正数",validStats?"合法":"出现非正数或异常值");
    var member=await ActorLibrary.Compile(package);
    ct.ThrowIfCancellationRequested();
    if(id=="S1"){
      double atk=a["curve"][7][1].D();
      Proof.Require(atk is >=280 and <=310,"90 级基础攻击力","280 至 310",atk.ToString("0.##"));
      Proof.Message="角色已通过工坊编译。可在新建的战技槽上继续。";return;
    }
    var move=a["moves"]["skill"];
    Proof.Equal(package["sources"]?["skill"]==null?"空槽":"已挂载","已挂载","元素战技槽");
    Proof.Equal(move["frames"].I(),60,"凝霜动作总帧");
    Proof.Equal(move["name"].Str(),"凝霜","战技名称");
    var graph=FrostGraphs.Read(package,"skill");
    var nodes=FrostGraphs.Nodes(graph).ToArray();
    var current=nodes.Any(n=>n.Type=="skillLaunch"&&StrikeNodes.Current(n));
    Proof.Require(current,"统一攻击入口","发射攻击",current?"发射攻击":"缺少当前版本攻击节点");
    int offset=id=="S6"?26:20;
    Proof.Require(graph.Tracks.Where(t=>!t.Disabled).SelectMany(t=>t.Events).Any(e=>e.Frame==offset),"时间轴时点","偏移 "+offset+" 帧",
       string.Join(" / ",graph.Tracks.SelectMany(t=>t.Events).Select(x=>x.Frame)),offset+1);
    if(queued!=null){
      Proof.Equal(queued["id"].Str(),member["id"].Str(),"队员编号");
      Proof.Equal(queued["avatar"]["revision"].I(),member["avatar"]["revision"].I(),"队内角色修订");
      var synced=J.DeepEquals(queued["avatar"]["moves"]["skill"]["graph"],member["avatar"]["moves"]["skill"]["graph"]);
      Proof.Require(synced,"队内战技快照","与当前编译结果一致",synced?"已同步":"请先注册最新草稿，再更新队内版本");
      member=queued;
    }
    var p=TestPlan(member,actions??[Step("skill")]);
    var primary=await Measure("单桩 · 3 米",p,ct,0,1,offset,offset+1);
    One(primary,"凝霜",offset+1,id is "S2" or "S3"?"":"冰");
    Proof.Near(primary["frames"][offset][6].D(),0,"发射前累计伤害",offset);
    if(id=="S2"){Proof.Message="F1 起手，F21 只触发一次。时间轴与动作槽位一致。";return;}
    Proof.Equal(nodes.Any(n=>n.Type=="skillProbe")?"存在":"缺失","存在","判定命中节点");
    var far=await Measure("远桩 · 12 米",Change(p,"distance",12),ct,offset+1);
    Proof.Equal(Hits(far).Count,0,"远桩应落空",offset+1);
    // Probe just inside and outside the edge. The engine includes the radius
    // of the target in its circle test, kept at 0.1 m here.
    var edge=Change(p,"radius",.1);
    foreach(var pair in new[]{(8d,1),(8.2d,0)}){
      var result=await Measure("半径边界 · "+pair.Item1+" 米",Change(edge,"distance",pair.Item1),ct,offset+1);
      Proof.Equal(Hits(result).Count,pair.Item2,pair.Item1+" 米处判定",offset+1);
    }
    if(id=="S3"){Proof.Message="3 米处命中，12 米处落空。半径边界也与 8 米相符。";return;}
    var h=Hits(primary)[0];
    Proof.Require(nodes.Any(n=>n.Type=="skillAura")&&primary["frames"][offset+1][8][0][1].Str().Contains("冰"),
      "命中后附着","冰附着",primary["frames"][offset+1][8][0][1].Str() is {Length:>0} shown?shown:"无附着",offset+1);
    Proof.Equal(nodes.Any(n=>n.Type=="talent"&&n.Table.Count>0)?"存在":"缺失","存在","天赋倍率表");
    var hero=p["team"][0];
    var requests=DamageRequests(hero["avatar"]["moves"]["skill"]["graph"]).Where(x=>x["label"].Str()==h[2].Str()).ToArray();
    bool tag=requests.Any(x=>x["tag"].Str()=="skill");
    Proof.Require(tag,"伤害请求类型","元素战技",tag?"元素战技":string.Join("、",requests.Select(x=>x["tag"].Str() switch{
      "normal"=>"普通攻击","charge"=>"重击","burst"=>"元素爆发",_=>"其他"})),offset+1);
    var aura=Events(primary,"元素附着").FirstOrDefault(x=>x[0].I()==offset+1)?[3].Str()??"未找到附着记录";
    Proof.Require(aura.Contains("施加冰元素 1 U"),"冰元素附着量","1 U",aura,offset+1);
    Proof.Near(HitNumber(h,"技能倍率"),180,"一级战技倍率 · %",offset+1);
    double attack=Unit(primary,offset+1)[8].D();
    // Calibrate using the same equipment, environment and seed. This also
    // checks that an alternate arrangement does not bypass ATK scaling.
    var comparison=package.Copy();FrostGraphs.ActionStem(comparison);
    FrostGraphs.Radius(comparison,8);FrostGraphs.Request(comparison);
    var model=TestPlan(await ActorLibrary.Compile(comparison),Step("skill"));
    var baseline=await Run(model,ct);
    Proof.Near(Uncrit(primary,h),Uncrit(baseline,Hits(baseline).Single()),"1 级战技 · 180% 攻击力",offset+1,.05);
    if(id=="S4"){
      hero["talents"][1]=2;
      var level=await Measure("仅改变战技天赋 · 2 级",p,ct,offset+1);
      One(level,"升级对照",offset+1);
      Proof.Near(HitNumber(Hits(level)[0],"技能倍率"),190,"二级战技倍率 · %",offset+1);
      Proof.Require(Uncrit(level,Hits(level)[0])>Uncrit(primary,h),"战技天赋变化","2 级伤害提高",$"{Uncrit(primary,h):0.##} → {Uncrit(level,Hits(level)[0]):0.##}",offset+1);
      Proof.Message=$"F21 冰伤与附着都已记录。攻击力 {attack:0.##}，升级战技后伤害提高。";
    }else if(id=="S5")Proof.Message="命中已记录。在下方逐击表选择这次命中，核对 F21。";
    else Proof.Message="同一动作起手，命中推迟 6 帧。恢复初版后再复放确认。";
  }
}
