namespace Rotation;

partial class MainWin {
 static readonly string[] ModActions=["new","copy","revise","enable","disable","migrate","recycle","restore"];
 static Obj WorkModGuide()=>McpObj(("kinds",McpArr(ModCatalog.Kinds.Select(k=>McpObj(("kind",k.Key),("label",k.Value))))),
  ("actions",McpStrings(ModActions.Concat(["batch","revert"]))),("steps",WorkModSteps()),("graphCommands",McpStrings(McpEditCommands.Supported)),
  ("workflow","new 要求 kind 和 name，其他动作使用查询返回的 entryId。copy 可从内置、草稿、历史或已注册对象建立独立副本。revise 只编辑最新修订。变更按 steps 顺序在副本执行，预览成功后用 changeId 查询源图、引用和批准状态。apply 使用原摘要。"),
  ("templates","内置角色复制默认优先使用已有节点图，template 可指定 base 沿用角色技能、growth 仅保留成长、nodes 强制节点。内置怪物可指定难度键。元素规则集可指定 example 或 original。新建节点组可指定 blank 从空白开始。技能图和公式图存为蓝图草稿。"),
  ("batch","action=batch，objects 传 1 至 12 个 {entryId,name?,steps?}。按依赖先后更新最新修订，先看 steps 中的对象顺序和 requires。每图最多 64 命令，整批含对象最多 512 项，预览最多 10 秒。核对通过后在桌面批准。action=revert 传本次提交的 batchId 可预览撤回。"),
  ("pages","section=changes 同时适用排轴和模组提案。传 sessionId、documentId、baseRevision、sourceDigest、changeId、digest。使用 nextOffset 续读，可按 objectKey、slot、nodeId、changeKind、query 筛选。批量读取预览源图时指定 objectKey。"),
  ("security","完全同意开启后可提交新对象、切换启停和恢复。写入新修订、迁移或移入回收站需在桌面审阅。保留引用的对象不可删除。"));
 static J WorkModData(GearPackage item)=>J.Parse(item.Serialize());
 static J WorkModGraph(BlueprintDoc graph)=>J.Parse(Blueprint.Serialize(graph));
 async Task<J> WorkModStart(string kind,ModEntry from,string template){
  if(from?.Builtin!=true)WorkRequire(template==""||kind=="elementRules"&&from==null&&template is "original" or "example"||
    kind=="modifier"&&from==null&&template=="blank","此对象不支持指定的模板");
  if(from?.Builtin==true){
   var recipe=from.Nodes;
   if(kind=="actor"){
    WorkRequire(template is "" or "growth" or "base" or "nodes","请指定节点、原型或成长副本");
    if(template=="growth")return await AtomicGrowth.Create(from.Id);
    if(template!="base"&&recipe?.Actor!=null)return ActorLibrary.Duplicate(await recipe.Actor());
    WorkRequire(template!="nodes","这个原型没有可复制的节点");
    return await ActorLibrary.Blank(from.Id);
   }
   if(kind=="enemy"){
    var info=from.Data["info"];
    if(info==null){WorkRequire(template=="","木桩不区分难度");return EnemyLibrary.Package(EnemyLayout.New("训练木桩"));}
    string mode=template==""?info["modes"].Pairs().First().Key:template;
    var p=info["modes"][mode]??throw McpEditCommands.Bad("找不到此怪物的难度");
    var enemy=EnemyLayout.New(from.Name+" · 参数副本",p);
    enemy.Nodes.Single(n=>n.Type=="enemyProfile").Value=p["monster"]["hp"].D(10000);
    enemy.Enemy.Tags=info["family"].Str()+" · "+mode+" · 基础参数副本";
    return EnemyLibrary.Package(enemy);
   }
   WorkRequire(template==""||kind is "weapon" or "set"&&template is "base" or "nodes","该内置对象没有此模板");
   WorkRequire(kind is "weapon" or "set" or "rules","请用新建 elementRules 并指定 original 来编辑原生元素和反应");
  }
  bool copy=from!=null&&!from.Builtin;
  if(kind=="actor")return copy?ActorLibrary.Duplicate(from.Data):await ActorLibrary.Blank();
  if(kind=="rules"){
   var baseRule=copy?from.Source:(await RuleBook.Tool("catalog"))["template"];
   return new Obj{["source"]=RuleBook.CloneDefinition(baseRule)};
  }
  if(ElementLibrary.Accepts(kind)){
   if(copy)return ElementLibrary.CopyObject(from.Data);
   return ElementLibrary.Create(Home,await ElementLibrary.Catalog(),template==""?kind:template);
  }
  if(kind=="enemy")return EnemyLibrary.Package(copy?EnemyLibrary.Copy(Blueprint.Parse(from.Source.ToJsonString())):EnemyLayout.New("训练木桩"));
  if(kind is "skill" or "formula"){
   var d=copy?Blueprint.Parse(from.Source.ToJsonString()):kind=="skill"?SkillTemplates.SandroneCharge():Blueprint.FormulaExample();
   d.Id=Blueprint.NewObjectId();return WorkModGraph(d);
  }
  WorkRequire(kind is "weapon" or "set" or "modifier","未识别的模组类型");
  BlueprintDoc doc;
  if(copy)doc=Blueprint.Parse(from.Source.ToJsonString());
  else if(from?.Nodes is {} nodes&&template!="base")doc=nodes.Equipment(from,db);
  else{
   WorkRequire(template!="nodes","该装备尚无节点来源");
   doc=kind=="modifier"&&template!="blank"?BuffMigration.Template(BlueprintTemplates.Modifier):
      new BlueprintDoc{Kind=kind,Name=from?.Name??ModCatalog.Label(kind)};
   if(from!=null&&kind=="weapon"){
    var info=from.Data["info"];
    doc.Gear=new GearDefinition{Type=info["type"].Str(),Star=info["star"].I(),Curve=from.Id};
   }
  }
  doc.Id=Blueprint.NewObjectId();doc.Gear??=new();doc.Gear.Id=GearDefinition.NewId();doc.Gear.Revision=1;
  return WorkModData(new GearPackage{Graph=doc});
 }
 async Task<WorkMod> BuildWorkMod(ModCatalog cat,Obj args,CancellationToken token,IReadOnlyDictionary<ReleaseKey,Released> dependencies=null){
  string action=McpEditCommands.Text(args,"action"),kind=McpText(args,"kind");
  WorkRequire(ModActions.Contains(action),"未知模组操作");
  var from=action=="new"?null:ModPick(cat,McpEditCommands.Text(args,"entryId"));
  if(from==null)WorkRequire(ModCatalog.Kinds.ContainsKey(kind)&&args["entryId"]==null,"新建需选择类型，不能传入来源对象");
  else{
   WorkRequire(kind==""||kind==from.Kind,"来源与目标类型不一致");kind=from.Kind;
   WorkRequire(action=="copy"||action=="restore"&&from.State==ModState.Trash||from.Registered&&action!="restore"||
    from.State==ModState.Draft&&(action=="recycle"||action=="revise"&&kind is "skill" or "formula"),"这个状态不支持所选操作");
  }
  if(action is not ("copy" or "new"))WorkRequire(args["template"]==null,"只有新建或复制可以选模板");
  if(action is not ("copy" or "new" or "revise"))WorkRequire(args["name"]==null&&args["steps"]==null,"此操作不能同时编辑对象");
  string stamp=ModStamp(cat);
  var uses=from==null?new List<ModUse>():cat.Uses(from).ToList();
  var details=McpObj(("uses",McpArr(uses.Take(100).Select(ModUseInfo))),("useCount",uses.Count));
  var reads=new List<ModEntry>();
  ReleaseBatch batch=null;var output=from;Released compiled=null;
  var changes=new Arr();
  switch(action){
   case "recycle":
    if(uses.Count>0)throw new McpException("in_use","请在使用者中换用其他对象或解除挂载，再重新检查。排轴快照也会保留。",details);
    WorkRequire(cat.Errors.Count==0,"存在无法检查引用的本地对象，请先在模组管理器修复","incomplete_catalog");break;
   case "restore":
    WorkRequire(!File.Exists(ModStorage.Original(Home,from.File,"trash")),"原编号已占用，可改用 copy 生成新对象","catalog_conflict");break;
   case "migrate":
    batch=await new ReleaseUpgrade(cat,db).Library([from]);
    WorkRequire(batch.Edits.Count>0,"当前对象的节点和挂载版本已是最新","no_change");
    output=batch.Edits.Single(x=>x.After.Key==from.Key).After;break;
   default:{
    J data;
    if(action is "enable" or "disable"){
     bool enable=action=="enable";
     WorkRequire(enable==(from.State==ModState.Disabled),"对象已处于此状态","no_change");
     data=from.Data.Copy();
     if(enable&&!from.Equipment&&from.Kind!="actor")data.AsObject().Remove("enabled");else data["enabled"]=enable;
    }else{
     if(action=="revise"&&from.State==ModState.Draft){
      WorkRequire(ReleaseStore.ReadEntry(Home,from.Data).File==from.File,"当前图是内嵌副本，请先复制为独立蓝图");
      data=from.Data.Copy();
     }else if(action=="revise"){
      WorkRequire(cat.Find(kind,from.Id)?.File==from.File,"仅可更新当前版本","catalog_conflict");
      var copy=ReleaseCodec.Describe(Home,from.Data.Copy());
      int last=cat.Items.Where(x=>x.Key==from.Key&&x.State!=ModState.Draft).Max(e=>e.Revision);
      ReleaseLinks.Assign(copy,new(kind,from.Id,checked(last+1)));data=copy.Data;
      WorkRequire(args["name"]!=null||args["steps"] is Arr{Count:>0},"需要提供更改的名称或编辑步骤");
     }else data=await WorkModStart(kind,from,McpText(args,"template"));
     var body=data["graph"]??data["actor"]??data["source"]??data;
     if(action=="new"||args["name"]!=null)body["name"]=McpEditCommands.Text(args,"name",64).Trim();
     else if(action=="copy")body["name"]=from.Name[..Math.Min(54,from.Name.Length)]+" · 副本";
     var tools=kind is "element" or "reaction"?await ElementLibrary.Catalog():null;
     if(tools!=null)body["formula"]??=ElementLibrary.Template(tools,kind=="element"?"element.apply":body["path"].Str());
     var steps=args["steps"] as Arr??new Arr();
     WorkRequire(steps.Count<=64,"每次预览最多 64 个编辑步骤");
     for(int n=0;n<steps.Count;n++){
      token.ThrowIfCancellationRequested();
      try{
       ApplyModStep(cat,kind,data,steps[n] as Obj??throw McpEditCommands.Bad("步骤必须为对象"),reads,changes,tools);
      }catch(Exception e)when(e is not OperationCanceledException){
       throw new McpException((e as McpException)?.Code??"invalid_edit",$"第 {n+1} 步未执行。"+McpSafeText(e.Message.Split('\n')[0]),McpObj(("index",n)));
      }
     }
    }
    if(dependencies?.Count>0)ReleaseLinks.Definition(ReleaseCodec.Describe(Home,data),dependencies);
    if(kind is "formula" or "skill"){
     var session=new BlueprintSession(Home,Blueprint.Parse(data.ToJsonString())){Embedded=true};
     session.Refresh();
     var issue=session.Issues.FirstOrDefault(x=>x.Level==IssueLevel.Error);
     if(issue!=null)throw McpEditCommands.Bad(issue.Message);
     output=ReleaseStore.ReadEntry(Home,data);
    }else{
     compiled=await ReleaseCodec.Compile(Home,data,db,action is "copy" or "new" or "revise");
     output=compiled.Item;
    }
    WorkRequire(output.Kind==kind,"编译后对象类型发生变化");
    var before=from!=null&&from.File==output.File?from:null;
    if(before==null)WorkRequire(!File.Exists(output.File),"对象编号已存在，请重新预览","catalog_conflict");
    if(from?.Registered==true&&before==null)reads.Add(from);
    batch=new("MCP · "+output.Type+" · "+output.Name,[new(before,output)],reads,[]);
    break;
   }
  }
  bool approval=action is "revise" or "recycle" or "migrate";
  string id=McpId(),digest=McpHash(id+"|"+action+"|"+stamp+"|"+ModTicket(output)+"|"+planRevision);
  var review=McpObj(("changeId",id),("digest",digest),("action",action),("approvalRequired",approval),("before",from==null?null:ModInfo(from)),
    ("item",ModInfo(output)),("steps",changes),("references",details),("notes",McpStrings(batch?.Notes??[])),
    ("targetState",action=="recycle"?"Trash":action=="restore"?"Original":output.State.ToString()));
  var pages=new WorkPages();
  if(action is "revise" or "migrate" or "enable" or "disable"){
   pages.Mod(from,output);
   WorkRequire(pages.Rows.Count>0,"本次编辑没有产生变化","no_change");
  }else if(action=="recycle")pages.Mod(from,null);else pages.Mod(null,output);
  pages.Describe(review,planRevision,stamp);
  return new(id,digest,planRevision,stamp,action,output,batch,review,approval){Pages=pages,Compiled=compiled,Bases=from==null||from.Builtin?[]:[from]};
 }
}
