namespace Rotation;
using Point=Rotation.BattleVideoTrace.Point;
using Label=Rotation.BattleVideoNumbers.Label;

internal static partial class BattleVideoLunar {
 // The wave icon and sustained cooldown have already been verified.
 // A Hydro number may be from another character. Require separated
 // tracks plus a continuous, visible E icon and local ring evidence.
 static bool DanceFromHud(List<Point> frames,List<Obj> list,IReadOnlyList<Label> labels,
   int a,int wave,int i,Point[] early,int last){
  int start=frames[a].Ms,first=frames[wave].Ms,end=frames[i].Ms,slot=frames[i].Slot;
  if(first-start<950||end-first is <560 or >995||last-first>410)return false;
  int limit=end;
  for(int j=i+1;j<frames.Count&&frames[j].Slot==slot&&frames[j].Ms-end<=400;j++){
   if(frames[j].Ms-limit>90)break;
   limit=frames[j].Ms;
  }
  var water=labels.Where(m=>m.Style==5&&m.Frames>=2&&m.Ms>=start+100&&m.Ms<=limit).ToArray();
  if(water.Length<2||!water.Any(x=>x.Ms>=first-110&&water.Any(y=>y.Ms<=x.Ms-375)))return false;
  int open=early[0].Ms,one=0,two=0;
  // A single opening flash can fall between successive 30 Hz frames.
  // Accept a substitute only when the first number precedes or coincides
  // with the next flash, and both subsequent E rings are distinct.
  bool hidden=first-open<900&&first-early[^1].Ms<185;
  if(hidden){
   var hit=water.Where(m=>m.Ms-open is >=-145 and <=110&&m.Ms-start>=310).ToArray();
   if(hit.Length!=1||first-open<700||!water.Any(m=>m.Ms>open+320&&m.Ms<first+65))return false;
   one=open;open=hit[0].Ms-267;
   if(open<start||one-open<145)return false;
  }
  if(first-open is <800 or >1450)return false;
  int lit=0,seen=0,latest=open;
  for(int j=a;j<wave;j++){
   var p=frames[j];
   if(p.Ms<open)continue;
   if(p.E.Lit){lit++;if(p.Ms-latest>100)return false;latest=p.Ms;}
   seen++;
  }
  if(seen<12||lit*10<seen*9||first-latest>100)return false;
  if(!hidden)one=early.FirstOrDefault(p=>p.Ms-open>=270&&p.Ms<first-395).Ms;
  if(one==0||one-open>590||early.Count(p=>p.Ms>=one&&p.Ms<one+270)<2)return false;
  bool sword=first-early[^1].Ms>=315;
  int mark;
  if(sword){
   // With a sword step the icon remains lit but the ring goes quiet.
   // A blank, a late standalone number or an early E tap is insufficient.
   if(hidden||first-open>1060||first-one is <405 or >690||
      !water.Any(x=>x.Ms-open is >=150 and <=480))return false;
   var contact=water.Where(m=>m.Ms-first is >=105 and <=365).ToArray();
   if(contact.Length!=1)return false;
   mark=contact[0].Ms;
   two=mark-250;
  }else{
   if(first-early[^1].Ms>185)return false;
   var late=early.Where(p=>p.Ms-one>=270&&p.Ms>=first-485&&p.Ms<first-90).ToArray();
   if(late.Length<2)return false;
   mark=late.MinBy(p=>Math.Abs(first-p.Ms-330)).Ms;
   two=mark;
  }
  // The cooldown edge is more stable than a sustained outer ring.
  int finish=Math.Max(last,end-550);
  if(two-one is <225 or >780||finish-two is <200 or >820)return false;
  list.RemoveAll(e=>Slot(e)==slot&&Skill(e)&&Ms(e)>=start&&Ms(e)<=end+170);
  var entry=Guess(open,hidden?open+267:open,slot,"skill","dance0",hidden?
   "起舞外圈闪光可能落在两帧间。按水色飘字及后两次外圈闪光估计，请核对是否为后台伤害。":
   "起舞外圈亮起，随后出现间隔分明的水色飘字和末段波形图标。",210);
  if(hidden)entry["source"]="floating";
  list.Add(entry);
  list.Add(Guess(one,one,slot,"skill","dance1","波形图标前，战技外圈持续亮起并伴有多次水色飘字，推测旋舞步第 1 段。",220));
  var middle=Guess(two,mark,slot,sword?"attack":"skill",sword?null:"dance2",sword?
   "战技图标仍可见，外圈一段时间未亮，波形切换较早且有水色飘字，推测中段为剑舞。":
   "波形变化前再次看到战技外圈亮起，水色飘字与冷却相符，推测旋舞步第 2 段。",220);
  if(sword)middle["source"]="floating";
  list.Add(middle);
  list.Add(Guess(finish,end,slot,"skill","dance3","波形图标转为持续冷却，按末段动作估计起手。",220));
  return true;
 }
}
