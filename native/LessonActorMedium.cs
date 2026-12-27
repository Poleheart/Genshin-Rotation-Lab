namespace Rotation;

// Reopen the student's source in place. Only the requested lesson fragment
// is appended. Identifiers and wires already authored in other tabs survive.
sealed partial class SkillCanvas {
  internal static SkillCanvas LessonPart(BlueprintDoc root,BlueprintGroup part=null)=>new(root,part??new(){
    Nodes=root.Nodes,Links=root.Links
  });
}

sealed partial class FrostGraphs {
  internal const string ChargeStock="起手层数", Extra="强化重击倍率", Gain="霜印获取量", BaseRatio="战技基础倍率";
  static BlueprintNode RankAtLeast(SkillCanvas g,int n)=>
      g.Op("ge",g.N("skillCons","当前命之座"),g.Const(n),n+" 命及以上");

  internal static void Normal(J package,int index,int time,double ratio){
    string name="霜花 · 第"+index+"段";
    var root=Motion(name,30);
    var hit=root.Cue("normal","发射普通攻击",time);
    var input=hit.N("input","初始倍率",x=>{x.Unit="percent";x.Value=ratio;x.ParameterHint="按百分数填写第 "+index+" 段普通攻击的基础倍率";});
    var v=hit.Op("multiply",input,Talent(hit,100,5,"普攻天赋成长"),"应用本段倍率");
    var result=hit.N("output","实际攻击倍率");
    hit.Data(v,result);
    Shot(hit,name,"cryo","normal",v,radius:8,icd:"normal");
    Mount(package,"attack"+index,root,30);
  }
  static BlueprintNode Complete(SkillCanvas g,BlueprintNode attack){
    var summary=Part(g,"skillResultRead","本次汇总");
    g.Wire(attack,summary,"ref","result");
    var gt=g.N("gt","有效目标数大于零");g.Wire(summary,gt,"a","count");g.Data(g.Const(0),gt,"b");
    var ok=g.Test(gt,"本次有效命中");
    g.Wire(attack,ok,"in","complete");
    return ok;
  }

  internal static void Accumulate(J package,int cap=3,int amount=2,bool shared=true,bool perTarget=false){
    var graph=Read(package,"skill");
    var hit=Nodes(graph).FirstOrDefault(x=>x.Type=="skillLaunch")??throw new InvalidDataException("先在战技上添加发射节点。");
    var part=graph.Groups.FirstOrDefault(g=>g.Nodes.Contains(hit));
    var g=SkillCanvas.LessonPart(graph,part);var root=SkillCanvas.LessonPart(graph);
    var stock=graph.Nodes.FirstOrDefault(n=>n.Type=="skillVar"&&n.Key==SealName)??root.Resource(SealName,cap,0,shared);
    stock.Max=cap;stock.Shared=shared;
    var previous=Nodes(graph).FirstOrDefault(x=>x.Type=="skillAdd"&&x.Stack==SealName);
    if(previous!=null)previous.Value=amount;
    else{
      var change=g.Add(SealName,amount);change.Name="有效命中 · 取得霜印";
      g.Respond(perTarget?hit:Complete(g,hit),perTarget?"contact":"then",change);
    }
    Save(package,"skill",graph);
  }

  static void Save(J package,string slot,BlueprintDoc graph){
    GroupInterface.Sync(graph);
    var g=SkillCanvas.LessonPart(graph);
    ActorLibrary.Bind(package,slot,g.Layout());
  }

  internal static void Charge(J package,bool empowered,int cap=3,double extra=150,bool shared=true,bool perTarget=false){
    var root=Motion("化霜",60);
    root.Resource(SealName,cap,0,shared);
    if(empowered){
      root.Resource(ChargeStock,cap,0,false,true);
      root.Chain(root.Entry("重击起手","begin"),root.Write(ChargeStock,root.Get(SealName)));
    }
    var g=root.Cue("contact","重击发射",20);
    BlueprintNode Make(string label,bool boost){
      var scale=Talent(g,180,10,"重击天赋倍率");
      var ratio=boost?g.Op("multiply",scale,g.Const(extra/100,"强化倍率"),"化霜 · 强化倍率"):scale;
      var strike=Shot(g,label,"cryo","charge",ratio,radius:8);
      if(boost||!empowered){
        var delta=g.Add(SealName,-1);delta.Name="每次施放扣一层";
        if(perTarget)g.Wire(strike,delta,"in","contact");else g.Wire(Complete(g,strike),delta);
      }
      return strike;
    }
    var basic=Make("化霜",false);
    if(empowered)If(g,Is(g,ChargeStock),"起手时有霜印",Make("化霜 · 强化",true),basic);
    Mount(package,"charge",root,60);
  }

  static BlueprintNode Mastery(SkillCanvas g,double amount,string label){
    var value=g.Const(amount,label+" · 基础量");value.Unit="amount";
    var effect=g.N("constructMod",label,n=>ModSignature.Select(n,ModSignature.Panel,"em"));
    g.Data(value,effect);return effect;
  }
  internal static void First(J package,int permanent=60){
    var g=new SkillCanvas("霜缀 · 元素精通常驻");
    var binding=g.N("bindMod","随命座挂载",n=>{
      n.Text="mount";n.Key="霜缀";n.Who="self";n.Allowed=["first"];n.ProviderScope=true;
    });
    g.Wire(Mastery(g,permanent,"常驻精通"),binding,"first","effect");
    g.Chain(g.Entry("一命初始化","init"),binding);
    Mount(package,"c1",g);
  }

  internal static void Boost(J package,int amount=30,int frames=90){
    var graph=Read(package,"skill");var g=SkillCanvas.LessonPart(graph);
    var prior=graph.Nodes.FirstOrDefault(n=>n.Type=="createBuff"&&n.Key=="frostLesson");
    if(prior!=null){
      prior.Duration=frames;
      var value=graph.Nodes.FirstOrDefault(n=>n.Name=="限时精通 · 基础量"&&n.Type=="constant");
      if(value!=null)value.Value=amount;
    }else{
      var buff=g.N("createBuff","霜华 · 有时限的增益",n=>{
        n.Formula=BuffClosure.New();n.Key="frostLesson";n.Max=1;n.Duration=frames;
      });
      g.Wire(Mastery(g,amount,"限时精通"),buff,"first","effect");
      var select=g.N("buffQuery","选择已生效的霜华");
      g.Wire(buff,select,"target","key");
      var clear=g.N("removeBuff","主动移除霜华");g.Wire(select,clear,"target","ref");
      var test=g.Op("gt",Param(g,"clear","清除霜华","填 1 时移除当前限时精通，默认重新创建"),g.Const(0));
      var action=If(g,test,"本次主动移除",clear,buff);
      g.Chain(g.Entry("施放凝霜时","begin"),g.Test(RankAtLeast(g,1),"需要一命"),action);
    }
    Save(package,"skill",graph);
  }

  internal static void Public(J package,double rate=180,int count=2,double extra=150){
    // The timeline owns evaluation of the hit. Sample mount values on begin
    // and read the same cast-local variables from its cue, not a later cast.
    var skill=Read(package,"skill");var charge=Read(package,"charge");
    void ExposeLocal(BlueprintDoc doc,string title,string unit,double value,string hint,
        Func<BlueprintNode,bool> destination,string socket,string reference){
      var existing=doc.Nodes.FirstOrDefault(n=>n.Type=="input"&&n.Name==title);
      if(existing!=null){existing.Value=value;return;}
      var root=SkillCanvas.LessonPart(doc);
      var target=Nodes(doc).FirstOrDefault(destination)??throw new InvalidDataException("找不到「"+title+"」的接收端，请先完成共享计数和强化分支。");
      var group=doc.Groups.FirstOrDefault(g=>g.Nodes.Contains(target));
      var g=SkillCanvas.LessonPart(doc,group);
      var edges=group?.Links??doc.Links;
      var nodes=group?.Nodes??doc.Nodes;
      var old=edges.SingleOrDefault(l=>l.To.Node==target.Id&&l.To.Port==socket);
      var key="挂载 · "+title;
      root.Resource(key,100000,0,false,true).Real=unit=="percent";
      var input=root.N("input",title,n=>{n.Unit=unit;n.Value=value;n.ParameterHint=hint;});
      root.Chain(root.Entry("读取"+title,"begin"),root.Write(key,input));
      var read=g.Get(key);
      if(old!=null){
        edges.Remove(old);
        var previous=nodes.Single(n=>n.Id==old.From.Node);
        if(reference=="scale"){
          var baseValue=previous.Type=="talent"?previous.Table[0]:1.8;
          if(!(baseValue>0))throw new InvalidDataException("1 级天赋倍率必须大于零。");
          var factor=Scale(g,read,1d/baseValue,"倍率调整系数");
          read=g.Op("multiply",previous,factor,"按挂载倍率缩放天赋");
        }else if(previous.Type=="constant"&&!edges.Any(l=>l.From.Node==previous.Id))nodes.Remove(previous);
      }
      g.Data(read,target,socket);
    }
    ExposeLocal(skill,BaseRatio,"percent",rate,"战技 1 级的攻击力百分比，180 表示 180%。",n=>n.Type=="skillDamage","value","scale");
    ExposeLocal(skill,Gain,"integer",count,"一次有效命中的霜印层数。",n=>n.Type=="skillAdd"&&n.Stack==SealName,"value","");
    ExposeLocal(charge,Extra,"percent",extra,"强化重击倍率，150 表示普通重击的 1.5 倍。",n=>n.Type=="multiply"&&n.Name=="化霜 · 强化倍率","b","");
    Save(package,"skill",skill);Save(package,"charge",charge);
  }
  internal static async Task<J> Medium(){
    var package=await Simple();
    for(int i=1;i<=3;i++)Normal(package,i,6+i*3,70+i*10);
    Accumulate(package);Charge(package,true);First(package);Boost(package);Public(package);
    return package;
  }
}
