namespace Rotation;

static partial class Handbook {
  static string Joined(J array)=>array is Arr a?string.Join("　",a.Select(s=>s.Str())):array.Str();
  internal static readonly string[] Actions=["skill","burst","attack","charge","aim","dash","jump","low_plunge","high_plunge","walk","returnpos","swap","wait"];
  static string Limits(ActionArgument arg){
    string range=arg switch{
      {Min:not null,Max:not null}=>arg.Min+" 至 "+arg.Max,
      {Min:not null}=>"至少 "+arg.Min,
      {Max:not null}=>"至多 "+arg.Max,
      _=>""};
    if(arg.AllowZero)range+="，另可填 0";
    return range;
  }
  internal static IEnumerable<GuidePage> CatalogCards(J data){
    if(data==null)yield break;
    using var stream=typeof(Handbook).Assembly.GetManifestResourceStream("Rotation.ObjectGuide.json");
    var details=J.Parse(stream).AsArray().ToDictionary(x=>x["kind"].Str()+"/"+x["id"].Str());
    GuidePage Object(GuidePage page){
      if(details.TryGetValue(page.Id,out var detail)){
        page.Add("模拟范围",detail["scope"].Str());
        page.Add("内置节点",detail["status"].Str()+"　"+detail["groups"]+" 个组　"+detail["nodes"]+" 个节点。组数与覆盖范围均按本次构建记录。");
      }
      return page;
    }
    foreach(var (id,act) in data["actions"].Pairs()){
      string name=act.At(1).Str();
      var page=new GuidePage("action/"+id,name,"动作参数",act.At(0)+"  ·  在「添加动作」中选择角色和动作。可用参数由角色、命之座和当前技能图共同决定。",id+" "+act.At(0));
      if(id=="returnpos")page.Add("回位","从落点沿直线返回首次强制位移前的位置。默认 60 帧，可输入 1 至 "+MaxPlanFrames+" 帧。没有可用起点时跳过。");
      if(id=="wait")page.Add("等待","输入等待的帧数。60 帧为一秒。");
      if(id is not ("wait" or "returnpos"))
        foreach(var arg in ActionArguments.Movement)page.Add(arg.Key,arg.Help+"　示例  "+arg.Sample,arg.Key,"位移统计");
      page.Add("在哪里填","从动作编辑器打开「添加动作」。如果出现参数提示，可点示例写入，再按需要修改。多个 key=value 参数用英文逗号分隔。");
      yield return page;
    }
    foreach(var person in data["people"].AsArray()){
      if(person["kind"].Str()=="custom")continue;
      string name=person["name"].Str(),id=person["id"].Str();
      var desc=string.Join("  ·  ",new[]{data["elements"][person["el"].Str()].Str()+"元素",
        data["types"][person["type"].Str()].Str(),person["info"].At(1).Str()}.Where(x=>x.Length>0));
      var hero=Object(new GuidePage("actor/"+id,name,"角色与装备",desc,id+" "+Joined(person["alias"]),"角色图鉴  /  模拟器数据"));
      hero.Add("天赋",Joined(person["talents"])).Add("命之座",Joined(person["cons"]));
      var args=new List<GuidePage>();
      var powers=person["actions"].Pairs().Select(p=>p.Key).Concat(person["argumentKeys"].Pairs().Select(p=>p.Key))
        .Concat(Actions).Where(k=>k!="-").Distinct(StringComparer.Ordinal);
      foreach(string key in powers){
        var declared=Enumerable.Range(0,7).Select(c=>ActionArguments.Native(person,id,key,c)).ToList();
        var columns=declared.SelectMany(v=>v).Distinct().ToArray();
        if(columns.Length==0)continue;
        string move=person["actions"]?[key].Str();
        if(string.IsNullOrEmpty(move))move=data["actions"]?[key].At(1).Str();
        if(string.IsNullOrEmpty(move))move=key;
        string code=data["actions"]?[key].At(0).Str()??"";
        string summary=string.Join("　",columns.Select(x=>x.Key).Distinct().Take(7));
        var detailsPage=new GuidePage("params/"+id+"/"+key,name+"  ·  "+move,"动作参数",summary,
          id+" "+key+" "+code+" "+string.Join(" ",columns.Select(x=>x.Key)),"添加动作  /  内置提示"){Related=[hero.Id]};
        hero.Add(move,summary);
        foreach(var arg in columns){
          int[] cons=Enumerable.Range(0,7).Where(c=>declared[c].Contains(arg)).ToArray();
          string active=cons.Length==7?"":"　适用 "+string.Join("、",cons.Select(c=>"C"+c));
          string range=Limits(arg);string menu=MenuCatalog.Find(arg.MenuId)?.Hint;
          string help=arg.Help.Trim();
          string main=(help.Length==0?"使用当前动作定义的参数。":help)+"\n示例  "+arg.Sample+
            (range.Length>0?"　范围  "+range:"")+active+(string.IsNullOrEmpty(menu)?"":"\n"+menu)+
            (arg.Exclusive!=null?"\n互斥组  "+arg.Exclusive:"");
          detailsPage.Add(arg.Key,main,arg.Key,"参数");
        }
        detailsPage.Add("填写之前","示例值用来说明格式。留空时沿用本角色动作本身的逻辑。编辑节点角色请查看其当前修订上的「动作参数」及挂载说明。");
        args.Add(detailsPage);
      }
      foreach(var tip in data["techniques"].AsArray().Where(a=>a.At(0).Str()==id))
        hero.Add(tip.At(1).Str(),tip.At(2)+"\n"+tip.At(3));
      yield return hero with{Related=args.Select(a=>a.Id).ToArray()};
      foreach(var page in args)yield return page;
    }
    foreach(var (key,weapon) in data["weapons"].Pairs())
      yield return Object(new("weapon/"+key,weapon["name"].Str(),"角色与装备",
        weapon["star"]+" 星  ·  "+data["types"][weapon["type"].Str()]+"  ·  武器",key,"武器图鉴"));
    foreach(var (key,set) in data["sets"].Pairs())
      yield return Object(new("set/"+key,set.Str(),"角色与装备","圣遗物套装",key,"套装图鉴"));
    foreach(var enemy in EnemyCards(data))yield return enemy;
    foreach(var card in ElementCards(data))yield return card;
  }
}
