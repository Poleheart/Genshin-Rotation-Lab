namespace Rotation;

partial class MainWin {
 // Start with an editable strike, not a node that encapsulates a whole action.
 internal static BlueprintDoc ActorStrike(string slot,J move){
  var graph=new BlueprintDoc{Kind="skill",Name=move["name"].Str(),Id=Blueprint.NewObjectId(),Ability=new()};
  BlueprintNode Add(string type,string label,int x,int y){
   var n=new BlueprintNode{Type=type,Name=label,X=x,Y=y,Id=Blueprint.NewNodeId()};
   SkillImpact.Init(n);graph.Nodes.Add(n);return n;
  }
  void Wire(BlueprintNode a,BlueprintNode b,string port)=>BuffClosure.Link(graph,a.Id,port,b.Id,port);
  var entry=Add("skillEntry","施放入口",330,30);entry.Event="start";
  if(slot=="walk")return AtomicActors.WalkMotion().Layout();
  if(slot=="jump"){
    var jump=new SkillCanvas(graph.Name);
    jump.Motion(31,new());
    jump.Chain(jump.Entry("跳跃起手"),jump.Cmd("skillStatus","记录跳跃起手","跳跃起手",configure:n=>n.Duration=1));
    return jump.Layout();
  }
  if(slot=="dash"){
   var dash=new SkillCanvas(graph.Name);
   dash.Motion(30,new(){["dash"]=30,["swap"]=34});
   dash.Chain(dash.Entry("冲刺起手"),dash.Cmd("skillStatus","记录冲刺起手","冲刺起手",configure:n=>n.Duration=1));
   return dash.Layout();
  }
  var range=Add("skillRange","周围 8 米",30,165);
  var probe=Add("skillProbe","判定目标",330,165);Wire(range,probe,"area");
  var table=Add("talent","天赋倍率",30,300);
  if(slot=="aim")move=new Obj{["element"]=move["element"].Str(),["ratio"]=124,["growth"]=9.3,["units"]=1};
  table.Table=Enumerable.Range(0,15).Select(i=>(move["ratio"].D()+i*move["growth"].D())/100).ToList();
  var damage=Add("skillDamage",graph.Name,330,300);
  damage.Element=move["element"].Str();damage.Text=graph.Name;
  damage.HitTag=slot.StartsWith("attack")?"normal":slot.EndsWith("_plunge")?"plunge":slot=="aim"?"charge":slot;
  Wire(table,damage,"value");
  var hit=Add("skillSubmit","提交命中",650,65);
  BuffClosure.Link(graph,entry.Id,"then",hit.Id,"in");
  Wire(probe,hit,"probe");Wire(damage,hit,"damage");
  if(move["units"].D()>0&&damage.Element!="physical"){
   var aura=Add("skillAura","元素附着",330,442);
   aura.Element=damage.Element;aura.Value=move["units"].D();
   if(damage.HitTag!="normal"){aura.ICD=0;aura.Max=1;}
   Wire(aura,hit,"aura");
  }
  return graph;
 }
 internal static async Task<J> ActorExample(){
  var pkg=await ActorLibrary.New();
  var a=pkg["actor"];
  a["name"]="试作 · 霜印";a["charges"]=2;
  foreach(var (key,name,delta) in new[]{("skill","凝霜",2),("charge","化霜",-1)}){
   var move=a["moves"][key];move["name"]=name;
   var doc=ActorStrike(key,move);
   var submit=doc.Nodes.Single(n=>n.Type=="skillSubmit");
   var variable=new BlueprintNode{Id=Blueprint.NewNodeId(),Key="霜印",Name="霜印",Type="skillVar",Shared=true,Max=3,X=30,Y=30};
   var gain=new BlueprintNode{Id=Blueprint.NewNodeId(),Name=delta>0?"霜印 +2":"霜印 −1",Type="skillAdd",Stack=variable.Key,Value=delta,X=960,Y=65};
   doc.Nodes.AddRange([variable,gain]);
   BuffClosure.Link(doc,submit.Id,"then",gain.Id,"in");
   ActorLibrary.Bind(pkg,key,doc);
  }
  ActorLibrary.Bind(pkg,"c1",BuffMigration.Template(BlueprintTemplates.Modifier));
  return pkg;
 }
 void EditActorGraph(Window parent,string slot,string caption,J source,J move,Action<BlueprintDoc> accept,EvidenceNote focus=null){
  var doc=source==null?(move==null?BuffMigration.Template(BlueprintTemplates.Modifier):StrikeMigration.Template(ActorStrike(slot,move))):
    Blueprint.Parse(source.ToJsonString());
  var editor=Dialog(parent,"角色蓝图   /   "+caption,Math.Min(1420,DesktopBounds.Visible.Width),Math.Min(880,DesktopBounds.Visible.Height));
  var session=new BlueprintSession(Home,doc,Path.Combine(Home,"embedded.json")){Embedded=true};
  var pane=new BlueprintPane(this,session);
  var note=Para(move==null?"确认后挂载到当前角色。关闭角色定义前请保存并注册。":"模板范围为周围 8 米。请核对伤害类型、附着冷却与命中范围。确认后由图内节点定义命中。");
  void Confirm(){
   if(!pane.ApplyChildren())return;
   session.Refresh();
   var error=session.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error);
   if(session.Compilation?.Ok!=true){note.Foreground=B(Gold);note.Text=error?.Message??"请先修复蓝图。";return;}
   try{accept(session.Doc);editor.Close();}
   catch(Exception ex){note.Foreground=B(Gold);note.Text=ex.Message;}
  }
  editor.Content=Docked(pane,bottom:Block(Docked(note,right:Wrap(Btn("放弃修改",editor.Close),Btn("确认挂载",Confirm,true))),Bar,5));
  editor.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
  if(focus!=null)editor.ContentRendered+=(_,_)=>pane.RevealEvidence(focus);
  editor.ShowDialog();
 }
}
