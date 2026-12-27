namespace Rotation;

// A small actor for studying front-line changes, deliberately independent from
// the native skill. Its normal and charged actions can also close the window.
static class LineupBlueprint {
 const string Window="二段战技窗口",Gate="front_guard";
 static BlueprintNode Members(SkillCanvas g,string key)=>g.N("objects",SharedNodes.Sets[key],n=>n.Text=key);
 static BlueprintNode LimitSlot(SkillCanvas g)=>g.N("skillSlot","前台限制槽",n=>n.Key=Gate);
 internal static BlueprintDoc Recast(){
   var g=new SkillCanvas("战技 · 再按切换至下一位");
   g.Resource("已受理");g.Resource("已到场");g.Resource("未受理");g.Resource("已取消");g.Resource("原因码");
   g.Motion(30,new(){["skill"]=30,["swap"]=49,["attack"]=42,["dash"]=42,["jump"]=42,["burst"]=43});
   var decision=g.Test(g.Op("gt",g.Query("hasStatus",Window,"在二段窗口内"),g.Const(0)),"再次施放",true);
   var set=g.Cmd("skillStatus","开放二段战技",Window,configure:n=>n.Duration=78);
   var clear=g.Cmd("skillStatus","消耗二段窗口",Window,configure:n=>n.Duration=0);
   g.Chain(g.Entry("普攻接续","preAttack"),g.Cmd("skillStatus","关闭二段窗口",Window,configure:n=>n.Duration=0));
   var request=g.N("skillSwap","切至下一位",n=>{n.Shared=true;n.Delay=1;});
   g.Chain(g.Entry("战技起手","begin"),decision,clear,request);
   g.Wire(decision,g.Timer(26,"第一段 · 26 帧后",set),"in","else");
   g.Wire(Members(g,"next"),request,"objects","objects");
   g.Wire(request,g.Add("已受理",1));
   g.Wire(request,g.Add("已到场",1),"in","arrived");
   foreach(var (port,name) in new[]{("else","未受理"),("canceled","已取消")}){
      var log=g.N("skillWrite","记录原因",n=>n.Stack="原因码");
      g.Wire(request,log,"in",port);g.Wire(request,log,"value","field.reason");
      g.Wire(log,g.Add(name,1));
   }
   return g.Layout();
 }
 internal static BlueprintDoc Lock(){
   var g=new SkillCanvas("爆发 · 保持当前角色在场");
   g.Resource("本次限制编号",1000000);g.Resource("解除次数");g.Resource("全队换人次数");
   var slot=LimitSlot(g);
   var block=g.N("skillGate","保持前台",n=>n.Duration=180);
   g.Wire(g.Entry("爆发起手","begin"),block);
   g.Wire(Members(g,"others"),block,"objects","objects");g.Wire(slot,block,"slot","slot");
   var duration=g.N("input","保持帧数",n=>n.Value=180);g.Data(duration,block,"duration");
   var id=g.N("skillWrite","保存编号",n=>n.Stack="本次限制编号");
   g.Wire(block,id,"in","created");g.Wire(block,id,"value","instance");
   g.Wire(block,g.Add("解除次数",1),"in","end");
   var read=g.N("skillGateRead","本次限制");
   g.Wire(block,read,"slot","ref");
   g.Wire(read,g.N("skillReadout","保持前台剩余帧"),"value","remaining");
   var watch=g.N("listen","每次实际换人",n=>n.Signal=SharedNodes.Native["core.swapCompleted"].Copy());
   g.Chain(watch,g.Add("全队换人次数",1));
   return g.Layout();
 }
 internal static BlueprintDoc Release(){
   var g=new SkillCanvas("重击 · 只解除本次限制");
   g.Resource("本次限制编号",1000000);
   var open=g.N("skillOpenGate","提前解除");
   g.Chain(g.Entry("重击起手","begin"),open);
   g.Wire(LimitSlot(g),open,"slot","slot");g.Data(g.Get("本次限制编号"),open,"instance");
   return g.Layout();
 }
 internal static async Task<J> Create(){
   var pkg=await ActorLibrary.New();
   var a=pkg["actor"];a["name"]="换人演示";a["type"]="SWORD_ONE_HAND";
   var m=a["moves"];
   m["skill"]["name"]="再按换人";m["skill"]["cd"]=0;m["skill"]["frames"]=51;
   m["burst"]["name"]="保持前台";m["burst"]["frames"]=55;
   m["charge"]["name"]="提前解除";
   ActorLibrary.Bind(pkg,"skill",Recast());ActorLibrary.Bind(pkg,"burst",Lock());ActorLibrary.Bind(pkg,"charge",Release());
   return pkg;
 }
}
