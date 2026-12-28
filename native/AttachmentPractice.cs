namespace Rotation;

static class AttachmentGuide {
 internal const string Rule="命中造成伤害和施加元素分别判定。自定义冷却组按施加者、目标与组名计时，同一个敌人身上的同组攻击共用冷却。";
 internal const string Example="在「有伤害，为什么没附着？」练习中，池中荷先给目标附着水元素。树下琴随后命中，仍在同组 90 帧内。分组仅用于验证假设。";
 internal static string Help(string id)=>(id.StartsWith("cfg.",StringComparison.Ordinal)?id[4..]:id) switch{
  "key"=>"冷却组名相同的攻击可以共用附着冷却。只改名称会改变分组，不改变伤害倍率。",
  "frames"=>"从起算帧开始计时。起算 F751、冷却 90 帧时，F841 可再次按时间附着。",
  "timerOnly"=>"开启后只看经过的帧数，增加命中次数不会提前触发附着。",
  "every"=>"启用仅按时间冷却后，此项不参与判定。",
  "mode"=>Rule,_=>null
 };
}

partial class MainWin {
 // This is the same immutable two-sided experiment in lessons and in MCP.
 // Source identifiers are pinned to the bundled sample. A replaced file must
 // pass the structural checks before an edit can be tried.
 const int PracticeSeed=7741;
 const string PracticeNode="n_9df135a77ce38e8a",PracticeKey="练习 · 树下琴",PracticeGroup="外景 · 显化";
 RevisionStudy EditedAttachment(string nodeId){
  var study=RevisionStudy.Practice(false);
  var data=study.Next.Data.Copy();
  var graph=Blueprint.Parse(data["sources"]["innate"].ToJsonString());
  var original=graph.Nodes.SingleOrDefault(n=>n.Id==nodeId);
  if(nodeId!=PracticeNode||original is not {Type:"skillICD",Text:"custom",Key:PracticeGroup,TimerOnly:true,ICD:90}||
    graph.Nodes.Any(n=>n.Type=="skillICD"&&n.Key==PracticeKey))
    throw new InvalidDataException("样例的树下琴附着节点已变化。请检查随包的 7.4 V2 样例。");
  var draft=EditMcpGraph(graph,[new Obj{["op"]="set_port",["nodeId"]=nodeId,["portId"]="cfg.key",["text"]=PracticeKey}],out _);
  if(original.Key!=PracticeGroup||draft.Doc.Nodes.Single(n=>n.Id==nodeId).Key!=PracticeKey)
   throw new InvalidDataException("未能独立修改练习副本的冷却组。");
  ActorLibrary.Attach(data,"innate",draft.Doc);
  return study with {Title="萍末  ·  仅树下琴单独计时（练习假设）",Prior=study.Next,Next=ReleaseCodec.Describe(Home,data)};
 }
 static Obj AttachmentRows(J baseline,J test,long seed){
  static J[] Rows(J r)=>(r["why"]?["contacts"] as Arr??[]).Where(c=>c["actor"].I(-1)==1&&
    c["target"].I()==1&&c["kind"].Str()=="damage"&&c["frame"].I() is >=728 and <841&&
    c["label"].Str() is "池中荷" or "树下琴").ToArray();
  var one=Rows(baseline);var two=Rows(test);
  var blocked=one.SingleOrDefault(c=>c["frame"].I()==784&&c["cooldownNode"].Str()==PracticeNode);
  if(blocked==null||blocked["suppressed"].Str()!="custom"||blocked["applied"].D()!=0||blocked["damage"].D()<=0||
    !one.Any(c=>c["frame"].I()==blocked["opened"].I()&&c["group"].Str()==blocked["group"].Str()&&c["applied"].D()>0))
    throw new InvalidDataException("样例未能复现同组附着冷却，请检查随包引擎及练习素材。");
  var rows=new Arr();
  foreach(var c in one){
   var other=two.SingleOrDefault(d=>d["frame"].I()==c["frame"].I()&&d["cooldownNode"].Str()==c["cooldownNode"].Str());
   if(other==null)throw new InvalidDataException("两侧样例的命中无法按来源配对。");
   rows.Add(new Obj{["original"]=c.Copy(),["trial"]=other.Copy(),["detail"]=DecisionIndex.AuraText(c)});
  }
  return new Obj{["seed"]=seed,["rows"]=rows,["explanation"]=AttachmentGuide.Rule,["hypothesis"]=true};
 }
 async Task<Obj> RunAttachment(RevisionStudy study,long seed,int count,CancellationToken token,Action<int> progress=null,string temp=null){
  var empty=new ModCatalog(Home,Array.Empty<ModEntry>());
  var (a,b)=await study.Plans(empty,db,token);
  Obj inspect=null;
  var summary=await PairedTrials.Run(study.Title,a,b,count,seed,token,progress,temp,
    (left,right)=>inspect=AttachmentRows(left,right,seed));
  token.ThrowIfCancellationRequested();
  var result=JsonSerializer.SerializeToNode(summary,EvidenceBook.Options).AsObject();
  result["attachment"]=inspect;
  return result;
 }
}
