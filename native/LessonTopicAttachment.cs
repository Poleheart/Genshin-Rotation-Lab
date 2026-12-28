namespace Rotation;

partial class MainWin {
 sealed class TopicAttachment(LessonLab lab):TopicDesk(lab){
  const string Ref="doc/专题交互练习/12";
  const string Prompt="请用 run_workbench 的 comparison 复测样例 icd，seed 7741，samples 1。核对 attachment.rows 中 F751 与 F784 对同一目标的伤害、实际附着量和重置帧。解释只改树下琴的冷却组会影响哪一击。仅试算，保留正式模组。";
  internal static LessonCourse Course()=>Topic("icd","有伤害，为什么没附着？","跟着萍末的一记「树下琴」追到附着冷却节点，修改练习副本，用同一组输入复测。",6,l=>new TopicAttachment(l),[
   new("pair","对照两种附着规则","运行两份 02 排轴，观察首次变化和逐击伤害首次变化是否在同一帧。","固定种子 7741。左侧共用冷却，右侧先试试七种显化各自计时。两侧使用同一队伍与木桩。",Ref),
   new("hit","找出未附着的一击","在下方选择有伤害、原计划附着却未成功的那一击。","先看实测附着量，再看伤害。注意两个技能命中的是同一个目标。",Ref),
   new("trace","定位附着冷却节点","点「定位判定节点」，核对起算帧和重置帧。","这次要找的是附着冷却设置，别把它和发射攻击、元素附着两个节点混淆。","node/skillICD"),
   new("edit","只让树下琴单独计时","在练习节点里将冷却组改成「练习 · 树下琴」，保留原有 90 帧。","只改一处。使用「应用到副本」检查分组，正式库不变。","node/skillICD"),
   new("retest","复测并准备给助手的问题","对照原版和仅改一处的副本。核对附着量并阅读下方可复制的问题。","无需连接助手或授权。复测后即可完成。复制的问题只含随包样例，不会发送任何内容。",Ref)
  ],["7.4/启玄-7.4-V2.zip"]);
  internal override void Begin()=>Lab.SetPlan(RevisionStudy.Example("02 "));
  Arr Entries=>State["pair"]?["attachment"]?["rows"] as Arr;
  int Picked=>State["selected"].I(-1);
  J Selected=>Picked>=0&&Picked<(Entries?.Count??0)?Entries[Picked]["original"]:null;
  bool Found=>Selected is {} row&&row["damage"].D()>0&&row["intended"].D()>0&&row["applied"].D()==0&&row["suppressed"].Str()=="custom";
  bool Located=>Found&&State["id"].Str()==Selected["cooldownNode"].Str()&&State["id"].Str()==PracticeNode;
  bool Changed=>Located&&State["choice"].I()==1&&State["key"].Str()==PracticeKey;
  J After=>Changed?(State["test"]?["attachment"]?["rows"] as Arr)?.SingleOrDefault(x=>x["original"]["cooldownNode"].Str()==State["id"].Str()&&x["original"]["frame"].I()==Selected["frame"].I())?["trial"]:null;
  bool Tested=>After is {} hit&&hit["applied"].D()==1&&hit["group"].Str()=="group:"+PracticeKey&&hit["damage"].D()==Selected["damage"].D();
  static string Change(J data)=>"首次变化 F"+data["runs"][0]["first"]["frame"]+"    逐击首次变化 F"+data["runs"][0]["hit"]["frame"];
  internal override string Summary()=>Tested?"树下琴 F"+Selected["frame"]+" 伤害不变，水元素附着由 0 U 变为 1 U。练习假设未写入正式库。":"练习从同一目标的命中追到冷却设置。";
  internal override LessonVerdict Evaluate(string step)=>step switch{
   "pair"=>Need(Entries is {Count:>=2},Entries==null?"":Change(State["pair"]),"先运行成对对照。"),
   "hit"=>Need(Found,"此击有伤害，实际附着量为 0 U。",Selected==null?"选一条命中查看。":"此击已经附着，请找另一条。"),
   "trace"=>Need(Located,Located?$"F{Selected["opened"]} 起算，F{Selected["resets"]} 重置。":"","先定位未附着的那次判定。"),
   "edit"=>Need(Changed,"已单独修改一个冷却组。","选择独立组，再应用到练习副本。"),
   "retest"=>Need(Tested,Summary(),"重算一处改动的副本，比较同一击的伤害与附着。"),
   _=>LessonVerdict.Wait("选择一步练习。")
  };
  void Refresh(string message,bool warn=false){Tell(message,warn);Redraw();Lab.Changed();}
  void ResetEdit(){State.Remove("key");State.Remove("test");}
  void ResetPick(){State.Remove("id");State.Remove("choice");ResetEdit();}
  async Task Compare(CancellationToken token){
   await Task.Yield();token.ThrowIfCancellationRequested();
   var version=RevisionStudy.Practice(false);
   var pair=await Host.RunAttachment(version with {Prior=version.Next,Next=version.Prior},PracticeSeed,1,token);
   token.ThrowIfCancellationRequested();
   State["pair"]=pair;State.Remove("selected");ResetPick();
   Refresh("请比较同一名敌人身上的两次水元素命中。");
  }
  void SelectHit(int i){
   if(Picked!=i){ResetPick();State["selected"]=i;}
   Refresh(Found?"已找到受冷却限制的一击。":"这一击已成功附着。",!Found);
  }
  void Trace(){
   if(!Found){Tell("先选中有伤害、未附着的一击。",true);return;}
   var hit=Selected;
   var node=RevisionStudy.Practice(false).Next.Data["sources"][hit["slot"].Str()]["nodes"].AsArray()
     .Single(n=>n["id"].Str()==hit["cooldownNode"].Str());
   Require(node["type"].Str()=="skillICD"&&node["key"].Str()==PracticeGroup&&node["icd"].I()==hit["period"].I(),"源图与判定记录不一致。");
   State["id"]=node["id"].Copy();State["name"]=node["name"].Copy();
   Refresh("已从命中记录定位到练习源图。");
  }
  void Apply(){
   if(!Located||State["choice"].I()!=1){Tell("先定位节点，再选择独立的练习组。",true);return;}
   var changed=Host.EditedAttachment(State["id"].Str());
   var updated=changed.Next.Data["sources"]["innate"]["nodes"].AsArray().Single(n=>n["id"].Str()==State["id"].Str());
   State["key"]=updated["key"].Copy();State.Remove("test");Refresh("冷却组已更新，仅影响练习副本。");
  }
  async Task Test(CancellationToken token){
   if(!Changed){Tell("先应用一处冷却组变更。",true);return;}
   var checkedPair=await Host.RunAttachment(Host.EditedAttachment(State["id"].Str()),PracticeSeed,1,token);
   token.ThrowIfCancellationRequested();State["test"]=checkedPair;
   Refresh(Tested?"复测通过。可直接完成，也可复制下方问题给助手。":"结果与假设不同，请检查命中记录。",!Tested);
  }
  internal override async Task Demonstrate(string id,CancellationToken cancel){
   if(Entries==null||id=="pair")await Compare(cancel);
   if(id=="pair")return;
   if(!Found)SelectHit(Enumerable.Range(0,Entries.Count).First(i=>Entries[i]["original"]["suppressed"].Str()=="custom"));
   if(id=="hit")return;
   if(!Located)Trace();
   if(id=="trace")return;
   if(!Changed){State["choice"]=1;Apply();}
   if(id=="retest")await Test(cancel);
  }
  protected override UIElement Draw(){
   var content=Col(Heading("萍末  /  显化附着","02 排轴    ·    同一木桩    ·    种子 7741    ·    隔离练习"),
     Wrap(Job("pair","运行两版对照",Compare),T("每目标共用 90 帧   /   七种显化分别计时（假设）",Dim,12)));
   var entries=Entries;
   var table=Col(T("选择命中    ·    实际附着量",White,13,true));
   if(entries==null)table.Children.Add(Para("运行后将列出对应的伤害、原版附着量和假设版附着量。"));
   else{
    table.Children.Add(Para(Change(State["pair"]),Gold));
    for(int i=0;i<entries.Count;i++){
     int k=i;var row=entries[i]["original"];var other=entries[i]["trial"];
     var label=$"F{row["frame"]}    {row["label"]}    #{row["target"]}";
     table.Children.Add(Wrap(Command("row"+i,label,()=>SelectHit(k),Picked==i),
       T("伤害  "+F(row["damage"].D(),1)),T($"原版 {row["applied"]} U    假设 {other["applied"]} U",row["applied"].D()>0?Green:Gold)));
    }
   }
   content.Children.Add(Anchor("hit",Block(table,Bar,5)));
   var trace=Command("trace","定位判定节点",Trace,true);trace.IsEnabled=Selected!=null;
   content.Children.Add(Wrap(trace,T(Selected==null?"待选择命中":$"F{Selected["frame"]}    {Selected["label"]}",White)));
   if(Selected!=null)content.Children.Add(Para(entries[Picked]["detail"].Str(),Found?Gold:Green));
   var group=Choice("choice","练习冷却组",[PracticeGroup,PracticeKey],0,()=>{ResetEdit();Redraw();},145);group.IsEnabled=Located;
   group.ToolTip=AttachmentGuide.Help("key");
   var apply=Command("edit","应用到副本",Apply,true);apply.IsEnabled=Located;
   var node=Col(T(Located?"附着冷却  /  "+State["name"].Str():"附着冷却节点",White,13,true));
   if(Located)node.Children.Add(Para(ActorLibrary.SlotName(Selected["slot"].Str())+"    ·    "+State["id"]+"\n"+AttachmentGuide.Rule));
   node.Children.Add(Wrap(T("冷却组"),group,T(Located?Selected["period"]+" 帧    仅计时":"",Dim),apply));
   content.Children.Add(Block(node,Bar,5));
   var run=Job("retest","复测一处改动",Test);run.IsEnabled=Changed;
   content.Children.Add(Wrap(run,T(Changed?"只改树下琴   ·   练习假设":"正式模组保持原状",Dim)));
   if(After is {} hit){
    content.Children.Add(Para($"F{hit["frame"]}   伤害  {F(Selected["damage"].D(),1)} → {F(hit["damage"].D(),1)}    附着  {Selected["applied"]} U → {hit["applied"]} U\n"+Change(State["test"]),Tested?Green:Gold));
    content.Children.Add(Block(Col(Wrap(T("可选  /  请助手复核",White,13,true),Command("copy","复制问题",()=>{
     try{Clipboard.SetText(Prompt);Tell("问题已复制。未发送，也未更改工作台授权。");}
     catch{Tell("剪贴板正忙，请稍后再试。",true);}
    })),Para(Prompt)),Bar,5));
   }
   return Scroll(content);
  }
 }
}
