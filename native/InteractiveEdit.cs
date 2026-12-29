namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  internal void Reflow()=>ArrangePane();
  void Popup(params (string label,Action run,bool enabled)[] items){
   Pause();
   var pop=new ContextMenu{PlacementTarget=this,Placement=PlacementMode.MousePoint};
   foreach(var op in items){
    var item=new MenuItem{Header=op.label,IsEnabled=op.enabled};
    item.Click+=(_,_)=>{try{op.run();}catch(Exception e){desk.Message(e.Message,true);}};
    pop.Items.Add(item);
   }
   pop.IsOpen=true;
  }
  internal static string ExerciseGroup(string file){
   var number=Path.GetFileNameWithoutExtension(file).Split(' ')[0];
   if(!int.TryParse(number,out var n))return "其他练习";
   return n switch {
    24 or 25 or 26=>"普攻与连段",
    4 or 5 or 21 or 22 or 23=>"首领机制",
    1 or 2 or 3 or 6 or 7 or 8 or 12=>"走位与瞄准",
    9 or 10 or 11 or 16=>"蓝图",
    >=13 and <=20=>"敌人行动",
    _=>"其他练习"
   };
  }
  void Exercises(){
   Pause();
   var here=Path.Combine(Root,"examples","交互排轴");
   var pop=new ContextMenu{PlacementTarget=this,Placement=PlacementMode.MousePoint};
   var groups=new[]{"普攻与连段","首领机制","走位与瞄准","敌人行动","蓝图","其他练习"};
   if(Directory.Exists(here))foreach(var group in Directory.EnumerateFiles(here,"*.json")
       .Order().GroupBy(ExerciseGroup).OrderBy(g=>Array.IndexOf(groups,g.Key))){
    var menu=new MenuItem{Header=group.Key};
    foreach(var file in group){
     var item=new MenuItem{Header=Path.GetFileNameWithoutExtension(file)};
     item.Click+=(_,_)=>{try{Begin(J.Parse(File.ReadAllText(file,Encoding.UTF8)),false,true);}catch(Exception e){desk.Message(e.Message,true);}};
     menu.Items.Add(item);
    }
    pop.Items.Add(menu);
   }
   if(pop.Items.Count>0)pop.Items.Add(new Separator());
   var local=new MenuItem{Header="从本机方案打开副本…"};
   local.Click+=(_,_)=>{try{LoadCopy();}catch(Exception e){desk.Message(e.Message,true);}};
   pop.Items.Add(local);
   pop.IsOpen=true;
  }
  void LoadCopy(){
   var pick=new Microsoft.Win32.OpenFileDialog{Title="在交互排轴中打开为副本",Filter="排轴方案|*.json"};
   if(pick.ShowDialog(w)==true)Begin(J.Parse(File.ReadAllText(pick.FileName,Encoding.UTF8)),false,true);
  }
  void Menu(){
   bool mine=IsOwner&&!desk.Busy;
   Popup(("接管当前录制",Take,!IsOwner),("跳至指定帧…",JumpTo,mine),("回到起点",()=>Go(0),mine),
    ("空白录制",()=>Begin(w.plan,true),mine),("打开练习或其他方案…",Exercises,mine),
    ("另存录制副本…",desk.SaveCopy,mine),("对照主方案…",Compare,mine&&!desk.ReadOnly),
    ("对照衡平推裁…",CompareJet,mine&&!desk.ReadOnly&&HasJet(desk.Plan)),
    ("导出脱敏回放…",ExportMovie,mine),("打开回放…",PlayMovie,mine),
    ("查看或隐藏动作面板",()=>{leftState=first.Width.Value>0?-1:1;ArrangePane();},true),
    ("查看或隐藏详情",()=>{rightState=last.Width.Value>0?-1:1;ArrangePane();},true),
    ("显示或隐藏轨道",()=>{showTracks=!showTracks;ArrangePane();},true),
    ("切换为普通动作表…",Disable,mine&&Editable&&desk.CutUntil==0),("退出当前录制",()=>{
      if(!desk.Changed||Confirm("丢弃本次未应用的草稿，返回录制入口？"))desk.Clear(true);
    },mine));
  }
  void TrackMenu(){
   var selected=strip.Selection;
   bool edit=Editable&&!desk.Busy;bool general=edit&&desk.CutUntil==0;
   Popup(("跳至指定帧…",JumpTo,IsOwner),("编辑选中片段…",()=>EditEntry(selected.Value),general&&selected?.Lane<3),
    ("全队普攻记录…",()=>ReviewNormals(0),IsOwner&&desk.Engine?.NormalHistory.Count>0),
    ("删除选中片段",()=>RemoveEntry(selected.Value),general&&selected?.Lane<3),
    ("局部重录…",CutSection,general),("结束重录",FinishSection,edit&&desk.CutUntil>0),
    ("展开循环副本…",Unroll,general&&desk.Plan["cycles"].I()>1),
    ("对照当前方案…",Compare,edit),("撤销",()=>Run(()=>desk.History(true)),edit&&desk.CanUndo),("重做",()=>Run(()=>desk.History(false)),edit&&desk.CanRedo));
  }
  void JumpTo(){
   int at=desk.Frame;
   if(Form("定位模拟帧",Col(Section("从固定种子重新演算"),Labelled("目标帧",NumberOf(at,0,desk.MaxFrame,x=>at=(int)x))),"定位",400,242))Go(at);
  }
  bool Form(string title,UIElement content,string ok="确认",double width=530,double height=580,Func<string> validate=null){
   Pause();var d=Dialog(w,title,width,height);var error=Words("",Gold);
   var submit=Tool(ok,()=>{
    Keyboard.ClearFocus();string problem=validate?.Invoke();
    if(problem!=null){error.Text=problem;return;}
    d.DialogResult=true;
   },"",true);
   submit.IsDefault=true;
   var cancel=Tool("取消",()=>d.DialogResult=false);cancel.IsCancel=true;
   var buttons=Row(cancel,submit);buttons.HorizontalAlignment=HorizontalAlignment.Right;
   d.Content=Block(Docked(Scroll(content),bottom:Col(error,buttons)),PanelBg,13);
   return d.ShowDialog()==true;
  }
  void Disable(){
   var t=desk.Plan["interactive"];
   if(!Confirm($"普通动作表不能表达 {t["moves"].AsArray().Count} 段走位、{t["aims"].AsArray().Count} 条方向与目标以及独立位置、帧缓冲和扫动设置。将保留原数据并关闭交互轨。继续？"))return;
   var q=desk.Plan.Copy();q["interactive"]["enabled"]=false;
   Run(async()=>{
    await Bridge("check",q);desk.Clear(true);w.plan=q;w.Mark();w.Reload();await w.Simulate();
   });
  }
  void Unroll(){
   var q=desk.Plan.Copy();int rounds=q["cycles"].I(),original=Track(q,0).Count;
   Expand(q);
   if(Confirm($"将 {rounds} 轮展开成 {Track(q,0).Count} 步，原有 {original} 步。绑定轨道随轮次复制，绝对帧不动。继续？"))
    Run(()=>desk.Replace(q,desk.Frame,"已展开，可只改某一轮。"));
  }
  internal void MoveEntry(InputStrip.Picked item,int frame){
   if(!Editable||item.Lane>2||desk.SectionBusy())return;
   Run(async()=>{
    var q=desk.Plan.Copy();var a=Track(q,item.Lane)[item.Index];
    if(a["bind"] is J id){
     int offset=frame-desk.Engine.Executed.GetValueOrDefault(id.Str());
     if(offset<0)throw new ArgumentException("请移到绑定动作的施放帧之后，或先取消绑定。");
     a["offset"]=offset;
    }else{
     if(a["at"].I()==0)a["at"]=item.Frame;
     Shift(a,frame-item.Frame);
    }
    await ApplyEntry(q,item,frame,"已移动输入片段");
   });
  }
  async Task ApplyEntry(J q,InputStrip.Picked item,int frame,string note){
   if(item.Lane==0){
    var a=Track(q,0)[item.Index];
    if(q["cycles"].I()>1&&a["zone"].I(1)==1&&!Confirm($"此修改影响全部 {q["cycles"]} 轮。只改一轮可先展开循环。继续？"))return;
    var conflict=Track(q,0).Where((_,i)=>i!=item.Index).Any(other=>other["at"].I()==frame&&frame>0);
    if(conflict&&!Confirm("同一帧已有动作。按动作表先后尝试入队，超出缓冲会失效。继续？"))return;
   }
   await desk.Replace(q,desk.Frame,note);
   if(desk.Failure=="")strip.Selection=new(item.Lane,item.Index,frame);
  }
  internal void RemoveEntry(InputStrip.Picked item){
   if(!Editable||item.Lane>2||desk.SectionBusy())return;
   var q=desk.Plan.Copy();var rows=Track(q,item.Lane);
   if(item.Index>=rows.Count)return;
   int count=item.Lane==0?Linked(q,rows[item.Index]["sid"].Str()).Count():0;
   if(!Confirm($"移除 F{item.Frame} 的输入和 {count} 条关联轨道？"))return;
   rows.RemoveAt(item.Index);Reconcile(q);strip.Selection=null;
   Run(()=>desk.Replace(q,desk.Frame,"已删除选中片段"));
  }
  internal void EditEntry(InputStrip.Picked item){
   if(!Editable||item.Lane>2||desk.Busy||desk.SectionBusy())return;
   var q=desk.Plan.Copy();var rows=Track(q,item.Lane);
   if(item.Index>=rows.Count)return;
   var a=rows[item.Index];int frame=item.Frame;
   var body=Col(Section("起始位置"),Labelled("战斗帧",NumberOf(frame,1,desk.MaxFrame,n=>frame=(int)n)));
   if(item.Lane==0){
    Add(body,Section(InputTape.Title(a["key"].Str())),Words("动作种类、队员与次数也可在应用后用动作编辑器修改。"),
     Labelled("输入缓冲帧",NumberOf(a["buffer"].I(-1),-1,Last,n=>a["buffer"]=(int)n)),
     Words("−1 等到可施放，0 仅在请求帧尝试。"),
     Labelled("参数",Box(a["params"].Str(),changed:x=>a["params"]=x.Trim())));
   }else{
    var steps=Track(q,0);
    string[] ids=steps.Select(t=>t["sid"].Str()).Prepend("").ToArray();
    string[] names=steps.Select((t,i)=>$"{i+1}    {Card(t["who"].I())} · {InputTape.Title(t["key"].Str())}").Prepend("使用绝对帧").ToArray();
    Add(body,Labelled("绑定到动作",Pick(names,Math.Max(0,Array.IndexOf(ids,a["bind"].Str())),i=>{
     if(i==0)InputTape.Unlink(a,frame);else a["bind"]=ids[i];
    })),Labelled("绑定后偏移帧",NumberOf(a["offset"].I(),0,Last,v=>a["offset"]=(int)v)));
    if(item.Lane==1&&a["kind"].Str()!="stop"){
     var angle=TapeCanvas.Angle(new(a["x"].D(),a["y"].D()));
     Add(body,Section("走位"),Labelled("方向 °",NumberOf(angle,-360,360,v=>{var d=TapeCanvas.Dir(v);a["x"]=d.X;a["y"]=d.Y;},false)),
       Labelled("行走帧",NumberOf(a["duration"].I(),1,Last,v=>a["duration"]=(int)v)),
       Labelled("米 / 秒",NumberOf(a["speed"].D(5),.01,30,v=>a["speed"]=v,false)));
    }
    if(item.Lane==2){
     var controls=AimControls(a);
     Add(body,Section("朝向与目标"),controls,Tool("反转扫动",()=>{
      a["angle"]=a["angle"].D()+a["turn"].D();a["turn"]=-a["turn"].D();
      int i=body.Children.IndexOf(controls);body.Children.RemoveAt(i);controls=AimControls(a);body.Children.Insert(i,controls);
     }));
    }
   }
   Add(body,Tool("删除该片段",()=>{if(w.OwnedWindows.Cast<Window>().LastOrDefault() is {} dlg)dlg.DialogResult=false;RemoveEntry(item);}));
   if(!Form("编辑输入片段",body))return;
   Run(async()=>{
    if(a["bind"]==null){if(a["at"].I()==0)a["at"]=item.Frame;Shift(a,frame-item.Frame);}
    await ApplyEntry(q,item,frame,"已更新输入");
   });
  }
  internal void FinishSection(){
   if(!IsOwner||desk.Recording||desk.Busy)return;
   ResetPreview();strip.Selection=null;desk.FinishSection();Refresh(true);
  }
  internal void CutSection(){
   int from=Math.Clamp(Next,1,desk.MaxFrame),to=Math.Min(desk.MaxFrame+1,from+60),mask=7,shift=0;bool release=false;
   var body=Col(Section("重录哪一段"),Words("开始帧包含在内，结束帧保留。仅替换勾选的轨道，未勾选的轨道锁定。"),
     Labelled("开始帧",NumberOf(from,1,desk.MaxFrame,n=>from=(int)n)),Labelled("结束帧",NumberOf(to,2,desk.MaxFrame+1,n=>to=(int)n)),
     Labelled("后续顺延帧",NumberOf(0,0,desk.MaxFrame,n=>shift=(int)n)),
     Check("松开跨过边界的长按",false,b=>release=b),Section("允许改写"));
   for(int i=0;i<3;i++){
    int bit=1<<i;Add(body,Check(new[]{"动作","行走","朝向与目标"}[i],true,b=>mask=b?mask|bit:mask&~bit));
   }
   if(!Form("局部重录",body,"预览改动",490,508))return;
   Run(()=>desk.BeginSection(from,to,mask,shift,release,text=>{
    if(!Confirm(text))return false;
    ResetPreview();strip.Selection=null;return true;
   }));
  }
 }
}
