namespace Rotation;

partial class MainWin {
  sealed class TopicElements(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("elements","元素与反应","用相同种子比较原生融化与辉光，再交换先后手观察灼辉消耗。",6,l=>new TopicElements(l),[
      new("base","记录原生对照","保留凯亚先手，运行一次原生规则。","点「同种子模拟」。先看第二次命中的反应和命中后残留。","reaction/melt"),
      new("direct","查灼辉的剩余附着","启用辉光示例。保持凯亚在前，模拟后选中第二击的「触发反应」记录。","本示例把凯亚这次冰附着替换为辉光。选中事件表里的触发步骤，核对消耗前后的元素量。","doc/元素与反应/0"),
      new("reverse","比较反向触发","保持辉光规则，将前两次元素战技交换为班尼特先手。重新模拟并选中反向触发记录。","只需调整出手顺序。比较前后两次记录的后手元素、触发帧和残留量。","doc/元素与反应/0"),
      new("reset","切回原生并复测","将顺序还原为凯亚先手，切回原生规则。再运行一次，确认逐帧和逐击结果一致。","原版节点集和原生模式是两个选项。这里选「原生规则」，保留种子和最初的动作顺序。","doc/元素与反应/0")
    ],["06/lumen-plan.json"]);
    static readonly string[] Cases=["baseline","before","after","repeat"];
    static string HeadingFor(string key)=>key switch{"baseline"=>"原生基线","before"=>"辉光先手","after"=>"火先手","repeat"=>"还原复测",_=>"原生  ·  火先手"};
    bool Custom=>Int("rule",0,1,0)==1;
    bool Reverse=>Int("order",0,1,0)==1;
    string Selected=>Custom?(Reverse?"after":"before"):Reverse?"other":State["baseline"]==null?"baseline":"repeat";
    string Showing=>State["show"].Str();
    J Last=>Showing.Length>0?State[Showing]:null;
    readonly Border panel=Block(null,Back);
    static string Element(string id)=>id switch{"pyro"=>"火","cryo"=>"冰","lumen"=>"辉光",_=>id};
    static string Units(J v)=>v.D().ToString("0.######")+" U";
    static string Line(J x)=>x==null?"":$"{Element(x["aura"].Str())}附着　{Units(x["before"])} → {Units(x["after"])}";
    bool Baseline=>State["baseline"] is J a&&a["mark"].Str()=="融化"&&a["left"].Str()=="";
    bool Inspected(string key)=>State[key] is J report&&report["row"] is J x&&x["kind"].Str()=="reaction"&&x["reaction"].Str()=="flare"&&
        x["reverse"].Yes()==(key=="after")&&x["aura"].Str()==(key=="after"?"pyro":"lumen")&&x["applied"].Yes()&&
        report["seen"].I(-1)==x["seq"].I()&&x["before"].D()>x["after"].D()&&x["after"].D()>0;
    bool Equal=>Baseline&&State["repeat"]?["digest"].Str()==State["baseline"]["digest"].Str();
    internal override string Summary()=>Equal&&Inspected("before")&&Inspected("after")?
      "辉光先手留下 "+Units(State["before"]["row"]["after"])+" 辉光。火先手留下 "+Units(State["after"]["row"]["after"])+" 火。还原后逐击和逐帧均与基线一致。":"完成正向与反向触发后，切回原生复测。";
    internal override LessonVerdict Evaluate(string step)=>step switch{
      "base"=>Need(Baseline&&!Custom&&!Reverse,"原生触发融化，第二击后没有残留附着。","请先还原为凯亚先手，使用原生规则模拟。"),
      "direct" or "reverse"=>CheckDirection(step=="reverse"),
      _=>Need(!Custom&&!Reverse&&Showing=="repeat"&&Inspected("before")&&Inspected("after")&&Equal,Summary(),
        !Inspected("before")||!Inspected("after")?"还有触发记录未核对。":Custom?"当前仍在使用辉光示例。":Reverse?"请回到凯亚先手。":!Equal?"需要以初始顺序重跑原生规则。":"重新运行一次原生对照。")
    };
    LessonVerdict CheckDirection(bool reverse){
      string key=reverse?"after":"before";
      if(!Baseline)return LessonVerdict.Wait("请先记录原生基线。");
      if(!Custom)return LessonVerdict.Wait("这一步需要辉光示例。");
      if(Reverse!=reverse)return LessonVerdict.Wait(reverse?"请让班尼特先手。":"请让凯亚先手。");
      if(Showing!=key)return LessonVerdict.Wait("设置已改，需重新模拟。");
      return Need(Inspected(key),Line(State[key]?["row"]),"请在下方记录中选中第二击的触发反应。");
    }
    Obj Draft(){
      var plan=Sample("06/lumen-plan");
      if(!Custom)plan.Remove("elementRules");
      if(Reverse){
        var list=plan["steps"].AsArray();
        var first=list[0].Copy();list[0]=list[1].Copy();list[1]=first;
      }
      return plan;
    }
    internal override void Begin(){Lab.SetPlan(Draft());}
    static string Fingerprint(J result){
      var bytes=JsonSerializer.SerializeToUtf8Bytes(new[]{result["frames"],result["hits"],result["bars"],result["events"]});
      return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }
    async Task Calculate(CancellationToken ct){
      string mode=Selected;var plan=Draft();
      var result=await Lab.SimulateAsync(plan,ct);
      ct.ThrowIfCancellationRequested();if(mode!=Selected)return;
      var pair=result["hits"].AsArray().Take(2).ToArray();
      Require(pair.Length==2,"练习需要前两次命中，请重试。");
      int first=pair[0][0].I(),trigger=pair[1][0].I();
      string Left(int f)=>result["frames"][f][8][0][1].Str();
      var report=new Obj{["first"]=first,["initial"]=Left(first),["time"]=trigger,["mark"]=pair[1][4].Str(),
        ["element"]=pair[1][3].Str(),["left"]=Left(trigger),["damage"]=pair[1][7].D(),["digest"]=Fingerprint(result)};
      if(Custom){
        var trace=result["elementRun"]["records"].AsArray().Where(x=>x["hit"].I()==2).ToList();
        report["rows"]=new Arr(trace.Select(x=>x.Copy()).ToArray());
        report["row"]=trace.SingleOrDefault(x=>x["kind"].Str()=="reaction")?.Copy();
        Require(report["row"]!=null,"第二击没有灼辉触发记录，检查样例规则。");
      }
      Lab.SetPlan(plan);State[mode]=report;State["show"]=mode;
      Display();Lab.Changed();
    }
    void Display(){
      var rows=Col(Heading("同种子对照","固定种子 43061　·　只改变辉光规则和前两次战技顺序"));
      foreach(var key in Cases.Append("other")){
        if(State[key] is not J entry)continue;
        string aura=entry["left"].Str();string s=string.IsNullOrEmpty(aura)?"无附着":aura;
        rows.Children.Add(Wrap(T(HeadingFor(key),key==Showing?Green:Dim,13,true),T($"F{entry["first"]}　{entry["initial"]}"),T("→",Dim),
          T($"F{entry["time"]}　{entry["element"]}　{entry["mark"]}",Gold),T("残留 "+s,Blue),T("伤害 "+F(entry["damage"].D(),2),Dim)));
      }
      panel.Child=rows;
      if(Last?["rows"] is Arr trace){
        rows.Children.Add(Heading("第二击  ·  实际执行顺序","选择一行查看对应的读数"));
        var table=Anchor("trace",Accessible(Table(("序号","Index",60),("帧","Frame",65),("步骤","Name",0),("后手","Element",80),("原附着","Aura",78)),"辉光节点记录"));
        table.Height=168;table.SelectionUnit=DataGridSelectionUnit.FullRow;
        var items=trace.Select(x=>new{Index=x["seq"].I(),Frame=x["frame"].I(),
          Name=x["kind"].Str() switch{"hit"=>"命中","permit"=>"允许附着","reaction"=>x["reverse"].Yes()?"触发反应 · 反向":"触发反应 · 灼辉","settle"=>"伤害结算",_=>x["kind"].Str()},
          Element=Element(x["element"].Str()),Aura=Element(x["aura"].Str())}).ToList();
        var caption=Para("",Green);
        string track=Showing;
        table.ItemsSource=items;
        void Inspect(int index,bool commit){
          if(index<0||index>=items.Count||track!=Showing||!Lab.Active)return;
          var raw=trace[index];
          caption.Text=raw["kind"].Str()=="reaction"?Line(raw)+"。消耗 "+Units(raw["before"].D()-raw["after"].D())+"。":
            $"{items[index].Name}　·　目标 {raw["target"]}　·　F{raw["frame"]}";
          if(commit){Last["seen"]=raw["seq"].I();Lab.Changed();}
        }
        int saved=items.FindIndex(t=>t.Index==Last["seen"].I(-1));
        if(saved>=0){table.SelectedIndex=saved;Inspect(saved,false);}
        table.SelectionChanged+=(_,_)=>Inspect(table.SelectedIndex,true);
        rows.Children.Add(table);rows.Children.Add(caption);
      }
      if(Showing=="repeat")Tell(Equal?"已逐项匹配全轴帧、动作条、命中和事件。":"还原结果与原生基线不同。",!Equal);
      else Tell(Last==null?"运行后查看每次命中的附着变化。":"上表保留对照记录，下方展示最近一次模拟。");
    }
    protected override UIElement Draw(){
      if(panel.Parent is Panel old)old.Children.Remove(panel);
      void Changed(){Tell("设置已改变。请运行后核对新的触发记录。",true);}
      var order=Choice("order","施放顺序",["凯亚 → 班尼特","班尼特 → 凯亚"],0,Changed,144);
      var mode=Choice("rule","规则",["原生规则","辉光示例"],0,Changed);
      Display();
      return Scroll(Col(Heading("元素与反应  ·  训练木桩","先手与后手各施放一次元素战技，后续动作不变。"),
        Wrap(Anchor("direct",mode),Anchor("reverse",order),Anchor("base",Job("reset","同种子模拟",Calculate))),panel));
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      async Task Apply(int rule,int sequence){
        State["rule"]=rule;State["order"]=sequence;await Calculate(ct);
        if(rule==1){
          var table=(DataGrid)Lab.Find("trace");
          table.SelectedIndex=Last["rows"].AsArray().ToList().FindIndex(x=>x["kind"].Str()=="reaction");
        }
      }
      if(step=="base"||!Baseline)await Apply(0,0);
      if(step=="base")return;
      if(step=="direct"||!Inspected("before"))await Apply(1,0);
      if(step=="direct")return;
      if(step=="reverse"||!Inspected("after"))await Apply(1,1);
      if(step=="reset")await Apply(0,0);
    }
    internal override async Task Verify(CancellationToken ct){
      Require(Equal&&Inspected("before")&&Inspected("after"),"没有完成灼辉与基线对照。");
      State["order"]=1;await Calculate(ct);
      Require(Showing=="other"&&!Evaluate("reset").Done&&State["other"]["digest"].Str()!=State["baseline"]["digest"].Str(),"相反顺序不能覆盖基线。");
    }
  }
}
