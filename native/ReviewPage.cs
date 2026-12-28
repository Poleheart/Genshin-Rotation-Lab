namespace Rotation;

partial class MainWin {
 // Reports are freshly rendered from numeric observations. Do not serialize
 // input nodes, action commands, character names, paths or editor contents.
 internal sealed partial class ReviewPage {
  static readonly CultureInfo Format=CultureInfo.InvariantCulture;
  readonly StringBuilder body=new();
  readonly List<(string Key,string Title)> tabs=[];
  readonly string kind;
  string extraCss="";
  ReviewPage(string report){kind=report;}
  static string H(string value)=>System.Net.WebUtility.HtmlEncode(value??"");
  static string Num(double n,string pattern="#,##0.#")=>double.IsFinite(n)?n.ToString(pattern,Format):"—";
  static string Signed(double n)=>Num(n,"+#,##0.#;-#,##0.#;0");
  static string Delta(double a,double b)=>a>0?Num(100*(b-a)/a,"+0.00;-0.00;0.00")+"%":b>0?"新增":"—";
  static string Tone(double n)=>n>1e-6?"up":n< -1e-6?"down":"neutral";
  static string Frame(int n)=>n<0?"—":"F"+n;
  static string Span(string word,string style)=>"<span class=\""+style+"\">"+H(word)+"</span>";
  static string Number(double val)=>Span(Signed(val),Tone(val));
  static string Percent(double a,double b)=>Span(Delta(a,b),Tone(b-a));
  static string Link(string id,string caption)=>"<a href=\"#"+id+"\">"+H(caption)+"</a>";
  void Add(string markup)=>body.Append(markup);
  void Intro(string title,string lead,string meta){
   Add("<header><div class=eyebrow>"+H(meta)+"</div><h1>"+H(title)+"</h1><p>"+H(lead)+"</p></header>");
  }
  void Stats(params (string Name,string Value,string Help,string Tone)[] facts){
   Add("<div class=stats>");
   foreach(var (name,value,help,tone) in facts)
    Add("<div><small>"+H(name)+"</small><strong class=\""+tone+"\">"+H(value)+"</strong><small>"+H(help)+"</small></div>");
   Add("</div>");
  }
  void Section(string id,string label,string description=""){
   tabs.Add((id,label));
   Add($"<section id=\"{id}\"><h2><i>{tabs.Count:00}</i>{H(label)}</h2>");
   if(description!="")Note(description);
  }
  void End()=>Add("</section>");
  void Note(string text,string style="note")=>Add("<p class=\""+style+"\">"+H(text)+"</p>");
  string[] headers=[];
  void BeginTable(string name,params string[] heads){
   headers=heads;
   Add("<div class=scroller role=region tabindex=0 aria-label=\""+H(name)+"\"><table><thead><tr>");
   foreach(var h in heads)Add("<th scope=col>"+H(h)+"</th>");
   Add("</tr></thead><tbody>");
  }
  void Tr(string style,params string[] cells){
   Add("<tr class=\""+style+"\"><th scope=row>"+cells[0]+"</th>");
   for(int i=1;i<cells.Length;i++)Add("<td data-col=\""+H(headers[i])+"\">"+cells[i]+"</td>");
   Add("</tr>");
  }
  void EndTable()=>Add("</tbody></table></div>");
  string Finish(){
   string nav=string.Join("",tabs.Select(t=>Link(t.Key,t.Title)));
   string page=$"""
<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<meta name="referrer" content="no-referrer">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>原神战斗模拟 · {H(kind)}</title><style>{Css}{extraCss}</style></head>
<body id="top"><main>
<div class="mast"><b><i aria-hidden="true"></i>原神战斗模拟</b><span>{H(kind)}　/　离线复盘</span></div>
<nav aria-label="转到章节">{nav}</nav>
{body}
<footer><span>由粉丝制作　·　模拟仅供比较　·　每秒 60 帧</span><a href="#top">返回顶部 ↑</a></footer>
</main></body></html>
""";
   if(Encoding.UTF8.GetByteCount(page)>4*1024*1024)throw new InvalidDataException("报告超过 4 MB，请缩小复测范围。");
   return page;
  }

  const string Css="""
:root{color-scheme:light;--ink:#133044;--muted:#516675;--hair:#d9e3e8;--green:#076a5c;--orange:#994407;--soft:#f2f6f8;--ice:#e2f6f1}
*{box-sizing:border-box}body{margin:0;color:var(--ink);background:#f1f5f6;font:15px/1.65 "Segoe UI","Microsoft YaHei UI","PingFang SC",sans-serif;font-variant-numeric:tabular-nums}
main{width:calc(100% - 72px);max-width:1120px;margin:0 auto;padding:30px 0 22px}
.mast,footer,nav{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap;font-size:14px;color:var(--muted)}
.mast{padding:0 4px 18px}.mast b{display:flex;gap:12px;align-items:center;font-size:18px;color:var(--ink)}
.mast i{display:inline-block;background:#078475;width:6px;height:21px;margin:0 15px 0 2px;box-shadow:8px 4px #42b49c,16px -4px #07665c;transform:skew(-14deg)}
nav{justify-content:flex-start;gap:22px;border-top:1px solid var(--hair);padding:12px 4px}
a{color:var(--green);font-weight:600;text-decoration:none}a:hover,a:focus{text-decoration:underline;text-underline-offset:4px}
header,section,.stats{border:1px solid var(--hair);border-radius:16px;background:white;padding:24px 28px;margin-bottom:16px}
header{background:linear-gradient(106deg,#d5f4ea 0,#e6f4f6 74%,#dfeaf9 100%);border-color:#cae2df;margin-bottom:10px}
.eyebrow{color:#1d5e61;font-size:14px;font-weight:600}
h1,h2,h3,p{margin:0}h1{margin:7px 0 8px;font-size:clamp(23px,3vw,34px);letter-spacing:.2px;line-height:1.3}
h2{display:flex;align-items:center;font-size:21px;gap:10px;line-height:1.4}h2 i{font-size:13px;font-style:normal;background:var(--ice);color:var(--green);padding:3px 7px;border-radius:6px}
h3{margin:18px 0 8px;font-size:16px}section,.inset{scroll-margin-top:16px}
.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:16px;padding:20px 28px}.stats div+div{border-left:1px solid var(--hair);padding-left:20px}
strong{font-size:clamp(21px,2.3vw,28px);display:block;letter-spacing:-.3px;line-height:1.55}
small{display:block;color:var(--muted);font-size:13px}
p{overflow-wrap:anywhere}.note,.warning,.ok{color:var(--muted);margin:8px 0;font-size:14px}
.warning,.ok{padding:8px 12px;border-radius:8px}.warning{background:#fff3df}.ok{background:var(--ice)}
.up,.ok{color:var(--green)}.down,.warning{color:var(--orange)}.neutral{color:var(--muted)}.up,.down{font-weight:600}
.scroller{overflow-x:auto;margin-top:14px}table{border-spacing:0;border-collapse:collapse;width:100%;white-space:nowrap;font-size:14px}
td,th{padding:9px 12px;text-align:right;border-bottom:1px solid #e3eaee}
thead th{font-weight:500;color:var(--muted);background:var(--soft);font-size:13px}
th:first-child{text-align:left}tbody th{font-weight:500}tr:last-child>*{border:0}tr:hover>*{background:#f3fafb}
.highlight>*{background:var(--ice);font-weight:650;color:var(--green)}
.inset{border-top:1px solid var(--hair);padding:16px 0 10px;margin-top:14px}.inset h3{margin:2px 0 9px}.inset .scroller{margin-top:8px}
.lane{display:grid;grid-template-columns:65px 1fr 62px;gap:8px;align-items:center;margin:12px 0;font-size:13px}
.lane b{text-align:right}.track{background:#ecf1f3;position:relative;height:32px;border-radius:6px}
.track span{position:absolute;height:100%;white-space:nowrap;text-align:center;overflow:hidden;border-radius:4px;box-shadow:inset 0 0 0 1px #ffffff80;line-height:32px;font-size:13px;font-weight:500}
.track b{position:absolute;width:2px;height:38px;top:-3px;background:var(--ink)}.hit{background:#7bdbbf}.wait{background:#ffdb92}.manual{background:#bdb5f0}
.scale{display:flex;justify-content:space-between;gap:8px;margin:6px 70px 0;color:var(--muted);font-size:12px}
footer{padding:10px 4px}summary{cursor:pointer;color:var(--green);font-size:14px;font-weight:600}
details{margin:10px 0}details>div{margin-top:6px}
@media(max-width:815px){main{width:calc(100% - 28px);padding:15px 0}.stats{grid-template-columns:1fr 1fr;gap:12px}.stats div:nth-child(3){border:0;padding:0}section,header,.stats{padding:16px}.stats div+div{padding-left:10px}.mast{font-size:12px}.mast b{font-size:16px}h2{font-size:18px}.scroller{margin-right:-8px}td,th{padding:7px 9px}.lane{grid-template-columns:46px 1fr 44px;gap:5px}.scale{margin:4px 49px 0}nav{gap:12px}.note,.warning,.ok{font-size:13px}}
@media screen and (max-width:720px){
.scroller{margin:10px 0 0;overflow:visible}table,tbody{display:block}thead{position:absolute;clip:rect(0,0,0,0);overflow:hidden;width:1px;height:1px}
tbody tr{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));border:1px solid var(--hair);border-radius:9px;margin:0 0 9px;overflow:hidden}
td,tbody th{white-space:normal;overflow-wrap:anywhere;text-align:left;border:0;padding:5px 10px;line-height:1.45}
tbody th{grid-column:1/-1;background:var(--soft);font-size:14px;font-weight:650;padding:8px 10px}
td::before{content:attr(data-col);display:block;color:var(--muted);font-size:12px;font-weight:400}td:last-child:nth-child(even){grid-column:1/-1}
main{min-width:0}.track span{font-size:12px}.stats{gap:10px}h1{font-size:22px}
}
@page{size:A4 portrait;margin:12mm}
@media print{
*{-webkit-print-color-adjust:exact;print-color-adjust:exact}
body{background:white;font-size:12px;line-height:1.45}nav,footer a{display:none}main{width:100%;padding:0}
header,section,.stats{padding:10px 14px;margin-bottom:7px}.stats{grid-template-columns:repeat(4,1fr)}.stats div+div{padding-left:9px}
strong{font-size:20px}.mast{padding-bottom:8px}.eyebrow{font-size:12px}h1{font-size:23px}h2{font-size:16px}h3{font-size:13px;margin:10px 0 5px}
.scroller{overflow:visible;margin:7px 0 0}table,thead th{font-size:11px}td,th{padding:4px 6px}
header,.stats,h2,h3,.lane,tr,.inset,#base,#compare{break-inside:avoid}h2,h3,summary,.note,.legend,.scale{break-after:avoid}
.inset{padding:8px 0 5px;margin-top:7px}details>*{display:block!important}.note,.warning,.ok,small{font-size:11px;margin:4px 0}
.lane{margin:5px 0;height:23px;font-size:11px}.track{height:22px}.track span{font-size:11px;line-height:22px}.track b{height:26px;top:-2px}
.inset>.note:last-child{break-after:auto}.inset:nth-of-type(2n+3){break-before:page}a{color:inherit}footer{font-size:11px;padding-top:4px}
}
""";
 }
}
