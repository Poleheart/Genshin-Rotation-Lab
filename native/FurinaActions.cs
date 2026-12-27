namespace Rotation;

static partial class FurinaBlueprint {
 const string Thorn="普通攻击命中";
 static BlueprintNode Extra(SkillCanvas g,BlueprintNode infused,bool full=true){
   var ratio=g.Const(.18,"生命值上限的 18%");
   if(full)ratio=g.Op("add",ratio,g.Choose(Is(g,Form),g.Const(.25,"芒性追加"),g.Const(0),"始基力加成"));
   return g.Choose(infused,g.Op("multiply",ratio,g.Query("hp")),g.Const(0),"万众瞩目追加值");
 }
 static SkillCanvas Normal(int i){
   var root=new SkillCanvas("独舞之邀 · 第"+(i+1)+"段");Vars(root,Form,Contact,Thorn);
   int hit=new[]{15,12,21,27}[i];
   var m=root.Motion(hit,new(){["attack"]=new[]{31,23,36,53}[i],["aim"]=hit,["skill"]=hit,["burst"]=hit,["dash"]=hit,["jump"]=hit,["swap"]=hit},true);
   if(i==2)m.Timing.Cancel["charge"]=45;
   if(i==0)m.Timing.Support=[13,0];
   var g=root.Cue("normal","普通攻击 · 第"+(i+1)+"段",hit);
   var infused=Has(g,Focus);
   double[] widths=[1.5,1.7,1.9,5],enhanced=[1.5,2.3,2.2,6],lengths=[2.8,0,0,6],y=[-.1,.1,.5,-2.5];
   // The local reference selects the hitbox inside the delayed callback,
   // after AdvanceNormalIndex. The talent and hitmark still use the cast index.
   int shape=(i+1)%4;
   void Shape(BlueprintNode area){
     void Select(string port,double basic,double larger){
       if(basic!=larger)g.Data(g.Choose(infused,g.Const(larger),g.Const(basic),"万众瞩目范围"),area,port);
     }
     Select("width",widths[shape],enhanced[shape]);
     Select("length",lengths[shape],shape==0?3:shape==3?7:0);
     if(shape==2)Select("offsetY",y[shape],.8);
   }
   var shot=Shot(g,"独舞之邀 · 第"+(i+1)+"段","normal",widths[shape],Talent(g,"attack"+(i+1),"普通攻击倍率"),Extra(g,infused),
     "physical",lengths[shape],y[shape],"normal",halt:i<2?.6:1.2,strike:i==0?"spear":"slash",infusion:infused,range:Shape);
   g.Wire(shot,Steps(g,g.Add(Thorn,1),If(g,infused,"计入万众瞩目",g.Add(Contact,1))),"in","contact");
   return root;
 }
 static SkillCanvas Innate(){
   var g=new SkillCanvas("始基力 · 圣俗杂座");Vars(g,Form,Thorn);
   g.Chain(g.Entry("始基力","init"),g.Cmd("skillEnable","拥有始基力","arkhe"));
   BlueprintNode Strike(string key,string title){
     var body=g.Group(key,title);
     var hit=Shot(body,title,"normal",1.2,Talent(body,"arkhe","始基力倍率"),Extra(body,Has(body,Focus),false),
         length:4.5,y:-.3,strike:"slash",aura:false,ignore:true,arkhe:key);
     var cd=title+"冷却";
     return Steps(g,g.Test(Missing(g,cd),title+"就绪"),Status(g,cd,360),g.Timer(30,title+"延时",g.Invoke(key),"character"));
   }
   var pneuma=Strike("pneuma","灵息之刺");var ousia=Strike("ousia","流涌之刃");
   g.Chain(g.Entry("普通攻击命中敌人","change",variable:Thorn),If(g,Is(g,Form),"当前始基力为芒",pneuma,ousia));
   g.Observe("始基力",g.Get(Form));
   return g;
 }
 static BlueprintNode ChargeAdvance(SkillCanvas g)=>g.Choose(g.Op("gt",g.Query("normalState"),g.Const(0),"前一动是普攻"),
    g.Const(11,"衔接缩短帧数"),g.Const(0),"本次缩短帧数");
 static SkillCanvas Charge(){
   var root=new SkillCanvas("独舞之邀 · 重击");Vars(root,Form,Refresh,Contact);
   var m=root.Motion(33,new(){["attack"]=37,["skill"]=47,["burst"]=33,["dash"]=33,["jump"]=33,["swap"]=33});
   m.Timing.DirectCharge=true;
   var advance=ChargeAdvance(root);
   void Shift(string port,int value)=>root.Data(root.Op("subtract",root.Const(value),advance,"衔接帧"),m,port);
   Shift("queue",33);Shift("length",253);
   foreach(var (k,v) in m.Timing.Cancel)Shift("after_"+k,v);
   var g=root.Group("attack","重击 · 按原形态结算");
   var infused=Has(g,Focus);
   var shot=Shot(g,"独舞之邀 · 重击","charge",2.6,Talent(g,"charge","重击倍率"),Extra(g,infused),"physical",
       icd:"charge",halt:1.2,strike:"slash",infusion:infused);
   g.Wire(shot,If(g,infused,"计入万众瞩目",g.Add(Contact,1)),"in","contact");
   var change=root.Group("change","切换始基力与沙龙成员");
   change.Chain(change.Write(Form,change.Op("subtract",change.Const(1),change.Get(Form),"荒与芒互换")),
     change.Test(Has(change,Salon),"沙龙有效"),change.Timer(0,"同帧在途攻击结算后换场",change.Add(Refresh,1),"recast"));
   var t=root.Cue("windup","安排重击与换形",0,false);
   var hit=t.Timer(33,"重击命中",t.Invoke("attack"),"character");
   var swap=t.Timer(34,"换形延后 1 帧",t.Invoke("change"),"character");
   var delay=t.Op("subtract",t.Const(33),ChargeAdvance(t),"本次命中帧");
   t.Data(delay,hit,"delay");t.Data(t.Op("add",delay,t.Const(1)),swap,"delay");t.Wire(hit,swap);
   return root;
 }
 static SkillCanvas Plunge(bool high){
   var root=new SkillCanvas(high?"独舞之邀 · 高空下落":"独舞之邀 · 低空下落");Vars(root,Form,Contact);
   int hit=high?47:46,end=high?59:58;
   root.Motion(hit,new(){["attack"]=end,["skill"]=end,["burst"]=end,["charge"]=high?55:56,
      ["dash"]=hit,["walk"]=high?74:73,["swap"]=high?63:60}).Timing.RequireAir=true;
   var path=root.Cue("collision","下落期间 · 可选碰撞",0,false,"path","下落期间");
   var f=Has(path,Focus);
   var contact=Shot(path,"独舞之邀 · 下落期间","plunge",1,Talent(path,"collision","下落期间伤害"),Extra(path,f,false),
       "physical",y:1,delay:40,strike:"slash",infusion:f,aura:false);
   If(path,path.Op("gt",path.Clock("param","collision"),path.Const(0)),"碰到目标",contact);
   var g=root.Cue("land","坠地冲击",0,false);
   var active=Has(g,Focus);
   var shot=Shot(g,root.Doc.Name,"plunge",high?5:3,Talent(g,high?"highPlunge":"lowPlunge","坠地冲击倍率"),
      Extra(g,active),"physical",y:1,delay:hit,poise:high?150:100,infusion:active);
   g.Wire(shot,If(g,active,"计入万众瞩目",g.Add(Contact,1)),"in","contact");
   return root;
 }
}
