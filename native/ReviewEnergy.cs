namespace Rotation;

partial class MainWin {
 internal sealed partial class ReviewPage {
  internal static string Energy(J data,bool named=false){
   var page=new ReviewPage("充能诊断");
   page.EnergyBody(data,named);
   return page.Finish();
  }
  static string EnergySpot(J x)=>"第 "+x["step"].I()+" 步"+
   (x["cycle"].I()>1?" · 第 "+x["cycle"].I()+" 轮":"")+(x["repeat"].I()>1?" · 第 "+x["repeat"].I()+" 次":"");
  static string ER(J v)=>v==null?"—":Num(v.D(),"0.00#")+"%";
  static string EnergyGap(J v)=>v==null?"—":v.D() is >0 and <.00001?"&lt;0.00001":Num(v.D(),"0.#####");
  static string EnergyChange(J x){
   if(x==null)return "—";
   string When(J n)=>n==null?"未放":Frame(n.I());
   var from=x["before"];var to=x["after"];
   int frames=to.I()-from.I();
   string delta=from!=null&&to!=null&&frames!=0?
    "（"+(frames>0?"晚":"早")+Num(Math.Abs(frames)/60d,"0.00")+" 秒）":"";
   return When(from)+" → "+When(to)+delta;
  }
  static string EnergyStatus(J row)=>row["status"].Str() switch{
   "未轮到" or "蓝图条件" or "专属资源" or "等冷却" or "冷却未放" or "等能量" or "缺能未放" or "输入过期" or
    "未施放" or "出手后中断" or "免能量" or "已施放" or "局部改善" or "可试降" or "可试加" or "通过" or
    "掉伤风险" or "有代价" or "仍未放" or "未提前"=>row["status"].Str(),
   _=>"待核对"
  };
  static string EnergySeed(J x)=>Num(x.D(),"0");
  void EnergyValidation(J v,Func<J,bool,string> who){
   Section("validation","新种子复验");
   int tested=v["tested"].I();
   if(tested==0){
    Note(v["reason"].Str() switch{
     "notCombined"=>"单人结果没有一起试过，不能将多个降档直接合用。",
     "combinationFailed"=>"原来几组的多人合测已出现问题，保留原配置。",
     "budget"=>"剩余预算不足以再算一组原轴和试算。",
     _=>"没有可以复验的降档。"
    },"warning");
    End();return;
   }
   Note("固定选档时的调整，用另外 "+tested+" 组种子配对比较。复验期间不再调整数值。");
   Add("<p class=note>"+string.Join("，",v["changes"].AsArray().Select(c=>
    who(c,false)+" "+Signed(c["points"].D())+" 个百分点"))+"。</p>");
   Note(v["stable"].I()+" / "+tested+" 组保住原有时点和动作。"+v["incomplete"].I()+" 组原轴未放全，"+
    v["regressions"].I()+" 组出现新的问题。"+v["lowerSamples"].I()+" 组 DPS 下降，平均变化 "+
    Num(v["deltaDps"].D(),"+#,##0.##;-#,##0.##;0")+"。",v["passed"].Yes()&&v["lowerSamples"].I()==0?"ok":"warning");
   if(tested<v["requested"].I())Note("预算内未跑满请求的 "+v["requested"].I()+" 组，不能按全部通过处理。","warning");
   BeginTable("新种子逐组对照","种子","爆发次数 原轴 → 试算","结果","首处变化","原轴 DPS","试算 DPS","DPS 变化");
   foreach(var pair in v["pairs"].AsArray()){
    var first=pair["first"];
    var problem=pair["risks"]?.At(0)?.Str() switch{
     "原有爆发推迟"=>"爆发推迟","原有爆发等能量更久"=>"等能量变长","已有动作未执行"=>"动作缺失",
     "新增未命中"=>"新增未命中","新增打断"=>"新增打断","倒下次数增加"=>"倒下次数增加",
     "原有爆发失去命中"=>"爆发未命中","开局面板存在其他联动变化"=>"面板联动",_=>"新增阻塞"};
    string state=pair["regression"].Yes()?problem:pair["baselineIncomplete"].Yes()?"原轴未放全":
     pair["deltaDps"].D()<0?"时点保留，掉伤":"通过";
    string spot=first==null?"—":EnergySpot(first)+
     (first["before"]==null?"":"<br><small>"+EnergyChange(first)+"</small>");
    Tr("",EnergySeed(pair["seed"]),pair["before"].I()+" → "+pair["actual"].I()+" / "+pair["expected"].I(),
     Span(state,pair["safe"].Yes()&&pair["deltaDps"].D()>=0?"up":"down"),spot,
     Num(pair["baseDps"].D(),"#,##0.00"),Num(pair["trialDps"].D(),"#,##0.00"),
     Span(Num(pair["deltaDps"].D(),"+#,##0.##;-#,##0.##;0"),Tone(pair["deltaDps"].D())));
   }
   EndTable();
   Note("次数仅统计试降队员在所选范围内的爆发。其他队员原有的动作、爆发时点和整队 DPS 也逐组核对。");
   End();
  }
  void EnergyBody(J data,bool named){
   var s=data?["summary"];var e=s?["energy"];
   if(s?["focus"].Str()!="energy"||e?["seeds"] is not Arr seeds||seeds.Count is <1 or >5||
    e["team"] is not Arr team||data["rows"] is not Arr rows||s["samples"].I()!=seeds.Count||
    rows.Count>224||rows.Any(r=>r["kind"].Str()!="energy"||
     (r[r["trial"].Yes()?"pairs":"samples"] as Arr)?.Count!=seeds.Count))
    throw new InvalidDataException("缺少完整的充能诊断记录，请重新分析。");
   var roster=team.Concat(e["unplanned"] as Arr??new Arr()).ToDictionary(m=>m["slot"].I());
   string Who(J x,bool level=false){
    int slot=x["slot"].I();var m=roster.GetValueOrDefault(slot);
    string role=named&&m?["name"]!=null?m["name"].Str():slot+" 号位";
    return H(role)+(level&&m?["level"]!=null?" <span class=neutral>Lv."+m["level"].I()+"</span>":"");
   }
   bool lower=e["lower"].Yes();
   int planned=e["planned"].I(),cast=e["cast"].I(),lacks=e["noEnergy"].I(),miss=e["unrequested"].I();
   var joint=e["joint"];var changes=joint?["changes"] as Arr;
   bool together=changes is {Count:>1}&&joint["passed"].Yes();
   var trials=rows.Where(r=>r["trial"].Yes()&&!r["joint"].Yes()).OrderBy(r=>r["slot"].I()).ThenBy(r=>Math.Abs(r["points"].D())).ToList();
   var bursts=rows.Where(r=>!r["trial"].Yes()).ToList();
   bool zero=s["initialEnergy"] is Arr opening&&opening.Count>0&&opening.All(v=>v.D()==0);
   var verification=e["validation"] as Obj;
   int tested=verification?["tested"]?.I()??0;
   if(verification!=null){
    var pairs=verification["pairs"] as Arr;
    bool invalid=!lower||verification["requested"].I() is <1 or >16||tested<0||tested>verification["requested"].I()||
     (pairs?.Count??0)!=tested||tested>0&&(
      verification["changes"] is not Arr {Count:>0}||
      pairs.Any(p=>p["seed"]==null)||pairs.Select(p=>EnergySeed(p["seed"])).Concat(seeds.Select(EnergySeed)).Distinct().Count()!=tested+seeds.Count||
      pairs.Count(p=>p["safe"].Yes())!=verification["stable"].I()||
      verification["passed"].Yes()!=(verification["stable"].I()==verification["requested"].I()));
    if(invalid)throw new InvalidDataException("充能另验的样本不完整或重复，请重新分析。");
   }
   bool unsafeTrial=tested>0&&!verification["passed"].Yes();
   string title=unsafeTrial?"新种子复验未全部通过，请先核对差异":
    tested>0&&verification["lowerSamples"].I()>0?"新种子复验有 "+verification["lowerSamples"].I()+" 组 DPS 下降":
    planned==0?"所选范围没有元素爆发":
    together&&joint["lowerSamples"].I()>0?"合测爆发未推迟，"+joint["lowerSamples"].I()+" 组 DPS 下降":
    together?changes.Count+" 人同时下调，原有爆发均未推迟":
    joint!=null?"多人同时下调未通过复测":
    lacks>0?lacks+" 次爆发缺能未放出":miss>0?miss+" 次爆发还没轮到":
    cast<planned?"有爆发未能施放，先核对受阻原因":
    e["shortages"].I()>0||e["cooldowns"].I()>0?"爆发全部放出，部分需要等待":"所选爆发全部放出";
   Intro(title,planned==0?"请核对队员、轮次和步骤，或在排轴中添加爆发。":
    lower?"保持其他词条与操作不变，逐档检查能量和出手时间。通过的档位只适用于本次排轴与样本。":
     "先核对爆发判定时的能量，再检查接球时间和冷却。后续没轮到的动作单独统计。",
    (lower?"降充能复测":"爆发与回能")+"　·　"+s["duration"].I()+" 秒　·　"+seeds.Count+" 组种子"+(zero?"　·　零能量开局":"")+
    (named?"　·　保留名称":"　·　匿名"));
   double diff=joint?["deltaDps"]?.D()??0;
   Stats(("原轴施放 / 计划",cast+" / "+planned,"合计 "+seeds.Count+" 组",cast<planned?"down":"up"),
    ("缺能未放",lacks+" 次","另有 "+miss+" 次未轮到",lacks>0?"down":""),
    ("遇到缺能",e["shortages"].I()+" 次","另计冷却等待 "+e["cooldowns"].I()+" 次，可重叠",""),
    ("原轴平均 DPS",Num(e["baseDps"].D(),"#,##0.00"),joint==null?"全队模拟均值":
     diff==0?"多人合测均值不变":"多人合测变化 "+Signed(diff),Tone(diff)));
   if(planned==0)return;
   Section("team","队员与充能效率",lower?"每人只列已测通过的最大降幅。选中一人的结果时，其他人保持原面板。":
    "只列改善施放且未损失原动作的试算档位。充能变化以百分点计算。");
   BeginTable("按队员查看","队员","原轴施放 / 计划","缺能未放","开局充能","试算充能","变化（百分点）","单人 DPS 变化");
   foreach(var m in team.OrderBy(r=>r["slot"].I()))
    Tr("",Who(m,true),m["cast"].I()+" / "+m["planned"].I(),m["noEnergy"].I().ToString(),
     ER(m["initialER"]),m["trialER"]==null?"—":Span(ER(m["trialER"]),m["lowerSamples"].I()>0?"down":"up"),
     m["points"]==null?"—":Signed(m["points"].D()),m["deltaDps"]==null?"—":DeltaDps(m["deltaDps"]));
   EndTable();
   if(e["unplanned"] is Arr absent&&absent.Count>0)
    Add("<p class=note>"+string.Join("、",absent.Select(a=>Who(a)))+" 在所选范围没有爆发，未估算充能。</p>");
   if(unsafeTrial)Note("上表仅为选档结果。复验未全部通过，请勿直接按表降档。","warning");
   else if(together&&joint["lowerSamples"].I()>0)Note("多人同时下调后，原有爆发均未推迟，但最差一组 DPS 减少 "+
    Num(-joint["worstDelta"].D(),"#,##0.##")+"。请比较换装后的实际收益。","warning");
   else if(joint!=null)Note(together?"上述 "+changes.Count+" 人同时下调已通过配对复测。请在换装后按新面板复算。":
    "单项通过的档位同时使用时出现问题，请保留原配置。",together?"ok":"warning");
   else if(team.Count(m=>m["points"]!=null)>1)Note("各人的试算相互独立，未同时复测。请勿直接合用。","warning");
   if(team.Any(m=>m["lowerSamples"].I()>0))
    Note("有队员单独调整充能时出现掉伤。部分武器、套装和技能的效果与充能有关，保持出手时点仍可能损失伤害。","warning");
   if(trials.Count>0)Note("本页只变动充能，未计入实际换装时其他词条的增减。未试过的档位不作保证。");
   if(s["conditions"]?["checkEnergy"].Yes()==true||s["conditions"]?["zeroEnergy"].Yes()==true)
    Note("本次仅在试算副本中启用了能量限制"+(zero?"并从零能量开始。":"。"));
   End();
   static string DeltaDps(J x)=>Span(Num(x.D(),"+#,##0.##;-#,##0.##;0"),Tone(x.D()));
   if(trials.Count>0){
    Section("trials","逐档对照","每档独立复算。若出手有变化，列出首个出现变化的样本。DPS 变化按全部配对样本取平均。");
    BeginTable("逐档对照","队员","试算充能","结果","首处变化","原轴 → 试算","当时缺能","平均 DPS 变化");
    foreach(var r in trials){
     var first=r["pairs"].AsArray().FirstOrDefault(p=>p["first"]!=null);
     var change=first?["first"];
     var spot=change==null?"—":EnergySpot(change)+"<br><small>种子 "+EnergySeed(first["seed"])+"</small>";
     bool good=r["passed"].Yes()&&r["lowerSamples"].I()==0;
     Tr(good&&r["preferred"].Yes()?"highlight":"",Who(r),ER(r["panel"]),Span(EnergyStatus(r),good?"up":"down"),
      spot,EnergyChange(change),EnergyGap(change?["gap"]),DeltaDps(r["deltaDps"]));
    }
    EndTable();
    if(trials.Any(t=>t["pairs"].AsArray().Any(p=>p["first"]?["gap"]?.D() is >0 and <.01)))
     Note("能量差距小于 0.01 时，显示面板可能已四舍五入到满值。施放按实际读数判定。","warning");
    if(joint?["pairs"] is Arr pairs){
     Add("<h3>多人同时下调</h3>");
     BeginTable("多人合测","种子","原有爆发变化","原轴 → 合测","后续受阻","DPS 变化");
     foreach(var p in pairs){
      var c=p["first"];var blocked=p["newBlock"];
      Tr("",EnergySeed(p["seed"]),c==null?"未变化":Who(c)+" · "+EnergySpot(c),EnergyChange(c),
       blocked!=null?EnergySpot(blocked):p["risks"] is Arr {Count:>0}?"有代价":"—",DeltaDps(p["deltaDps"]));
     }
     EndTable();
    }
    End();
   }
   if(verification!=null)EnergyValidation(verification,Who);
   Section("burst","原轴爆发记录","每次爆发优先展示未放出或等待较久的样本。能量读数取自施放判定，接球和溢出统计至等待结束。");
   if(bursts.Count*seeds.Count<planned)Note("明细已截短，顶部汇总覆盖所选范围的全部计划爆发。","warning");
   BeginTable("原轴爆发记录","队员","步骤","施放组数","判定 / 施放","当时资源 / 消耗","结果","缺能 / 冷却（帧）");
   foreach(var r in bursts){
    var a=r["observed"];
    string when=a==null?"—":Frame(a["frame"].I())+" / "+Frame(a["start"].I(-1));
    string reading=a?["value"]==null||a["waived"].Yes()?"—":EnergyGap(a["value"])+" / "+EnergyGap(a["cost"]);
    Tr("",Who(r),EnergySpot(r),r["samples"].AsArray().Count(x=>x["start"]!=null)+" / "+seeds.Count,when,reading,
     Span(EnergyStatus(r),a==null?"neutral":a["start"]==null?"down":""),
     a==null?"—":(a["ordinary"].Yes()?a["energyFrames"].I().ToString():"—")+" / "+a["cdFrames"].I());
   }
   EndTable();End();
   var receipts=bursts.Where(r=>r["observed"]?["income"]!=null).ToList();
   if(receipts.Count>0){
    Section("income","接球与回能","统计自上次扣能后或开局以来的实收值。溢出为未存入的部分，不能再加到实收中。");
    BeginTable("接球与回能","队员","步骤","种子","前台接球","后台接球","其他回能","额外消耗","溢出","最近入账");
    foreach(var r in receipts){
     var a=r["observed"];var income=a["income"];var last=income["last"];
     string Value(string k)=>Num(income[k].D(),"0.###");
     Tr("",Who(r),EnergySpot(r),EnergySeed(a["seed"]),Value("active"),Value("off"),Value("other"),
      Value("spent"),Value("overflow"),last==null?"—":Frame(last["frame"].I())+
       (named?"<br><small>"+H(last["source"].Str())+"</small>":""));
    }
    EndTable();End();
   }
   Section("method","复测条件","种子 "+string.Join("、",seeds.Select(EnergySeed))+"。同一组使用相同种子比较原轴与试算。");
   if(!zero&&s["initialEnergy"] is Arr initial)Note("开局能量按队伍顺序为 "+string.Join("、",initial.Select(v=>v.D()<0?"默认满能":Num(v.D(),"0.###")))+"。");
   if(seeds.Count==1)Note("仅有一组样本。换装前建议用多组种子再试。","warning");
   Note("试算时会检查原有动作、爆发时点、未命中、打断与倒下次数。换目标、调整开局能量或改变动作顺序后请重新分析。");
   End();
  }
 }
}
