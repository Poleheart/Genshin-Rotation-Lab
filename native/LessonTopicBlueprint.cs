namespace Rotation;

partial class MainWin {
  sealed class TopicBlueprint(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("blueprint","技能蓝图与时间轴","修好霜印的执行线，禁用加层，再让凝霜晚 6 帧命中并回查源图。",9,l=>new TopicBlueprint(l),[
      new("baseline","取得命中基线","先运行原始霜印排轴，观察两次凝霜命中和叠层。","基线只读。下方工作副本已把元素战技整理成可移动的时间轴事件，留了一条执行线供你修复。","doc/蓝图与调试/0"),
      new("link","修复执行流","把「发射攻击」的继续接到「霜印 +2」的执行端口。","拖动金色端口，或依次点左、右两个端口。只展示本次要改的执行线，其余源图保持原样。","faq/noflow"),
      new("mute","区分命中和加层","在副本中用 M 禁用加层节点，重编译并模拟。确认伤害仍然命中，霜印没有增加。","「霜印 +2」已经选中。点「禁用」或按 M，再点「重编译并模拟」。没有必要断开执行线。","doc/蓝图动态接口与节点操作/0"),
      new("undo","撤销禁用","撤销刚才的禁用，保留修好的执行线，再次重编译。","使用 Ctrl + Z 或「撤销」恢复加层。注意第二击再次把霜印叠到上限。","doc/蓝图动态接口与节点操作/0"),
      new("shift","推迟 6 帧","把时间轴上的凝霜触发帧从 20 调到 26，重编译并模拟。","每次施放都在本地第 0 帧开始。改动事件帧不会改变起手时刻，两次命中都会一起推迟。","doc/蓝图与调试/0"),
      new("jump","从首处差异回到源图","选中与基线不同的第一条命中，再点「定位源图」。","选择第一行。核对真实执行路径、技能事件和绿色边框标出的发射节点。","doc/蓝图与调试/0")
    ],["03F/frost-plan.json","03F/frost-character.json"]);

    const string GroupId="frost_cast",BlockId="frost_hit",TrackId="frost_track";
    const int Initial=20,Delta=6;
    BlueprintSession session;
    BlueprintGroup Group=>session.Doc.Groups.Single();
    Wire Line=>new(Group.Nodes.Single(x=>x.Type=="skillLaunch"),"then",Group.Nodes.Single(x=>x.Type=="skillAdd"),"in",Group.Links);
    TimelineEvent Event=>session.Doc.Tracks.Single().Events.Single();
    bool Wired=>Line.Connected&&session.Compilation?.Ok==true;
    bool Muted=>Line.Right.Muted;
    J Before=>State["original"]?["hits"];
    J Recent=>State["latest"]?["hits"];
    bool Baseline=>Before is Arr {Count:2}&&Before[1]["stacks"].I()>Before[0]["stacks"].I();
    bool Current=>Wired&&Recent is Arr {Count:2}&&State["latest"]["frame"].I()==Event.Frame&&State["latest"]["mute"].Yes()==Muted;
    bool Shifted=>Current&&Baseline&&!Muted&&Event.Frame==Initial+Delta&&Flag("restored")&&
        Enumerable.Range(0,2).All(i=>Recent[i]["at"].I()-Before[i]["at"].I()==Delta&&Recent[i]["stacks"].I()==Before[i]["stacks"].I());
    int FirstDiff=>!Current||!Baseline?-1:Enumerable.Range(0,2).FirstOrDefault(i=>Recent[i]["at"].I()!=Before[i]["at"].I(),-1);
    int RowIndex=>State["index"].I(-1);
    bool Jumped=>Shifted&&FirstDiff>=0&&RowIndex==FirstDiff&&State["node"].Str()==Line.Left.Id&&State["block"].Str()==Event.Id;
    string Diagnosis=>session.Issues.FirstOrDefault(i=>i.Level==IssueLevel.Error)?.Message??"";
    internal override string Summary()=>Jumped?
      $"凝霜首击 F{Before[FirstDiff]["at"]} → F{Recent[FirstDiff]["at"]}，已定位到「{Group.Name}」组的「{Line.Left.Name}」。":"比较命中、霜印层数与技能触发时间。";
    internal override void Begin()=>Lab.SetPlan(Frost());
    static Obj Frost(){
      var p=Sample("03F/frost-plan");p["fixedSeed"]=43813;p["iterations"]=1;return p;
    }
    void Prepare(){
      if(session!=null)return;
      var raw=Sample("03F/frost-character")["sources"]["skill"];
      var original=Blueprint.Parse(raw.ToJsonString());
      var doc=StrikeMigration.Template(original);
      // TraceSource compares the complete compiled graph, including the order
      // and ICD site IDs inserted when the 03F sample is migrated. Identify
      // these new sites by their template role, never by the current process.
      var existing=original.Nodes.Select(n=>n.Id).ToHashSet(StringComparer.Ordinal);
      var identifiers=new Dictionary<string,string>(StringComparer.Ordinal);
      foreach(var node in doc.Nodes.Where(n=>!existing.Contains(n.Id))){
        var fixedId="n_frost_"+node.Type;
        Require(existing.Add(fixedId),"凝霜样本的迁移节点有重复用途，请更新练习模板。");
        identifiers.Add(node.Id,fixedId);
        node.Id=fixedId;
      }
      foreach(var edge in doc.Links){
        edge.From.Node=identifiers.GetValueOrDefault(edge.From.Node,edge.From.Node);
        edge.To.Node=identifiers.GetValueOrDefault(edge.To.Node,edge.To.Node);
      }
      var entry=doc.Nodes.Single(x=>x.Type=="skillEntry");
      var group=new BlueprintGroup{Id=GroupId,Name="凝霜命中与加层",
        Nodes=doc.Nodes.Where(x=>x!=entry&&x.Type!="skillVar").ToList(),
        Links=doc.Links.Where(x=>x.From.Node!=entry.Id).ToList()};
      doc.Nodes=doc.Nodes.Where(x=>x.Type=="skillVar").ToList();doc.Links=[];doc.Groups=[group];
      doc.Tracks=[new(){Kind="cue",Id=TrackId,Name="战技",Events=[new(){Id=BlockId,Frame=Int("tick",0,58,Initial),Name="凝霜",Group=GroupId}]}];
      // Embedded sessions use the editor's real compiler and undo stack,
      // with no autosave. Recreate the last reversible mute on resume.
      session=new BlueprintSession(PracticeFolder("frost"),doc){Embedded=true};
      Require(Line.Connected&&NodeMute.Can(Line.Right),"霜印技能样例的端口已变化。");
      if(!Flag("wired"))Line.Set(false);
      session.Refresh();
      if(Flag("muted"))session.Edit(()=>Line.Right.Muted=true);
      // A pre-fix checkpoint or updated sample may carry a different trace.
      // Keep the learner's wiring and timeline, discard just that old result.
      if(State["latest"]!=null&&(!Wired||!J.DeepEquals(State["latest"]["graph"],session.Compilation.Spec["character"]))){
        State.Remove("latest");State.Remove("index");ClearJump();
        Tell("源图与保存时的命中记录不同，请在当前步骤重新编译并模拟。",true);
      }
    }
    void Change(Action action){
      session.Edit(action);CommitEdit();
    }
    void CommitEdit(){
      State["wired"]=Line.Connected;State["tick"]=Event.Frame;State["muted"]=Muted;
      State.Remove("latest");State.Remove("index");ClearJump();
      if(!Line.Connected){State.Remove("mutedRead");State.Remove("restored");State.Remove("undid");}
      if(Muted){State.Remove("restored");State.Remove("undid");}
      if(!Wired)Tell(Diagnosis,true);else Tell("编辑已生效。请重编译并模拟以刷新命中记录。");
      Lab.Changed();
    }
    void ClearJump(){State.Remove("node");State.Remove("block");}
    void Connect(bool yes){
      if(Line.Connected==yes)return;
      Change(()=>Line.Set(yes));Redraw();
      if(yes)Lab.Find("select")?.Focus();
    }
    void Mute(){
      Change(()=>Line.Right.Muted=!Line.Right.Muted);Redraw();
      Lab.Find("select")?.Focus();
    }
    void Undo(){
      var muted=Muted;
      if(!session.Undo()){Tell("当前没有可撤销的编辑。",true);return;}
      CommitEdit();
      if(muted&&!Muted&&Flag("mutedRead"))State["undid"]=true;
      Redraw();Lab.Changed();
    }
    internal override LessonVerdict Evaluate(string step){
      Prepare();
      if(step=="baseline"||!Baseline)return Need(Baseline,"基线命中 F"+Before?[0]?["at"]+" 和 F"+Before?[1]?["at"]+"。","请先记录原始霜印排轴的命中。");
      if(step=="link"||!Wired)return Need(Wired,"执行线已接好，技能组只有一个执行起点。",Diagnosis+"　把左侧的继续连到右侧执行端口。");
      if(step=="mute")return Need(Current&&Muted&&Flag("mutedRead"),"两击仍有伤害，霜印为 0。",Muted?"禁用后还需重编译并模拟。":"选中右侧节点，按 M 禁用加层。");
      if(!Flag("mutedRead"))return LessonVerdict.Wait("请先在禁用加层时模拟一次。");
      if(!Flag("undid")){
        return LessonVerdict.Wait(Muted?"用「撤销」恢复加层。":"重新禁用加层，再用「撤销」恢复。");
      }
      if(step=="undo"||!Flag("restored"))return Need(Current&&Flag("restored")&&!Muted,"加层已恢复，两次凝霜分别叠到 "+Recent?[0]?["stacks"]+" 和 "+Recent?[1]?["stacks"]+" 层。","恢复执行后再重编译并模拟一次。");
      if(step=="shift"||!Shifted)return Need(Shifted,"前两击均比基线晚 6 帧。",Event.Frame==Initial+Delta?"重编译并模拟本次改动。":"本地事件帧当前为 "+Event.Frame+"，目标为 26。");
      return Need(Jumped,Summary(),RowIndex!=FirstDiff?"请选中第一处帧差的命中记录。":"点「定位源图」查看触发事件与执行节点。");
    }
    async Task Calculate(bool baseline,CancellationToken ct){
      Prepare();
      var p=Frost();
      if(!baseline){
        session.Refresh();
        if(!Wired){Tell(Diagnosis+"　请先修好执行线。",true);return;}
        p["team"][0]["avatar"]["moves"]["skill"]["graph"]=session.Compilation.Spec["character"].Copy();
      }
      var result=await Trace(p,ct,120);
      ct.ThrowIfCancellationRequested();
      var hits=Hits(result,"霜印");
      var report=new Obj{["frame"]=baseline?Initial:Event.Frame,["mute"]=!baseline&&Muted};
      var pair=new Arr();
      var trace=result["trace"];
      var rows=trace["entries"].AsArray();
      foreach(var hit in hits.Take(2)){
        Require(hit.Skill=="凝霜"&&hit.Damage>0,"前两击应为凝霜。");
        var record=rows.Single(x=>x["kind"].Str()=="hit"&&x["hitIndex"].I(-1)==pair.Count);
        var stacks=result["frames"][hit.Frame][7][0][15]?["资源 · 霜印"].I()??0;
        pair.Add(new Obj{["at"]=hit.Frame,["stacks"]=stacks,["damage"]=hit.Damage,["record"]=record.Copy()});
        if(!baseline&&pair.Count==1){
          report["asset"]=trace["assets"][record["asset"].Str()].Copy();
          report["graph"]=p["team"][0]["avatar"]["moves"]["skill"]["graph"].Copy();
        }
      }
      Require(pair.Count==2,"未获取两次凝霜的命中记录。");
      report["hits"]=pair;Lab.SetPlan(p);State[baseline?"original":"latest"]=report;
      ClearJump();State.Remove("index");
      if(!baseline&&Muted&&pair.All(h=>h["stacks"].I()==0))State["mutedRead"]=true;
      if(!baseline&&!Muted&&Flag("undid")&&Baseline&&Enumerable.Range(0,2).All(i=>pair[i]["stacks"].I()==Before[i]["stacks"].I()))State["restored"]=true;
      Tell(baseline?"已记录原排轴两次凝霜命中。":"已从本次技能副本生成命中记录。");
      Redraw();Lab.Changed();
    }
    void Jump(){
      if(!Current||FirstDiff<0||RowIndex!=FirstDiff){Tell("请选中本次模拟与基线相比首个命中帧不同的记录。",true);return;}
      var row=Recent[RowIndex]["record"];var snapshot=State["latest"];
      var source=new TraceSource(row["asset"].Str(),snapshot["asset"],snapshot["graph"]);
      if(!source.Match(session.Doc)){Tell(source.Reason+"。请重新编译。",true);return;}
      var mark=source.Locate(row["path"].Str(),row["node"].Str(),row["port"].Str(),row["group"].Str(),row["block"].Str());
      if(mark?.Event!=Event.Id||mark.Group!=Group.Id||source.Graph(mark).Nodes.All(n=>n.Id!=mark.Node)){
        Tell("轨道、节点组或节点编号已变，请先重新模拟。",true);return;
      }
      State["node"]=mark.Node;State["block"]=mark.Event;
      Redraw();Lab.Find("from")?.Focus();Lab.Find("link")?.BringIntoView();
      Tell($"F{Recent[RowIndex]["at"]}　战技 / 凝霜 / {Group.Name} / {Line.Left.Name}");Lab.Changed();
    }
    FrameworkElement Track(){
      var label=T("",Gold);
      var bar=Anchor("slider",Accessible(new Slider{Minimum=0,Maximum=58,Value=Event.Frame,
        IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,TickFrequency=1,Margin=M(8),VerticalAlignment=VerticalAlignment.Center},"移动凝霜触发帧"));
      var frame=Count("tick","凝霜触发帧",0,58,Initial,()=>{
        int n=Int("tick",0,58,Initial);
        if(n==Event.Frame)return;
        Change(()=>Event.Frame=n);bar.Value=n;
        label.Text="F"+(n+1)+" · 未重编译";
        if(Lab.Find("hits") is DataGrid table)table.ItemsSource=null;
        if(Lab.Find("path") is TextBlock text)text.Text="";
        if(Lab.Find("link") is Grid g&&g.Children[0] is Border edge)edge.BorderBrush=B(Bar);
      });
      bar.ValueChanged+=(_,_)=>{if(Lab.Active&&!Lab.Working)frame.SetValueText(((int)bar.Value).ToString());};
      label.Text="F"+(Event.Frame+1)+" · 预计首击";
      return Docked(bar,top:Wrap(T("战技  /  凝霜",Green,13,true),T("本地帧",Dim),Anchor("shift",frame),label),
        left:T("0",Dim),right:T("58",Dim));
    }
    FrameworkElement Results(){
      var table=Anchor("hits",Accessible(Table(("命中","Name",70),("基线","A",72),("本次","B",72),("帧差","Delta",60),("霜印层数","Count",97),("伤害","Amount",0)),"两次凝霜的基线与本次模拟"));
      table.Height=95;table.SelectionUnit=DataGridSelectionUnit.FullRow;
      var path=Anchor("path",Para(Jumped?"实际执行路径　"+Recent[RowIndex]["record"]["path"]+"　·　"+Line.Left.Id:"",Dim));
      if(Baseline||Current)table.ItemsSource=Enumerable.Range(0,2).Select(i=>{
        var a=Before?[i];var b=Recent?[i];var d=b?["at"].I()-a?["at"].I();
        return new{Name="凝霜 "+(i+1),A=a==null?"—":"F"+a["at"],B=b==null?"—":"F"+b["at"],
          Delta=d.HasValue?d.Value.ToString("+0;-0;0"):"—",Count=(a?["stacks"].Str()??"—")+" → "+(b?["stacks"].Str()??"—"),
          Amount=F((b??a)["damage"].D(),2)};
      }).ToList();
      if(RowIndex is 0 or 1)table.SelectedIndex=RowIndex;
      table.SelectionChanged+=(_,_)=>{
        if(!Lab.Active||!Current||table.SelectedIndex<0)return;
        State["index"]=table.SelectedIndex;ClearJump();path.Text="";Lab.Changed();
      };
      return Col(table,Docked(path,right:Command("jump","定位源图",Jump)));
    }
    protected override UIElement Draw(){
      Prepare();
      var body=Col(Wrap(Job("baseline","记录原始基线",ct=>Calculate(true,ct),false),
        T("原始排轴　霜印  ·  凝霜 × 2",Dim),T("训练副本　只展示战技命中与加层",Dim)),
        Block(Track(),PanelBg,4),
        Anchor("link",LinkPanel(Line,Connect,Jumped,"原有判定、伤害、附着",Muted?"跳过加层":"霜印上限 3",()=>Lab.Find("select").Focus())),
        Wrap(Command("mute",(Muted?"启用":"禁用")+"加层　M",Mute),Command("undo","撤销　Ctrl + Z",Undo),
          Job("compile","重编译并模拟",ct=>Calculate(false,ct))),
        Para(!Wired?Diagnosis+"　请连接两侧执行端口。":Muted?NodeMute.Describe(Line.Right,p=>p=="in"):"执行线已连接。发射攻击后执行加层。",!Wired?Gold:Dim),
        Results());
      body.PreviewKeyDown+=(_,e)=>{
        if(!Lab.Active||Lab.Working||e.IsRepeat||Keyboard.FocusedElement is TextBox||Keyboard.FocusedElement is NumericField {Interacting:true})return;
        if(e.Key==Key.M&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Mute();}
        if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Undo();}
      };
      return Scroll(body);
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      Prepare();
      if(!Baseline||step=="baseline")await Calculate(true,ct);
      if(step=="baseline")return;
      Connect(true);
      if(step=="link")return;
      if(step=="mute"||!Flag("mutedRead")||!Flag("undid")&&!Muted){
        if(!Muted)Mute();
        await Calculate(false,ct);
      }
      if(step=="mute")return;
      if(!Flag("undid")||!Flag("restored")||Muted){
        if(Muted)Undo();
        if(!Flag("undid")){Mute();Undo();}
        await Calculate(false,ct);
      }
      if(step=="undo")return;
      if(!Shifted){
        ((NumericField)Lab.Find("tick")).SetValueText((Initial+Delta).ToString());
        await Calculate(false,ct);
      }
      if(step=="jump"){
        ((DataGrid)Lab.Find("hits")).SelectedIndex=FirstDiff;Jump();
      }
    }
    internal override Task Verify(CancellationToken ct){
      Require(Jumped,"首条命中未指向对应事件、节点组与发射节点。");
      var graph=State["latest"]["graph"];graph["timeline"][0]["frame"]=Initial;
      ClearJump();Jump();Require(!Jumped,"不能把过期的命中记录定位到新图。");
      Connect(false);Require(!Wired&&!Current&&Diagnosis.Length>0,"断线后需显示诊断并作废旧记录。");
      return Task.CompletedTask;
    }
  }
}
