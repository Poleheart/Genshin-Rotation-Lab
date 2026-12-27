namespace Rotation;

partial class MainWin {
  sealed class TopicOptimize(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("optimize","优化与反演","先选合法暴击率强化方案，再用一条排轴拟合技能倍率、另一条轴检查误差。",10,l=>new TopicOptimize(l),[
      new("bounds","限定生之花的暴击率","将暴击率下限设在 11% 至 14% 之间，上限设为 16%，再检查可行范围。","填入 14、16 后点「检查范围」。其他三条固定。初始 3 条、强化 5 次，合计要有 8 个合法档位。","doc/圣遗物优化/0"),
      new("search","查看强化分配","把目标改为最大化 F0 的暴击率，运行优化，选中暴击率最高的候选。","只有生之花第 3 条副词条能变。观察候选表中的档位数和总值。暴击率的面板数值还包含其他装备。","doc/圣遗物优化/0"),
      new("fit","切换到参数反演","根据 F21 的累计伤害，拟合「凝霜」技能倍率。使用能覆盖半个百分点的步长。","在下方实验中选择元素战技和 0.5% 步长。反演只修改实验副本中的公开输入，保留正式配装。","doc/参数反演/1"),
      new("validation","用另一条排轴核验","打开独立验证轴的观测表，选中「凝霜命中伤害」，比较原始误差和拟合后误差。","验证轴先普攻三次，再施放元素爆发和两次战技。它没有参与拟合，观察伤害和秒伤能否同时吻合。","doc/参数反演/3")
    ],["07/train.json","07/verify.json","07/measurements.json"],!File.Exists(Path.Combine(Root,"core","optimizer.cjs"))?"缺少优化器组件。":null);
    static readonly string[] Objectives=["全队秒伤","F0 暴击率"];
    static readonly double[] Intervals=[1,.5,5];
    int Lower=>Int("low",0,25,0);
    int Upper=>Int("high",0,25,25);
    int Goal=>Int("goal",0,1,0);
    int Input=>Int("input",0,1,0);
    int Pitch=>Int("pitch",0,2,0);
    int View=>Int("view",0,1,0);
    J Bounds=>State["bounds"];
    J Search=>State["search"];
    J Study=>State["report"];
    J Variable=>Study?["variables"]?[0];
    bool Feasible=>Bounds!=null&&Lower is >=11 and <=14&&Upper==16&&Bounds["total"].I()==8&&
        Bounds["size"].I()>=2&&Bounds["ranges"][2][0]["min"].D()>=Lower&&Bounds["ranges"][2][0]["max"].D()<=Upper;
    bool Chosen=>Feasible&&Search!=null&&Goal==1&&State["pick"].I(-1)==0&&
        Search["finalists"][0]["patch"][0]["proof"].AsArray().Sum(p=>p.AsArray().Count)==Bounds["total"].I()&&
        Search["finalists"][0]["vals"][0].D()>Search["base"][0].D();
    bool Solved=>Study!=null&&Variable["slot"].Str()=="skill"&&Variable["step"].D()==.5&&
        Study["training"]["fit"]["within"].I()==1&&Study["training"]["fit"]["loss"].D()<Study["training"]["base"]["loss"].D();
    bool Validated=>Solved&&View==1&&State["verifyLabel"].Str()=="凝霜命中伤害"&&
        Study["validation"]["hash"].Str()!=Study["training"]["hash"].Str()&&
        Study["validation"]["fit"]["within"].I()==Study["validation"]["goals"].AsArray().Count;
    static Obj Formal(){
      // The fitted experiment uses its own unmodified 07 plans. The equipment
      // exercise uses a known +20 flower with a fully legal starting allocation.
      var p=Sample("07/train");
      p["team"][0]["pieces"][0]["subs"]=new Arr(new Arr("atk%",5.25),new Arr("cd",12.44),new Arr("cr",14.39),new Arr("er",6.48));
      p["title"]="霜脉 · 圣遗物强化练习";return p;
    }
    internal override void Begin(){State["hasAxis"]=false;Lab.SetPlan(Formal());}
    internal override string Summary()=>Validated&&Chosen?
      $"本次推荐的生之花暴击率为 {Search["finalists"][0]["patch"][0]["subs"][2][1]}%。独立实验拟合的凝霜倍率为 {Variable["best"]}%。验证轴三项读数均在容差内。":
      "强化只在合法副词条中搜索。反演只改变实验副本的公开参数。";
    internal override LessonVerdict Evaluate(string step){
      if(step=="bounds"||!Feasible)return Need(Feasible,$"共 {Bounds?["size"]} 种合法取值。实际最大值 {Bounds?["ranges"]?[2]?[0]?["max"]}%。",
          Lower>Upper?"下限不能高于上限。":Lower is <11 or >14||Upper!=16?"请将下限设在 11 至 14 之间，上限设为 16。":"用优化器检查强化分配。");
      if(step=="search"||!Chosen)return Need(Chosen,"已选中最高 F0 暴击率的合法分配，三个固定副词条保持原值。",
          Goal!=1?"将优化目标切换到 F0 暴击率。":Search==null?"请开始优化。":"选中表中 F0 暴击率最高的候选。");
      if(step=="fit"||!Solved)return Need(Solved,"凝霜倍率由 "+Variable?["value"]+"% 拟合为 "+Variable?["best"]+"%，练习配装未更改。",
          Input!=1?"F21 时元素爆发还未施放，选择凝霜的元素战技。":Pitch!=1?"用 0.5% 步长覆盖更细的倍率。":"请运行参数反演。");
      return Need(Validated,Summary(),View==0?"切换到「独立验证轴」。":"请选中验证轴的「凝霜命中伤害」。");
    }
    Obj Query(bool bounds){
      Obj goal=Goal==0?new(){["kind"]="stat",["path"]=new Arr("dps","mean")}:
        new(){["kind"]="frame",["frame"]=0,["path"]=new Arr(6,0,12)};
      goal["label"]=Objectives[Goal];goal["mode"]="max";goal["value"]=0;goal["weight"]=1;
      var flower=new Obj{["who"]=0,["slot"]=0,["star"]=5,["level"]=20,["initial"]=3,
        ["vars"]=new Arr(new Obj{["row"]=2,["key"]="cr",["min"]=Lower,["max"]=Upper})};
      return new(){["cmd"]=bounds?"bounds":"optimize",["plan"]=Formal(),["settings"]=new Obj{
        ["seed"]=41371,["budget"]=16,["samples"]=1,["verify"]=1,["pieces"]=new Arr(flower),["goals"]=new Arr(goal)}};
    }
    async Task<J> Execute(Obj query,CancellationToken ct){
      using var cancel=CancellationTokenSource.CreateLinkedTokenSource(ct,Lab.Token);
      cancel.Token.ThrowIfCancellationRequested();
      var value=await OptimizeRequest(query,cancel.Token,progress=>{
        if(!cancel.IsCancellationRequested)Tell($"{progress["stage"]}　{progress["done"]} / {progress["limit"]}");
      });
      cancel.Token.ThrowIfCancellationRequested();
      return value;
    }
    async Task Optimize(bool check,CancellationToken ct){
      if(Lower>Upper){Tell("暴击率的下限高于上限，请交换两个数。",true);return;}
      if(!check&&!Feasible){Tell("请先检查生之花的可行范围。",true);return;}
      J result;
      try{result=await Execute(Query(check),ct);}
      catch(Exception e) when(check&&!ct.IsCancellationRequested&&e is not OperationCanceledException){
        State.Remove("bounds");Tell("范围检查未通过　"+e.Message,true);Lab.Changed();return;
      }
      if(check)State["bounds"]=result[0].Copy();
      else {State["search"]=result.Copy();State.Remove("pick");}
      Redraw();Lab.Changed();
      Tell(check?"已按初始条数和可行档位检查范围。":"本次共计算 "+result["count"]+" 个候选。点一行查看强化分配。");
    }
    async Task Fit(CancellationToken ct){
      var study=FitPane.Example();
      var vars=study["settings"]["variables"];
      var info=await Execute(new(){["cmd"]="fit-catalog",["plan"]=study["plan"].Copy()},ct);
      var param=info["parameters"].AsArray().Single(p=>p["slot"].Str()==(Input==0?"burst":"skill"));
      vars[0]["id"]=param["id"].Copy();vars[0]["step"]=Intervals[Pitch];
      study["cmd"]="fit";
      var report=(await Execute(study.AsObject(),ct))["report"];
      ct.ThrowIfCancellationRequested();
      State["report"]=report.Copy();State["view"]=0;State.Remove("verifyLabel");Redraw();
      Tell(Solved?"拟合完成。现在切换到没有参与搜索的验证轴。":"本次拟合未达到演示观测，请检查参数和步长。",!Solved);
      Lab.Changed();
    }
    FrameworkElement Candidates(){
      var box=Col();
      if(Bounds!=null){
        var range=Bounds["ranges"][2][0];
        box.Children.Add(T($"可行暴击率 {range["min"]}% 至 {range["max"]}%　·　{Bounds["size"]} 种分配　·　共 {Bounds["total"]} 档",Green));
      }
      if(Search==null)return box;
      var results=Search["finalists"].AsArray();
      var table=Anchor("leaders",Accessible(Table(("候选","Index",60),("词条 %","Sub",76),(Objectives[Goal],"Goal",108),("暴击率档位","Proof",0)),"合法强化分配"));
      table.ItemsSource=results.Select((r,i)=>{
        var pick=r["patch"][0];
        return new{Index=i+1,Sub=pick["subs"][2][1].D(),Goal=F(r["vals"][0].D(),2)+(Goal==1?"%":""),
          Proof=string.Join(" + ",pick["proof"][2].AsArray().Select(x=>x.Str()))};
      }).ToList();
      var proof=Para("",Green);table.Height=133;table.SelectionUnit=DataGridSelectionUnit.FullRow;
      void Select(int i){
        if(i<0||i>=results.Count)return;
        var choice=results[i];
        proof.Text="档位数　"+string.Join(" / ",choice["patch"][0]["proof"].AsArray().Select(p=>p.AsArray().Count))+
          "　　"+Objectives[Goal]+"　"+F(Search["base"][0].D(),2)+" → "+F(choice["vals"][0].D(),2)+"　·　档位先相加，副词条显示值再取一位小数";
      }
      table.SelectedIndex=State["pick"].I(-1);Select(table.SelectedIndex);
      table.SelectionChanged+=(_,_)=>{
        if(!Lab.Active||Search==null||table.SelectedIndex<0)return;
        State["pick"]=table.SelectedIndex;Select(table.SelectedIndex);Lab.Changed();
      };
      box.Children.Add(table);box.Children.Add(proof);
      return box;
    }
    FrameworkElement Errors(){
      if(Study==null)return Para("实验恢复随包原始配装，只改公开倍率。",Dim);
      var result=Study[View==1?"validation":"training"];var original=result["base"]["rows"].AsArray();var fit=result["fit"]["rows"].AsArray();
      var table=Anchor("errors",Accessible(Table(("观测","Name",0),("参考","Target",91),("拟合值","Value",99),("原误差","Base",94),("现误差","Error",90)),"独立实验的误差对照"));
      table.Height=View==0?73:130;table.SelectionUnit=DataGridSelectionUnit.FullRow;
      table.ItemsSource=fit.Select((r,i)=>new{Name=r["label"].Str(),Target=F(r["expected"].D(),3),
        Value=F(r["actual"].D(),3),Base=F(original[i]["error"].D(),3),Error=F(r["error"].D(),4)}).ToList();
      if(View==1)table.SelectedIndex=fit.ToList().FindIndex(r=>r["label"].Str()==State["verifyLabel"].Str());
      table.SelectionChanged+=(_,_)=>{
        if(!Lab.Active||View!=1||table.SelectedIndex<0)return;
        State["verifyLabel"]=fit[table.SelectedIndex]["label"].Str();if(Validated)Tell(Summary());Lab.Changed();
      };
      string order=View==0?"E → 2A → Q":"3A → Q → 2E";
      return Col(Wrap(T(Variable["place"]+"　"+Variable["value"]+"% → "+Variable["best"]+"%",Green),
        T(order+"　·　种子 "+result["seed"]+"　·　容差内 "+result["fit"]["within"]+" / "+fit.Count,Dim)),table);
    }
    protected override UIElement Draw(){
      var panel=Block(Candidates(),Back);var errors=Block(Errors(),Back);
      void Invalidate(bool bounds){
        if(bounds)State.Remove("bounds");
        State.Remove("search");State.Remove("pick");panel.Child=Candidates();
        Tell("范围或目标已改变。请再检查或运行优化。",true);
      }
      void ResetExperiment(){
        State.Remove("report");State.Remove("verifyLabel");errors.Child=Errors();
        Tell("实验输入已改变，需要重新反演。",true);
      }
      var training=Choice("view","误差来源",["拟合轴","独立验证轴"],0,()=>{
        errors.Child=Errors();
        Tell(View==1?"验证轴未参与搜索。请比较「凝霜命中伤害」的两列误差。":"在拟合轴比较 F21 的参考与拟合伤害。");
      },132);
      var source=Sample("07/measurements")["settings"]["goals"][0];
      return Scroll(Col(Heading("01  ·  圣遗物优化","霜脉　生之花　5★ +20　初始 3 条　仅第 3 条暴击率可变"),
        Para("固定词条　攻击力 5.25%　暴击伤害 12.44%　元素充能效率 6.48%　　原暴击率 14.39%",Dim),
        Wrap(T("下限 %"),Count("low","暴击率下限",0,25,0,()=>Invalidate(true)),T("上限 %"),Count("high","暴击率上限",0,25,25,()=>Invalidate(true)),
          Job("bounds","检查范围",ct=>Optimize(true,ct),false)),
        Wrap(T("最大化"),Choice("goal","优化目标",Objectives,0,()=>Invalidate(false),142),Job("search","开始优化",ct=>Optimize(false,ct))),
        panel,Heading("02  ·  参数反演","独立实验  ·  使用随包观测，结果不写回装备或角色"),
        Para($"拟合轴 E → 2A → Q　　F{source["frame"]} 参考累计伤害 {source["value"]}　　倍率搜索区间 100% 至 300%",Dim),
        Wrap(Choice("input","实验公开参数",["元素爆发  ·  冰河","元素战技  ·  凝霜"],0,ResetExperiment,174),
          T("步长"),Choice("pitch","倍率步长",["1%","0.5%","5%"],0,ResetExperiment,84),Job("fit","开始反演",Fit)),
        Wrap(T("误差来源"),Anchor("validation",training)),errors));
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      if(step=="bounds"||!Feasible){
        State["low"]=14;State["high"]=16;State.Remove("search");State.Remove("pick");
        await Optimize(true,ct);
      }
      if(step=="bounds")return;
      if(step=="search"||!Chosen){
        State["goal"]=1;await Optimize(false,ct);
        ((DataGrid)Lab.Find("leaders")).SelectedIndex=0;
      }
      if(step=="search")return;
      if(step=="fit"||!Solved){
        State["input"]=1;State["pitch"]=1;
        await Fit(ct);
      }
      if(step=="validation"){
        ((ComboBox)Lab.Find("view")).SelectedIndex=1;
        ((DataGrid)Lab.Find("errors")).SelectedIndex=Study["validation"]["fit"]["rows"].AsArray().ToList().FindIndex(x=>x["label"].Str()=="凝霜命中伤害");
      }
    }
    internal override async Task Verify(CancellationToken ct){
      Require(Validated&&Chosen,"未验证两份互相独立的成果。");
      Require(J.DeepEquals(Lab.Plan["team"],Formal()["team"]),"实验改动了练习配装。");
      var wrong=Query(true);
      wrong["settings"]["pieces"][0]["vars"][0]["key"]="hp";
      bool caught=false;
      try{await Execute(wrong,ct);}catch(Exception e) when(e.Message.Contains("主词条")){caught=true;}
      Require(caught,"与主词条冲突的副词条应当被拒绝。");
    }
  }
}
