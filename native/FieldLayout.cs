namespace Rotation;

partial class MainWin {
 static readonly Dictionary<string,string> LayoutPresets=new(){
  ["single"]="单桩",["group"]="聚怪",["split"]="左右分离",["flank"]="前后夹击",["cross"]="五桩",["range"]="射程边界"
 };
 static void ClearLayout(J p){
  p.AsObject().Remove("dummyLayout");
  (p["interactive"] as Obj)?.Remove("placement");
 }
 static Arr PlacementOf(J p)=>p?["dummyLayout"] as Arr??(InputTape.Enabled(p)?p["interactive"]["placement"] as Arr:null);
 static Obj Spot(double x,double y,double r=.5)=>McpObj(("x",x),("y",y),("radius",r));
 static Arr DefaultLayout(J p){
  var a=new Arr();var r=p["radius"].D(2);
  for(int i=0;i<p["targets"].I();i++)a.Add(Spot(i==0?0:Math.Ceiling(i/2d)*(i%2==1?1:-1)*r*2.01,p["distance"].D(),r));
  return a;
 }
 static Arr Layout(string id)=>id switch{
  "single"=>new(Spot(0,3)),
  "group"=>new(Spot(0,3),Spot(-1.1,3),Spot(1.1,3)),
  "split"=>new(Spot(0,5),Spot(-6,3),Spot(6,3)),
  "flank"=>new(Spot(0,4),Spot(0,-4)),
  "cross"=>new(Spot(0,3),Spot(-5,0),Spot(5,0),Spot(0,-5),Spot(0,9)),
  "range"=>new(Spot(0,14.4),Spot(0,15.6),Spot(0,17.5),Spot(0,20.4),Spot(0,21.6)),
  _=>throw new McpException("invalid_argument","未知的木桩布局。")
 };
 static void ApplyLayout(J p,string preset,Arr input){
  WorkRequire(p["monster"]==null&&p["enemyBlueprint"]==null,"本场敌人由图鉴或蓝图提供。请先切回训练木桩。");
  WorkRequire((input!=null)==(preset=="custom"),"只有自定义布桩需要提供 positions。");
  if(preset=="clear"){ClearLayout(p);return;}
  var coords=CheckPlacement(p,input??Layout(preset));
  bool interactive=InputTape.Enabled(p);
  ClearLayout(p);
  if(interactive)p["interactive"]["placement"]=coords;
  else p["dummyLayout"]=coords;
  p["targets"]=coords.Count;
  if(p["hurtEnemy"].I()>coords.Count)p["hurtEnemy"]=0;
 }
 static J LayoutFile(Arr points)=>McpObj(("format","RotationLab.Targets"),("version",1),("positions",points.Copy()));
 static Arr LoadLayout(J p,J src){
  WorkRequire(src is Obj&&src["format"].Str()=="RotationLab.Targets"&&src["version"].D()==1,"请选择训练木桩布局文件。");
  return CheckPlacement(p,src["positions"] as Arr);
 }
 void EditFieldLayout(){
  if(!FinishWorkspaceInput())return;
  if(plan["monster"]!=null||plan["enemyBlueprint"]!=null){OpenEncounter();return;}
  var snapshot=plan;var revision=planRevision;
  var change=LayoutWindow(this,snapshot,(choice,positions)=>{
   if(snapshot!=plan||revision!=planRevision)throw new InvalidOperationException("方案已改变，请重新打开布桩设置。");
   var next=plan.Copy();ExecuteWork(next,"enemy.layout",McpObj(("preset",choice),("positions",positions?.Copy())));
   if(!J.DeepEquals(plan,next)){plan=next;Mark();Reload();}
  },OpenEncounter);
  change.ShowDialog();
 }
 Window LayoutWindow(Window parent,J snapshot,Action<string,Arr> commit,Action scene=null){
  var d=Dialog(parent,"二维战场   /   训练木桩布局",968,636);d.MinWidth=768;d.MinHeight=470;
  var original=PlacementOf(snapshot)??DefaultLayout(snapshot);
  var points=original.Copy().AsArray();
  var controls=Col();var message=Para("");var statusLine=T("",Dim,12);var presets=Wrap();
  var board=new LayoutBoard{Points=points,Margin=M(7,4)};
  var boxes=new Dictionary<(int,string),NumericField>();
  var buttons=new List<Button>();
  var note=T("",Green,13,true);
  var brief=Para("拖动木桩，或在右侧输入坐标。按住 Shift 可精调，滚轮缩放。坐标单位为米。");
  var footer=Docked(message,right:Row(Btn("取消",d.Close),Btn("应用布局",()=>Accept("custom"),true)));
  void Protect(Action action){
   try{action();}catch(Exception ex){message.Foreground=B(Gold);message.Text=ex.Message;}
  }
  void Accept(string preset){
   Protect(()=>{commit(preset,preset=="custom"?points:null);d.Close();});
  }
  void Save(){
   Protect(()=>{
    var payload=LayoutFile(CheckPlacement(snapshot,points));
    var dialog=new Microsoft.Win32.SaveFileDialog{FileName="训练木桩_"+points.Count,Filter="木桩布局|*.targets.json",DefaultExt=".targets.json"};
    if(dialog.ShowDialog(d)!=true)return;
    File.WriteAllText(dialog.FileName,payload.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
    message.Foreground=B(Green);message.Text="已保存这组位置与半径。完整排轴另存时还会保留输入轨道。";
   });
  }
  void Load(){
   Protect(()=>{
    var dialog=new Microsoft.Win32.OpenFileDialog{Filter="木桩布局|*.targets.json|JSON|*.json"};
    if(dialog.ShowDialog(d)!=true)return;
    if(new FileInfo(dialog.FileName).Length>65536)throw new InvalidDataException("布局文件超过 64 KB。");
    Set(LoadLayout(snapshot,J.Parse(File.ReadAllText(dialog.FileName))));
   });
  }
  void Set(Arr input){
   points=input;board.Points=points;board.FocusIndex=0;board.Fit();Paint();
  }
  void Render(int i,bool update=false){
   if(i<0||i>=points.Count)return;
   var p=points[i];
   if(update)foreach(var k in new[]{"x","y","radius"})boxes[(i,k)].SetValueText(p[k].Str());
   board.FocusIndex=i;board.InvalidateVisual();
   for(int j=0;j<buttons.Count;j++)buttons[j].Foreground=B(j==i?Green:Dim);
   double x=p["x"].D(),y=p["y"].D(),r=p["radius"].D(),distance=Math.Sqrt(x*x+y*y);
   note.Text=$"#{i+1}   中心距 {distance:0.##} m   最近边缘 {Math.Max(0,distance-r):0.##} m";
   statusLine.Text=distance<r?"起点位于目标的受击范围内":$"相对 +Y 顺时针 {FieldScene.Bearing(x,y):0.##}°";
  }
  void Paint(){
   boxes.Clear();buttons.Clear();controls.Children.Clear();
   controls.Children.Add(Row(T("目标",Dim,12),T("         X                Y              半径",Dim,12)));
   for(int i=0;i<points.Count;i++){
    int n=i;var p=points[n];
    NumericField Field(string key){
     var v=new NumericField(p[key].Str(),key=="radius"?.1:-200,key=="radius"?10:200,false,text=>{
      p[key]=double.Parse(text,CultureInfo.InvariantCulture);Render(n);board.Fit();
     },77);
     boxes[(n,key)]=v;return v;
    }
    var button=QuietAction("#"+(n+1),()=>Render(n),"选中木桩");button.Width=39;
    buttons.Add(button);
    controls.Children.Add(Row(button,Field("x"),Field("y"),Field("radius")));
   }
   var add=Btn("＋ 增加目标",()=>{
    int n=points.Count;points.Add(Spot(n%2==1?-n:n,3));Paint();Render(n);board.Fit();
   });
   var remove=Btn("－ 移除末尾",()=>{points.RemoveAt(points.Count-1);Paint();board.Fit();});
   add.IsEnabled=points.Count<5;remove.IsEnabled=points.Count>1;
   controls.Children.Add(Wrap(add,remove));Render(Math.Min(board.FocusIndex,points.Count-1));
  }
  foreach(var pair in LayoutPresets)presets.Children.Add(Btn(pair.Value,()=>Set(Layout(pair.Key))));
  if(scene!=null)presets.Children.Add(Btn("机制部件…",()=>{d.Close();scene();},false,"放弃本次布桩草稿，进入遭遇编辑器"));
  board.Moved=i=>Render(i,true);
  var info=Col(T("目标坐标",Blue,14,true),controls,Block(Col(note,statusLine),Back,6),
   Para("角色起点 (0, 0)，开场朝向 1 号木桩。边缘距离已经扣除目标半径。"),brief,
   Wrap(Btn("读取布局",Load),Btn("保存布局",Save),Btn("恢复自动排列",()=>Accept("clear"))),
   Para("自动排列沿用环境里的默认半径和距离。当前方案的动作、朝向与行走轨道原样保留。"));
  Paint();
  var top=Docked(presets,right:Row(QuietAction("恢复原状",()=>Set(original.Copy().AsArray())),Btn("全览",board.Fit)));
  d.Content=Docked(Split(true,board,Scroll(Block(info,PanelBg,9)),.60,310,322),Block(top,Bar,7),Block(footer,Bar,6));
  return d;
 }
}
