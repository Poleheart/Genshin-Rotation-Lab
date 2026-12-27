namespace Rotation;

partial class MainWin {
  static J LessonExample(){
    var source=ReleaseCodec.ReadFile(Path.Combine(Root,"examples","08","mixed.release.json"));
    ReleaseCodec.VerifySeal(source);
    var data=source["example"];
    var p=data?["plan"];
    if(p==null||p["duration"].I()!=6||p["iterations"].I()!=1||p["custom"].Yes()||p["script"].Str()!=""||
       p["team"] is not Arr{Count:>0} members||members[0]["avatar"]?["id"].Str()!=members[0]["id"].Str()||
       p["steps"] is not Arr{Count:1} steps||steps[0]["key"].Str()!="skill"||steps[0]["who"].I(-1)!=0||
       p["fixedSeed"].I()!=data["proof"]["seed"].I()||ReleaseCodec.Digest(p)!=data["sha256"].Str())
      throw new InvalidDataException("随包练习轴与课程不匹配。请恢复 08 霜印示例。");
    return p.Copy();
  }
  partial void RegisterFirstLesson(List<LessonCourse> items){
    string reason=null;
    try{LessonExample();}
    catch(Exception ex)when(ex is not OutOfMemoryException){reason="缺少匹配的 08 霜印练习轴。请检查随包样例。";}
    LessonStep S(string id,string title,string goal,string hint,string manual)=>new(id,title,goal,hint,manual,
      lab=>((IntroLesson)lab.ViewState).Read(id),
      (lab,ct)=>((IntroLesson)lab.ViewState).ShowExample(id,ct),
      Locate:lab=>((IntroLesson)lab.ViewState).Locate(id));
    LessonStep[] steps=[
      S("role","选中霜印","在「队伍与环境」选中前台角色「试作 · 霜印」。","选队伍第一行。丽莎也在这支队里，本次战技由霜印施放。","faq/flow"),
      S("action","找到元素战技","在「动作编辑器」选中霜印的战技。保留 1 次，模拟时间 6 秒。","选择动作行，不用双击。右侧可直接改次数，改错时可以重试。","action/skill"),
      S("run","运行这份练习","点击「运行模拟」或按 Ctrl + 回车。等待第一个样本完成。","确认 6 秒、1 次战技。样本应包含 F0 至 F360。中途停止后可以再次运行。","doc/交互教程/1"),
      S("hit","在逐击伤害中定位","选中霜印的这次命中，观察时间轴上的播放头。","在「逐击伤害」选中那一行，或双击时间轴上的出伤标记。若播放头已移走，点「定位到命中」。","faq/hit"),
      S("frame","对照当帧与累计伤害","打开「逐帧」，在命中帧查看当帧伤害和累计值。","当前帧单独列出。本例的累计值到下一帧才计入这笔伤害。可按右方向键看下一帧，再按左方向键回来。","doc/交互教程/2"),
      S("units","换一次时间单位","把战斗时间轴的刻度从帧切到秒，再切回帧。保持选中的命中和播放头。","使用时间轴右侧「帧 / 秒」菜单。60 帧是 1 秒。只改显示单位，不需要重新模拟。","doc/交互教程/2")
    ];
    items.Add(new("intro","第一次排轴","用 6 秒找到一次命中","从霜印样例开始，选动作、跑模拟，在逐击伤害和逐帧面板中核对同一次命中。",4,steps,
      lab=>new IntroLesson(lab).Build(),lab=>lab.SetPlan(LessonExample()),
      lab=>((IntroLesson)lab.ViewState).Summary(),Disabled:reason));
  }

  sealed class IntroLesson {
    sealed record Role(int Index,string Who,string Place,string Id);
    readonly LessonLab lab;
    readonly MainWin w;
    readonly string actor;
    internal readonly DataGrid roles=Table(("队员","Who",0),("位置","Place",66));
    internal readonly DataGrid actions=Table(("区域","Zone",65),("队员","Who",108),("动作","Action",0));
    internal readonly DataGrid strikes=Table(("帧","Frame",58),("角色","Who",114),("伤害来源","Skill",0),("元素","Element",96),("伤害","Amount",105));
    internal readonly Timeline strip=new();
    readonly Border frame=new();
    internal readonly TabControl views=new();
    readonly TextBlock readout=T("等待样本",Dim,12),time=T("F0",Blue,13,true);
    readonly TextBlock statusLine=LessonText("请先选角色和动作。运行后可以查看轨迹与逐击记录。",Dim,12);
    internal ComboBox units;
    internal Button play;
    internal NumericField seconds;
    readonly Button moveHit;
    int unitCount;
    bool preparing=true;
    long sampleRevision=-1;
    bool SamePlan=>sample!=null&&w.result==sample&&lab.PlanRevision==sampleRevision&&J.DeepEquals(lab.Plan,w.actual);
    bool RightRole=>roles.SelectedItem is Role r&&r.Id==actor&&r.Index==0;
    bool RightStep=>actions.SelectedItem is StepRow s&&s.Step["key"].Str()=="skill"&&s.Step["who"].I(-1)==0&&s.Step.Parent==w.Steps;
    bool Settings=>!w.plan["custom"].Yes()&&w.plan["duration"].D()==6&&w.plan["iterations"].D()==1&&w.Steps.Count==1&&w.Steps[0]["times"].D()==1;
    bool ValidRun=>SamePlan&&sample["frames"] is Arr{Count:361}&&sample["ids"].At(0).Str()==actor&&w.chart.Hits.Count(x=>x.Actor==0)==1;
    bool OnHit=>ValidRun&&strikes.SelectedItem is Hit h&&ReferenceEquals(h,w.chart.Hits.FirstOrDefault(x=>x.Index==h.Index))&&h.Actor==0&&h.Frame==w.current&&h.Target>0;
    internal Hit First=>w.chart.Hits.FirstOrDefault(x=>x.Actor==0);
    J sample;
    int serial;
    internal IntroLesson(LessonLab lab){
      this.lab=lab;w=lab.Host;lab.ViewState=this;
      actor=LessonExample()["team"][0]["id"].Str();
      if(w.people.TryGetValue(actor,out var card))BattleColors.Initialize(new Obj{["people"]=new Arr(card.Copy())});
      moveHit=Btn("定位到命中",()=>SelectHit(First));moveHit.IsEnabled=false;
      lab.RunAction=Start;
      lab.Entered+=OnStep;
      lab.SaveView=Save;
      lab.CloseView=()=>{serial++;lab.Entered-=OnStep;};
    }
    void OnStep(){
      if(lab.Step.Id=="units"&&unitCount==0&&units.SelectedIndex==0){
        preparing=true;units.SelectedIndex=1;preparing=false;
      }
    }
    void Save(){
      var d=lab.Data;
      d["role"]=roles.SelectedIndex;d["action"]=actions.SelectedIndex;
      d["tab"]=views.SelectedIndex;d["unit"]=units.SelectedIndex;
      if(sample!=null){
        if(SamePlan){
          d["ran"]=true;d["summary"]=Summary();d["hit"]=(strikes.SelectedItem as Hit)?.Index??-1;d["frame"]=w.current;d["unitCount"]=unitCount;
        }else d["ran"]=false;
      }
    }
    internal FrameworkElement Build(){
      var d=lab.Data;
      roles.ItemsSource=w.Team.Select((c,i)=>new Role(i,w.Name(c["id"].Str()),i==0?"前台":"后台",c["id"].Str())).ToArray();
      roles.SelectedIndex=d["role"].I(-1);
      actions.Columns.Add(new StepCountColumn(w){Header="次数",Width=86});
      actions.ItemsSource=w.Steps.Select((x,i)=>new StepRow(i+1,w.Areas[w.Zone(x)],w.Name(w.Id(x["who"].I())),
        w.db["actions"][x["key"].Str()].At(1).Str()+" · "+w.people[w.Id(x["who"].I())]["actions"][x["key"].Str()].Str(),x)).ToArray();
      actions.SelectedIndex=d["action"].I(-1);
      roles.SelectionChanged+=(_,_)=>lab.Changed();actions.SelectionChanged+=(_,_)=>lab.Changed();
      roles.CanUserSortColumns=actions.CanUserSortColumns=false;
      LessonName(roles,"练习队员");LessonName(actions,"练习动作");LessonName(strikes,"逐击伤害");
      play=Btn("运行模拟   Ctrl ↵",()=>{if(lab.Working)lab.CancelWork();else Start();},true);
      seconds=Number(w.plan,"duration",68,false,()=>{w.Mark();lab.Changed();});
      var top=Block(Docked(T("练习轴  ·  08 霜印",White,14,true),right:Wrap(T("时长 / 秒",Dim),seconds,play)),Bar,4);
      var inputs=Split(true,Docked(roles,T("队伍与环境",Blue,13,true)),Docked(actions,T("动作编辑器",Blue,13,true)),.32,176,297);
      inputs.Height=130;
      var title=Wrap(T("战斗时间轴",Blue,13,true),time,Btn("‹",()=>Seek(w.current-1)),Btn("›",()=>Seek(w.current+1)),moveHit);
      units=strip.UnitChoice(useFrames=>{
        if(preparing)return;
        if(lab.Step.Id=="units"&&OnHit){
          unitCount=useFrames?unitCount==1?2:0:1;
        }else unitCount=0;
        lab.Changed();
      });
      units.SelectedIndex=d["unit"].I(1)==0?0:1;
      var scale=Docked(title,right:Row(T("刻度",Dim,12),units));
      strip.Seek=Seek;strip.OpenHit=SelectHit;
      strip.Hint=text=>readout.Text=text;
      strip.PreviewKeyDown+=(_,e)=>{
        if(e.Key is not (Key.Left or Key.Right))return;
        Seek(w.current+(e.Key==Key.Left?-1:1));e.Handled=true;
      };
      var axis=Docked(strip,scale,readout);
      strikes.SelectionChanged+=(_,_)=>{if(strikes.SelectedItem is Hit h)Seek(h.Frame);else lab.Changed();};
      var byHit=new TabItem{Header="逐击伤害",Content=strikes};
      var byFrame=new TabItem{Header="逐帧",Content=Scroll(frame)};
      views.Items.Add(byHit);views.Items.Add(byFrame);
      views.SelectedIndex=d["tab"].I()==1?1:0;
      views.SelectionChanged+=(_,_)=>{if(views.SelectedIndex==1)Draw();lab.Changed();};
      foreach(var (id,control) in new (string,FrameworkElement)[]{
        ("role",roles),("action",actions),("run",play),("hit",strikes),("frame",byFrame),("units",units)
      })lab.Target(id,control);
      void FollowRow(string key,DataGrid grid,Func<int> index){
        lab.Track(key,()=>{
          int i=index();
          var row=i>=0&&i<grid.Items.Count?grid.ItemContainerGenerator.ContainerFromIndex(i) as DataGridRow:null;
          return (row??(FrameworkElement)grid,null);
        },()=>{
          int i=index();if(i<0||i>=grid.Items.Count)return;
          grid.ScrollIntoView(grid.Items[i]);
          if(grid.IsVisible)grid.Focus();
        });
      }
      FollowRow("role",roles,()=>0);FollowRow("action",actions,()=>0);FollowRow("hit",strikes,()=>First==null?-1:strikes.Items.IndexOf(First));
      var bottom=Split(false,axis,views,.48,132,117);
      var body=Docked(bottom,Col(top,inputs),statusLine);
      preparing=false;
      if(d["ran"].Yes()&&!lab.IsDemo&&Settings){
        _=lab.Work(async ct=>await Execute(ct,true));
      }
      return body;
    }
    internal void Locate(string id){
      if(id=="hit")views.SelectedIndex=0;
      if(id=="action"&&actions.Items.Count>0)actions.ScrollIntoView(actions.Items[0]);
      if(id=="role"&&roles.Items.Count>0)roles.ScrollIntoView(roles.Items[0]);
    }
    void Start(){
      if(lab.Working)return;
      // Ctrl + Enter reaches the window before the cell editor loses focus.
      if(!seconds.CommitInput()){lab.Tell("请修正模拟时长。");return;}
      if(actions.Items.Count>0&&actions.Columns.Last().GetCellContent(actions.Items[0]) is NumericField count&&!count.CommitInput()){
        lab.Tell("请修正战技的执行次数。");return;
      }
      if(!Settings){lab.Tell("本课需要时长 6 秒，并保留 1 次战技。");return;}
      _=lab.Work(ct=>Execute(ct,false));
    }
    internal async Task Execute(CancellationToken token,bool restore){
      var snapshot=w.plan.Copy();
      long revision=lab.PlanRevision;
      int ticket=++serial;
      sample=null;
      if(!restore)lab.Data["ran"]=false;
      unitCount=0;
      moveHit.IsEnabled=false;
      play.Content="停止模拟";
      statusLine.Text=restore?"正在复算检查点…":"正在运行这份练习轴…";
      try{
        var data=await lab.SimulateAsync(snapshot,token);
        if(!lab.Active||ticket!=serial||revision!=lab.PlanRevision||!J.DeepEquals(w.plan,snapshot)){
          statusLine.Text="运行时练习轴已变动。请重新运行。";return;
        }
        token.ThrowIfCancellationRequested();
        sampleRevision=revision;
        w.actual=snapshot;w.result=sample=data;w.dirty=false;
        w.BindReport();
        strip.Total=w.chart.Total;strip.Names=w.chart.Names;strip.Colors=w.chart.Colors;
        strip.Bars=w.chart.Bars;strip.Hits=w.chart.Hits;strip.Fit();
        unitCount=0;
        strikes.ItemsSource=strip.Hits;moveHit.IsEnabled=First!=null;
        var previous=restore?lab.Data["hit"].I(-1):-1;
        strikes.SelectedItem=strip.Hits.FirstOrDefault(h=>h.Index==previous);
        Seek(restore?lab.Data["frame"].I():0);
        if(restore&&OnHit)unitCount=Math.Clamp(lab.Data["unitCount"].I(),0,2);
        readout.Text=$"样本 1    F0 – F{strip.Total}    {strip.Hits.Length} 次命中";
        statusLine.Text=$"总伤害   {F(sample["total"].D(),2)}       每秒伤害   {F(sample["dps"].D(),2)}";
        Save();
      }catch(OperationCanceledException)when(token.IsCancellationRequested){
        if(lab.Active)statusLine.Text="模拟已停止。请重新运行。";
      }catch(Exception ex){
        
        statusLine.Text="模拟失败　"+ex.Message.Split('\n').FirstOrDefault();
      }finally{
        if(lab.Active&&ticket==serial){play.Content="运行模拟   Ctrl ↵";lab.Changed();}
      }
    }
    internal void SelectHit(Hit hit){
      if(hit==null)return;
      strikes.SelectedItem=hit;strikes.ScrollIntoView(hit);Seek(hit.Frame);
    }
    internal void Seek(int target){
      if(sample==null)return;
      w.Seek(target);strip.Center(w.current);
      if(!OnHit)unitCount=0;
      time.Text=$"F{w.current}    {w.current/60d:0.0000} s";
      if(views.SelectedIndex==1)Draw();
      lab.Changed();
    }
    void Draw(){
      if(sample==null)return;
      w.DrawFrame(frame,true);
      if(frame.Child is StackPanel p&&First?.Frame==w.current){
        p.Children.Insert(1,LessonText("当帧按命中日志统计，累计只计已结算伤害，可在同帧或稍后计入。本例前进一帧可看见变化。",Blue,12));
      }
    }
    internal LessonVerdict Read(string id){
      var done=LessonVerdict.Pass;var wait=LessonVerdict.Wait;
      if(!RightRole)return wait(roles.SelectedIndex<0?"还没有选中前台队员。":"当前选中了后台队员，请改选试作 · 霜印。");
      if(id=="role")return done("队员和角色编号相符。");
      if(!RightStep)return wait("请选中霜印的元素战技。");
      if(!Settings)return wait("这次试排需要 6 秒和 1 次战技。");
      if(id=="action")return done("循环区里有 1 次霜印战技。");
      if(sample==null)return wait("尚未得到练习结果，点击运行模拟。");
      if(!SamePlan)return wait("排轴在上次模拟后有改动，请重新运行。");
      if(!ValidRun)return wait("没有得到 361 帧和霜印的一次命中。请检查动作和时长。");
      if(id=="run")return done("样本 1 有 "+sample["frames"].AsArray().Count+" 帧，含起点和终点。");
      if(!OnHit)return wait(strikes.SelectedItem==null?"请在逐击伤害中选一行。":"播放头已离开该击，点击「定位到命中」。");
      if(id=="hit")return done($"F{First.Frame}   {First.Skill}   {First.Amount}");
      if(views.SelectedIndex!=1||frame.Child==null)return wait("在逐击伤害旁选择「逐帧」。");
      var f=sample["frames"][w.current];
      if(f[5].D()<=0||f[6]==null)return wait("当前帧没有对应的命中，请重新定位。");
      if(id=="frame")return done($"F{w.current}    当帧 {F(f[5].D(),2)}    累计 {F(f[6].D(),2)}");
      if(id=="units"&&unitCount==2&&strip.UseFrames)return done($"已回到帧，选中的命中仍在 F{w.current}。");
      return wait(strip.UseFrames?"当前刻度为帧，请先切换成秒。":"当前刻度为秒，请切回帧。");
    }
    internal async Task ShowExample(string id,CancellationToken ct){
      roles.SelectedIndex=0;
      if(id=="role")return;
      if(!Settings&&w.Steps.Count==1){
        w.plan["duration"]=6;w.Steps[0]["times"]=1;
        seconds.Text="6";actions.Items.Refresh();w.Mark();
      }
      actions.SelectedIndex=0;
      if(id=="action")return;
      if(!Settings){lab.Tell("先把练习轴恢复到 6 秒、1 次战技。");return;}
      await Execute(ct,false);ct.ThrowIfCancellationRequested();
      if(id=="run")return;
      views.SelectedIndex=0;SelectHit(First);
      if(id=="hit")return;
      views.SelectedIndex=1;
      if(id=="frame")return;
      units.SelectedIndex=1;units.SelectedIndex=0;
      await Task.Delay(560,ct);units.SelectedIndex=1;
    }
    internal string Summary(){
      if(!ValidRun)return lab.Data["summary"].Str() is {Length:>0} saved?saved:"尚未运行完整样本。可以回到「运行这份练习」继续。";
      var hit=First;
      return $"样本 1    F{hit.Frame}    {hit.Frame/60d:0.0000} 秒\n{hit.Skill}    {F(hit.Damage,2)}\n每秒伤害    {F(sample["dps"].D(),2)}\n\n队伍与环境 → 动作编辑器 → 运行模拟 → 逐击伤害 → 逐帧。";
    }
  }
}
