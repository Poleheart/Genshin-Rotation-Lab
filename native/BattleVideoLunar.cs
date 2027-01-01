namespace Rotation;
using Point=Rotation.BattleVideoTrace.Point;
using Pulse=Rotation.BattleVideoTrace.Pulse;
using Label=Rotation.BattleVideoNumbers.Label;

// The two cyan diamonds are skill charges. The gold crescents are a
// separate party resource, not the number of available charged attacks.
// Observe both without using floating text, controls, damage or a script.
internal static partial class BattleVideoLunar {
 internal readonly record struct Gauge(int Pips,int Light,int Gold,int Hollow,int Filled,int Remaining=0);
 internal static Gauge Observe(BattleVideoReader.Frame f,int size){
  double scale=f.Height/1440d;
  int X(int x)=>f.Width+(int)Math.Round((x-2560)*scale);
  int Y(int y)=>(int)Math.Round(y*scale);
  int Pip(int x){
   int cyan=0,dark=0;
   for(int dx=-4;dx<=4;dx+=2)for(int dy=-4;dy<=4;dy+=2){
    var(r,g,b)=f.Color(X(x+dx),Y(1272+dy));
    if(g>142&&b>145&&g-r>=83&&b-r>=80)cyan++;
    else if(r is >=78 and <=182&&Math.Abs(g-r)<40&&Math.Abs(b-r)<50)dark++;
   }
   return cyan>=12?1:dark>=12?0:-1;
  }
  int left=Pip(2256),right=Pip(2276);
  int pips=right<0||left<right?-1:left+right;
  // Only use the calibrated four-slot strip. Ignore other UI locations.
  if(size!=4)return new(pips,0,0,0,0);
  int white=0,gold=0;
  for(int dx=-16;dx<=16;dx+=2)for(int dy=-16;dy<=16;dy+=2){
   int rr=dx*dx+dy*dy;
   if(rr>=17*17)continue;
   int y=Y(819+dy);
   bool Light(int r,int g,int b)=>r>=222&&g>=208&&b>165;
   var(r,g,b)=f.Color(X(2262+dx),y);
   if(Light(r,g,b))white++;
   if(r>=210&&g>172&&r-b>32&&g-b>20&&Math.Abs(r-g)<60)gold++;
  }
  // Moonridge Dew appears as up to three hollow diamonds below the
  // crescents. A new jewel may flash too. Keep a bit per location so
  // only an already-present outline can support a later consumption.
  int hollow=0,filled=0;
  for(int k=0;k<3;k++){
   int lit=0,center=0;
   for(int dx=-8;dx<=8;dx+=2)for(int dy=-12;dy<=12;dy+=2){
    int d=Math.Abs(dx)*3+Math.Abs(dy)*2;
    if(d>24)continue;
    var(r,g,b)=f.Color(X(2265+k*37+dx),Y(852+dy));
    if(r<188||g<211||b<223)continue;
    lit++;
    if(d<14)center++;
   }
   if(lit>=12&&center<=4)hollow|=1<<k;
   if(lit>=39&&center>=10)filled|=1<<k;
  }
  return new(pips,white,gold,hollow,filled,pips>=0?BattleVideoMotion.Remaining(f):0);
 }
 static int Ms(Obj e)=>e["ms"].GetValue<int>();
 static int Slot(Obj e)=>e["slot"]?.GetValue<int>()??0;
 static bool Skill(Obj e)=>e["key"].ToString()=="skill"&&e["kind"].ToString() is "cooldown" or "cast" or "estimate";
 static bool Boundary(Obj e)=>e["kind"].ToString() is "gap" or "active";
 static Obj Guess(int ms,int observed,int slot,string key,string cue,string note,int uncertainty=150){
  var e=new Obj{["ms"]=ms,["slot"]=slot,["kind"]="estimate",["source"]="hud",
   ["key"]=key,["confidence"]="medium",["observedMs"]=observed,["windowMs"]=uncertainty,["note"]=note};
  if(cue!=null)e["cue"]=cue;
  return e;
 }
 static int At(List<Point> frames,int ms){
  int lo=0,hi=frames.Count;
  while(lo<hi){
   int mid=(lo+hi)/2;
   if(frames[mid].Ms>=ms)hi=mid;
   else lo=mid+1;
  }
  return lo;
 }
 // Stay within a continuous party section. A transition cannot bridge
 // a missing patch of HUD, even for two appearances of the same actor.
 static int Count(List<Point> frames,int at,int from,int to,Func<Point,bool> matches){
  int total=0,t=frames[at].Ms;
  for(int j=at;from<0?j>=0:j<frames.Count;j+=from<0?-1:1){
   var q=frames[j];int dt=q.Ms-t;
   if(frames[at].Slot!=q.Slot||from<0&&dt<from||from>=0&&dt>to)break;
   if(dt>=from&&dt<=to&&matches(q))total++;
  }
  return total;
 }
 static void ChargeIcons(List<Point> frames,List<Obj> list,int i){
  var f=frames[i];int now=f.Ms,slot=f.Slot;
  int n=f.Gauge.Pips;
  if(n is not (0 or 1)||frames[i-1].Gauge.Pips==n||
     Count(frames,i,-260,-1,p=>p.Gauge.Pips==n+1&&p.E.Lit)<3||
     Count(frames,i,0,165,p=>p.Gauge.Pips==n)<3)return;
  // The resource update follows the start. Model delay is a hypothesis,
  // never use the backdated value to calibrate the same ability.
  int cast=now-367,j=At(frames,cast);
  if(j<0||j>=i||frames[j].Slot!=slot)return;
  for(int k=j;k<i;k++)if(frames[k].Slot!=slot||frames[k+1].Ms-frames[k].Ms>90)return;
  var nearby=list.Find(e=>Slot(e)==slot&&Skill(e)&&Math.Abs(Ms(e)-now)<590);
  if(nearby!=null){
   if(nearby["kind"].ToString()=="estimate")return;
   list.Remove(nearby);
  }
  var step=Guess(cast,now,slot,"skill","shadow","战技次数由 "+(n+1)+" 变为 "+n+"。按次数刷新延迟回推 E，不能视作按键。");
  step["observedWindowMs"]=Math.Clamp(now-frames[i-1].Ms,1,1000);
  list.Add(step);
 }
 static void Phantasm(List<Point> frames,List<Obj> list,int i){
  var f=frames[i];int now=f.Ms,slot=f.Slot;
  bool green=f.Gauge.Light>=117&&frames[i-1].Gauge.Light<117&&
     Count(frames,i,0,185,p=>p.Gauge.Light>=115)>=3&&
     Count(frames,i,0,265,p=>p.Gauge.Gold>=12)>=2&&
     Count(frames,i,130,450,p=>p.Gauge.Light<76)>=2;
  bool blue=false;
  int lit=f.Gauge.Filled&~frames[i-1].Gauge.Filled;
  for(int bit=1;bit<=4&&!green&&lit!=0;bit<<=1){
   if((bit&lit)==0)continue;
   if(Count(frames,i,-235,-1,p=>(p.Gauge.Hollow&bit)!=0)>=3&&
      Count(frames,i,0,195,p=>(p.Gauge.Filled&bit)!=0)>=3&&
      Count(frames,i,145,410,p=>((p.Gauge.Hollow|p.Gauge.Filled)&bit)==0)>=2){
    blue=true;break;
   }
  }
  if(!blue&&!green)return;
  var skill=list.Where(e=>Ms(e)<now&&(Boundary(e)||Skill(e)&&Slot(e)==slot)).MaxBy(Ms);
  if(skill==null||!Skill(skill)||now-Ms(skill) is <520 or >9300)return;
  var prior=list.Where(e=>e["cue"]?.ToString()=="phantasm"&&Slot(e)==slot&&Ms(e)>Ms(skill)).ToList();
  if(prior.Count>=3||prior.Any(e=>now-e["observedMs"].GetValue<int>()<780))return;
  int cast=now-483,j=At(frames,cast);
  if(j>=i||cast<=Ms(skill))return;
  for(int k=j;k<i;k++)if(frames[k].Slot!=slot||frames[k+1].Ms-frames[k].Ms>90)return;
  var step=Guess(cast,now,slot,"charge","phantasm",(blue?"已有的山月草露菱形发亮并消失":"首格草露发亮并消耗")+"，推测发动幻戏。长按可连续发动，时间按草露变化估计。",200);
  step["observedWindowMs"]=Math.Clamp(now-frames[i-1].Ms,1,1000);
  list.Add(step);
 }
 static void Lauma(List<Point> frames,Obj skill){
  int at=At(frames,Ms(skill));
  if(at>=frames.Count||frames[at].Slot!=Slot(skill))return;
  if(Count(frames,at,0,350,p=>p.Gauge.Light is >=68 and <=112)<3||
     Count(frames,at,365,765,p=>p.Gauge.Light>=119&&p.Gauge.Gold>=12)<2||
     Count(frames,at,565,1080,p=>p.Gauge.Light<70)<2)return;
  skill["hold"]=true;skill["note"]="战技开始冷却后草露发亮并消耗，候选为长按 E。";
 }
 static void Columbina(List<Point> frames,List<Obj> list,int i){
  var f=frames[i];
  // A very early E can darken before the first stable active marker.
  // Its icon briefly returns before continuous cooldown digits.
  if(f.E.White>2||i<1||frames[i-1].E.White<=2||
     (Count(frames,i,-135,-1,p=>p.E.Lit)<1&&
      !(frames[i-1].Slot==0&&frames[i-1].E.Lit&&f.Ms-frames[i-1].Ms<=50))||
     Count(frames,i,0,245,p=>p.E.White<=2)<3||
     Count(frames,i,180,420,p=>p.E.Lit)<1||
     Count(frames,i,315,645,p=>p.E.Digit)<4||
     list.Any(e=>Skill(e)&&Slot(e)==f.Slot&&Math.Abs(Ms(e)-f.Ms)<700))return;
  list.Add(new Obj{["ms"]=f.Ms,["slot"]=f.Slot,["kind"]="cooldown",["source"]="hud",["key"]="skill",
   ["confidence"]="medium",["windowMs"]=Math.Clamp(f.Ms-frames[i-1].Ms,1,1000),
   ["note"]="战技图标短暂变暗、恢复后进入持续冷却。请核对切人附近的出手。"});
 }
 // The broad wave icon followed by sustained cooldown is the end of
 // a dance. Repeated key flashes alone cannot count accepted steps.
 static void Dance(List<Point> frames,List<Obj> list,List<Pulse> hits,int i,bool buttons,IReadOnlyList<Label> labels){
  var f=frames[i];int slot=f.Slot,end=f.Ms;
  static bool Wave(Point p)=>p.E.White>=28&&p.E.Center>=36;
  if(!f.E.Digit||!Wave(frames[i-1])||
     Count(frames,i,-260,-1,Wave)<4||Count(frames,i,0,300,p=>p.E.Digit)<4)return;
  int a=i-1;
  while(a>0&&frames[a-1].Slot==slot&&end-frames[a-1].Ms<3650&&frames[a].Ms-frames[a-1].Ms<=90)a--;
  if(end-frames[a].Ms<1420)return;
  int wave=i-1;
  while(wave>a&&Wave(frames[wave-1]))wave--;
  int first=frames[wave].Ms;
  if(end-first is <370 or >1260||first-frames[a].Ms<620)return;
  var early=frames.GetRange(a,wave-a).Where(p=>p.E.Lit&&p.Pink>=10).ToArray();
  if(early.Length<5||early[^1].Ms-early[0].Ms<370||
     Count(frames,i,-(end-first),-1,p=>p.Pink>=10)<2)return;
  var contacts=hits.Where(p=>p.Slot==slot&&p.Ms>=early[0].Ms-60&&p.Ms<=end+410).ToArray();
  bool complete=contacts.Length==4&&contacts[0].Ms-early[0].Ms is >=120 and <=640&&
   contacts[1].Ms-contacts[0].Ms is >=220 and <=695&&contacts[2].Ms-contacts[1].Ms is >=315 and <=830&&
   contacts[3].Ms-contacts[2].Ms is >=465 and <=1120&&Math.Abs(contacts[2].Ms-first)<=390&&
   contacts[3].Ms-end is >=20 and <=395;
  // If only the opening total was hidden, the following three pulses
  // are still individually measurable. Do not invent a missing amount.
  bool missingFirst=contacts.Length==3&&contacts[0].Ms-early[0].Ms is >=485 and <=900&&
   Math.Abs(contacts[1].Ms-first)<=375&&contacts[1].Ms-contacts[0].Ms is >=325 and <=850&&
   contacts[2].Ms-contacts[1].Ms is >=480 and <=1120&&contacts[2].Ms-end is >=20 and <=395;
  // A much shorter middle interval, no E-ring flash at the change
  // and the higher relative damage jointly support a sword step.
  bool sword=complete&&contacts[2].Ms-contacts[1].Ms<405&&contacts[2].Amount>contacts[1].Amount*1.3&&
    early[^1].Ms<first-210;
  // Without four confirmed hits use only local pulses, never step through
  // a template on a blank HUD. Ambiguous E versus normal stays opt-in.
  int[] lead=[267,350,483,717];
  int last=frames.Skip(wave).Take(i-wave).First(p=>p.Pink>=10).Ms;
  int[] pulse=[early[0].Ms,0,0,last];
  if(!buttons&&!complete&&!missingFirst&&labels!=null&&
     DanceFromHud(frames,list,labels,a,wave,i,early,last))return;
  // At 30 fps a short opening ring may fall between samples. If the
  // whole stance is still in view, the final wave is useful even then.
  if(last-pulse[0]<925){
   if(first-frames[a].Ms<1080||last-pulse[0]<680)return;
   if(!buttons)list.Add(Guess(last,last,slot,"skill","dance3","波形图标变亮后持续冷却。起舞过程不全，请核对前几步。",200));
   return;
  }
  pulse[1]=early.FirstOrDefault(p=>p.Ms>=pulse[0]+300&&p.Ms<first-415).Ms;
  pulse[2]=early.FirstOrDefault(p=>p.Ms>=pulse[0]+645&&p.Ms<first&&p.Ms>=first-485).Ms;
  if(!buttons)list.RemoveAll(e=>Slot(e)==slot&&Skill(e)&&Ms(e)>=frames[a].Ms&&Ms(e)<=end+170);
  for(int n=0;n<4;n++){
   bool attack=sword&&n==2;
   string key=attack?"attack":"skill",cue=attack?null:"dance"+n;
   var hit=complete?contacts[n]:missingFirst&&n>0?contacts[n-1]:null;
   string label=n==0?"起舞":attack?"剑舞候选":"旋舞步第 "+n+" 段";
   if(hit!=null)list.Add(BattleVideoStrikes.Counter(hit,key,cue,label+"的跳数候选，需核对剑舞或旋舞。"));
   if(buttons||hit==null&&pulse[n]==0)continue;
   int evidence=hit?.Ms??pulse[n];
   int ms=hit!=null?Math.Max(frames[a].Ms+17,evidence-(attack?200:lead[n])):evidence;
   var step=Guess(ms,evidence,slot,key,cue,label+(attack?
    "。中段间隔缩短、伤害比值增大且战技外圈未亮，暂按普攻处理。":missingFirst?
    "。首跳被遮挡，外圈、图案变化和后三次跳数相符。":complete?
    "。波形图标、持续冷却与四次出伤吻合，按各段命中延迟估计。":
    "。战技外圈亮起，末段波形图标后进入冷却。缺少四次独立出伤，请核对 E 或普攻。"),200);
   if(hit!=null)step["source"]="meter";
   else if(n is 1 or 2)step["confidence"]="low";
   list.Add(step);
  }
 }
 // A switch followed immediately by a burst may give only 3–5 video
 // frames of the new party marker before the cut-in. The coarse scan
 // cannot see three samples. Require the lit Q on that same slot before
 // the cut and its sustained cooldown on return before restoring either.
 internal static void QuickBursts(List<Obj> list,List<Point> frames,Func<int,string> id){
  foreach(var gap in list.Where(e=>e["kind"].ToString()=="gap").ToArray()){
   int i=At(frames,Ms(gap)),j=i;
   // The preceding swap can itself obscure the party for a few frames.
   while(i<frames.Count&&frames[i].Ms-Ms(gap)<=330){
    if(frames[i].Slot!=0){i++;continue;}
    j=i;
    while(j<frames.Count&&frames[j].Slot==0)j++;
    if(j==frames.Count||frames[j].Ms-frames[i].Ms>=950)break;
    i=j;
   }
   if(i<2||i>=frames.Count||j>=frames.Count||j<=i||frames[i].Ms-Ms(gap)>330)continue;
   int resume=frames[j].Ms;
   // A return flash may hide a single party label. Never skip a
   // sustained intervening party member while matching the cut.
   while(j<frames.Count&&frames[j].Ms-resume<=85&&frames[j].Hud.Q.White>75)j++;
   if(j>=frames.Count||frames[j].Ms-frames[i].Ms is <950 or >3200)continue;
   int slot=frames[j].Slot;
   int step=frames[i].Ms-frames[i-1].Ms;
   if(slot==0||frames[i-1].Slot!=slot||step>90)continue;
   bool Glow(Point q)=>q.Hud.Q.Saturated>=32&&(q.Hud.Q.Lit||
    id(slot)=="nefer"&&q.Hud.Q is { White:>=9,Center:>=7,Saturated:>=48 }&&!q.Hud.Q.Digit);
   bool lit=Count(frames,i-1,-160,0,Glow)>=2;
   // Energy can fill just one sample before the cut-in. Require a
   // dark-to-lit transition and extra evidence after the cut in that case.
   bool flash=!lit&&step>=28&&Glow(frames[i-1])&&frames[i-1].Hud.Q is { White:>=14,Center:>=20 }&&
    Count(frames,i-1,-155,-1,q=>q.Hud.Q.White<=2)>=2;
   if(!lit&&!flash)continue;
   int digits=0,missing=0;
   for(int l=j;l<frames.Count&&frames[l].Ms-frames[j].Ms<=245;l++){
    if(frames[l].Slot==0&&++missing<=1)continue;
    if(frames[l].Slot!=slot)break;
    if(frames[l].Hud.Q.Digit)digits++;
   }
   if(digits<(flash?4:3))continue;
   int k=i-1;
   while(k>0&&frames[k-1].Slot==slot&&frames[k].Ms-frames[k-1].Ms<=90)k--;
   if(i-k<2||frames[i].Ms-frames[k].Ms<43)continue;
   int cast=frames[i].Ms,enter=frames[k].Ms;
   if(list.Any(e=>e["key"].ToString()=="burst"&&Math.Abs(Ms(e)-cast)<850))continue;
   var before=list.Where(e=>e["kind"].ToString()=="active"&&Ms(e)<cast).MaxBy(Ms);
   if(before==null||Slot(before)!=slot){
    if(k==0||enter<Ms(gap)-220)continue;
    var after=list.FirstOrDefault(e=>e["kind"].ToString()=="active"&&Slot(e)==slot&&
     Math.Abs(Ms(e)-frames[j].Ms)<210);
    if(after==null)continue;
    after["ms"]=enter;after["windowMs"]=Math.Clamp(enter-frames[k-1].Ms,1,1000);
    after["note"]="特写前短时出现前台标记，与特写后冷却所在队员相同。";
   }
   gap.Remove("untilMs");
   gap["kind"]="cast";gap["key"]="burst";gap["slot"]=slot;gap["ms"]=cast;
   list.RemoveAll(e=>Slot(e)==slot&&e["kind"].ToString()=="cooldown"&&e["key"].ToString()=="burst"&&
    Ms(e)>=resume&&Ms(e)-resume<=420);
   gap["confidence"]="medium";gap["windowMs"]=Math.Clamp(cast-frames[i-1].Ms,1,1000);
   gap["note"]="同一队员在特写前爆发图标短时高亮，画面恢复后出现连续倒计时。";
  }
 }
 // The ordinary charged attack and four normal stages can follow an
 // exhausted dance. Require a full four-stage rhythm, including the
 // two separate N3 hits. Do not turn stray reaction ticks into normals.
 static void FollowUps(List<Obj> list,List<Pulse> hits,int slot,int start,int limit){
  int n=0;
  var tail=hits.Where(p=>p.Slot==slot&&p.Ms>=start+1470&&p.Ms<limit&&!p.Claimed).ToArray();
  if(tail.Length<6)return;
  int Gap(int x)=>tail[x].Ms-tail[x-1].Ms;
  if(Gap(1) is <260 or >750||Gap(2) is <140 or >450||Gap(3) is <260 or >610||
     Gap(4) is <170 or >395||Gap(5) is <540 or >1250||
     tail[0].Amount<tail[1].Amount*1.5||tail[3].Amount>=tail[1].Amount||tail[4].Amount>=tail[1].Amount||
     tail[5].Amount<=tail[2].Amount)return;
  foreach(int lead in new[]{400,167,133,167,367}){
   var p=tail[n==4?5:n];string key=n==0?"charge":"attack";
   string name=n==0?"普通重击":"普攻第 "+n+" 段";
   string cue=n==0?"ordinary":null;
   var e=Guess(p.Ms-lead,p.Ms,slot,key,cue,"幻戏结束后的连续跳数与"+name+"相符。普攻第三段的两次命中合为一步。",180);
   e["source"]="meter";list.Add(e);
   list.Add(BattleVideoStrikes.Counter(p,key,cue,name+"的首跳候选。"));
   n++;
  }
 }
 // Compare dew flashes to actual first hits. Independent shadow strikes
 // continue after a dash. A gap alone is never evidence of a cancel.
 internal static void Combos(List<Obj> list,List<Point> frames,List<Pulse> hits,IReadOnlyList<Label> labels=null){
  var signatures=new Dictionary<int,int>();
  foreach(var skill in list.Where(e=>e["cue"]?.ToString()=="shadow").OrderBy(Ms).ToArray()){
   int slot=Slot(skill),start=Ms(skill);
   int end=list.Where(e=>Ms(e)>start&&(Boundary(e)||Skill(e)||e["key"].ToString()=="burst"))
    .Select(Ms).Append(start+9700).Min();
   var charges=list.Where(e=>Slot(e)==slot&&e["cue"]?.ToString()=="phantasm"&&
     e["kind"].ToString()=="estimate"&&Ms(e)>start&&Ms(e)<end).OrderBy(Ms).ToArray();
   if(charges.Length==0)continue;
   var pulses=hits.Where(h=>h.Slot==slot&&h.Ms>start&&h.Ms<end+550).ToList();
   int Stamp(Obj e)=>e["observedMs"].GetValue<int>();
   var skillHit=pulses.FirstOrDefault(h=>h.Ms-start is >=330 and <=665&&h.Ms<Stamp(charges[0]));
   if(skillHit!=null)list.Add(BattleVideoStrikes.Counter(skillHit,"skill","shadow","战技次数消耗后的首跳候选。"));
   for(int n=0;n<charges.Length;n++){
    var action=charges[n];int t=Stamp(action);
    var first=pulses.FirstOrDefault(h=>!h.Claimed&&h.Ms-t is >=50 and <=328);
    var twin=pulses.Where(h=>h.Ms-t is >=360 and <=855).ToArray();
    var finish=pulses.Where(h=>h.Ms-t is >=925 and <=1280).ToArray();
    bool pair=twin.Length>=2&&twin[^1].Ms-twin[0].Ms is >=42 and <=252;
    if(first!=null&&pair&&twin.Any(h=>h.Amount>first.Amount*2.5))
     list.Add(BattleVideoStrikes.Counter(first,"charge","phantasm","草露消耗后出现本体首跳和两次独立虚影出伤。"));
    int j=At(frames,t);
    if(j>=frames.Count||frames[j].Slot!=slot)continue;
    bool arc=Count(frames,j,655,1050,p=>p.Arc>=40||p.Gauge.Remaining>=16)>=3;
    if(!arc)continue;
    bool fast=n+1<charges.Length&&Stamp(charges[n+1])-t is >=820 and <=1440;
    bool shadows=pair&&finish.Length>0&&finish[0].Amount>.48*Math.Max(twin[0].Amount,twin[^1].Amount);
    // Downsampling can merge the small second contact into the last
    // shadow. A clearly visible flat bar outweighs that ambiguous pair.
    bool? spent=fast?null:BattleVideoMotion.Spent(frames,j);
    if(!fast&&(spent==false||!shadows&&spent!=true))continue;
    int ms=t+167;
    if(ms>=end||n+1<charges.Length&&ms>=Ms(charges[n+1]))continue;
    list.RemoveAll(e=>Slot(e)==slot&&e["cue"]?.ToString()=="stamina"&&Math.Abs(Ms(e)-ms)<530);
    var dash=Guess(ms,t,slot,"dash","stamina",spent==true&&!shadows?
     "草露消耗后，已显示的体力弧连续缩短，推测用冲刺衔接。请核对普通重击或持续移动。":fast?
     "幻戏间隔缩短，期间可见持续体力弧，推测用冲刺衔接。":"出现持续体力弧和虚影连击，末段前未见本体第二击，推测用冲刺取消。",300);
    list.Add(dash);
   }
   if(charges.Length==3){
    int last=Stamp(charges[^1]);
    FollowUps(list,hits,slot,last,end);
    TailCharge(list,hits,slot,last,end);
    if(labels!=null&&pulses.Count==0)GreenTail(list,frames,labels,signatures,slot,last,end);
   }
  }
 }
 // Transfer an independently identified ordinary-charge signature only
 // within this recording. A single small jump may also be a reaction.
 // Do not use the team's loadout, a fixed damage number or the next clip.
 static void TailCharge(List<Obj> list,List<Pulse> hits,int slot,int stamp,int end){
  var late=hits.Where(h=>h.Slot==slot&&h.Ms-stamp is >=1380 and <=2700&&h.Ms<end).ToArray();
  if(late.Length!=1||late[0].Claimed||end-late[0].Ms>980)return;
  var one=late[0];
  var regular=list.Where(e=>Slot(e)==slot&&e["kind"].ToString()=="hit"&&e["key"].ToString()=="charge"&&
   e["cue"]?.ToString()=="ordinary"&&e["source"].ToString()=="meter"&&Ms(e)<stamp&&e["amount"]!=null).ToArray();
  if(regular.Length==0)return;
  bool matched=regular.Any(e=>Math.Abs(e["amount"].GetValue<int>()-one.Amount)<=1);
  if(!matched&&regular.All(e=>e["amount"].GetValue<int>()<=one.Amount))return;
  var step=Guess(one.Ms-400,one.Ms,slot,"charge",matched?"ordinary":null,matched?
   "第三次幻戏结束后仅有一次独立跳数，和本片前面连段中的普通重击相符。":
   "幻戏结束后还有一次较小的跳数。请检查有无补重击，或是否来自反应。",220);
  step["source"]="meter";
  if(matched)list.Add(BattleVideoStrikes.Counter(one,"charge","ordinary","与本片已识别的普通重击伤害相符。"));
  else step["confidence"]="low";
  list.Add(step);
 }
 internal static void Detect(List<Obj> list,List<Point> frames,List<Pulse> hits,Func<int,string> id,bool buttons,IReadOnlyList<Label> labels=null){
  for(int i=1;i<frames.Count;i++){
   var p=frames[i];
   if(p.Slot==0)continue;
   switch(id(p.Slot)){
    case "nefer" when !buttons:ChargeIcons(frames,list,i);Phantasm(frames,list,i);break;
    case "columbina":Columbina(frames,list,i);break;
    case "nilou":Dance(frames,list,hits,i,buttons,labels);break;
   }
  }
  foreach(var e in list.Where(e=>Skill(e)&&id(Slot(e))=="lauma"))Lauma(frames,e);
 }
}
