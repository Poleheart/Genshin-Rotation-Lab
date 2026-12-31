namespace Rotation;

// Render the engine's verdict. Never re-evaluate a gate using the current plan
// or a later frame. The same view also accepts a redacted replay.
static class EnemyChoice {
 internal const string Kind="敌人选招";
 internal static string Title(J d){
  var name=d["name"].Str();
  return d["state"].Str()+(name==""?"":" · "+name);
 }
 internal static string Focus(J d,Func<int,string> name){
  var lure=d["focus"].Str();
  return lure==""?"前台 "+name(d["actor"].I()):lure=="诱敌物"?lure:"诱敌物 "+lure;
 }
 internal static string Short(J d,Func<int,string> name){
  if(d["slot"].I()==0)return d["why"].Str();
  string prefix=d["targeting"] is {} t?t["status"].Str()+" · ":"";
  if(d["poise"] is {} p)return $"{d["why"]}　韧性 {p["before"].D():0.##} → {p["after"].D():0.##} / {p["limit"].D():0.##}";
  return $"{prefix}{Focus(d,name)}　{d["distance"].D():0.##} 米　{d["why"].Str()}";
 }
 internal static string Tracking(J t){
  var text=$"{t["status"]}　{t["reason"]}　自 F{t["since"]}";
  if(t["status"].Str()=="确认中")text+=$"　F{t["ready"]} 可行动";
  if(t["leader"].I()>0)text+=$"　跟随 #{t["leader"]} 索敌";
  return text;
 }
 internal static string Selection(J d){
  if(d["selection"] is not {} s)return "";
  string title="第 "+s["ordinal"]+" 招";
  if(d["state"].Str()!="起手")title+=" · 预选";
  if(s["total"].I()==0)return title+"　暂无可起手的招式";
  if(s["fallback"].Yes())return title+"　常规招式不可用，尝试兜底";
  return title+(s["draw"].I()==0?"　同级只有一招可用":$"　同级权重合计 {s["total"]}，抽中第 {s["draw"]} 号");
 }
 internal static string Condition(J a){
  var parts=new List<string>();
  if(a["strategy"] is {} policy){
   parts.Add(policy["fallback"].Yes()?"仅作兜底":"同级权重 "+policy["weight"]);
   if(policy["avoidRepeat"].Yes())parts.Add("禁止连用");
   if(policy["filtered"].Yes())parts.Add("有策略条件");
  }
  if(a["stage"].I()>0)parts.Add("阶段 "+a["stage"]);
  var gate=a["gate"].Str() switch{
   "shield"=>"有盾","clear"=>"无盾","mechanism"=>"机制中","normal"=>"非机制期","weak"=>"虚弱期",_=>""
  };
  if(gate!="")parts.Add(gate);
  if(a["hpBelow"].D()>0)parts.Add($"生命低于 {a["hpBelow"].D():0.##}%");
  if(a["after"].Str()!=""){
   var t="接「"+a["after"]+"」"+a["outcome"].Str();
   if(a["window"].I()>0)t+="，窗口 "+a["window"]+" 帧";
   parts.Add(t);
  }
  if(a["command"] is {} q){
   int sent=q["sent"].I(-1),start=sent+q["delay"].I(),end=start+q["window"].I()-1;
   var source=$"指挥招式　#{q["leader"]}「{q["name"]}」";
   parts.Add(sent<0?source+$"　延迟 {q["delay"]} 帧，窗口 {q["window"]} 帧":
    source+$" F{sent} 起手　响应窗口 F{start}–F{end}");
  }
  if(a["focusFrames"].I()>0)parts.Add($"目标保持 {a["held"].I()} / {a["focusFrames"]} 帧");
  if(a["streakLimit"].I()>0)parts.Add($"连续 {a["streak"].I()} / {a["streakLimit"]} 次，记忆 {a["streakFrames"]} 帧");
  if(a["restFrames"].I()>0)parts.Add("收招后间隔 "+a["restFrames"]+" 帧");
  return string.Join("　",parts);
 }
 internal static string Limits(J a,int frame){
  var d=$"{(a["home"].Yes()?"从出生点算　":"")}起手 {a["min"].D():0.##}–{a["max"].D():0.##} 米";
  var ready=a["ready"].I();
  return d+(ready>frame?$"　冷却剩 {ready-frame} 帧，F{ready} 可用":"　冷却就绪");
 }
 internal static IEnumerable<Item> Rows(J result,Func<int,string> name){
  if(result?["enemyDecisions"] is not Arr rows)yield break;
  foreach(var d in rows){
   var who=d["slot"].I()>0?"#"+d["slot"]+" "+d["enemy"]:"记录";
   yield return new Item(d["frame"].I(),who,Kind,"选招 · "+Title(d),Short(d,name)){Choice=d};
  }
 }
 internal static bool Match(J d,string q){
  if(q=="")return true;
  if((d["previous"].Str()+" "+d["result"]+" "+d["focus"]+" "+d["why"]+" "+Selection(d)).Contains(q,StringComparison.OrdinalIgnoreCase))return true;
  if(d["targeting"] is {} t&&Tracking(t).Contains(q,StringComparison.OrdinalIgnoreCase))return true;
  if(d["poise"] is {} p&&PoiseInfo(p,i=>$"队员 {i+1}").Any(s=>s.Contains(q,StringComparison.OrdinalIgnoreCase)))return true;
  return d["moves"] is Arr list&&list.Any(a=>
    (a["name"].Str()+" "+a["node"]+" "+a["why"]+" "+Condition(a)).Contains(q,StringComparison.OrdinalIgnoreCase));
 }
 internal static IEnumerable<string> PoiseInfo(J p,Func<int,string> name){
  if(p["source"].I()>0)yield return $"削韧来源　{name(p["source"].I()-1)}　招式削韧 {p["input"].D():0.##}　实际扣除 {p["before"].D()-p["after"].D():0.##}";
  if(p["armorEnd"].I()>0)yield return $"霸体持续到 F{p["armorEnd"].I()-1}，F{p["armorEnd"]} 起可削韧。生命伤害独立结算。";
  if(p["regen"].D()>0)yield return $"从 F{p["regenAt"].I()+1} 开始，每秒恢复 {p["regen"].D():0.##} 点韧性。再次削韧会重新计时。";
  if(p["brokenUntil"].I()>0)yield return $"破韧后硬直到 F{p["brokenUntil"].I()-1}，F{p["brokenUntil"]} 恢复全部韧性。";
  if(p["cooldownEnd"].I()>0)yield return $"本招冷却保留至 F{p["cooldownEnd"]}，硬直结束后仍需检查冷却和起手条件。";
 }
 internal static Window Detail(Window owner,J d,Func<int,string> name,Action<int> seek=null){
  int f=d["frame"].I(),slot=d["slot"].I();
  var dialog=Dialog(owner,$"敌人选招　/　F{f}",Math.Min(720,SystemParameters.WorkArea.Width-32),Math.Min(632,SystemParameters.WorkArea.Height-42));
  dialog.MaxHeight=dialog.Height;
  dialog.SizeToContent=SizeToContent.Height;
  var head=new StackPanel{Margin=M(12,8)};
  var body=new StackPanel{Margin=M(12,3)};
  var foot=Wrap();
  head.Children.Add(T((slot>0?$"#{slot} {d["enemy"]}　":"")+Title(d),Green,16,true));
  head.Children.Add(Para(Short(d,name),White));
  if(slot>0){
   var range=$"警戒 {d["sight"].D():0.##} 米　距出生点 {d["homeOffset"].D():0.##} 米　目标距出生点 {d["homeDistance"].D():0.##} 米";
   if(d["leash"].D()>0)range+=$"　活动半径 {d["leash"].D():0.##} 米";
   head.Children.Add(Para(range));
   if(d["targeting"] is {} t){
    head.Children.Add(Para(Tracking(t),Gold));
    head.Children.Add(Para($"保持 {t["near"].D():0.##}–{t["far"].D():0.##} 米　移动余量 {t["moveMargin"].D():0.##} 米　脱战余量 {t["sightMargin"].D():0.##} 米"));
    if(t["cast"] is {} aim){
     string who=aim["aimSlot"].I()>0?name(aim["aimSlot"].I()-1):"诱敌物";
     string stage=aim["locked"].Yes()?"已锁定":"瞄准";
     head.Children.Add(Para($"本招{stage} {who}　最后可转向 F{aim["lockAt"]}　判定开始 F{aim["strikeAt"]}",White));
    }
   }
   if(d["previous"].Str()!="")head.Children.Add(Para($"前招「{d["previous"]}」{d["result"]}　F{d["ended"].I()} 结束",Gold));
   if(d["ready"].I()>f)head.Children.Add(Para($"登场准备至 F{d["ready"]}",Gold));
   if(d["selection"]!=null)body.Children.Add(Para(Selection(d),Gold));
   if(d["poise"] is {} guard){
    foreach(var caption in PoiseInfo(guard,name))body.Children.Add(Para(caption,White));
    if(guard["source"].I()==0)body.Children.Add(Para("韧性已经恢复到上限。正在生效的冻结、石化和场景控制仍然有效。"));
   }else if(d["moves"] is Arr list&&list.Count>0){
    body.Children.Add(Para($"候选招式　{list.Count}　·　按本次检查顺序排列，数值取自 F{f}"));
    int i=0,ticket=1;
    foreach(var a in list){
     var why=a["why"].Str();
     bool picked=a["node"].Str()!=""&&a["node"].Str()==d["node"].Str();
     var stack=new StackPanel();
     var title=T($"{++i:D2}   {a["name"]}",picked?Green:White,14,true);
     title.ToolTip=a["name"].Str()+(a["node"].Str()==""?"":"  ·  "+a["node"]);
     stack.Children.Add(Docked(title,right:T(why,picked?Green:Dim,13,true)));
     stack.Children.Add(Para($"优先级 {a["priority"].I()}　{Limits(a,f)}"));
     var gate=Condition(a);
     if(gate!="")stack.Children.Add(Para(gate));
     if(a["command"] is {} q&&q["sent"].I(-1)>=0){
      int sent=q["sent"].I(),open=sent+q["delay"].I(),end=open+q["window"].I()-1;
      var message=q["state"].Str() switch{
       "本次已响应"=>"此成员已响应过这次指挥，其他候选也须等待下次指令。",
       "等待响应帧"=>$"还需等待 {open-f} 帧，届时再检查本招的起手条件。",
       "响应窗口已过"=>"本次指令已过期，冷却结束后也不会补发。",
       _ when a["ready"].I()>end=>$"冷却结束时已超过响应窗口 {a["ready"].I()-end} 帧，这次无法出手。",
       _ when why=="已选中"=>"此成员已起手，同一指令在本成员只生效一次。",
       _=>"指令已生效，仍需满足自身起手条件。"
      };
      stack.Children.Add(Para(message,why=="已选中"?Green:Gold));
      if(seek!=null)stack.Children.Add(Wrap(Btn($"查看指挥 F{sent}",()=>{dialog.Close();seek(sent);})));
     }
     if(a["strategy"] is {} policy){
      if(policy["inPool"].Yes()&&d["selection"]?["draw"].I()>0){
       int end=ticket+policy["weight"].I()-1;
       stack.Children.Add(Para($"同级抽取范围　{ticket}–{end} 号",picked?Green:Dim));
       ticket=end+1;
      }
      if(policy["history"] is {} h){
       var last=h["age"].I()<0?"本阶段未使用":$"距本招结束 {h["age"]} 帧，连续 {h["consecutive"]} 次";
       var prior=h["lastAge"].I()<0?"暂无前招":$"前招{h["result"]}，已结束 {h["lastAge"]} 帧";
       stack.Children.Add(Para($"{last}　目标保持 {h["held"]} 帧　{prior}"));
      }
     }
     if(a["used"].Yes()){
      int last=a["lastEnd"].I();
      string history=$"上次 F{a["lastStart"].I()} 起手，F{last} 结束";
      if(last+a["restFrames"].I()>f)history+=$"　间隔至 F{last+a["restFrames"].I()}";
      if(a["streak"].I()>0)history+=$"　连续记忆至 F{last+a["streakFrames"].I()}";
      stack.Children.Add(Para(history));
     }
     if(a["skipped"].Yes())stack.Children.Add(Para("已按优先级与轮转顺序排定，后续条件未继续检查。",Gold));
     body.Children.Add(new Border{Child=stack,BorderBrush=B(picked?Green:Line),BorderThickness=new(picked?3:0,0,0,1),Padding=M(7,6),Margin=M(2,2),Background=B(picked?"#263B38":"#272B31")});
    }
   }else body.Children.Add(Para(d["state"].Str()=="目标变化"?"本招仍在执行，目标变化只更新索敌信息。已经锁定的落点保持原位。":"本帧先处理索敌、警戒、归位或登场准备，尚未逐招检查。"));
  }
  if(seek!=null)foot.Children.Add(Btn($"定位 F{f}",()=>{dialog.Close();seek(f);},true));
  foot.Children.Add(Btn("关闭",dialog.Close));
  dialog.Content=Docked(Scroll(body),head,Block(foot,pad:7));
  return dialog;
 }
}
