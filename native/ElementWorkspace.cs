using EL=Rotation.ElementLibrary;
using static Rotation.RuleBook;
namespace Rotation;

partial class MainWin {
 internal sealed class ElementWorkspace:Border {
   internal sealed record Entry(J Record,string Actor,string Label,string Detail,string Tint){
     public J Trace{get;init;}=Record;
     public int Frame=>Record["frame"].I();
     public int Target=>Record["target"].I();
     public string Seq=>Record["seq"].Str();
     public string Kind=>Record["kind"].Str();
     public string Hit=>Record["hit"].Str();
     public Brush Ink=>B(Tint);
     public string FindText=>(Frame+" F"+Frame+" "+Actor+" "+Label+" "+Detail+" "+Record["ability"]+" "+Record["reaction"]+" "+Record["element"]+" "+Record["rule"]);
   }
   readonly MainWin w;
   readonly TextBlock info=T("",Blue,13,true),notice=Para(""),size=T("",Dim,12);
   readonly Border selector=new(),detail=Block(null,Back,6);
   readonly TextBox query=Box("",146);
   readonly CheckBox trace;
   readonly Button inspect,activate;
   readonly List<Entry> all=[];
   internal readonly DataGrid Rows=Table(("帧","Frame",63),("触发者","Actor",88),("目标","Target",52),("步骤","Label",194),("结算记录","Detail",0));
   internal J Snapshot;
   List<ModEntry> sets=[];
   ModEntry chosen;
   int setRevision;
   bool parked,reportPending;
   int group;
   bool choosing,following;
   internal ElementWorkspace(MainWin win){
     w=win;Tag="元素与反应";Background=B(Back);ClipToBounds=true;
     trace=Check("记录节点",w.BoundElements?["trace"]?.Yes()??true,_=>{});
     trace.ToolTip="应用时记录公式快照和跳过原因，可双击复算或按节点画曲线。长排轴可关闭以节省内存，仍保留反应和附着记录。";
     bool Available()=>chosen!=null||w.BoundElements!=null;
     var menus=w.LibraryMenus("elements",
       ("新建",[
         new("新建元素",()=>Edit(EL.Element),"定义一种可附着的自定义元素。"),
         new("新建反应",()=>Edit(EL.Reaction),"设置触发元素、消耗和产物。"),
         new("新建规则集",()=>Edit(EL.Set),"把元素和反应组合为可模拟的规则集。")]),
       ("规则",[
         new("原版规则",()=>Edit("original"),"编辑七元素、反应和产物的副本。"),
         new("用原版模拟",()=>_=UseOriginal(),"保留当前队伍与排轴，用内置原版节点图重算。"),
         new("刷新",ReloadSets,"重新读取本机已发布的规则集。"),null,
         new("只读对照",()=>_=Use("compare"),"保留原生结算，只核对挂载的公式。",Available),
         new("同种子对照",()=>_=Compare(),"两套结算使用同一随机种子，保留当前排轴。",Available),
         new("切回原生",()=>_=Use("native"),"解除当前排轴的元素规则绑定并重算。",()=>w.BoundElements!=null)]),
       ("记录",[
         new("定位当前帧",()=>SelectNear(w.current),"定位到最接近播放头的记录。",()=>all.Count>0),
         new("查看公式",()=>_=Inspect(),"检查选中记录的公式、输入和计算结果。",()=>inspect.IsEnabled),
         new("记录节点",()=>trace.IsChecked=trace.IsChecked!=true,trace.ToolTip.ToString(),null,
           ()=>trace.IsChecked==true?"✓ 记录节点":"记录节点")]),
       ("示例",[
         new("辉光示例",()=>Edit("example"),"在副本中查看辉光示例规则。"),
         new("载入示例排轴",LoadExample,"确认后切换到示例队伍、动作和规则。")]),
       ("工具",[
         new("模组管理器",w.ShowMods,EditorHelp("mods")),
         new("战斗规则",()=>w.OpenModArea("战斗规则"),EditorHelp("rules"))]));
     var edit=Btn("编辑",EditChosen,false,"编辑选中的规则集副本。");
     activate=Btn("应用并模拟",()=>{if(Available())_=Use("local");else _=UseOriginal();},true);
     var filter=Pick(["结算步骤","附着与消耗","反应与产物","命中与伤害","未触发原因","公式快照","原生公式","所有步骤"],0,i=>{group=i;Filter();},122);
     query.Width=double.NaN;query.MinWidth=42;
     query.ToolTip="按反应、元素、帧、队员或步骤搜索，多个词用空格分隔。";
     query.TextChanged+=(_,_)=>Filter();
     var clear=QuietAction("清除",()=>{filter.SelectedIndex=0;query.Clear();},"清除搜索并恢复结算步骤。");
     var locate=QuietAction("定位当前帧",()=>SelectNear(w.current),"滚动到当前战斗帧的附近。");
     inspect=QuietAction("查看公式",()=>_=Inspect(),"双击带有公式输入的记录也可以查看。");
     var tools=Docked(query,left:filter,right:Row(clear,locate,inspect,size));
     var caption=T("规则集",Dim);
     var run=Docked(selector,left:caption,right:Row(edit,trace,activate));
     var heading=Docked(info,left:menus);
     heading.Background=run.Background=Brushes.Transparent;
     var top=Col(Block(Col(heading,run),Bar,4),Block(tools,PanelBg,3));
     ForColumn(1,null,"Actor");ForColumn(3,"Ink","Label");ForColumn(4,null,"Detail");
     Rows.Columns[1].MinWidth=66;Rows.Columns[2].MinWidth=47;Rows.Columns[3].MinWidth=90;Rows.Columns[4].MinWidth=85;
     SizeChanged+=(_,e)=>{
       if(!e.WidthChanged)return;
       double width=UiUnits(e.NewSize.Width);
       Display(trace,width>=510);Display(caption,width>=475);Display(info,width>=478);
       Display(locate,width>=580);Display(inspect,width>=476);Display(size,width>=340);
       filter.Width=width>=344?124:93;
       Rows.Columns[0].Width=width>=490?63:50;
       Rows.Columns[1].Visibility=width>=376?Visibility.Visible:Visibility.Collapsed;
       Rows.Columns[2].Visibility=width>=530?Visibility.Visible:Visibility.Collapsed;
       Rows.Columns[3].Width=width>=650?194:width>=442?136:94;
     };
     Rows.Tag="元素流程记录";
     Rows.SelectionChanged+=(_,_)=>SelectRow();
     Rows.MouseDoubleClick+=(_,e)=>{
       if(e.OriginalSource is DependencyObject o&&ItemsControl.ContainerFromElement(Rows,o) is DataGridRow&&inspect.IsEnabled)_=Inspect();
     };
     detail.MaxHeight=148;
     Child=Docked(Rows,top:top,bottom:Col(detail,Block(notice,Bar,4)));
     Loaded+=(_,_)=>{parked=reportPending=false;w.RuleResult-=Report;w.RuleResult+=Report;ReloadSets();Report();};
     Unloaded+=(_,_)=>w.RuleResult-=Report;
     void ForColumn(int i,string brush,string tooltip){
       var style=new Style(typeof(TextBlock));
       if(brush!=null)style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new Binding(brush)));
       style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
       style.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
       style.Setters.Add(new Setter(ToolTipProperty,new Binding(tooltip)));
       ((DataGridTextColumn)Rows.Columns[i]).ElementStyle=style;
     }
   }
   void Say(string text,string color=Dim){notice.Text=text;notice.Foreground=B(color);notice.ToolTip=text;}
   internal void Park()=>parked=true;
   internal void Resume(bool planChanged,bool reportChanged){
     parked=false;
     if(planChanged||setRevision!=w.modRevision)ReloadSets();
     if(reportPending||reportChanged)Report();
     reportPending=false;
   }
   internal void ReloadSets(){
     var prior=chosen?.Id;
     sets=new ModCatalog(Home).Search(EL.Set,"Published").ToList();
     setRevision=w.modRevision;
     var bound=w.BoundElements?["package"];
     bool pinned=bound!=null;
     if(pinned)sets.Insert(0,null);
     int start=prior==null?0:Math.Max(sets.FindIndex(x=>x?.Id==prior),0);
     var box=Pick(sets.Select(x=>x==null?"排轴快照 · "+Title(bound["source"])+"  v"+bound["source"]["revision"]:x.Name+"   "+x.Version),
       start,i=>Choose(sets[i]));
     if(sets.Count==0){box=Pick(["内置原版"],0);box.IsEnabled=false;}
     box.Width=double.NaN;box.MinWidth=36;box.ToolTip="选择已发布的规则集，或使用当前排轴的规则快照。";
     box.Tag="选择元素规则集";selector.Child=box;
     Choose(sets.ElementAtOrDefault(start));
   }
   void Choose(ModEntry item){
     chosen=item;
     bool ready=item!=null||w.BoundElements!=null;
     activate.Content=ready?"应用并模拟":"用原版模拟";
     activate.ToolTip=ready?"在当前排轴应用选定的规则集并重算。":"用内置七元素规则重算当前排轴。";
   }
   async void Edit(string type,J source=null){
     try{
       var saved=await w.ElementDialog(type,source);
       if(saved?.Kind==EL.Set&&saved.State==ModState.Published)chosen=saved;
       ReloadSets();
       if(saved!=null)Say(saved.Status+"    "+saved.Name+"    "+saved.Version,Green);
     }catch(Exception ex){Say(ex.Message,Gold);}
   }
   void EditChosen(){
     if(chosen!=null){
       var draft=new ModCatalog(Home).Items.FirstOrDefault(x=>x.Key==chosen.Key&&x.Revision==chosen.Revision&&x.State==ModState.Draft);
       Edit(EL.Set,draft?.Data??chosen.Data);
     }else if(EL.SetOfPlan(w.plan) is {} src)Edit(EL.Set,EL.CopyObject(EL.Wrap(EL.Set,src)));
     else Edit("original");
   }
   async Task Run(Func<Task> work){
     if(choosing)return;
     choosing=true;IsEnabled=false;
     try{await work();}catch(Exception ex){Say(ex.Message,Gold);}
     finally{choosing=false;IsEnabled=true;}
   }
   J Frozen=>w.BoundElements?["package"]??throw new InvalidDataException("请先发布并选择规则集，或载入示例排轴。");
   internal Task UseOriginal()=>Run(async()=>{
     string before=w.plan.ToJsonString();
     Say("正在校验原版节点并重算当前排轴…");
     var tools=await EL.Catalog();
     var pkg=await EL.Tool("element-pack","set",tools["original"]);
     if(w.plan.ToJsonString()!=before)throw new InvalidOperationException("校验期间排轴已改变，请重试。");
     chosen=null;
     await w.ApplyLibraryTarget(w.ElementCandidate(pkg,"local",trace.IsChecked==true));
     ReloadSets();
     Say("已用原版节点重算。双击记录可试算对应公式，切回原生可解除绑定。",Green);
   });
   internal Task Use(string mode)=>Run(async()=>{
     Say("正在试算…");
     if(mode=="native"||chosen!=null)await w.SelectElements(mode=="native"?null:chosen,mode,trace.IsChecked==true);
     else await w.ApplyLibraryTarget(w.ElementCandidate(Frozen,mode,trace.IsChecked==true));
     Say(mode switch{
        "native"=>"已切回原生反应并复算。",
        "compare"=>"原生结算生效。仅对照已挂载的原生公式，实验元素和反应不会触发。",
        _=>"已应用元素规则集。选中记录定位战斗时间轴，双击带输入的记录查看公式。"},Green);
   });
   internal Task Compare()=>Run(async()=>{
     Say("正在对照两种结算…");
     var pkg=chosen==null?Frozen:await EL.Published(chosen.Data);
     var diff=await w.CompareElements(pkg);
     Say(Contrast(diff),Green);
   });
   void LoadExample(){
     if(MessageBox.Show(w,"载入辉光示例队伍、动作与规则集？可以撤销回到当前排轴。","载入示例排轴",MessageBoxButton.YesNo,
       MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)_=Example();
   }
   internal Task Example()=>Run(async()=>{
     var plan=J.Parse(File.ReadAllText(Path.Combine(Root,"examples","06","lumen-plan.json")));
     await w.ApplyLibraryTarget(plan);
     chosen=null;trace.IsChecked=true;ReloadSets();
     Say("已载入辉光示例。试试筛选「反应与产物」，或对照同种子下的原生结果。",Green);
   });
   internal void Report(){
     if(parked){reportPending=true;return;}
     var run=w.result?["elementRun"];
     all.Clear();Snapshot=null;
     if(run==null){
       info.Text="原生反应";info.ToolTip="当前排轴使用原生反应。";
       Say("从「规则」编辑原版副本，或选择规则集进行模拟。");
       Filter();return;
     }
     var pkg=w.actual?["elementRules"]?["package"];
     if(pkg?["hash"].Str()==run["hash"].Str())Snapshot=pkg["source"];
     var tints=List(Snapshot,"elements").Concat(List(Snapshot?["original"],"elements")).ToDictionary(RuleBook.Id,EL.Color);
     var events=List(w.result,"events").Where(x=>x.At(2).Str()=="元素与反应").ToList();
     int i=0;
     var permits=new Dictionary<(int Target,int Hit,string Element),J>();
     foreach(var r in List(run,"records")){
       var e=events.ElementAtOrDefault(i++);
       string title=e?.At(3).Str()??r["kind"].Str(),detail=e?.At(4).Str()??"";
       var tint=tints.GetValueOrDefault(r["aura"].Str())??tints.GetValueOrDefault(r["element"].Str())??
         Palette.GetValueOrDefault(r["element"].Str(),r["kind"].Str()=="blocked"?Gold:White);
       J captured=r;
       if(r["kind"].Str() is "permit" or "attach"){
         var key=(r["target"].I(),r["hit"].I(),r["element"].Str());
         if(r["kind"].Str()=="permit"&&r["inputs"]!=null)permits[key]=r;
         else if(r["kind"].Str()=="attach"&&r["inputs"]==null&&permits.Remove(key,out var receipt))captured=receipt;
       }
       all.Add(new(r,w.Who(r["actor"].I()),title,detail,tint){Trace=captured});
     }
     info.Text=(run["mode"].Str()=="compare"?"只读对照":"已应用")+"    ·    "+run["name"]+"  v"+run["revision"]+"    ·    种子 "+run["seed"]+
       "    ·    命中 "+run["counts"]["hit"].I()+"    匹配 "+(run["counts"]["reaction"].I()+run["counts"]["nativeMatch"].I()+run["counts"]["stock"].I())+
       "    生成记录 "+(run["counts"]["spawn"].I()+run["counts"]["coreBirth"].I())+"    原生公式 "+run["counts"]["native"].I();
     info.ToolTip=info.Text;
     Say("选中记录定位战斗帧，双击带输入的记录查看公式。");
     Filter();
   }
   void Filter(){
     var terms=query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
     var matches=all.Where(x=>group switch{
       0=>x.Kind!="stockSkip",1=>x.Kind is "stock" or "attach" or "expire" or "reaction" or "nativeGauge" or "permit",
       2=>x.Kind is "stock" or "reaction" or "spawn" or "detonate" or "nativeMatch"||x.Kind.StartsWith("core"),
       3=>x.Kind is "hit" or "settle",4=>x.Kind is "stockSkip" or "unmatched" or "blocked" or "denied" or "candidate" or "cancel",
       5=>x.Record["inputs"]!=null,6=>x.Kind=="native",_=>true
     }).Where(x=>terms.All(s=>x.FindText.Contains(s,StringComparison.OrdinalIgnoreCase))).ToList();
     following=true;
     try{Rows.ItemsSource=matches;Rows.SelectedItem=matches.FirstOrDefault();SelectRow();}
     finally{following=false;}
     size.Text=matches.Count+" / "+all.Count;
   }
   void SelectNear(int frame){
     var e=Rows.Items.OfType<Entry>().MinBy(x=>Math.Abs((long)x.Frame-frame));
     if(e==null)return;Rows.SelectedItem=e;Rows.ScrollIntoView(e);
   }
   void SelectRow(){
     var row=Rows.SelectedItem as Entry;
     inspect.IsEnabled=row?.Trace["inputs"]!=null&&Snapshot!=null;
     if(row==null){detail.Child=Para(all.Count==0?"暂无记录。":"请调整筛选条件。");return;}
     var r=row.Trace;
     var title=Wrap(T("F"+row.Frame,Green,14,true),T(row.Actor,White,13,true),T(row.Label,row.Tint,13,true),
       T("步骤 #"+row.Seq,Dim,12));
     title.ToolTip="原始技能标识    "+r["ability"].Str();
     var content=Col(title,Para(row.Detail,White));
     if(r!=row.Record)content.Children.Add(Para("本次附着沿用步骤 #"+r["seq"]+" 的许可与公式结果。",Dim));
     if(r["inputs"]!=null)content.Children.Add(Para("已记录 "+r["inputs"].Pairs().Count()+" 项输入、"+
       r["preview"]?["values"].Pairs().Count()+" 个节点值。可打开公式试算副本。",Green));
     detail.Child=Scroll(content);
     if(!following)w.JumpRule(row.Frame);
   }
   internal static J FormulaOf(J source,J row){
     string path=row["path"].Str();
     if(path.StartsWith("original."))return Find(source?["original"],path=="original.apply"?"elements":"reactions",row["rule"].Str())?["formula"];
     if(path.StartsWith("native."))return List(source,"native").FirstOrDefault(x=>RuleBook.Id(Step(x))==path);
     if(path=="element.apply")return Find(source,"elements",row["element"].Str())?["formula"];
     return Find(source,"reactions",row["reaction"].Str())?["formula"];
   }
   Task Inspect()=>Run(async()=>{
     if(Rows.SelectedItem is not Entry row||row.Trace["inputs"]==null||Snapshot==null)return;
     var src=Snapshot.Copy();var r=row.Trace;
     var graph=FormulaOf(src,r)??throw new InvalidDataException("当前快照未找到对应的公式组。");
     var tools=await EL.Catalog();
     var edited=RulesPane.EditFormula(w,w,graph,tools,r["rule"]?.Str()??r["reaction"]?.Str()??r["element"].Str(),r);
     if(edited==null||J.DeepEquals(edited,graph))return;
     graph.ReplaceWith(edited);
     await w.ElementDialog(EL.Set,EL.CopyObject(EL.Wrap(EL.Set,src)));
   });
 }
}
