namespace Rotation;

partial class MainWin {
 static readonly (string Key,string Label,string Description)[] BehaviorModes=[
   ("legacy","仅机制","仍会触发阶段切换、增援、护盾和反击。选择「自主行为」可让敌人主动走位和出招。"),
   ("fixed","固定行动轴","按每招设定的首帧和周期出手。敌人原地瞄准，突进仍有位移。受控或正出招时跳过冲突的起手。"),
   ("auto","自主行为","根据距离、朝向、冷却与机制选招。可接近或拉开距离，超出警戒范围时返回出生点。")
 ];
 static string BehaviorMode(J p)=>p?["enemyBehavior"]?["mode"].Str() is "fixed" or "auto"?p["enemyBehavior"]["mode"].Str():"legacy";
 static string BehaviorTitle(J p){
  string mode=BehaviorMode(p);
  return BehaviorModes.Single(m=>m.Key==mode).Label+(mode!="legacy"&&p["enemyBehavior"]?["damage"]?.D()==0?" · 仅判定":"");
 }
 // The compact environment editor and the dedicated encounter preview
 // share the same actions and validation rules as MCP.
 FrameworkElement BehaviorControls(J p,Action changed=null){
  var options=Wrap();var detail=Col();var hint=Para("");
  var source=EnemyLibrary.OverlayOf(p)?["program"];
  void Set(string key,J value)=>ExecuteWork(p,"enemy.behavior",new Obj{[key]=value});
  void Paint(){
   var mode=BehaviorMode(p);
   options.Children.Clear();detail.Children.Clear();
   foreach(var (key,label,description) in BehaviorModes){
    var pick=Btn(label,()=>{Set("mode",key);Paint();changed?.Invoke();},mode==key,description);
    pick.Tag="behavior."+key;pick.MinWidth=99;
    options.Children.Add(pick);
    if(mode==key)hint.Text=description;
   }
   if(source!=null)detail.Children.Add(Para((mode=="legacy"?"暂不执行　":"行动方案　")+source["name"].Str(),mode=="legacy"?Dim:Green));
   if(mode=="legacy")return;
   var cfg=p["enemyBehavior"];
   var effect=Para("",Gold);
   void Explain(){
    effect.Text=(cfg["damage"].D(2200)==0?"只做命中判定，仍触发相应事件。":"各招按基数乘倍率，再结算防御、抗性与护盾。队员倒下后，复苏前将跳过其动作。")
     +(p["hurt"].D()>0?"　另有环境周期受击，两个来源会同时生效。":"　原有机制伤害另计。");
   }
   NumericField Field(string key,int value,int lo,int hi,bool whole=true,double width=108){
    var def=value.ToString(CultureInfo.InvariantCulture);
    return new NumericField(cfg[key]?.Str()??def,lo,hi,whole,v=>{
     if(whole)Set(key,int.Parse(v,CultureInfo.InvariantCulture));else Set(key,double.Parse(v,CultureInfo.InvariantCulture));
     Explain();changed?.Invoke();
    },width,dragScale:key=="damage"?10:1){Tag="behavior."+key,DefaultValue=()=>value};
   }
   var amount=Field("damage",2200,0,999999,false,138);
   void Preset(int n){amount.Text=n.ToString();Set("damage",n);Explain();changed?.Invoke();}
   var dry=Btn("仅判定",()=>Preset(0),false,"将敌方攻击基数设为 0，不扣生命、不消耗护盾。");
   dry.Tag="behavior.dry";
   detail.Children.Add(Wrap(T("敌方攻击基数",Dim),amount,dry,Btn("默认 2,200",()=>Preset(2200))));
   Explain();detail.Children.Add(effect);
   var frames=Wrap();
   foreach(var (name,field) in new[]{("闪避起效",Field("dashStart",3,0,60)),("闪避时长",Field("dashFrames",20,0,120)),("爆发无敌",Field("burstFrames",-1,-1,600))}){
    var box=Col(T(name+" / 帧",Dim,12),field);box.Margin=M(1,0);frames.Children.Add(box);
   }
   detail.Children.Add(frames);
   detail.Children.Add(Para("60 帧为 1 秒。无敌时长填 0 关闭，爆发填 −1 取可切人前的估计时长。切人结束前一位的规避。"));
  }
  Paint();
  var box=Block(Col(options,hint,detail),Back,7);box.CornerRadius=new(5);box.Margin=M(4,4);
  return box;
 }
 void OpenEnemyBehavior()=>BehaviorDialog().ShowDialog();
 Window BehaviorDialog(){
  var d=Dialog(this,"敌人行动",681,697);
  var p=plan.Copy();var original=p.ToJsonString();var flow=Col();
  var list=Col(Para("正在读取招式…"));var state=Para("",Gold);
  var name=p["enemyBlueprint"]?["program"]?["name"].Str()??(p["monster"] is {} m?db["monsters"][m["id"].I()]["name"].Str():"训练目标");
  J data=null;
  void Show(){
   if(data==null)return;
   list.Children.Clear();
   bool fixedMode=BehaviorMode(p)=="fixed";
   bool off=BehaviorMode(p)=="legacy";
   var tag=data["source"].Str() switch{"training"=>"演练动作","catalog"=>"图鉴预设","overlay"=>"独立方案",_=>"敌人蓝图"};
   var profiles=data["profiles"].AsArray();
   list.Children.Add(Wrap(T("招式一览",Blue,15,true),T(tag+"　·　"+profiles.Sum(a=>a["moves"].AsArray().Count)+" 招",Dim,12),
    T(off?"预览中，未启用":fixedMode?"按登场帧计时":"按中心距离选招",off?Gold:Green,12)));
   if(profiles.Count==0)list.Children.Add(Para("当前行动节点全部禁用，不会主动出招。",Gold));
   foreach(var a in profiles){
    string actor=a["slot"].I()>0?"#"+a["slot"]+"  ":"";
    string position=a["speed"].D()==0?"原地":$"移速 {F(a["speed"].D(),1)} m/s";
    list.Children.Add(Wrap(T(actor+a["name"],White,14,true),T($"警戒 {a["sight"]} m   ·   "+position+(a["tauntRange"].D()>0?$"   ·   诱敌 {a["tauntRange"]} m":""),Dim,12)));
    if(!fixedMode){
     var tracking=new List<string>();
     if(a["sightMargin"].D()>0)tracking.Add($"脱战余量 {a["sightMargin"]} m");
     if(a["moveMargin"].D()>0)tracking.Add($"移动余量 {a["moveMargin"]} m");
     if(a["reacquireFrames"].I()>0)tracking.Add($"重新索敌 {a["reacquireFrames"]} 帧");
     if(a["targetLeader"].I()>0)tracking.Add($"跟随 #{a["targetLeader"]} 索敌");
     if(a["poiseLimit"].D()>0){
      tracking.Add($"韧性 {a["poiseLimit"]}　破韧硬直 {a["poiseBreak"]} 帧");
      if(a["poiseRegen"].D()>0)tracking.Add($"延迟 {a["poiseDelay"].I()} 帧，每秒恢复 {a["poiseRegen"]}");
     }
     if(tracking.Count>0)list.Children.Add(Para(string.Join("　",tracking),Dim));
    }
    foreach(var m in a["moves"].AsArray()){
     string kind=EnemyActions.ShapeName(m["shape"].Str());
     string trigger=fixedMode?"首帧 "+m["first"]+(m["every"].I()>0?"　每 "+m["every"]+" 帧":"　一次"):
      $"起手 {m["min"].D():0.##} – {m["max"].D():0.##} m　冷却 {m["cooldown"]} 帧";
     if(!fixedMode){
      trigger+="　优先级 "+m["priority"].I();
      if(m["armorFrames"].I()>0)trigger+="　起手霸体 "+m["armorFrames"]+" 帧";
      if(m["strategy"] is {} policy){
       trigger+=policy["fallback"].Yes()?"　仅作兜底":"　同级权重 "+policy["weight"];
       if(policy["avoidRepeat"].Yes())trigger+="　禁止连用";
       if(policy["filter"]!=null)trigger+="　有策略条件";
      }else if(a["moves"].AsArray().Any(x=>x["strategy"]!=null))trigger+="　同级权重 1";
      string follow=EnemyActions.FollowLabel(a,m);
      if(follow!="")trigger+="　"+follow;
      if(m["command"] is {} q){
       var source=profiles.FirstOrDefault(src=>src["slot"].I()==q["leader"].I());
       var prior=source?["moves"]?.AsArray().FirstOrDefault(x=>x["node"].Str()==q["move"].Str());
       trigger+=$"　响应 #{q["leader"]}「{prior?["name"]}」　延迟 {q["delay"]} 帧　窗口 {q["window"]} 帧";
      }
      if(m["focusFrames"].I()>0)trigger+="　目标保持 "+m["focusFrames"]+" 帧";
      if(m["restFrames"].I()>0)trigger+="　收招后等 "+m["restFrames"]+" 帧";
      if(m["streakLimit"].I()>0)trigger+=$"　最多连续 {m["streakLimit"]} 次，记忆 {m["streakFrames"]} 帧";
     }
     string el=m["element"].Str();
     var note=Para($"{kind} {m["reach"]} m　·　锁定 +{m["lock"]}　判定 +{m["windup"]}　× {m["hits"]} 段　收招 {m["recovery"]} 帧"+EnemyActions.AuraLabel(m)+EnemyActions.HuntLabel(m)+
      (m["field"] is {} field?"　·　"+field["name"]+" "+field["count"]+" 次":""));
     var row=Block(Col(Wrap(T(m["name"].Str(),Palette.GetValueOrDefault(el,White),13,true),T(trigger,Dim,12),T("× "+m["power"],Gold,12)),note),Back,5);
     row.CornerRadius=new(4);row.Margin=M(4,2);list.Children.Add(row);
    }
    if(a["defeat"] is {} residual)list.Children.Add(Para("击破后　"+residual["name"]+"　·　每 "+residual["interval"]+" 帧，共 "+residual["count"]+" 次",Gold));
   }
  }
  var title=T(name,White,18,true);title.ToolTip=name;
  flow.Children.Add(title);
  flow.Children.Add(BehaviorControls(p,Show));
  flow.Children.Add(list);
  flow.Children.Add(Para("图鉴招式用于排轴估算，帧数、距离和伤害倍率可在「怪物工坊 → 新建 → 从当前敌人复制行动」中调整。"));
  var foot=Wrap();
  bool applying=false;
  async void Apply(bool run){
   if(applying)return;
   if(original!=plan.ToJsonString()){state.Text="排轴已改变，请重新打开敌人行动。";return;}
   try{
    applying=true;flow.IsEnabled=foot.IsEnabled=false;
    state.Text=run?"正在试算…":"正在校验…";
    if(run)await ApplyLibraryTarget(p);
    else{
     await Bridge("check",p);
     if(original!=plan.ToJsonString())throw new InvalidOperationException("排轴已改变，请重新打开敌人行动。");
     plan=p;EnemyChanged();
    }
    applying=false;d.Close();
   }catch(Exception e){state.Text=e.Message;}
   finally{applying=false;flow.IsEnabled=foot.IsEnabled=true;}
  }
  foot.Children.Add(Btn("取消",d.Close));foot.Children.Add(Btn("应用",()=>Apply(false)));
  if(p["custom"].Yes()||p["steps"] is Arr {Count:>0})foot.Children.Add(Btn("应用并模拟",()=>Apply(true),true));
  foot.HorizontalAlignment=HorizontalAlignment.Right;
  d.Content=Block(Docked(Scroll(flow),bottom:Col(state,foot)),PanelBg,10);
  d.Closing+=(_,e)=>e.Cancel=applying;
  d.Loaded+=async(_,_)=>{
   try{data=await Bridge("enemy-behavior",p);Show();}
   catch(Exception e){list.Children.Clear();list.Children.Add(Para(e.Message,Gold));}
  };
  return d;
 }
}
