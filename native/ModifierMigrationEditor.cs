namespace Rotation;

static partial class ModifierMigration {
  internal static Window Review(Window owner,IReadOnlyList<(string Slot,Plan Change)> graphs,string button,string hint,Action confirm){
    var d=Dialog(owner,"修正迁移预览",Math.Min(880,DesktopBounds.Visible.Width),Math.Min(600,DesktopBounds.Visible.Height));
    var mapped=graphs.Sum(x=>x.Change.Changes.Count);
    int kept=graphs.Sum(x=>x.Change.Keep.Count),errors=graphs.Sum(x=>x.Change.Errors.Count);
    var heading=Col(T($"可迁移 {mapped} 处    保留 {kept} 项    错误 {errors} 项",errors>0?Gold:Blue,16,true),
      Para("修正定义决定改动哪项数值。绑定负责接收者与存续期。Buff 的槽位、闭包和层数仍由原状态维护。"));
    var body=Col();
    foreach(var (slot,p) in graphs){
      body.Children.Add(Block(T((slot.Length==0?"":slot+"    ")+p.Source.Name,White,14,true),Bar,6));
      foreach(var m in p.Changes){
        var from=m.Graph+"   ·   "+m.Label+"  ["+m.Node+"]";
        var title=Wrap(T(from,White),T("  →  "+m.Step,Green,13,true));
        if(m.Node!=m.Definition)title.Children.Add(T("   ["+m.Definition+"]",Dim,12));
        body.Children.Add(Block(Col(title,Para(m.Note)),Back,7));
      }
      foreach(var note in p.Keep)body.Children.Add(Para("保留   "+note,Gold));
      foreach(var reason in p.Errors)body.Children.Add(Para("已阻止迁移   "+reason,Gold));
    }
    var status=Para(hint);
    var apply=Btn(button,()=>{
      try{confirm();d.Close();}catch(Exception ex){status.Foreground=B(Gold);status.Text=ex.Message;}
    },true);
    apply.IsEnabled=mapped>0&&errors==0;
    var footer=Col(status,Wrap(Btn("保留原图",d.Close),apply));
    d.Content=Docked(Scroll(Block(body,PanelBg,10)),top:Block(heading,PanelBg,10),bottom:Block(footer,Bar,10));
    return d;
  }
  internal static string CopyTitle(string name){
    const string suffix=" · 修正副本";
    int cap=64-suffix.Length;
    name=(name??"").Trim();
    if(name.Length>cap)name=name[..(char.IsHighSurrogate(name[cap-1])?cap-1:cap)];
    return name+suffix;
  }
}

sealed partial class BlueprintPane {
  void ModifierNotice(){
    if(s.Fragment||s.Doc.Kind is not ("weapon" or "modifier" or "set" or "skill"))return;
    int count=ModifierMigration.Count(s.Doc);
    if(count==0)return;
    props.Children.Add(Btn("预览修正迁移…  "+count+" 处",()=>{
      try{MigrationDialog(ModifierMigration.Preview(s.Doc)).ShowDialog();}
      catch(Exception ex){Tell(ex.Message,Gold);}
    },false,"查看旧节点与修正定义、绑定的对应关系。旧图仍可运行。"));
  }
  internal Window MigrationDialog(ModifierMigration.Plan preview)=>ModifierMigration.Review(
    Window.GetWindow(this)??w,[("",preview)],s.Embedded?"应用到草稿":"创建独立副本",
    (s.Embedded?"仅应用到当前草稿，确认挂载并保存后才更新所属对象。":"另存未注册的蓝图副本，保留原文件、注册及队伍快照。")+
    "Ctrl + Z 可整批撤销。子节点组挂载快照不变。",()=>ApplyModifiers(preview));
  internal void ApplyModifiers(ModifierMigration.Plan preview){
    if(s.Fragment||!preview.Ready||!preview.Current(s.Doc))
      throw new InvalidOperationException("图已更改或仍有错误。请重新预览当前图。");
    var copy=Blueprint.CopyGraph(preview.Copy);
    if(!s.Embedded){
      var previous=Blueprint.CopyGraph(s.Doc);
      previous.Id=copy.Id=Blueprint.NewObjectId();
      previous.Name=copy.Name=ModifierMigration.CopyTitle(s.Doc.Name);
      previous.Created=copy.Created=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
      if(copy.Gear!=null){
        copy.Gear.Id=GearDefinition.NewId();copy.Gear.Revision=0;
        previous.Gear=copy.Gear.Clone();
      }
      if(!w.MayReplaceBlueprint(s))return;
      s.LoadTemplate(previous);
    }
    selected.Clear();
    s.Edit(()=>s.Project(copy));Fit();
    Tell("已迁移 "+preview.Changes.Count+" 处修正，Ctrl + Z 整批撤销。",Green);
  }
}
