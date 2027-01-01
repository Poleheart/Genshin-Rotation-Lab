namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  internal sealed partial class ReliabilityDesk {
   record PairRow(string Phase,string Seed,string Base,string Proposed,string Delta,string OldStop,string NewStop,
    string Cap,int OldStep,int NewStep,J Result);
   static string Signed(J value)=>value==null?"—":value.D().ToString("+#,0.00;-#,0.00;0.00");
   internal Window DamageWindow(){
    var view=Dialog(View,"逐组伤害对照",Math.Min(1030,SystemParameters.WorkArea.Width-32),Math.Min(620,SystemParameters.WorkArea.Height-48));
    var labels=new List<string>{"顺序版"};
    if(Result["trial"]?["tested"].I()>0)labels.Add("只延后爆发");
    if(Result["trial"]?["adjacent"]!=null)labels.Add("相邻接招");
    int chain=labels.Count;
    if(Result["sequenceTrial"]?["holdout"]?["damage"]?["paired"].I()>0)labels.Add("连续等球");
    else chain=-1;
    int adjusted=labels.Count;
    if(Result["fitTrial"]?["holdout"]?["damage"]?["paired"].I()>0)labels.Add("微调起手");
    var mode=Pick(labels,0,null,152);
    mode.Name="CompareMode";
    var filter=Pick(["全部样本","两版都打完","仅校时版打完","仅对照版打完","两版都受阻"],0,null,164);
    filter.Name="CompletionFilter";
    string[] groups=["","both","baselineOnly","candidateOnly","neither"];
    var info=Para("",Blue);
    var grid=Table(("样本","Phase",68),("种子","Seed",100),("校时 DPS","Base",126),("对照 DPS","Proposed",126),
     ("DPS 差","Delta",112),("校时版","OldStop",108),("对照版","NewStop",108),("击败封顶","Cap",0));
    var detail=Para("",White);
    var title=Docked(T("以零缓冲校时版为基准",White,15,true),right:Row(Para("对照版"),mode,Para("执行情况"),filter));
    var top=Block(Col(title,Para("DPS 差为对照版减校时版，正值表示对照版更高。每行使用同一队伍、时长和种子，步号指首次受阻。"),info),PanelBg,12);
    void Jump(bool original){
     if(closed||!desk.current()||grid.SelectedItem is not PairRow row)return;
     var step=original?row.OldStep:row.NewStep;
     if(step<=0)return;
     var item=desk.Result["rows"].AsArray().FirstOrDefault(r=>r["draftStep"].I()==step);
     if(item?["event"].I()>0){view.Close();View.Close();desk.FocusEvent(item["event"].I());}
    }
    var original=Btn("回看校时版",()=>Jump(true));
    var proposed=Btn("回看对照版",()=>Jump(false));
    void Highlight(){
     var row=grid.SelectedItem as PairRow;
     original.IsEnabled=row?.OldStep>0;
     proposed.IsEnabled=row?.NewStep>0;
     var d=row?.Result;
     detail.Text=grid.Items.Count==0?"没有符合条件的样本。可切换执行情况或对照版。":d==null?"缺少成对读数":"总伤   "+d["beforeTotal"].D().ToString("N2")+"  →  "+
      d["afterTotal"].D().ToString("N2")+"     差额  "+Signed(d["deltaTotal"]);
    }
    void Populate(){
     var selection=mode.SelectedIndex;
     var selected=filter.SelectedIndex;
     if(selection<0||selected<0)return;
     var list=new List<PairRow>();
     var summary=new List<string>();
     static string StopAt(int step)=>step>0?"第 "+step+" 步":"完整执行";
     void Append(J group,string phase){
      var damage=group["damage"];
      if(selected==0)summary.Add(phase+"　"+damage?["text"].Str());
      else{
       var part=damage?["byCompletion"]?[groups[selected]];
       var prefix=phase+"　";
       summary.Add(prefix+(part==null?"读数不全，不计算差额。":part["count"].I()==0?"无符合条件的样本。":
        part["count"]+" 组，DPS 平均差 "+Signed(part["delta"])+"，中位差 "+Signed(part["median"])+
        "。上升 "+part["up"]+" 组，下降 "+part["down"]+" 组。"+(part["capped"].I()>0?"含击败封顶。":"")));
      }
      foreach(var row in group["samples"].AsArray()){
       var d=row["damage"];
       int first=selection==0?row["strict"].I():selection==adjusted?row["before"].I():row["original"]?["step"].I()??0;
       int second=selection==0?row["queued"].I():selection==adjusted?row["after"].I():row["trial"]?["step"].I()??0;
       int category=first==0?(second==0?1:2):(second==0?3:4);
       if(selected!=0&&category!=selected)continue;
       list.Add(new(phase,row["seed"].Str(),d==null?"—":d["before"].D().ToString("N2"),
        d==null?"—":d["after"].D().ToString("N2"),Signed(d?["delta"]),StopAt(first),StopAt(second),
        d==null?"—":d["capped"].Yes()?"是":"否",first,second,d));
      }
     }
     if(selection==0)Append(Result,"同组");
     else if(selection==chain){
      Append(Result["sequenceTrial"]["same"],"选时");Append(Result["sequenceTrial"]["holdout"],"新种子");
     }
     else if(selection==adjusted)Append(Result["fitTrial"]["holdout"],"复核");
     else{
      var trial=selection==1?Result["trial"]:Result["trial"]["adjacent"];
      Append(trial["same"],"选时");Append(trial["holdout"],"新种子");
     }
     info.Text=string.Join("\n",summary);
     grid.ItemsSource=list;grid.SelectedIndex=list.Count==0?-1:0;Highlight();
    }
    var bottom=Block(Docked(detail,right:Row(original,proposed,Btn("返回复测",view.Close))),PanelBg,10);
    view.Content=Docked(grid,top,bottom);
    mode.SelectionChanged+=(_,_)=>Populate();
    filter.SelectionChanged+=(_,_)=>Populate();
    grid.SelectionChanged+=(_,_)=>Highlight();
    Populate();
    return view;
   }
  }
 }
}
