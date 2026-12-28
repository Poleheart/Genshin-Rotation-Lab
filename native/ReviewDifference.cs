namespace Rotation;

partial class MainWin {
 internal sealed partial class ReviewPage {
  internal static string Difference(ReportPair pair,bool names=false){
   if(pair?.A==null||pair.B==null)throw new InvalidDataException("请选择两份有效的模拟结果。");
   var page=new ReviewPage("结果对照");
   page.extraCss=ChartStyle;page.Compare(pair,names);
   return page.Finish();
  }
  static string Seed(ReportSample sample)=>uint.TryParse(sample.Seed,NumberStyles.None,Format,out var n)&&n>0?n.ToString(Format):"未固定";
  static string Printable(string word){
   var result=new StringBuilder();
   foreach(var r in word.EnumerateRunes()){
    if(Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)continue;
    if(result.Length>=86){result.Append('…');break;}
    result.Append(r.ToString());
   }
   return result.Length==0?"未命名":result.ToString();
  }
  static bool PublicReaction(string name)=>name is "蒸发" or "融化" or "超载" or "感电" or "冻结" or "超导" or "扩散" or "结晶" or
   "燃烧" or "绽放" or "烈绽放" or "超绽放" or "原激化" or "蔓激化" or "超激化" or "碎冰" or "无反应" or
   "月感电" or "月绽放" or "月结晶" or "星烁";
  void Compare(ReportPair pair,bool names){
   var a=pair.A;var b=pair.B;
   // The same group gets the same alias everywhere in both halves, including
   // an actor who moves between team slots or a skill that disappears.
   var aliases=new Dictionary<(string,string),string>();
   var counters=new Dictionary<string,int>();
   string Next(string k){int n=counters.GetValueOrDefault(k)+1;counters[k]=n;return n.ToString(Format);}
   string Name(StrikeFact h,string group){
    var (key,label)=h.Group(group);
    if(names)return Printable(label);
    if(aliases.TryGetValue((group,key),out var text))return text;
    string target="#"+h.Target;
    text=group switch{
     "actor"=>"角色 "+Next("actor"),
     "skill"=>Name(h,"actor")+" · 来源 "+Next("skill."+Name(h,"actor")),
     "reaction"=>PublicReaction(label)?label:"反应 "+Next("reaction"),
     _=>"目标 "+target+(counters.ContainsKey(target)?" · "+Next(target):FirstTarget(target))
    };
    aliases[(group,key)]=text;return text;
   }
   string FirstTarget(string name){counters[name]=1;return "";}
   var labels=new Dictionary<(string,string),string>();
   foreach(var h in a.Hits.Concat(b.Hits))
    foreach(string mode in ReportPair.Modes){
     var id=(mode,h.Group(mode).Key);
     if(!labels.ContainsKey(id))labels[id]=Name(h,mode);
    }
   string Summary(StrikeFact h)=>h==null?"没有对应命中":Frame(h.Frame)+"　"+Name(h,"skill")+"　"+Name(h,"reaction")+
      "　"+Name(h,"target")+"　"+(h.Critical?"暴击":"未暴击")+"　"+Num(h.Damage);
   var diff=pair.Change;bool same=diff.First==null;
   string first=same?"逐击一致":Frame(diff.First.Value);
   string modeLabel=names?"包含名称":"匿名分组";
   Intro("样本秒伤 "+Num(a.Dps)+" → "+Num(b.Dps),
     same?"两份样本中的伤害记录完全相同。":"首次不同出现在 "+first+"。本页按逐击记录对比，两次模拟的整批均值单独列出。",
     "基准与当前　/　"+modeLabel+"　/　单次样本");
   Stats(("样本秒伤变化",Delta(a.Dps,b.Dps),Signed(b.Dps-a.Dps)+" / 秒",Tone(b.Dps-a.Dps)),
    ("伤害总量变化",Signed(b.Sum-a.Sum),"按样本逐击合计",Tone(b.Sum-a.Sum)),
    ("命中次数",a.Hits.Length+" → "+b.Hits.Length,"首次不同　"+first,""),
    ("整批秒伤变化",Delta(a.BatchDps,b.BatchDps),"基准 "+a.Iterations+" 次　当前 "+b.Iterations+" 次",Tone(b.BatchDps-a.BatchDps)));
   Section("conditions","模拟条件");
   var warnings=pair.Warnings.ToList();
   if(a.Document!=b.Document)warnings.Add("基准来自另一份排轴");
   if(warnings.Count>0)Note(string.Join("。",warnings)+"。请确认条件后再解释差异。","warning");
   if(a.Iterations==1||b.Iterations==1)Note("至少一侧只运行了一次。单次收益只供观察，不能据此推断长期平均表现。");
   BeginTable("模拟条件","样本","时间","种子","模拟次数","样本序号","总伤害","样本秒伤","整批秒伤");
   void Entry(string label,ReportSample s)=>Tr("",label,Num(s.Seconds,"0.###")+" 秒",Seed(s),Num(s.Iterations),Num(s.Sample),Num(s.Sum),Num(s.Dps),Num(s.BatchDps));
   Entry("基准",a);Entry("当前",b);EndTable();
   if(!same){
    Add("<h3>首个不同的命中</h3>");
    Note("基准　"+Summary(diff.Prior));Note("当前　"+Summary(diff.Current),"ok");
   }
   Note(names?"含角色、伤害来源和目标的原始显示名称，可能含自定内容。分享前请自行检查。":
     "角色、伤害来源按首次出现编号，同一编号在本页两侧含义一致。角色编号与队伍位置无关。目标沿用战斗编号。");
   End();
   Buckets(pair);
   for(int i=0;i<ReportPair.Modes.Length;i++){
    string group=ReportPair.Modes[i],caption=ReportPair.Labels[i];
    Section(group,caption,"按伤害变化的绝对值排序。变化值等于当前减去基准。");
    var rows=pair.Rows(group);
    if(rows.Count==0){Note("两份样本均无命中。");End();continue;}
    Add("<div class=names>");
    BeginTable(caption,"分组","命中","基准伤害","当前伤害","变化","幅度","首次不同");
    foreach(var r in rows.Take(120))
     Tr("",H(labels[(group,r.Key)]),r.BeforeCount+" → "+r.AfterCount,Num(r.Before),Num(r.After),Number(r.Difference),
      Percent(r.Before,r.After),r.First is int f?Frame(f):"—");
    if(rows.Count>120){
     var rest=rows.Skip(120).ToArray();double old=rest.Sum(r=>r.Before),now=rest.Sum(r=>r.After);
     Tr("","其余 "+rest.Length+" 组合计",rest.Sum(r=>r.BeforeCount)+" → "+rest.Sum(r=>r.AfterCount),
      Num(old),Num(now),Number(now-old),Percent(old,now),Frame(rest.Min(r=>r.First)??-1));
    }
    EndTable();Add("</div>");End();
   }
  }

  internal readonly record struct Slice(int First,int Last,int ACount,int BCount,double A,double B);
  internal static Slice[] Intervals(ReportPair pair){
   var a=pair.A;var b=pair.B;
   var both=a.Hits.Concat(b.Hits).ToArray();
   int start=Math.Min(0,both.Select(x=>x.Frame).DefaultIfEmpty(0).Min());
   int last=Math.Max(both.Select(x=>x.Frame).DefaultIfEmpty(0).Max(),(int)Math.Ceiling(Math.Max(a.Seconds,b.Seconds)*60)-1);
   if(start< -36000||last>360000)throw new InvalidDataException("帧号超出可复盘范围。");
   int frames=last-start+1;
   int width=Math.Max(1,(frames+1799)/1800)*60;
   var rows=new Slice[(frames+width-1)/width];
   for(int i=0;i<rows.Length;i++)rows[i]=new(start+i*width,Math.Min(last,start+(i+1)*width-1),0,0,0,0);
   foreach(var h in a.Hits){
    ref var r=ref rows[(h.Frame-start)/width];r=r with{ACount=r.ACount+1,A=r.A+h.Damage};
   }
   foreach(var h in b.Hits){
    ref var r=ref rows[(h.Frame-start)/width];r=r with{BCount=r.BCount+1,B=r.B+h.Damage};
   }
   return rows;
  }
  void Buckets(ReportPair pair){
   var bins=Intervals(pair);
   int width=bins[0].Last-bins[0].First+1;
   string Range(Slice x)=>Frame(x.First)+" – "+Frame(x.Last);
   var peak=bins.Max(x=>Math.Max(x.A,x.B));
   Section("time","出伤分布",$"每 {width} 帧合并为一区间，首尾两帧均计入。纵轴为区间总伤害，最后一段可能较短。");
   if(peak>0){
    Add("<div class=legend><span><i class=bef></i>基准</span><span><i class=aft></i>当前</span><span>最高区间　"+Num(peak)+"</span></div>");
    Add("<div class=spark role=img aria-label=\"按时间对照两组伤害，详细数据在下表\">");
    string Bar(double value,string style)=>"<i class="+style+" style=\"height:"+Num(Math.Max(0,100*value/peak),"0.###")+"%\"></i>";
    foreach(var x in bins)
     Add("<div title=\""+Range(x)+"　基准 "+Num(x.A)+"　当前 "+Num(x.B)+"\">"+Bar(x.A,"bef")+Bar(x.B,"aft")+"</div>");
    Add("</div><div class=axis><span>"+Frame(bins[0].First)+"</span><span>"+Frame(bins[^1].Last)+"</span></div>");
    var change=bins.MaxBy(x=>Math.Abs(x.B-x.A));
    if(Math.Abs(change.B-change.A)>.000001)
     Note($"两边差别最大的区间　{Range(change)}　{Num(change.A)} → {Num(change.B)}　变化 {Signed(change.B-change.A)}");
   }else Note("两侧均未记录到正伤害。");
   BeginTable("区间伤害","帧区间","命中","基准伤害","当前伤害","变化");
   foreach(var r in bins)
    Tr("",Range(r),r.ACount+" → "+r.BCount,Num(r.A),Num(r.B),Number(r.B-r.A));
   EndTable();End();
  }
  const string ChartStyle="""
.spark{height:158px;display:flex;gap:5px;align-items:flex-end;border-bottom:1px solid var(--hair);margin:10px 0 4px;background:linear-gradient(#f8fafb,#f8fafb) 0 50%/100% 1px no-repeat}
.spark div{flex:1;height:100%;display:flex;align-items:flex-end;justify-content:center;gap:1px}
.spark i{display:block;flex:1;max-width:31px;border-radius:3px 3px 0 0}
.bef{background:#8aa3bf}.aft{background:#06907b}
.legend{display:flex;gap:20px;color:var(--muted);font-size:13px;flex-wrap:wrap;align-items:center}
.legend i{display:inline-block;width:11px;height:11px;border-radius:3px;margin-right:6px}
.axis{font-size:12px;display:flex;justify-content:space-between;margin-bottom:12px;color:var(--muted)}
.names tbody th{white-space:normal;overflow-wrap:anywhere;max-width:370px}
@media screen and (max-width:720px){.spark{gap:1px;height:112px}.spark i{border-radius:0}.legend{gap:10px}.names tbody th{max-width:none}}
@media print{.spark{height:110px}.spark,.legend{break-inside:avoid}.legend{break-after:avoid}.spark{break-after:avoid}}
""";
 }
}
