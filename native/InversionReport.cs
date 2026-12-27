namespace Rotation;

partial class MainWin {
 sealed partial class FitPane {
   static string Ratio(J number)=>number==null?"—":Display(number.D()*100)+"%";
   static string AtTime(J g)=>g["kind"].Str() switch{
     "frame"=>"F"+g["frame"],"hit"=>(g["clock"].Str()=="contact"?"命中 ":"结算 ")+g["from"]+"–"+g["to"],_=>"全程"
   };
   internal static string Csv(J report){
     var text=new StringBuilder();
     static string Cell(string str){
       if((str??"").TrimStart() is [var a,..]&&"=+-@".Contains(a)&&
          !double.TryParse(str,NumberStyles.Float,CultureInfo.InvariantCulture,out _))str="'"+str;
       return "\""+(str??"").Replace("\"","\"\"")+"\"";
     }
     void Write(params string[] cols)=>text.AppendLine(string.Join(",",cols.Select(Cell)));
     Write("用途","方案","种子","样本数","观测","时间","实测值","基准预测","最优预测","有符号误差","绝对误差","相对误差（比例）","误差尺度","权重","归一化误差","是否在尺度内","失败原因");
     foreach(var role in new[]{"training","validation"}){
       if(report[role] is not {} p)continue;
       for(int i=0;i<p["goals"].AsArray().Count;i++){
         var g=p["goals"][i];var row=p["fit"]["rows"].At(i);
         Write(role=="training"?"拟合":"验证",p["title"].Str(),p["seed"].Str(),p["samples"].Str(),g["label"].Str(),AtTime(g),
           g["value"].Str(),p["base"]["rows"].At(i)?["actual"].Str(),row?["actual"].Str(),row?["error"].Str(),
           row?["absolute"].Str(),row?["relative"].Str(),g["scale"].Str(),g["weight"].Str(),row?["normalized"].Str(),
           row==null?"":row["within"].Yes()?"是":"否",p["fit"]["error"].Str());
       }
     }
     return text.ToString();
   }
   internal async Task<TraceArchive.Saved> Review(bool test,int sample,CancellationToken token){
     var copy=Result?[test?"validationPlan":"trainPlan"]?.Copy()??throw new InvalidOperationException("请先完成反演。");
     var item=Result["report"][test?"validation":"training"];
     var request=new Obj{["debug"]=new Obj{["sample"]=sample,["limit"]=200000}};
     var data=await Bridge("debug",copy,request,token);
     var trace=await w.PrepareTrace(copy,data,null,token);
     var names=Enumerable.Range(0,copy["team"].AsArray().Count).Select(i=>Member(copy,i)).ToArray();
     TraceArchive.Attach(trace,data,names);
     var first=item["goals"].AsArray().FirstOrDefault(g=>g["kind"].Str()=="frame");
     int at=first==null?trace.Rows.FirstOrDefault(x=>x.Kind=="hit")?.Frame??0:Math.Min(first["frame"].I(),trace.TotalFrames);
     var instruction=trace.At(at).FirstOrDefault();
     return new(trace,at,instruction?.Seq??0,data,(test?"独立验证":"参数拟合")+" · 样本 "+sample+" · "+copy["title"]);
   }
   Task Replay(bool test,int n)=>Job("按评分种子重放单个样本…",async token=>{
     var saved=await Review(test,n,token);
     token.ThrowIfCancellationRequested();Tell("已重放第 "+n+" 个样本。报告里的观测值按整批样本计算。",Green);
     progress.Value=1;new MainWin(w,saved).ShowDialog();
   });
   UIElement Sheet(J info,bool verify){
     var block=Col();
     J fit=info["fit"],baseline=info["base"];
     var title=verify?"独立验证":"拟合";
     var heading=Wrap(T(title,verify?Green:Blue,15,true),T(info["title"].Str(),White,13,true),
       T($"{info["samples"]} 个样本    种子 {info["seed"]}",Dim,12));
     block.Children.Add(heading);
     if(fit["error"]!=null){block.Children.Add(Para("无有效评分   "+fit["error"],Gold));return Card(block);}
     var rows=fit["rows"].AsArray();
     var summary=Wrap(T("归一化均方根误差",Dim),T((baseline["loss"]==null?"—":Display(baseline["loss"].D()))+"    →    "+Display(fit["loss"].D()),White,15,true),
       T($"尺度内  {fit["within"]} / {rows.Count}",fit["within"].I()==rows.Count?Green:Gold,13,true));
     block.Children.Add(summary);
     var items=rows.Select((r,i)=>new{
       Name=r["label"].Str(),Time=AtTime(info["goals"][i]),Expected=Display(r["expected"].D()),
       Baseline=baseline["rows"].At(i) is {} old?Display(old["actual"].D()):"—",
       Predicted=Display(r["actual"].D()),Error=Display(r["error"].D()),Absolute=Display(r["absolute"].D()),
       Relative=Ratio(r["relative"]),Scaled=Display(r["normalized"].D()),Status=r["within"].Yes()?"尺度内":"超出"
     }).ToList();
     if(wide){
       var table=Table(("观测","Name",0),("时间","Time",108),("实测值","Expected",103),("基准值","Baseline",103),
         ("预测值","Predicted",103),("误差","Error",98),("绝对误差","Absolute",98),("相对误差","Relative",100),
         ("误差 / 尺度","Scaled",88),("判定","Status",65));
       table.ItemsSource=items;table.MaxHeight=270;table.Margin=M(2,4);
       block.Children.Add(table);
     }else foreach(var entry in items){
       block.Children.Add(Block(Col(Para(entry.Name+"   ·   "+entry.Time,White),
         Wrap(T("实测 "+entry.Expected),T("基准 "+entry.Baseline,Dim),T("预测 "+entry.Predicted,Blue)),
         Wrap(T("误差 "+entry.Error),T("相对 "+entry.Relative),T(entry.Status,entry.Status=="尺度内"?Green:Gold))),PanelBg,4));
     }
     int sample=1;
     var which=new NumericField("1",1,info["samples"].I(),true,x=>sample=int.Parse(x),72);
     block.Children.Add(Wrap(Labeled("样本",which),Btn("逐帧复查",async()=>await Replay(verify,sample)),
       Btn("另存"+title+"方案…",()=>w.WriteFile("排轴方案|*.json",title+"方案.json",Result[verify?"validationPlan":"trainPlan"].ToJsonString(Pretty)))));
     return Card(block);
   }
   StackPanel Report(){
     var panel=Col();
     if(Result==null){
       panel.Children.Add(Para("尚无当前设置的结果。选好公开输入和至少一项拟合观测后，点「开始反演」。",Gold));return panel;
     }
     var r=Result["report"];
     string strategy=r["exhaustive"].Yes()?"穷举":"取样与细化";
     panel.Children.Add(Wrap(T(strategy,Blue,14,true),T($"已测 {r["count"]} / {r["size"]} 组",White,13,true),
       T("有效 "+r["valid"],Green),T("失败 "+r["failed"],r["failed"].I()==0?Dim:Gold),T("并列最优 "+r["ties"]),
       Btn("导出报告…",()=>w.WriteFile("误差报告|*.json","参数反演报告.json",r.ToJsonString(Pretty))),
       Btn("观测 CSV…",()=>w.WriteFile("观测对照|*.csv","观测误差.csv",Csv(r)))));
     var variables=r["variables"].AsArray();
     var summary=Col();
     foreach(var a in variables){
       var row=Wrap(T(a["name"].Str(),White,14,true),T(Value(a)+"    →    "+Value(a,"best"),Green,16,true),
         T($"搜索 {a["lower"]} 至 {a["upper"]}   ·   步长 {a["step"]}   ·   {Unit(a)}",Dim,12));
       if(a["tiedMin"].D()!=a["tiedMax"].D())row.Children.Add(T("并列范围 "+a["tiedMin"]+" 至 "+a["tiedMax"],Gold,12));
       summary.Children.Add(Card(Col(Para(a["group"].Str()),row)));
     }
     foreach(var note in r["warnings"].AsArray())summary.Children.Add(Para(note.Str(),Gold));
     var plot=TrialChart(r);
     if(wide){
       var grid=new Grid();
       grid.ColumnDefinitions.Add(new(){Width=new GridLength(.43,GridUnitType.Star)});
       grid.ColumnDefinitions.Add(new(){Width=new GridLength(.57,GridUnitType.Star)});
       Place(grid,summary,0);Place(grid,plot,1);
       panel.Children.Add(grid);
     }else{panel.Children.Add(summary);panel.Children.Add(plot);}
     panel.Children.Add(Sheet(r["training"],false));
     if(r["validation"]!=null)panel.Children.Add(Sheet(r["validation"],true));
     panel.Children.Add(Para("误差为预测值减实测值。相对误差按绝对值计算，实测为零时显示为 —。各项误差除以尺度后按权重计算均方根。"));
     string Values(J entry)=>string.Join("    ",entry["values"].AsArray().Select((v,i)=>variables[i]["name"]+" "+Display(v.D())+(variables[i]["unit"].Str()=="percent"?"%":"")));
     var details=Col();
     foreach(var row in r["leaders"].AsArray())details.Children.Add(Para(Display(row["loss"].D())+"     "+Values(row),White));
     foreach(var row in r["failures"].AsArray())details.Children.Add(Para(Values(row)+"    "+row["message"],Gold));
     panel.Children.Add(new Expander{Header="拟合候选与失败原因（各列出前 8 组）",Foreground=B(Blue),Content=details});
     return panel;
   }
 }
}
