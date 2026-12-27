namespace Rotation;

partial class MainWin {
  sealed class TopicCurves(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("curves","改布局与看曲线","同一份霜印记录里拆出一块视图，勾选能量与层数，恢复自己的对照布局。",7,l=>new TopicCurves(l),[
      new("split","准备双视图","运行霜印练习轴。将战斗时间轴拆成两块视图。","点「运行模拟」，再点「左右拆分」或「上下拆分」。拖动中间的分隔条可以改比例。","doc/排轴与逐帧/0"),
      new("series","换编辑器并勾选数据","在第二块区域改用数据曲线，同时勾选元素能量和霜印。","在第二个「战斗时间轴」位置换编辑器，选择两个不同单位的量。","doc/数据曲线/0"),
      new("mark","固定满层帧","找到霜印首次叠到 3 层的位置，在满层期间固定对照帧。再移至元素爆发扣除能量后。","第二次 E 命中时层数到 3。可点命中帧，再点「固定对照帧」。点击 Q 后的时间轴，确认能量下降。","doc/数据曲线/0"),
      new("restore","还原上次布局","保存当前布局，切回单区，再恢复刚保存的布局。","恢复以后原来的勾选、对照帧、播放头和分区比例都应保持。","doc/数据曲线/0")
    ],["03F/frost-plan.json"]);
    static readonly string[] Editors=["战斗时间轴","数据曲线","逐击伤害"];
    const string Energy="元素能量",Stack="资源 · 霜印";
    static readonly string[] Names=[Energy,Stack];
    static readonly string[] Colors=[Blue,Gold];
    J Report=>State["report"];
    int End=>Report?["end"].I()??0;
    bool SplitOn=>Flag("two");
    int ChoiceIndex=>Int("editor",0,2,0);
    int Frame=>Int("frame",0,End,0);
    int Reference=>Int("reference",-1,End,-1);
    bool On(string name)=>State["on."+name].Yes();
    bool SeriesOk=>SplitOn&&ChoiceIndex==1&&Names.All(On)&&Report!=null;
    bool Marked=>SeriesOk&&Reference>=0&&Value(Stack,Reference)==3&&Value(Energy,Reference)>Value(Energy,Frame)&&Frame>Reference;
    double Ratio=>Math.Clamp(State["ratio"].D(.45),.25,.75);
    readonly List<Timeline> axes=[];
    readonly Border body=Block(null,Back);
    CurvePlot plot;CurveBook book;TextBlock currentLine;NumericField input;
    readonly Dictionary<string,CurveLine> available=new();
    double Value(string name,int f)=>available.TryGetValue(name,out var line)&&f>=0&&f<line.Values.Length?line.Values[f]:double.NaN;
    internal override void Begin(){
      var draft=Sample("03F/frost-plan");draft["fixedSeed"]=44781;draft["title"]="专题 · 霜印的能量和层数";
      Lab.SetPlan(draft);
    }
    string Reading(int f)=>f<0?"未固定":$"F{f}　"+string.Join("　",Names.Where(On).Select(n=>(n==Stack?"霜印":"能量")+" "+CurveLine.Number(Value(n,f))));
    bool Recovered=>Marked&&State["loaded"]!=null&&J.DeepEquals(State["loaded"],Snapshot());
    internal override string Summary()=>"对照 "+Reading(Reference)+"。当前 "+Reading(Frame)+"。";
    internal override LessonVerdict Evaluate(string step)=>step switch{
      "split"=>Need(SplitOn&&Report!=null,"两块视图共用同一个样本。",Report==null?"先运行一次模拟。":"仍是单视图，请拆分。"),
      "series"=>Need(SeriesOk,"已勾选能量与霜印。",!SplitOn?"先拆分为两块视图。":ChoiceIndex!=1?"第二块视图还不是数据曲线。":!On(Energy)?"缺少元素能量。":"缺少霜印层数。"),
      "mark"=>Need(Marked,Summary(),!SeriesOk?"先在第二块区域勾选两项数据。":Reference<0?"还没有固定对照帧。":Value(Stack,Reference)!=3?"固定帧未达到 3 层。":"对照帧已固定，继续将播放头移到能量扣除后。"),
      _=>Need(Recovered,"已恢复两条曲线。"+Summary(),State["saved"]==null?"请保存满层对照布局。":SplitOn?"切换为单区后再恢复保存的布局。":"请恢复刚才的对照布局。")
    };
    async Task Record(CancellationToken ct){
      var plan=Lab.Plan.Copy();var data=await Lab.SimulateAsync(plan,ct,new(){["series"]=true});
      ct.ThrowIfCancellationRequested();
      if(!J.DeepEquals(Lab.Plan,plan))return;
      var sample=Strip(data);
      var sparse=data["series"]["items"].AsArray().Where(i=>i["area"].Str()=="role"&&i["who"].I()==0&&Names.Contains(i["name"].Str())).ToList();
      Require(sparse.Count==Names.Length,"当前样例没有同时提供元素能量和霜印记录。");
      sample["series"]=new Obj{["items"]=new Arr(sparse.Select(x=>x.Copy()).ToArray())};
      State["report"]=sample;State.Remove("loaded");
      Redraw();
    }
    void Decode(){
      available.Clear();if(Report==null)return;
      var sample=new Obj{["frames"]=new Arr(new J[End+1]),["series"]=Report["series"].Copy()};
      book=new CurveBook(sample,["试作 · 霜印"],[Palette["cryo"]],Lab.Plan);
      foreach(var t in book.Items){
        int k=Array.IndexOf(Names,t.Name);
        if(k>=0)available[t.Name]=new CurveLine(book,t,new(t.Id,t.Caption,Colors[k]));
      }
    }
    void Choose(bool split,bool across=false){
      State["two"]=split;State["across"]=across;State["editor"]=0;State["ratio"]=.45;
      if(!split){
        State["frame"]=0;State["reference"]=-1;
        State["folded"]=State["saved"]!=null;
        foreach(var n in Names)State.Remove("on."+n);
      }
      State.Remove("loaded");Redraw();Lab.Changed();
    }
    // Use the same area, curve and series definitions as the workbench. A
    // miniature split tree stays in this lab. It never writes workspace.json.
    Obj Snapshot(){
      var lines=Names.Where(n=>On(n)&&available.ContainsKey(n)).Select(n=>available[n].Pin).ToList();
      var a=new Area(Editors[0]);
      var b=new Area(Editors[ChoiceIndex]){Curves=new(){Lines=lines}};
      return new(){["view"]=JsonSerializer.SerializeToNode(SplitOn?new Area(Flag("across"),Ratio,a,b):a),
        ["reference"]=Reference,["frame"]=Frame};
    }
    void StoreView(){
      if(!Marked){Tell("要保存这次练习的对照布局，请先完成满层帧和扣能后的对照。",true);return;}
      State["saved"]=Snapshot();State.Remove("loaded");State["folded"]=false;
      Tell("已保存到本练习。切回单区，再用「恢复布局」。");Lab.Changed();
    }
    void Restore(){
      if(!Flag("folded")||State["saved"] is not J snapshot){Tell("先保存对照布局，再切回单区。",true);return;}
      var area=snapshot["view"].Deserialize<Area>();
      if(area?.A?.Kind!=Editors[0]||area.B?.Kind!=Editors[1]||area.B.Curves?.Lines==null){
        Tell("找不到已保存的曲线分区，请重新设置后保存。",true);return;
      }
      State["two"]=true;State["editor"]=1;State["across"]=area.Across;State["ratio"]=area.Ratio;
      State["frame"]=snapshot["frame"].I();State["reference"]=snapshot["reference"].I();
      foreach(var n in Names)State["on."+n]=area.B.Curves.Lines.Any(p=>!p.Hidden&&available[n].Item.Id==p.Id);
      State["loaded"]=snapshot.Copy();State["folded"]=false;
      Redraw();Lab.Changed();
    }
    void Seek(int f){
      if(!Lab.Active)return;
      State["frame"]=Math.Clamp(f,0,End);
      foreach(var axis in axes)axis.Center(Frame);
      if(input!=null)input.Text=Frame.ToString();
      plot?.PointAt(Frame);Numbers();Lab.Changed();
    }
    void Numbers(){
      if(currentLine!=null)currentLine.Text="当前  "+Reading(Frame)+"\n对照  "+Reading(Reference);
    }
    void Mark(int f){
      if(!Lab.Active||plot==null)return;
      plot.Mark(f);
    }
    void Curves(){
      if(plot==null)return;
      plot.Bind(Names.Where(On).Select(n=>available[n]).ToArray(),End,false);
      Numbers();
    }
    FrameworkElement AxisPane(bool first){
      var axis=Axis(Report,"霜印",Palette["cryo"],Seek);
      axis.Height=double.NaN;axis.MinHeight=120;
      axis.Center(Frame);axes.Add(axis);
      var pane=Docked(axis,first?T("战斗时间轴",Blue,13,true):null);pane.MinHeight=152;return pane;
    }
    FrameworkElement ChartPane(){
      var labels=Wrap();
      foreach(var n in Names){
        var check=Toggle("on."+n,n,Curves);
        check.Foreground=B(available[n].Color);labels.Children.Add(check);
      }
      currentLine=Para("");
      plot=new CurvePlot{Seek=Seek,Seconds=false,Height=310,Mode="units"};
      plot.Bind(Names.Where(On).Select(n=>available[n]).ToArray(),End,true);plot.PointAt(Frame);plot.Mark(Reference);
      plot.Readouts=()=>{
        if(!Lab.Active)return;
        State["reference"]=plot.Reference;Numbers();Lab.Changed();
      };
      Numbers();
      return Col(labels,plot,currentLine);
    }
    void MountPanes(){
      axes.Clear();plot=null;currentLine=null;
      if(Report==null){
        var run=Lab.Find("load");Anchor("split",run);Anchor("series",run);Anchor("mark",run);
        body.Child=Para("先运行霜印练习轴，随后在此拆分区域。");return;
      }
      FrameworkElement first=AxisPane(true);
      if(!SplitOn){Anchor("series",Lab.Find("split"));first.Height=215;body.Child=first;return;}
      var header=Wrap(Anchor("series",Choice("editor","第二块区域的编辑器",Editors,0,()=>{MountPanes();Lab.Changed();})));
      UIElement content;
      if(ChoiceIndex==1)content=ChartPane();
      else if(ChoiceIndex==2){
        var list=Table(("帧","Frame",60),("伤害来源","Skill",0),("伤害","Amount",95));list.Height=180;
        list.ItemsSource=Hits(Report,"霜印");list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is Hit hit)Seek(hit.Frame);};content=list;
      }else content=AxisPane(false);
      bool across=Flag("across");
      var second=Docked(content,header);
      double ratio=Ratio;
      var grid=Split(across,first,second,ratio,across?130:135,across?170:175);
      grid.Height=across?(ChoiceIndex==1?470:305):(ChoiceIndex==1?705:405);
      void Update(){
        double ratioNow=across?grid.ColumnDefinitions[0].Width.Value:grid.RowDefinitions[0].Height.Value;
        double ratioRight=across?grid.ColumnDefinitions[2].Width.Value:grid.RowDefinitions[2].Height.Value;
        if(ratioNow+ratioRight>0)State["ratio"]=Math.Clamp(ratioNow/(ratioNow+ratioRight),.25,.75);
        Lab.Changed();
      }
      var handle=grid.Children.OfType<GridSplitter>().Single();
      handle.DragCompleted+=(_,e)=>{if(!e.Canceled)Update();};
      handle.KeyUp+=(_,_)=>Update();
      body.Child=grid;
    }
    protected override UIElement Draw(){
      if(body.Parent is Panel old)old.Children.Remove(body);
      Decode();
      var tools=Wrap(Job("load","运行模拟",Record),
        Anchor("split",Command("vertical","左右拆分",()=>Choose(true,true))),
        Command("horizontal","上下拆分",()=>Choose(true)),
        Command("save","保存布局",StoreView),Command("single","切回单区",()=>Choose(false)),Command("restore","恢复布局",Restore));
      foreach(var b in tools.Children.OfType<Button>().Skip(1))b.IsEnabled=Report!=null;
      var top=Col(Heading("工作区  ·  霜印","练习布局独立保存。分区之间的细线可拖动。"),tools);
      if(Report!=null){
        input=new(Frame.ToString(),0,End,true,v=>Seek(int.Parse(v)),83);
        var read=Wrap(T("F",Dim),Anchor("frame",Accessible(input,"播放头")),
          Command("mark","固定对照帧",()=>{if(plot!=null)Mark(Frame);else Tell("先将第二个编辑器改为数据曲线。",true);}),
          Command("unmark","解除固定",()=>Mark(-1)));
        var jumps=Wrap(T("命中定位",Dim));
        foreach(var h in Hits(Report,"霜印"))jumps.Children.Add(Command("hit."+h.Frame,"F"+h.Frame,()=>Seek(h.Frame),false,h.Skill));
        top.Children.Add(read);top.Children.Add(jumps);
      }
      MountPanes();top.Children.Add(body);
      Tell(Recovered?"布局、播放头和对照均已恢复。":Flag("folded")?"已切回单区，保留上次保存的布局。":"可用曲线、命中帧或帧号输入框定位。");
      return Scroll(top);
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      if(Report==null)await Record(ct);
      if(!SplitOn)Choose(true,true);
      if(step=="split")return;
      State["editor"]=1;foreach(var n in Names)State["on."+n]=true;MountPanes();
      if(step=="series")return;
      int full=Array.FindIndex(available[Stack].Values,x=>x==3);
      Require(full>=0,"没有满层帧。");
      int released=Array.FindIndex(available[Energy].Values,full,x=>x<Value(Energy,full));
      Require(released>=0,"没有找到后续扣能帧。");
      Seek(full);Mark(Frame);Seek(released);
      if(step=="restore"){StoreView();Choose(false);Restore();}
    }
    internal override Task Verify(CancellationToken ct){
      Require(Recovered,"布局恢复的图线与原保存点不符。");
      Mark(-1);Require(!Marked&&!Recovered,"解除固定后不能沿用旧对照。");
      State["editor"]=2;MountPanes();Require(!SeriesOk,"切到逐击表后不应凭缓存通过。");
      return Task.CompletedTask;
    }
  }
}
