namespace Rotation;

// The engine records the current animation and long-lived effects separately.
// Keep the animation intact for timing, cancellation, replay and raw exports.
internal sealed class FrameSkillStates {
 internal sealed record Span(int Actor,string Name,bool Stance,int Start,int? End){
   internal string Duration(int frame)=>End is int end?$"剩余 {end-frame} 帧":"持续中";
   internal string Describe(int frame)=>$"{Name} · 第 {frame-Start+1} 帧 · {Duration(frame)}";
   internal string Range=>End is int end?$"F{Start} 至 F{end-1}":"从 F"+Start+" 持续到采样结束";
 }
 internal sealed record View(string Action,string Caption,Span Primary,List<Span> Active){
   internal string Summary(int frame,Func<int,string> who)=>string.Join("；",Active.Select(s=>who(s.Actor)+" "+s.Describe(frame)));
 }
 readonly List<Span>[] bySecond;
 readonly int count;
 readonly string[] owners;
 readonly bool[] copies;
 readonly HashSet<(int Actor,string Name)> permanent=[];
 readonly Arr mods;
 readonly Dictionary<(int Set,string Name),int> expiries=[];
 readonly List<int>[] stanceEnds;

 // Match the owner's exact state name. Blueprints can use a different name
 // for the same state. Cooldowns, passive bonuses and proc timers do not count.
 static bool Stance(string owner,string name)=>(owner,name) switch{
   ("yumemizukimizuki","梦浮") or ("wanderer","优风倾姿") or ("hutao","彼岸蝶舞") or
   ("kamisatoayato","泷廻鉴花") or ("tartaglia","魔王武装·近战状态") or ("yoimiya","焰硝庭火舞") or
   ("wriothesley","冰牙突驰" or "寒烈的惩裁") or ("clorinde","夜巡") or ("flins","幽焰显迹") or
   ("freminet","佩伊刻计") or ("jahoda","掠影追袭") or ("nilou","七域舞步·翩转" or "翩转") or
   ("mualani","踏鲨破浪·鲨鲨冲浪板") or ("skirk","七相一闪") or ("varka","狂飙突进") or
   ("xianyun","鹤云幻化") or ("zibai","天地忽然身" or "月转时隙") or ("lohen","乘兴") or
   ("nefer","影舞") or ("vesna","巡风列装") or ("chasca" or "ifa" or "kinich" or "xilonen","夜魂加持") or
   ("raidenshogun","梦想一心") or ("cyno","圣仪·煟煌随狼行" or "启途誓使") or
   ("xiao","靖妖傩舞" or "夜叉傩面") or ("razor","雷牙" or "雷牙·雷狼") or
   ("noelle","大扫除") or ("kaveh","繁绘隅穹") or ("aratakiitto","最恶鬼王·一斗轰临！！" or "怒目鬼王") or
   ("dehya","炎啸狮子咬") or ("gaming","璨焰金猊舞" or "舞兽态势") or ("klee","轰轰火花") or
   ("sethos","秘仪·瞑光贯影" or "瞑弦矢") or ("yaoyao","玉颗珊珊月中落" or "桂子仙机") or
   ("mavuika","燔天之时" or "死生之炉")=>true,
   _=>false
 };
 static bool Ongoing(string owner,string name)=>(owner,name) switch{
   ("odette","独舞倒影" or "雪鹄之梦") or ("vodyanitsa","遥久之歌") or
   ("anastasya","苍星圣冕" or "致新世界") or ("fischl","奥兹") or
   ("xiangling","锅巴" or "旋火轮") or ("bennett","鼓舞领域") or ("furina","孤心沙龙" or "万众狂欢") or
   ("raidenshogun","恶曜之眼") or ("xingqiu","古华剑·裁雨留虹" or "雨帘剑") or ("yelan","渊图玲珑骰") or
   ("dehya","净焰剑狱") or ("emilie","柔灯之匣") or ("escoffier","低温烹饪") or
   ("qiqi","仙法·寒病鬼差") or ("kamisatoayato","神里流·水囿") or ("beidou","斫雷") or
   ("yumemizukimizuki","安乐秘汤疗法") or ("columbina","引力涟漪") or ("collei","猫猫秘宝") or
   ("ineffa","薇尔琪塔") or ("keqing","雷楔") or ("lauma","霜林圣域") or
   ("navia","如霰澄天的鸣礼·支援炮击") or ("venti","风神之诗·风眼") or ("ororon","超音灵眼") or
   ("kinich","伟大圣龙库胡勒阿乔") or ("kachina","冲天转转" or "超级钻钻领域") or
   ("chongyun","重华叠霜领域") or ("shenhe","神女遣灵真诀") or ("thoma","真红炽火之大铠")=>true,
   _=>false
 };
 static string Key(string name)=>name.Replace(" · ","·");
 string Effect(int actor,string name)=>(owners[actor],Key(name)) switch{
   ("vodyanitsa","宣叙·晨声纷流")=>"遥久之歌",
   ("mualani","夜魂加持") when copies[actor]=>"踏鲨破浪·鲨鲨冲浪板",
   ("klee","轰轰火花·普攻追加") when copies[actor]=>"轰轰火花",
   ("fischl","奥兹在场")=>"奥兹",
   (_,var key)=>key
 };
 // Some blueprint objects are technical anchors or snapshots. Only show
 // recognisable objects in the inspector, never node instructions.
 static string ObjectLabel(string name)=>name switch{
   "召唤奥兹"=>"奥兹","召唤锅巴"=>"锅巴","登记冲天转转"=>"冲天转转",
   "放置阳华"=>"阳华","登记璇玑屏对象"=>"璇玑屏","放置净焰剑狱"=>"净焰剑狱",
   "草灯莲" or "雷轰电转·雷威之护" or "斫雷·雷兽之盾" or "袖" or "灯中幽精" or "奥兹" or
   "海薇玛夫人" or "乌瑟勋爵" or "谢贝蕾妲小姐" or "冰莲" or "水影" or "惊奇猫猫盒" or
   "水中幻愿·虚影" or "摩耶之殿" or "箓灵·领域" or "杀生樱" or "阳华" or "阿丑" or
   "鼓舞领域" or "临事场域·治疗" or "重华叠霜领域" or "柯里安巴·天赋范围" or "月之领域" or
   "净焰剑狱" or "冰气酒雾·敌人" or "最烈特调·治疗" or "灯中幽精·连接" or "抟风秘道·祈风之赐" or
   "降众天华" or "蒲公英领域" or "神里流·水囿" or "化海月·治疗" or "不倒貉貉·索敌与治疗" or
   "神女遣灵真诀" or "识蕴领域" or "旋火轮"=>name,
   _=>name.StartsWith("荒星 ")||name.StartsWith("岩脊·")||name.StartsWith("月桂·")||
      name.StartsWith("兔兔伯爵")||name.StartsWith("梦见风名物·")||name.StartsWith("怪笑猫猫帽")?name:""
 };
 internal FrameSkillStates(J data,J plan){
   var frames=data["frames"].AsArray();
   mods=data["mods"] as Arr;
   count=frames.Count;
   bySecond=new List<Span>[(count+59)/60];
   var ids=data["ids"].AsArray();
   owners=new string[ids.Count];copies=new bool[ids.Count];
   for(int i=0;i<owners.Length;i++){
     var avatar=plan?["team"].At(i)?["avatar"];
     copies[i]=avatar!=null;
     owners[i]=WeaponArguments.Identity(ids[i].Str(),avatar);
     int first=frames.At(0).At(7).At(i).At(14).I(-1);
     if(mods.At(first) is Arr initial)foreach(var e in initial)
       if(e.At(1).I()<0)permanent.Add((i,Effect(i,e.At(0).Str())));
   }
   stanceEnds=new List<int>[owners.Length];
   if(data["series"]?["items"] is Arr items&&items.Any(IsBuff))ReadSeries(items);
   else if(mods!=null)ReadSamples(frames,mods);
   foreach(var ends in stanceEnds)ends?.Sort();
   if(data["spatial"]?["tracks"] is Arr tracks)foreach(var t in tracks){
     int actor=t["owner"].I(-1);
     if(actor<0||actor>=owners.Length||t["kind"].Str() is not ("summon" or "orbit" or "field" or "construct"))continue;
     var name=ObjectLabel(Key(t["name"].Str()));
     if(name.Length==0)continue;
     // Spatial tracks include their last visible frame. Buff intervals do not.
     int last=t["end"].I(-1);
     Add(actor,name,t["start"].I(),last>=count-1?null:last+1,false);
   }
 }
 static bool IsBuff(J t)=>t["id"].Str().StartsWith("x:[\"buff\",",StringComparison.Ordinal);
 void ReadSeries(Arr items){
   foreach(var t in items){
     if(!IsBuff(t)||t["data"] is not Arr points)continue;
     int actor=t["who"].I(-1);
     if(actor<0||actor>=owners.Length)continue;
     string name=Effect(actor,t["name"].Str());
     bool stance=Stance(owners[actor],name);
     if(!stance&&!Ongoing(owners[actor],name))continue;
     if(t["hint"].Str() is "bennett-inspiration" or "itto-q-atkspd" or "kaveh-q-dmg-bonus" or "yaoyaoburst-movespd%" or "yaoyaoburst-dendro_res")continue;
     if(points.Count==2&&points[0].I()==0&&permanent.Contains((actor,name)))continue;
     int start=-1;
     for(int j=0;j+1<points.Count;j+=2){
       int f=points[j].I();
       if(points[j+1].D()>0){if(start<0)start=f;}
       else if(start>=0){Add(actor,name,start,f,stance);start=-1;}
     }
     if(start>=0)Add(actor,name,start,null,stance);
   }
 }
 // Replays without chart series still carry the actual per-frame effect sets.
 // A refresh changes the nominal expiry but does not start a new stance.
 void ReadSamples(Arr frames,Arr mods){
   for(int actor=0;actor<owners.Length;actor++){
     int previous=-2;
     var open=new Dictionary<string,int>();
     var active=new HashSet<string>();
     for(int f=0;f<count;f++){
       int set=frames[f].At(7).At(actor).At(14).I(-1);
       if(previous==set)continue;
       previous=set;active.Clear();
       if(mods.At(set) is Arr effects)foreach(var e in effects){
         string name=Effect(actor,e.At(0).Str());
         if(!Stance(owners[actor],name)&&!Ongoing(owners[actor],name))continue;
         if(e.At(1).I()<0&&permanent.Contains((actor,name)))continue;
         active.Add(name);open.TryAdd(name,f);
       }
       foreach(var pair in open)if(!active.Contains(pair.Key)){
         Add(actor,pair.Key,pair.Value,f,Stance(owners[actor],pair.Key));open.Remove(pair.Key);
       }
     }
     foreach(var pair in open)Add(actor,pair.Key,pair.Value,null,Stance(owners[actor],pair.Key));
   }
 }
 void Add(int actor,string name,int start,int? end,bool stance){
   if(start<0||start>=count||end<=start)return;
   if(stance&&end.HasValue)(stanceEnds[actor]??=[]).Add(end.Value);
   var span=new Span(actor,name,stance,start,end);
   for(int s=start/60;s<bySecond.Length&&s*60<(end??count);s++)(bySecond[s]??=[]).Add(span);
 }
 // Look up the expiry as it was known on this frame, not the end of a
 // later recast. An observed early cancellation always takes precedence.
 int Expiry(J sample,Span s){
   int set=sample.At(7).At(s.Actor).At(14).I(-1);
   if(set<0||mods.At(set) is not Arr effects)return 0;
   if(expiries.TryGetValue((set,s.Name),out int end))return end;
   foreach(var e in effects)if(Effect(s.Actor,e.At(0).Str())==s.Name)end=Math.Max(end,e.At(1).I());
   return expiries[(set,s.Name)]=end;
 }
 internal View At(int frame,J sample){
   int actor=sample[0].I();
   string motion=sample[1].Str();
   int since=sample[2].I();
   List<Span> active=[];
   Span primary=null;
   if(frame>=0&&frame<count&&bySecond[frame/60] is {} candidates)foreach(var interval in candidates){
     if(frame<interval.Start||frame>=interval.End)continue;
     int expiry=Expiry(sample,interval);
     var s=expiry>frame&&(interval.End==null||expiry<interval.End)?interval with{End=expiry}:interval;
     if(active.Any(a=>a.Actor==s.Actor&&a.Name==s.Name))continue;
     active.Add(s);
     if(s.Actor==actor&&s.Stance&&motion=="待机"&&(primary==null||s.Start>primary.Start))primary=s;
   }
   if(primary==null&&motion=="待机"&&actor>=0&&actor<stanceEnds.Length&&stanceEnds[actor] is {} ends){
     int i=ends.BinarySearch(frame);
     if(i<0)i=~i-1;
     if(i>=0)since=Math.Max(since,ends[i]);
   }
   return new(primary?.Name??motion,primary?.Describe(frame)??$"{motion} · 第 {frame-since+1} 帧",primary,active);
 }
}
