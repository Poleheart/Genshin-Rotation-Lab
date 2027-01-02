namespace Rotation;

partial class MainWin {
 // Drafts are private to the experimental workspace. A layout change can reopen
 // the last draft in this window; saving or replacing the main plan is separate.
 J lastExperiment;
 void SwapStudy(Border pane,string kind){
   var area=workspace.Leaves().FirstOrDefault(a=>a.Live?.Content==pane);
   if(area!=null)OpenEditorWorkspace(kind);
 }
 sealed partial class FitPane:Border {
   const string Format="genshin-rotation/inversion";
   readonly MainWin w;
   readonly Border body=new(),nav=new();
   readonly ProgressBar progress=new(){Height=3,Maximum=1,Background=B(Back),Foreground=B(Green),BorderThickness=new Thickness(0)};
   readonly TextBlock statusLine=Para("",Dim);
   readonly Button start,stop;
   readonly int[] frames=[0,0];
   int page;
   bool wide,initialized;
   string search="";
   internal J Study{get;private set;}
   internal J Result{get;private set;}
   internal J Catalog{get;private set;}
   internal Task Ready{get;private set;}=Task.CompletedTask;
   internal bool Running=>w.optTasks.ContainsKey(this);
   J Config=>Study["settings"];
   Arr Variables=>Config["variables"].AsArray();
   Arr Inputs=>Catalog["parameters"].AsArray();
   J Validation=>Study["validation"];
   J Axis(bool test)=>test?Validation:Study;
   J Options(bool test)=>test?Validation:Config;
   J Model(bool test)=>Axis(test)?["plan"];
   Arr Goals(bool test)=>Options(test)?["goals"]?.AsArray();
   int End(bool test)=>(int)Math.Floor(Model(test)["duration"].D()*60);
   static string Display(double v)=>Math.Abs(v) is >0 and <.000001?v.ToString("G5",CultureInfo.InvariantCulture):v.ToString("#,0.######",CultureInfo.InvariantCulture);
   static string Unit(J p)=>p?["unit"].Str()=="percent"?"%":p?["integer"].Yes()==true?"整数":"数值";
   static string Value(J p,string field="value")=>Display(p[field].D())+(p["unit"].Str()=="percent"?"%":"");
   string Member(J p,int i){
     var c=p?["team"].At(i);
     return c?["avatar"]?["name"].Str() is {Length:>0} name?name:
       c!=null&&w.people.TryGetValue(c["id"].Str(),out var card)?card["name"].Str():"队员 "+(i+1);
   }
   static Obj NewStudy(J plan)=>new(){["format"]=Format,["version"]=1,["plan"]=plan.Copy(),
     ["settings"]=new Obj{["variables"]=new Arr(),["goals"]=new Arr(),["samples"]=1,
       ["seed"]=plan["fixedSeed"]?.Copy()??12345,["budget"]=60}};
   internal static J Example(){
     J Read(string file)=>J.Parse(File.ReadAllText(Path.Combine(Root,"examples","07",file+".json")));
     var file=Read("measurements");
     file["format"]=Format;file["version"]=1;file["plan"]=Read("train");file["validation"]["plan"]=Read("verify");
     return file;
   }
   public FitPane(MainWin owner){
     w=owner;
     start=Btn("▶  开始反演",async()=>await Fit(),true);
     stop=Btn("停止",Cancel);start.IsEnabled=stop.IsEnabled=false;
     Child=Docked(body,nav,Col(progress,Block(Docked(statusLine,left:Row(start,stop)),Bar,4)));
     Tell("正在读取排轴副本…");
     Loaded+=(_,_)=>{
       if(initialized||w.plan==null)return;
       initialized=true;wide=ActualWidth>=880;
       Ready=LoadStudy(w.lastExperiment?.Copy()??NewStudy(w.plan),0);
     };
     SizeChanged+=(_,_)=>{
       if((ActualWidth>=880)==wide)return;
       wide=ActualWidth>=880;
       if(Catalog!=null&&page is 0 or 3)Render();
     };
   }
   void Tell(string message,string color=Dim){statusLine.Text=message;statusLine.Foreground=B(color);}
   internal void Cancel(){if(w.optTasks.TryGetValue(this,out var job))job.Cancel();}
   async Task Job(string what,Func<CancellationToken,Task> action){
     if(Running)return;
     using var source=new CancellationTokenSource();w.optTasks.Add(this,source);
     body.IsEnabled=nav.IsEnabled=start.IsEnabled=false;stop.IsEnabled=true;
     progress.Value=0;Tell(what,Blue);
     try{await action(source.Token);}
     catch(Exception ex){
       Tell(source.IsCancellationRequested?"已停止。排轴与注册库保持原样。":ex.Message,Gold);
     }finally{
       w.optTasks.Remove(this);body.IsEnabled=nav.IsEnabled=true;
       stop.IsEnabled=false;start.IsEnabled=Catalog!=null;
       if(Catalog==null)nav.Child=Block(Wrap(T("实验副本",Green,13,true),
         Btn("霜脉示例",async()=>await LoadExample()),Btn("打开实验…",async()=>await Open(null)),
         Btn("重取当前排轴",async()=>await LoadStudy(NewStudy(w.plan))),
         Btn("读取方案…",async()=>await Open(false))),Bar,4);
     }
   }
   void Invalidate(bool draw=false){
     if(Result!=null)Tell("实验设置已修改，需重新反演。",Gold);
     else Tell("修改仅保存在实验副本。可用「保存实验」保留两条排轴和观测值。");
     Result=null;progress.Value=0;w.lastExperiment=Study;
     if(draw)Render();
   }
   NumericField Field(J obj,string key,double min,double max,bool integer=false,double width=101,Action after=null,bool blank=false){
     var editor=new NumericField(obj[key].Str(),min,max,integer,x=>{
       obj[key]=string.IsNullOrWhiteSpace(x)?null:double.Parse(x,CultureInfo.InvariantCulture);
       Invalidate();after?.Invoke();
     },width,blank){Tag="反演-"+key};
     return editor;
   }
   static J ReadJson(Window owner,string title){
     var picker=new Microsoft.Win32.OpenFileDialog{Title=title,Filter="JSON 文件|*.json"};
     if(picker.ShowDialog(owner)!=true)return null;
     return J.Parse(File.ReadAllText(picker.FileName))??throw new InvalidDataException("文件内容为空。");
   }
   static void CheckStudy(J doc){
     if(doc?["format"].Str()!=Format||doc["version"].I()!=1||doc["plan"] is not Obj||
       doc["settings"]?["variables"] is not Arr vars||vars.Count>32||
       vars.Any(x=>x is not Obj||x["id"].Str()==""||new[]{"min","max","step"}.Any(k=>x[k]?.GetValueKind()!=JsonValueKind.Number)))
       throw new InvalidDataException("请选择本工作区保存的实验文件。普通排轴请用「读取方案」。");
     void Inspect(J cfg){
       if(cfg?["goals"] is not Arr goals||goals.Count>128||goals.Any(g=>g is not Obj||g["kind"].Str() is not ("hit" or "frame" or "stat")||
           g["kind"].Str()!="hit"&&g["path"] is not Arr)||cfg["samples"].I() is <1 or >1000||cfg["seed"].D() is <1 or >4294967295)
         throw new InvalidDataException("观测列表、样本数或随机种子无效。");
     }
     Inspect(doc["settings"]);
     if(doc["validation"] is {} v){if(v["plan"] is not Obj)throw new InvalidDataException("验证方案缺失。");Inspect(v);}
   }
   internal Task LoadStudy(J source,int openPage=0)=>Job("核对排轴与公开输入…",async token=>{
     CheckStudy(source);
     var query=new Obj{["cmd"]="fit-catalog",["plan"]=source["plan"].Copy()};
     if(source["validation"]!=null)query["validation"]=source["validation"].Copy();
     var catalog=await OptimizeRequest(query,token,_=>{});
     token.ThrowIfCancellationRequested();
     Study=source;Catalog=catalog;Result=null;search="";page=openPage;
     frames[0]=Math.Clamp(w.current,0,End(false));frames[1]=Validation!=null?Math.Clamp(w.current,0,End(true)):0;
     if(Variables.Count>0||Goals(false).Count>0||Validation!=null)w.lastExperiment=Study;
     Render();
     Tell(Inputs.Count==0?"此方案没有可用的公开输入。可从「实验」打开「霜脉示例」查看完整流程。":
       $"已读取 {Inputs.Count} 个公开输入。实验持有独立副本，主排轴变动后可重新取用。",Inputs.Count==0?Gold:Green);
   });
   internal async Task ReplaceAxis(bool test,J plan){
     if(Study==null&&!test){await LoadStudy(NewStudy(plan));return;}
     var next=Study.Copy();
     if(test){
       next["validation"]=plan==null?null:new Obj{["plan"]=plan.Copy(),["goals"]=new Arr(),
         ["samples"]=Config["samples"].Copy(),["seed"]=((long)Config["seed"].D()%4294967295L)+1};
     }else{
       next["plan"]=plan.Copy();
       next["settings"]["goals"]=new Arr();
       next["settings"]["variables"]=new Arr();
     }
     await LoadStudy(next,test?2:0);
     if(Study==next)w.lastExperiment=next;
   }
   async Task Open(bool? test){
     try{
       var file=ReadJson(w,test==null?"打开参数反演实验":test.Value?"读取独立验证排轴":"读取拟合排轴");
       if(file==null)return;
       if(test==null)await LoadStudy(file);else await ReplaceAxis(test.Value,file);
     }catch(Exception e){Tell(e.Message,Gold);}
   }
   async Task LoadExample(){
     try{await LoadStudy(Example());}catch(Exception e){Tell(e.Message,Gold);}
   }
   internal Task Fit()=>Job("准备反演…",async token=>{
     if(Variables.Count==0){Show(0);Tell("至少勾选一个公开输入。",Gold);return;}
     if(Goals(false).Count==0){Show(1);Tell("请添加拟合观测并输入实测值。",Gold);return;}
     foreach(bool test in Validation==null?new[]{false}:new[]{false,true}){
       if(Goals(test).Count==0||Goals(test).Any(g=>g["value"]==null)){
         Show(test?2:1);Tell("请填写"+(test?"验证":"拟合")+"轴实测值。",Gold);return;
       }
     }
     var query=Study.Copy().AsObject();query["cmd"]="fit";
     var result=await OptimizeRequest(query,token,msg=>{
       if(token.IsCancellationRequested)return;
       progress.Value=msg["done"].D()/Math.Max(1,msg["limit"].D());
       string best=msg["loss"]==null?"":"    最小误差 "+Display(msg["loss"].D());
       Tell($"{msg["stage"]}    {msg["done"]} / {msg["limit"]}{best}",Blue);
     });
     token.ThrowIfCancellationRequested();
     Result=result;progress.Value=1;Show(3);
     var r=result["report"];
     var check=r["validation"]?["fit"];
     bool complete=check!=null&&check["error"]==null&&check["within"].I()==Goals(true).Count;
     string summary=check==null?"未做独立验证":check["error"]!=null?"验证未能评分":
       $"验证在误差尺度内 {check["within"]} / {Goals(true).Count} 项";
     Tell($"同种子复算一致    有效 {r["valid"]} 组    失败 {r["failed"]} 组    {summary}    主排轴未修改。",
       complete&&r["failed"].I()==0?Green:Gold);
   });
   internal void Show(int tab){page=tab;Render();}
   static Border Card(UIElement item)=>new(){Child=item,Background=B("#2B2F35"),Padding=M(9,7),Margin=M(0,3),CornerRadius=new CornerRadius(4)};
   static StackPanel Labeled(string title,UIElement field)=>Row(T(title,Dim,12),field);
   void Render(){
     var tabs=Wrap();
     var names=new[]{"公开参数  "+Variables.Count,"拟合观测  "+Goals(false).Count,"独立验证  "+(Goals(true)?.Count??0),"误差报告"};
     foreach(int i in Enumerable.Range(0,4))tabs.Children.Add(Btn(names[i],()=>Show(i),page==i));
     var tools=w.LibraryMenus("inversion",
       ("实验",[
         new("打开实验…",async()=>await Open(null),"从文件读取实验、参数范围和观测数据。"),
         new("保存实验…",()=>w.WriteFile("参数反演实验|*.json","参数反演实验.json",Study.ToJsonString(Pretty)),"仅导出实验副本。"),
         null,new("霜脉示例",async()=>await LoadExample(),"载入示例并替换当前实验，保留主排轴。")]),
       ("工具",[new("圣遗物优化",()=>w.OpenOptimizer(),EditorHelp("optimizer"))]));
     nav.Child=Block(Wrap(tools,tabs),Bar,4);
     var doc=page switch{0=>Parameters(),1=>Observations(false),2=>Observations(true),_=>Report()};
     doc.Margin=M(10,7);body.Child=Scroll(doc);
   }
   UIElement AxisHeader(bool test){
     var plan=Model(test);
     string tip=test?"载入另一条排轴并清空验证观测。拟合参数保持原样。":"重新取用会清空本实验的参数选择与拟合观测。主排轴不变。";
     var row=Wrap(T(test?"验证轴":"拟合轴",Blue,14,true),
       T(plan==null?"未指定":plan["title"].Str()+"   ·   "+plan["duration"]+" s",White,13,true),
       Btn("取当前排轴",async()=>await ReplaceAxis(test,w.plan),false,tip),
       Btn("读取方案…",async()=>await Open(test),false,tip));
     if(test&&plan!=null)row.Children.Add(Btn("移除验证轴",async()=>await ReplaceAxis(true,null)));
     if(plan==null)return row;
     var preview=Wrap();
     if(plan["custom"].Yes()){
       var script=plan["script"].Str();
       var excerpt=Regex.Replace(script,@"\s+"," ").Trim();
       var label=Para("脚本   "+(excerpt.Length>145?excerpt[..142]+"…":excerpt),White);
       label.ToolTip=script;preview.Children.Add(label);
     }else{
       int last=-1,zone=-1;
       var steps=plan["steps"].AsArray();
       foreach(var action in steps.Take(18)){
         int i=action["who"].I(),z=action["zone"].I(1),n=action["times"].I();
         string key=action["key"].Str();
         bool wait=key=="wait";
         if(z!=zone){
           if(z!=1||plan["cycles"].I()>1||zone>=0)
             preview.Children.Add(T(z==0?"起手":z==1?"循环 ×"+plan["cycles"]:"收尾",Dim,12));
           zone=z;last=-1;
         }
         var member=plan["team"][i];
         w.people.TryGetValue(member["id"].Str(),out var person);
         var color=Palette.GetValueOrDefault(member["avatar"]?["el"].Str()??person?["el"].Str()??"",Blue);
         if(i!=last&&!wait){preview.Children.Add(T(Member(plan,i),color,12,true));last=i;}
         else if(preview.Children.Count>0)preview.Children.Add(T("→",Dim,12));
         var name=wait?$"等 {n} 帧":key=="returnpos"?$"回位 {n} 帧":w.db["actions"][key][0].Str()+(action["dashAfter"].Yes()?"+D":"")+(n>1?" ×"+n:"");
         var item=T(name,wait?Dim:White,13,true);
         item.ToolTip=(wait?"等待":w.db["actions"][key][1].Str())+"  "+action["params"];
         preview.Children.Add(item);
       }
       if(steps.Count>18)preview.Children.Add(T("… 共 "+steps.Count+" 步",Dim));
     }
     return Col(row,preview);
   }
 }
}
