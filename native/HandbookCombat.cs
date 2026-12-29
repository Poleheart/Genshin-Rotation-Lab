namespace Rotation;

// Only the two hosts already present in the shipped bestiary may leave
// the reader. Live node text and third-party content are always plain text.
static partial class Handbook {
  internal static Uri WebReference(string text){
    if(!Uri.TryCreate(text,UriKind.Absolute,out var url)||url.Scheme!="https"||
        !url.IsDefaultPort||url.UserInfo.Length!=0||url.Host is not ("alioth.wiki" or "wiki.biligame.com"))return null;
    return url;
  }
  internal static string EnemyKey(J row)=>"enemy/"+row["rule"].Str()+"/"+row["name"].Str();
  static IEnumerable<GuidePage> EnemyCards(J data){
    foreach(var row in data["monsters"].AsArray()){
      bool local=row["modes"]["N5"]==null;
      string family=row["family"].Str();
      var card=new GuidePage(EnemyKey(row),row["name"].Str(),"敌人与反应",row["mechanic"].Str(),
        row["rule"].Str()+" "+family+(local?" 地方传奇 W9":" 幽境危战 N5 N6"+(row["modes"]["W9"]!=null?" 大世界 W9":"")),
        "敌人预设  /  "+family+"  /  近似模型"){Reference=row["source"].Str(),Related=["doc/敌人行动/0","node/enemyProfile"]};
      card.Add("阶段",row["phase"].Str());
      foreach(var (difficulty,config) in row["modes"].Pairs()){
        var profile=config["monster"];
        string mode=difficulty switch{"N5"=>"N5 无畏","N6"=>"N6 绝境","W9"=>"世界等级 9",_=>difficulty};
        string hp=EncounterReadout.HpLabel(profile);
        string res=string.Join("　",config["overrides"].Pairs().Select(p=>data["elements"][p.Key]+" "+p.Value+"%"));
        card.Add(mode,"等级 "+config["enemy"]+"　"+(profile["id"].I()==9?"":config["targets"]+" 个目标　")+hp+
          "\n基础抗性 "+config["res"]+"%"+(res==""?"":"　覆盖项　"+res)+
          "\n"+EncounterReadout.RuleLabel(profile),
          difficulty,"预设参数");
      }
      foreach(var a in row["actors"] as Arr??new Arr()){
        string unit=a["name"].Str();
        card.Add(unit+" · 警戒与移动",$"警戒 {a["sight"]} 米　移速 {a["speed"].D():0.##} 米/秒　接战 {a["near"].D():0.##} 到 {a["far"].D():0.##} 米。"+(a["tauntRange"].D()>0?$"自主行为的诱敌距离 {a["tauntRange"]} 米。":""),a["node"].Str(),"行动估算");
        foreach(var m in a["moves"].AsArray()){
          var extra=m["field"] is {} zone?$"\n{zone["name"]}　半径 {zone["radius"]} 米　每 {zone["interval"]} 帧，共 {zone["count"]} 次。":"";
          string clock=m["every"].I()>0?"间隔 "+m["every"]+" 帧":"只排一次";
          card.Add(unit+" · "+m["name"],EnemyActions.ShapeName(m["shape"].Str())+$" {m["reach"]} 米　{m["hits"]} 段　锁定 +{m["lock"]} 帧　判定 +{m["windup"]} 帧"+
            $"\n固定轴首招 F{m["first"]}，{clock}。自主模式冷却 {m["cooldown"]} 帧。"+EnemyActions.AuraLabel(m)+extra,
            m["node"].Str(),"招式估算");
        }
        if(a["defeat"] is {} end)card.Add("击破后 · "+end["name"],$"每 {end["interval"]} 帧，共 {end["count"]} 次。","residual/"+a["node"],"行动估算");
      }
      if(row["rule"].Str()=="liam"||row["name"].Str()=="利亚姆"){
       card.Files.Add("examples/交互排轴/13 利亚姆走位与闪避.json");
       card.Files.Add("examples/交互排轴/14 同场开盾对照.json");
       card.Files.Add("examples/交互排轴/18 冰莲诱敌与范围判定.json");
      }
      if(row["rule"].Str()=="anchor")card.Files.Add("examples/交互排轴/23 浪涛锚定者 · 蓝盾与反噬.json");
      if(row["rule"].Str()=="duck"){
       card.Files.Add("examples/交互排轴/21 重拳出击鸭 · 一击六个目标.json");
       card.Files.Add("examples/交互排轴/22 五只冲鸭机关 · 撞击与瘫痪.json");
      }
      if(row["name"].Str()=="战羊与铁爪")card.Files.Add("examples/交互排轴/15 战羊与铁爪引导冲撞.json");
      card.Add("阶段抗性资料",row["resNote"].Str());
      if(row["estimate"].Yes())card.Add("生命值估算","同类水下敌人的生命值按等级曲线估算。");
      card.Add("核对行为","在「队伍与环境」选择同档目标。运行后在「敌人阶段」和「战斗日志」核对窗口与易伤时间。在「敌人行动」启用固定轴或自主行为。单体预设与多人遭遇的成员数量可能不同。阶段、抗性和招式参数按近似值演练。");
      yield return card;
    }
  }
  static IEnumerable<GuidePage> ElementCards(J data){
    using var stream=typeof(Handbook).Assembly.GetManifestResourceStream("Rotation.OriginalRuleGuide.json");
    J source=J.Parse(stream),stock=source["original"];
    string origin="原版规则  /  "+source["id"].Str()+"  /  修订 "+source["revision"];
    var reactions=stock["reactions"].AsArray();
    static string Key(string code)=>code switch{"stellar-conduct"=>"stellarconduct","stellar-swirl"=>"stellarswirl",_=>code};
    string Name(string id)=>data["elements"][id].Str() is {Length:>0} caption?caption:id switch{
      "impact"=>"冲击","core"=>"草原核","quicken"=>"原激化","frozen"=>"冻结",_=>id};
    static string Ride(J x)=>"reaction/"+Key(x["reaction"].Str());
    static string Parameter(J attr)=>attr["name"].Str()+" "+FormulaNames.Text(attr["value"].D());
    static void Parameters(GuidePage page,J x){
      foreach(var attr in x["formula"]["attributes"].AsArray())
        page.Add(attr["name"].Str(),FormulaNames.Text(attr["value"].D())+"　"+attr["id"],attr["id"].Str(),"公式输入");
    }
    const string help="doc/元素与反应/0";
    foreach(var x in stock["elements"].AsArray()){
      string key=x["id"].Str();
      string policy=x["policy"].Str() switch{"refresh"=>"重复附着刷新时长","overlap"=>"重复附着保留原有衰减速度",_=>"无普通残留附着"};
      var element=new GuidePage("element/"+key,Name(key)+(key=="physical"?"伤害":"元素"),"敌人与反应",policy+"。内置元素编号 "+x["code"]+"。",key+" 附着 U",origin);
      if(x["formula"]!=null){
        element.Add("生效顺序","检查原生附着冷却后读取附着许可。拒绝附着时保留直伤。25 点为 1 U。");
        Parameters(element,x);
      }else element.Add("附着方式","没有普通残留附着公式。请查看关联反应中的触发方向和执行顺序。");
      var list=reactions.Where(r=>r["trigger"].Str().Split('.')[0]==key||r["aura"].Str()==key).ToList();
      element.Add("关联反应",list.Count>0?string.Join("　",list.Select(r=>r["name"].Str()).Distinct()):"无直接配对。核对命中是否产生冲击或钝击。");
      yield return element with{Related=[help,..list.Select(Ride).Distinct()]};
    }
    foreach(var product in stock["products"].AsArray()){
      string key=product["id"].Str();
      var card=new GuidePage("product/"+key,product["name"].Str(),"敌人与反应",
        "状态与产物的原版输入参数。模拟使用规则集编译时得到的组输出。",key+" 产物",origin);
      Parameters(card,product);
      if(key is "vortexLevels" or "polestarLevels")card.Add("逐层核对","在公式预览里改变层数。编译时逐层检查 0 至 "+(key=="vortexLevels"?6:12)+" 层。");
      if(key is "polestar" or "vortex" or "cloud" or "dew" or "moondrift")
        card.Add("优先顺序","角色或蓝图另行指定的领域时长与间隔优先。直接和间接反应倍率需要相应伤害公式已挂载。");
      card.Add("查看计算","在「元素与反应」的原版规则里打开「状态与产物」，同名参数接入公式后以组输出为准。60 帧为 1 秒，半径按米计。");
      yield return card with{Related=[help,..reactions.Where(r=>ElementEditor.ProductsFor(r["reaction"].Str()).Contains(key)).Select(Ride).Distinct()]};
    }
    foreach(var group in reactions.GroupBy(x=>x["reaction"].Str())){
      string key=Key(group.Key);
      string title=data["reactions"][key].Str();
      if(title=="")title=group.First()["name"].Str();
      var page=new GuidePage("reaction/"+key,title,"敌人与反应",ElementEditor.StockGuide(group.Key),
        key+" "+group.Key+" 反应矩阵 后手",origin);
      page.Add("怎么看","箭头左边为后手，右边为命中前已有的附着或产物。同一触发来源下先尝试优先级数字更大的规则，许可通过才执行后续步骤。");
      foreach(var r in group){
        string direction=Name(r["trigger"].Str().Split('.')[0])+" → "+Name(r["aura"].Str());
        var values=r["formula"]["attributes"].AsArray().Select(Parameter).ToArray();
        string flow=string.Join(" → ",r["operations"].AsArray().Select(o=>ElementEditor.StockSteps.GetValueOrDefault(o.Str(),o.Str())));
        page.Add(direction,"优先级 "+r["priority"]+(values.Length>0?"　原版输入　"+string.Join("　",values):"")+"\n"+flow,r["id"].Str(),"触发方向与执行顺序");
      }
      page.Add("同种子对照","打开「元素与反应」，用原版矩阵比较元素施加顺序、附着量和触发帧。方案已指定自定义规则时以该方案的规则快照为准。");
      var elements=group.SelectMany(r=>new[]{r["trigger"].Str().Split('.')[0],r["aura"].Str()})
        .Where(id=>data["elements"][id]!=null).Distinct().Select(id=>"element/"+id);
      var related=ElementEditor.ProductsFor(group.Key).Select(k=>"product/"+k).Concat(elements).Append(help);
      if(key.EndsWith("bloom",StringComparison.Ordinal))related=related.Append("faq/bloom");
      yield return page with{Related=related.ToArray()};
    }
  }
}
