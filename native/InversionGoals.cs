namespace Rotation;

partial class MainWin {
 sealed partial class FitPane {
   // The two sheets own their own goal arrays and sampling settings.
   internal void AddObservation(bool test,Obj g){
     if(Goals(test).Count>=128){Tell("每条排轴最多 128 项观测。",Gold);return;}
     g["weight"]=1;g["scale"]=1;g["value"]=null;g["mode"]="target";
     Goals(test).Add(g);Invalidate(true);
     Tell("请填写实测值，或从含已知参数的同一排轴读取观测。",Blue);
     if(body.Child is ScrollViewer scroll)scroll.ScrollToBottom();
   }
   internal Task BrowseFields(bool test,int frame)=>Job("正在读取该帧可观测的字段…",async token=>{
     var plan=Model(test);
     var data=await OptimizeRequest(new Obj{["cmd"]="fields",["frame"]=frame,["plan"]=plan.Copy(),
       ["samples"]=Math.Min(Options(test)["samples"].I(),3),["seed"]=Options(test)["seed"].Copy()},token,_=>{});
     token.ThrowIfCancellationRequested();Tell("已读取字段。");
     OptPane.SelectField(w,data,frame,i=>Member(plan,i),g=>AddObservation(test,g),true);
   });
   internal Task Sample(bool test,J reference)=>Job("用参考方案采集观测…",async token=>{
     if(Goals(test).Count==0){Tell("请先选择要采集的观测。",Gold);return;}
     var data=await OptimizeRequest(new Obj{["cmd"]="fit-measure",["plan"]=Model(test).Copy(),
       ["reference"]=reference.Copy(),["settings"]=new Obj{["seed"]=Options(test)["seed"].Copy(),
         ["samples"]=Options(test)["samples"].Copy(),["goals"]=Goals(test).Copy()}},token,_=>{});
     token.ThrowIfCancellationRequested();
     var series=data["values"].AsArray();
     for(int i=0;i<series.Count;i++)Goals(test)[i]["value"]=series[i].Copy();
     Invalidate(true);Tell("已填入 "+series.Count+" 项观测。参考方案和其中的参数未带入本实验。",Green);
   });
   async Task LoadReference(bool test){
     try{
       var plan=ReadJson(w,"从同一条排轴的参考方案读取观测值");
       if(plan!=null)await Sample(test,plan);
     }catch(Exception e){Tell(e.Message,Gold);}
   }
   StackPanel Observations(bool test){
     var panel=Col(AxisHeader(test));
     var plan=Model(test);
     if(test){
       panel.Children.Add(Para("先按拟合轴选出参数，再用另一条排轴检查偏差。验证值不会参与搜索和排名。",Dim));
       if(plan==null){
         panel.Children.Add(Card(Col(T("尚未设置验证排轴",Gold,14,true),
           Para("可在主排轴中调整动作顺序、次数或等待帧，再回到这里点「取当前排轴」。也可以直接读取另一份排轴方案。"),
           Para("没有验证排轴时仍可拟合，报告将标记为未验证。"))));return panel;
       }
       if(Catalog["same"].Yes())panel.Children.Add(Para("当前两条排轴动作相同，请更换验证轴。",Gold));
       foreach(var p in Inputs.Where(p=>p["compatible"]?.Yes()==false&&Selected(p["id"].Str())!=null))
         panel.Children.Add(Para("验证轴无法绑定  "+p["group"]+" · "+p["name"],Gold));
     }
     var cfg=Options(test);
     var all=Goals(test);
     int idx=test?1:0,limit=End(test);
     var at=new NumericField(frames[idx].ToString(),0,limit,true,x=>frames[idx]=int.Parse(x),83);
     panel.Children.Add(Wrap(Labeled("样本数",Field(cfg,"samples",1,1000,true,85)),
       Labeled("随机种子",Field(cfg,"seed",1,4294967295,true,130)),
       Btn("从参考方案取值…",async()=>await LoadReference(test),false,"读取相同队伍和动作顺序的参考方案，覆盖本页实测值。参考方案只用于采样。")));
     void AddFrame()=>AddObservation(test,new Obj{["kind"]="frame",["label"]="全队累计伤害",["path"]=new Arr(5),["frame"]=frames[idx]});
     void AddHits()=>AddObservation(test,new Obj{["kind"]="hit",["label"]="区间命中",["op"]="sum",["clock"]="contact",
       ["who"]=-1,["target"]=0,["filter"]="",["from"]=0,["to"]=limit,["index"]=6});
     var choose=Wrap(Labeled("帧",at),Btn("取光标",()=>{frames[idx]=Math.Clamp(w.current,0,limit);at.Text=frames[idx].ToString();}),
       Btn("＋ 全部字段…",async()=>await BrowseFields(test,frames[idx]),true,"用本轴种子、至多三个样本列举此帧和全程的数值。"),
       Btn("＋ 当帧累计伤害",AddFrame),Btn("＋ 区间命中",AddHits),
       Btn("＋ 全队秒伤",()=>AddObservation(test,new Obj{["kind"]="stat",["label"]="全队秒伤",["path"]=new Arr("dps","mean")})));
     panel.Children.Add(Block(choose,Bar,4));
     panel.Children.Add(Para("误差尺度表示一份偏差有多大。例如伤害允许偏差 100、层数允许偏差 1，可分别填 100 和 1。权重越大，该项对总误差影响越大。"));
     if(all.Count==0)panel.Children.Add(Para("从上方选择观测。实测值可以来自木桩记录或参考方案。",Gold));
     int j=0;
     foreach(var g in all){
       string kind=g["kind"].Str();
       var label=Box(g["label"].Str(),228);label.ToolTip="报告中的观测名称";label.TextChanged+=(_,_)=>{g["label"]=label.Text;Invalidate();};
       var caption=Wrap(T((++j).ToString("00"),Blue,13,true),T(kind=="frame"?"逐帧":kind=="hit"?"逐击":"全程",Dim),label);
       var content=Col(Docked(caption,right:Btn("移除",()=>{all.Remove(g);Invalidate(true);})));
       if(kind=="hit"){
         var members=new[]{"全队"}.Concat(Enumerable.Range(0,plan["team"].AsArray().Count).Select(i=>Member(plan,i)));
         var targets=new[]{"全部敌人"}.Concat(Enumerable.Range(1,EnemyLibrary.TargetCount(plan)).Select(i=>"敌人 "+i));
         var filter=Box(g["filter"].Str(),130);filter.ToolTip="按伤害来源、元素或反应关键词筛选，留空表示全部。";
         filter.TextChanged+=(_,_)=>{g["filter"]=filter.Text;Invalidate();};
         content.Children.Add(Wrap(
           Pick(members,g["who"].I()+1,i=>{g["who"]=i-1;Invalidate();},135),
           Pick(targets,g["target"].I(),i=>{g["target"]=i;Invalidate();},110),
           Pick(OptPane.hitNames,Array.IndexOf(OptPane.hitIndices,g["index"].I(6)),i=>{g["index"]=OptPane.hitIndices[i];Invalidate();},127),
           Pick(OptPane.opNames,Array.IndexOf(OptPane.ops,g["op"].Str()),i=>{g["op"]=OptPane.ops[i];Invalidate();},102),
           Labeled("筛选",filter)));
         content.Children.Add(Wrap(
           Pick(["命中帧","结算帧"],g["clock"].Str()=="contact"?0:1,i=>{g["clock"]=i==0?"contact":"settled";Invalidate();},104),
           Labeled("起始帧",Field(g,"from",0,limit,true,86)),Labeled("结束帧",Field(g,"to",0,limit,true,86))));
       }else{
         var path=g["path"].AsArray();
         var raw=string.Join(" / ",path.Select(v=>v.Str()));
         var title=g["field"].Str();
         if(title==""){
           if(kind=="frame"&&path.At(0).I()==6&&path.Count>=3){
             int col=path[2].I();
             title=Member(plan,path[1].I())+" · "+(col>=0&&col<attributes.Length?attributes[col]:"资源与状态");
             if(path.Count>3)title+=" · "+path[3];
           }else title=(kind,raw) switch{
             ("frame","5")=>"截至本帧的全队累计伤害",("stat","dps / mean")=>"全队秒伤 · 平均值",_=>raw};
         }
         var key=Para(title);key.ToolTip=raw;
         content.Children.Add(kind=="frame"?Docked(key,left:Labeled("观测帧",Field(g,"frame",0,limit,true,86))):key);
       }
       var value=Field(g,"value",-1e15,1e15,false,143,null,true);
       if(g["value"]==null)value.Background=B("#514531");
       content.Children.Add(Wrap(Labeled("实测值",value),Labeled("误差尺度",Field(g,"scale",1e-9,1e15)),
         Labeled("权重",Field(g,"weight",1e-9,1e9,false,82)),
         Check("缺失按零",g["optional"].Yes(),b=>{g["optional"]=b;Invalidate();})));
       panel.Children.Add(Card(content));
     }
     if(!test)panel.Children.Add(Wrap(Btn("设置验证轴 →",()=>Show(2),true)));
     return panel;
   }
 }
}
