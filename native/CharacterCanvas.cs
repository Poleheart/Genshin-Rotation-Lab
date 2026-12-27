namespace Rotation;

// The helper only lays out and wires ordinary graph documents. Runtime plans
// consist of the same compiler output as graphs authored in the editor.
sealed partial class SkillCanvas {
 internal BlueprintNode N(string type,string label,Action<BlueprintNode> configure=null)=>Node(type,label,0,0,configure);
 internal BlueprintNode Const(double n,string name=null)=>N("constant",name??Blueprint.Fmt(n),x=>x.Value=n);
 internal BlueprintNode Query(string type,string key="",string title=null)=>N("skillRead",title??ActorOps.Queries.GetValueOrDefault(type,type),x=>{x.Text=type;x.Key=key;});
 internal BlueprintNode Clock(string type,string key="")=>N("skillClock",StateTracks.Clocks[type],x=>{x.Text=type;x.Key=key;});
 // A single execution socket has one wire. Multiple independent responses
 // become an explicit sequence, keeping branch failures local to each one.
 internal void Respond(BlueprintNode origin,string output,BlueprintNode action){
   var previous=links.SingleOrDefault(l=>l.From.Node==origin.Id&&l.From.Port==output);
   if(previous==null){Wire(origin,action,"in",output);return;}
   var seq=N("skillSequence","依次触发");
   previous.From=new(seq.Id,"first");
   Wire(seq,action);Wire(origin,seq,"in",output);
 }
 internal BlueprintNode Get(string key)=>N("varGet",key,n=>n.Stack=key);
 internal BlueprintNode Entry(string name,string ev="start",int after=0,string variable="")=>N("skillEntry",name,n=>{n.Event=ev;n.Num=after;n.Stack=variable;});
 internal BlueprintNode Motion(int queue,Dictionary<string,int> cancel,bool speed=false,params string[] deny)=>
   N("skillMotion","排队与衔接",n=>n.Timing=new(){Queue=queue,Speed=speed,Cancel=cancel,Deny=[..deny]});
 internal void Data(BlueprintNode value,BlueprintNode target,string input="value")=>
    Wire(value,target,input,value.Type switch{"multiply"=>"product","add"=>"sum",_=>"value"});
 internal BlueprintNode Op(string type,BlueprintNode a,BlueprintNode b=null,string title=null){
   var node=N(type,title??Blueprint.Title(type));Data(a,node,"a");if(b!=null)Data(b,node,"b");return node;
 }
 internal BlueprintNode Choose(BlueprintNode predicate,BlueprintNode yes,BlueprintNode no,string title="按条件取值"){
   var n=N("select",title);Data(predicate,n,"test");Data(yes,n,"yes");Data(no,n,"no");return n;
 }
 internal BlueprintNode Test(BlueprintNode predicate,string title="条件成立",bool branch=false){
   var n=N(branch?"skillDecide":"skillTest",title);Data(predicate,n,"test");return n;
 }
 internal BlueprintNode Write(string key,BlueprintNode source){
   var n=N("skillWrite","写入 · "+key,x=>x.Stack=key);Data(source,n);return n;
 }
 internal BlueprintNode Change(string key,BlueprintNode delta){
   var n=N("skillAdd","增加 · "+key,x=>x.Stack=key);Data(delta,n);return n;
 }
 internal void Observe(string name,BlueprintNode source,BlueprintNode members=null,string label=null){
   var read=N("skillReadout",name,n=>n.Key=label??"");
   Data(source,read);
   if(members!=null)Wire(members,read,"objects","objects");
 }
 internal BlueprintNode Cmd(string type,string title,string key="",double fallback=0,BlueprintNode value=null,Action<BlueprintNode> configure=null){
   var n=N(type,title,x=>{x.Value=fallback;x.Key=key;configure?.Invoke(x);});
   if(value!=null)Data(value,n);return n;
 }
 internal BlueprintNode Timer(int frames,string title,BlueprintNode due,string scope="cast",string key=""){
   var node=N("skillDelay",title,n=>{n.Num=frames;n.Key=key;n.Text=scope;});Wire(node,due,"in","due");return node;
 }
 internal BlueprintNode Invoke(string id)=>N("skillGroup",Doc.Groups.First(g=>g.Id==id).Name,n=>n.Key=id);
 internal BlueprintNode Period(int every,bool alternate=false,string series="")=>N("skillPeriod",every==0?"按间隔序列":$"每 {every} 帧",n=>{n.Num=every;n.Overdrive=alternate;n.Text=series;});
 internal bool WorldCues {get;set;}
 internal SkillCanvas Cue(string id,string label,int frame,bool owner=true,string trackID="hits",string trackName="命中与出伤"){
   var g=Group(id,label);CallAt(id,label,frame,owner,trackID,trackName);return g;
 }
 internal void CallAt(string id,string label,int frame,bool owner=true,string trackID="hits",string trackName="命中与出伤"){
   var track=Doc.Tracks.FirstOrDefault(t=>t.Id==trackID);
   if(track==null){track=new(){Id=trackID,Kind=owner?(WorldCues?"worldCue":"ownerCue"):"cue",Name=trackName};Doc.Tracks.Add(track);}
   track.Events.Add(new(){Id="t_"+id+"_"+frame,Name=label,Group=id,Frame=frame});
 }
 internal BlueprintNode Launch(string label,BlueprintNode value,string tag,string element,LaunchOptions p,double width,
      double length=0,double y=0,int delay=0,BlueprintNode reaction=null,bool beam=false,BlueprintNode onHit=null){
   var area=N("skillRange",length>0?"矩形范围":"圆形范围",n=>{n.Text=length>0?"box":"circle";n.BoxW=width;n.BoxL=length;n.OffsetY=y;});
   var probe=N("skillProbe","判定目标");Wire(area,probe,"area","area");
   var damage=N("skillDamage",label,n=>{n.Element=element;n.HitTag=tag;n.Text=label;n.Beam=beam;n.Delay=delay;});Data(value,damage);
   var launch=N("skillLaunch",label,n=>n.Launch=p);Wire(probe,launch,"probe","probe");Wire(damage,launch,"damage","damage");
   if(reaction!=null)Data(reaction,launch,"reaction");if(onHit!=null)Wire(launch,onHit,"in","contact");
   return launch;
 }
 internal BlueprintDoc Layout(){
   void Arrange(List<BlueprintNode> ns,List<BlueprintLink> ls){
     var supply=ls.ToLookup(l=>l.To.Node,l=>l.From.Node);
     var uses=ls.ToLookup(l=>l.From.Node,l=>l.To.Node);
     var levels=new Dictionary<string,int>();
     int Level(string k){
       if(levels.TryGetValue(k,out int v))return v;
       // Reference links can point upstream. A temporary level breaks
       // layout recursion without changing execution or validation.
       levels[k]=0;
       return levels[k]=supply[k].Select(Level).DefaultIfEmpty(-1).Max()+1;
     }
     var left=ns.ToDictionary(x=>x.Id);
     var top=32d;
     var vars=ns.Where(n=>n.Type=="skillVar").ToArray();
     for(int i=0;i<vars.Length;i++){var v=vars[i];left.Remove(v.Id);v.X=30+Math.Max(247,Blueprint.NodeW+32)*(i%4);v.Y=top+82*(i/4);}
     top+=(int)Math.Ceiling(vars.Length/4d)*82;
     foreach(var root in ns.OrderByDescending(n=>n.Type is "skillEntry" or "skillMotion").ThenBy(n=>n.Type=="skillReadout")){
       if(!left.ContainsKey(root.Id))continue;
       var group=new List<BlueprintNode>();var q=new Queue<string>();q.Enqueue(root.Id);
       while(q.TryDequeue(out var id)){
         if(!left.Remove(id,out var current))continue;
         group.Add(current);
         foreach(var next in uses[id].Concat(supply[id]))q.Enqueue(next);
       }
       var bottom=top;
       double leftEdge=30;
       foreach(var col in group.GroupBy(x=>Level(x.Id)).OrderBy(c=>c.Key)){
         var y=top;
         foreach(var v in col.OrderByDescending(n=>n.Type=="skillEntry"||Blueprint.HasExecIn(n.Type))){
           v.X=leftEdge;v.Y=y;y+=Blueprint.NodeHeight(v)+30;
         }
         leftEdge+=Math.Max(282,col.Max(Blueprint.NodeWidth)+48);
         bottom=Math.Max(bottom,y);
       }
       top=bottom+55;
     }
   }
   Arrange(Doc.Nodes,Doc.Links);foreach(var g in Doc.Groups)Arrange(g.Nodes,g.Links);
   Doc.Zoom=.72;return Doc;
 }
}
