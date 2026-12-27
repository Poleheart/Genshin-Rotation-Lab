using static Rotation.RuleBook;
namespace Rotation;

sealed partial class ElementEditor {
 internal static readonly Dictionary<string,string> StockSteps=new(){
   ["reduce"]="消耗主附着",["reduceQuicken"]="同时消耗原激化",["reduceFrozen"]="同时消耗冻结",
   ["reduceIce"]="先扣冰附着",["reduceRest"]="余量扣冻结",["closeIncoming"]="耗尽来量",
   ["spend"]="扣除来量",["spendQuicken"]="扣原激化量",["refill"]="补充附着",
   ["mark"]="标记已反应",["notify"]="触发反应事件",["amplify"]="增幅本次伤害",
   ["addBase"]="追加基础伤害",["overload"]="超载冲击",["charged"]="感电周期",
   ["conduct"]="超导冲击",["cloud"]="生成或刷新雷暴云",["polestar"]="生成或刷新星超导领域",
   ["quicken"]="附加原激化",["checkWater"]="检查水附着并排入绽放",
   ["dew"]="刷新草露生成窗口",["core"]="生成草原核",["burn"]="更新燃烧与燃料",
   ["checkBurning"]="检查燃烧结束",["freeze"]="附加冻结并消耗附着",["poise"]="按削韧值扣冻结",
   ["breakIce"]="扣除冻结量",["checkFreeze"]="检查解冻",["shatter"]="碎冰冲击",
   ["shard"]="生成晶片",["moondrift"]="生成或刷新月结晶造物",["spreadGauge"]="计算扩散附着量",
   ["swirl"]="扩散至周围",["vortex"]="生成或刷新涡流",["checkWaterSwirl"]="检查同时扩散水",
   ["checkEC"]="检查感电结束",["checkECIfWater"]="有水时检查感电",["hyperbloom"]="引爆并追踪",
   ["burgeon"]="范围引爆"
 };
 internal static string[] ProductsFor(string reaction)=>reaction switch{
   "freeze" or "poise" or "shatter"=>["freeze"],
   "overload" or "superconduct" or "quicken"=>[reaction],
   "burning"=>["burn"],"electrocharged"=>["charged"],"lunarcharged"=>["cloud","contributors"],
   "bloom"=>["core"],"lunarbloom"=>["dew","core"],"hyperbloom" or "burgeon"=>[reaction,"core"],
   "stellar-conduct"=>["polestar","polestarLevels"],"stellar-swirl"=>["vortex","vortexLevels","contributors"],
   "lunarcrystallize"=>["moondrift","contributors"],
   _ when reaction.StartsWith("swirl-")=>["swirl"],_ when reaction.StartsWith("crystallize-")=>["crystal"],
   _=>[]
 };
 internal static string StockGuide(string reaction)=>reaction switch{
      "poise"=>"按本次削韧值乘消耗系数扣除冻结量。","shatter"=>"按消耗系数直接扣除冻结点数，再检查碎冰伤害。",
      "hyperbloom" or "burgeon"=>"只处理命中的草原核。丰穰之核默认不会触发这条规则。",
      "aggravate" or "spread"=>"原激化量默认不消耗。效果系数乘以激化公式结果后加入本次基础伤害。",
      "freeze"=>"效果系数决定生成的冻结量。参与附着的角色和敌人冻结抗性由引擎记录。",
      _=>"消耗系数按原始点数计算。是否扣除本次来量取决于上方步骤。0 表示无消耗。"
   };
 void StockReaction(J x){
   string trigger=x["trigger"].Str(),aura=x["aura"].Str(),reaction=x["reaction"].Str();
   Add(Wrap(Btn("‹  原版矩阵",()=>Open("stock")),T(StockName(trigger.Split('.')[0]),StockTint(trigger),18,true),
        T("→",Dim),T(StockName(aura),StockTint(aura),18,true),NameField(x,180),Check("启用",!x["disabled"].Yes(),v=>ToggleStock(x,v))));
   Add(T(Id(x),Dim,12));
   var same=StockRows.Where(z=>z["trigger"].Str()==trigger).OrderByDescending(z=>z["priority"].I()).ToList();
   Field("优先级",Wrap(Num(x,"priority",-9999,9999),Btn("查看顺序",()=>Open("order:"+trigger))),
     "同一次触发先尝试较高的数字，只检查一次。");
   if(same.Count>1){
     var choices=Wrap();
     foreach(var z in same)choices.Children.Add(Cell(Title(z)+" · "+StockName(z["aura"].Str()),
       ()=>Open("reactions:"+Id(z)),z["disabled"].Yes()?Dim:StockTint(z["aura"].Str()),Id(z),x==z));
     Field("同一触发入口",choices);
   }
   Section("许可通过后的执行顺序");
   var flow=Wrap();
   foreach(var step in List(x,"operations")){
     if(flow.Children.Count>0)flow.Children.Add(T("›",Dim,15,true));
     var box=Block(T(StockSteps.GetValueOrDefault(step.Str(),step.Str()),Green,12),Bar,3);
     box.Margin=M(0,2);box.ToolTip=step.Str();flow.Children.Add(box);
   }
   Add(flow);
   string info=StockGuide(reaction);
   Add(Para(info+"  许可、消耗和效果值分别在下方的公式组中编辑。"));
   var next=Wrap();
   foreach(var id in ProductsFor(reaction)){
     var product=Find(Stock,"products",id);
     if(product!=null)next.Children.Add(Btn(Title(product)+"   ›",()=>Open("products:"+id)));
   }
   next.Children.Add(Btn("伤害公式   ›",()=>Open("native")));
   Add(next);
   StockFormula("reactions",x);
 }
}