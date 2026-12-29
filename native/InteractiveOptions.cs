namespace Rotation;
using static InputTape;

partial class MainWin {
 sealed partial class InteractivePane {
  internal void Options(){
   if(!Editable||desk.Busy||desk.SectionBusy())return;
   var copy=desk.Plan.Copy();var t=copy["interactive"];
   var opt=Col(Section("录制与模拟"),Words("输入仅在交互画布获得焦点时生效。方向以正上方为 0°，顺时针为正。"),
    Labelled("固定种子",Number(copy,"fixedSeed",double.NaN)),Labelled("时长 / 秒",Number(copy,"duration",double.NaN,false)),
    Words("此处时长只改草稿。缩短后超出末帧的输入仍会保留。"),
    Labelled("上场队员",Pick(Enumerable.Range(0,Team.AsArray().Count).Select(Card),t["initial"].I(),i=>t["initial"]=i)),
    Labelled("循环间隔帧",NumberOf(t["cycleFrames"].I(),0,Last,n=>t["cycleFrames"]=(int)n)),
    Check("模拟技能的强制位移",copy["simulateDisplacement"]?.Yes()!=false,b=>copy["simulateDisplacement"]=b));
   int threshold=Threshold,window=Buffer;double speed=WalkSpeed;
   var bindingsCopy=new Dictionary<string,Key>(bindings);
   Add(opt,Labelled("输入缓冲帧",NumberOf(window,0,120,n=>window=(int)n)),
    Labelled("长按门槛帧",NumberOf(threshold,1,240,n=>threshold=(int)n)),
    Labelled("行走米 / 秒",NumberOf(speed,.1,30,n=>speed=n,false)),
    Words("长按门槛、缓冲和行走速度用于新输入。确认前暂停不会累计按住时间。"));
   Add(opt,T("敌人行动",Blue,14,true),w.BehaviorControls(copy));
   if(copy["monster"]==null&&copy["enemyBlueprint"]==null){
    var rows=Col();
    var places=t["placement"] as Arr;
    bool enable=places!=null;
    int total=copy["targets"].I();
    var coords=new Arr();
    for(int i=0;i<5;i++){
     var x=places?.At(i);
     double radius=copy["radius"].D();
     double pos=Math.Ceiling(i/2d)*(i%2==1?1:-1)*radius*2.01;
     coords.Add(x?.Copy()??new Obj{{"x",pos},{"y",copy["distance"].D()},{"radius",radius}});
    }
    void Place(){
     rows.Children.Clear();
     if(!enable){Add(rows,Words("使用「队伍与环境」中的目标距离和半径。"));return;}
     Add(rows,Labelled("目标数量",NumberOf(total,1,5,n=>{total=(int)n;Place();})));
     Add(rows,Words("编号          X / 米                 Y / 米                  半径 / 米"));
     for(int i=0;i<total;i++){
      var place=coords[i];
      Add(rows,Wrap(T("  "+(i+1)+"    ",White,12,true),NumberOf(place["x"].D(),-200,200,n=>place["x"]=n,false,108),
       NumberOf(place["y"].D(),-200,200,n=>place["y"]=n,false,108),Number(place,"radius",105,false)));
     }
    }
    Place();
    Add(opt,Section("目标布置"),Check("为每根木桩指定位置与半径",enable,b=>{enable=b;Place();}),rows);
    setPlacement=()=>{
     WorkWritePlacement(copy,enable?new Arr(coords.Take(total).Select(n=>n.Copy()).ToArray()):null);
    };
   }else setPlacement=null;
   J sweep=t["sweep"]??new Obj{{"mode","original"}};
   string[] modes=["original","sample","swept"];
   var edit=Col();
   void SweepChanged(int v){
    sweep["mode"]=modes[v];edit.Children.Clear();
    if(v==0){Add(edit,Words("内置桑多涅的重击从角色位置向前判定，宽 3 米。解算时射程约 20 米，功率过载时约 14 米。扫射和六命追加暂按冷凝射线估算。自定义节点沿用自身范围。那维莱特 spin=1 仍为理想环扫近似。"));return;}
    Add(edit,Words("实验选项。分离目标没有足够实测，以下数值不能当作正式服逐帧结论。桑多涅单束对同一实例只计一次。",Gold));
    void Field(string k,string title,double d,double low,double high,bool integer=true){
     Add(edit,Labelled(title,NumberOf(sweep[k].D(d),low,high,n=>{if(integer)sweep[k]=(int)n;else sweep[k]=n;},integer),188));
    }
    Field("fire","桑多涅 · 扫射有效帧",1,1,60);Field("beam","冷凝射线有效帧",1,1,60);
    Field("overdrive","功率过载有效帧",1,1,60);Field("width","宽度 / 米",3,.1,30,false);
    bool uniform=sweep["length"]!=null;
    double length=sweep["length"].D(SandroneBlueprint.BeamLength);
    var range=Labelled("统一射程 / 米",NumberOf(length,.1,100,n=>{
     length=n;if(uniform)sweep["length"]=n;
    },false),188);
    range.Visibility=uniform?Visibility.Visible:Visibility.Collapsed;
    Add(edit,Check("桑多涅 · 统一指定各段射程",uniform,b=>{
     uniform=b;range.Visibility=b?Visibility.Visible:Visibility.Collapsed;
     if(b)sweep["length"]=length;else sweep.AsObject().Remove("length");
    }),range,Words("关闭后沿用各段射程。内置桑多涅解算时约 20 米，功率过载时约 14 米。"),
     Check("桑多涅 · 对照旧版，起点后移 7.5 米",sweep["originalOffset"].Yes(),b=>sweep["originalOffset"]=b),
     Words("旧版对照默认统一为 15 米。手动指定射程优先。"));
    Field("waterInterval","那维莱特 · 同目标间隔帧",24,1,600);
    int rule=sweep["perWave"].Yes()?2:sweep["waterFinish"].Yes()?1:0;
    Add(edit,Labelled("水柱判定",Pick(["逐目标间隔","逐目标间隔 + 自然收招","每段各命中一次"],rule,i=>{
     sweep["perWave"]=i==2;sweep["waterFinish"]=i==1;
    }),94),Words("自然收招只在喷射正常结束时检查最后的范围。提前停止不追加命中。旧节点副本需接入「发射攻击 → 自然收招」。仍待实测。"));
   }
   int mode=Math.Max(0,Array.IndexOf(modes,sweep["mode"].Str()));SweepChanged(mode);
   Add(opt,Section("扫动施法"),Pick(["原判定","实验 · 帧采样","实验 · 连续扫过"],mode,SweepChanged),edit);
   J sight=t["sight"]??new Obj();
   var more=Col();
   string[] marks=["","sample","swept"],streams=["","dynamic","fixed"];
   var markFields=Col();var volleyFields=Col();
   void SightFields(StackPanel dest,string name,double angle,double radius){
    Add(dest,Labelled("完整视角 / 度",NumberOf(sight[name+"Angle"].D(angle),.1,360,n=>sight[name+"Angle"]=n,false),188),
     Labelled("选取半径 / 米",NumberOf(sight[name+"Radius"].D(radius),.1,120,n=>sight[name+"Radius"]=n,false),188));
   }
   SightFields(markFields,"mark",50,25);
   SightFields(volleyFields,"volley",60,10);
   int markMode=Math.Max(0,Array.IndexOf(marks,sight["mark"].Str()));
   void ShowMark(int v){sight["mark"]=marks[v];markFields.Visibility=v==0?Visibility.Collapsed:Visibility.Visible;}
   void ShowVolley(bool v){sight["volley"]=v;volleyFields.Visibility=v?Visibility.Visible:Visibility.Collapsed;}
   ShowMark(markMode);ShowVolley(sight["volley"].Yes());
   Add(more,Words("实验近似。以敌人中心点为准，角度和半径可调。虚线扇形只用于辅助瞄准。",Gold),
    Labelled("纳西妲 · 长按战技",Pick(["原判定","逐帧入框","连续扫过"],markMode,ShowMark),175),markFields,
    Words("按首次入框顺序取得最多 8 个敌人。松开后不再添加目标，点按沿用原判定。"),
    Check("恰斯卡 · 空框跳过装填，击发时锁定",sight["volley"].Yes(),ShowVolley),volleyFields,
    Words("沿用每一枚子弹的原装填帧，不自动延长蓄力时间。"),
    Labelled("希格雯 · 元素爆发",Pick(["原判定","每段取朝向","固定起手方向"],Math.Max(0,Array.IndexOf(streams,sight["stream"].Str())),v=>sight["stream"]=streams[v]),175),
    Words("保留原有伤害段数和间隔。转向只改变各段覆盖的目标。"));
   bool HasSight()=>sight["mark"].Str()!=""||sight["volley"].Yes()||sight["stream"].Str()!="";
   Add(opt,new Expander{Header="取景与击发  ·  实验",Content=more,IsExpanded=HasSight(),Margin=M(5,9)});
   var controls=Col();
   var pool=Enumerable.Range((int)Key.A,26).Select(i=>(Key)i).Concat([Key.LeftShift,Key.Space]).ToArray();
   foreach(var pair in bindings){
    Add(controls,Labelled(pair.Key,Pick(pool.Select(k=>k==Key.LeftShift?"Shift":k.ToString()),Array.IndexOf(pool,pair.Value),i=>bindingsCopy[pair.Key]=pool[i])));
   }
   Add(opt,new Expander{Header="交互按键",Content=controls,Margin=M(5,9)},Words("鼠标左键点按或长按，右键选择，1 至 4 切换队员。其他区域的快捷键不会改变。"));
   if(!Form("交互排轴设置",opt,"更新并重算",545,735,()=>bindingsCopy.Values.Distinct().Count()==bindingsCopy.Count?null:"按键有冲突，请为每种操作选择不同按键。"))return;
   setPlacement?.Invoke();setPlacement=null;
   if(sweep["mode"].Str()=="original")t.AsObject().Remove("sweep");else t["sweep"]=sweep.Copy();
   if(HasSight())t["sight"]=sight.Copy();else t.AsObject().Remove("sight");
   Threshold=threshold;Buffer=window;WalkSpeed=speed;
   foreach(var pair in bindingsCopy)bindings[pair.Key]=pair.Value;
   StoreKeys();
   if(J.DeepEquals(copy,desk.Plan)){desk.Message("已保存交互操作设置。");return;}
   Run(async()=>{await desk.Replace(copy,Math.Min(desk.Frame,InputTape.Length(copy)),"交互设置已更新");map.Fit();});
  }
  Action setPlacement;
 }
}
