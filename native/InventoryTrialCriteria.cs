namespace Rotation;

partial class MainWin {
 sealed partial class InventoryTrials {
  internal readonly List<TeamMetricFields> teamLimits=[];
  internal sealed class TeamMetricFields {
   internal readonly TextBox From=Box("",56),To=Box("",56),MinDps=Box("0",92),MinDamage=Box("0",92);
   internal readonly ComboBox Who,Target,Clock=Pick(["按结算帧","按命中帧"],0,null,113);
   internal readonly Expander Panel;
   internal TeamMetricFields(MainWin win,J p){
    Who=Pick(new[]{"全队"}.Concat(p["team"].AsArray().Select(x=>win.people.GetValueOrDefault(x["id"].Str())?["name"].Str()??x["id"].Str())),0,null,145);
    Target=Pick(new[]{"全部敌人"}.Concat(Enumerable.Range(1,EnemyLibrary.TargetCount(p)).Select(i=>"敌人 "+i)),0,null,123);
    Panel=new Expander{Header="指定帧伤害与全队秒伤",Margin=M(),Foreground=B(Blue),Content=Col(
     Wrap(T("F"),From,T("至"),To,Clock),
     Wrap(Who,Target),Wrap(T("指定帧伤害 ≥"),MinDamage),Wrap(T("全队平均秒伤 ≥"),MinDps),
     Para("只填起始帧可查单帧。区间包含首尾帧，未命中计 0。秒伤按整队全程统计，两个下限均按样本平均值筛选。"))};
   }
   internal Obj Read(int team,bool objective){
    double minDps=Amount(MinDps,"全队平均秒伤"),minDamage=Amount(MinDamage,"指定帧伤害");
    var row=new Obj{{"team",team},{"minDps",minDps},{"minDamage",minDamage},{"who",Who.SelectedIndex-1},
     {"target",Target.SelectedIndex},{"clock",Clock.SelectedIndex==1?"contact":"settled"}};
    if(string.IsNullOrWhiteSpace(From.Text)){
     if(objective||minDamage!=0||!string.IsNullOrWhiteSpace(To.Text)){
      Panel.IsExpanded=true;From.Focus();From.BringIntoView();
      throw new InvalidDataException($"请给第 {team+1} 队填写起始帧。只需检查一帧时，结束帧留空。");
     }
    }else{
     row["from"]=Integer(From,"开始帧");
     if(!string.IsNullOrWhiteSpace(To.Text))row["to"]=Integer(To,"结束帧");
    }
    return row;
   }
  }
 }
}
