namespace Rotation;

static class StrikePackages {
  // Only run on a newly created package, never on library reads or replay data.
  internal static J Template(J package){
    if(package["sources"] is not Obj sources)return package;
    var next=package.Copy();
    foreach(var (slot,source) in sources){
      var graph=Blueprint.Parse(source.ToJsonString());
      if(StrikeMigration.Has(graph))
        ActorLibrary.Bind(next,slot,StrikeMigration.Template(graph));
    }
    return next;
  }
}
sealed partial class BlueprintPane {
  void StrikeNotice(){
    if(s.Fragment||!StrikeMigration.Has(s.Doc))return;
    int old=s.Doc.Nodes.Concat(s.Doc.Groups.SelectMany(x=>x.Nodes)).Count(StrikeMigration.Old);
    props.Children.Add(T("旧版攻击  ·  "+old+" 处",Gold,12,true));
    props.Children.Add(Btn("预览攻击迁移…",PreviewStrikes,false,"查看目标、快照、附着与追击的映射。原文件仍可运行。"));
  }
  internal void PreviewStrikes(){
    if(s.Fragment||!StrikeMigration.Has(s.Doc))return;
    var plan=StrikeMigration.Preview(s.Doc);
    var dialog=Dialog(Window.GetWindow(this)??w,"旧版攻击  /  转换预览",780,530);
    var rows=Col();
    rows.Children.Add(T("发射攻击  ·  "+plan.Count+" 处可映射",Blue,16,true));
    rows.Children.Add(Para("提交命中保留发射时锁定与即时快照。旧发射攻击保留命中帧检查、飞行参数和回调时点。转换后可按 Ctrl + Z 整批撤销。",Dim));
    foreach(string text in plan.Report)rows.Children.Add(Para(text));
    foreach(string issue in plan.Conflicts)rows.Children.Add(Para("冲突  ·  "+issue,Gold));
    rows.Children.Add(Para(s.Embedded?"转换仅修改当前编辑草稿。确认挂载并保存后才会更新角色。":
      "另存为未注册的独立蓝图。原文件、装备注册和已有排轴保持不变。旧版程序不支持新版发射指令。",Dim));
    var apply=Btn(s.Embedded?"应用到草稿":"创建转换副本",()=>{
      try{ApplyStrikes(plan);dialog.Close();}catch(Exception e){rows.Children.Add(Para(e.Message,Gold));}
    },true);
    apply.IsEnabled=plan.Ready;
    dialog.Content=Docked(Scroll(rows),bottom:Block(Wrap(Btn("保留旧图",dialog.Close),apply),Bar,7));
    dialog.ShowDialog();
  }
  internal void ApplyStrikes(StrikeMigration.Plan preview){
    if(!preview.Ready||s.Fragment||!ReferenceEquals(s.Doc,preview.Source))throw new InvalidOperationException("请重新预览当前图的转换。");
    var copy=preview.Copy;
    if(!s.Embedded){
      var previous=Blueprint.CopyGraph(preview.Source);
      previous.Id=copy.Id=Blueprint.NewObjectId();
      previous.Name=copy.Name=copy.Name+" · 发射攻击副本";
      previous.Gear=copy.Gear=null;
      if(!w.MayReplaceBlueprint(s))return;
      s.LoadTemplate(previous);
    }
    selected.Clear();
    s.Edit(()=>s.Project(copy));Fit();
    Tell("已转换 "+preview.Count+" 处攻击，Ctrl + Z 整批撤销。",Green);
  }
}
