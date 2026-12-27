namespace Rotation;

partial class MainWin {
 sealed partial class FitPane {
   J Selected(string id)=>Variables.FirstOrDefault(x=>x["id"].Str()==id);
   J Parameter(string id)=>Inputs.FirstOrDefault(p=>p["id"].Str()==id);
   void Choose(J p,bool enabled){
     var id=p["id"].Str();
     if(Selected(id) is {} active){
       if(enabled)return;
       Variables.Remove(active);
     }else if(enabled){
       if(Variables.Count>=32){Render();Tell("一次最多选择 32 个输入。",Gold);return;}
       double value=p["value"].D(),mag=Math.Abs(value);
       bool integer=p["integer"].Yes();
       double step=integer?1:mag==0?0.1:Math.Pow(10,Math.Floor(Math.Log10(mag))-2);
       double span=step*Math.Max(5,Math.Ceiling(mag*.25/step));
       double Clean(double n)=>double.Parse(n.ToString("G12",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
       Variables.Add(new Obj{["id"]=id,["min"]=Clean(Math.Max(p["min"].D(),value-span)),
         ["max"]=Clean(Math.Min(p["max"].D(),value+span)),["step"]=step});
     }
     Invalidate(true);
   }
   StackPanel Parameters(){
     var panel=Col(AxisHeader(false));
     var space=Para("");
     var settings=Wrap(Labeled("候选上限",Field(Config,"budget",1,5000,true,81,Forecast)),
       Labeled("每组样本",Field(Config,"samples",1,1000,true,81)),
       Labeled("随机种子",Field(Config,"seed",1,4294967295,true,130)));
     var limits=Col(T("搜索范围",Blue,14,true),settings,space);
     var choices=Col();
     var filter=Box(search);filter.ToolTip="输入技能、角色、装备、挂载名或节点编号，可用空格组合关键词。";
     filter.TextChanged+=(_,_)=>{search=filter.Text;List();};
     var available=Col(Wrap(T("可用输入",Blue,14,true),T(Inputs.Count+" 项",Dim,12)),Docked(filter,left:T("搜索",Dim)),choices);
     void List(){
       choices.Children.Clear();
       string[] words=search.Split(' ',StringSplitOptions.RemoveEmptyEntries);
       var shown=Inputs.Where(p=>words.All(word=>(p["group"]+" "+p["name"]+" "+p["input"]+" "+p["graph"]).Contains(word,StringComparison.OrdinalIgnoreCase)));
       foreach(var group in shown.GroupBy(x=>x["group"].Str())){
         choices.Children.Add(Para(group.Key,Blue));
         foreach(var p in group){
           bool compatible=p["compatible"]?.Yes()!=false;
           var check=Check("",Selected(p["id"].Str())!=null,on=>Choose(p,on));
           check.Tag="公开输入-"+p["id"].Str();check.HorizontalContentAlignment=HorizontalAlignment.Stretch;
           var title=Para(p["name"].Str()+"   ·   "+Value(p)+(compatible?"":"   ·   验证轴缺少此版本"),compatible?White:Gold);
           title.Margin=M(4,0);check.Content=title;
           check.ToolTip=$"{p["input"]}    ·    {p["graph"]}    ·    v{p["revision"]}\n当前 {Value(p)}     默认 {Value(p,"default")}     {Unit(p)}";
           choices.Children.Add(check);
         }
       }
       if(choices.Children.Count==0)choices.Children.Add(Para(Inputs.Count==0?
         "当前方案没有已连接的公开数值。在角色工坊为技能接入「输入」并勾选「公开为组输入」，保存后重新选用角色。装备可以使用公开到装备面板的数值。":
         "没有匹配的输入。",Gold));
     }
     void Forecast(){
       if(Variables.Count==0){space.Text="先勾选左侧或上方的一个输入。百分比按面板单位填写，180 表示 180%。";return;}
       var count=System.Numerics.BigInteger.One;
       foreach(var v in Variables){
         if(!decimal.TryParse(v["min"].Str(),NumberStyles.Float,CultureInfo.InvariantCulture,out var min)||
            !decimal.TryParse(v["max"].Str(),NumberStyles.Float,CultureInfo.InvariantCulture,out var max)||
            !decimal.TryParse(v["step"].Str(),NumberStyles.Float,CultureInfo.InvariantCulture,out var step)||
            min>max||step<=0){space.Text="请检查上下限和步长。";space.Foreground=B(Gold);return;}
         try{count*=new System.Numerics.BigInteger(decimal.Floor((max-min)/step))+1;}
         catch(OverflowException){space.Text="区间过大或步长过小。";space.Foreground=B(Gold);return;}
       }
       var budget=Config["budget"].I();
       space.Text=$"{Variables.Count} 个变量   ·   {count:N0} 组候选   ·   "+(count<=budget?"逐组穷举":"按预算取样并细化，最多 "+budget+" 组");
       space.Foreground=B(Green);
     }
     List();Forecast();
     int number=0;
     foreach(var v in Variables){
       var p=Parameter(v["id"].Str());
       var erase=Btn("移除",()=>{Variables.Remove(v);Invalidate(true);});
       if(p==null){
         limits.Children.Add(Card(Docked(Para("找不到原版本的公开输入，请移除后重新选择。",Gold),right:erase)));continue;
       }
       var name=T((++number)+"   "+p["name"],White,14,true);
       var line=Docked(Para(p["group"].Str()),right:erase);
       var current=Wrap(name,T("当前 "+Value(p),Green),T("单位  "+Unit(p),Dim,12));
       var integer=p["integer"].Yes();
       NumericField Bound(string k)=>Field(v,k,p["min"].D(),p["max"].D(),integer,101,Forecast);
       var box=Col(line,current,Wrap(Labeled("下限",Bound("min")),Labeled("上限",Bound("max")),
         Labeled("步长",Field(v,"step",integer?1:1e-9,2e9,integer,92,Forecast))));
       if(p["compatible"]?.Yes()==false)box.Children.Add(Para("验证轴缺少这个输入或图版本不同。",Gold));
       limits.Children.Add(Card(box));
     }
     if(Inputs.Count==0){
       limits.Children.Add(Card(Col(T("试一次已知样本",White,14,true),
         Para("示例已准备一张角色技能图、两条排轴和实测值。可以直接反推冰元素战技倍率，再核对第二条排轴。"),
         Wrap(Btn("打开霜脉示例",async()=>await LoadExample(),true)))));
     }else limits.Children.Add(Wrap(Btn("设置拟合观测 →",()=>Show(1),true)));
     limits.Children.Add(Para("步长从下限起算，不跨过上限。相同输入接到多处时统一取值，分别挂载的实例可以独立调整。"));
     if(wide){
       var grid=new Grid();
       grid.ColumnDefinitions.Add(new(){Width=new GridLength(.36,GridUnitType.Star),MinWidth=245});
       grid.ColumnDefinitions.Add(new(){Width=new GridLength(.64,GridUnitType.Star)});
       var left=Card(available);left.Margin=new Thickness(0,4,12,4);
       Place(grid,left,0);Place(grid,limits,1);panel.Children.Add(grid);
     }else{
       panel.Children.Add(Card(available));panel.Children.Add(limits);
     }
     return panel;
   }
 }
}
