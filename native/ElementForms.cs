using EL=Rotation.ElementLibrary;
using static Rotation.RuleBook;
namespace Rotation;

sealed partial class ElementEditor {
 IEnumerable<J> Options=>kind==EL.Set?Elements:Elements.Concat(Available(EL.Element).Select(x=>x.Source)).DistinctBy(Id);
 IEnumerable<(string key,string label)> ElementChoices(bool aura=false,bool damage=false){
   foreach(var (id,label) in EL.Builtins)
     if(id=="physical"?damage:!aura||CanAttach(id))yield return(id,label);
   var custom=Options.ToList();
   foreach(var e in custom)yield return(Id(e),Title(e)+"    ·    "+e["code"]+"  v"+e["revision"]);
 }
 string ElementName(string id)=>EL.Builtins.GetValueOrDefault(id)??Options.FirstOrDefault(v=>Id(v)==id)?["name"].Str()??id;
 static bool CanAttach(string id)=>id is not ("physical" or "geo" or "anemo");
 string Tint(string id)=>Palette.GetValueOrDefault(id)??(id=="physical"?White:EL.Color(Options.FirstOrDefault(x=>Id(x)==id)));
 void ColorField(J elem){
   var swatch=Block(T("  ",White),EL.Color(elem));swatch.Width=30;swatch.Height=23;
   var hex=Box(elem["color"].Str(),104,value=>{elem["color"]=value;swatch.Background=B(EL.Color(elem));});
   hex.MaxLength=7;
   var colors=Wrap(swatch,hex);
   foreach(var color in new[]{"#7ADACD","#F5CF72","#EF9086","#BCA1F4","#8BC6FF","#B2DC78"}){
     var chip=Btn("",()=>hex.Text=color,false,color);
     chip.Background=B(color);chip.Height=18;chip.Width=18;chip.Padding=M(0,0);colors.Children.Add(chip);
   }
   Field("显示颜色",colors,"格式为 #RRGGBB");
 }
 void ElementForm(J elem){
   Section("基本属性");
   Field("元素数码",Num(elem,"code",100,9999),"公式用这个数值辨别元素。每种扩展元素使用不同的数码。");
   ColorField(elem);
   Field("基础抗性 %",Num(elem,"resistance",-1000,1000,false,100),"仅用于该元素，原生元素的抗性沿用敌人设置。");
   Field("独立附着冷却帧",Num(elem,"cooldown",0,1000000),"按目标、触发者和附着冷却组分别计时。0 表示不额外限制。");
   Add(Para("先检查原生附着冷却，再由下方公式决定能否附着、实际附着量与衰减时间。60 帧为 1 秒。"));
   Formula("element.apply",elem["formula"],Id(elem),v=>elem["formula"]=v);
 }
 internal void UpdateReaction(J r,Action update){
   Change(()=>{
     update();
     if(kind!=EL.Reaction)return;
     var used=EL.Uses(r).ToHashSet();
     Data["elements"]=new Arr(Options.Where(e=>used.Contains(Id(e))).Select(e=>e.Copy()).ToArray());
   });
 }
 internal void SwitchPath(J r,string path){
   if(path==r["path"].Str())return;
   UpdateReaction(r,()=>{
     bool mounted=r["formula"]!=null;
     r["path"]=path;
     if(path is "reaction.strike" or "reaction.product")r["damage"]??=r["trigger"].Str();
     else r.AsObject().Remove("damage");
     if(path=="reaction.product")r["delay"]=30;else r.AsObject().Remove("delay");
     if(mounted)r["formula"]=EL.Template(tools,path);
   });
 }
 void ReactionForm(J r){
   string trigger=r["trigger"].Str(),aura=r["aura"].Str();
   Section("触发顺序");
   Field("后手触发元素",KeyPick(ElementChoices(),trigger,k=>UpdateReaction(r,()=>{
     r["trigger"]=k;if(!CanAttach(k))r["reverse"]=false;
     if(k==aura)r["aura"]=CanAttach(trigger)?trigger:ElementChoices(true).First(x=>x.key!=k).key;
   }),224));
   Field("目标已有附着",KeyPick(ElementChoices(true).Where(x=>x.key!=trigger),aura,k=>UpdateReaction(r,()=>r["aura"]=k),224));
   var reverse=Check("同时允许反向触发",r["reverse"].Yes(),on=>UpdateReaction(r,()=>r["reverse"]=on));
   reverse.IsEnabled=CanAttach(trigger);reverse.ToolTip=reverse.IsEnabled?"两种触发顺序共享此公式。":"风和岩可以触发反应，不能作为已有附着。";
   Field("反向触发",reverse);
   Field("反应优先级",Num(r,"priority",-9999,9999),"按后手触发元素分组，优先级从高到低。同一触发元素的优先级不可重复。");
   var text=Wrap(T(ElementName(trigger),Tint(trigger),15,true),T(r["reverse"].Yes()?"↔":"→",Dim,16),T(ElementName(aura),Tint(aura),15,true),
     T("按优先级从高到低尝试，匹配成功后停止。",Dim,12));Add(text);
   Section("反应结果");
   var types=Wrap();
   var path=r["path"].Str();
   foreach(var key in EL.Paths)types.Children.Add(Btn(EL.Caption(tools,key),()=>SwitchPath(r,key),key==path));
   Add(types);
   Add(Para(path switch{
     "reaction.amplify"=>"对这次命中的伤害乘以公式倍率。只有附着而没有原击时跳过。",
     "reaction.add"=>"在原击的基础伤害中加入公式结果。只有附着而没有原击时跳过。",
     "reaction.product"=>"以本次反应的数值生成产物，到期后对原目标结算。目标退场时取消。",
     _=>"立即生成一次独立伤害，结算目标抗性。不会再次触发反应矩阵。"}));
   if(path is "reaction.strike" or "reaction.product")
     Field("伤害类型",KeyPick(ElementChoices(damage:true),r["damage"].Str(),k=>UpdateReaction(r,()=>r["damage"]=k),224));
   if(path=="reaction.product")Field("延迟结算帧",Num(r,"delay",1,1000000));
   if(kind==EL.Reaction){
     foreach(var e in Elements){
       string id=Id(e);var fresh=Available(EL.Element).FirstOrDefault(x=>x.Id==id);
       var line=Wrap(T(Title(e)+"  v"+e["revision"]+"    ·    元素快照",Tint(id),12));
       if(fresh==null)line.Children.Add(T("仅保留内嵌版本",Dim,12));
       else if(!J.DeepEquals(fresh.Source,e))
         line.Children.Add(Btn("改用库中 "+fresh.Version,()=>Change(()=>e.ReplaceWith(fresh.Source.Copy()))));
       Add(line);
     }
   }
   Formula(path,r["formula"],Id(r),v=>r["formula"]=v);
 }
 internal void Formula(string path,J graph,string owner,Action<J> put,J original=null){
   Section("公式节点    /    "+EL.Caption(tools,path));
   var cmd=Wrap();
   if(graph==null){
     cmd.Children.Add(Btn("挂载公式",()=>Change(()=>put(EL.Template(tools,path))),true));
     cmd.Children.Add(T("未挂载",Gold));
   }else{
     cmd.Children.Add(Btn("编辑公式节点",()=>Safe(()=>{
       var result=RulesPane.EditFormula(ParentWindow,w,graph,tools,owner);
       if(result!=null)Change(()=>put(result));
     }),true));
     cmd.Children.Add(Btn("恢复模板",()=>Change(()=>put(original?.Copy()??EL.Template(tools,path)))));
     if(original==null)cmd.Children.Add(Btn("卸载",()=>Change(()=>put(null))));
     cmd.Children.Add(T(List(graph,"groups").Count+" 组    "+Nodes(graph).Count()+" 个节点",Green));
   }
   Add(cmd);
   var choices=Available(path=="element.apply"?EL.Element:EL.Reaction)
      .Where(x=>Id(x.Source)!=owner&&Id(Step(x.Source["formula"]))==path).ToArray();
   if(original==null&&choices.Length>0&&!path.StartsWith("native.")){
     var source=choices[0];
     Field("复制已有公式",Wrap(KeyPick(choices.Select(x=>(x.Id,x.Name+"   "+x.Version)),source.Id,id=>source=choices.First(x=>x.Id==id),185),
       Btn("载入副本",()=>Change(()=>put(source.Source["formula"].Copy())))));
   }
   if(graph==null)return;
   foreach(var attr in List(graph,"attributes")){
     string unit=attr["unit"].Str();
     bool percentage=unit=="percent";
     FrameworkElement field=unit=="boolean"?Check("开启",attr["value"].D()!=0,v=>attr["value"]=v?1:0):
       Num(attr,"value",-1e12,1e12,false,percentage?100:1,175,Title(attr).EndsWith("（帧）")?1:unit=="factor"||unit=="number"?.05:1);
     Field(Title(attr)+(percentage?" %":""),field,FormulaNames.Unit(unit)+"    ·    "+Id(attr));
   }
   var labels=new[]{"output","crit","aux"}.Select(k=>Find(graph,"groups",Step(graph)[k].Str())).Where(x=>x!=null).Select(Title);
   Add(Para("入口    "+string.Join("    /    ",labels)));
 }
}
