namespace Rotation;

partial class MainWin {
 internal sealed partial class ReviewPage {
  internal static string Gap(J data){
   var page=new ReviewPage("试排空档");
   page.GapBody(data);
   return page.Finish();
  }
  static string SpotName(J spot)=>"第 "+(spot["index"].I()+1)+" 步 · 第 "+spot["cycle"].I(1)+" 轮"+
    (spot["repeat"].I(1)>1?" · 第 "+spot["repeat"].I()+" 次":"")+(spot["auto"].Yes()?" · 自动切人前":"");
  static string Option(J row)=>row["id"].Str() switch{
   "a1"=>"普通攻击 × 1","a2"=>"普通攻击 × 2","a3"=>"普通攻击 × 3",
   "az1"=>"普攻接重击 × 1","az2"=>"普攻接重击 × 2","az3"=>"普攻接重击 × 3",
   "shorten"=>"缩短手动等待","remove"=>"移除手动等待",_=>"候选"
  };
  static string Reason(J opt,int limit,bool single){
   if(opt["error"]!=null)return "未完成";
   if(!opt["fits"].Yes()){
    var pairs=opt["pairs"].AsArray();
    if(pairs.Any(p=>p["lostActions"].I()>0))return "原动作缺失";
    if(pairs.Any(p=>p["lostHits"].I()>0))return "漏掉原命中";
    if(pairs.Any(p=>p["lostApplications"].I()>0))return "单独附着减少";
    if(pairs.Any(p=>p["newMisses"].I()>0))return "新增未命中";
    if(opt["maxDelay"].I()>limit)return "推迟超限";
    return "未通过约束";
   }
   if(opt["lowerSamples"].I()>0)return opt["lowerSamples"].I()+" 组下降";
   if(opt["delta"].D()<=.00001)return "秒伤未提高";
   if(opt["averageFramesSaved"].D()<=0)return "等待未减少";
   return single?"单次较高":"符合条件";
  }
  void GapBody(J data){
   var originals=data?["originals"] as Arr;var options=data?["options"] as Arr;
   int n=data?["samples"]?.I()??0;
   if(data?["type"].Str()!="gap"||n is <1 or >GapSampleLimit||originals?.Count!=n||options is not {Count:>=1 and <=8}||
     options.Any(x=>x["error"]==null&&(x["pairs"] as Arr)?.Count!=n))
    throw new InvalidDataException("缺少完整的试排记录，请先重新试排。");
   var first=originals[0];int limit=data["allowDelay"].I(),manual=data["manualWait"].I();
   double baseline=data["baseDps"].D();
   var pick=options.FirstOrDefault(x=>x["id"].Str()==data["preferred"].Str()&&x["favorable"].Yes());
   var chosen=pick?["pairs"]?[0];
   string name=pick==null?"保留原轴":Option(pick);
   string hero=pick==null?name:(n==1?"单次观察 · ":"本轮首选 · ")+name;
   int wait=first["wait"].I(),start=first["start"].I();
   string position=SpotName(data["position"]);
   string lead=pick==null?"没有候选同时保住原动作、减少总等待并稳定提高平均秒伤。":
    $"首组起手 {Frame(start)} → {Frame(chosen["afterStart"].I())}，本步等待 {wait} → {chosen["afterWait"].I()} 帧。"+
    $"整轴平均少等 {Num(pick["averageFramesSaved"].D())} 帧。";
   Intro(hero,lead,$"{position}　/　{Num(data["duration"].D(),"0.###")} 秒　/　{n} 组配对　/　允许推迟 {limit} 帧");
   Stats(("原轴平均秒伤",Num(baseline),n==1?"只测了一个种子":n+" 个种子，各跑一次",""),
    ("所选平均秒伤",pick==null?Num(baseline):Num(pick["dps"].D()),name,""),
    ("平均秒伤变化",pick==null?"0%":Delta(baseline,pick["dps"].D()),pick==null?"保持原值":Signed(pick["delta"].D())+" / 秒",pick==null?"neutral":"up"),
    ("首组命中",first["hits"].I()+(chosen==null?"":" → "+chosen["countAfter"].I()),"种子 "+Num(first["seed"].D(),"0"),""));
   Section("compare","候选对照","起手与本步等待取首组。最大推迟检查所有配对和所有原动作。整轴省帧为每组总等待减少量的平均值。");
   if(n==1)Note("单次观察只能说明这一个种子下的结果。请用多个种子复测后再决定。","warning");
   if(manual>0)Note($"前一步还有 {manual} 帧手动等待。本步等待只计冷却等额外阻挡。整轴省帧包含手动等待。");
   BeginTable("候选对照","补招","平均秒伤","变化","本步等待","起手","整轴省帧","最大推迟","判定");
   Tr(pick==null?"highlight":"","保留原轴",Num(baseline),"—",wait+" 帧",Frame(start),"—","—","基准");
   for(int i=0;i<options.Count;i++){
    var row=options[i];var pair=row["pairs"]?[0];string label=Link("option"+i,Option(row));
    if(pair==null){Tr("",label,"—","—","—","—","—","—","未完成");continue;}
    bool best=pick==row;
    string status=Reason(row,limit,n==1);
    Tr(best?"highlight":"",label,Num(row["dps"].D()),Percent(baseline,row["dps"].D()),pair["afterWait"].I()+" 帧",
     Frame(pair["afterStart"].I()),Signed(row["averageFramesSaved"].D()),row["maxDelay"].I()+" 帧",
     Span(best?(n==1?"单次较高":"首选"):status,row["favorable"].Yes()?"up":"down"));
   }
   EndTable();
   Note("只比较本表中的改动。首选须守住推迟上限、原动作和命中，减少总等待，平均秒伤提高，且没有一组下降。点击补招名称查看细节。");
   End();
   Section("base","原轴条件","每一行对应一次独立试算。相同种子的候选与该行配对。");
   BeginTable("原轴条件","种子","全队秒伤","总命中","起手","本步等待","整轴等待");
   foreach(var s in originals)Tr("",Num(s["seed"].D(),"0"),Num(s["dps"].D()),s["hits"].I()+" 次",Frame(s["start"].I()),s["wait"].I()+" 帧",s["totalWait"].I()+" 帧");
   EndTable();End();
   Section("samples","逐组复核","时间轴使用同一帧刻度，取首组样本。绿色表示补招，金色表示等待，紫色表示手动等待，灰色为接招间隔。竖线为本步起手。");
   foreach(int index in Enumerable.Range(0,options.Count).OrderByDescending(i=>options[i]==pick)){
    var row=options[index];
    string label=Option(row),actor=row["actor"]==null?"":"　·　队员 "+(row["actor"].I()+1);
    Add($"<article class=inset id=option{index}><h3>{label}{actor}　{Span(Reason(row,limit,n==1),row["favorable"].Yes()?"up":"down")}</h3>");
    if(row["error"]!=null){
     Note("此候选未完成，未参与选择。请在原工作台查看原因。","warning");
    }else{
     if(row["timeline"] is Obj graph)GapChart(graph);
     GapSamples(row["pairs"].AsArray(),label);
    }
    Add("</article>");
   }
   End();
  }
  void GapChart(Obj graph){
   int begin=graph["begin"].I(),end=graph["end"].I();
   if(end<=begin)return;
   string Pct(int value)=>Num(Math.Clamp(value/(double)(end-begin),0,1)*100,"0.###")+"%";
   Add("<div class=scale><span>"+Frame(begin)+"</span><span>首组 · "+(end-begin)+" 帧</span><span>"+Frame(end)+"</span></div>");
   void Lane(string label,string key,int start){
    Add($"<div class=lane><span>{label}</span><div class=track>");
    var text=new List<string>();
    foreach(var b in graph[key].AsArray()){
     int a=b["start"].I(),z=b["endExclusive"].I(),width=z-a;
     if(width<1||a<begin||z>end)continue;
     bool extra=b["added"].Yes(),hand=b["label"].Str()=="手动等待";
     string word=extra?(b["label"].Str()=="普攻"?"普攻":"重击"):hand?"手动等待":"等待";
     string style=extra?"hit":hand?"manual":"wait",tip=$"{word} {width} 帧，{Frame(a)} 至 {Frame(z-1)}";
     string caption=(width*1d/(end-begin)) switch{>=.27=>word+" "+width,>=.135=>word,_=>""};
     Add($"<span class={style} title=\"{tip}\" style=\"left:{Pct(a-begin)};width:{Pct(width)}\">{caption}</span>");
     text.Add(word+" "+width+" 帧");
    }
    Add($"<b style=\"left:{Pct(start-begin)}\"></b></div><b>{Frame(start)}</b></div>");
    if(key=="after"&&text.Count>0)Note("候选　"+string.Join(" → ",text));
   }
   Lane("原轴","before",graph["beforeStart"].I());
   Lane("候选","after",graph["afterStart"].I());
  }
  void GapSamples(Arr pairs,string label){
   BeginTable(label+"配对数据","种子","原轴秒伤","候选秒伤","变化","起手","总命中","省帧","首次不同");
   foreach(var p in pairs){
    string starts=Frame(p["beforeStart"].I())+" → "+Frame(p["afterStart"].I());
    Tr("",Num(p["seed"].D(),"0"),Num(p["before"].D()),Num(p["after"].D()),Percent(p["before"].D(),p["after"].D()),
      starts,p["countBefore"].I()+" → "+p["countAfter"].I(),Signed(p["saved"].D()),Frame(p["firstHit"]["frame"].I(-1)));
   }
   EndTable();
   foreach(var p in pairs){
    var clues=new List<string>();
    void AddCount(string key,string desc){
     int n=p[key].I();if(n>0)clues.Add(desc+" "+n+" 次");
    }
    string seed="种子 "+Num(p["seed"].D(),"0");
    if(p["maxDelay"].I()>0&&p["delayed"] is {} late)clues.Add(SpotName(late)+" 推迟 "+p["maxDelay"].I()+" 帧");
    AddCount("lostActions","原动作缺失");AddCount("lostHits","原有关联命中减少");
    AddCount("lostApplications","单独附着减少");AddCount("newMisses","新增未命中");
    if(p["totalsOnly"].Yes())clues.Add("部分动作没有完整目标编号，只核对次数");
    foreach(var rec in p["targetLosses"] as Arr??[]){
     var losses=new List<string>();
     if(rec["hits"].I()>0)losses.Add(rec["hits"].I()+" 次命中");
     if(rec["applications"].I()>0)losses.Add(rec["applications"].I()+" 次单独附着");
     clues.Add(SpotName(rec["action"])+" · 目标 #"+rec["target"].I()+" 少了 "+string.Join(" 和 ",losses));
    }
    if(p["affectedTargetPairs"].I()>6)clues.Add("另有 "+(p["affectedTargetPairs"].I()-6)+" 处");
    if(clues.Count>0)Note(seed+"　"+string.Join("，",clues)+"。","warning");
    if(p["endsAfterHit"].I()>0)Note(seed+"　命中后结束了 "+p["endsAfterHit"].I()+" 次动作，已结算的命中保留。");
   }
   int count=pairs.Max(p=>p["targetCount"].I());
   if(count==0)return;
   Add("<h3>逐目标伤害</h3>");
   BeginTable(label+"目标数据","种子","目标","命中","原轴伤害","候选伤害","变化");
   foreach(var p in pairs){
    foreach(var t in p["targets"] as Arr??[]){
     Tr("",Num(p["seed"].D(),"0"),"#"+t["target"].I(),t["beforeHits"].I()+" → "+t["afterHits"].I(),
       Num(t["beforeDamage"].D()),Num(t["afterDamage"].D()),Number(t["afterDamage"].D()-t["beforeDamage"].D()));
    }
   }
   EndTable();
   Note("包括反应和后台伤害。首组可对应到动作的命中 "+pairs[0]["linkedBefore"].I()+" → "+pairs[0]["linkedAfter"].I()+" 次。"+
     (count>32?"每组最多展示 32 个目标。":""));
  }
 }
}
