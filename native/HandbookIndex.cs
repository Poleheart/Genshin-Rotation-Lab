using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;

namespace Rotation;

sealed record GuideRow(string Label,string Body,string Key="",string Side="");
sealed record GuidePage(string Id,string Title,string Kind,string Summary,string Keywords="",string Origin="随应用提供"){
  public List<GuideRow> Rows {get;init;}=[];
  public string[] Related {get;init;}=[];
  public List<string> Files {get;init;}=[];
  public bool Legacy {get;init;}
  public string Reference {get;init;}
  public GuidePage Add(string title,string text,string key="",string side=""){
    if(!string.IsNullOrWhiteSpace(text))Rows.Add(new(title,text.Trim(),key,side));
    return this;
  }
}
sealed record GuideHit(GuidePage Page,string Excerpt,int Score,string Key="");
sealed record GuideFocus(string Id="",string Key="",string Title="",GuidePage Live=null);

// A private index of shipped content. Context pages for open graphs never enter
// this index, never update search history, and cannot replace a built-in article.
sealed partial class HandbookIndex {
  sealed record Entry(GuidePage Page,string Name,string Alias,string Words,string Short);
  internal readonly FrozenDictionary<string,GuidePage> ById;
  internal readonly GuidePage[] Pages;
  readonly Entry[] entries;
  readonly FrozenDictionary<string,int[]> grams;
  static readonly Encoding Chinese=CodePagesEncodingProvider.Instance.GetEncoding(936);
  static readonly int[] thresholds=[-20319,-20284,-19776,-19219,-18711,-18527,-18240,-17923,-17418,-16475,-16213,-15641,-15166,-14923,-14915,-14631,-14150,-14091,-13319,-12839,-12557,-11848,-11056];
  static string Initials(string name){
    if(Chinese==null)return "";
    var str=new StringBuilder();
    Span<byte> bytes=stackalloc byte[4];
    foreach(var ch in name){
      if(ch<128){if(char.IsAsciiLetterOrDigit(ch))str.Append(char.ToLowerInvariant(ch));continue;}
      if(ch<'一'||ch>'龥'||Chinese.GetBytes([ch],bytes)!=2)continue;
      int code=(bytes[0]<<8)+bytes[1]-65536;
      if(code< -20319||code> -10247)continue;
      int rank=Array.BinarySearch(thresholds,code);
      if(rank<0)rank=~rank-1;
      if(rank>=0)str.Append("abcdefghjklmnopqrstwxyz"[rank]);
    }
    return str.ToString();
  }
  internal static string Plain(string s){
    if(string.IsNullOrEmpty(s))return "";
    // .Normalize rejects incomplete input (including a transient IME surrogate).
    try{s=s.Normalize(NormalizationForm.FormKC);}catch(ArgumentException){}
    var b=new StringBuilder(s.Length);
    foreach(char ch in s)if(char.IsLetterOrDigit(ch))b.Append(char.ToLowerInvariant(ch));
    return b.ToString();
  }
  static IEnumerable<string> Pairs(string s){
    if(s.Length==1){yield return s;yield break;}
    for(int i=0;i<s.Length-1;i++)yield return s.Substring(i,2);
  }
  internal HandbookIndex(IEnumerable<GuidePage> pages):this(pages,null){}
  HandbookIndex(IEnumerable<GuidePage> pages,Package cache){
    var old=cache?.Entries??[];
    var postings=new Dictionary<string,List<int>>(StringComparer.Ordinal);
    if(cache!=null)foreach(var (key,list) in cache.Terms)postings[key]=[..list];
    var added=pages.Select((p,i)=>{
      var name=Plain(p.Title);var alias=Plain(p.Keywords+" "+p.Id);var shortName=Initials(p.Title);
      var text=Plain(string.Join(' ',p.Rows.Select(x=>x.Label+" "+x.Key+" "+x.Body)));
      var words=name+alias+shortName+Plain(p.Kind+p.Summary)+text;
      foreach(var token in Pairs(words).Distinct(StringComparer.Ordinal)){
        if(!postings.TryGetValue(token,out var ids))postings[token]=ids=[];
        ids.Add(i+old.Length);
      }
      return new Entry(p,name,alias,words,shortName);
    }).ToArray();
    entries=[..old,..added];
    Pages=entries.Select(x=>x.Page).ToArray();
    if(Pages.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=Pages.Length)throw new InvalidDataException("手册条目编号重复。");
    ById=Pages.ToFrozenDictionary(x=>x.Id,StringComparer.Ordinal);
    grams=postings.ToFrozenDictionary(k=>k.Key,k=>k.Value.ToArray(),StringComparer.Ordinal);
  }
  static int Single(Entry e,string key){
    if(e.Name==key)return 970;
    if(e.Short==key&&key.Length>1)return 910;
    if(e.Name.StartsWith(key,StringComparison.Ordinal))return 735;
    if(e.Name.Contains(key,StringComparison.Ordinal))return 670;
    if(e.Alias.Contains(key,StringComparison.Ordinal))return 515;
    if(e.Short.StartsWith(key,StringComparison.Ordinal)&&key.Length>1)return 285;
    return e.Words.Contains(key,StringComparison.Ordinal)?110:0;
  }
  static string Snippet(GuidePage p,string[] terms,out string key){
    key="";
    if(terms.Length==0)return p.Summary;
    var part=p.Rows.FirstOrDefault(r=>terms.Any(t=>Plain(r.Label+r.Key).Contains(t,StringComparison.Ordinal)));
    if(part==null&&terms.Any(t=>Plain(p.Title+p.Keywords+p.Summary).Contains(t,StringComparison.Ordinal)))return p.Summary;
    part??=p.Rows.FirstOrDefault(r=>terms.Any(t=>Plain(r.Body).Contains(t,StringComparison.Ordinal)));
    if(part==null)return p.Summary;
    key=part.Key;
    return (part.Label.Length>0?part.Label+" · ":"")+part.Body.Replace('\n',' ');
  }
  internal List<GuideHit> Search(string query,string kind=null,string context=null,int limit=120,
        IReadOnlySet<string> within=null,CancellationToken token=default){
    query=(query??"").Trim();
    if(query.Length>128)query=query[..128];
    if(query.StartsWith("manual://",StringComparison.OrdinalIgnoreCase))query=query[9..].Split('#')[0];
    var exact=Plain(query);
    var terms=query.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Select(Plain).Where(x=>x.Length>0).Distinct().Take(10).ToArray();
    int[] subset=null;
    foreach(var term in terms.Where(s=>s.Length>=2))foreach(var pair in Pairs(term)){
      if(!grams.TryGetValue(pair,out var ids))return [];
      if(subset==null||ids.Length<subset.Length)subset=ids;
    }
    var found=new List<(int Id,int Score)>();
    foreach(int i in subset??(IEnumerable<int>)Enumerable.Range(0,entries.Length)){
      token.ThrowIfCancellationRequested();
      var e=entries[i];var p=e.Page;
      if(!string.IsNullOrEmpty(kind)&&p.Kind!=kind||within!=null&&!within.Contains(p.Id))continue;
      int score=0;
      if(terms.Length>0){
        foreach(string term in terms){
          var n=Single(e,term);
          if(n==0){score=0;break;}score+=n;
        }
        if(score==0)continue;
        if(e.Name==exact||string.Equals(p.Id,query,StringComparison.OrdinalIgnoreCase))score+=2400;
        if(terms.Length>1&&e.Words.Contains(exact,StringComparison.Ordinal))score+=230;
        if(Plain(p.Id.Split('/').Last())==exact)score+=1250;
        if(context==p.Id)score+=180;
        if(p.Legacy&&!query.Contains("旧版"))score-=30;
        if(p.Kind is "常见问题" or "快捷键"){
          score+=74;
          if(p.Keywords.Split(' ',StringSplitOptions.RemoveEmptyEntries).Any(key=>Plain(key)==exact))score+=330;
        }
        if(p.Kind=="节点"||p.Kind=="快捷键")score+=20;
      }
      found.Add((i,score));
    }
    return found.OrderByDescending(x=>x.Score).ThenBy(x=>x.Id).Take(limit).Select(x=>{
      var p=entries[x.Id].Page;
      return new GuideHit(p,Snippet(p,terms,out var key),x.Score,key);
    }).ToList();
  }
  internal IEnumerable<GuidePage> Suggest(string q){
    string word=Plain(q);
    return entries.Select(e=>(e.Page,Common:e.Name.Distinct().Count(word.Contains)))
      .Where(x=>x.Common>0).OrderByDescending(x=>x.Common).Take(5).Select(x=>x.Page);
  }
}

static partial class Handbook {
  internal const string Edition="H1";
  internal static string BuildName(){
    string path=Path.Combine(Root,"RELEASE.json");
    try{
      if(File.Exists(path)){
        using var file=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
        string id=file.RootElement.GetProperty("commit").GetString();
        if(id!=null&&id.Length>=8)return "发行版  "+id[..8];
      }
    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or KeyNotFoundException or InvalidOperationException or JsonException){}
    return "本地构建";
  }
  internal static HandbookIndex Create(J catalog,IEnumerable<GuidePage> commands=null){
    var pages=Essentials().Concat(NodeCards()).Concat(CatalogCards(catalog)).Concat(Diagnostics()).Concat(commands??[]).Concat(Notes()).ToList();
    return new(pages);
  }
  // Each pair links the same exercise on desktop and on touch. Keys are the
  // stable section numbers, not positions in the current Markdown file.
  static readonly (int Desktop,int Mobile)[] PairedGuides=[
    (0,0),(1,7),(2,7),(3,8),(4,18),(5,16),(7,14),(8,9),(9,10),(10,11),(11,12),(12,13)
  ];
  static IEnumerable<string> OtherDevice(string topic,int page){
    foreach(var (desktop,mobile) in PairedGuides){
      if(topic=="敌人行动"&&desktop==page)yield return "doc/安卓触控版/"+mobile;
      if(topic=="安卓触控版"&&mobile==page)yield return "doc/敌人行动/"+desktop;
    }
    if(topic=="练度库与背包"&&page==0)yield return "doc/安卓触控版/21";
    if(topic=="安卓触控版"&&page==21)yield return "doc/练度库与背包/0";
    if(topic=="安卓触控版"&&page!=0)yield return "doc/安卓触控版/0";
  }
  // Markdown is compiled into this assembly. We only render neutral text,
  // omitting link destinations and image references from the search strings.
  internal static IEnumerable<GuidePage> Notes(){
    var asm=typeof(Handbook).Assembly;
    using var map=asm.GetManifestResourceStream("Rotation.HandbookSections.json")!;
    var ids=JsonSerializer.Deserialize<Dictionary<string,string[]>>(map);
    foreach(string fn in asm.GetManifestResourceNames().Where(f=>f.StartsWith("Rotation.Manual.",StringComparison.Ordinal)).Order(StringComparer.Ordinal)){
      string topic=fn["Rotation.Manual.".Length..^3];
      using var reader=new StreamReader(asm.GetManifestResourceStream(fn)!);
      var lines=reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n');
      string header=topic;var section=new StringBuilder();
      var titles=ids.GetValueOrDefault(topic)??[];
      GuidePage Finish(){
        int position=Array.IndexOf(titles,header);
        // Never reuse another section's link in a local build with an
        // unsynchronized index. The release test requires registered IDs.
        string id="doc/"+topic+"/"+(position>=0?position.ToString(CultureInfo.InvariantCulture):"draft-"+header);
        var body=section.ToString().Trim();
        string shortLine=body.Split('\n').FirstOrDefault(x=>x.Trim().Length>5)??topic;
        if(shortLine.Length>105)shortLine=shortLine[..104]+"…";
        var title=topic=="安卓触控版"&&position!=0?"安卓 · "+header:header;
        var page=new GuidePage(id,title,"操作指南",shortLine,topic,"使用文档  /  "+topic){
          Related=OtherDevice(topic,position).ToArray()
        };
        foreach(string p in body.Split("\n\n",StringSplitOptions.RemoveEmptyEntries))page.Add("",p.Trim());
        section.Clear();return page;
      }
      foreach(var raw in lines){
        if(raw.StartsWith("# ")||raw.StartsWith("[文档目录]")||raw.StartsWith("[项目首页]")||raw.Trim().StartsWith("!["))continue;
        if(raw.Trim() is "<p>" or "</p>"||raw.TrimStart().StartsWith("<img ",StringComparison.OrdinalIgnoreCase))continue;
        if(raw.StartsWith("## ")){
          if(section.ToString().Trim().Length>3)yield return Finish();
          header=raw[3..].Trim();section.Clear();continue;
        }
        if(raw.TrimStart().StartsWith("```")||Regex.IsMatch(raw,@"^\|[\s|:\-]+\|$"))continue;
        var text=Regex.Replace(raw,@"\[([^\]]+)\]\([^)]*\)","$1").Replace("**","").Replace("`","").Trim();
        if(text.StartsWith("### "))text=text[4..];
        if(text.StartsWith("- "))text="•  "+text[2..];
        if(text.StartsWith('|'))text=text.Trim('|').Replace("|","   ·   ");
        section.AppendLine(text);
      }
      if(section.ToString().Trim().Length>3)yield return Finish();
    }
  }
}
