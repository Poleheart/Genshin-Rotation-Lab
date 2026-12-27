namespace Rotation;

partial class MainWin {
  sealed class TopicBuff(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("buff","装备与 Buff","给生之花挂一个修改器。比较清除叠层组、刷新同一实例和写入存储值。",8,l=>new TopicBuff(l),[
      new("connect","修好缺失的执行线","把获得一层的继续接到创建 Buff 的执行端口，选择「只创建」，模拟并定位修正来源。","只连层数这条数据线不会创建实例。拖动金色端口或依次点两端。模拟后点「查看来源」。","faq/noflow"),
      new("clear","清层后检查精通","在第 60 帧清除叠层组，模拟后在逐帧表里选中 F60。","本例在创建时存下层数乘以 30，没有勾选随触发层移除。查看层数归零后元素精通是否立即归零。","faq/mod"),
      new("renew","刷新同一实例","改为在 F60 刷新本次实例，重新模拟并选中原到期帧 F120。","刷新将期限重新设为 120 帧。检查同一实例在 F120 还有多少帧，比较清层时的读数。","node/refreshBuff"),
      new("write","改数值，保留期限","在 F60 写入存储值。把新值调到 30 以上，模拟并选中 F60 的读数。","写入的是第一条修正的存储值。看清它的到期帧，与「刷新本次实例」对照。","node/writeBuff")
    ],["03F/frost-plan.json"]);

    static readonly string[] Operations=["只创建","清除叠层组","刷新本次实例","写入存储值"];
    static readonly int[] Readouts=[0,59,60,119,120,179,180];
    int Mode=>Int("mode",0,3,0);
    int Amount=>Int("amount",0,300,30);
    static string DataKey(int index)=>"case."+index;
    J SampleAt(int i)=>State[DataKey(i)];
    J Latest=>Int("last",-1,3,-1) is int n&&n>=0?SampleAt(n):null;
    bool Connected=>Flag("connected");
    bool Current=>Latest!=null&&Connected&&Latest["mode"].I()==Mode&&(Mode!=3||Latest["amount"].I()==Amount);
    BlueprintDoc graph;
    static Wire Link(BlueprintDoc d)=>new(d.Nodes.Single(n=>n.Id=="gain"),"then",d.Nodes.Single(n=>n.Id=="grant"),"in",d.Links);
    internal override void Begin()=>Lab.SetPlan(Plan());
    static Obj Plan(){
      var p=Sample("03F/frost-plan");p["fixedSeed"]=57301;p["iterations"]=1;p["duration"]=5;p["cycles"]=1;
      p["title"]="生之花 · 霜印试炼";p["steps"]=new Arr(ActionRow("skill"));
      return p;
    }
    BlueprintDoc Source(){
      var d=ModifierExamples.Typed(ModSignature.Panel,"em",30);
      d.Gear=new(){Id=GearDefinition.NewId(),Revision=1};
      d.Name="生之花 · 初霜";
      d.Nodes.Single(n=>n.Id=="value").Unit="number";
      var grant=d.Nodes.Single(n=>n.Id=="grant");grant.Duration=120;grant.Key="初霜";grant.Name="创建 Buff · 初霜";
      d.Nodes.AddRange([
        new(){Id="layer",Type="stackGroup",Name="印记",Key="mark",Max=3,Duration=360},
        new(){Id="gain",Type="addStack",Name="获得一层"},
        new(){Id="product",Type="multiply",Name="层数 × 30"},
        new(){Id="amount",Type="asAmount",Name="数值转基础量"}
      ]);
      d.Links.RemoveAll(x=>x.From.Node is "begin" or "value");
      void L(string a,string b,string c,string e)=>BuffClosure.Link(d,a,b,c,e);
      L("begin","then","gain","in");L("layer","reference","gain","target");
      L("layer","count","product","a");L("value","value","product","b");L("product","product","amount","a");L("amount","value","port","value");
      Link(d).Set(Connected);
      if(Mode>0){
        d.Nodes.Add(new(){Id="delay",Type="timer",Delay=60,Name="60 帧后"});
        L("grant","then","delay","in");
        d.Nodes.Add(new(){Id="change",Name=Operations[Mode],Type=Mode switch{
          1=>"resetStacks",2=>"refreshBuff",_=>"writeBuff"
        },Key=Mode==3?"first":"",Duration=Mode==2?120:0});
        L("delay","then","change","in");
        if(Mode==1)L("layer","reference","change","target");
        else{
          d.Nodes.Add(new(){Id="current",Name="查询初霜",Type="buffQuery"});
          L("grant","key","current","target");L("current","ref","change","target");
          if(Mode==3){
            d.Nodes.Add(new(){Id="new",Type="input",Name="精通存储值",Value=Amount,Unit="number"});
            L("new","value","change","value");
          }
        }
      }
      return d;
    }
    void SetConnected(bool yes){
      Link(graph).Set(yes);
      State["connected"]=Link(graph).Connected;
      State.Remove("last");
      for(int i=0;i<4;i++)State.Remove(DataKey(i));
      Tell(Connected?"执行线已接好。请选择要比较的操作并模拟。":"执行线已断开，数值线保留。",!Connected);
      Redraw();Lab.Changed();
    }
    async Task Calculate(CancellationToken ct){
      if(!Connected){Tell("先接入创建 Buff 的执行端口。",true);return;}
      var pkg=new GearPackage{Graph=Source()};
      Require(Link(pkg.Graph).Connected,"创建节点尚未接入执行流。");
      pkg.Compile(Lab.Catalog);
      var mount=GearDefinition.Instance(pkg.Snapshot);var plan=Plan();
      plan["team"][0]["pieces"][0]["modifiers"]=new Arr(mount);
      int mode=Mode,amount=Amount;
      var result=await Trace(plan,ct,215);
      ct.ThrowIfCancellationRequested();if(mode!=Mode||amount!=Amount)return;
      var trace=result["trace"];var rows=trace["entries"].AsArray().Where(r=>r["mount"].Str()==mount["mount"].Str()).ToArray();
      var created=rows.Single(r=>r["kind"].Str()=="grant"&&r["key"].Str()=="grant");
      var expiry=rows.Single(r=>r["kind"].Str()=="expire"&&r["instance"].I()==created["instance"].I());
      var bind=rows.Single(r=>r["kind"].Str()=="modifier"&&r["state"].Str()=="bind"&&r["port"].Str()=="panel.stat.em");
      var sources=new TraceSources(plan,trace,Lab.Catalog);
      var src=sources.Assets[bind["asset"].Str()];
      Require(src.Match(pkg.Graph),"本次装备图与结算快照不一致。");
      var location=src.Locate(bind["path"].Str(),bind["definition"].Str(),"","","");
      Require(location?.Node==bind["definition"].Str(),"没有找到实际生效的精通修正。");
      var change=rows.FirstOrDefault(x=>x["frame"].I()==60&&x["kind"].Str()==(mode switch{1=>"stack",2=>"refresh",3=>"store",_=>""}));
      Require(mode==0||change!=null,"F60 没有对应的执行记录。");
      int end=expiry["frame"].I();double Em(int f)=>result["frames"][f][7][0][10].D();
      var observations=new Arr();
      foreach(var f in Readouts){
        var counter=rows.LastOrDefault(x=>x["kind"].Str()=="stack"&&x["frame"].I()<=f);
        int until=mode==2&&f<60?created["frame"].I()+created["value"].I():end;
        observations.Add(new Obj{["time"]=f,["count"]=counter?["after"].I(),["remaining"]=Math.Max(0,until-f),
          ["em"]=Em(f),["gain"]=Math.Round(Em(f)-Em(210),3)});
      }
      var report=new Obj{["mode"]=mode,["amount"]=amount,["name"]=bind["provider"].Str(),["node"]=location.Node,
        ["binding"]=bind["bindingId"].I(),["instance"]=bind["instance"].I(),["lifespan"]=created["value"].I(),["end"]=end,
        ["note"]=change?["note"].Str(),["before"]=change?["before"].Copy(),["after"]=change?["after"].Copy(),
        ["same"]=change?["instance"].I()==bind["instance"].I(),["rows"]=observations};
      Lab.SetPlan(plan);State[DataKey(mode)]=report;State["last"]=mode;
      Tell(Operations[mode]+"　·　请查看修正来源和逐帧变化。");
      Redraw();Lab.Changed();
    }
    static J At(J r,int f)=>r?["rows"]?[Array.IndexOf(Readouts,f)];
    bool Evidence(int mode){
      var s=SampleAt(mode);
      if(s==null||s["node"].Str()!="port"||s["binding"].I()<=0||s["instance"].I()<=0||s["lifespan"].I()!=120||
          At(s,0)["gain"].D()!=30||At(s,180)["gain"].D()!=0)return false;
      bool Inspected(int f)=>s["seen"].I(-1)==f;
      return mode switch{
        0=>s["show"].Yes()&&s["end"].I()==120,
        1=>Inspected(60)&&At(s,60)["count"].I(-1)==0&&At(s,60)["gain"].D()==30&&s["before"].I()==1&&s["end"].I()==120,
        2=>Inspected(120)&&s["same"].Yes()&&At(s,120)["gain"].D()==30&&s["end"].I()==180&&At(s,120)["remaining"].I()==60,
        3=>Inspected(60)&&s["same"].Yes()&&s["amount"].I()>30&&s["after"].D()==s["amount"].I()&&
              At(s,60)["gain"].D()==s["amount"].I()&&s["end"].I()==120,
        _=>false
      };
    }
    internal override void Locate(string id)=>base.Locate(id=="write"&&Mode!=3?"mode":id);
    internal override LessonVerdict Evaluate(string step){
      int mode=step switch{"connect"=>0,"clear"=>1,"renew"=>2,_=>3};
      if(!Connected)return LessonVerdict.Wait("获得一层后没有调用创建 Buff。请连接金色执行端口。");
      if(mode!=Mode)return LessonVerdict.Wait("切换到「"+Operations[mode]+"」再模拟。");
      if(!Current)return LessonVerdict.Wait("设置已变化，请模拟当前的修改器。");
      if(mode==3&&Amount<=30)return LessonVerdict.Wait("原始精通加成为 30。请输入大于 30 的新值再模拟。");
      if(!Evidence(mode))return LessonVerdict.Wait(mode switch{0=>"请点「查看来源」，核对生之花上的绑定。",
        2=>"在下方逐帧表选择 F120，查看原到期时刻的读数。",_=>"在下方逐帧表选择 F60，查看修改当帧。"});
      return LessonVerdict.Pass(mode switch{0=>"生之花已创建初霜，为角色提供 30 点元素精通。",1=>"叠层已清空，初霜仍提供 30 点元素精通，持续至 F120 前。",
        2=>"同一实例刷新后在 F120 剩余 60 帧。",_=>"存储值已改为 "+Amount+"，原到期帧仍为 F120。"});
    }
    internal override string Summary()=>Enumerable.Range(0,4).All(Evidence)?
      $"清层后仍有 30 点精通。刷新延至 F{SampleAt(2)["end"]}。改写存储值后提供 {SampleAt(3)["amount"]} 点精通，到 F{SampleAt(3)["end"]} 结束。":"对照叠层数、修正数值与实例期限。";
    string SourceInfo()=>Latest==null?"":$"{Latest["name"]}　·　初霜 #{Latest["instance"]}　·　绑定 #{Latest["binding"]}　·　元素精通　·　F{Latest["end"]} 到期";
    string ChangeInfo(){
      if(Latest==null)return "选定操作后模拟。每种操作保留最近一次对照。";
      return Latest["mode"].I() switch{
        1=>"F60　叠层数 "+Latest["before"]+" → "+Latest["after"],
        2=>"F60　到期帧 F"+Latest["before"]+" → F"+Latest["after"],
        3=>"F60　存储值 "+Latest["before"]+" → "+Latest["after"],
        _=>"创建时按层数 × 30 取值。只创建时持续 120 帧。"
      };
    }
    void Reveal(){
      if(!Current){Tell("先用当前设置运行模拟。",true);return;}
      Latest["show"]=true;Redraw();Lab.Changed();
    }
    FrameworkElement Results(){
      var table=Anchor("samples",Accessible(Table(("帧","Frame",65),("叠层数","Stacks",70),("剩余帧","Time",82),("精通","Mastery",80),("本次增量","Buff",80),("记录","Note",0)),"初霜实例与元素精通"));
      table.Height=239;table.SelectionUnit=DataGridSelectionUnit.FullRow;
      var works=Col();
      foreach(int i in Enumerable.Range(0,4)){
        if(SampleAt(i) is not J s)continue;
        works.Children.Add(T(Operations[i]+"　　F60  +" +At(s,60)["gain"]+"　　F120  +"+At(s,120)["gain"]+"　　到期 F"+s["end"],Latest==s?Green:Dim));
      }
      var recent=Latest;
      if(recent!=null){
        table.ItemsSource=recent["rows"].AsArray().Select(p=>new{Frame="F"+p["time"],Stacks=p["count"].I(),Time=p["remaining"].I(),
          Mastery=p["em"].D(),Buff="+"+p["gain"],Note=p["time"].I()==recent["end"].I()?"到期":p["time"].I() switch{
            0=>"创建",60 when recent["mode"].I()!=0=>Operations[recent["mode"].I()],_=>""}}).ToList();
        if(recent["seen"]!=null)table.SelectedIndex=Array.IndexOf(Readouts,recent["seen"].I());
        table.SelectionChanged+=(_,_)=>{
          if(!Lab.Active||table.SelectedIndex<0||Latest!=recent)return;
          recent["seen"]=Readouts[table.SelectedIndex];Lab.Changed();
        };
      }
      return Col(Heading("最后一次模拟",ChangeInfo()),
        Docked(Para(recent?["show"].Yes()==true?SourceInfo():"选择来源可以核对实际生效的实例和绑定。",Dim),
          right:Command("inspect","查看来源",Reveal)),table,works);
    }
    protected override UIElement Draw(){
      graph=Source();
      var connected=Anchor("connect",LinkPanel(Link(graph),SetConnected,false,"战斗开始时触发","层数 × 30 点精通"));
      void Changed(){Tell("操作或取值已改变。再次模拟以更新下方记录。",true);}
      var mode=Choice("mode","第 60 帧的操作",Operations,0,Changed,154);
      var amount=Anchor("write",Count("amount","精通存储值",0,300,30,Changed));
      amount.IsEnabled=Mode==3;mode.SelectionChanged+=(_,_)=>amount.IsEnabled=Mode==3;
      return Scroll(Col(Heading("生之花  /  初霜","每次从相同排轴开始，只改第 60 帧的操作。"),connected,
        Wrap(T("F60"),Anchor("clear",Anchor("renew",mode)),T("新值"),amount,Job("run","模拟",Calculate)),Results()));
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      if(!Connected)SetConnected(true);
      State["mode"]=step switch{"connect"=>0,"clear"=>1,"renew"=>2,_=>3};
      if(Mode==3)State["amount"]=84;
      await Calculate(ct);
      if(Mode==0)Reveal();
      else ((DataGrid)Lab.Find("samples")).SelectedIndex=Array.IndexOf(Readouts,Mode==2?120:60);
    }
    internal override Task Verify(CancellationToken ct){
      Require(Enumerable.Range(0,4).All(Evidence),"缺少初霜对照记录。");
      State["amount"]=10;Require(!Evaluate("write").Done,"旧的模拟不能证明新的输入。");
      SetConnected(false);Require(!Current&&!Evaluate("connect").Done,"断开执行线后仍显示旧结果。");
      return Task.CompletedTask;
    }
  }
}
