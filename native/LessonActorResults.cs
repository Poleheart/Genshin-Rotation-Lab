using System.Windows.Shapes;

namespace Rotation;

sealed partial class FrostDesk {
  static string Frame(int index)=>index<0?"—":"F"+index;
  static string Actor(int index)=>index==0?"甲":"乙";
  sealed record Observation(FrostMoment M){
    public string At=>Frame(M.Frame);
    public string Caster=>Actor(M.Actor);
    public string Current=>Actor(M.Active);
    public string Skill=>M.Source;
    public string Hit=>M.Target==0?"—":"桩 "+M.Target;
    public string Amount=>M.Damage==0?"—":M.Damage.ToString("N2")+(M.Critical?" ✦":"");
    public string Count=>M.Seals.ToString();
    public string Energy=>M.Energy.ToString("0.##");
    public string EM=>M.Em.ToString("0.##");
    public string CD=>M.Qcd+"f";
    public string Element=>M.Element;
    public string Status=>M.Aura;
  }
  sealed record Comparison(FrostFinding Entry){
    public string At=>Frame(Entry.Frame);
    public string Result=>Entry.Ok?"✓":"差异";
    public string Title=>Entry.Name;
    public string Expected=>Entry.Expected;
    public string Actual=>Entry.Actual;
  }

  UIElement Empty(string reason,string caption="回到制作")=>Tile(Stack(Para(reason,Dim),Lineup(Btn(caption,()=>Show("craft"),true))));
  UIElement Readings(FrostSample sample,bool linked=true){
    var grid=Item(linked?"hits":"faultHits",Table(("帧","At",56),("队员","Caster",53),("来源","Skill",136),("目标","Hit",61),
      ("伤害 ✦ 暴击","Amount",104),("霜印","Count",51),("精通","EM",57),("能量","Energy",58),("前台","Current",53),
      ("Q 冷却","CD",65),("伤害元素","Element",92),("附着","Status",132)));
    var entries=sample.Rows.Select(v=>new Observation(v)).ToList();
    grid.ItemsSource=entries;grid.Height=Math.Clamp(54+entries.Count*28,139,290);
    grid.CanUserSortColumns=false;
    var detail=Para("选择一行查看该帧的面板和命中。",Dim);
    if(linked&&Id=="S5")detail.Text="请单击造成伤害的那一行，核对本次命中。";
    grid.SelectionChanged+=(_,_)=>{
      if(grid.SelectedItem is not Observation row)return;
      var m=row.M;
      detail.Text=$"{row.At}   {row.Caster} · {row.Skill}   {row.Hit}   {row.Amount}   霜印 {m.Seals}   精通 {row.EM}   能量 {row.Energy}   Q 冷却 {row.CD}   {m.Aura}";
      detail.Foreground=B(m.Damage>0?Accent:Dim);
      if(linked&&Id=="S5"&&m.Damage>0&&m.Frame==21&&m.Actor==0){
        State["picked"]=true;lab.Changed();
      }
    };
    return Stack(grid,detail);
  }
  UIElement Criteria(FrostProof proof){
    if(proof.Criteria.Count==0)return null;
    var table=Item("checks",Table(("结果","Result",61),("帧","At",62),("检查内容","Title",0),
      ("预期","Expected",146),("实际","Actual",146)));
    var items=proof.Criteria.Select(x=>new Comparison(x)).ToList();
    table.ItemsSource=items;table.Height=Math.Clamp(54+items.Count*28,130,246);
    table.LoadingRow+=(_,e)=>{
      if(e.Row.Item is not Comparison value)return;
      e.Row.Foreground=B(value.Entry.Ok?White:Gold);e.Row.ToolTip=value.Title+" · 预期 "+value.Expected+"，实际 "+value.Actual;
    };
    if(proof.Failure!=null)table.Loaded+=(_,_)=>{
      table.SelectedIndex=items.FindIndex(x=>!x.Entry.Ok);
      if(table.SelectedItem!=null)table.ScrollIntoView(table.SelectedItem);
    };
    return Part($"逐项核对   {items.Count(x=>x.Entry.Ok)} / {items.Count}",table);
  }
  UIElement Results(){
    if(State["proof"]==null)return Empty("当前草稿还没有有效结果。完成本节后，点「试排验收」或按 F5。");
    var proof=State["proof"].Deserialize<FrostProof>();
    var grid=Stack();
    var panel=Lineup(Btn("继续制作",()=>Show("craft")),
      Package?["sources"]?[proof.Slot]!=null?Item("source",Btn("返回源图  ↗",()=>Show("graph",proof.Slot))):null,
      proof.Passed&&!State["late"].Yes()?Item("practice",Btn(State["faultFixed"].Yes()?"查看修复":"故障练习",()=>Show("fault"),Card.NeedsFault&&!State["faultFixed"].Yes())):null,
      Id=="S6"&&State["late"].Yes()?Command("restore","还原初版并复放",true):null,
      Id=="D8"&&proof.Passed&&!lab.IsDemo?Command("archive","另存毕业包…",true):null);
    grid.Children.Add(Tile(Stack(T(proof.Passed?"实测通过":"发现差异",proof.Passed?Green:Gold,15,true),Para(proof.Message,White),panel),
      proof.Passed?"#1C3332":"#372E24"));
    if(Id=="M6"&&State["faultFixed"].Yes()){
      if(State["chart"].Yes())grid.Children.Add(Chart(proof));
      else grid.Children.Add(Item("chart",Btn("把修复后的霜印加入曲线",()=>{State["chart"]=true;Render();lab.Changed();},true)));
    }
    if(proof.Samples.Count>0){
      int index=Math.Clamp(State["sample"].I(),0,proof.Samples.Count-1);
      var choices=Wrap();
      for(int i=0;i<proof.Samples.Count;i++){
        int row=i;
        var entry=Item("sample."+i,Btn(proof.Samples[i].Name,()=>{
          State["sample"]=row;Render();
        },index==i));
        entry.FontSize=12;entry.Padding=M(7,3);
        choices.Children.Add(entry);
      }
      grid.Children.Add(Part("逐击与关键帧",choices,Readings(proof.Samples[index])));
    }
    if(Criteria(proof) is {} checks)grid.Children.Add(checks);
    if(Id=="D8"&&proof.Passed)grid.Children.Add(Tile(Para("压缩包内含角色源图、发布包、独立回放、两条排轴与排错记录。只有选择另存位置后，才会在练习目录外写入。")));
    return grid;
  }

  UIElement Chart(FrostProof proof){
    var values=proof.Curve;
    var area=Item("curve",new Canvas{Height=152,Background=B(Back),Focusable=true,ClipToBounds=true,Margin=M(5,5),Cursor=Cursors.Cross});
    var marker=new Line{Stroke=B(Gold),Y1=9,Y2=124,StrokeThickness=1.5};
    var readout=Para("",Accent);
    int cursor=Math.Clamp(State["cursor"].I(141),0,201);
    double X(double f)=>26+Math.Max(1,area.ActualWidth-49)*f/201;
    double Y(int n)=>117-31*n;
    void CursorAt(int frame){
      cursor=Math.Clamp(frame,0,201);State["cursor"]=cursor;
      marker.X1=marker.X2=X(cursor);
      var v=values.LastOrDefault(x=>x.Frame<=cursor);
      readout.Text=$"F{cursor}    霜印 {v?.Units??0} 层     ·     点击定位，方向键逐帧查看";
    }
    void Draw(){
      area.Children.Clear();
      void Caption(string text,double x,double y){
        var label=T(text,Dim,11);label.Margin=new Thickness(0);
        Canvas.SetLeft(label,x);Canvas.SetTop(label,y);area.Children.Add(label);
      }
      for(int i=0;i<=3;i++){
        Caption(i.ToString(),7,Y(i)-7);
        area.Children.Add(new Line{X1=X(0),X2=X(201),Y1=Y(i),Y2=Y(i),Stroke=B(Ui.Line)});
      }
      var curve=new Polyline{Stroke=B(Accent),StrokeThickness=2.1};
      int last=0;
      foreach(var p in values){
        curve.Points.Add(new(X(p.Frame),Y(last)));curve.Points.Add(new(X(p.Frame),Y(p.Units)));
        last=p.Units;
        Caption("F"+p.Frame,X(p.Frame)-10,127);
      }
      area.Children.Add(curve);area.Children.Add(marker);CursorAt(cursor);
    }
    area.SizeChanged+=(_,_)=>Draw();
    area.MouseLeftButtonDown+=(_,e)=>{
      area.Focus();CursorAt((int)Math.Round((e.GetPosition(area).X-26)*201/Math.Max(1,area.ActualWidth-49)));
    };
    area.PreviewKeyDown+=(_,e)=>{
      if(e.Key is Key.Left or Key.Right){CursorAt(cursor+(e.Key==Key.Left?-1:1));e.Handled=true;}
    };
    return Part("霜印 · 单木桩逐帧曲线",area,readout);
  }

  UIElement FaultSource(FrostProof test){
    bool good=State["correctPreview"].Yes();
    var src=good?Package:State["damaged"];
    if(src==null||Id is "S1" or "D2" or "D8")return null;
    var slot=Id switch{"S2" when !good=>"charge","M1"=>"attack2","M4"=>"skill","M6"=>"charge",_=>test.Slot};
    if(src["sources"]?[slot]==null)return null;
    var doc=FrostGraphs.Read(src,slot);
    string op=Id switch{
      "S3"=>"skillProbe","S4"=>"skillLaunch","M1" or "M5"=>"input","M2" or "M6"=>"skillVar","M3"=>"skillAdd",
      "M4"=>"createBuff","D3"=>"skillGroup","D4"=>Variant&&!good?"createBuff":"bindFieldModifier","D5"=>"varGet",
      "D6"=>!good?"multiply":Variant?"skillAdd":"skillEnergy",
      "D7"=>"skillDelay",_=>"skillLaunch"
    };
    bool Match(BlueprintNode n)=>n.Type==op&&(op!="skillVar"||n.Key==FrostGraphs.SealName)
      &&(op!="multiply"||n.Name.StartsWith("按目标数量"));
    var node=FrostGraphs.Nodes(doc).FirstOrDefault(Match)??doc.Nodes.FirstOrDefault(n=>n.Type!="skillMotion");
    if(node==null)return null;
    var group=doc.Groups.FirstOrDefault(g=>g.Nodes.Contains(node));
    if(group!=null)doc=new BlueprintDoc{Id=doc.Id,Kind=doc.Kind,Name=group.Name,Nodes=group.Nodes,Links=group.Links,
      Groups=doc.Groups.Where(x=>x!=group).ToList(),Panels=group.Panels,Ability=doc.Ability};
    var detail=Para("拖动查看周围节点，滚轮缩放，双击归位。");
    var graph=Item("faultPreview",new BlueprintPane(lab.Host,doc,node.Id,"",_=>"", (picked,port)=>{
      var n=doc.Nodes.FirstOrDefault(x=>x.Id==picked);
      if(n!=null)detail.Text=Blueprint.Title(n.Type)+" · "+n.Name+(port==""?"":"   /   "+port);
    }));
    graph.Height=260;
    string suffix=node.Type switch{
      "skillVar"=>node.Shared?" · 角色内共享":" · 技能局部",
      "skillDelay"=>" · "+node.Num+" 帧","createBuff"=>" · "+node.Duration+" 帧",_=>""
    };
    return Part((good?"正确图":"故障图")+" · "+doc.Name+suffix,graph,detail,Lineup(Item("compare",Btn(good?"对照故障图":"对照正确图",()=>{
      State["correctPreview"]=!good;Render();
    }))));
  }
  UIElement FaultView(){
    if(State["proof"]?["Passed"].Yes()!=true||Id=="S6"&&!State["restored"].Yes())
      return Empty("先让自己的草稿通过本节验收。排错将使用副本，不会影响你的源图。");
    var data=State["fault"];
    var alternate=Id switch{"D4"=>"提前出圈","D6"=>"双桩霜印",_=>null};
    var intro=Part("故障练习 · "+Case.Fault,
      Para("用独立副本制造故障，找到第一处差异。修复后重新运行原轴，自己的角色和挂载保持不变。"),
      Lineup(Command("fault",alternate==null?(data==null?"复现故障":"再次复现"):Id=="D4"?"复现重叠领域":"复现双桩回能",data==null),
        alternate==null?null:Command("variant","复现"+alternate),
        data==null?null:Item("locate",Btn("定位首差   Shift + J",JumpFailure,!State["found"].Yes()))));
    if(data==null)return intro;
    var test=data.Deserialize<FrostProof>();
    var body=Stack(intro);
    if(State["found"].Yes()){
      var first=test.Failure;
      var fix=Command("correct",Case.Repair);
      var wrong=Command("wrong",Case.Wrong);
      bool flip=(Id[1]+Id[0])%2==0;
      body.Children.Add(Part(first is {Frame:>=0}?"首差 · "+Frame(first.Frame):"编译与来源检查",
        Para(test.Message,Gold),Para(ListName(Package,test.Slot)+"   ·   "+Case.Hint),
        State["faultFixed"].Yes()?Para("已复验　"+State["fixedNote"].Str(),Green):null,
        State["wrong"].Yes()?Para("该项与差异无关。再比较时点、来源和实际值。",Gold):null,
        !State["faultFixed"].Yes()?Lineup(flip?wrong:fix,flip?fix:wrong):null,
        Lineup(Item("results",Btn(Id=="M6"?"返回试排与曲线":"返回试排",()=>Show("result"),State["faultFixed"].Yes())),
          Package["sources"]?[test.Slot]!=null?Btn("查看正确源图",()=>Show("graph",test.Slot)):null)));
    }
    if(State["found"].Yes()&&FaultSource(test) is {} graph)body.Children.Add(graph);
    if(test.Samples.LastOrDefault() is {} sample)
      body.Children.Add(Part("故障副本 · "+sample.Name,Readings(sample,false)));
    if(State["found"].Yes()&&Criteria(test) is {} details)body.Children.Add(details);
    return body;
  }
}
