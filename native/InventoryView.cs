namespace Rotation;

static class InventoryView {
 internal static readonly string[] Kinds=["characters","weapons","artifacts","materials"];
 internal static readonly string[] Labels=["角色","武器","圣遗物","材料"];
 public static string Label(string kind)=>kind switch{"characters"=>"角色","weapons"=>"武器","artifacts"=>"圣遗物","materials"=>"材料","history"=>"历史",_=>"全部"};
 public static string Qty(J value)=>value==null?"未知":value.Str();
 public static string Day(J t){
  var raw=t.Str();return raw.Length>=16?raw[..16].Replace('T',' '):raw.Length==0?"未提供":raw;
 }
 public static string Source(J file){
   var name=file["source"].Str();
   return name+(file["tool"]!=null?" "+file["tool"].Str():"")+"  ·  "+(file["format"].Str() switch{
    "good"=>name=="展柜"?"本机快照":"GOOD v"+file["version"],"mona"=>"莫娜 "+file["version"],"genmo"=>"原魔（无版本）","csv"=>"CSV v1","obtained"=>"获取日期",_=>""});
 }
 public static FrameworkElement Fit(FrameworkElement content,double width,double height){
  // 给窄分区保留可滚动的工作范围，同时给虚拟化表格明确的可用尺寸。
  var view=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Background=B(PanelBg)};
  void Resize(){
    content.Width=Math.Max(width,view.ViewportWidth);
    content.Height=Math.Max(height,view.ViewportHeight);
  }
  content.Width=width;content.Height=height;
  view.ScrollChanged+=(_,e)=>{if(e.OriginalSource==view&&(e.ViewportWidthChange!=0||e.ViewportHeightChange!=0))Resize();};
  view.Loaded+=(_,_)=>Resize();
  return view;
 }
 public static TextBox TextArea(double minHeight,bool readOnly=false){
   var b=Box();b.AcceptsReturn=true;b.TextWrapping=TextWrapping.Wrap;b.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   b.VerticalContentAlignment=VerticalAlignment.Top;b.MinHeight=minHeight;b.IsReadOnly=readOnly;b.IsReadOnlyCaretVisible=readOnly;
   b.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");b.FontSize=12;return b;
 }
 public static string State(string k)=>k switch{"reserved"=>"预留","expected"=>"预计","owned"=>"实有",_=>""};
}
partial class MainWin {
 string InventoryProfileText(InventoryProfile p)=>string.Join(" · ",new[]{p.Uid==""?"离线":"UID "+InventoryUid(p.Uid),p.Uid==""&&p.Name=="离线"?"":p.Name,p.Id[..5]}.Where(s=>s.Length>0));
 string InventoryOwner(string id)=>id switch{""=>"空闲","traveler"=>"旅行者",_=>people.ContainsKey(id)?Name(id):"待匹配"};
 string InventStat(string k,J v){
   var name=db["stats"][k].Str().Replace(" %","");
   var percent=k is not ("hp" or "atk" or "def" or "em");
   return name+" "+v.Str()+(percent?"%":"");
 }
 sealed class InventoryLine {
  public J Item{get;}
  public J Preview{get;}
  public J Sync{get;}
  public bool SyncedOnly{get;}
  public string Type{get;}
  public string Kind=>InventoryView.Label(Type);
  public string Name{get;}
  public string Id{get;}
  public string Value{get;}
  public int Rank{get;}
  public string Who{get;}
  public string Status{get;}
  public string Source{get;}
  public string SourceLabel=>Sync!=null&&!SyncedOnly?"背包 / 同步":Source switch{"Inventory_Kamera"=>"Kamera","Genshin Optimizer"=>"GO",_=>Source};
  public string Time{get;}
  public string Search{get;}
  public string Reason=>Preview?["reason"].Str()??"";
  public string Token=>Preview?["token"].Str()??"";
  static string ShortStat(string text)=>text.Replace("元素伤害加成","伤").Replace("物理伤害加成","物伤").Replace("元素充能效率","充能").Replace("元素精通","精通").Replace("暴击伤害","暴伤");
  public InventoryLine(MainWin win,J item,J preview=null,bool history=false,J sync=null,bool syncedOnly=false){
   Sync=sync;SyncedOnly=syncedOnly;
   Item=item;Preview=preview;
   Type=history?"history":item?["kind"].Str()??preview?["kind"].Str()??"";
   Id=item?["id"].Str()??preview?["target"].Str()??"";
   Time=InventoryView.Day(history?item["time"]:item?["updated"]);
   Source=history?item["sources"].Str():item?["source"].Str()??"";
   if(item==null){Name=preview?["path"].Str()??"";Value="—";Who="";Rank=-1;}
   else if(history){
    Name=item["operation"].Str();Rank=item["changed"].I();Value=$"{Rank} 处变化";Who=$"{item["review"].I()} 待复核";
   }else{
    Name=item["name"].Str()+(Type=="artifacts"?" · "+win.db["parts"][item["slot"].I()]:"");
    Who=Type switch{
      "characters"=>win.db["elements"][item["element"].Str()].Str()+"元素",
      "materials"=>InventoryView.State(item["state"].Str()),
      _=>item["location"]==null?"未提供":win.InventoryOwner(item["location"].Str())
    };
    Rank=Type=="materials"?item["count"].I(-1):item["level"].I();
    Value=Type switch{
      "characters"=>$"Lv.{Rank}  ·  {item["cons"]} 命",
      "weapons"=>$"Lv.{Rank}  ·  精 {item["refine"]}",
      "artifacts"=>$"{item["star"]}★ +{Rank}  "+ShortStat(win.InventStat(item["main"].Str(),item["value"])),
      "materials"=>InventoryView.Qty(item["count"]),_=>""
    };
   }
   Status=preview?["status"].Str()??(history?"批次":item?["missing"].Yes()==true?"未找到":
     item?["pinned"].Yes()==true?"禁借":item?["reserve"].Str().Length>0?"预留":item?["omit"].Yes()==true?"忽略":
     item?["usable"]?.Yes()==false?"仅存档":item?["lock"].Yes()==true?"已锁定":"—");
   Search=string.Join(" ",Kind,Name,Id,Value,Who,Source,Status,Time,item?["key"].Str(),item?["reserve"].Str(),item?["obtained"].Str(),Reason,
     item?["subs"] is Arr a?string.Join(" ",a.Select(x=>win.InventStat(x[0].Str(),x[1]))):"");
   if(Type=="characters"&&item!=null&&win.people.TryGetValue(item["key"].Str(),out var model)){
    var weapon=sync?["c"]?["weapon"].Str();
    Search+=string.Join(" ","",model["alias"],model["info"]?.At(1),win.db["types"][model["type"].Str()],
       weapon!=null?win.db["weapons"][weapon]?["name"]:null,sync?["source"],SourceLabel);
   }
  }
 }
 string InventoryDetail(J x){
  if(x==null)return "核对右侧原始字段后重新预检。";
  var detail=new StringBuilder();
  void Add(string name,string text)=>detail.AppendLine(name+"  "+text);
  var line=new InventoryLine(this,x);
  Add(line.Kind,line.Name);detail.AppendLine(line.Value);
  if(x["missing"].Yes())detail.AppendLine("已标记未找到，不纳入试配与预算。");
  switch(line.Type){
   case "artifacts":
    Add("主词条",InventStat(x["main"].Str(),x["value"]));
    Add("取值",x["derived"].Yes()?"依星级和等级表推导":"来自文件，已核对等级表");
    foreach(var (v,i) in x["subs"].AsArray().Select((v,i)=>(v,i))){
      var hint=x["rollCounts"]?.At(i) is Arr counts?"　含初始 "+string.Join(" 或 ",counts.Select(n=>n.Str()))+" 次":"";
      Add("·",InventStat(v[0].Str(),v[1])+hint);
    }
    foreach(var v in x["unactivated"].AsArray())Add("未激活，不计入",InventStat(v[0].Str(),v[1]));
    foreach(var v in x["initialValues"].AsArray())Add("初始",InventStat(v[0].Str(),v[1]));
    Add("可能的初始条数",string.Join(" 或 ",x["initial"].AsArray().Select(n=>n.Str())));
    if(x["totalRolls"]!=null)Add("含初始的总次数",x["totalRolls"].Str());
    if(x["units"].Str()=="ratio")detail.AppendLine("来源按比例记录，界面已换算为百分数。");
    if(!x["usable"].Yes())detail.AppendLine("引擎未收录此套装，仅作库存记录。");
    if(x["omit"].Yes())detail.AppendLine("来源已标记忽略，不参与试配。");
    if(x["elixirCrafted"].Yes())detail.AppendLine("祝圣之霜定制");
    if(x["astralMark"].Yes())detail.AppendLine("已星标");
    if(x["mark"]!=null)Add("原始标记",x["mark"].Str());
    break;
   case "weapons":
    Add("武器类型",db["types"][x["type"].Str()].Str()+"  ·  "+x["star"]+"★");
    Add("突破上限",x["cap"].Str());
    break;
   case "characters":
    Add("元素",line.Who);Add("突破上限",x["cap"].Str());
    Add("基础天赋",string.Join(" / ",x["talents"].AsArray().Select(n=>n.Str())));
    if(x["obtained"]!=null)Add("获取日期",x["obtained"].Str());
    detail.AppendLine(x["includesBonus"].Yes()?"已扣除命座天赋加成":"按基础天赋导入");
    break;
   case "materials":
    Add("类别",x["category"].Str());Add("性质",line.Who);Add("单位",x["unit"].Str());Add("道具编号",x["gameId"].Str());
    if(x["count"]==null)detail.AppendLine("库存未知，预算不作零库存处理。");
    break;
  }
  if(line.Type is "weapons" or "artifacts"){
    Add("装备者",line.Who);Add("游戏内锁定",x["lock"]==null?"未提供":x["lock"].Yes()?"是（可单独禁借）":"否");
    if(x["pinned"].Yes())detail.AppendLine("禁止拆借");
    if(x["reserve"].Str()!="")Add("队伍预留",x["reserve"].Str());
  }
  Add("来源",line.Source);Add("采样",InventoryView.Day(x["date"]));
  if(x["updated"]!=null)Add("上次变化",line.Time);
  if(line.Id!="")Add("本机实例",line.Id[..8]);
  return detail.ToString().Trim();
 }
}
