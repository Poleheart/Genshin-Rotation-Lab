namespace Rotation;
partial class MainWin {
 readonly Dictionary<Border,CancellationTokenSource> optTasks=new();
 IEnumerable<OptPane> Optimizers()=>workspace.Leaves().Select(a=>a.Live?.Content).OfType<OptPane>();
 void OpenOptimizer()=>OpenModArea("圣遗物优化");
 static async Task<J> OptimizeRequest(Obj query,CancellationToken token,Action<J> progress,string tempRoot=null){
   token.ThrowIfCancellationRequested();
   await RuntimeHealth.Require(query["cmd"].Str()=="rotation-advice"?"rotation-advice":"optimize",token,plan:query["plan"]);
   var temp=tempRoot==null?Directory.CreateTempSubdirectory("rotation-study-"):null;
   try{
     var info=StartInfo(Path.Combine(Root,"engine/js/node.exe"),Root,"core/optimizer.cjs");
     ApplySimulationBudget(info);
     info.Environment["TEMP"]=info.Environment["TMP"]=tempRoot??temp.FullName;
     using var proc=Process.Start(info);
     using var stop=token.Register(()=>{try{proc.Kill(true);}catch{}});
     var err=proc.StandardError.ReadToEndAsync();
     await proc.StandardInput.WriteAsync(query.ToJsonString());proc.StandardInput.Close();
     J result=null;
     while(await proc.StandardOutput.ReadLineAsync() is string line){
       token.ThrowIfCancellationRequested();
       var msg=J.Parse(line);
       if(msg["result"]!=null)result=msg["result"];else progress(msg);
     }
     await proc.WaitForExitAsync();token.ThrowIfCancellationRequested();
     var error=await err;
     if(proc.ExitCode!=0||result==null)throw new Exception(error.Length>0?error:"未收到优化结果");
     return result;
   }finally{
     try{temp?.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
 }
 sealed class OptPane:Border {
   readonly MainWin w;
   public J cfg,report;
   Arr Pieces=>cfg["pieces"].AsArray();
   Arr Goals=>cfg["goals"].AsArray();
   readonly Border body=new();
   readonly TextBlock statusLine=Para("",Green);
   readonly ProgressBar bar=new(){Height=3,Maximum=1,Foreground=B(Green),Background=B(Back),BorderThickness=new Thickness(0)};
   readonly Button start,stop;
   string planKey="",snapshot="";
   int actor,part,page,pick,group,forWho;
   string cfgFile=>Path.Combine(Home,"studies",planKey+".json");
   int End=>(int)(w.plan["duration"].D()*60);
   string Actor(int i)=>w.Name(w.Id(i));
   string Part(int i)=>w.db["parts"][i].Str();
   string Stat(string k)=>k==""?"空白":w.db["stats"][k].Str();
   J Gear(int i,int j)=>w.Team[i]["pieces"][j];
   J Selection()=>Pieces.FirstOrDefault(v=>v["who"].I()==actor&&v["slot"].I()==part);
   static Obj Variable(int i)=>new(){{"row",i},{"key",""},{"min",0},{"max",99999}};
   static Obj Goal(string kind,string label,Arr path=null)=>new(){{"kind",kind},{"label",label},{"path",path},{"mode","max"},{"value",0},{"weight",1}};
   Obj NewPiece(){
     var vars=new Arr();
     for(int i=0;i<4;i++)if(Gear(actor,part)["subs"][i][0].Str()!="")vars.Add(Variable(i));
     return new(){{"who",actor},{"slot",part},{"star",0},{"level",-1},{"initial",-1},{"vars",vars}};
   }
   public OptPane(MainWin owner){
     w=owner;
     start=Btn("▶  开始优化",async()=>await Start(),true);
     stop=Btn("停止",()=>{if(w.optTasks.TryGetValue(this,out var c))c.Cancel();});stop.IsEnabled=false;
     Child=Docked(body,bottom:Col(bar,Block(Docked(statusLine,left:Row(start,stop)),Bar,4)));
     RefreshPlan();
   }
   void Defaults(){
     actor=part=page=pick=group=forWho=0;
     cfg=new Obj{{"seed",12345},{"budget",48},{"samples",6},{"verify",30},
       {"pieces",new Arr(NewPiece())},{"goals",new Arr(Goal("stat","全队秒伤",new Arr("dps","mean")))}};
   }
   public void RefreshPlan(){
     if(w.optTasks.TryGetValue(this,out var c))c.Cancel();
     string key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|",w.Team.Select(a=>a["id"].Str())))))[..24];
     if(planKey!=key){
       planKey=key;Defaults();
       try{
         if(File.Exists(cfgFile)){
           cfg=J.Parse(File.ReadAllText(cfgFile));
           if(Pieces.Count>0){actor=Pieces[0]["who"].I();part=Pieces[0]["slot"].I();}
           Render();
         }
       }catch{Defaults();}
     }
     report=null;page=Math.Min(1,page);bar.Value=0;
     Tell("只预览候选，应用后可用 Ctrl + Z 撤销。",Dim);Render();
   }
   void Tell(string s,string color=Green){statusLine.Text=s;statusLine.Foreground=B(color);}
   void Changed(bool render=false){
     report=null;bar.Value=0;
     try{Directory.CreateDirectory(Path.GetDirectoryName(cfgFile));Atomic(cfgFile,cfg.ToJsonString());}
     catch(Exception e){Tell(e.Message,Gold);}
     if(render)Render();
   }
   NumericField Num(J data,string k,double lo,double hi,bool whole=true,double width=84,Action after=null)=>
     new(data[k].Str(),lo,hi,whole,x=>{data[k]=double.Parse(x,CultureInfo.InvariantCulture);Changed();after?.Invoke();},width);
   public void ShowPage(int index,int category=0){page=index;group=category;Render();}
   void Render(){
     var tabs=Wrap();
     string[] names=[$"副词条   {Pieces.Sum(x=>x["vars"].AsArray().Count)}",$"目标与约束   {Goals.Count}","候选对比"];
     foreach(int n in Enumerable.Range(0,3))tabs.Children.Add(Btn(names[n],()=>{page=n;Render();},page==n));
     tabs.Children.Add(Btn("参数反演 ↗",()=>w.SwapStudy(this,"参数反演"),false,"切换到独立实验副本，不会改变正式优化范围。"));
     tabs.Children.Add(Btn("重置设置",()=>{Defaults();Changed(true);},false,"恢复本队默认的自变量、目标和采样设置"));
     var p=Col(Block(tabs,Bar,3));
     if(page!=2)p.Children.Add(Block(Wrap(
       Row(T("候选上限",Dim),Num(cfg,"budget",1,5000)),Row(T("初筛次数",Dim),Num(cfg,"samples",1,1000)),
       Row(T("复核次数",Dim),Num(cfg,"verify",1,1000)),Row(T("随机种子",Dim),Num(cfg,"seed",1,2147483647,true,124))),Back,4));
     var panel=page switch {0=>Variables(),1=>Objectives(),_=>Results()};
     panel.Margin=M(8,6);p.Children.Add(panel);body.Child=Scroll(p);
   }
   static ComboBox StageChoice(int[] valid,int current,int auto,Func<int,string> label,Action<int> onChange){
     // Old settings can refer to a different set on this slot. Keep the
     // original selection visible and flagged until the user changes it.
     int[] choices=[auto,..valid];
     if(!choices.Contains(current))choices=[..choices,current];
     return Pick(choices.Select(i=>i==auto?"自动":label(i)+(valid.Contains(i)?"":" · 不符")),
       Array.IndexOf(choices,current),i=>onChange(choices[i]),98);
   }
   StackPanel Variables(){
     var names=Wrap();var parts=Wrap();
     foreach(int i in Enumerable.Range(0,w.Team.Count)){
       var b=Btn(Actor(i),()=>{actor=i;Render();},i==actor);b.Foreground=B(w.ColorOf(w.Id(i)));names.Children.Add(b);
     }
     foreach(int j in Enumerable.Range(0,5)){
       bool exists=Pieces.Any(v=>v["who"].I()==actor&&v["slot"].I()==j);
       parts.Children.Add(Btn((exists?"●  ":"")+Part(j),()=>{part=j;Render();},part==j));
     }
     var p=Col(names,parts);
     var s=Selection();var item=Gear(actor,part);
     var head=Wrap(T(Actor(actor)+"   /   "+Part(part),w.ColorOf(w.Id(actor)),15,true),T(Stat(item["main"].Str())+"   "+item["value"],Gold));
     head.Children.Add(s==null?Btn("＋ 加入优化",()=>{Pieces.Add(NewPiece());Changed(true);},true):
       Btn("移除此部位",()=>{Pieces.Remove(s);Changed(true);}));
     p.Children.Add(Block(head,Back,5));
     if(s!=null){
       string key=item["set"].Str();
       J mod=w.Team[actor]["equipment"]?[key];
       int[] stars=mod!=null?Enumerable.Range(1,5).Where(n=>n>=mod["minStar"].I(1)&&n<=mod["star"].I(5)).ToArray():
         w.db["setStars"]?[key] is Arr valid?valid.Select(n=>n.I()).ToArray():[1,2,3,4,5];
       int selected=s["star"].I();
       int[] possible=stars.Contains(selected)?[selected]:stars;
       int maxLevel=possible.Max() switch{1 or 2=>4,3=>12,4=>16,_=>20};
       int[] initial=possible.SelectMany(n=>Enumerable.Range(Math.Max(0,n-2),n==1?1:2)).Distinct().Order().ToArray();
       p.Children.Add(Wrap(Row(T("星级",Dim),StageChoice(stars,selected,0,n=>n+" ★",i=>{s["star"]=i;Changed(true);})),
         Row(T("等级",Dim),StageChoice(Enumerable.Range(0,maxLevel+1).ToArray(),s["level"].I(-1),-1,n=>"+"+n,i=>{s["level"]=i;Changed(true);})),
         Row(T("初始副词条",Dim),StageChoice(initial,s["initial"].I(-1),-1,n=>n+" 条",i=>{s["initial"]=i;Changed(true);}))));
       if(selected>0&&!stars.Contains(selected)||s["level"].I(-1)>maxLevel||s["initial"].I(-1)>=0&&!initial.Contains(s["initial"].I()))
         p.Children.Add(Para("所选星级、等级或初始条数不适用于这件圣遗物。请改为自动或重新选择。",Gold));
       p.Children.Add(Para("自动匹配主词条数值和强化档位。初始条数有多种可能时取较少值，已知原件时可手动指定。"));
     }
     foreach(int i in Enumerable.Range(0,4)){
       var old=item["subs"][i];string key=old[0].Str();
       var vars=s?["vars"].AsArray();var v=vars?.FirstOrDefault(x=>x["row"].I()==i);
       var row=Wrap();
       var check=Check($"{i+1}    {Stat(key)}    {old[1]}",v!=null,on=>{
         if(on){var x=Variable(i);if(key=="")x["key"]="*";vars.Add(x);}else vars.Remove(v);
         Changed(true);
       });check.IsEnabled=s!=null;check.Width=202;row.Children.Add(check);
       if(v!=null){
         var choices=new List<(string,string)>{("","保留种类"),("*","任意合法属性")};
         foreach(var k in w.db["subKeys"].AsArray())if(k.Str()!=item["main"].Str())choices.Add((k.Str(),Stat(k.Str())));
         row.Children.Add(KeyPick(choices,v["key"].Str(),k=>{v["key"]=k;Changed();},151));
         row.Children.Add(Row(T("下限",Dim),Num(v,"min",0,99999,false,90),T("上限",Dim),Num(v,"max",0,99999,false,90)));
       }else row.Children.Add(T("锁定",Dim));
       p.Children.Add(Block(row,i%2==0?PanelBg:"#292D33",4));
     }
     p.Children.Add(Para("数值按面板填写，例如暴击率 10% 填 10。99999 表示放开上限。仅调整勾选项，锁定项同样占用强化次数。"));
     var chosen=Wrap(T("参与优化",White,13,true));
     foreach(var v in Pieces){
       int i=v["who"].I(),j=v["slot"].I();
       chosen.Children.Add(Btn($"{Actor(i)} · {Part(j)}   {v["vars"].AsArray().Count} 条",()=>{actor=i;part=j;Render();},s==v));
     }
     p.Children.Add(Block(chosen,Back,4));
     p.Children.Add(Wrap(Btn("校验强化范围",async()=>await Start(bounds:true)),Btn("设置目标与约束   →",()=>{page=1;Render();},true),Para("设置按队伍及站位保存在本机。")));
     return p;
   }
   static readonly string[] directions=["max","min","target","ge","le"];
   static readonly string[] modes=["最大化","最小化","接近指定值","至少 ≥","至多 ≤"];
   internal static readonly string[] ops=["sum","count","peak","avg","crit","first","last"];
   internal static readonly string[] opNames=["合计","命中次数","单次最高","每击平均","暴击次数","首次帧","末次帧"];
   internal static readonly string[] hitNames=["伤害","倍率","固定伤害","基础伤害加成","擢升"];
   internal static readonly int[] hitIndices=[6,10,11,12,13];
   static string[] ActorResources(string id)=>id switch{
     "sandrone"=>["解算功率","改进战术","改进战术剩余帧","本轮冷凝射线","功率过载","解算模式"],
     "nefer"=>["草露","山月草露","剩余幻戏","伪秘之帷","草露进度%","草露生成剩余帧"],
     "columbina"=>["引力","山月草露可生成","额度重置剩余帧"],"mavuika"=>["战意","夜魂值"],
     "raidenshogun"=>["愿力"],"neuvillette"=>["可吸收源水之滴"],"furina"=>["气氛值"],
     "alhaitham"=>["琢光镜"],"skirk"=>["蛇之狡谋","虚境裂隙"],"navia"=>["裂晶弹片"],
     "yanfei"=>["丹火印"],"wanderer"=>["空居力"],"ningguang"=>["星璇"],"xianyun"=>["仙力助推"],
     "lyney"=>["隐具余数"],"shikanoinheizou"=>["变格"],"mualani"=>["浪势充能","夜魂值"],
     "kachina" or "chasca" or "citlali" or "iansan" or "ifa" or "kinich" or "ororon" or "varesa" or "xilonen" or "aetherpyro" or "luminepyro"=>["夜魂值"],
     _=>[]
   };
   void AddGoal(Obj goal){Goals.Add(goal);Changed(true);Tell("已添加目标，可继续添加或修改方向、帧和权重。");}
   StackPanel Objectives(){
     var p=Col();
     var forms=Wrap();
     foreach(var (name,tab) in new[]{"全程统计","角色统计","指定帧","逐击 / 区间","全部字段"}.Select((x,i)=>(x,i)))
       forms.Children.Add(Btn(name,()=>{group=tab;Render();},group==tab));
     p.Children.Add(forms);
     var controls=Wrap();var items=new List<(string label,Arr path)>();
     var who=forWho;
     if(group is 1 or 2)controls.Children.Add(Pick(Enumerable.Range(0,w.Team.Count).Select(Actor),who,i=>{forWho=i;Render();},130));
     int f=Math.Min(w.current,End);
     var frame=new NumericField(f.ToString(),0,End,true,v=>f=int.Parse(v),92);
     if(group is 2 or 4)controls.Children.Add(Row(T("帧",Dim),frame,Btn("取时间轴",()=>{f=Math.Min(w.current,End);frame.Text=f.ToString();})));
     if(group==0)items.AddRange([("全队秒伤",new("dps","mean")),("累计伤害",new("total_damage","mean")),("秒伤中位数",new("dps","q2")),("最低秒伤",new("dps","min")),("最高秒伤",new("dps","max")),("秒伤标准差",new("dps","sd")),("每秒治疗量",new("hps","mean"))]);
     if(group==1){
       items.AddRange([("角色秒伤",new("character_dps",who,"mean")),("站场时间",new("field_time",who,"mean")),("结束时元素能量",new("end_stats",who,"ending_energy","mean"))]);
       foreach(var (name,key) in new[]{("能量不足","insufficient_energy"),("战技冷却","skill_cd"),("爆发冷却","burst_cd"),("换人冷却","swap_cd"),("闪避冷却","dash_cd"),("体力不足","insufficient_stamina"),("动作间隔","action_interval")})
         items.Add((name+"等待时间（秒）",new("failed_actions",who,key,"mean")));
     }
     if(group==2){
       for(int i=0;i<attributes.Length;i++)items.Add((attributes[i],new(6,who,i)));
       foreach(string name in ActorResources(w.Id(who)))items.Add((name,new(6,who,15,name)));
       string stack=w.Team[who]["weapon"].Str() switch{"starsealededict"=>"炬中法度","whirlinghymn"=>"告真的蜜酿",_=>null};
       if(stack!=null)items.Add((stack,new(6,who,15,stack)));
       items.AddRange([("当帧伤害（命中）",new(-1)),("当帧伤害（结算）",new(-2)),("全队累计伤害（结算）",new(5)),("体力",new(1)),("换人冷却帧",new(2)),("当前动作经过帧",new(10,"elapsed")),("护盾剩余量合计",new(10,"shield"))]);
     }
     if(group<=2){
       int select=group==2?10:0;
       controls.Children.Add(Pick(items.Select(x=>x.label),select,i=>select=i,181));
       controls.Children.Add(Btn("＋ 添加目标",()=>{
         var (name,path)=items[select];bool isFrame=group==2;
         if(isFrame&&path[0].I() is -1 or -2){Hit(f,f,path[0].I()==-1);return;}
         var g=Goal(isFrame?"frame":"stat",(group==1||isFrame&&path[0].I()==6?Actor(who)+" · ":"")+name,path);
         if(isFrame){g["frame"]=f;if(path.At(2).I()==15)g["optional"]=true;}
         AddGoal(g);
       },true));
     }else if(group==3){
       controls.Children.Add(Btn("＋ 区间目标",()=>Hit(0,End),true));
       controls.Children.Add(Btn("＋ 时间轴当前帧",()=>Hit(f,f)));
     }else controls.Children.Add(Btn("浏览统计与该帧的数值字段",async()=>await Start(true,f),true));
     void Hit(int a,int b,bool contact=false){
         var g=Goal("hit","逐击");g["clock"]=contact?"contact":"settled";g["from"]=a;g["to"]=b;g["who"]=-1;g["target"]=0;g["index"]=6;g["op"]="sum";g["filter"]="";AddGoal(g);
     }
     p.Children.Add(Block(controls,Back,5));
     p.Children.Add(Para("按权重合并相对基准的改善幅度。“至少”和“至多”为硬约束，先满足约束再比较得分。指定帧和区间取多次模拟的平均值。"));
     int n=0;
     foreach(var g in Goals){
       var box=Col();int index=Array.IndexOf(directions,g["mode"].Str());
       box.Tag=Handbook.GoalGuide(g["kind"].Str());
       var trace=Btn("查看曲线",()=>{
         var error=w.ShowGoal(this,g);
         if(error!=null)Tell(error,Gold);
         else Tell("已添加目标曲线。逐帧与逐击取时间轴样本，全程统计取本次模拟结果。");
       },false,"定位到目标帧或区间终点。逐帧与逐击取时间轴样本，可能与多样本评分不同。");
       box.Children.Add(Docked(Para($"{++n:D2}    {g["label"]}",Blue),right:Row(trace,Btn("移除",()=>{Goals.Remove(g);Changed(true);}))));

       if(g["kind"].Str()=="hit"){
         var all=new[]{"全队"}.Concat(Enumerable.Range(0,w.Team.Count).Select(Actor));
         var targets=w.plan["enemyBlueprint"]?["program"]?["scene"]?["units"] is Arr members?
           new[]{"全部敌人"}.Concat(members.Select((unit,j)=>$"目标 {j+1} · {unit["name"]}")):
           new[]{"全部敌人"}.Concat(Enumerable.Range(1,EnemyLibrary.TargetCount(w.plan)).Select(x=>(x>w.plan["targets"].I()?"增援位置 ":"敌人 ")+x));
         box.Children.Add(Wrap(Pick(all,g["who"].I()+1,i=>{g["who"]=i-1;Changed();},118),
           Pick(targets,g["target"].I(),i=>{g["target"]=i;Changed();},106),
           Pick(hitNames,Array.IndexOf(hitIndices,g["index"].I()),i=>{g["index"]=hitIndices[i];Changed();},127),
           Pick(opNames,Array.IndexOf(ops,g["op"].Str()),i=>{g["op"]=ops[i];Changed();},124)));
         box.Children.Add(Wrap(Pick(["结算帧","命中帧"],g["clock"].Str()=="contact"?1:0,i=>{g["clock"]=i==1?"contact":"settled";Changed();},95),Row(T("F",Dim),Num(g,"from",0,End),T("至",Dim),Num(g,"to",0,End)),Btn("取当前帧",()=>{g["from"]=Math.Min(w.current,End);g["to"]=Math.Min(w.current,End);Changed(true);}),
           Row(T("技能 / 元素 / 反应",Dim),Box(g["filter"].Str(),146,v=>{g["filter"]=v.Trim();Changed();}))));
       }
       var line=Wrap();
       if(g["kind"].Str()=="frame")line.Children.Add(Row(T("F",Dim),Num(g,"frame",0,End),Btn("取当前帧",()=>{g["frame"]=Math.Min(w.current,End);Changed(true);})));
       line.Children.Add(Pick(modes,index,i=>{g["mode"]=directions[i];Changed(true);},127));
       if(index>=2)line.Children.Add(Row(T("目标值",Dim),Num(g,"value",-1e12,1e12,false,134)));
       line.Children.Add(Row(T(index>=3?"违约权重":"权重",Dim),Num(g,"weight",.001,100000,false,90)));
       box.Children.Add(line);p.Children.Add(Block(box,n%2==1?"#2A2E34":PanelBg,5));
     }
     if(n==0)p.Children.Add(Para("请先从上方添加目标。",Gold));
     if(Goals.Any(x=>x["kind"].Str()=="hit"))p.Children.Add(Para("命中帧对应逐击表，结算帧对应实际伤害回调，可能晚一帧。旧目标默认用结算帧。区间包含首尾，增援按位置累计各批次。留空包含全部来源。没有匹配时首末帧记为结束帧 + 1，其余记 0。"));
     return p;
   }
   void Fields(J data,int frame)=>SelectField(w,data,frame,Actor,AddGoal);
   internal static void SelectField(MainWin w,J data,int frame,Func<int,string> Actor,Action<Obj> add,bool experiment=false){
     var dialog=Dialog(w,"选择数值字段",760,640);
     var list=new ListBox{Background=B(Back),Foreground=B(White),BorderThickness=new Thickness(0)};
     var rows=new List<(string name,Arr path,bool isFrame,string field)>();
     int seq=0,frameSeq=0;
     foreach(var k in new[]{"frames","stats"})foreach(var path in data[k].AsArray()){
       var a=path.AsArray();var key=string.Join(" / ",a.Select(x=>x.Str()));
       if(k=="frames"&&a[0].I()==6&&a.Count>=3)key=Actor(a[1].I())+" · "+(a[2].I()<14?attributes[a[2].I()]:a[2].I()==15?"专属资源":"状态")+"    "+key;
       string alias=k=="stats"?data["aliases"][seq++].Str():data["frameNames"][frameSeq++].Str();
       if(alias!="")key=alias+"    "+key;
       var field=key;
       if(experiment){
         if(k=="frames"&&a[0].I()==6&&a.Count>=3){
           int col=a[2].I();
           var part=col>=0&&col<14?attributes[col]:col==15?"专属资源":"状态";
           string extra=alias!=""?alias:a.Count>3?a[3].Str():"";
           field=Actor(a[1].I())+" · "+part+(extra==""?"":" · "+extra);
         }else if(alias!="")field=alias;
       }
       rows.Add(((k=="frames"?"逐帧":"统计")+"   "+key,a,k=="frames",field));
     }
     var filtered=rows;
     void Filter(string text){
       filtered=rows.Where(x=>text.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(t=>x.name.Contains(t,StringComparison.OrdinalIgnoreCase))).ToList();
       list.ItemsSource=filtered.Select(r=>r.name).ToArray();list.SelectedIndex=0;
     }
     var search=Box("",double.NaN,Filter);Filter("");
     void Select(){
       if(list.SelectedIndex<0)return;
       var (name,path,isFrame,field)=filtered[list.SelectedIndex];
       var g=Goal(isFrame?"frame":"stat",experiment?field:name,path.Copy().AsArray());
       if(experiment)g["field"]=field;
       if(isFrame)g["frame"]=frame;
       dialog.Close();add(g);
     }
     list.MouseDoubleClick+=(_,_)=>Select();
     dialog.Content=Block(Docked(list,Col(Para($"全程统计与 F{frame} 的数值字段。按路径搜索，可用空格分隔关键词。角色数组从 0 开始。"),search),
       Wrap(Btn("添加所选字段",Select,true),T(experiment?"缺失时不参与评分。可对单项观测勾选「缺失按零」。":"候选中消失的状态或来源按 0 计算。",Dim))),PanelBg,10);
     dialog.Loaded+=(_,_)=>search.Focus();dialog.ShowDialog();
   }
   public void Ranges(J data){
     var dialog=Dialog(w,"强化范围校验",710,560);
     var list=Col(Para("列出满足所有锁定项和上下限时，每条属性单独能达到的范围。强化只能取离散档位，各条上限未必能同时达到。"));
     foreach(var m in data.AsArray()){
       list.Children.Add(Block(Wrap(T(m["title"].Str(),Blue,14,true),T($"{m["star"]} ★ +{m["level"]}   ·   初始 {m["initial"]} 条   ·   共 {m["total"]} 次取值   ·   {m["size"]} 种分配")),Back,4));
       if(m["note"].Str()!="")list.Children.Add(Para(m["note"].Str(),Gold));
       int row=0;
       foreach(var a in m["ranges"].AsArray()){
         string Values(J v)=>Stat(v["key"].Str())+"   "+v["min"]+(v["min"].D()==v["max"].D()?"":" – "+v["max"]);
         list.Children.Add(Para(++row+"     "+string.Join("    ·    ",a.AsArray().Select(Values)),White));
       }
     }
     dialog.Content=Block(Docked(Scroll(list),bottom:Btn("关闭",dialog.Close)),PanelBg,12);
     dialog.ShowDialog();
   }
   public async Task Start(bool fields=false,int frame=0,bool bounds=false){
     if(w.optTasks.ContainsKey(this))return;
     using var token=new CancellationTokenSource();w.optTasks.Add(this,token);
     body.IsEnabled=start.IsEnabled=false;stop.IsEnabled=true;
     var before=w.plan.ToJsonString();bar.Value=0;
     Tell(fields?"正在读取数值字段…":"正在核对圣遗物…",Blue);
     try{
       var query=new Obj{{"cmd",fields?"fields":bounds?"bounds":"optimize"},{"frame",frame},{"plan",w.plan.Copy()},{"settings",cfg.Copy()}};
       var data=await OptimizeRequest(query,token.Token,msg=>{
         bar.Value=msg["done"].D()/Math.Max(1,msg["limit"].D());
         string best=msg["best"] is Arr a?"    第一项目标  "+F(a[0].D(),3):"";
         Tell($"{msg["stage"]}   {msg["done"]} / {msg["limit"]}"+best,Blue);
       });
       if(before!=w.plan.ToJsonString()){Tell("排轴已变动，请重新运行。",Gold);return;}
       if(bounds){Tell("强化范围校验通过。");Ranges(data);return;}
       if(fields){Tell("已读取数值字段。");Fields(data,frame);return;}
       report=data;snapshot=before;pick=0;page=2;bar.Value=1;Render();
       bool ok=report["finalists"][0]["loss"].D()==0;
       Tell(ok?"对比完成，尚未改动排轴。":"本次未找到满足全部约束的候选，可扩大搜索数量或调整约束。",ok?Green:Gold);
     }catch(Exception e){
       Tell(token.IsCancellationRequested?"已停止，原方案未更改。":e.Message,Gold);
     }finally{w.optTasks.Remove(this);body.IsEnabled=start.IsEnabled=true;stop.IsEnabled=false;}
   }
   J Candidate=>report["finalists"][pick];
   string Describe(J g){
     string k=g["kind"].Str();
     if(k=="frame")return $"F{g["frame"]} · {g["label"]}";
     if(k!="hit")return g["label"].Str();
     int i=g["who"].I();string who=i<0?"全队":Actor(i);
     string target=g["target"].I()>0?(g["target"].I()>w.plan["targets"].I()?" · 增援位置 ":" · 敌人 ")+g["target"]:"";
     int op=Array.IndexOf(ops,g["op"].Str());
     string metric=(op is 0 or 2 or 3?hitNames[Array.IndexOf(hitIndices,g["index"].I())]:"")+opNames[op];
     return $"{(g["clock"].Str()=="contact"?"命中":"结算")} F{g["from"]}–{g["to"]} · {who}{target} · {g["filter"]} {metric}";
   }
   StackPanel Results(){
     var p=Col();
     if(report==null){p.Children.Add(Para("开始优化后，在这里对比原方案和候选的每项目标、约束及强化明细。"));return p;}
     var all=report["finalists"].AsArray();var x=Candidate;bool feasible=x["loss"].D()==0;
     string how=report["exhaustive"].Yes()?"已遍历":"抽样搜索";
     p.Children.Add(Para($"{how}    {report["count"]} 个候选    /    {report["size"]} 种强化分配      ·      对比样本 {report["verify"]} 次      ·      评分种子 {report["evaluationSeed"]}",Dim));
     var options=Wrap();
     for(int j=0;j<all.Count;j++){
       int k=j;var cand=all[k];string mark=cand["loss"].D()>0?"未达标":cand["score"].D().ToString("+0.00%;-0.00%;0.00%");
       options.Children.Add(Btn($"#{k+1}   {mark}",()=>{pick=k;Render();},pick==k));
     }
     p.Children.Add(options);
     if(report["baseInputBatch"] is J baseline)p.Children.Add(InputReport(baseline,"基准输入"));
     if(x["inputBatch"] is J sampleInputs)p.Children.Add(InputReport(sampleInputs,"候选 #"+(pick+1)));
     var sample=new NumericField("1",1,report["verify"].I(),true,null,81);
     var inspect=Btn("调试候选",async()=>await Preview(int.Parse(sample.Text),false),false,"用实际评分批次重放所选样本，保留当前方案");
     var original=Btn("调试基准",async()=>await Preview(int.Parse(sample.Text),true),false,"用相同种子重放未应用候选的基准");
     p.Children.Add(Wrap(T("回看样本",Dim),sample,T("/ "+report["verify"],Dim),inspect,original));
     var apply=Btn("应用并模拟",()=>Apply(false),true);apply.IsEnabled=feasible&&x["cost"].I()>0;
     var save=Btn("另存候选",()=>Apply(true));save.IsEnabled=feasible;
     string rank=!feasible?"未满足约束":x["pareto"].Yes()?"非支配解":"可行解";
     p.Children.Add(Block(Wrap(T($"#{pick+1}   {rank}   ·   改动 {x["cost"]} 条",feasible?Green:Gold,14,true),apply,save,Btn("导出对比",()=>w.WriteFile("JSON|*.json","优化对比.json",new Obj{{"settings",cfg.Copy()},{"result",report.Copy()}}.ToJsonString(Pretty)))),Back,4));
     p.Children.Add(Para("按钮百分比为综合得分。非支配解表示在所列可行候选中，没有其他候选能在所有目标上都不差且至少一项更好。"));
     for(int i=0;i<Goals.Count;i++){
       var g=Goals[i];int mode=Array.IndexOf(directions,g["mode"].Str());
       double v=x["vals"][i].D(),b=report["base"][i].D(),t=g["value"].D();
       bool good=mode switch{0=>v>=b,1=>v<=b,2=>Math.Abs(v-t)<=Math.Abs(b-t),3=>t-v<=1e-12*Math.Max(1,Math.Abs(t)),_=>v-t<=1e-12*Math.Max(1,Math.Abs(t))};
       var label=Describe(g)+"     "+modes[mode]+(mode>1?" "+t:"");
       p.Children.Add(Block(Col(Para(label,Blue),Wrap(T("基准  "+F(b,3)),T("→   "+F(v,3),good?Green:Gold,15,true),
        T("差值   "+(v>b?"+":"")+F(v-b,3),Dim),T(mode>=3?(good?"达标":"未达标"):"权重  "+g["weight"],good?Green:Gold))),i%2==0?"#292D33":PanelBg,4));
     }
     int n=0;
     foreach(var patch in x["patch"].AsArray()){
       var meta=report["meta"][n++];int who=patch["who"].I();
       p.Children.Add(Block(Wrap(T(meta["title"].Str(),w.ColorOf(w.Id(who)),14,true),T($"{meta["star"]} ★ +{meta["level"]}   ·   初始 {meta["initial"]} 条   ·   共 {meta["total"]} 次取值",Dim)),Back,4));
       if(meta["note"].Str()!="")p.Children.Add(Para(meta["note"].Str(),Gold));
       for(int i=0;i<4;i++){
         var old=Gear(who,patch["slot"].I())["subs"][i];var now=patch["subs"][i];
         var proof=patch["proof"][i].AsArray();if(proof.Count==0)continue;
         string Label(J a)=>Stat(a[0].Str())+"   "+a[1];
         var a=T(Label(old),Dim);a.Width=185;
         var b=T("→   "+Label(now),J.DeepEquals(old,now)?White:Green);b.Width=203;
         p.Children.Add(Wrap(a,b,T(string.Join(" + ",proof.Select(z=>z.Str())),Dim,12)));
       }
     }
     return p;
   }
   J Patched(bool baseline)=>WorkOptimized(w.plan,baseline?null:Candidate);
   internal async Task<TraceArchive.Saved> Review(int sample,bool baseline,CancellationToken token){
     if(report==null||snapshot!=w.plan.ToJsonString())throw new InvalidOperationException("原方案已更改，请重新搜索。");
     var copy=Patched(baseline);
     copy["fixedSeed"]=report["evaluationSeed"].Copy();
     copy["iterations"]=report["verify"].Copy();
     string label=baseline?"优化基准":"优化候选 #"+(pick+1);
     var draft=w.blueprints==null?null:Blueprint.Serialize(w.blueprints.Doc);
     var query=new Obj{["debug"]=new Obj{["sample"]=sample,["limit"]=200000}};
     var data=await Bridge("debug",copy,query,token);
     var recorded=await w.PrepareTrace(copy,data,draft,token);
     if(snapshot!=w.plan.ToJsonString()||report==null)throw new InvalidOperationException("原方案已更改，请重新搜索。");
     var names=data["ids"].AsArray().Select(x=>w.Name(x.Str())).ToArray();
     TraceArchive.Attach(recorded,data,names);
     int frame=Goals.FirstOrDefault(g=>g["kind"].Str()=="frame")?["frame"].I(-1)??-1;
     TraceRow step;
     if(frame>=0){
       frame=Math.Min(recorded.TotalFrames,frame);
       step=recorded.At(frame).FirstOrDefault();
     }else{
       step=recorded.Rows.FirstOrDefault(x=>x.Kind=="hit")??recorded.Rows.FirstOrDefault();
       frame=step?.Frame??0;
     }
     return new(recorded,frame,step?.Seq??0,data,label);
   }
   async Task Preview(int sample,bool baseline){
     if(w.optTasks.ContainsKey(this))return;
     using var token=new CancellationTokenSource();w.optTasks.Add(this,token);
     body.IsEnabled=start.IsEnabled=false;stop.IsEnabled=true;
     Tell("按本次评分种子采集第 "+sample+" 个样本…",Blue);
     try{
       var saved=await Review(sample,baseline,token.Token);
       token.Token.ThrowIfCancellationRequested();
       Tell("已重放"+saved.Label+"，原方案未更改。");
       new MainWin(w,saved).ShowDialog();
     }catch(Exception e){
       Tell(token.IsCancellationRequested?"已停止重放。":e.Message,Gold);
     }finally{w.optTasks.Remove(this);body.IsEnabled=start.IsEnabled=true;stop.IsEnabled=false;}
   }
   public void Apply(bool save){
     if(report==null||snapshot!=w.plan.ToJsonString()){Tell("原方案已更改，请重新搜索。",Gold);return;}
     if(Candidate["loss"].D()>0)return;
     var copy=Patched(false);
     if(save){w.WriteFile("排轴方案|*.json","优化方案.json",copy.ToJsonString(Pretty));return;}
     if(w.busy){Tell("请等当前模拟结束后再应用。",Gold);return;}
     w.Use(copy);Tell("已应用并重新模拟。Ctrl + Z 可撤销。");
   }
 }
}
