namespace Rotation;

sealed partial class LunarisDesk {
 readonly DataGrid life=Table(("角色","Name",95),("记录上限","Source",91),("本地开场","Start",93),
    ("差值","Delta",68),("无副词条","Floor",96),("生命副词条","Bonus",151),("词条依据","Basis",111),("记录校准","Correction",96),("战斗中上限","Range",0));
 readonly DataGrid lifeEvents=Table(("角色","Name",108),("本地帧","Frame",84),("秒","Time",85),("当前生命 / 上限","Value",158),
    ("生命比例","Ratio",96),("当前变化","Delta",101),("上限变化","Cap",100),("同帧记录","Event",0));
 readonly TextBlock lifeHint=Para(""),eventHint=Para("");
 Arr fittedPanels;
 static readonly string[] sourceStats=["HP","ATK","DEF","Elemental Mastery","Crit Rate","Crit DMG","Energy Recharge"];
 UIElement HealthPage(){
    var top=Docked(life,Wrap(matchHp,lifeHint));
    var bottom=Docked(lifeEvents,Wrap(T("生命变化",Blue,14,true),eventHint));
    return Docked(Split(false,top,bottom,.44,72,72),bottom:Para(
      "五星 +20 候选符合强化规则和七项显示值。总量估算仅列出折合生命点数。更换队员或对应配装后，生命校准失效。"));
 }
 int ComparisonSlot(J sim,int i){
    if(sim?["names"] is not Arr names)return i;
    string name=Member(i);
    var match=Enumerable.Range(0,names.Count).Where(j=>names[j].Str()==name).ToArray();
    return match.Length==1?match[0]:-1;
 }
 void DisplayHealth(J sim){
    var team=record["team"].AsArray();
    var health=sim?["health"] as Arr;
    J State(int i){
       int slot=ComparisonSlot(sim,i);
       return slot>=0&&health!=null&&slot<health.Count?health[slot]:null;
    }
    double? Recorded(int i,int j){
       var stat=team[i]["stats"].AsArray().FirstOrDefault(s=>s["label"].Str()==sourceStats[j]);
       return stat==null?null:stat["value"].D()*(stat["percent"].Yes()?100:1);
    }
    string Sign(double value)=>value.ToString("+#,##0;-#,##0;0");
    var slots=Enumerable.Range(0,team.Count);
    int checkedRows=0,same=0;
    life.ItemsSource=slots.Select(i=>{
       var state=State(i);var changes=state?["changes"] as Arr;
       var panel=fittedPanels?[i];var hp=Recorded(i,0);
       var start=changes?.FirstOrDefault()?["max"];
       var delta="—";string range="—";
       if(hp!=null&&start!=null){
          checkedRows++;
          double d=start.D()-Math.Round(hp.Value,MidpointRounding.AwayFromZero);
          if(d==0)same++;
          delta=Sign(d);
       }
       if(changes?.Count>0){
          int low=state["low"]?.I()??changes.Min(c=>c["max"].I()),high=state["high"]?.I()??changes.Max(c=>c["max"].I());
          range=low==high?$"{low:N0}":$"{low:N0} – {high:N0}";
       }
       bool legal=panel?["legal"].Yes()==true;
       string bonus=panel==null||hp==null?"—":legal?$"{panel["hpPercent"].D():0.##}% + {panel["hpFlat"].D():0.##}":"≈ "+F(panel["hpSubstats"]);
       return new{Name=Member(i),Source=hp?.ToString("N0")??"—",Start=F(start),Delta=delta,Floor=F(panel?["hpFloor"]),
         Bonus=bonus,Basis=panel==null?"—":legal?"五星 +20 候选":"总量估算",
         Correction=state?["adjusted"].Yes()==true?"抵消双水":"—",Range=range};
    }).ToList();
    lifeHint.Text=checkedRows==0?"按开场生命上限核对，重新试算可查看本地变化。":
      $"开场相符 {same} / {checkedRows}    ·    "+(fittedPanels==null?"当前方案按实测结果显示，未重新估算装备。":"可取消勾选后重新试算，对照本地面板下限。");
    var points=slots.SelectMany(i=>(State(i)?["changes"] as Arr??new Arr()).Select(c=>(i,c)))
      .OrderBy(x=>x.c["frame"].I()).ThenBy(x=>x.i).ToArray();
    bool truncated=slots.Any(i=>State(i)?["count"].I()>64);
    if(points.Any(x=>x.c["frame"].I()>0))points=points.Where(x=>x.c["frame"].I()>0).ToArray();
    eventHint.Text=truncated?"单人最多列出前 62 次变化与最后一次。变化量按实际前一帧计算。":"本地首个样本，按血条整数显示。原记录只提供生命上限。";
    lifeEvents.ItemsSource=points.Select(item=>{
       var (i,c)=item;
       int f=c["frame"].I(),hp=c["hp"].I(),max=c["max"].I();
       return new{Name=Member(i),Frame="F"+f,Time=(f/60d).ToString("0.000"),Value=$"{hp:N0} / {max:N0}",
          Ratio=max>0?((double)hp/max).ToString("0.##%"):"—",Delta=f==0?"—":Sign(c["delta"].D()),
          Cap=f==0?"—":Sign(c["capDelta"].D()),Event=c["event"].Str()};
    }).ToList();
    panels.ItemsSource=slots.SelectMany(i=>statNames.Select((k,j)=>{
       double? want=Recorded(i,j),actual=State(i)?["initial"]?[j]?.D();
       string V(double? n)=>n.HasValue?n.Value.ToString("N2")+(j>=4?"%":""):"—";
       return new{Name=Member(i),Stat=k,Source=V(want),Value=V(actual),
         Delta=actual-want is double d?d.ToString("+0.00;-0.00;0.00")+(j>=4?" 个百分点":""):"—"};
    })).ToList();
 }
}
