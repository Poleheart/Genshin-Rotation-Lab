namespace Rotation;

sealed partial class IrResult {
  // Annotations travel with a move snapshot but are never sent to the VM.
  internal readonly Obj ActionHints=new();
  internal void RecordParameter(BlueprintNode node){
    if(!ActionArguments.ValidKey(node.Key))return;
    string hint=node.ParameterHint?.Trim()??"";
    if(hint==""&&node.MenuId==null)return;
    if(ActionHints[node.Key] is Obj before){
      if(before["menu"].Str()!=(node.MenuId??""))
        Issues.Add(new("action.param.type",IssueLevel.Error,"同一动作内参数「"+node.Key+"」的菜单类型不一致。",node.Id));
      if(hint!=""&&!before["hint"].Str().Split(" / ").Contains(hint))
        before["hint"]=string.Join(" / ",new[]{before["hint"].Str(),hint}.Where(t=>t!=""));
      return;
    }
    ActionHints[node.Key]=new Obj{["hint"]=hint,["menu"]=node.MenuId};
  }
}

// Hints come from the exact compiled move in the plan, including expanded
// groups and delayed calls. Unconnected nodes and other revisions stay out.
sealed record ActionArgument(string Key,int Example,string Help,string MenuId=null,string Exclusive=null,int? Min=null,int? Max=null,bool AllowZero=false,bool PressFrames=false) {
  internal string Sample=>Key+"="+Example.ToString(CultureInfo.InvariantCulture);
}
static partial class ActionArguments {
  internal const int GradientLimit=500;
  internal static ActionArgument HoldOption(List<ActionArgument> options)=>
    options.FirstOrDefault(a=>a.PressFrames)??options.FirstOrDefault(a=>a.Key is "hold" or "hold_length");
  internal static bool ValidKey(string key)=>Regex.IsMatch(key??"",@"\A[a-zA-Z_][a-zA-Z_0-9]*\z");
  internal static readonly ActionArgument[] Movement=[
    new("movement",5,"直接记录本次实际移动距离，不再计算移速。",Exclusive:"distance"),
    new("base_movement",5,"按当前移速计算实际移动距离。",Exclusive:"distance")];
  static void IncludeOrbit(List<ActionArgument> items){
    if(!items.Any(a=>a.Key=="f"))items.Add(new("f",360,"步行帧数。与 orbit 配合可以绕主目标行走。",Min:1));
    if(!items.Any(a=>a.Key=="orbit"))items.Add(new("orbit",-180,"每圈帧数。正数顺时针，负数逆时针，0 保持原位。主目标离场时暂停绕行。已填移动距离时不重复累计。",Min:-36000,Max:36000));
  }
  // Native actions share the insertion, exclusivity and validation logic of node parameters.
  internal static List<ActionArgument> BuiltIn(string member,string key,int cons){
    if(CombatOptions(member,key,cons) is {} optionsForMove)return optionsForMove;
    if(member=="kaeya"&&key=="burst"){
      int count=cons>=6?4:3,step=120/count,radius=step/2-1;
      return Enumerable.Range(1,4*count+1).Select(i=>{
        int at=53+(i-1)*step,lower=Math.Max(53,at-radius),upper=Math.Min(533,at+radius);
        return new ActionArgument("ice"+i,at,$"第 {i} 次接触。留空取第 {at} 帧，可填 {lower}～{upper} 帧，填 0 则跳过。",Min:lower,Max:upper,AllowZero:true);
      }).ToList();
    }
    if(member=="xiao"&&key=="burst"&&cons>=6)return [
      new("c6_window",60,"下落攻击命中至少两名敌人时的免冷却帧数。填 60 按一秒计，留空沿用三连战技的 72 帧。",Min:1,Max:72)];
    if(key=="charge"&&member is "aino" or "chongyun" or "dehya" or "diluc" or "dori" or "eula" or "freminet" or "gaming" or "kaveh" or "navia" or "razor" or "xinyan" or "sayu"){
      var note=member switch{
        "diluc"=>"通常 1 至 10 段，解锁永不休止后每段消耗 10 点体力，最多 16 段。",
        "xinyan" when cons>=6=>"1 至 10 段，每段消耗 14 点体力，攻击力提高防御力的 50%。",
        "razor"=>"1 至 10 段，每段消耗 20 点体力。雷牙期间无法重击。",
        _=>"1 至 10 段，每段消耗 20 点基础体力。"
      };
      return [new("hits",3,"持续重击段数。"+note+"体力不足时缩短，最后追加终结斩。",Min:1,Max:member=="diluc"?16:10)];
    }
    if(member=="bennett"&&key=="skill"){
      List<ActionArgument> options=[new("hold",1,"蓄力等级。0 点按，1 一段蓄力，2 二段蓄力。",Min:0,Max:2)];
      if(cons>=4)options.Add(new("hold_c4",1,"使用一段蓄力后追击，优先于 hold。0 关闭，1 开启。",Min:0,Max:1));
      options.Add(new("knockback_cm",300,"试验自击飞水平距离，0 至 1000 厘米，默认 0。仅二段蓄力且未获得免击飞、护盾或抗打断时生效。",Min:0,Max:1000));
      return options;
    }
    if(member=="beidou"&&key=="charge")return [
      new("hits",1,"持续重击 1 至 10 段后施放终结斩，每段消耗 20 点基础体力。",Min:1,Max:10),
      new("windup",15,"满档捉浪触发霹雳连霄时的首段延迟，1 至 30 帧，暂估 15 帧。",Min:1,Max:30)];
    if(member=="yelan"&&key=="skill")return [
      new("hold_length",90,"络命丝额外疾走帧数，0 点按，最长 180 帧。提前结束时填实际延长帧数。",Min:0,Max:180),
      TravelOptions.Marked];
    if(member=="venti"&&key=="skill")return [
      new("hold",1,"点按 0，长按 1。",Min:0,Max:1),
      new("airborne",90,"高天之歌击飞帧数，0 至 600 帧。默认 0。仅未完成魔女课业的二命及以上生效，固定目标除外。",Min:0,Max:600)];
    if(member=="jean"&&key=="skill")return [
      new("hold",120,"风压剑长按帧数，最多 300 帧，每秒消耗 20 点体力。体力不足时提前松手。",Min:0,Max:300)];
    if(key=="burst"&&(member is "aetherhydro" or "luminehydro"))return [
      new("bubble_radius",250,"浮水泡沫接触半径，1 至 500 厘米。默认暂取 250，沿施放方向每 30 帧检查一次。",Min:1,Max:500)];
    if(member is "aetheranemo" or "lumineanemo"){
      if(key=="burst")return [new("advance",12,"风息激荡首击至末击均匀前进的总距离，0 至 50 米。默认 0，在主目标初始位置定点释放。",Min:0,Max:50)];
      if(key=="skill")return [
        new("hold",1,"点按 0，长按 1。",Min:0,Max:1),
        new("hold_ticks",6,"逐段切割 1 至 6 次，0 沿用长按设置。",Min:0,Max:6)];
    }
    if(member=="mavuika"&&key=="burst")return [
      new("spirit",150,"只覆盖本次爆发消耗的战意，100 至 200。0 或留空使用实际积攒的战意。施放后清空战意。",Min:100,Max:200,AllowZero:true)];
    if(member=="wanderer"&&key=="attack")return [
      new("travel",5,"攻击发出至命中的飞行帧数，默认 5。",Min:0,Max:3600),
      new("point_blank",1,"普通攻击第三段贴身时设为 1，两击在首击帧同时发出。默认 0，分别出手。",Min:0,Max:1)];
    if(member=="mona"&&key=="burst")return [
      new("pop",120,"泡影附着后等待 1 至 480 帧，默认 480。受击时可提前破裂。",Min:1,Max:480)];
    if(member=="charlotte"&&key=="skill")return [
      new("hold",1,"0 点按。1 至 809 表示最大画幅，1 为最快完成取景，其余帧数用于继续瞄准。",Min:0,Max:809),
      new("short_hold",30,"提前松开的额外取景帧数。1 至 80，适用长按拍照倍率、瞬时剪影和 12 秒冷却，优先于 hold。",Min:0,Max:80)];
    if(member=="aino"&&key=="skill")return [
      new("hold",30,"投出妙思捕手前额外瞄准的帧数，默认 0 点按。",Min:0,Max:600),
      new("aim_cm",500,"沿朝向投出 1 至 1000 厘米。0 自动瞄准主目标。投掷上限 10 米，牵引后保留 2 米，均为估算。",Min:0,Max:1000)];
    if(member=="keqing"&&key=="skill")return [
      new("hold",30,"首次投出雷楔前额外瞄准的帧数，0 点按。再次施放时忽略。",Min:0,Max:600),
      new("aim_cm",500,"首次施放时沿朝向放置雷楔，1 至 1500 厘米。默认 0 锁定主目标所在位置。",Min:0,Max:1500)];
    if(member=="amber"&&key=="skill")return [
      new("hold",30,"投出兔兔伯爵前额外等待的帧数。默认 0，不改变落点。",Min:0),
      new("aim_cm",500,"投出时的前方距离，0 至 1500 厘米。默认 140，飞行 40 帧后落地。",Min:0,Max:1500)];
    if(member=="dahlia"&&key=="skill")return [
      new("short_hold",1,"0 点按，1 短暂长按瞄准。",Min:0,Max:1),
      new("hold_frames",60,"额外祷告 0 至 180 帧，非零自动长按。",Min:0,Max:180),
      new("aim_cm",300,"在前方 1 至 1000 厘米放置。0 自动选主目标，预留弹起时选自身。",Min:0,Max:1000),
      new("bounce",1,"1 留给队员弹起。用 J 模拟踩入后接下落攻击，既不爆炸也不产球。0 敌人可引爆。",Min:0,Max:1)];
    if(member=="sayu"&&key=="skill")return [
      new("hold",180,"长按滚动帧数，上限 600，留空点按。",Exclusive:"skill",Min:0,Max:600),
      new("short_hold",1,"短按，滚动一次后舞踢。",Exclusive:"skill",Min:0,Max:1)];
    if(member=="fischl"&&key=="aim")return [
      new("hold",0,"立即射击，默认满蓄力。",Min:0,Max:1),
      new("travel",10,"箭矢飞行帧数，默认 10。",Min:0,Max:600),
      new("weakspot",1,"命中弱点。",Min:0,Max:1),
      new("oz",1,"满蓄力时瞄准奥兹。命中时奥兹已退场或未解锁噬星魔鸦则落空。",Min:0,Max:1)];
    if(member=="kinich"){
      if(key=="attack")return [new("direction",-1,"环绕射击的方向，顺时针 −1，逆时针 1。")];
      if(key=="skill"){
        List<ActionArgument> args=[new("hold",1,"初次施放可长按 1 至 301 帧。贯鳞炮可长按 1 至 181 帧。",Min:0,Max:301),
          new("travel",12,"回猎贯鳞炮飞行帧数，默认 12。",Min:0)];
        if(cons>=6)args.Add(new("c6_travel",50,"瑞兽之形 · 弹射飞行帧数，默认 50。",Min:0));
        return args;
      }
    }
    if(member=="alyosha"&&key=="skill")return [HunterAim.Duration,HunterAim.Full];
    if(member=="alyosha"&&key=="burst")return [
      new("first",89,"从施放爆发到猎场首次命中的帧数。默认 79，近身木桩参考 89。",Min:2,Max:600),
      new("follow",44,"从每轮猎场命中到图加林追击的帧数。默认 39，近身木桩参考 44。",Min:1,Max:600)];
    if(member=="odette"&&key=="skill")return [new("miss",1,"1 使首次战技挥空，保留独舞倒影与破晓终奏。再次施放战技不受影响。",Min:0,Max:1)];
    if(member=="anastasya"){
      if(key=="attack")return [
        new("restart_gap",0,"录像试验。仅在第三枪后单独加一步普攻，填两次起手间隔帧，等待足够久再从第一枪打起。间隔必须超过第三枪完整动作。0 或留空沿用连段。",Min:0,Max:600)];
      if(key=="skill")return [
        new("hold",1,"长按获得「荣耀」，普通攻击转为五段枪击。留空点按，解封后优先施放「裁灭」。",Exclusive:"skill",Min:0,Max:1),
        new("special",1,cons>=6?"仅施放裁灭。六命额外裁灭就绪时优先施放，队友解封后未用的额外机会消失。普通裁灭按解封人数计算。":"只施放裁灭。尚在封存时等待解封，次数等于已解封队友人数。",Exclusive:"skill",Min:0,Max:1),
        new("release",2,"解封时优先选择第 1 至 4 名队员，未填按默认顺序。",Min:1,Max:4),
        new("verdict2_hit",31,"只调整这一步的二段裁灭命中帧。第三枪接二段实录参考 31 帧，连按 E 未核对。0 或留空用原值 23 帧，不改接招。",Min:0,Max:600)];
      if(key is "aim" or "charge")return [
        new("hold",0,"立即射击。留空蓄满，持有「荣耀」时无法重击。",Min:0,Max:1),
        new("travel",10,"命中前的飞行帧数，默认 10 帧。",Min:0,Max:600),
        new("weakspot",1,"命中弱点。",Min:0,Max:1)];
    }
    if(member=="mitya"){
      if(key=="skill")return [new("hold",1,"点按创建稳态炉心，长按创建过载炉心。六秒内再次点按仅切换形态。",Min:0,Max:1)];
      if(key=="charge")return [
        new("hold",1,"过载期间长按连射，信标耗尽或炉心结束时停止，最多 500 段。",Min:0,Max:1),
        new("count",3,"指定 1 至 500 段，优先于长按设置。0 沿用长按设置。",Min:0,Max:GradientLimit),
        new("c6",1,"六命专用。1 使本次重击每消耗一枚信标必定创造一枚，默认概率 34%。",MenuCatalog.ChanceMode,Min:0,Max:1)];
    }
    if(member=="valeriy"&&key=="burst")return [
      new("shells",13,"重弹次数。单体贴身默认 13 次，0 沿用默认。",Min:0,Max:17)];
    if(member=="lohen"&&(key is "skill" or "burst"))return [
      new("points",0,"争胜校准。0 自动取得，正值覆盖本次读数，上限受命座影响。",Min:0,Max:300)];
    if(member=="danica"){
      if(key=="burst")return [new("tutorial",1,"仅复现试用教学切换。需要御前护卫，施放时移除准雷定锚与御卫护盾，重置达妮卡的战技、爆发与能量。普通战斗留空。",Min:0,Max:1)];
      if(key=="skill"){
        List<ActionArgument> options=[new("sweep",1,"仅在心意已满时施放「荡除之志」。普通战技后切走，队友用冰、雷攻击攒满心意，切回自动触发「护持之志」。",Exclusive:"skill",Min:0,Max:1)];
        if(cons>=2)options.Add(new("guard",1,"第二命之座，前台开局立即施放「护持之志」。六秒内可接重击切换形态。",Exclusive:"skill",Min:0,Max:1));
        return options;
      }
      if(key=="charge")return [new("hits",1,"重击连续挥砍 1～10 次后终结。准雷定锚存在时仅「清扫御令」可代替重击。",Min:1,Max:10)];
    }
    if((member is "anastasya" or "danica")&&(key is "low_plunge" or "high_plunge"))
      return [new("collision",1,"下坠途中命中目标。",Min:0,Max:1)];
    return [];
  }
  internal static List<ActionArgument> Read(J avatar,string action){
    var result=new List<ActionArgument>();
    if(avatar?["moves"] is not Obj moves||action=="wait")return result;
    void Add(ActionArgument arg){
      if(!ValidKey(arg.Key)||result.Contains(arg))return;
      int at=result.FindIndex(p=>p.Key==arg.Key);
      if(at<0){result.Add(arg);return;}
      var before=result[at];
      if(before.Help.Split("　/　").Contains(arg.Help))return;
      result[at]=before with{Help=before.Help+"　/　"+arg.Help,MenuId=before.MenuId==arg.MenuId?arg.MenuId:null};
    }
    J annotations=null;
    void Scan(J item,string segment){
      if(item is Arr array){foreach(var part in array)Scan(part,segment);return;}
      if(item is not Obj o)return;
      if(o["query"]?.Str()=="param"&&o["key"] is {} key){
        int def=o["const"].I();
        var extra=annotations?[key.Str()];
        var menu=MenuCatalog.Find(extra?["menu"].Str());
        string hint=extra?["hint"].Str()??"";
        string fallback=menu!=null&&MenuCatalog.Valid(menu.Id,def)?menu.Labels[def]+" ("+def+")":def.ToString();
        if(hint==""&&key.Str()=="collision")hint="下落途中接触目标时填 1";
        bool collision=key.Str()=="collision"&&def==0;
        var preset=action=="skill"&&menu==null?TravelOptions.Match(avatar["effectIdentity"]?.Str(),key.Str(),def,hint):null;
        if(action=="skill"&&menu==null&&avatar["effectIdentity"].Str()=="alyosha"&&def==0)
          preset??=HunterAim.Option(key.Str(),hint);
        Add(preset??new(key.Str(),collision?1:def,segment+(hint==""?"":hint+" · ")+"缺省 "+fallback,menu?.Id));
      }
      if(o["launch"] is Obj launch&&launch["travel"] is {} travel&&ValidKey(travel.Str())){
        bool current=launch["version"].I()==2;
        int snapshot=launch["snapshot"].I();
        int dt=current?launch["delay"].I()+(launch["clock"].Str()=="travel"?snapshot:0):launch["damage"]?["delay"].I()??0;
        bool dynamic=launch["inputs"]?["snapshot"]!=null||(current?
          launch["inputs"]?["delay"]!=null||launch["inputs"]?["clock"]!=null:launch["damage"]?["inputs"]?["delay"]!=null);
        Add(new(travel.Str(),Math.Clamp(dt-snapshot,0,3600),segment+"快照后的飞行帧数，0～3600。"+
          (dynamic?"留空沿用命中延迟。":"留空按发射后第 "+dt+" 帧命中，填写后按 "+snapshot+" + 飞行帧数计算。")));
      }
      foreach(var part in o)if(part.Value is Obj or Arr)Scan(part.Value,segment);
    }
    void Move(string slot,string segment){
      if(moves[slot]?["graph"] is not Obj graph)return;
      if(graph["motion"]?["channel"].Yes()==true){
        int limit=graph["motion"]["limit"]?["const"].I()??0;
        Add(new("count",1,segment+"持续段数，"+(limit>0?"上限 "+limit:"上限取决于施放状态")+"。与 beams、frames 三选一。",Exclusive:"channel"));
        Add(new("beams",1,"段数的兼容写法，等同 count。",Exclusive:"channel"));
        Add(new("frames",Math.Clamp(graph["beamRate"].I(60),1,10800),"持续帧数，1～10800。",Exclusive:"channel"));
      }
      if(graph["stateVersion"].I()>0){
        Add(new("release",42,"松开按键的相对帧，也可用 frames。",Exclusive:"release"));
        Add(new("repress",60,"再次按键的相对帧。"));
        Add(new("hold",0,"填 0 表示起手即松开。"));
        Add(new("interrupt",30,"中断动作的相对帧。"));
      }
      annotations=moves[slot]["argumentHints"] as Obj;
      Scan(graph,segment);
    }
    if(action=="attack"){
      for(int i=1;i<=Math.Clamp(avatar["normals"].I(),0,6);i++)Move("attack"+i,"第 "+i+" 段 · ");
    }else Move(action,"");
    if(action=="walk"&&moves["walk"]?["graph"]==null)IncludeOrbit(result);
    return result;
  }

  internal static string Insert(string existing,ActionArgument chosen,int value,IEnumerable<ActionArgument> available){
    var replace=available.Where(p=>p.Key==chosen.Key||chosen.Exclusive!=null&&p.Exclusive==chosen.Exclusive).Select(p=>p.Key).ToHashSet();
    var args=existing.Replace('，',',').Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
      .Where(x=>!replace.Contains(x.Split('=')[0].Trim())).ToList();
    args.Add(chosen.Key+"="+value.ToString(CultureInfo.InvariantCulture));
    return string.Join(",",args);
  }
  internal static string Problem(string text,IReadOnlyList<ActionArgument> available){
    if(text=="")return null;
    var exclusive=new HashSet<string>();
    foreach(string arg in text.Split(',')){
      var pair=arg.Split('=');
      if(pair.Length!=2)continue;
      var field=Movement.FirstOrDefault(x=>x.Key==pair[0])??available.FirstOrDefault(x=>x.Key==pair[0]);
      if(field?.Exclusive=="distance"&&!exclusive.Add(field.Exclusive))return "实测距离和基础距离只能填写一种。";
      if(field==null)continue;
      if(field.Exclusive=="channel"&&!exclusive.Add(field.Exclusive))return "count、beams 和 frames 只能选一个。";
      if(!int.TryParse(pair[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out var value))
        return field.Key+" 需要整数。";
      if(field.Exclusive=="skill"&&!exclusive.Add(field.Exclusive))return "同一次元素战技只能选择一种施放方式。";
      if((value<field.Min||value>field.Max)&&!(field.AllowZero&&value==0))
        return field.Key+" 应为 "+(field.AllowZero?"0 或 ":"")+
          (field.Min==null?"不大于 "+field.Max:field.Max==null?"不小于 "+field.Min:field.Min+"～"+field.Max)+" 的整数。";
      if(field.Key=="orbit"&&value is -1 or 1)return "绕行每圈至少需要 2 帧。填 0 可关闭。";
      if(field.Key=="base_movement"&&value<0)return "基础移动距离不能小于零。";
      if(!MenuCatalog.Valid(field.MenuId,value))return field.Key+" 超出菜单范围，请选择有效选项。";
      if(field.Exclusive=="channel"&&(value<1||value>(field.Key=="frames"?10800:256)))return field.Key+" 超出范围。";
    }
    return null;
  }
}

sealed partial class BlueprintPane {
  void ActionParameterSettings(BlueprintNode n,bool typed){
    var spec=MenuCatalog.Find(n.MenuId);
    if(typed){
      var choices=MenuCatalog.All.Values.OrderBy(m=>m.Id!=MenuCatalog.Shape).ThenBy(m=>m.Name).ToArray();
      var type=Pick(choices.Select(x=>"菜单 · "+x.Name).Prepend("整数"),Array.IndexOf(choices,spec)+1,i=>{
        if(i<0)return;
        s.Edit(()=>{n.MenuId=i==0?null:choices[i-1].Id;if(!MenuCatalog.Valid(n.MenuId,n.Value))n.Value=0;});
      },145);
      type.IsEnabled=!s.Doc.Links.Any(l=>l.From.Node==n.Id&&l.From.Port=="menu");
      props.Children.Add(Labelled("类型",type,60));
    }
    if(typed&&spec!=null){
      props.Children.Add(Labelled("缺省值",MenuPicker(n,spec,n.Value,i=>n.Value=i,false,145),60));
      props.Children.Add(Para(spec.Hint,Dim));
    }else props.Children.Add(Labelled("缺省值",new NumericField(Blueprint.Fmt(n.Value),-100000000,100000000,true,text=>{
      if(int.TryParse(text,out int value)&&value!=n.Value)s.Edit(()=>n.Value=value,false);
    },125),60));
    var hint=Box(n.ParameterHint??"");hint.TextWrapping=TextWrapping.Wrap;hint.MinHeight=46;
    hint.ToolTip="填写用途和单位。角色保存后，在添加动作时随该技能一起显示。";
    hint.LostKeyboardFocus+=(_,_)=>{string value=hint.Text.Trim();if(value!=(n.ParameterHint??""))s.Edit(()=>n.ParameterHint=value==""?null:value,false);};
    props.Children.Add(Labelled("参数提示",hint,60));
    props.Children.Add(Para("输出接入技能后，在「添加动作」填写 "+n.Key+"="+Blueprint.Fmt(n.Value)+"。留空沿用缺省值，多个参数用逗号分隔。",Dim));
  }
}
