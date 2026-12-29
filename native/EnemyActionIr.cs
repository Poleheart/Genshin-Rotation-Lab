namespace Rotation;

static partial class EnemyActions {
 // A watch for one move uses its stable id, never the translated node name.
 internal static void ConfigureEvent(BlueprintDoc d,BlueprintNode n,Obj ev,
                  Func<BlueprintNode,ParameterField,Obj> param){
  if(n.Type!=Watch)return;
  var at=param(n,Fields(n).Single());
  if(at?["op"].Str()!="literal"||!Fields(n)[0].Accepts(at["value"].D()))
    throw new InvalidDataException("招式事件必须在编译时确定触发时机。");
  ev["on"]=Events[(int)at["value"].D()];
  var filter=d.Links.FirstOrDefault(l=>l.To.Node==n.Id&&l.To.Port=="move");
  if(filter!=null)ev["move"]=filter.From.Node;
 }

 internal static Arr Compile(BlueprintDoc d,IrResult r,HashSet<string> used,
   Func<BlueprintNode,ParameterField,Obj> param,Func<BlueprintNode,string,double,Obj> input){
  var nodes=d.Nodes.ToDictionary(n=>n.Id);
  var incoming=d.Links.ToLookup(l=>(l.To.Node,l.To.Port),l=>l.From);
  var target=d.Nodes.Where(n=>SceneGraph.Unit(n.Type)).OrderBy(n=>n.Type=="sceneMain"?0:1).ToList();
  BlueprintNode Source(BlueprintNode n,string port)=>incoming[(n.Id,port)].FirstOrDefault() is {} src?nodes[src.Node]:null;
  var actors=new Arr();var taken=new HashSet<int>();int budget=2048;
  void Error(BlueprintNode n,string label,string port=null)=>r.Issues.Add(new("enemy.action",IssueLevel.Error,label,n.Id,port));
  void Warn(BlueprintNode n,string label,string port=null)=>r.Issues.Add(new("enemy.action.note",IssueLevel.Warning,label,n.Id,port));
  void Display(BlueprintNode n,Obj dst){
   if(string.IsNullOrWhiteSpace(n.Name)||n.Name.Length>80||n.Name.IndexOfAny(['\r','\n','\0'])>=0)
    Error(n,"名称应为 1 到 80 字符的单行文字。");
   dst["name"]=n.Name;
  }
  void Read(BlueprintNode n,Obj dst,bool field=false){
   if(n==null)throw new InvalidDataException("招式定义未连接完整。");
   foreach(var f in Fields(n)){
    if(field&&f.Id=="poise"||f.Id=="slot"&&Source(n,"member")!=null)continue;
    var expr=param(n,f);
    if(expr["op"].Str()!="literal"){
     Error(n,f.Label+" 在编译时确定，请使用常量、公开输入或纯数值公式。运行时读数可接到候选招式的「选招条件」。",f.Id);continue;
    }
    double x=expr["value"].D();
    if(!f.Accepts(x))continue; // Param already emitted a socket diagnostic.
    // Preserve old programs when the optional controls are disabled.
    if(x==0&&f.Id is ("reactive" or "auraICD" or "reactionBase" or "freezeFrames" or "retarget" or "tauntRange" or "confirmFirst" or "debtPct" or "bleedFrames" or "debtMulti" or "leap"))continue;
    if(field&&f.Id is ("debtPct" or "bleedFrames" or "debtMulti")){
     Warn(n,"生命之契、流失和有契倍率仅用于直接招式，这一项在区域脉冲中无效。",f.Id);
     continue;
    }
    J item;
    if(f.Flag)item=x==1;
    else if(f.Keys!=null)item=f.Keys[(int)x];
    else if(f.Integer)item=(int)x;
    else item=x;
    dst[f.Id]=r.Mark(item,n.Id,f.Id);
   }
   if(n.Type==Tempo&&dst["confirmFirst"].Yes()&&dst["hits"].I()==1)
    Warn(n,"只有一段攻击，首段命中才追击不会改变收招。","confirmFirst");
   if(n.Type==Impact){
    if(dst["debtPct"].D()==0&&dst["bleedFrames"].I()>0)
     Error(n,"流失间隔需要本次攻击施加生命之契。请填写生命之契百分比或将流失间隔设为 0。","bleedFrames");
    if(dst["aura"].D()>0&&dst["element"].Str() is ("physical" or "anemo" or "geo")){
     if(!field&&dst["element"].Str()=="physical"&&d.Nodes.Any(x=>x.Type==Overlay))
      Warn(n,"物理伤害不能直接附着。仅当原敌人机制将本次伤害转换为火、水、雷、冰或草元素时，附着与反应设置才会生效。","aura");
     else Warn(n,"该元素不能直接附着到队员。附着与反应设置不会生效。","aura");
    }
    if(dst["aura"].D()<=0&&(dst["reactive"].Yes()||dst["auraICD"].I()>0))
     Warn(n,"附着量为 0，受击反应和附着间隔不会生效。","aura");
    if(!dst["reactive"].Yes()&&(dst["reactionBase"].D()>0||dst["freezeFrames"].I()>0))
     Warn(n,"需要先启用受击反应，剧变基数与冻结帧数才会生效。","reactive");
   }
  }
  // Each consumer gets its own sorted override table. Never mutate a shared
  // damage definition, even if one node feeds several moves and a field.
  void ResolveImpact(BlueprintNode consumer,Obj dst,bool field=false){
   var impact=Source(consumer,"impact");
   HashSet<string> seen=[];
   SortedDictionary<int,Obj> parts=[];
   while(impact?.Type==HitPower){
    if(field){Error(impact,"指定段倍率只用于直接招式。区域脉冲请连接原始敌方伤害。","impact");return;}
    if(!seen.Add(impact.Id)){Error(impact,"分段倍率不能形成环，请接回敌方伤害。","impact");return;}
    var item=new Obj();Read(impact,item);
    int part=item["part"].I();
    if(part>dst["hits"].I())
     Error(impact,$"段号 {part} 超过「{consumer.Name}」的 {dst["hits"]} 段。请先调整出招时间的段数。","part");
    else if(!parts.TryAdd(part,r.Mark(item,impact.Id,"impact")))
     Error(impact,$"第 {part} 段已有倍率，请修改段号或禁用其中一个节点。","part");
    impact=Source(impact,"impact");
   }
   if(impact?.Type!=Impact){Error(consumer,"缺少敌方伤害，请连接该招的伤害来源。","impact");return;}
   Read(impact,dst,field);
   if(parts.Count>0)dst["partPowers"]=new Arr(parts.Values.Cast<J>().ToArray());
  }
  Obj HazardDef(BlueprintNode n){
   var def=new Obj(); Display(n,def);Read(n,def);ResolveImpact(n,def,true);
   if(def["interval"].I()*def["count"].I()>10800)Error(n,"区域总时长不能超过 10,800 帧。","count");
   return r.Mark(def,n.Id,"field");
  }
  int Tokens(J x)=>1+(x?["a"]==null?0:Tokens(x["a"]))+(x?["b"]==null?0:Tokens(x["b"]));
  foreach(var actor in d.Nodes.Where(n=>n.Type==Actor&&used.Contains(n.Id))){
   var current=actor;
   try{
    var patrol=Source(actor,"patrol");
    var a=new Obj{["node"]=actor.Id};
    Display(actor,a);Read(actor,a);Read(patrol,a);
    if(Source(actor,"member") is {} member){
     int i=target.FindIndex(n=>member.Type=="scenePick"?n.Key==member.Key:n.Id==member.Id);
     if(i<0)Error(actor,"请连接遭遇中已声明的成员，不能用事件中的临时对象。","member");
     else a["slot"]=r.Mark(J.Parse((i+1).ToString()),actor.Id,"member");
    }
    int slot=a["slot"].I();
    if(!taken.Add(slot))Error(actor,"这个成员编号已有行动主体。要增加招式，请将同一个主体接到多个候选招式。","slot");
    if(target.Count>0&&slot>target.Count)Error(actor,"成员编号超过本遭遇声明的对象数。","slot");
    if(target.Count==0&&d.Enemy?.Environment is {} settings&&d.Nodes.Any(n=>n.Type=="enemyProfile")&&slot>settings["targets"].I(1))
      Error(actor,"成员编号超过目标设置中的首领数量。","slot");
    if(a["near"].D()>a["far"].D())Error(patrol,"保持距离下限不能大于上限。","near");
    if(a["far"].D()>a["sight"].D())Error(patrol,"警戒距离不能小于保持距离上限。","sight");
    if(Source(actor,"defeat") is {} end)a["defeat"]=HazardDef(end);
    var list=new Arr();a["moves"]=list;
    foreach(var n in d.Nodes.Where(n=>n.Type==Move&&Source(n,"actor")==actor)){
     current=n;
     var t=Source(n,"tempo");var g=Source(n,"geometry");var rule=Source(n,"schedule");
     var m=new Obj{["node"]=n.Id};Display(n,m);
     Read(rule,m);Read(t,m);Read(g,m);ResolveImpact(n,m);
     if(Source(n,"after") is {} follow){
      var prior=Source(follow,"move");
      if(prior==null||prior.Type!=Move)Error(follow,"请接入前置招式。","move");
      else if(Source(prior,"actor")!=actor)Error(follow,"前置招式与后续招式必须来自同一个行动主体。","move");
      else{
       var visited=new HashSet<string>{n.Id};
       for(var p=prior;p!=null;){
        if(!visited.Add(p.Id)){Error(follow,"衔接关系不能形成环。请至少保留一招独立起手。","move");break;}
        p=Source(p,"after") is {} prev?Source(prev,"move"):null;
       }
       Read(follow,m); m["after"]=r.Mark((J)prior.Id,follow.Id,"move");
      }
     }
     if(Source(n,"when")!=null){
      var condition=input(n,"when",0);
      if((budget-=Tokens(condition))<0)Error(n,"行动条件总计超过 2,048 项，请减少嵌套。","when");
      m["when"]=condition;
      if(condition["op"].Str()=="literal"&&condition["value"].D()==0)Warn(n,"选招条件恒为假，该招不会出手。","when");
     }
     string shape=m["shape"].Str();
     if(Source(n,"field") is {} h){
      m["field"]=HazardDef(h);
      if(shape is not ("circle" or "site"))Error(n,"留场区域需要自身圆形或锁定落点。","field");
     }
     if(m["leap"].Yes()&&shape!="site")Error(g,"跃至落点只适用于锁定落点形状。","leap");
     if(m["ram"].Yes()&&shape!="charge")Error(g,"成员碰撞只能由突进触发。","ram");
     if(m["ram"].Yes()&&target.Count>0&&!d.Nodes.Any(x=>x.Type=="sceneLink"))Warn(g,"此遭遇尚未声明碰撞关系。","ram");
     if(shape is "shot" or "charge" or "box" or "sweep" or "ring"&&m["width"].D()<=0)
       Error(g,"这种形状的宽度必须大于 0。","width");
     if(shape is "fan" or "sweep"&&m["angle"].D()<=0)Error(g,"扇形与扫射的张角必须大于 0。","angle");
     if(m["min"].D()>m["max"].D())Error(rule,"起手最远距离小于最短距离。","max");
     if(m["min"].D()>a["sight"].D())Warn(rule,"起手最短距离超过警戒距离，自主模式不会选择此招。","min");
     if(m["gate"].Str()=="weak"&&a["stopOnBreak"].Yes())Warn(rule,"主体在机制解除后停手，预设敌人无法在虚弱时选用这一招。","gate");
     if(m["lock"].I()>m["windup"].I())Error(t,"锁定帧不能超过前摇帧。","lock");
     if(m["hits"].I()>1&&m["gap"].I()<m["active"].I())Error(t,"连击的段间隔不能短于有效帧。","gap");
     int span=m["windup"].I()+m["active"].I()+(m["hits"].I()-1)*m["gap"].I()+m["recovery"].I();
     if(span>10800)Error(t,"出招总长不能超过 10,800 帧。","recovery");
     if(m["every"].I()>0&&m["every"].I()<span)Error(rule,$"固定轴周期应至少为 {span} 帧。填 0 只执行一次。","every");
     list.Add(r.Mark(m,n.Id,"move"));
    }
    if(list.Count>24)Error(actor,"同一主体最多有 24 个候选招式。","actor");
    if(list.Count>0)actors.Add(r.Mark(a,actor.Id,"actor"));
   }catch(InvalidDataException ex){Error(current,ex.Message);}
  }
  if(actors.Count>MaxActors)Error(d.Nodes.Last(n=>n.Type==Actor),$"每张图最多设置 {MaxActors} 个行动主体。","slot");
  return actors;
 }
}
