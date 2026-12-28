namespace Rotation;

// Pane preferences live with the workspace, never in the combat plan. A null
// selection creates the initial energy comparison. An empty list stays empty.
sealed class CurveSettings {
  public List<CurvePin> Lines {get; set;}
  public string Page {get; set;}="role";
  public string Scale {get; set;}="units";
  public bool Seconds {get; set;}=true;
  public bool Collapsed {get; set;}
  public double Width {get; set;}=370;
  public double Legend {get; set;}=144;
  public CurveSettings Clone(){
    var x=(CurveSettings)MemberwiseClone();
    x.Lines=Lines?.ToList();
    return x;
  }
}
sealed record CurvePin(string Id,string Caption,string Color,bool Hidden=false);

// UI choices for a moving or fixed-start query. An empty window uses the same
// first / last sentinel (end + 1) as an optimizer objective.
sealed record StrikeQuery(int Actor,int Target,string Filter,bool Contact,int Window,int Start,int Index,string Op){
  internal static readonly int[] Columns=[6,10,11,12,13];
  internal static readonly string[] Measures=["伤害","倍率","固定伤害","基础伤害加成","擢升"];
  internal static readonly Dictionary<string,string> Operations=new(){
    ["sum"]="合计",["avg"]="每击平均",["peak"]="单次最高",["count"]="命中次数",
    ["crit"]="暴击次数",["first"]="首次帧",["last"]="末次帧"
  };
  internal string Key()=>"hit:"+JsonSerializer.Serialize(this);
  internal string Clock=>Contact?"命中":"结算";
  internal string Range=>(Start>0?"从 F"+Start+" ":"")+(Window==1?"当帧":Window>0?"近 "+Window+" 帧":"累计");
  internal string Source=>Target>0?"目标 "+Target:"全部敌人";
  internal string Summary=>Clock+" · "+Range+" · "+Source+(Filter.Length>0?" · "+Filter:"");
  internal CurveItem Describe(){
    string item=Measures[Array.IndexOf(Columns,Index)],op=Operations[Op];
    bool numeric=Op is "sum" or "peak" or "avg";
    return new(){Id=Key(),Area="hit",Name=numeric?item+" · "+op:op,Group=numeric?item:"命中记录",Kind="query",
      Unit=numeric?Index switch{6 or 11=>"伤害",10=>"倍率",_=>"比例"}:Op is "first" or "last"?"帧":"次",
      Who=Actor,Query=this,Hint=Summary+(Op is "first" or "last"?" · 区间内无命中时取区间末帧 + 1":"")};
  }
  internal bool Valid(CurveBook b)=>Actor>=-1&&Actor<b.Names.Length&&Target>=0&&Target<=b.Targets&&
    Window>=0&&Window<=MaxPlanFrames&&Start>=0&&Start<=b.End&&Filter!=null&&Columns.Contains(Index)&&Operations.ContainsKey(Op);
  internal double[] Evaluate(CurveBook b){
    int Time(Strike h)=>Contact?h.Contact:h.Frame;
    bool Match(Strike h)=>(Actor<0||Actor==h.Actor)&&(Target==0||Target==h.Slot)&&
      (Filter.Length==0||h.Labels.Any(x=>x.Contains(Filter,StringComparison.Ordinal)));
    var hits=b.Hits.Where(Match).OrderBy(Time).ToArray();
    var values=new double[b.End+1];
    var peaks=new int[hits.Length];int head=0,tail=0,left=0,right=0,crits=0;
    double total=0;
    // Each hit enters and leaves the queue at most once, even for a 600s trace.
    for(int f=0;f<values.Length;f++){
      int from=Window>0?Math.Max(Start,f-Window+1):Start;
      if(f<Start){values[f]=double.NaN;continue;}
      while(right<hits.Length&&Time(hits[right])<=f){
        var h=hits[right];double v=h.Value(Index);
        total+=v;if(h.Crit)crits++;
        while(head<tail&&hits[peaks[tail-1]].Value(Index)<=v)tail--;
        peaks[tail++]=right++;
      }
      while(left<right&&Time(hits[left])<from){
        var h=hits[left++];total-=h.Value(Index);if(h.Crit)crits--;
      }
      while(head<tail&&peaks[head]<left)head++;
      int n=right-left;
      if(n==0)total=0;
      values[f]=Op switch{
        "sum"=>total,"count"=>n,"crit"=>crits,"avg"=>n>0?total/n:0,
        "peak"=>n>0?Math.Max(0,hits[peaks[head]].Value(Index)):0,
        "first"=>n>0?Time(hits[left]):f+1,"last"=>n>0?Time(hits[right-1]):f+1,
        _=>double.NaN
      };
    }
    return values;
  }
}
sealed record Strike(int Frame,int Contact,int Actor,int Slot,bool Crit,double[] Fields,string[] Labels){
  internal double Value(int index)=>Fields[index==6?0:index-9];
  internal static Strike Read(J x){
    var h=x["row"];
    return new(h[0].I(),x["contact"].I(),h[1].I(),x["slot"].I(),h[4].Yes(),
      StrikeQuery.Columns.Select(k=>h[k].D()).ToArray(),[h[14].Str(),h[15].Str(),h[16].Str(),h[2].Str()]);
  }
}
sealed class CurveItem {
  public string Id{get;init;}
  public string Area{get;init;}
  public string Name{get;init;}
  public string Hint{get;init;}="";
  public string Group{get;init;}
  public string Unit{get;init;}="";
  public int Who{get;init;}=-1;
  public string Kind{get;init;}
  public int Span{get;init;}
  public double[] Data{get;init;}=[];
  internal StrikeQuery Query;
  internal string Caption,Search;
  internal bool Reference=>Kind=="flat";
  internal bool Pulse=>Kind=="pulse"||Id=="x:[\"damage\"]"||Id.EndsWith(",\"damage\"]",StringComparison.Ordinal)||Query is {Window:1,Op:"sum" or "count" or "crit" or "peak"};
  internal string Note=>Kind switch{
    "flat"=>"全程统计 · 虚线为参考值",
    "bucket"=>"多样本统计 · 每 "+Span+" 帧一个区间",
    "pulse"=>"战斗记录 · 无记录帧为 0",
    _=>Query!=null?"逐击统计":"时间轴样本"
  };
  internal string Description=>Caption+(Unit.Length>0?"  ("+Unit+")":"")+"\n"+Note+
    (Hint.Length>0?"\n"+Hint:"")+(Query==null?"\n"+Id:"");
  internal double[] Expand(CurveBook b){
    if(Query!=null)return Query.Evaluate(b);
    var x=new double[b.End+1];
    var a=Data;
    if(a.Length==0)return x;
    if(Reference){Array.Fill(x,a[0]);return x;}
    if(Kind=="bucket"){
      for(int f=0;f<x.Length;f++)x[f]=a[Math.Min(f/Span,a.Length-1)];
      return x;
    }
    int w=Kind=="ramp"?3:2;
    for(int j=0;j<a.Length;j+=w){
      int f=(int)a[j];
      if(Kind=="pulse"){x[f]=a[j+1];continue;}
      int end=j+w<a.Length?(int)a[j+w]:x.Length;
      if(w==2||a[j+2]==0)Array.Fill(x,a[j+1],f,end-f);
      else for(int k=f;k<end;k++)x[k]=a[j+1]+(k-f)*a[j+2];
    }
    return x;
  }
}
sealed class CurveBook {
  static readonly JsonSerializerOptions Format=new(JsonSerializerDefaults.Web);
  internal readonly CurveItem[] Items;
  internal readonly Dictionary<string,CurveItem> ById;
  internal readonly Strike[] Hits;
  internal readonly string[] Names,Colors;
  internal readonly int End,Targets,Samples;
  internal CurveBook(J result,string[] names,string[] colors,J plan){
    Names=names;Colors=colors.Select(PreferenceTheme.BaseColor).ToArray();End=result["frames"].AsArray().Count-1;
    Samples=result["iterations"].I(1);
    var series=result["series"];
    Items=series?["items"]?.Deserialize<CurveItem[]>(Format)??[];
    Hits=series?["strikes"]?.AsArray().Select(Strike.Read).ToArray()??[];
    Targets=Math.Max(series?["targets"].I(plan?["targets"].I(1)??1)??1,Hits.Select(h=>h.Slot).DefaultIfEmpty(0).Max());
    ById=Items.ToDictionary(t=>t.Id);
    foreach(var t in Items)Describe(t);
    // Translated labels are not IDs. Disambiguate equal captions without
    // changing saved keys or relying on the localized text for lookup.
    foreach(var duplicate in Items.GroupBy(x=>x.Caption).Where(g=>g.Count()>1)){
      int n=0;
      foreach(var t in duplicate){t.Caption+=" · "+(++n);t.Search+=" "+t.Caption;}
    }
  }
  internal string Owner(int who)=>who>=0&&who<Names.Length?Names[who]:"全队";
  internal void Describe(CurveItem t){
    string owner=t.Who>=0?Owner(t.Who)+" · ":"";
    var name=t.Name;
    t.Caption=t.Area switch{
      "team"=>"全队 · "+(t.Group.StartsWith("护盾 ")||t.Group.StartsWith("星烁反应 ")?t.Group+" · ":"")+name,
      "role"=>owner+(t.Group.StartsWith("效果")?name+" · "+t.Group[2..]:name),
      "hit"=>Owner(t.Who)+" · "+name+" · "+t.Query.Summary,
      "stats"=>"统计 · "+owner+(t.Group=="全程统计"||name.StartsWith(t.Group)?"":t.Group+" · ")+name,
      _=>owner+t.Group+" · "+name
    };
    string aliases=t.Name switch{
      "生命值"=>"HP 血量","元素能量"=>"能量 回能","攻击力"=>"ATK","防御力"=>"DEF",
      "元素精通"=>"EM","元素充能效率"=>"ER","暴击率"=>"CR","暴击伤害"=>"CD 暴伤",
      "元素战技冷却"=>"E CD","元素爆发冷却"=>"Q CD","累计伤害"=>"总伤害","近 1 秒伤害"=>"DPS 秒伤",
      "当帧伤害"=>"单帧伤害 出伤","在场"=>"前台","元素战技可用次数"=>"E 次数",
      _=>t.Group.StartsWith("效果")?"Buff 状态":""
    };
    t.Search=string.Join(' ',t.Caption,t.Group,t.Hint,t.Unit,t.Id,aliases);
  }
  internal CurveItem Find(string id){
    if(ById.TryGetValue(id,out var t))return t;
    if(!id.StartsWith("hit:",StringComparison.Ordinal))return null;
    try{
      var q=JsonSerializer.Deserialize<StrikeQuery>(id[4..]);
      if(q!=null&&q.Valid(this)){
        t=q.Describe();Describe(t);return t;
      }
    }catch(JsonException){}
    return null;
  }
}
sealed class CurveLine {
  internal readonly CurveItem Item;
  internal readonly double[] Values;
  internal CurvePin Pin;
  internal string Id=>Pin.Id;
  internal string Color=>Pin.Color;
  internal string Ink=>reactionInk??(Item?.Reference==true&&Preferences.Current.Changed("battle.curve")?"@battle.curve":Color);
  readonly string reactionInk;
  internal bool Visible=>!Pin.Hidden&&Item!=null;
  internal string Name=>Item?.Caption??Pin.Caption;
  internal double Min,Max,Mean;
  internal int Peak;
  internal CurveLine(CurveBook book,CurveItem item,CurvePin pin,double[] frozen=null,bool colorByReaction=true){
    Item=item;Pin=pin;reactionInk=colorByReaction?BattleColors.ForSeries(item?.Caption):null;
    Values=frozen??item?.Expand(book);
  }
  internal void Summarize(int first,int last){
    Min=double.PositiveInfinity;Max=double.NegativeInfinity;Mean=0;Peak=-1;
    if(Values==null)return;
    int n=0;
    for(int i=first;i<=last;i++){
      var x=Values[i];if(!double.IsFinite(x))continue;
      Min=Math.Min(x,Min);if(x>Max){Max=x;Peak=i;}
      Mean+=x;n++;
    }
    if(n>0)Mean/=n;
    else Min=Max=Mean=double.NaN;
  }
  internal static string Number(double n)=>!double.IsFinite(n)?"—":
    Math.Abs(n)>=1e9||n!=0&&Math.Abs(n)<.001?n.ToString("0.###E+0"):n.ToString("#,##0.###");
}
static class CurveCsv {
  static string Quote(string name){
    // A node or imported character can have an arbitrary display name.
    if(name.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')name="'"+name;
    return "\""+name.Replace("\"","\"\"")+"\"";
  }
  internal static void Write(TextWriter dest,IEnumerable<CurveLine> curves,int first,int last){
    var used=new HashSet<string>();
    var lines=curves.Where(l=>l.Visible).ToArray();
    dest.Write("帧,时间 (秒)");
    foreach(var line in lines){
      string s=line.Name+(line.Item.Unit.Length>0?" ("+line.Item.Unit+")":"");
      string label=s;
      for(int i=2;!used.Add(label);i++)label=s+" ["+i+"]";
      dest.Write(","+Quote(label));
    }
    dest.WriteLine();
    for(int f=first;f<=last;f++){
      dest.Write(f);dest.Write(',');dest.Write((f/60d).ToString("R",CultureInfo.InvariantCulture));
      foreach(var line in lines){
        dest.Write(',');var v=line.Values[f];
        if(double.IsFinite(v))dest.Write(v.ToString("R",CultureInfo.InvariantCulture));
      }
      dest.WriteLine();
    }
  }
}
