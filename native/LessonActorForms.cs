namespace Rotation;

sealed partial class FrostDesk {
  UIElement Timing(int current,int limit){
    var op=operation;
    var caption=T("",Accent,12,true);
    var slider=Item("offset.slider",new Slider{Minimum=0,Maximum=limit-1,TickFrequency=5,SmallChange=1,LargeChange=5,
      IsMoveToPointEnabled=true,Margin=M(5,0),Value=N("offset",current),TickPlacement=TickPlacement.BottomRight});
    NumericField field=null;
    field=Item("offset",new NumericField(TextOf("offset",current.ToString(CultureInfo.InvariantCulture)),0,limit-1,true,
      v=>{int n=int.Parse(v,CultureInfo.InvariantCulture);Position(n);Field("offset",n,op);},104));
    var input=Labelled("发射偏移 / 帧",field);
    void Position(int i){
      field.Text=i.ToString(CultureInfo.InvariantCulture);slider.Value=i;
      caption.Text="起手 F1   →   命中 F"+(i+1)+"    ·    偏移 "+i+" 帧";
    }
    Position(N("offset",current));
    field.Accepted=()=>Position(N("offset",current));
    slider.ValueChanged+=(_,e)=>{
      int value=(int)Math.Round(e.NewValue);
      Position(value);Field("offset",value,op);
    };
    return Stack(Lineup(input,caption),slider);
  }
  void SimpleForms(StackPanel main){
    switch(Id){
      case "S1":
        main.Children.Add(Section("profile","角色与武器","保存草稿",()=>[
          Lineup(TypeIn("name","名称","",195),Choose("element","元素","hydro",95,("hydro","水"),("cryo","冰"),("pyro","火"),("anemo","风"),("geo","岩"),("dendro","草"),("electro","雷")),
            Choose("weapon","武器","SWORD",113,("SWORD","单手剑"),("BOW","弓"),("CATALYST","法器"),("CLAYMORE","双手剑"),("POLEARM","长柄武器"))),
          Lineup(Choose("asc","突破属性","cd",126,("cd","暴击伤害"),("cr","暴击率"),("em","元素精通")),
            Numeric("charges","战技次数",1,1,3),Numeric("cost","元素能量上限",60,1,100)),
          Para("90 级基础面板 · 其余等级沿用工坊初始曲线"),
          Lineup(Numeric("hp","基础生命值",12025,1,1000000,false,113),Numeric("atk","基础攻击力",287,1,5000,false),
            Numeric("def","基础防御力",762,1,5000,false),Numeric("bonus","突破累计 / %",19.2,0,100,false))
        ]));
        break;
      case "S2":
        main.Children.Add(Section("cast","动作入口与时间轴","挂载到所选槽位",()=>[
          Lineup(Choose("target","挂载槽","charge",143,("charge","重击 · Z"),("skill","元素战技 · E")),
            TypeIn("ability","技能名称","",146),Numeric("length","动作总帧",45,2,90)),
          Timing(12,60)
        ],"挂载后可在源图的「时间轴」页编辑回调。当前仅发射 1% 物理探针。"));
        break;
      case "S3":
        main.Children.Add(Section("scope","范围查询 → 判定命中","连接命中输入",()=>[
          Lineup(Numeric("radius","圆形半径 / 米",4,.1,20,false),Choose("probe","发射攻击的判定接收","candidates",219,
            ("candidates","选取对象 · 候选集合"),("area","判定命中 · 命中判定")))
        ],"试排依次检查近桩、远桩与半径边缘。也可以打开源图，在时点组中用 Shift + A 放置节点。"));
        break;
      case "S4":
        main.Children.Add(Section("request","同一击的两份请求","接入伤害与附着",()=>[
          Lineup(Numeric("ratio","1 级倍率 / %",100,1,500,false),Numeric("growth","每级增加",0,0,100,false),
            Choose("tag","攻击类型","normal",140,("normal","普通攻击"),("skill","元素战技"),("burst","元素爆发"))),
          Lineup(Choose("damage","伤害元素","physical",146,("physical","物理"),("cryo","冰元素"),("hydro","水元素")),
            Numeric("units","附着量 / 单位",0,0,4,false,130))
        ],"附着量为 0 时只接伤害。大于 0 时额外接入与伤害同元素的附着请求。"));
        break;
      case "S5" or "S6":
        if(Id=="S6"){
          main.Children.Add(Section("shift","技能时间轴 · 修改偏移","写入时点",()=>[Timing(20,60)]));
        }
        var rev=Hero["revision"].I();
        var old=Queue?["avatar"]?["revision"].I()??0;
        main.Children.Add(Part("练习库与队伍",
          Lineup(Label(Data["registered"].Yes()?"已注册 · 修订 "+rev:"当前草稿未注册",Data["registered"].Yes()?Green:Gold),
            Label(Queue==null?"队伍尚未加入角色":"队伍 · 修订 "+old,Queue==null||old!=rev?Gold:Blue)),
          Lineup(Command("register","保存并注册",!Data["registered"].Yes()),Command("enlist",Queue==null?"加入练习队伍":"更新队伍快照",Data["registered"].Yes()))));
        main.Children.Add(Actions(Axis,"试排 · 单木桩","axis",Id=="S6",false));
        if(State["late"].Yes())main.Children.Add(Lineup(Command("restore","还原初版并复放",true)));
        break;
    }
  }

  void MediumForms(StackPanel main){
    (string,string)[] callbacks=[("each","每个目标命中时"),("complete","全部结算完成后")];
    switch(Id){
      case "M1":
        for(int i=1;i<=3;i++){
          string op="a"+i;
          main.Children.Add(Section(op,"A"+i+" · 第 "+i+" 段","挂载此段",()=>[
            Lineup(Numeric(op+".offset","命中偏移 / 帧",10,1,19),Numeric(op+".ratio","初始倍率 / %",80,10,500,false))
          ]));
        }
        break;
      case "M2":
        main.Children.Add(Section("stock","战技 · 写入资源","声明并接入加层",()=>[
          Lineup(Choose("scope","霜印归属","local",160,("local","仅当前技能"),("shared","同一角色共享")),Numeric("cap","上限",2,1,10),Numeric("gain","每次加层",1,1,5)),
          Lineup(Choose("callback","结算时机","complete",190,callbacks))
        ]));
        main.Children.Add(Section("spend","重击 · 读取同一声明","挂载计数版重击",()=>[
          Lineup(Choose("spendTiming","消耗 1 层的时机","complete",190,callbacks))
        ],"重击会使用上方的归属和上限。如改过声明，记得同时更新两个技能。"));
        break;
      case "M3":
        main.Children.Add(Section("branch","从计数版分出强化版","另存并挂载强化版",()=>[
          Lineup(Choose("snapshot","何时判断","none",156,("none","选择采样时点"),("live","实际命中时"),("start","动作起手时")),
            Numeric("extra","强化倍率 / %",100,10,500,false),
            Choose("spendTiming","何时扣层","each",179,callbacks))
        ],"练习保留计数版重击的副本。验收在起手后插入清层事件，检查已经确定的本段不被改写。"));
        if(State["counter"]!=null&&State["applied.branch"].Yes())
          main.Children.Add(Lineup(Command("counter","恢复计数版重击")));
        break;
      case "M4":
        main.Children.Add(Section("c1","C1 · 随命座挂载的修正","挂载常驻修正",()=>[
          Lineup(Numeric("permanent","元素精通",30,1,500))
        ]));
        main.Children.Add(Section("boost","E · 满足一命时创建 Buff","接入创建和移除分支",()=>[
          Lineup(Numeric("limited","元素精通",15,1,500),Numeric("life","持续帧",60,1,600))
        ],"重施时刷新一份。战技参数 clear=1 会沿实例引用主动移除。"));
        break;
      case "M5":
        UIElement Expose(string key,string title,double value)=>Lineup(
          Numeric(key,title,value,1,500,false,115),Choose(key+".unit","单位","number",107,
            ("number","无量纲"),("percent","百分比"),("integer","整数")),
          TypeIn(key+".hint","挂载处的提示","",212,110));
        main.Children.Add(Section("publish","组输入与挂载覆盖","接入三项公开输入",()=>[
          Expose("rate","战技基础倍率",100),Expose("gain","霜印获取量",1),Expose("extra","强化重击倍率",100)
        ],"在组外填写输入提示。改默认值的校准试验只修改副本。"));
        break;
      case "M6":
        main.Children.Add(Actions(Axis,"自编训练轴","axis",false,false));
        main.Children.Add(Part("检查顺序",Para("单木桩 → 双木桩 → 12 米远桩 → 中途切换同模板队员。通过后到「排错」处理故障，再到「试排」绘制曲线。")));
        break;
    }
  }

  void HardForms(StackPanel main){
    switch(Id){
      case "D1":
        foreach(bool high in new[]{false,true}){
          string op=high?"high":"low";
          main.Children.Add(Section(op,(high?"高空":"低空")+"下落攻击","挂载下落攻击",()=>[
            Lineup(Numeric(op+".offset","坠地偏移 / 帧",20,1,59),Numeric(op+".ratio","倍率 / %",100,1,500,false))
          ]));
        }
        main.Children.Add(Section("roster","固有天赋和命座槽","登记所需入口",()=>[
          Lineup(Label("两条固有天赋 · 突破 1 和 4 阶"),Numeric("count","命座总数",1,1,6))
        ]));
        main.Children.Add(Section("burst","元素爆发 · 凝霜结界","挂载 Q",()=>[
          Lineup(Numeric("cost","所需能量",60,1,100),Numeric("cd","冷却帧",600,1,3000))
        ]));
        break;
      case "D2":
        main.Children.Add(Section("zone","施放成功 → 创建领域","接入领域组",()=>[
          Lineup(Numeric("life","持续帧",180,1,1800),Numeric("radius","圆形半径 / 米",4,.1,20,false),
            Choose("anchor","锚点","0",190,("0","固定在创建位置"),("1","跟随持有者")))
        ],"周期依附同一实例。验收还会让能量不足的角色尝试施放，并在成功后请求冲刺与重施。"));
        break;
      case "D3":
        main.Children.Add(Section("pulse","领域组 · 定时与每轮结算","连入脉冲攻击",()=>[
          Lineup(Numeric("first","首次延迟 / 帧",15,1,300),Numeric("gap","间隔 / 帧",30,1,300),Numeric("rate","1 级倍率 / %",100,1,500,false))
        ],"内部周期由领域创建时启动。每次遍历后查找当前圈内存活的敌人，一轮只发射一份请求。"));
        break;
      case "D4":
        main.Children.Add(Section("share","成员进入 → 绑定领域修正","按实例绑定",()=>[
          Lineup(Numeric("em","前台元素精通",40,1,500),
            Choose("stack","不同来源重叠时","max",171,("max","同组取最高值"),("sum","同组相加"),("unique","同组只计一份")))
        ],"绑定时捕获数值。成员离开自动撤回该实例，其他领域不受影响。"));
        break;
      case "D5":
        main.Children.Add(Section("forms","普攻起手时确定形态","接入三段形态与衔接",()=>[
          Lineup(Numeric("form","境内倍率 / %",100,10,500,false),Numeric("cancel","可衔接冲刺 / 帧",29,1,29))
        ],"进入、离开和到期都会重置下一次普攻段数。已发射的命中保留起手形态。"));
        break;
      case "D6":
        main.Children.Add(Section("passive","天赋与命之座 · 课程表","按槽位挂载并连接触发条件",()=>[
          Lineup(Numeric("a1","首次有效脉冲 / 层",0,0,5),Numeric("a4","满层附加值",50,1,1000)),
          Para("C1 沿用中等课的常驻修正和限时增益。"),
          Lineup(Numeric("c2","C2 上限增加",0,0,10),Numeric("c3","C3 战技等级",1,1,5),Numeric("c4","C4 首次回能",4,1,60)),
          Lineup(Numeric("c5","C5 爆发等级",1,1,5),Numeric("c6","C6 倍率 / %",50,1,500),Numeric("delay","追击延迟 / 帧",6,1,120))
        ],"追加攻击另有发射入口。用攻击来源和父命中排除它自身，双桩应共用一次结算。"));
        break;
      case "D7":
        main.Children.Add(Section("group","封装节点组 · 暴露独立参数","按职责封装并公开",()=>[
          Lineup(Numeric("radius","半径 / 米",6,.1,20,false),Numeric("first","首轮延迟 / 帧",30,1,300),
            Numeric("gap","间隔 / 帧",60,1,300),Numeric("rate","倍率 / %",100,1,500,false))
        ],"保留原图的执行顺序。实测会单独覆盖四个参数，随后到排错页检查 F331。"));
        break;
      case "D8":
        main.Children.Add(Section("title","交付名称","更新命名",()=>[
          Lineup(TypeIn("roleTitle","角色名称",Hero["name"].Str()),TypeIn("label","爆发源图",Package["sources"]?["burst"]?["name"].Str()))
        ]));
        main.Children.Add(Actions(Axis,"训练轴 · 甲零命，3 米单桩","axis",false,false));
        main.Children.Add(Actions(Second,"验证轴 · 六命双桩，乙初始能量 59","second",false,true));
        var note=Item("cause",Box(TextOf("cause"),changed:v=>Field("cause",v,"axis")));
        note.MinHeight=69;note.MaxLength=500;note.TextWrapping=TextWrapping.Wrap;
        main.Children.Add(Part("排错记录",Para("写下首差帧、修复原因和防止复发的检查。毕业包会保存这份记录。"),
          note,Data["fixNote"]==null?null:Para("上一节的记录　"+Data["fixNote"].Str(),Blue)));
        break;
    }
  }

  UIElement Actions(Arr steps,string title,string id,bool readOnly,bool pair){
    void Refresh(){
      Invalidate();Render();lab.Changed();
    }
    var rows=Wrap();
    if(steps.Count==0)rows.Children.Add(Label("空白排轴 · 点击下方动作追加",Gold));
    for(int i=0;i<steps.Count;i++){
      int index=i;var step=steps[i];
      string mark=step["key"].Str() switch{"skill"=>"E","charge"=>"Z","attack"=>"A","burst"=>"Q",_=>"?"};
      int times=step["times"].I();
      string description=(pair?(step["who"].I()==1?"乙 ":"甲 "):"")+mark+(times>1?" ×"+times:"");
      if(i>0)rows.Children.Add(Label("→"));
      if(readOnly)rows.Children.Add(T(description,Accent,14,true));
      else{
        var remove=Item(id+".remove."+i,Btn(description+"  ×",()=>{steps.RemoveAt(index);Refresh();},false,"从练习轴移除此动作"));
        remove.Foreground=B(step["who"].I()==1?Gold:Accent);rows.Children.Add(remove);
      }
    }
    var keys=Wrap();
    if(!readOnly){
      foreach(int who in pair?new[]{0,1}:new[]{0}){
        foreach(var (key,tag) in new[]{("skill","E"),("charge","Z"),("attack","A"),("burst","Q")}){
          var add=Item(id+"."+who+"."+key,Btn("＋ "+(pair?(who==1?"乙 ":"甲 "):"")+tag,()=>{
            if(steps.Count==12){Message("练习轴最多 12 步。可先移除多余动作。",Gold);return;}
            steps.Add(FrostTrials.Step(key,1,who));Refresh();
          }));
          if(who==1)add.Foreground=B(Gold);
          keys.Children.Add(add);
        }
      }
      if(steps.Count>0)keys.Children.Add(Item(id+".clear",Btn("清空",()=>{steps.Clear();Refresh();})));
    }
    return Part(title,rows,keys,readOnly?Para("复用上次验证过的原轴。"):null);
  }
}
