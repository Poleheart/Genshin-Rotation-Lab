namespace Rotation;
using Point=Rotation.BattleVideoTrace.Point;
using Label=Rotation.BattleVideoNumbers.Label;

internal static partial class BattleVideoLunar {
 // A third dew flash defines a window, not a guaranteed ordinary attack.
 // A lone matching number is useful only after an earlier complete chain
 // in this scan established the damage scale for this exact party slot.
 static void GreenTail(List<Obj> list,List<Point> frames,IReadOnlyList<Label> labels,
  Dictionary<int,int> signatures,int slot,int stamp,int end){
  int j=At(frames,stamp);
  if(j>=frames.Count||frames[j].Slot!=slot||end-stamp<1380)return;
  int last=stamp;
  for(;j<frames.Count&&frames[j].Ms<end;j++){
   var p=frames[j];
   if(p.Slot!=slot||p.Ms-last>90)break;
   last=p.Ms;
  }
  end=Math.Min(end,last+1);
  var pattern=BattleVideoPatterns.Find("nefer");
  if(pattern==null)return;
  var green=labels.Where(x=>x.Style==pattern.Style&&x.Ms-stamp>=1380&&x.Ms<end&&x.Frames>=3).ToArray();
  if(green.Length==0)return;
  // Normal charge rate and hitmark from nefer/zz_nefer.dm.go and charge.go.
  const double rate=1.3088;
  int lead=BattleVideoPatterns.Ms(24);
  var chains=BattleVideoPatterns.Chains(pattern,green,stamp+1600,end).Take(2).ToArray();
  Label charge;
  if(chains.Length==1){
   var first=chains[0][0];
   var expected=first.Value*rate/pattern.Stages[0].Rate;
   var starters=green.Where(m=>m.Ms-stamp<=2700&&first.Ms-m.Ms is >=270 and <=790&&
     Math.Abs(m.Value-expected)<=expected*.03).ToArray();
   if(starters.Length!=1)return;
   charge=starters[0];
   signatures[slot]=charge.Value;
  }else{
   if(chains.Length!=0||!signatures.TryGetValue(slot,out int value))return;
   var matching=green.Where(m=>m.Ms-stamp<=2700&&Math.Abs(m.Value-value)<=1&&end-m.Ms<=980).ToArray();
   if(matching.Length!=1)return;
   charge=matching[0];
  }
  void Suggest(Label mark,string key,int delay,string reason){
   var e=Guess(mark.Ms-delay,mark.Ms,slot,key,key=="charge"?"ordinary":null,reason+"飘字约 "+mark.Value+"，请核对后台和反应。",230);
   e["source"]="floating";
   list.Add(e);
  }
  Suggest(charge,"charge",lead,chains.Length==1?
   "三次幻戏后的翠绿色飘字与后续整套普攻的倍率关系相符，推测普通重击。":
   "幻戏后再次看到与本片已识别连段相符的普通重击数值。");
  if(chains.Length!=1)return;
  for(int k=0;k<chains[0].Length;k++){
   var stage=pattern.Stages[k];
   string note="翠绿色飘字的间隔和倍率与普攻第 "+(k+1)+" 段相符。";
   if(stage.Contacts>1)note+="本段可多次命中，只计一次操作。";
   Suggest(chains[0][k],"attack",BattleVideoPatterns.Ms(stage.Delay),note);
  }
 }
}
