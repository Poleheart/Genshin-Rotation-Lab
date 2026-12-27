namespace Rotation;

// Every fault is applied to a disposable copy. The learner's own passing
// source (and its public input IDs) remains the repair target.
sealed partial class FrostDesk {
  static void Mutate(J p,string slot,Action<BlueprintDoc> edit){
    var doc=FrostGraphs.Read(p,slot);edit(doc);
    ActorLibrary.Bind(p,slot,doc);
  }
  static void WrongGroup(J p){
    foreach(var slot in new[]{"skill","charge"}){
      Mutate(p,slot,d=>{
        foreach(var n in FrostGraphs.Nodes(d).Where(x=>x.Type=="skillVar"&&x.Key==FrostGraphs.SealName))n.Shared=false;
      });
    }
  }
  static async Task CompareDelay(FrostTrials tests,J package,CancellationToken ct){
    var plan=tests.TestPlan(await ActorLibrary.Compile(package),FrostTrials.Step("burst"));
    var pulse=await tests.Measure("首轮 45 帧 · 后续仍隔 60 帧",plan,ct,45,46,90,91,105,106,301);
    int[] expected=[46,106,166,226,286];
    var frames=FrostTrials.Hits(pulse).Select(x=>x[0].I()).ToArray();
    foreach(int f in frames.Concat(expected).Distinct().Order())
      tests.Proof.Equal(frames.Count(x=>x==f),expected.Contains(f)?1:0,"首轮延迟 45 帧 · 本帧脉冲",f);
  }
  async Task Spoil(FrostTrials failed,CancellationToken ct){
    var p=Package.Copy();
    State["damaged"]=p;
    failed.Proof.Slot=Card.Slot;
    switch(Id){
      case "S1":p["actor"]["type"]="SWORD";break;
      case "S2":{
        var misplaced=FrostGraphs.Read(p,"skill");
        ActorLibrary.Bind(p,"skill",null);Appoint(p,"charge",misplaced);
        p["actor"]["moves"]["skill"]["name"]="空战技";failed.Proof.Slot="charge";break;
      }
      case "S3":
        Mutate(p,"skill",doc=>{
          foreach(var group in doc.Groups){
            var probes=group.Nodes.Where(n=>n.Type=="skillProbe").Select(n=>n.Id).ToHashSet();
            group.Links.RemoveAll(l=>probes.Contains(l.To.Node)&&l.To.Port=="area");
          }
          doc.Links.RemoveAll(l=>l.To.Port=="area");
        });break;
      case "S4":
        Mutate(p,"skill",d=>{
          foreach(var group in d.Groups)group.Links.RemoveAll(l=>l.To.Port=="aura");
          d.Links.RemoveAll(l=>l.To.Port=="aura");
        });break;
      case "S5":{
        Mutate(p,"skill",d=>{
          foreach(var t in d.Tracks)t.Disabled=true;
          var g=SkillCanvas.LessonPart(d);
          g.Resource("仅作起手记录",1);
          g.Chain(g.Entry("起手保留，未接发射","begin"),g.Set("仅作起手记录",1));
        });
        var abs=await failed.Measure("故障 · 禁用发射轨",failed.TestPlan(await ActorLibrary.Compile(p),FrostTrials.Step("skill")),ct,20,21);
        failed.One(abs,"发射",21);return;
      }
      case "S6":{
        var stale=State["oldMember"];
        FrostGraphs.Shift(p,26);
        var before=await failed.Measure("故障 · 队内仍是 F21 的修订",failed.TestPlan(stale,FrostTrials.Step("skill")),ct,20,21,26,27);
        failed.One(before,"最新偏移",27);return;
      }
      case "M1":{
        var d=FrostGraphs.Read(p,"attack1");
        var other=FrostGraphs.Read(p,"attack2");
        FrostGraphs.Nodes(other).First(x=>x.Type=="input").Value=FrostGraphs.Nodes(d).First(x=>x.Type=="input").Value;
        ActorLibrary.Bind(p,"attack2",other);break;
      }
      case "M2":
        foreach(var slot in new[]{"skill","charge"})Mutate(p,slot,d=>{
          foreach(var n in FrostGraphs.Nodes(d).Where(x=>x.Type=="skillVar"&&x.Key==FrostGraphs.SealName))n.Max=4;
        });break;
      case "M3":FrostGraphs.Charge(p,true,perTarget:true);break;
      case "M4":FrostGraphs.Boost(p,30,60);break;
      case "M5":Mutate(p,"skill",d=>d.Nodes.Single(n=>n.Type=="input"&&n.Name==FrostGraphs.BaseRatio).Unit="number");break;
      case "M6":WrongGroup(p);break;
      case "D1":{
        var high=FrostGraphs.Read(p,"high_plunge");
        var low=FrostGraphs.Read(p,"low_plunge");
        Appoint(p,"high_plunge",low);Appoint(p,"low_plunge",high);break;
      }
      case "D2":p["actor"]["moves"]["burst"]["cd"]=360;break;
      case "D3":FrostGraphs.Pulses(p,45,45);await CompareDelay(failed,p,ct);return;
      case "D4" when Variant:{
        FrostGraphs.DetachedMastery(p);
        var d=await failed.Measure("故障 · F121 提前出圈",await failed.Moved(p,false),ct,0,1,120,121,300,301);
        double normal=FrostTrials.Unit(d,0)[10].D();
        failed.Proof.Near(FrostTrials.Unit(d,120)[10].D(),normal+80,"圈内精通",120);
        failed.Proof.Near(FrostTrials.Unit(d,121)[10].D(),normal,"离开后精通",121);
        return;
      }
      case "D4":FrostGraphs.Share(p,80,"max");break;
      case "D5":
        foreach(var n in new[]{"attack1","attack2","attack3"})Mutate(p,n,d=>{
          foreach(var v in FrostGraphs.Nodes(d).Where(v=>v.Type=="varGet"&&v.Stack==FrostGraphs.Stance))v.Stack=FrostGraphs.Inside;
        });break;
      case "D6":{
        failed.Proof.Slot="burst";FrostGraphs.PerEnemy(p,energy:!Variant);
        var wrong=FrostTrials.Grade(failed.TestPlan(await ActorLibrary.Compile(p),FrostTrials.Step("burst")),4);
        foreach(int targets in new[]{0,1,2}){
          wrong["targets"]=Math.Max(1,targets);wrong["distance"]=targets==0?12:3;
          var d=await failed.Measure("故障 · 圈内 "+targets+" 个目标",wrong,ct,0,1,31,91,121);
          if(Variant)failed.Proof.Equal(FrostTrials.Seal(d,31),Math.Min(targets,1),"首轮霜印",31);
          else failed.Proof.Near(FrostTrials.Unit(d,31)[2].D(),targets==0?0:8,"一轮回能",31);
        }
        return;
      }
      case "D7":FrostGraphs.Ghost(p,true);break;
      case "D8":{
        if(delivery==null){
          var valid=new FrostTrials(lab);await Assess(valid,p,ct);delivery=valid.Delivery;
        }
        var mixed=delivery.Release.Copy();mixed["example"]["plan"]["distance"]=12;
        await ReleaseCodec.Open(FrostDelivery.Temporary(),mixed,lab.Catalog);return;
      }
    }
    await Assess(failed,p,ct);
  }
  async Task Reproduce(CancellationToken ct,bool variant=false){
    if(State["proof"]?["Passed"].Yes()!=true)throw new InvalidDataException("先通过本节实测，再用完成的草稿复现故障。");
    if(Id=="S6"&&!State["restored"].Yes())throw new InvalidDataException("请先还原初版并复放。");
    var test=new FrostTrials(lab);
    Message("正在独立副本中复现故障…",Blue);
    State["variant"]=variant;
    State.Remove("fault");State.Remove("faultFixed");State.Remove("found");State.Remove("chart");
    bool different=false;
    try{await Spoil(test,ct);}
    catch(Exception e)when(e is not OperationCanceledException){
      test.Proof.Message=e.Message;
      if(test.Proof.Failure==null)
        test.Proof.Criteria.Add(new("编译、挂载与来源检查",-1,"对象有效",e.Message,false));
      different=true;
    }
    ct.ThrowIfCancellationRequested();
    if(!different)throw new InvalidDataException("当前实现没有复现这个故障。可继续检查自己的源图。");
    State["fault"]=JsonSerializer.SerializeToNode(test.Proof);
    State["page"]="fault";State.Remove("correctPreview");State.Remove("wrong");
    Message("仅练习副本发生变化。请检查第一处差异。",Gold);
  }
  void JumpFailure(){
    if(State["fault"]==null){Message("先复现故障，再定位。",Gold);return;}
    var fault=State["fault"].Deserialize<FrostProof>();
    State["found"]=true;State["page"]="fault";
    if(fault.Slot!="")State["slot"]=fault.Slot;
    Message(fault.Message,Gold);
    Render();lab.Changed();
  }
  async Task ResolveFault(bool correct,CancellationToken ct){
    if(State["fault"]==null)throw new InvalidDataException("请先复现故障。");
    if(!State["found"].Yes())throw new InvalidDataException("请先按 Shift + J 或选择「定位首差」。");
    if(!correct){
      State["wrong"]=true;State.Remove("faultFixed");
      Message("这项改动没有修复原因。请检查首差和课程提示。",Gold);return;
    }
    var test=new FrostTrials(lab);
    if(Id=="S6"){
      var shifted=Package.Copy();FrostGraphs.Shift(shifted,26);
      await Assess(test,shifted,ct,await ActorLibrary.Compile(shifted));
    }else{
      var repaired=State["damaged"].Copy();
      // Restore only the affected branch on the failing copy. For the two
      // graduation exercises repair the wiring itself, keeping other edits.
      switch(Id){
        case "S1":repaired["actor"]["type"]="CATALYST";break;
        case "S2":
          ActorLibrary.Bind(repaired,"charge",null);
          repaired["actor"]["moves"]["skill"]=Package["actor"]["moves"]["skill"].Copy();
          Appoint(repaired,"skill",FrostGraphs.Read(Package,"skill"));break;
        case "M6":
          foreach(var slot in new[]{"skill","charge"})Mutate(repaired,slot,d=>{
            foreach(var n in FrostGraphs.Nodes(d).Where(x=>x.Type=="skillVar"&&x.Key==FrostGraphs.SealName))n.Shared=true;
          });break;
        case "D1":
          foreach(var name in new[]{"low_plunge","high_plunge"})Appoint(repaired,name,FrostGraphs.Read(Package,name));
          break;
        case "D2":repaired["actor"]["moves"]["burst"]["cd"]=720;break;
        case "D3":
          FrostGraphs.Pulses(repaired,45,60);
          await CompareDelay(test,repaired,ct);
          repaired["sources"]["burst"]=Package["sources"]["burst"].Copy();break;
        case "D7":FrostGraphs.Ghost(repaired,false);break;
        default:
          foreach(var (slot,source) in Package["sources"].Pairs())
            if(!J.DeepEquals(source,repaired["sources"][slot]))repaired["sources"][slot]=source.Copy();
          break;
      }
      await Assess(test,repaired,ct,Id=="S5"?await ActorLibrary.Compile(repaired):null);
    }
    ct.ThrowIfCancellationRequested();
    State["faultFixed"]=true;State.Remove("wrong");
    State["fixedNote"]=test.Proof.Message;
    if(Id=="D7"){
      var fault=State["fault"].Deserialize<FrostProof>();
      var issue=fault.Failure;
      if(issue is not {Frame:331}||fault.Samples.Count==0){
        State.Remove("faultFixed");
        throw new InvalidDataException("需复现 F331 额外命中。请检查结界脉冲是否可编译后再复现。");
      }
      static string Frames(FrostSample sample)=>string.Join("、",sample.Rows.Where(hit=>hit.Damage>0).Select(hit=>"F"+hit.Frame));
      string old=Frames(fault.Samples.First()),current=Frames(test.Proof.Samples.First());
      Data["fixNote"]=$"F{issue.Frame} 在结界结束后多出一击。已移除独立计时器，改为随结界清理。回归时检查 F301 后无命中。";
      Data["fixEvidence"]=$"单桩 Q，结界在 F301 结束。首差 F{issue.Frame}，{issue.Name}预期 {issue.Expected}，实际 {issue.Actual}。"+
        $"\n\n- 修复前　{old}\n- 修复后　{current}\n\n{Data["fixNote"].Str()}";
    }
    Message("已按选择恢复正确设置，并用原轴复验。"+test.Proof.Message,Green);
  }
}
