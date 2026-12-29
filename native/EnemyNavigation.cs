namespace Rotation;

// Editor world coordinates only. The compiler and loader never move stored
// nodes. Measure at full height so an expanded card still clears its neighbour.
static class EnemyArrangement {
 internal static Rect Box(BlueprintNode n)=>new(n.X,n.Y,Blueprint.NodeWidth(n)+2*Blueprint.BorderW,
  2*Blueprint.BorderW+Blueprint.HeaderH+2*Blueprint.PadY+Blueprint.Rows(n)*Blueprint.RowH);
 internal static double Floor(IEnumerable<BlueprintNode> nodes)=>nodes.Select(n=>Box(n).Bottom).DefaultIfEmpty(0).Max();

 // The stable input order breaks ties for fully stacked cards. Keep the
 // original order of nodes and wires in the document (including event order).
 internal static Dictionary<string,double> Place(IEnumerable<BlueprintNode> nodes,bool align=false){
  Dictionary<string,double> moved=[];
  List<Rect> done=[];
  foreach(var band in nodes.OrderBy(n=>n.Y).GroupBy(n=>n.Y)){
   var boxes=band.Select(n=>(n,rect:Box(n))).OrderBy(p=>p.rect.Left).ToArray();
   double Offset(Rect rect){
    double y=rect.Top;
    foreach(var p in done){
     if(p.Right+10<=rect.Left||rect.Right+10<=p.Left)continue;
     if(p.Bottom+12>y)y=p.Bottom+26;
    }
    return y;
   }
   double row=align?boxes.Max(pair=>Offset(pair.rect)):band.Key;
   foreach(var pair in boxes){
    var rect=pair.rect;
    double y=Math.Max(row,Offset(rect));
    if(y>rect.Y+.0001){moved[pair.n.Id]=y;rect.Y=y;}
    done.Add(rect);
   }
  }
  return moved;
 }
 internal static void Generate(IEnumerable<BlueprintNode> nodes){
  var list=nodes.ToList();
  var moved=Place(list,true);
  foreach(var n in list)if(moved.TryGetValue(n.Id,out var y))n.Y=y;
 }
}

sealed partial class BlueprintPane {
 internal int SeparateEnemyNodes(){
  if(s.Doc.Kind!="enemy"||!ApplyChildren())return 0;
  var moved=EnemyArrangement.Place(visibleNodes.Values);
  if(moved.Count==0){Tell("所有节点都已留出端口空间。");return 0;}
  s.Edit(()=>{
   foreach(var (id,y) in moved){
    var n=visibleNodes[id];
    ChangeLayout(n,new(n.X,y),n.Width,n.Collapsed);
   }
  },layoutOnly:true);
  Tell($"已向下移动 {moved.Count} 个节点。按 Ctrl + Z 撤销。");
  return moved.Count;
 }

 // A camera command must not select, mute or edit anything. It acts only on
 // this pane. In particular a sibling pane may be editing another input.
 internal bool SeeEnemy(string id,bool inputs=true){
  if(!visibleNodes.TryGetValue(id,out var main)||s.Doc.Kind!="enemy")return false;
  if(viewport.ActualWidth<10||viewport.ActualHeight<10)return false;
  var bounds=EnemyArrangement.Box(main);
  if(inputs){
   foreach(var l in s.Doc.Links.Where(l=>l.To.Node==id&&l.To.Port is not ("actor" or "member" or "move"))){
    if(visibleNodes.TryGetValue(l.From.Node,out var n))bounds.Union(EnemyArrangement.Box(n));
   }
  }
  double w=viewport.ActualWidth,h=viewport.ActualHeight;
  double Factor(Rect box)=>Math.Min((w-58)/box.Width,(h-54)/box.Height);
  if(Factor(bounds)<.49)bounds=EnemyArrangement.Box(main);
  double z=Math.Clamp(Factor(bounds),.1,inputs?1.15:1.4);
  scale.ScaleX=scale.ScaleY=z;
  shift.X=w/2-(bounds.Left+bounds.Width/2)*z;
  shift.Y=h/2-(bounds.Top+bounds.Height/2)*z;
  UpdateZoomText();PersistView();
  return true;
 }

 internal ContextMenu EnemyPlaces(){
  var menu=new ContextMenu();
  void Item(ItemsControl parent,string name,Action click,string tip=null){
   var entry=new MenuItem{Header=name,ToolTip=tip??name};
   entry.Click+=(_,_)=>click();parent.Items.Add(entry);
  }
  MenuItem Group(ItemsControl parent,string label){
   var group=new MenuItem{Header=label};parent.Items.Add(group);return group;
  }
  string Title(BlueprintNode n)=>(n.Muted?"[已禁用] ":"")+(string.IsNullOrEmpty(n.Name)?Blueprint.Title(n.Type):n.Name);
  void Go(ItemsControl parent,string label,BlueprintNode n,bool cluster=false)=>
    Item(parent,label,()=>SeeEnemy(n.Id,cluster),Title(n)+" · "+Blueprint.Title(n.Type)+"  "+n.Id);
  var chosen=selected.Where(visibleNodes.ContainsKey).ToList();
  if(chosen.Count==1)Go(menu,"查看当前节点和输入",visibleNodes[chosen[0]],true);
  Item(menu,"适配全图",Fit);
  Item(menu,"整理重叠节点",()=>SeparateEnemyNodes(),"只移动位置，保留原有连线和节点编号。可按 Ctrl + Z 撤销。");
  var links=s.Doc.Links.ToLookup(l=>l.To.Node);
  var cards=s.Doc.Nodes.Where(n=>visibleNodes.ContainsKey(n.Id)).ToList();
  var moves=cards.Where(n=>n.Type==EnemyActions.Move).ToList();
  var actors=cards.Where(n=>n.Type==EnemyActions.Actor).ToList();
  void MoveGroup(ItemsControl group,BlueprintNode m,int index){
   var folder=Group(group,$"{index}　{Title(m)}");
   Go(folder,"查看整招",m,true);
   Go(folder,"候选招式",m);
   foreach(var (key,title) in new[]{("schedule","距离与冷却"),("when","选招条件"),("tempo","出招时间"),("geometry","攻击形状"),("impact","伤害与附着"),("field","留场区域"),("after","前置与结果")}){
    var input=links[m.Id].FirstOrDefault(l=>l.To.Port==key);
    if(input!=null&&visibleNodes.TryGetValue(input.From.Node,out var n)){
     Go(folder,title,n,key is "when" or "field");
     if(key=="after"&&links[n.Id].FirstOrDefault(l=>l.To.Port=="move") is {} prior&&visibleNodes.TryGetValue(prior.From.Node,out var prev))
      Go(folder,"前招 · "+Title(prev),prev,true);
    }
   }
  }
  if(actors.Count>0||moves.Count>0)menu.Items.Add(new Separator());
  int number=0;
  var used=new HashSet<string>();
  foreach(var a in actors){
   var group=Group(menu,$"{++number}　{Title(a)}");
   Go(group,"主体与警戒",a,true);
   int index=0;
   foreach(var m in moves.Where(m=>links[m.Id].Any(l=>l.To.Port=="actor"&&l.From.Node==a.Id))){
    used.Add(m.Id);MoveGroup(group,m,++index);
   }
  }
  if(moves.Any(m=>!used.Contains(m.Id))){
   var group=Group(menu,"待接入的招式");int i=0;
   foreach(var m in moves.Where(m=>!used.Contains(m.Id)))MoveGroup(group,m,++i);
  }
  var events=cards.Where(n=>EnemyGraph.Entry(n.Type)).ToList();
  if(events.Count>0){
   var group=Group(menu,"事件与阶段");int i=0;
   foreach(var n in events)Go(group,$"{++i}　{Title(n)}",n,true);
  }
  return menu;
 }
 Button EnemyFinder(){
  Button anchor=null;
  anchor=Btn("定位 ▾",()=>{
   var menu=EnemyPlaces();menu.PlacementTarget=anchor;
   menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
  },false,"按主体、招式或事件定位，也可整理重叠节点。小键盘 . 查看当前节点和输入。");
  return anchor;
 }
}
