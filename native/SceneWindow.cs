namespace Rotation;

partial class MainWin {
 void OpenEncounter(){
  J snapshot=plan;
  var view=new SceneWindow(this,snapshot);
  if(view.Show()==null||!ReferenceEquals(snapshot,plan)||!view.SameSource(plan))return;
  plan=view.Result;EnemyChanged();Reload();
 }
 sealed partial class InteractivePane {
  void Encounter(){
   Pause();
   if(desk.SectionBusy())return;
   if(!Editable||desk.Busy){desk.Message("暂停录制并接管交互排轴后，可更改遭遇。");return;}
   var view=new SceneWindow(w,desk.Plan,desk.Frame,Slot);
   if(view.Show()==null||!Editable||desk.Busy||!view.SameSource(desk.Plan))return;
   ResetPreview();
   Slot=0;
   Run(async()=>{await desk.Replace(view.Result,desk.Frame,"已重算遭遇，可撤销");map.Fit();});
  }
 }

 // A private copy of the entire candidate, including target positions. The
 // original graph/plan is never changed as a side effect of opening the view.
 sealed partial class SceneWindow {
  readonly MainWin owner;
  internal readonly Window Box;
  readonly J original,existing;
  readonly int cursor,initialSlot;
  readonly StackPanel setup=new(),parameters=new(),operations=new(),targets=new(),report=new();
  readonly TextBlock status=Para("");
  readonly Button apply,preview;
  readonly CancellationTokenSource cancel=new();
  readonly List<(int id,string label)> choices=[];
  readonly List<(string key,string op,string label)> options=[];
  readonly List<J> inputs=[];
  readonly List<string> unbound=[];
  readonly Border content;
  int preset,leader,pick,version;
  int edit=-1,at,generation,instance;
  bool manual,table,working;
  J book,info;
  internal J Result {get;private set;}
  internal J Candidate {get;private set;}
  internal bool SameSource(J p)=>J.DeepEquals(p,original);
  internal bool CanApply=>apply.IsEnabled&&Candidate!=null&&!working;
  static TextBlock Heading(string t){var l=T(t,Blue,13,true);l.Margin=new(5,10,4,6);return l;}
  static TextBlock Hint(string v,string color=Dim){var t=Para(v,color);t.Margin=M(5,4);return t;}
  static void Add(Panel p,params UIElement[] elements){foreach(var element in elements)if(element!=null)p.Children.Add(element);}
  static NumericField Field(int v,int min,int max,Action<int> changed,double width=double.NaN)
   =>new(v.ToString(),min,max,true,s=>changed(int.Parse(s,CultureInfo.InvariantCulture)),width);
  internal SceneWindow(MainWin w,J from,int frame=0,int slot=0){
   original=from.Copy();owner=w;cursor=frame;initialSlot=slot;at=frame>0?frame+1:1;
   if(original["enemyBlueprint"]?["program"]?["scene"]!=null){
    existing=original["enemyBlueprint"];
    choices.Add((0,"方案中的版本 · "+existing["program"]["name"].Str()));
   }
   choices.AddRange(SceneGraph.Examples.Select(e=>(e.id,e.name+(existing!=null?" · 新副本":""))));
   preset=existing!=null?0:SceneGraph.Known(original)?original["monster"]["id"].I():choices[0].id;
   Box=Dialog(owner,"遭遇设置   /   对象与交互",Math.Min(1020,DesktopBounds.Visible.Width),Math.Min(764,DesktopBounds.Visible.Height));
   Box.MinWidth=Math.Min(724,Box.Width);Box.MinHeight=Math.Min(478,Box.Height);
   var chooser=Pick(choices.Select(e=>e.label),choices.FindIndex(e=>e.id==preset),i=>{
    preset=choices[i].id;SelectPreset();
   });
   Add(setup,Heading("遭遇版本"),chooser,parameters,operations);
   preview=Btn("试算对照",async()=>await Preview(),false,"用相同队伍、时长、排轴和种子，各模拟一次。");
   apply=Btn("应用到方案",()=>{if(CanApply){Result=Candidate;Box.DialogResult=true;}},true);
   apply.IsEnabled=false;preview.IsEnabled=false;
   var footer=Block(Docked(status,right:Wrap(Btn("取消",Box.Close),preview,apply)),"#20252D",8);
   status.VerticalAlignment=VerticalAlignment.Center;status.Margin=M(6,0);
   var columns=Split(true,Block(Scroll(setup),"#242A33",9),Block(Scroll(Col(targets,report)),"#1E232B",10),.434,309,307);
   content=Block(columns,"#161C23",1);
   Box.Content=Docked(content,top:Block(Docked(T("遭遇设置",White,16,true),right:T("近似参数   /   可从怪物工坊修改",Dim,12)),"#303743",12),bottom:footer);
   Box.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Box.Close();}};
   Box.Closed+=(_,_)=>{cancel.Cancel();version++;};
  }
  internal J Show(){
   Box.Loaded+=async(_,_)=>await Load();
   Box.ShowDialog();
   return Result;
  }
  async void SelectPreset(){await Load();}
  void Message(string s,string color=Dim){status.Text=s;status.Foreground=B(color);}
  void Invalidate(){
   version++;apply.IsEnabled=false;Candidate=null;report.Children.Clear();
   Message("当前方案仍保留。先试算，再决定是否应用。");
  }
  internal async Task Load(){
   Invalidate();int token=version;
   preview.IsEnabled=false;legacy=-1;book=null;info=null;inputs.Clear();options.Clear();unbound.Clear();
   parameters.Children.Clear();operations.Children.Clear();targets.Children.Clear();
   Message("正在校验遭遇蓝图…");
   try{
    if(preset==0){
     EnemyLibrary.Unpack(existing);
     book=existing.Copy();
    }else{
     if(preset==77)Add(parameters,Labelled("参数依据",Pick(["录像 · 瘫痪 14 秒","资料表 · 瘫痪 13 秒"],table?1:0,i=>{table=i==1;SelectPreset();}),78));
     if(preset==83)Add(parameters,Labelled("首领",Pick(SceneGraph.Leaders,leader,i=>{leader=i;SelectPreset();}),78));
     var data=await SceneGraph.Template(preset,original,leader,table);
     if(token!=version)return;
     info=data;
     var doc=SceneGraph.FromTemplate(data,actions:original["enemyBehavior"]?["mode"].Str() is "auto" or "fixed");
     book=EnemyLibrary.Package(doc);
     ParseLegacy(data["seconds"].Str());
    }
    var scene=book["program"]["scene"];
    foreach(var unit in scene["units"].AsArray())options.Add((unit["id"].Str(),"break","破盾  ·  "+unit["name"]));
    foreach(var link in scene["links"] as Arr??new Arr())if(!string.IsNullOrEmpty(link["action"].Str()))
     options.Add((link["id"].Str(),link["action"].Str(),"关系  ·  "+link["name"]));
    if(book["rehearsal"]?["inputs"] is Arr saved)foreach(var item in saved)inputs.Add(item.Copy());
    manual=book["rehearsal"]?["manual"].Yes()==true;
    pick=Math.Clamp(initialSlot-1,0,options.Count-1);
    if(!manual&&options.FindIndex(o=>o.op!="break") is int first&&first>=0)pick=first;
    edit=-1;generation=instance=0;
    DrawObjects();DrawOperations();preview.IsEnabled=true;
    Message("原方案未变化。旧交互不会自动分配给所有对象。");
   }catch(Exception ex){if(token==version)Message(ex.Message,Gold);}
  }
  void ParseLegacy(string text){
   if(string.IsNullOrWhiteSpace(text))return;
   foreach(var item in text.Split([',','，'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
    unbound.Add(item);
  }
  static int LegacyFrame(string text)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&n>=0&&n<=60000?
   Math.Max(1,(int)Math.Round(n*60,MidpointRounding.AwayFromZero)):-1;
  void DrawObjects(){
   var scene=book["program"]["scene"];var units=scene["units"].AsArray();
   Add(targets,Heading("对象清单    /    "+units.Count+" 个槽位"),
    Hint("编号代表目标槽。退场后再出现会获得新的实例编号。高度按攻击分类估算。"));
   void Line(string label,string life,string pos,string height,string color=White,int i=0){
    var row=new Grid();
    foreach(double d in new double[]{1.55,1.08,1.04,.66})row.ColumnDefinitions.Add(new(){Width=new(d,GridUnitType.Star)});
    int j=0;
    foreach(var s in new[]{label,life,pos,height}){
     var t=T(s,color,12);t.Margin=M(5,6);t.ToolTip=s;Place(row,t,j++);
    }
    Add(targets,Block(row,i%2==0?"#29313C":"#242B34"));
   }
   Line("对象","生命值","坐标 / 米","高度",Dim);
   int i=0;
   foreach(var u in units){
    var s=$"{++i}   {u["name"]}"+(u["reserve"].Yes()?" · 待命":"");
    if(u["defeatParticles"].I()>0)s+=" · 击破产球 "+u["defeatParticles"];
    Line(s,u["hp"].D().ToString("N0"),$"({u["x"].D():0.##}, {u["y"].D():0.##})",u["height"].D().ToString("0.##")+" m",u["reserve"].Yes()?Dim:White,i);
   }
   if(info!=null){
    if(SceneGraph.Known(original)&&preset==original["monster"]["id"].I()){
     double change=units[0]["hp"].D()-info["oldHP"].D();
     Add(targets,Hint($"主目标生命值   {info["oldHP"].D():N0}  →  {units[0]["hp"].D():N0}   （{change:+#,##0;-#,##0;0}）",change!=0?Gold:Green));
    }
    foreach(var n in info["notes"].AsArray())Add(targets,Hint(n.Str()));
   }else Add(targets,Hint("保留当前蓝图中的位置、时钟和判定规则。可在「怪物工坊」按「排轴快照」筛选并编辑对象属性。"));
  }
  string Label(J item){
   var key=options.FirstOrDefault(o=>item["ref"].Str()==o.key&&item["action"].Str()==o.op).label??"引用已失效";
   if(item["generation"].I()>0)key+="  第 "+item["generation"]+" 次";
   if(item["instance"].I()>0)key+="  #"+item["instance"];
   return key;
  }
  int legacy=-1;
  void DrawOperations(){
   var col=operations;col.Children.Clear();
   Add(col,Heading("护盾结算"),Pick(["按实际命中","人工指定破盾 · 演练"],manual?1:0,i=>{
    manual=i==1;Invalidate();DrawOperations();
   }),Hint(manual?"攻击仍能造成附着及反应。盾量只由下列指定记录清除。":"按实际命中及附着削盾。人工破盾保留但不执行。关系交互可独立使用。",manual?Gold:Dim));
   if(unbound.Count>0){
    Add(col,Heading("未指定目标的旧记录    /    "+unbound.Count),Hint("点选原秒数，核对帧和目标后加入。未加入的秒数只保留在原版本。"));
    var slots=Wrap();Add(col,slots);
    for(int j=0;j<unbound.Count;j++){
     int n=j,f=LegacyFrame(unbound[j]);
     var b=Btn(unbound[n]+" 秒",()=>{legacy=n;edit=-1;at=f;generation=instance=0;DrawOperations();},n==legacy,"按每秒 60 帧换算");
     b.IsEnabled=f>0;slots.Children.Add(b);
    }
   }
   Add(col,Heading(edit<0?"添加指定交互":"修改指定交互"),
    Labelled("帧",Field(at,1,3600000,v=>at=v),78),
    Labelled("交互对象",Pick(options.Select(o=>o.label),pick,i=>{pick=i;instance=0;DrawOperations();}),78),
    Labelled("登场代次",Field(generation,0,3600000,v=>generation=v),78));
   if(options[pick].op=="break")Add(col,Labelled("实例编号",Field(instance,0,int.MaxValue,v=>instance=v),78));
   Add(col,Hint(options[pick].op=="break"?"代次或实例填 0 表示不限制。共享护盾请指定持有者。":"代次表示第几次开放交互，0 不限制。仅在窗口开放且成员在场时生效。"));
   var add=Btn(edit<0?"添加记录":"更新记录",SaveInput,edit>=0);
   add.IsEnabled=options[pick].op!="break"||manual;
   Add(col,Wrap(add,Btn("用当前下一帧",()=>{at=cursor+1;legacy=-1;DrawOperations();}),
    edit>=0||legacy>=0?Btn("取消编辑",()=>{edit=legacy=-1;DrawOperations();}):new Border()));
   if(inputs.Count==0)return;
   Add(col,Heading("执行顺序    /    "+inputs.Count));
   foreach(var (record,index) in inputs.Select((v,i)=>(v,i)).OrderBy(a=>a.v["at"].I())){
    var select=Btn("F"+record["at"]+"   "+Label(record),()=>Edit(index),edit==index);
    select.HorizontalContentAlignment=HorizontalAlignment.Left;
    select.ToolTip=select.Content;
    if(!manual&&record["action"].Str()=="break")select.Foreground=B(Dim);
    Add(col,Docked(select,right:Btn("移除",()=>{inputs.RemoveAt(index);edit=legacy=-1;Invalidate();DrawOperations();})));
   }
  }
  void Edit(int i){
   var v=inputs[i];edit=i;legacy=-1;at=v["at"].I();generation=v["generation"].I();instance=v["instance"].I();
   pick=Math.Max(0,options.FindIndex(o=>o.key==v["ref"].Str()&&o.op==v["action"].Str()));
   DrawOperations();
  }
  void SaveInput(){
   if(pick<0||pick>=options.Count)return;
   var opt=options[pick];
   if(!manual&&opt.op=="break")return;
   string id=edit<0?"ev_"+Guid.NewGuid().ToString("N")[..12]:inputs[edit]["id"].Str();
   var item=new Obj{["id"]=id,["at"]=at,["generation"]=generation,["instance"]=opt.op=="break"?instance:0,["action"]=opt.op,["ref"]=opt.key};
   if(edit<0)inputs.Add(item);else inputs[edit]=item;
   if(legacy>=0&&legacy<unbound.Count)unbound.RemoveAt(legacy);
   legacy=edit=-1;Invalidate();DrawOperations();
  }
  J Assemble(){
   var p=original.Copy();
   if(preset!=0)EnemyLibrary.Bind(p,book);
   else EnemyLibrary.Unpack(p["enemyBlueprint"]);
   var rows=new Arr();foreach(var input in inputs.OrderBy(a=>a["at"].I()))rows.Add(input.Copy());
   p["enemyBlueprint"]["rehearsal"]=new Obj{["manual"]=manual,["inputs"]=rows};
   return p;
  }
  void Summary(J a,J b,int seed){
   var next=b["encounter"];
   var prev=a["encounter"];
   var change=InteractivePane.Difference(a,b);
   string state=next["members"][0]["state"].Str();
   Add(report,Heading($"试算对照    /    固定种子 {seed}  ·  单次样本"),
    Hint(change.frame<0?"两份结果一致":$"首个差异    F{change.frame}   ·   {change.frame/60d:0.0000} 秒   ·   {change.key}",Green));
   double? Old(string field)=>prev?[field]?.D();
   void Line(string title,double? x,double y){
    var s=x==null?"—":x.Value.ToString("N2");
    var t=T($"{s}     →     {y:N2}",White,12);t.HorizontalAlignment=HorizontalAlignment.Right;t.Margin=M(4,3);
    Add(report,Docked(t,left:Hint(title)));
   }
   Line("主目标扣血",Old("main"),next["main"].D());
   Line("其他对象扣血",Old("extra"),next["extra"].D());
   Line("机制返伤",Old("feedback"),next["feedback"].D());
   Line("主目标每秒伤害",Old("primaryDPS"),next["primaryDPS"].D());
   Line("全场每秒伤害",Old("fieldDPS"),next["fieldDPS"].D());
   if(prev==null)Add(report,Hint($"原版总伤害 {a["total"].D():N2}，原版未拆分对象扣血。"));
   Add(report,Hint($"结束阶段   {state}    ·    削盾 {next["shaved"].D():0.##}    ·    吸收 {next["absorbed"].D():N2}"));
   var rejects=b["markers"]?.AsArray().Where(m=>m["kind"].Str()=="refused").ToList()??[];
   var expired=inputs.Where(n=>n["at"].I()>=b["frames"].AsArray().Count).ToArray();
   foreach(var m in rejects.Take(30))Add(report,Hint($"F{m["frame"]}  {m["text"]}",Gold));
   foreach(var n in expired.Take(12))Add(report,Hint($"F{n["at"]}  {Label(n)}   超出战斗时长",Gold));
   int left=unbound.Count+rejects.Count+expired.Length;
   Message(left>0?$"当前有 {left} 条未绑定或未生效的交互。可返回调整再试算。":"试算完成。只有应用后才会替换当前方案中的遭遇。",left>0?Gold:Green);
  }
  internal async Task Preview(){
   if(working||book==null)return;
   Invalidate();int token=version;
   preview.IsEnabled=setup.IsEnabled=false;working=true;
   var ct=cancel.Token;
   Message("同一固定种子，分别计算当前方案与候选方案…");
   try{
    int seed=original["fixedSeed"].I(7741);
    if(seed<=0)seed=7741;
    var candidate=Assemble();
    async Task<J> Run(J p){
     var q=p.Copy();q["iterations"]=1;q["fixedSeed"]=seed;
     if(!InputTape.Enabled(q)&&q["steps"]?.AsArray().Count==0&&q["custom"].Yes()!=true)
      q["interactive"]=new Obj{["enabled"]=true,["version"]=1,["initial"]=0};
     return await Bridge("run",q,new Obj{["spatial"]=true},ct);
    }
    var old=await Run(original);
    if(token!=version)return;
    var after=await Run(candidate);
    if(token!=version)return;
    Summary(old,after,seed);
    Candidate=candidate;apply.IsEnabled=true;report.BringIntoView();
   }catch(Exception ex){if(!ct.IsCancellationRequested)Message(ex.Message,Gold);}
   finally{working=false;setup.IsEnabled=preview.IsEnabled=true;}
  }
 }
}
