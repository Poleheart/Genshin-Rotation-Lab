namespace Rotation;

sealed partial class CalibrationDesk {
 static string Show(double? n)=>n?.ToString("R",CultureInfo.InvariantCulture)??"";
 static double? Amount(TextBox box,string what,bool required=false){
  if(!required&&string.IsNullOrWhiteSpace(box.Text))return null;
  return Calibration.Number(box.Text)??throw new InvalidDataException("请填写有效的"+what+"。");
 }
 static int? Count(TextBox box,string what,bool required=false){
  if(!required&&string.IsNullOrWhiteSpace(box.Text))return null;
  if(!int.TryParse(box.Text.Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out int n))throw new InvalidDataException(what+"需要填写整数。");
  return n;
 }
 void Editor(string title,FrameworkElement form,Func<CalibrationStudy> collect,int index=0){
  var child=Dialog(View,title,625,687);
  var error=Para("",Gold);
  void SaveRow(){
   try{var next=collect();Calibration.Validate(next);Load(next,true,index);child.Close();}
   catch(Exception ex){error.Text=ex.Message;}
  }
  var footer=Block(Docked(error,right:Row(Btn("取消",child.Close),Btn("确定",SaveRow,true))),Back,6);
  child.Content=Block(Docked(Scroll(form),bottom:footer),PanelBg,12);
  child.ShowDialog();
 }
 void EditInfo(bool create){
  var old=create?new CalibrationStudy():Study;
  var subject=Box(old.Subject);var version=Box(old.Version);var level=Box(Show(old.Level));var cons=Box(Show(old.Constellation));
  var gear=Box(old.Gear);var panel=Box(old.Panel);var condition=Box(old.Condition);var anchor=Box(old.AnchorEvent);
  var reference=Box(Show(bound??old.Reference));reference.IsEnabled=bound==null;
  var unit=Box(old.Unit);
  var hint=Para(Calibration.Hint(old.Metric),Blue);
  string mode=old.Metric,phase=old.Phase;
  var metric=KeyPick(Calibration.Metrics.Select(x=>(x.Key,x.Value)),mode,k=>{
   mode=k;hint.Text=Calibration.Hint(mode);unit.IsEnabled=mode=="value";
  });
  var category=KeyPick(Calibration.Phases.Select(x=>(x.Key,x.Value)),phase,k=>phase=k);
  metric.IsEnabled=old.Samples.Length==0;
  // A practice sheet must never be relabelled as an observation of a live build.
  category.IsEnabled=old.Samples.Length==0||old.Phase=="unknown";
  unit.IsEnabled=mode=="value";
  var form=Col(Labelled("测量项目",subject),Labelled("测量方式",metric),Labelled("版本类型",category),hint,
   Labelled("游戏版本",version),Labelled("命之座",cons),Labelled("角色等级",level),Labelled("武器与圣遗物",gear),
   Labelled("实战面板",panel),Labelled("对齐事件",anchor),Labelled("测试条件",condition),Labelled("对照值",reference),
   Labelled("数值单位",unit),Para("同一份记录对应一套条件。切换版本或测量方式请新建记录。对照值为模拟参数，完整保存后仍需使用独立片段复核。"));
  Editor("校准   /   测量条件",form,()=>{
   if(string.IsNullOrWhiteSpace(subject.Text))throw new InvalidDataException("请填写测量项目。");
   return old with{
    Subject=subject.Text.Trim(),Metric=mode,Phase=phase,Version=version.Text.Trim(),Constellation=Count(cons,"命之座"),Level=Count(level,"等级"),
    Gear=gear.Text.Trim(),Panel=panel.Text.Trim(),Condition=condition.Text.Trim(),AnchorEvent=anchor.Text.Trim(),Reference=Amount(reference,"对照值"),Unit=mode=="value"?unit.Text.Trim():""
   };
  });
 }
 void EditRow(int? index,Observation copy=null){
  var q=copy??(index is int i?Study.Samples[i]:new Observation());
  string mode=Study.Metric;
  var clip=Box(q.Clip);var verify=Check("独立复核   ·   必须使用另一段录像",q.Verify,_=>{});
  var fps=Box(Show(q.Fps));var anchor=Box(Show(q.Anchor));var frame=Box(index!=null||copy!=null?Show(q.Frame):"");
  var press=Box(Show(q.Press));var pickup=Box(Show(q.Pickup));var count=Box(Show(q.Particles));var note=Box(q.Note);
  var uncertainty=Box(Show(q.Uncertainty));var measured=Box(Show(q.Measured));var tolerance=Box(Show(q.Tolerance));
  var x=Box(Show(q.X));var y=Box(Show(q.Y));var r=Box(Show(q.Radius));
  bool follow=mode=="transition";
  var hit=Pick(follow?new[]{"请选择","下一招已出手","下一招未出手"}:["请选择","命中或触发","未命中或未触发"],q.Hit==null?0:q.Hit.Value?1:2);
  var isolated=Check("单次按下，已排除预输入、能量、冷却和状态阻挡",q.Isolated,_=>{});
  var preview=Para("",Green);
  var body=Col(Para(Study.Subject+"    /    "+Study.AnchorEvent,White),Para(Calibration.Hint(mode),Blue),
   Labelled("片段代号",clip),verify,Labelled("帧率 fps",fps),Labelled(follow?"前招起始帧":"锚点帧",anchor),
   Labelled(follow?"下一键按下帧":"观测帧",follow?press:frame),
   Labelled(follow?"确认结果帧":"按下帧（可空）",follow?frame:press),preview);
  void Add(string label,FrameworkElement field)=>body.Children.Add(Labelled(label,field));
  if(mode is "gate" or "frames" or "transition" or "speed")Add("误差 ± 录像帧",uncertainty);
  if(mode is "speed" or "value")Add(mode=="speed"?"累计角度 °":"读数",measured);
  bool space=Calibration.Space(mode);
  if(space){Add("目标 X（米）",x);Add("目标 Y（米）",y);Add("受击半径（米）",r);}
  if(space||mode is "speed" or "value")Add(space?"误差 ± 米":mode=="speed"?"误差 ± °":"读数误差 ±",tolerance);
  if(mode=="gate"||space||follow)Add("结果",hit);
  if(follow)body.Children.Add(isolated);
  if(mode is "frames" or "gate"){Add("产球数（可空）",count);Add("拾取帧（可空）",pickup);}
  Add("备注",note);
  body.Children.Add(Para("只填片段代号、时间和观测结果。请勿填入文件路径、UID 或账号。误差为整段区间的容许量。"));
  void Calculate(){
   var a=Calibration.Number(anchor.Text);var f=Calibration.Number(follow?press.Text:frame.Text);var rate=Calibration.Number(fps.Text);
   preview.Text=rate>0&&f>=a?"相对锚点    "+Measurement.N((f-a)/rate)+" 秒    /    "+Measurement.N(60*(f-a)/rate)+" 模拟帧":"等待输入两个录像帧号";
  }
  foreach(var t in new[]{fps,anchor,frame,press})t.TextChanged+=(_,_)=>Calculate();
  Calculate();
  Editor(index!=null?"编辑观测":"添加观测",body,()=>{
   var row=q with{
    Clip=clip.Text.Trim(),Verify=verify.IsChecked==true,Fps=Amount(fps,"录制帧率",true).Value,Anchor=Count(anchor,"锚点帧",true).Value,
    Frame=Count(frame,"观测帧",true).Value,Press=Count(press,"按下帧"),Isolated=follow&&isolated.IsChecked==true,Pickup=Count(pickup,"拾取帧"),Particles=Count(count,"微粒数"),
    Uncertainty=Amount(uncertainty,"时间误差",true).Value,Measured=Amount(measured,"读数"),Tolerance=Amount(tolerance,"误差",true).Value,
    X=Amount(x,"横坐标"),Y=Amount(y,"纵坐标"),Radius=Amount(r,"受击半径"),Hit=hit.SelectedIndex==0?null:hit.SelectedIndex==1,Note=note.Text.Trim()
   };
   var rows=Study.Samples.ToList();
   if(index is int j)rows[j]=row;else rows.Add(row);
   return Study with{Samples=rows.ToArray()};
  },index??Study.Samples.Length);
 }
}
