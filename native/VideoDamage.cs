namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  readonly Button compareDamage;
  internal sealed class DamageDesk {
   internal readonly Window View;
   internal readonly DataGrid Sections=GridFor("录像区间 / 秒"),People=GridFor("队员");
   readonly VideoDesk desk;
   readonly J data;
   readonly TextBlock currentRange=T("",White,14,true);
   readonly Button jump,ending;
   record Entry(int Index,string Label,string Recorded,string Simulated,string Delta,string Percent);
   static DataGrid GridFor(string title)=>Table((title,"Label",0),("录像","Recorded",128),("模拟","Simulated",128),
    ("模拟 − 录像","Delta",136),("差额占录像","Percent",112));
   static string Format(J v)=>v.D().ToString("N0");
   static Entry RowFor(int index,string title,J item)=>new(index,title,Format(item["observed"]),Format(item["simulated"]),
    item["delta"].D().ToString("+#,0;-#,0;0"),item["percent"]==null?"—":item["percent"].D().ToString("+0.00;-0.00;0.00")+"%");
   static string Span(J section)=>Seconds(section["fromMs"].I())+"  –  "+Seconds(section["toMs"].I());
   J Selected=>Sections.SelectedItem is Entry row?data["segments"].At(row.Index):null;
   internal DamageDesk(VideoDesk parent){
    desk=parent;data=parent.Result["summary"]["video"]["damage"];
    View=Dialog(parent.View,"木桩伤害对照",Math.Min(898,SystemParameters.WorkArea.Width-32),Math.Min(663,SystemParameters.WorkArea.Height-48));
    View.MinWidth=Math.Min(740,View.Width);View.MinHeight=Math.Min(526,View.Height);
    var close=Btn("返回录像",View.Close);
    var heading=Para(data["text"].Str(),Blue);
    if(!data["compared"].Yes()){
     View.Width=Math.Min(610,View.Width);View.MinHeight=240;View.Height=242;
     View.Content=Block(Docked(Col(T("保留读数，暂不比较",White,15,true),heading,
      Para("需要同时看到开始前的零伤害和倒计时结束时的累计伤害。也请核对队伍、能量、模拟时长与草稿能否按时执行。")),bottom:close),PanelBg,15);
     return;
    }
    var label=data["mode"].Str()=="retimed"?"校时版":"原始时间版";
    int delta=data["clockDeltaFrames"].I();
    string skew=delta==0?"":"  ·  画面归零偏移 "+delta.ToString("+0;-0;0")+" 帧";
    heading.Text="木桩 "+Format(data["observed"])+"，模拟 "+Format(data["simulated"])+"，相差 "+
     data["delta"].D().ToString("+#,0;-#,0;0")+"（"+data["percent"].D().ToString("+0.00;-0.00;0.00")+"%）。"+
     (data["delta"].D()!=0?"差额最大的队员是"+desk.names[data["largestSlot"].I()-1]+"。":"");
    var top=Block(Col(T(label+"  ·  "+data["count"].I()+" 组累计读数  ·  截至 F"+data["frames"].I()+skew,White,15,true),
     heading,Para("选择区间看逐人差额。分界取自邻近的稳定读数，跨界的伤害可能出现在相邻区间。")),PanelBg,11);
    jump=Btn("看起点",()=>Jump("fromMs"));
    ending=Btn("看终点",()=>Jump("toMs"));
    int worst=data["largestSegment"].I()-1;
    var tools=Docked(currentRange,right:Wrap(Btn("看全程",()=>Sections.SelectedIndex=-1),
     Btn("差额最大段",()=>{Sections.SelectedItem=Sections.Items.OfType<Entry>().FirstOrDefault(r=>r.Index==worst);
      if(Sections.SelectedItem!=null)Sections.ScrollIntoView(Sections.SelectedItem);}),jump,ending));
    People.Height=48+28*parent.names.Length;
    var bottom=Block(Col(tools,People,Docked(Para(data["note"].Str()),right:close)),PanelBg,10);
    View.Content=Docked(Sections,top,bottom);
    Sections.ItemsSource=data["segments"].AsArray().Select((part,i)=>RowFor(i,Span(part),part)).ToList();
    Sections.SelectionChanged+=(_,_)=>Render();
    Render();
   }
   void Render(){
    var selected=Selected;
    currentRange.Text=selected==null?"全程 · 队员明细":Span(selected)+" 秒";
    People.ItemsSource=(selected??data)["members"].AsArray().Select((m,i)=>RowFor(i,
     m["slot"].I()+"  "+desk.names[m["slot"].I()-1],m)).ToList();
    jump.IsEnabled=ending.IsEnabled=desk.path!=null&&selected!=null;
   }
   void Jump(string field){
    if(Selected is not J part||desk.path==null)return;
    int ms=part[field].I();
    View.Close();desk.Seek(ms);
   }
  }
 }
}
