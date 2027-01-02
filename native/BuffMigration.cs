namespace Rotation;

// Source-only conversion. Never write to the package library or mutate a snapshot.
static class BuffMigration {
  internal static bool Has(BlueprintDoc d)=>d.Nodes.Any(n=>n.Type=="buff");
  internal static BlueprintDoc Template(Func<BlueprintDoc> make)=>Convert(make(),out _,true);
  internal static BlueprintDoc Convert(BlueprintDoc source,out string report,bool template=false){
    var d=Blueprint.Parse(Blueprint.Serialize(source));
    StackBindings.ImportLegacy(d);
    var targets=d.Nodes.Where(n=>n.Type=="buff").ToArray();
    if(targets.Length==0)throw new Exception("没有可转换的旧效果节点。");
    var old=BlueprintIr.Compile(d,true);
    void Check(IrResult r){
      if(!r.Ok){
        var problem=r.Issues.First(i=>i.Level==IssueLevel.Error);
        throw new Exception($"转换中止 · {problem.NodeId} {problem.PortId}  {problem.Message}");
      }
    }
    Check(old);
    d.Id=Blueprint.NewObjectId();
    if(!template){
      const string suffix=" · 闭包副本";
      var name=d.Name??"";
      if(name.Length+suffix.Length>64){
        int limit=64-suffix.Length;
        name=name[..(char.IsHighSurrogate(name[limit-1])?limit-1:limit)];
      }
      d.Name=name+suffix;
      d.Created=d.Updated="";
    }
    if(d.Gear!=null){d.Gear.Id=GearDefinition.NewId();d.Gear.Revision=1;}
    var log=new List<string>{$"源图 {source.Id} → {d.Id}　旧效果 {targets.Length} 个"};
    var implicitIds=BlueprintTemplates.Permanent(d).Select(n=>n.Id).ToHashSet();
    var entries=new List<BlueprintNode>();
    // The active layer follows the execution chain (including delays), not
    // the numerical inputs. A layer count may be read by an unrelated grant.
    var layered=new HashSet<string>();
    var queue=new Queue<string>(d.Nodes.Where(n=>n.Type=="stackGroup").Select(n=>n.Id));
    var exec=d.Links.Where(l=>l.To.Port=="in").ToLookup(l=>l.From.Node,l=>l.To.Node);
    while(queue.TryDequeue(out var id))
      foreach(var next in exec[id])if(layered.Add(next))queue.Enqueue(next);
    string LegacyKey(BlueprintNode n)=>string.IsNullOrWhiteSpace(n.Key)?"buff-"+n.Id:n.Key;
    var repeated=targets.GroupBy(LegacyKey).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
    var referenced=d.Nodes.Where(n=>n.Type=="stackGroup"||n.Type=="condition"&&n.Check=="status")
      .Select(n=>n.Type=="stackGroup"?n.Status.Trim():n.Status).ToHashSet();
    // Make room to the right of the original data port without overlapping
    // other blocks. Keep the execution identity and existing exec wires.
    var columns=targets.GroupBy(n=>n.X).ToDictionary(g=>g.Key,g=>g.Any(n=>!HasValue(n))?550:275);
    bool HasValue(BlueprintNode n)=>d.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="value");
    foreach(var n in d.Nodes)n.X+=columns.Where(pair=>pair.Key<n.X).Sum(pair=>pair.Value);
    var permanentRows=targets.Where(n=>implicitIds.Contains(n.Id)).Select(n=>n.Y).Distinct().ToArray();
    foreach(var n in d.Nodes)n.Y+=permanentRows.Count(y=>y<n.Y)*105;
    foreach(var oldNode in targets){
      var id=oldNode.Id;
      bool permanent=implicitIds.Contains(id);
      if(permanent&&exec[id].Any())
        throw new Exception($"旧效果 {id} 的常驻出口接有旧版不会执行的链。请先断开该出口，避免副本额外触发。");
      var key=LegacyKey(oldNode);
      bool bind=layered.Contains(id);
      var amount=d.Links.SingleOrDefault(l=>l.To.Node==id&&l.To.Port=="value");
      double x=oldNode.X,y=oldNode.Y;
      var effect=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="buffEffect",Name=oldNode.Name,
        BuffKind=oldNode.BuffKind,Stat=oldNode.Stat,Tags=oldNode.Tags,Status=oldNode.Status,
        X=x+(amount==null?275:0),Y=y};
      if(amount!=null)amount.To.Node=effect.Id;
      else{
        var value=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="constant",Name="原始数值",Value=oldNode.Value,X=x,Y=y};
        d.Nodes.Add(value);
        BuffClosure.Link(d,value.Id,"value",effect.Id,"value");
      }
      var create=new BlueprintNode{Id=id,Type="createBuff",Name=oldNode.Name,Key=key,
        Max=bind?64:1,BindLayer=bind,Duration=oldNode.Duration,Hitlag=oldNode.Hitlag,SetCount=oldNode.SetCount,
        Exclusive=bind||repeated.Contains(key)||referenced.Contains(key)?key:null,
        Formula=BuffClosure.New(),X=effect.X+275,Y=y};
      create.Formula.Links.Single().From.Port="live.first";
      d.Nodes[d.Nodes.IndexOf(oldNode)]=create;
      d.Nodes.Add(effect);
      BuffClosure.Link(d,effect.Id,"effect",id,"first");
      string mode=bind?"随触发层移除":"原执行入口";
      if(permanent){
        // Keep the execution wire above the effect and its numeric source.
        effect.Y+=90;
        if(amount==null)d.Nodes.First(n=>n.Id==d.Links.Single(l=>l.To.Node==effect.Id&&l.To.Port=="value").From.Node).Y=effect.Y;
        var entry=new BlueprintNode{Id=Blueprint.NewNodeId(),Type="event",Event="equip",Name="装备生效",X=effect.X,Y=y};
        entries.Add(entry);BuffClosure.Link(d,entry.Id,"then",id,"in");
        mode="装备生效 "+entry.Id;
      }
      log.Add($"{oldNode.Name} [{id}] → 构造效果 {effect.Id} → 创建 Buff {id}　{mode}　实时输入"+(create.Exclusive==null?"":"　覆盖组 "+create.Exclusive));
    }
    // Old implicit modifiers were installed before existing equip handlers.
    d.Nodes.InsertRange(0,entries);
    var after=BlueprintIr.Compile(Blueprint.Parse(Blueprint.Serialize(d)),true);
    Check(after);
    if(!old.Inputs.Keys.ToHashSet().SetEquals(after.Inputs.Keys)||old.Inputs.Any(p=>!JsonNode.DeepEquals(p.Value,after.Inputs[p.Key])))
      throw new Exception("公开输入发生变化，已停止转换。");
    log.Add($"公开输入 {after.Inputs.Count} 项一致。执行线及输入数值保留，已注册版本和挂载快照不变。");
    report=string.Join("\n",log);
    return d;
  }
}

sealed partial class BlueprintPane {
  void MigrationTools(){
    if(!BuffMigration.Has(s.Doc))return;
    props.Children.Add(Para("兼容模式 · 旧效果仍可回放。转换只生成独立副本，不更新原图和已注册装备。",Gold));
    props.Children.Add(Btn("转换为新 Buff 副本",()=>{
      try{
        var d=BuffMigration.Convert(s.Doc,out var report);
        if(!w.MayReplaceBlueprint(s))return;
        s.LoadTemplate(d);selected.Clear();FitView();
        Tell("已生成新 Buff 副本。原图和注册快照不变。");
        var dialog=NestedWindow("旧效果转换记录");
        dialog.Width=740;dialog.Height=410;
        dialog.Content=Docked(Scroll(Para(report)),bottom:Btn("关闭",dialog.Close,true));
        dialog.ShowDialog();
      }catch(Exception ex){Tell(ex.Message,Gold);}
    },true));
  }
}
