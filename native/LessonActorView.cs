using System.Windows.Automation;

namespace Rotation;

sealed partial class FrostDesk {
  const string Well="#1F2329",Accent="#84DBE7";
  ScrollViewer scroller;
  Border foot;
  string priorPage="";
  string operation="";
  static TextBlock Label(string value,string tint=Dim)=>T(value,tint,12);
  static StackPanel Stack(params UIElement[] children)=>Col(children.Where(e=>e!=null).ToArray());
  static WrapPanel Lineup(params UIElement[] children)=>Wrap(children.Where(e=>e!=null).ToArray());
  static Border Tile(UIElement body,string color=Well,int pad=8)=>new(){
    Child=body,Background=B(color),Padding=new Thickness(pad),Margin=new Thickness(1,3,1,4),
    CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(1),BorderBrush=B("#353B44")
  };
  static UIElement Part(string heading,params UIElement[] controls)=>Tile(Stack([T(heading,White,14,true),..controls]));
  static FrameworkElement Labelled(string title,FrameworkElement field)=>new StackPanel{
    Margin=new Thickness(0,1,5,4),Children={Label(title),field}
  };
  T Item<T>(string id,T element) where T:FrameworkElement{
    AutomationProperties.SetAutomationId(element,"frost."+id);
    controls[id]=element;return element;
  }
  Button Command(string id,string text,bool primary=false,string tip=null){
    var b=Item(id,Btn(text,()=>Request(id),primary,tip));
    if(State["applied."+id].Yes()&&!State["pending"].Str().Split(',').Contains(id)){
      b.Foreground=B(Green);b.Content="✓  "+text;
    }
    return b;
  }
  UIElement Section(string op,string title,string action,Func<UIElement[]> fields,string details=null){
    operation=op;
    var rows=fields();operation="";
    var done=State["applied."+op].Yes()&&!State["pending"].Str().Split(',').Contains(op);
    var apply=Command(op,action,!done);
    var slot=op switch{
      "a1" or "a2" or "a3"=>"attack"+op[1],"low"=>"low_plunge","high"=>"high_plunge",
      "stock" or "boost" or "publish"=>"skill","spend" or "branch"=>"charge","c1"=>"c1","burst"=>"burst",
      "roster"=>"a1",_=>Selected
    };
    var actions=Lineup(apply,done&&Package?["sources"]?[slot]!=null?
       Btn("查看源图  ›",()=>Show("graph",slot)):null);
    Grid.SetColumn(actions,1);
    return Part(title,[..rows,details==null?null:Para(details),actions]);
  }
  FrameworkElement Numeric(string key,string label,double fallback,double min=0,double max=10000,bool integer=true,double width=102){
    string op=operation;
    string initial=TextOf(key,fallback.ToString(CultureInfo.InvariantCulture));
    var field=Item(key,new NumericField(initial,min,max,integer,v=>{
      J value=integer?(J)int.Parse(v,CultureInfo.InvariantCulture):double.Parse(v,CultureInfo.InvariantCulture);
      Field(key,value,op);
    },width));
    AutomationProperties.SetName(field,label);
    return Labelled(label,field);
  }
  FrameworkElement TypeIn(string key,string label,string hint="",double width=188,int limit=50){
    string op=operation;
    var box=Item(key,Box(TextOf(key,hint),width,v=>Field(key,v,op)));
    box.MaxLength=limit;AutomationProperties.SetName(box,label);
    return Labelled(label,box);
  }
  FrameworkElement Choose(string key,string label,string fallback,double width,params (string Id,string Label)[] options){
    string op=operation;
    var c=Item(key,KeyPick(options,TextOf(key,fallback),v=>Field(key,v,op),width));
    c.Tag=options.Select(x=>x.Id).ToArray();AutomationProperties.SetName(c,label);return Labelled(label,c);
  }
  FrameworkElement Tab(string id,string label){
    var b=Item("tab."+id,Btn(label,()=>Show(id)));
    b.Background=B(Page==id?"#35526F":Bar);
    b.Foreground=B(Page==id?White:Dim);
    b.FontWeight=Page==id?FontWeights.SemiBold:FontWeights.Normal;
    b.MinWidth=56;
    return b;
  }
  void Render(){
    if(!lab.Active)return;
    double remembered=priorPage==Id+Page?scroller?.VerticalOffset??0:0;
    priorPage=Id+Page;
    if(foot!=null)foot.Child=null;
    scroller=null;
    Root.Children.Clear();controls.Clear();
    var cmd=Command("run",Id=="D8"?"验收交付  F5":"试排验收  F5",true,"调用本地引擎检查本节动作、目标与逐帧结果");
    cmd.IsEnabled=Package!=null&&Page!="graph";
    var strip=Wrap(T(Id,Accent,13,true),Tab("craft","制作"),Tab("graph","源图"),Tab("result","试排"),
      Tab("fault","排错"+(State["faultFixed"].Yes()?" ✓":"")),cmd);
    var about=T("教学副本",Dim,12);
    if(Data["inherited"].Yes())about.Text="继承上一级";
    if(lab.IsDemo)about.Text="演示副本";
    strip.Children.Add(about);
    var title=Block(strip,"#2B3038",3);
    UIElement body;
    switch(Page){
      case "graph":body=Editor();break;
      case "result":body=Results();break;
      case "fault":body=FaultView();break;
      default:body=Craft();break;
    }
    if(Page!="graph"||editor==null){
      var scroll=scroller=Scroll(new Border{Child=body,Padding=new Thickness(10,8,10,12),Background=B(Back)});
      scroll.PanningMode=PanningMode.VerticalOnly;
      body=scroll;
      if(remembered>0)scroll.ScrollToVerticalOffset(remembered);
    }
    if(string.IsNullOrEmpty(notice.Text)){
      notice.Text=Page=="craft"?"所有修改留在练习副本中。源图可继续编辑，F5 调用本地模拟引擎。":Card.Assignment;
      notice.Foreground=B(Dim);
    }
    notice.MaxHeight=64;notice.ToolTip=notice.Text;
    foot=Block(notice,"#272C34",2);
    Root.Children.Add(Docked(body,title,foot));
    var focus=controls.GetValueOrDefault("create")??
      controls.GetValueOrDefault(State["pending"].Str().Split(',').First())??
      controls.GetValueOrDefault("resolve")??controls.GetValueOrDefault("fault")??
      controls.GetValueOrDefault("chart")??controls.GetValueOrDefault("mount")??
      controls.GetValueOrDefault("hits")??controls.Values.OfType<Button>().FirstOrDefault(b=>
          b!=cmd&&!AutomationProperties.GetAutomationId(b).StartsWith("frost.tab.")&&!b.Content.ToString().StartsWith("✓"))??cmd;
    lab.Target(Id,focus);
  }
  UIElement Intro(){
    var open=State["wiring"].Yes();
    var hints=Item("hint",Btn(open?"收起连线":"连线提示",()=>{
      State["wiring"]=!open;Render();lab.Changed();
    }));
    hints.Foreground=B(Accent);
    return Stack(Lineup(T(Card.Label,White,18,true),hints),
      Para(Card.Assignment,Blue),
      open?Tile(Stack(Para(Card.Hint,White),Para(Card.Wire,Accent)),"#20313A",6):null);
  }
  UIElement Roster(){
    if(Package==null)return null;
    var name=Hero["name"].Str();
    string code=Hero["id"].Str();if(code.Length>14)code=code[..14]+"…";
    var mounts=ActorLibrary.MountSlots(Package).Where(s=>!ActorLibrary.OptionalSlots.Contains(s)&&s!="innate").ToArray();
    var notes=Lineup(T(name==""?"未命名的角色":name,Accent,14,true),Label(code),Label("已挂载 "+Package["sources"].AsObject().Count+" / "+mounts.Length));
    var slots=Wrap();
    foreach(string slot in mounts){
      var graph=Package["sources"]?[slot];
      string tag=slot switch{
        "skill"=>"E","burst"=>"Q","charge"=>"Z","low_plunge"=>"低空","high_plunge"=>"高空",
        "a1"=>"固有 1","a4"=>"固有 2",_ when slot.StartsWith("attack")=>"A"+slot[^1],_=>slot.ToUpperInvariant()
      };
      var btn=Item("slot."+slot,Btn(tag,()=>Show("graph",slot),false,ListName(Package,slot)+" · "+(graph?["name"].Str()??"空槽")));
      btn.Foreground=B(graph==null?Dim:Accent);
      btn.Padding=M(8,3);btn.Background=B(slot==Selected?"#344D60":"#2B3038");
      slots.Children.Add(btn);
    }
    return Tile(Stack(notes,slots,Id=="S1"?Para("A 是普通攻击，Z 是重击，E 是元素战技，Q 是元素爆发。命座从困难阶段补齐。"):null),Well,6);
  }
  UIElement Craft(){
    var main=Stack(Intro());
    if(Package==null){
      if(Id=="S1")main.Children.Add(Part("角色工坊 · 空白对象",
        Para("从一个新的角色编号开始。这里没有预挂载的技能图，也不会碰到个人练度库。"),
        Lineup(Command("create","＋  新建练习角色",true))));
      else main.Children.Add(Para("练习起点尚未载入。请重试本节。",Gold));
      return main;
    }
    if(State["draft"]!=null)main.Children.Add(DraftBanner());
    switch(Id[0]){
      case 'S':SimpleForms(main);break;
      case 'M':MediumForms(main);break;
      case 'D':HardForms(main);break;
    }
    main.Children.Add(Roster());
    return main;
  }
}
