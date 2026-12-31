namespace Rotation;

static partial class EnemyGraph {
  // An unconnected operation is a draft. Only reachable operations reserve
  // targets, contribute input expressions, or enter the runtime program.
  internal static IrResult Compile(BlueprintDoc source){
    var r=new IrResult();
    var issues=r.Issues;
    void Fail(string message,string id=null,string port=null)=>issues.Add(new("enemy.invalid",IssueLevel.Error,message,id,port));
    bool Bad()=>issues.Any(x=>x.Level==IssueLevel.Error);
    bool Valid(string text)=>!string.IsNullOrWhiteSpace(text)&&text.Length<=80&&text.IndexOfAny(['\n','\r','\0'])<0;
    if(source.Kind!="enemy"||!Valid(source.Name)||!Valid(source.Id))Fail("请填写有效的敌人名称和编号，最多 80 字。");
    if(source.Nodes.Count>512||source.Links.Count>1024||source.Tracks.Count!=0||source.Groups.Count!=0)
      Fail("敌人图最多 512 个节点、1,024 条连线。执行链从敌人事件开始，复用计算请使用公式组。");
    if(Bad())return r;
    bool authored=source.Nodes.Any(n=>n.Type==EnemyActions.Move);
    if(source.Enemy!=null){
      try{source=EnemyLayout.Effective(source);}
      catch(InvalidDataException ex){Fail(ex.Message);return r;}
    }
    var d=ParameterGraph.Resolve(NodeMute.Effective(source),issues);
    var enabled=d.Nodes.Select(n=>n.Id).ToHashSet();
    foreach(var edge in source.Links.Where(l=>l.To.Port=="after"&&!enabled.Contains(l.To.Node))){
      if(source.Nodes.Any(n=>n.Id==edge.To.Node&&n.Type==EnemyActions.Move&&!n.Muted))
       issues.Add(new("enemy.muted",IssueLevel.Warning,"前置招式或依赖已禁用，此连段不会改为独立起手。",edge.To.Node,"after"));
    }
    var raw=Blueprint.CheckRaw(d);
    issues.AddRange(raw.Where(i=>i.Code!="input.missing"));
    if(Bad())return r;
    var definitions=d.Nodes.Where(n=>n.Type is "enemyProfile" or "sceneMain" or EnemyActions.Overlay).ToList();
    bool scene=d.Nodes.Any(n=>n.Type=="sceneMain");
    bool overlay=d.Nodes.Any(n=>n.Type==EnemyActions.Overlay);
    if(definitions.Count!=1)Fail("请选择一个定义入口。「敌人定义」「遭遇主目标」「独立行动方案」只能保留一个。",definitions.LastOrDefault()?.Id);
    foreach(var n in d.Nodes){
      if(!scene&&SceneGraph.Parts.ContainsKey(n.Type))Fail("此节点需要「遭遇主目标」。单体阶段不能混用遭遇的对象声明和时钟。",n.Id);
      if(overlay&&Parts.ContainsKey(n.Type)&&(!EnemyActions.Has(n.Type)&&n.Type is not ("enemyRead" or "enemyCounter")||n.Type==EnemyActions.Watch))
        Fail("独立行动方案只覆盖出招。需要改变阶段、响应事件或使用遭遇成员时，请改用敌人定义或遭遇主目标。",n.Id);
      if(scene&&Parts.ContainsKey(n.Type)&&!EnemyActions.Has(n.Type)&&!SceneGraph.Parts.ContainsKey(n.Type)&&n.Type is not ("enemyRequire" or "enemyCounter" or "enemySet" or "enemyAdd"))
        Fail("该操作属于单体阶段。请选择支持对象引用的遭遇节点。",n.Id);
      if((!Allows(n.Type)&&!MenuCatalog.IsNode(n.Type))||n.Unit=="text")Fail("敌人阶段不支持此节点或数据类型。",n.Id);
      if(!Valid(n.Id)||n.Overrides==null)Fail("节点编号或参数无效。",n.Id);
      if(n.Type=="formulaGroup"&&FormulaOps.Problem(n.Formula) is {} problem)Fail(problem,n.Id);
    }
    var nodes=d.Nodes.ToDictionary(n=>n.Id);
    var incoming=d.Links.ToLookup(l=>(l.To.Node,l.To.Port),l=>l.From);
    var next=d.Links.Where(l=>l.From.Port=="then").ToLookup(l=>l.From.Node,l=>nodes[l.To.Node]);
    var used=new HashSet<string>();
    foreach(var n in d.Nodes)
      if(incoming[(n.Id,"in")].Skip(1).Any())Fail("每个阶段动作只接受一个执行入口。不同入口请复制动作。",n.Id,"in");
    if(Bad())return r;
    var roots=d.Nodes.Where(n=>Entry(n.Type)).ToList();
    if(roots.Count>64)Fail("最多允许 64 个敌人事件入口。");
    int actions=0,spawns=0,budget=4096;
    bool waves=false;
    var events=new Arr();
    var profile=definitions[0];
    used.Add(profile.Id);
    if(scene)foreach(var n in d.Nodes.Where(n=>SceneGraph.Definition(n.Type)))used.Add(n.Id);
    var chains=new List<(BlueprintNode root,List<BlueprintNode> chain)>();
    foreach(var root in roots){
      used.Add(root.Id);
      var chain=new List<BlueprintNode>();
      var last=root;
      while(next[last.Id].FirstOrDefault() is {} cmd){
        if(!used.Add(cmd.Id)){Fail("阶段动作重复执行或形成循环。",cmd.Id);break;}
        if(cmd.Type=="enemySpawn")waves=true;
        if(cmd.Type=="enemyReinforce"&&++spawns>4)Fail("每个首领最多可预留 4 个增援位置。",cmd.Id);
        if(++actions>256){Fail("阶段动作超过 256 个。",cmd.Id);break;}
        chain.Add(cmd);last=cmd;
      }
      if(chain.Count>0)chains.Add((root,chain));
      else issues.Add(new("enemy.empty",IssueLevel.Warning,"未连接动作，此事件不会触发。",root.Id,"then"));
    }
    if(waves&&spawns>0)Fail("同一首领不能混用一次性增援和循环增援。");
    foreach(var n in d.Nodes.Where(x=>used.Contains(x.Id)&&(Counter(x.Type)||x.Type=="enemySpawn")))
      if(!Valid(n.Key))Fail("请设置有效的计数器编号或增援标签。",n.Id);
    foreach(var n in d.Nodes.Where(n=>n.Type==EnemyActions.Move&&incoming.Contains((n.Id,"actor"))))used.Add(n.Id);
    var pending=new Queue<string>(used);
    var deps=d.Links.ToLookup(l=>l.To.Node,l=>l.From.Node);
    while(pending.TryDequeue(out var id))
      foreach(var parent in deps[id])if(used.Add(parent))pending.Enqueue(parent);
    foreach(var issue in raw.Where(i=>i.Code=="input.missing"&&used.Contains(i.NodeId)))issues.Add(issue);
    foreach(var n in d.Nodes.Where(n=>!used.Contains(n.Id)&&n.Type!="constant"))
      issues.Add(new("enemy.draft",IssueLevel.Warning,"未接入敌人事件或定义，保留为草稿。",n.Id));
    if(Bad())return r;

    Obj Literal(double v)=>new(){["op"]="literal",["value"]=v};
    double? Fixed(Obj v)=>v["op"].Str()=="literal"?v["value"].D():null;
    Obj MathNode(string op,Func<string,Obj> read){
      if(!MathTypes.Contains(op))throw new InvalidDataException("此阶段暂不支持公式组中的「"+Blueprint.Title(op)+"」。");
      var a=read("a");var b=read("b");
      if(Fixed(a) is double x&&Fixed(b) is double y){
        var val=FormulaOps.Calculate(op,k=>k=="a"?x:y);
        if(val==null||!double.IsFinite(val.Value))throw new InvalidDataException("运算结果超出范围。");
        return Literal(val.Value);
      }
      return new(){["op"]=op switch{"le"=>"lte","ge"=>"gte","ne"=>"neq",_=>op},["a"]=a,["b"]=b};
    }
    var encounter=scene?new SceneCompiler(d,r):null;
    int depth=0;
    bool actionInput=false,strategyInput=false;
    Obj Sensor(string port){
      var obj=new Obj{["op"]=port};
      if(scene&&!actionInput&&port is not ("frame" or "stage")){
        if(!encounter.HasSubject)throw new InvalidDataException("读取交战状态需要指定对象的事件，或接在候选招式的选招条件中。");
        if(port is "hp" or "maxHP" or "shield")obj["ref"]="self";
      }
      return obj;
    }
    Obj Input(BlueprintNode n,string port,double fallback){
      void Step(){
        if(--budget<0)throw new InvalidDataException("展开后的敌人数值表达式超过 4,096 项。");
      }
      Step();
      var link=incoming[(n.Id,port)].FirstOrDefault();
      if(link==null)return r.Mark(Literal(fallback),n.Id,port);
      var v=nodes[link.Node];
      if(++depth>32)throw new InvalidDataException("单次计算的连线深度不能超过 32。");
      bool oldStrategyInput=strategyInput;
      if(actionInput&&n.Type==EnemyActions.Strategy&&port=="filter")strategyInput=true;
      try{
        Obj Number(BlueprintNode p,double x)=>Literal(p.Unit=="percent"?x/100:x);
        Obj value=v.Type switch{
          "input" or "constant"=>Number(v,v.Value),
          "menuValue"=>Literal(MenuCatalog.Selected(v)??throw new InvalidDataException("无效的菜单值。")),
          "menuSelect"=>Literal(MenuCatalog.Calculate(v,k=>Fixed(Input(v,k,0)),k=>incoming.Contains((v.Id,k)))??throw new InvalidDataException("菜单选择必须在编译时确定。")),
          EnemyActions.Sense=>Sensor(link.Port),
          EnemyActions.History when strategyInput=>new Obj{["op"]=link.Port},
          EnemyActions.History=>throw new InvalidDataException("读取选招记忆只能连接「候选策略」的策略条件，可经过比较节点。"),
          _ when actionInput&&SceneGraph.IsReader(v.Type)=>throw new InvalidDataException("选招时请使用「读取交战状态」或「读取计数器」。"),
          _ when scene&&SceneGraph.IsReader(v.Type)=>encounter.Read(v,link.Port,Param),
          "enemyRead"=>new Obj{["op"]=link.Port},
          "enemyCounter" when Valid(v.Key)=>new Obj{["op"]="counter",["key"]=v.Key},
          "enemyCounter"=>throw new InvalidDataException("读取计数器需要有效的编号。"),
          "formulaGroup"=>FormulaOps.Expand<Obj>(v,(p,x)=>{
            Step();return p.Type=="input"&&p.Exposed&&incoming.Contains((v.Id,"arg."+p.Id))
              ?Input(v,"arg."+p.Id,x):Number(p,x);
          },(op,read)=>{Step();return MathNode(op,read);},link.Port,
            (_,_)=>throw new InvalidDataException("敌人图中的公式组不能使用菜单。")),
          _=>MathNode(v.Type,k=>Input(v,k,0))
        };
        return r.Mark(value,v.Id,link.Port);
      }finally{strategyInput=oldStrategyInput;depth--;}
    }
    Obj Param(BlueprintNode n,ParameterField f){
      var val=Input(n,f.Id,f.Get());
      if(Fixed(val) is double x&&(x<f.Min||x>f.Max||!double.IsFinite(x)||f.Integer&&x!=Math.Truncate(x)))
        Fail(f.Label+" 需要"+(f.Integer?"整数":"数值")+"，范围 "+f.Min+" 至 "+f.Max+"。",n.Id,f.Id);
      return val;
    }
    double Static(BlueprintNode n){
      var val=Param(n,Parameters(n).Single());
      if(Fixed(val) is double x)return x;
      Fail("生命值上限、触发血线和战斗帧需要在编译时确定。请连接常量或纯数值公式。",n.Id,"value");
      return 0;
    }
    actionInput=true;
    var behaviors=EnemyActions.Compile(d,r,used,Param,Input);
    actionInput=false;
    if(Bad())return r;
    if(overlay&&behaviors.Count==0&&!authored){Fail("请至少接入一招，或使用「从当前敌人复制行动」。",profile.Id);return r;}
    bool disabled=behaviors.Count==0&&authored&&!d.Nodes.Any(n=>n.Type==EnemyActions.Move);
    if(behaviors.Count==0&&overlay&&!disabled){Fail("行动方案没有接入主体的候选招式。",profile.Id);return r;}
    if(disabled)issues.Add(new("enemy.muted",IssueLevel.Warning,"全部招式已禁用，本次不会自动出招。",profile.Id));
    void Attach(){
      if(r.Spec!=null&&(behaviors.Count>0||disabled))r.Spec["behaviors"]=behaviors;
    }
    if(overlay){
      r.Spec=r.Mark(new Obj{["version"]=1,["id"]=d.Id,["name"]=d.Name,["overlay"]=true,["behaviors"]=behaviors},profile.Id);
      return r;
    }
    if(scene){
      encounter.Compile(profile,chains,Param,Input);Attach();return r;
    }
    var current=profile;
    try{
      double hp=Static(profile);
      foreach(var (root,chain) in chains){
        current=root;
        var flow=new Arr();
        var ev=new Obj{["node"]=root.Id,["on"]=Parts[root.Type].Op,["actions"]=flow};
        EnemyActions.ConfigureEvent(d,root,ev,Param);
        if(FormEntry(root.Type)){
          foreach(var f in Parameters(root)){
            var input=Param(root,f);
            if(Fixed(input) is double number)ev[f.Id=="value"?"at":f.Id]=(int)number;
            else Fail("形态、首次触发与间隔帧需要编译时确定，请连接常量或纯数值公式。",root.Id,f.Id);
          }
          if(Tag(root.Type)&&!string.IsNullOrWhiteSpace(root.Key)){
             if(!Valid(root.Key))Fail("请检查增援标签。",root.Id);
             ev["tag"]=root.Key;
          }
        }
        if(root.Type=="enemyFrame")ev["at"]=Static(root);
        if(root.Type=="enemyCross"){
          var fraction=Static(root);
          if(!Bad()&&fraction is <=0 or >=1)Fail("血线必须高于 0 且低于 1，例如 0.5 代表 50%。",root.Id,"value");
          ev["at"]=fraction*100;
        }
        foreach(var n in chain){
          current=n;
          var a=new Obj{["node"]=n.Id,["op"]=Parts[n.Type].Op};
          if(n.Type is "enemySet" or "enemyAdd" or "enemySpawn")a["key"]=n.Key;
          if(n.Type is "enemyStage" or "enemyReinforce" or "enemyForm" or "enemySpawn" or "enemyPermit" or "enemyStrike" or "enemySplit" or "enemyControl"){
            if(!Valid(n.Name))Fail("请填写有效名称。",n.Id);
            a["name"]=n.Name;
          }
          foreach(var f in Parameters(n))a[f.Id]=Param(n,f);
          if(n.Type=="enemyRequire")a["value"]=Input(n,"value",0);
          flow.Add(r.Mark(a,n.Id,"in"));
        }
        events.Add(r.Mark(ev,root.Id,"then"));
      }
      if(!Bad())r.Spec=r.Mark(new Obj{["version"]=1,["id"]=d.Id,["name"]=d.Name,["hp"]=hp,["events"]=events},profile.Id);
      Attach();
    }catch(InvalidDataException e){Fail(e.Message,current.Id);}
    return r;
  }
}
