namespace Rotation;

partial class MainWin {
 J InspectWorkPlan(Obj args){
  if(!args.ContainsKey("changeId")&&!args.ContainsKey("digest")&&!args.ContainsKey("sessionId"))return plan;
  return WorkPending(RequireWork(args),args).After;
 }
 static Obj SafeWorkPlan(J p){
  var safe=new Obj();
  foreach(var (key,value) in p.Pairs())if(McpPlanFields.Contains(key))safe[key]=value.Copy();
  return safe;
 }
 Obj InspectWorkbench(Obj args){
  var p=InspectWorkPlan(args);var section=McpText(args,"section");
  string query=McpText(args,"query").Trim();
  int offset=McpBounded(args,"offset",0,0,int.MaxValue),limit=McpBounded(args,"limit",25,1,100);
  var result=McpObj(("section",section),("documentId",WorkDocument),("revision",planRevision),("preview",p!=plan));
  if(section=="runtime"){result["runtime"]=RuntimeHealth.Latest?.Describe();return result;}
  if(section=="plan"){result["plan"]=SafeWorkPlan(p);return result;}
  IEnumerable<Obj> entries=section switch{
   "actions"=>WorkActionInfo(p,McpReadInt(args,"slot",0)),
   "characters"=>db["people"].AsArray().Select(c=>McpObj(("id",c["id"].Str()),("name",c["name"].Str()),("element",c["el"].Str()),
     ("weaponType",c["type"].Str()),("region",c["info"].At(1).Str()),("star",c["info"].At(0).I()),("category",c["kind"].Str()),("alias",c["alias"].Str()))),
   "weapons" or "sets"=>WorkGearCatalog(p,section=="weapons",args.ContainsKey("slot")?McpReadInt(args,"slot"):-1),
   "parts"=>db["parts"].AsArray().Select((part,i)=>McpObj(("id",i),("name",part.Str()),("mains",db["mains"][i].Copy()),("subStats",db["subKeys"].Copy()))),
   "stats"=>db["stats"].Pairs().Select(k=>McpObj(("id",k.Key),("name",k.Value.Str()),("maximumMain",db["maxMain"][k.Key].Copy()))),
   "monsters"=>db["monsters"].AsArray().Select((m,i)=>McpObj(("id",i),("name",m["name"].Str()),("category",m["family"].Str()),("phase",m["phase"].Str()),
     ("difficulties",McpStrings(m["modes"].Pairs().Select(x=>x.Key))),("targets",m["targets"].Copy()))),
   "encounters"=>EnemyBook.Options.Select(x=>McpObj(("id",x["program"]["id"].Str()),("name",x["program"]["name"].Str()),("revision",x["revision"].I()),("scene",x["program"]["scene"]!=null),("overlay",x["program"]["overlay"].Yes()),("hasActions",x["program"]["behaviors"]!=null))),
   "templates"=>db["presets"].AsArray().Select((t,i)=>McpObj(("id",i),("name",t["title"].Str()),("team",McpStrings(t["team"].AsArray().Select(m=>m["id"].Str()))),
     ("duration",t["duration"].D()),("steps",t["steps"].AsArray().Count))),
   _=>throw new McpException("invalid_argument","不支持的查询分类")
  };
  var all=entries.Where(x=>query.Length==0||(x["id"].Str()+" "+x["name"].Str()+" "+x["category"].Str()+" "+x["alias"].Str()+" "+x["region"].Str()+" "+x["element"].Str()).Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
  var rows=all.Skip(offset).Take(limit).ToArray();result["items"]=McpArr(rows);result["total"]=all.Count;
  result["nextOffset"]=McpNextOffset(offset,rows.Length,all.Count);
  return result;
 }
 IEnumerable<Obj> WorkGearCatalog(J p,bool weapon,int slot){
  string kind=weapon?"weapon":"set";
  string filter=weapon&&slot>=0?WorkActor(WorkMember(p,slot))["type"].Str():null;
  foreach(var gear in GearMods.Items.Where(x=>x.Enabled&&x.Graph.Kind==kind&&(filter==null||x.Gear.Type==filter)))
  {
   var row=McpObj(("id",gear.Gear.Id),("name",gear.Graph.Name),("category","自定义"),("weaponType",gear.Gear.Type),("star",gear.Gear.Star),("revision",gear.Gear.Revision));
   if(!weapon){row["minStar"]=gear.Gear.MinStar;row["circletOnly"]=gear.Gear.CircletOnly;}
   yield return row;
  }
  foreach(var (key,v) in db[weapon?"weapons":"sets"].Pairs()){
   if(weapon&&filter!=null&&v["type"].Str()!=filter)continue;
   if(weapon)yield return McpObj(("id",key),("name",v["name"].Str()),("weaponType",v["type"].Str()),("star",v["star"].I()));
   else{
    var stars=db["setStars"]?[key]?.AsArray();
    bool single=EarlySets.Crown(key);
    yield return McpObj(("id",key),("name",v.Str()),("circletOnly",single),("minStar",stars?.First().I()??1),
      ("star",stars?.Last().I()??5),("pieceOptions",single?new Arr(1):new Arr(2,4)));
   }
  }
 }
 IEnumerable<Obj> WorkActionInfo(J p,int slot){
  var member=p["team"].At(slot);WorkRequire(member!=null,"队员不存在");
  var card=WorkActor(member);
  foreach(var (key,value) in card["actions"].Pairs()){
   var hints=WorkStepHints(card,member,key);
   if(!WorkTimed(key))hints.AddRange(ActionArguments.Movement.Where(a=>!hints.Any(b=>b.Key==a.Key)));
   yield return McpObj(("id",key),("name",value.Str()),("shortcut",db["actions"][key]?[0].Str()),("actor",card["name"].Str()),
    ("available",!ActorLibrary.MissingAction(member["avatar"],key)),("maxTimes",WorkMaximum(key)),("unit",WorkTimed(key)?"帧":"次"),
    ("supportsDashAfter",member["id"].Str()=="nefer"&&key=="charge"),("hints",card["params"]?[key].Copy()),
    ("parameters",McpArr(hints.Select(a=>McpObj(("key",a.Key),("example",a.Sample),("description",a.Help),("min",a.Min),("max",a.Max),
     ("allowZero",a.AllowZero),("exclusive",a.Exclusive),("menuId",a.MenuId))))));
  }
 }
}
