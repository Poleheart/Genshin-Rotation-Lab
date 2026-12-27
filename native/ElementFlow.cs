using EL=Rotation.ElementLibrary;
using static Rotation.RuleBook;
namespace Rotation;
sealed partial class ElementEditor {
 static readonly string[] AttackTypes=["全部攻击","无标签","普通攻击","重击","下落攻击","元素战技","长按元素战技","元素爆发","圣遗物","武器","泡影破裂","夜魂","基尼奇 · 回猎贯鳞炮","法尔伽特殊攻击","莱欧斯利 · 强化五段","莱欧斯利 · 强化重击","桑多涅 · 光束"];
 internal void AddRoute(){
   if(Elements.Count==0){Say("请先在规则集中挂载一个扩展元素。",Gold);return;}
   var routes=Src["routes"].AsArray();
   var from=EL.Builtins.Keys.FirstOrDefault(x=>!routes.Any(v=>v["from"].Str()==x))??"pyro";
   Change(()=>routes.Add(new Obj{["slot"]=0,["from"]=from,["tag"]=-1,["to"]=Id(Elements[0]),["gauge"]=from=="physical"?1:0}),"routes");
   view.ScrollToEnd();
 }
 void Routes(){
   Head("攻击映射","将指定攻击转为扩展元素");
   Add(Wrap(Btn("＋ 添加映射",AddRoute,true),Btn("挂载元素",()=>Open("elements"))));
   Add(Para("同一行的条件需同时满足。来源为伤害原本的元素。附着量填 0 沿用原来的 U 值，物理来源必须填入正值。两条映射不能同时匹配一次命中。"));
   var routes=Src["routes"].AsArray();
   int index=0;
   foreach(var route in routes){
     var tag=route["tag"].I();
     var line=Wrap(T("映射 "+(++index),Blue,14,true),
       Pick(["全部队员","队员 1","队员 2","队员 3","队员 4"],route["slot"].I(),i=>route["slot"]=i,100),
       Pick(AttackTypes,tag+1,i=>route["tag"]=i-1,150),
       KeyPick(EL.Builtins.Select(x=>(x.Key,x.Value)),route["from"].Str(),k=>{
         route["from"]=k;if(k=="physical"&&route["gauge"].D()==0){route["gauge"]=1;Paint();}
       },82),T("→",Dim),
       KeyPick(Elements.Select(e=>(Id(e),Title(e)+"    "+e["code"])),route["to"].Str(),k=>route["to"]=k,148),
       Btn("移除",()=>Change(()=>routes.Remove(route))));
     var exact=Box(route["ability"].Str(),230,v=>{
       if(string.IsNullOrWhiteSpace(v))route.AsObject().Remove("ability");else route["ability"]=v.Trim();
     });
     exact.ToolTip="可选。填模拟引擎的原始技能标识，完全匹配。留空时按上方条件匹配。";
     var line2=Wrap(T("附着量 U",Dim,12),Num(route,"gauge",0,1000,false,1,100,.1),T("技能标识",Dim,12),exact,T("选填",Dim,12));
     var card=Block(Col(line,line2),Back,9);card.Margin=M(0,5);Add(card);
   }
   if(index==0)Add(Para("当前没有映射。未映射的攻击沿用原生元素。",Gold));
 }
 bool MatrixFirst=>List(Src,"flow").FirstOrDefault(o=>Id(o) is "matrix" or "native")?["id"].Str()=="matrix";
 internal void First(bool matrix)=>Change(()=>Src["flow"]=tools[matrix?"matrixFirst":"nativeFirst"].Copy(),"flow");
 void DrawFlow(){
   Head("战斗流程","只允许调整两种反应检查的先后");
   Add(Wrap(Btn("矩阵优先",()=>First(true),MatrixFirst),Btn("原生优先",()=>First(false),!MatrixFirst)));
   Add(Para("先检查的一方成功时，另一方跳过。其他阶段依赖固定，防止一次命中重复消耗附着或重复结算伤害。"));
   var labels=List(tools,"stages").ToDictionary(Id,Title);
   var notes=new Dictionary<string,string>{
     ["init"]="按排轴加载冻结的规则集，逐个目标建立附着记录。",["frame"]="按当前帧计算剩余量，处理到期的附着和产物。",
     ["hit"]="按队员、攻击类型、原始元素和技能标识匹配。",["icd"]="检查原生附着冷却和扩展元素的许可条件。",
     ["matrix"]="按触发元素、目标附着和优先级尝试匹配。",["native"]="保留原有消耗、共存状态和特殊机制。",
     ["damage"]="计算原击、反应增幅、附加基础值和独立伤害。",["settle"]="向战斗引擎提交结算与命中记录。",
     ["attach"]="成功反应时不再额外附着扩展元素。",["end"]="保留事件和来源，供排轴、曲线、逐帧复查。"
   };
   int order=0;
   foreach(var item in List(Src,"flow")){
     var id=Id(item);bool live=id is "matrix" or "native";
     var key=T((++order).ToString("00")+"    "+labels.GetValueOrDefault(id,id),live?Green:White,13,true);key.Width=180;
     FrameworkElement next=id switch{
       "matrix"=>Btn("反应矩阵",()=>Open("matrix")), "native"=>Btn("原生公式",()=>Open("native")),
       "hit"=>Btn("攻击映射",()=>Open("routes")),_=>T("↓",Line,14)};
     var block=Block(Docked(Para(notes.GetValueOrDefault(id,"")),left:key,right:next),live?"#355C53":Back,4);
     block.Margin=M(1,1);Add(block);
   }
   Field("每帧任务预算",Num(Src,"budget",1,20000),"限制同一帧的元素规则请求量，超限时停止试算。");
 }
 void Originals(){
   Head("原生公式","只挂载需要查看或修改的步骤");
   Add(Para("只读对照会记录原生值与节点试算值，实际伤害仍按原生值结算。局部启用时采用已挂载且许可通过的公式，未挂载的步骤沿用原生实现。"));
   var set=Src["native"].AsArray();
   Add(Wrap(Btn("补齐五种模板",()=>Change(()=>{
     foreach(var id in EL.Native)if(!set.Any(o=>Id(Step(o))==id))set.Add(EL.Template(tools,id));
   })),Btn("全部切回原生",()=>Change(set.Clear))));
   foreach(string id in EL.Native){
     var graph=set.FirstOrDefault(o=>Id(Step(o))==id);
     Formula(id,graph,id,value=>{
       if(graph==null){if(value!=null)set.Add(value);}
       else if(value==null)set.Remove(graph);else graph.ReplaceWith(value);
     });
   }
 }
}