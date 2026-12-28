namespace Rotation;

partial class MainWin {
 void EditModMount(string kind,J data,J body,Obj args,bool add,Func<ModEntry> pick,Obj change){
  var source=WorkString("entryId","对象",128,true);
  if(!add)WorkCheck(args,WorkString("id","挂载编号",128,true));
  string id=McpText(args,"id");
  if(kind is "weapon" or "set" or "modifier"){
   var graph=Blueprint.Parse(body.ToJsonString());var gear=graph.Gear;
   if(add){
    if(kind=="set")WorkCheck(args,source,WorkInt("minPieces","最低件数",1,5,true));else WorkCheck(args,source);
    var item=pick();
    WorkRequire(item.Kind=="modifier"&&item.State==ModState.Published&&item.Id!=gear.Id,"只能挂载其他已启用的节点组");
    var pkg=item.Data.Deserialize<GearPackage>(GearDefinition.Options);pkg.Compile(db);
    var row=GearDefinition.Instance(pkg.Snapshot);
    if(kind=="set")row["minPieces"]=args["minPieces"].Copy();
    GearSources.Embed(gear,pkg);gear.Modifiers.Add(row);id=row["mount"].Str();
   }else{
    var row=gear.Modifiers.SingleOrDefault(x=>x["mount"].Str()==id)??throw McpEditCommands.Bad("没有找到这条装备挂载");
    gear.Modifiers.Remove(row);
   }
   GearSources.Collect(gear,GearMods,null);
   data["graph"]=WorkModGraph(graph);
  }else if(kind=="enemy"){
   var graph=Blueprint.Parse(body.ToJsonString());
   if(add&&args["preset"]!=null){
    WorkCheck(args,WorkString("preset","事件组",64,true,EnemyLayout.Presets.Select(x=>x.Key).ToArray()));
    id=EnemyLayout.Preset(graph,args["preset"].Str()).Id;
   }else if(add){
    WorkCheck(args,source,WorkString("groupId","事件组编号",128,true));
    var item=pick();WorkRequire(item.Kind=="enemy"&&item.State==ModState.Published,"需要已发布的怪物");
    var other=EnemyLibrary.Unpack(item.Data);
    var group=other.Enemy?.Mounts.SingleOrDefault(m=>m.Id==args["groupId"].Str())??throw McpEditCommands.Bad("找不到这个事件组");
    id=EnemyLayout.Attach(graph,other,group.Name,group.Members,item.Id,item.Revision).Id;
   }else{
    var part=graph.Enemy?.Mounts.SingleOrDefault(m=>m.Id==id)??throw McpEditCommands.Bad("找不到这个事件组");
    EnemyLayout.Detach(graph,part,false);
   }
   data["source"]=EnemyLibrary.CompileSource(graph);
  }else if(kind is "elementRules" or "reaction"){
   var owner=kind=="reaction"?data:body;
   var elements=owner["elements"].AsArray();
   var reactions=owner["reactions"] as Arr;
   if(add){
    WorkCheck(args,source);
    var item=pick();id=item.Id;
    WorkRequire(item.State==ModState.Published&&(item.Kind=="element"||kind=="elementRules"&&item.Kind=="reaction"),"请选已发布的元素或反应");
    void Attach(Arr rows,J obj,bool root){
     var exists=rows.FirstOrDefault(x=>RuleBook.Id(x)==RuleBook.Id(obj));
     if(exists==null)rows.Add(obj.Copy());
     else WorkRequire(!root&&J.DeepEquals(obj,exists),"该对象已挂载或依赖版本不一致，请检查引用");
    }
    if(item.Kind=="reaction"){
     foreach(var e in RuleBook.List(item.Data,"elements"))Attach(elements,e,false);
     Attach(reactions,item.Source,true);
    }else Attach(elements,item.Source,true);
   }else{
    var target=elements.FirstOrDefault(x=>RuleBook.Id(x)==id)??reactions?.FirstOrDefault(x=>RuleBook.Id(x)==id)??throw McpEditCommands.Bad("未找到挂载的元素或反应");
    target.Parent.AsArray().Remove(target);
   }
  }else throw McpEditCommands.Bad("当前对象不支持这种挂载。角色技能和天赋请使用 graph");
  change["id"]=id;
 }
 void RegisterWorkRules(Action<PlanOp> add){
  add(new("rules.bind","挂载直伤或元素规则集","战斗规则",[
    WorkString("kind","规则",24,true,["rules","elementRules"]),WorkString("mode","模式",16,true,["native","compare","local"]),
    WorkString("entryId","发布条目编号"),WorkBool("trace","记录公式过程")],
    (target,args)=>{
     var key=args["kind"].Str();var mode=args["mode"].Str();
     if(mode=="native"){
      WorkRequire(args["entryId"]==null&&args["trace"]==null,"恢复原有规则无需额外参数");
      target.AsObject().Remove(key);return;
     }
     var item=ModPick(new ModCatalog(Home),McpEditCommands.Text(args,"entryId"));
     WorkRequire(item.State==ModState.Published&&item.Kind==key,"未找到启用的规则集");
     var trace=args["trace"]==null||args["trace"].Yes();
     target[key]=key=="rules"?RuleBook.Binding(item.Data,mode,trace):ElementLibrary.Binding(
       McpObj(("source",item.Source.Copy()),("hash",item.Data["hash"].Copy()),("order",item.Data["order"].Copy()),("code",item.Data["code"].Copy())),mode,trace);
    },"先用 read_workbench_mods 选择已发布的规则。native 恢复原版，compare 比较，local 局部启用。"));
 }
}
