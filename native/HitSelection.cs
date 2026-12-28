namespace Rotation;

partial class MainWin {
 // Stable role ID, displayed source and original target identity survive
 // party reordering, translated labels and the reuse of enemy slots.
 sealed record HitSelection(string ActorId="",string Skill="",string Reaction="",int? Target=null,
                            string Element="",bool? Critical=null,string Query=""){
   internal static readonly HitSelection All=new();
   internal const string None="无反应";
   internal static string ReactionName(string s)=>string.IsNullOrWhiteSpace(s)||s is "-" or "—" or "无"?None:s;
   internal bool Valid=>new[]{ActorId,Skill,Reaction,Element,Query}.All(x=>x!=null&&x.Length<=256&&!x.Any(char.IsControl))
      &&Target is null or >=0;
   internal int Count=>(ActorId==""?0:1)+(Skill==""?0:1)+(Reaction==""?0:1)+(Target.HasValue?1:0)+
      (Element==""?0:1)+(Critical.HasValue?1:0)+(Query==""?0:1);
   internal bool Matches(string id,string who,string skill,string reaction,int target,string element,bool crit)=>
     (ActorId==""||ActorId==id)&&(Target==null||Target==target)&&(Skill==""||Skill==skill)&&
     (Reaction==""||ReactionName(reaction)==Reaction)&&(Element==""||Element==element)&&
     (Critical==null||Critical==crit)&&(Query==""||(who+skill+element+reaction).Contains(Query,StringComparison.OrdinalIgnoreCase));
   internal bool Matches(Hit h,string[] ids)=>Matches(h.Actor>=0&&h.Actor<ids.Length?ids[h.Actor]:"",h.Who,h.Skill,h.Reaction,h.Target,h.Element,h.Crit);
   internal IEnumerable<string> Labels(Func<string,string> actor){
     if(ActorId!="")yield return actor(ActorId);
     if(Skill!="")yield return Skill;
     if(Reaction!="")yield return Reaction;
     if(Target!=null)yield return "目标 "+Target;
     if(Element!="")yield return Element;
     if(Critical.HasValue)yield return Critical.Value?"暴击":"未暴击";
     if(Query!="")yield return "含「"+Query+"」";
   }
   internal static readonly WorkArg[] Fields=[
     WorkString("actorId","角色固定编号",256),WorkString("skill","完整伤害来源",256),
     WorkString("reaction","反应全名或无反应",256),WorkInt("target","原始目标编号",0,int.MaxValue),
     WorkString("element","元素",256),WorkBool("critical","暴击"),WorkString("query","关键字",256)];
   internal static HitSelection Parse(Obj p){
     WorkCheck(p,Fields);
     return new(McpText(p,"actorId"),McpText(p,"skill"),McpText(p,"reaction"),p["target"]==null?null:p["target"].I(),
       McpText(p,"element"),McpOptionalFlag(p,"critical"),LogQuery(McpText(p,"query")));
   }
   internal Obj Describe(bool query=false){
     var info=new Obj();
     if(ActorId!="")info["actorId"]=ActorId;
     if(Skill!="")info["skill"]=Skill;
     if(Reaction!="")info["reaction"]=Reaction;
     if(Target is int n)info["target"]=n;
     if(Element!="")info["element"]=Element;
     if(Critical.HasValue)info["critical"]=Critical.Value;
     if(query&&Query!="")info["query"]=Query;
     return info;
   }
 }
 sealed record HitBookmark(string Name,HitSelection Conditions,ColumnPrefs[] Columns);
 string[] hitActorIds=[];
 string HitActorTitle(string id){
   int i=Array.IndexOf(hitActorIds,id);
   return i<0||i>=chart.Names.Length?"未入队 · "+id:chart.Names[i];
 }
 string HitTargetTitle(int n){
   var data=result?["enemyInstances"]?[n.ToString(CultureInfo.InvariantCulture)];
   string name=data?["name"].Str();
   if(string.IsNullOrWhiteSpace(name))name=data?["role"].Str();
   return (string.IsNullOrWhiteSpace(name)?"目标":name)+" #"+n;
 }
 HitLens mainHitLens;
 HitLens ViewLens(Area area)=>TablesFor(area).Select(v=>v.Lens).FirstOrDefault(x=>x!=null);
 static bool ValidHitBookmark(HitBookmark entry)=>entry?.Name is {Length:>0 and <=40} s&&s==CleanTabName(s,"")
   &&entry.Conditions?.Valid==true&&(entry.Columns==null||entry.Columns.Length<=64&&entry.Columns.All(c=>c!=null&&double.IsFinite(c.Width)));
}
