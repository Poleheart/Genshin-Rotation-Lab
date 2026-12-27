namespace Rotation;

// Template assembly only. The saved actor contains ordinary editable source
// graphs, never a template operation or an engine entry point.
sealed partial class SkillCanvas {
 internal BlueprintDoc Doc;
 readonly List<BlueprintNode> nodes;
 readonly List<BlueprintLink> links;
 int next;
 internal SkillCanvas(string title){
   Doc=new(){Id=Blueprint.NewObjectId(),Name=title,Kind="skill",Ability=new()};
   nodes=Doc.Nodes;links=Doc.Links;
 }
 SkillCanvas(BlueprintDoc d,BlueprintGroup g){Doc=d;nodes=g.Nodes;links=g.Links;}
 internal SkillCanvas Group(string id,string title){
   var g=new BlueprintGroup{Id=id,Name=title};
   Doc.Groups.Add(g);
   return new(Doc,g);
 }
 internal BlueprintNode Node(string type,string title,int x,int y,Action<BlueprintNode> setup=null){
   var n=new BlueprintNode{Id=Blueprint.NewNodeId(),Type=type,Name=title,X=36+x*277,Y=35+y*155};
   SkillImpact.Init(n);
   setup?.Invoke(n);nodes.Add(n);return n;
 }
 internal void Wire(BlueprintNode from,BlueprintNode to,string port="in",string output=null){
   links.Add(new BlueprintLink{Id=Blueprint.NewNodeId(),From=new(from.Id,output??(port=="in"?"then":"value")),To=new(to.Id,port)});
 }
 internal void Chain(params BlueprintNode[] list){
   for(int i=1;i<list.Length;i++)Wire(list[i-1],list[i]);
 }
 internal BlueprintNode Resource(string key,int max=100,int initial=0,bool shared=true,bool cast=false)=>
   Node("skillVar",key,next%4,next++/4,n=>{n.Key=key;n.Value=initial;n.Max=max;n.Shared=shared;n.PerCast=cast;});
 internal BlueprintNode Add(string key,int n,int x=0,int y=0)=>Node("skillAdd",key+(n>=0?" +":" ")+n,x,y,v=>{v.Stack=key;v.Value=n;});
 internal BlueprintNode Set(string key,int n,int x=0,int y=0)=>Node("skillSet",key+" = "+n,x,y,v=>{v.Stack=key;v.Num=n;v.Value=n;});
 internal BlueprintNode Jump(string id,int x=0,int y=0)=>Node("skillTransition","转入收尾",x,y,n=>{n.Text="jump";n.Key=id;});
 internal TimelineEvent Clip(string id,string name,int frame,int length,string lane="action",string policy="fixed",string target=""){
   var track=Doc.Tracks.FirstOrDefault(t=>t.Kind==lane);
   if(track==null){track=new(){Id="track-"+lane,Kind=lane,Name=StateTracks.Kinds[lane]};Doc.Tracks.Add(track);}
   var block=new TimelineEvent{Id=id,Name=name,Frame=frame,Duration=length,Interval=12,Clip=new(){Policy=policy,Next=target}};
   track.Events.Add(block);return block;
 }
 internal static ClipHook Hook(string phase,string name)=>new(){Phase=phase,Group=name};
}

partial class MainWin {
 internal static async Task<J> MotionExample(){
   var pkg=await ActorLibrary.New();var a=pkg["actor"];
   a["name"]="试作 · 风轮与草露";a["el"]="anemo";a["charges"]=1;a["stamina"]=0;
   J Move(string slot,string name,int frames){
     var m=a["moves"][slot];m["name"]=name;m["cd"]=0;m["hit"]=0;m["element"]="anemo";m["frames"]=frames;return m;
   }
   Move("skill","风轮试作",138);
   var w=new SkillCanvas("风轮 · 松手或再按收尾");
   foreach(var k in new[]{"滚动","收尾","中断","周期","输入","经过帧","本地帧","资源变化"})w.Resource(k,9999);
   var wheel=w.Clip("rolling","滚动",0,120,policy:"input",target:"finisher");
   wheel.Clip.Fallback="finisher";wheel.Clip.Allow=["dash","swap"];wheel.Clip.Queue=4;
   wheel.Clip.Hooks=[SkillCanvas.Hook("enter","start"),SkillCanvas.Hook("update","clock"),SkillCanvas.Hook("period","period"),
     SkillCanvas.Hook("input","key"),SkillCanvas.Hook("exit","exit"),SkillCanvas.Hook("cancel","cancel")];
   w.Group("start","滚动开始").Set("滚动",1);
   var up=w.Group("clock","每帧获取双时钟");
   var elapsed=up.Node("skillWrite","施放经过帧",1,0,n=>n.Stack="经过帧");
   var local=up.Node("skillWrite","局部帧",2,0,n=>n.Stack="本地帧");
   up.Wire(up.Node("skillClock","从起手经过",0,1,n=>n.Text="elapsed"),elapsed,"value");
   up.Wire(up.Node("skillClock","当前状态",1,1,n=>n.Text="local"),local,"value");up.Chain(elapsed,local);
   w.Group("period","每 12 帧计数").Add("周期",1);
   var inp=w.Group("key","记录松手和再按");
   inp.Wire(inp.Node("skillClock","输入",0,0,n=>n.Text="input"),inp.Node("skillWrite","记录输入",1,0,n=>n.Stack="输入"),"value");
   w.Group("exit","正常离开").Set("滚动",0);
   var stop=w.Group("cancel","中断清理");stop.Chain(stop.Set("滚动",0),stop.Add("中断",1,1));
   var tail=w.Clip("finisher","收尾",120,18);
   tail.Clip.Hooks=[SkillCanvas.Hook("enter","end"),SkillCanvas.Hook("enter","clock")];
   var fin=w.Group("end","风轮收尾");
   fin.Chain(fin.Add("收尾",1),fin.Node("skillHit","风轮末段",1,0,n=>{n.HitTag="skill";n.Element="anemo";n.BoxL=8;n.BoxW=8;n.OffsetY=-4;n.Value=1;}));
   w.Clip("move","前进",0,120,"motion");
   w.Clip("pose","滚动姿态",0,120,"stance");
   w.Clip("allow","冲刺取消",4,116,"input").Clip.Allow=["dash"];
   w.Clip("protect","抗打断",0,12,"guard").Clip.Protection="resist";
   w.Clip("mark","收尾状态",120,18,"status");
   ActorLibrary.Bind(pkg,"skill",w.Doc);

   Move("charge","草露 · 重击判定",140);
   var d=new SkillCanvas("样例 D · 等待资源或取消");
   d.Resource("草露",3);d.Resource("山月草露",3);d.Resource("剩余幻戏",3,3);
   foreach(var key in new[]{"强化重击","普通重击","资源变化","等待取消"})d.Resource(key,9999);
   var wind=d.Clip("wait","等待资源",0,121,policy:"until",target:"charged");
   d.Resource("已判定",1,0,false,true);wind.UntilVar="已判定";wind.UntilValue=1;
   wind.Clip.Allow=["dash","swap"];wind.Clip.Hooks=[SkillCanvas.Hook("enter","try"),SkillCanvas.Hook("cancel","stop")];
   d.Group("stop","取消等待").Add("等待取消",1);
   var take=d.Group("try","每次施放只扣一份");
   var consume=take.Node("skillConsume","草露优先",1,0,n=>{n.Stack="草露";n.Status="山月草露";n.Delay=60;n.Num=1;});
   var check=take.Node("skillBranch","还有幻戏",0,0,n=>{n.Status="剩余幻戏";n.Num=1;n.Check="gte";});
   take.Chain(check,consume,take.Set("已判定",1,2,0));
   var normal=take.Jump("ordinary",2,1);normal.Name="普通收尾";
   take.Wire(consume,normal,"in","else");
   var noStacks=take.Jump("ordinary",1,2);noStacks.Name="未获得强化";take.Wire(check,noStacks,"in","else");
   void End(string id,string name,int f,int ratio){
     var clip=d.Clip(id,name,f,18);clip.Clip.Hooks=[SkillCanvas.Hook("enter",id)];
     var g=d.Group(id,name);
     var count=g.Add(name,1);
     var hit=g.Node("skillHit",name,2,0,n=>{n.HitTag="charge";n.Element="dendro";n.Value=ratio;});
     if(id=="charged")g.Chain(count,g.Add("剩余幻戏",-1,1),hit);
     else g.Chain(count,hit);
   }
   End("charged","强化重击",121,2);End("ordinary","普通重击",140,1);
   var entry=d.Node("skillEntry","草露发生变化",0,3,n=>{n.Event="change";n.Stack="草露";});
   d.Chain(entry,d.Add("资源变化",1,1,3));
   var start=d.Node("skillEntry","等待期模拟生成",0,4,n=>n.Event="start");
   d.Chain(start,d.Node("skillDelay","30 帧后生成",1,4,n=>{n.Key="dew";n.Num=30;n.Text="owner";}));
   var timer=d.Doc.Nodes.First(n=>n.Type=="skillDelay");
   var deposit=d.Add("草露",1,2,5);
   d.Wire(timer,deposit,"in","due");
   var expiry=d.Node("skillDelay","180 帧后到期",3,5,n=>{n.Key="expires";n.Num=180;n.Text="owner";});
   d.Chain(deposit,expiry);
   d.Wire(expiry,d.Set("草露",0,4,5),"in","due");
   ActorLibrary.Bind(pkg,"charge",d.Doc);
   return pkg;
 }
}