namespace Rotation;

partial class MainWin {
 internal Dictionary<string,string> CharacterChoices()=>AtomicGrowth.ActorIds.OrderBy(id=>Name(id)).ToDictionary(id=>id,id=>Name(id));
}

sealed partial class BlueprintPane {
 void SharedProperties(BlueprintNode n){
   void Label(string text,FrameworkElement value)=>props.Children.Add(Labelled(text,value,80));
   void Choice(string text,string[] keys,string[] names,string v,Action<string> set)=>Label(text,Pick(names,Math.Max(0,Array.IndexOf(keys,v)),i=>s.Edit(()=>set(keys[i]))));
   void Options(string name,Dictionary<string,string> keys,string v,Action<string> set)=>Choice(name,keys.Keys.ToArray(),keys.Values.ToArray(),v,set);
   void Num(string text,double value,double lo,double hi,bool whole,Action<double> set)=>Label(text,new NumericField(Blueprint.Fmt(value),lo,hi,whole,v=>{
     if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var x))s.Edit(()=>set(x),false);
   },112));
   void Field(string name,string value,Action<string> set){
     var field=Box(value??"");
     field.LostKeyboardFocus+=(_,_)=>{var v=field.Text.Trim();if(v!=value)s.Edit(()=>set(v),false);};
     Label(name,field);
   }
   void CheckField(string label,bool v,Action<bool> set)=>props.Children.Add(Check(label,v,x=>s.Edit(()=>set(x))));
   void Note(string text)=>props.Children.Add(Para(text,Dim));
   void Numbers(){
     Field("各项",string.Join(", ",n.Table.Select(Blueprint.Fmt)),v=>{
       var values=new List<double>();
       foreach(var x in v.Split([',','，',' ','\t','\n'],StringSplitOptions.RemoveEmptyEntries)){
        if(!double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out var num)||!double.IsFinite(num)){
         Tell("请用逗号分隔各个数值。",Gold);return;
        }
        values.Add(num);
       }
       n.Table=values;
     });
   }
   void Stat(string k){
    if(k=="partyTrait"){Field("特性名",n.Stat,v=>n.Stat=v);Note("读取「启用特性 → 自定义队伍特性」声明的名称。求和可统计符合条件的角色人数。");}
    if(k is "base" or "stat" or "nonExtra")Choice("属性",Blueprint.Stats,Blueprint.Stats.Select(StatName).ToArray(),n.Stat,x=>n.Stat=x);
    if(k=="constructKind"){Options("岩造物",SharedNodes.Constructs,n.Stat,v=>n.Stat=v);Note("对岩造物集合或创建事件的实际目标按类型判断。");}
    if(k=="constructDistance"){Options("岩造物",SharedNodes.Constructs,n.Stat,v=>n.Stat=v);Note("按对象所在位置计算，单位为米。没有对应岩造物或对象位于后台时返回 -1。");}
    if(k=="characterKey"){
     var actors=w.CharacterChoices();
     if(!string.IsNullOrEmpty(n.Stat))actors.TryAdd(n.Stat,n.Stat);
     if(actors.Count!=0)Options("角色",actors,n.Stat,v=>n.Stat=v);
     else Field("角色编号",n.Stat,v=>n.Stat=v);
     Note("按战斗对象的自身编号或工坊里的效果判定身份匹配，队伍中的位置不影响结果。");
    }
    if(k is "weaponParam" or "hasWeaponParam"){
      Field("武器参数名",n.Stat,x=>n.Stat=x.Trim());
      Note("读取配装的武器参数。未填写时值为 0。用「已填写武器参数」区分显式填写 0 和使用默认值。");
    }
    if(k=="region"){Options("地区",SharedNodes.Regions,n.Stat,v=>n.Stat=v);Note("可同时属于两个地区。统计集合选用求和可得到该地区人数。");}
    if(k is "aura" or "resist")Choice("元素",SkillImpact.Elements,["冰","火","水","雷","风","岩","草","物理"],n.Stat,x=>n.Stat=x);
   }
   void ChangeRead(string v){if(v is "weaponParam" or "hasWeaponParam")n.Stat="stacks";if(v is "constructDistance" or "constructKind")n.Stat="lunar_crystallize";if(v=="characterKey")n.Stat="kaeya";if(v=="region")n.Stat="liyue";if(v=="partyTrait")n.Stat="队伍特性";if(v=="enemyCount")n.Stat="层数";if(v is "memberMark" or "memberMarkLeft")n.Stat="标记";if(v is "gameStatus" or "gameStatusLeft")n.Stat="polestar-field";if(v is "aura" or "resist")n.Stat="cryo";if(v is "base" or "stat" or "nonExtra")n.Stat="em";}
   switch(n.Type){
    case "listen" or "publish":{
     bool listen=n.Type=="listen";
     var e=n.Signal??new SignalSchema();
     var known=SharedNodes.Native;
     bool native=known.ContainsKey(e.Id);
     if(listen){
       Choice("事件",["custom",..known.Keys],["自定义事件",..known.Values.Select(x=>x.Name)],native?e.Id:"custom",k=>{
         n.Signal=k=="custom"?new(){Fields=[new()]}:known[k].Copy();
         n.Name=n.Signal.Name;
       });
       CheckField("临时订阅，需接「开始监听」",n.PerCast,x=>n.PerCast=x);
       Num("优先级",n.Num,-1000,1000,true,x=>n.Num=(int)x);
       Note("入口输出原始事件。用「集合包含」和分支筛选来源或目标。优先级相同时按挂载顺序执行。");
     }else{
       ParameterRows(n);
       Note("收件口留空时向权限范围内的订阅者发布。接入空集合时无人接收。");
     }
     if(native){
       Note(e.Id+"  ·  引擎提供只读字段");
       if(e.Id=="core.reaction")Note("「扩散或结晶元素」给出被扩散或生成晶片的元素。星扩散为冰，月结晶为水，其他反应为 0。接到「匹配元素」按名称判断。");
       if(e.Id is "core.shield" or "core.shieldBreak")Note("来源为创造护盾的角色。跟随前台的护盾，目标按产生时的场上角色记录。");
       if(e.Id=="core.shieldHit")Note("每面参与抵挡的护盾各触发一次，随后结算破盾与扣血。来源为造盾者，目标为受保护的角色，事件键为护盾名称。元素编号指护盾元素。护盾吸收量按本面盾单独计算，多面盾的吸收量不能相加。");
       if(e.Id=="core.incoming")Note("实际目标是受击角色。按攻击标签区分绽放、烈绽放和超绽放等来源。此时尚未计算伤害和护盾吸收。连接「修改本次受伤」可在护盾前调整本次伤害。");
       if(e.Id=="core.struck")Note("每次来袭只触发一次，护盾完全挡住时实际值为零。若要区分每面护盾，请用「每面护盾承受伤害后」。");
       if(e.Id=="core.particle")Note("每批微粒抵达后触发一次。来源与目标均为接收时的场上角色。能量已满仍触发，实际值为微粒数量。");
       if(e.Id=="core.energyLoss")Note("实际值为扣除量，输出正数。爆发消耗和其他扣能可按布尔端口区分。");
       if(e.Id is "core.shield" or "core.particle" or "core.shieldHit" or "core.shieldBreak")Note("元素编号沿用引擎枚举。无元素 0，火 1，水 2，草 3，雷 4，冰 5，风 6，岩 7，物理 8。");
       break;
     }
     string folder=Path.Combine(s.Folder,"事件");
     void Bind(SignalSchema definition)=>s.Edit(()=>{n.Signal=definition.Copy();n.Name=(listen?"接收 · ":"发布 · ")+definition.Name;});
     var library=s.Doc.Nodes.Where(x=>x!=n&&x.Signal!=null&&!known.ContainsKey(x.Signal.Id)).Select(x=>x.Signal).DistinctBy(x=>x.Id).ToList();
     if(library.Count>0)Label("本图定义",Pick(["选择已定义事件",..library.Select(x=>x.Name+" · "+x.Id)],0,i=>{if(i>0)Bind(library[i-1]);}));
     void Read(){
      try{
       var dlg=new Microsoft.Win32.OpenFileDialog{Filter="事件定义|*.event.json",InitialDirectory=Directory.Exists(folder)?folder:s.Folder};
       if(dlg.ShowDialog(w)!=true)return;
       var q=JsonSerializer.Deserialize<SignalSchema>(File.ReadAllText(dlg.FileName));
       var item=new BlueprintNode{Type="publish",Signal=q};
       var errors=new List<Issue>();SharedNodes.Validate(new(),item,errors);
       if(errors.Count>0)throw new Exception(errors[0].Message);
       Bind(q);
      }catch(Exception ex){Tell(ex.Message,Gold);}
     }
     void Save(){
      try{
       var errors=new List<Issue>();SharedNodes.Validate(new(),n,errors);
       if(errors.Count>0)throw new Exception(errors[0].Message);
       Directory.CreateDirectory(folder);
       var dlg=new Microsoft.Win32.SaveFileDialog{Filter="事件定义|*.event.json",InitialDirectory=folder,FileName=e.Id+".event.json"};
       if(dlg.ShowDialog(w)==true){File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(e,Pretty));Tell("事件定义已保存。",Blue);}
      }catch(Exception ex){Tell(ex.Message,Gold);}
     }
     props.Children.Add(Wrap(Btn("引用定义",Read),Btn("另存定义",Save)));
     Field("显示名",e.Name,x=>e.Name=x);
     Field("稳定编号",e.Id,x=>e.Id=x);
     Num("版本",e.Version,1,99999,true,x=>e.Version=(int)x);
     Choice("授权",["team","owner","group"],["队伍","同一角色","本组"],e.Scope,x=>e.Scope=x);
     foreach(var f in e.Fields??[]){
      void Change(string id,string unit,bool optional)=>SocketInterfaces.EditField(s.Doc,n,f.Id,id,unit,optional);
      props.Children.Add(Docked(T("字段  "+f.Id,White),right:Btn("移除",()=>s.Edit(()=>Change(null,f.Unit,f.Optional)))));
      var id=Box(f.Id);
      id.LostKeyboardFocus+=(_,_)=>{
        var next=id.Text.Trim();
        if(next==f.Id||suppress||!id.IsLoaded)return;
        if(SocketInterfaces.FieldProblem(s.Doc,n,f.Id,next) is {} why){Tell(why,Gold);id.Text=f.Id;return;}
        s.Edit(()=>Change(next,f.Unit,f.Optional));
      };
      Label("字段编号",id);
      Choice("类型",["number","integer","boolean","percent","object"],["数值","整数","布尔","百分比","对象引用"],f.Unit,x=>Change(f.Id,x,f.Optional));
      CheckField("可省略",f.Optional,x=>Change(f.Id,f.Unit,x));
     }
     if(e.Fields.Count<16)props.Children.Add(Btn("＋ 字段",()=>NewSocket(new(n.Id,SocketInterfaces.More,!listen),PortType.Number)));
     Note("字段会同步到本图编号、版本和范围相同的收发节点。跨文件修改后请升版并重新引用。");
     break;
    }
    case "startListener":
     ParameterRows(n);
     Note("0 帧表示持续到手动停止或卸载。重复开始会替换同一监听引用。");break;
    case "stopListener":Note("接到临时监听的「监听引用」。已经停止的监听走失败出口。");break;
    case "eventData":Options("上下文",SharedNodes.Context,n.Text,v=>n.Text=v);
     if(n.Text is "recipient" or "effectTarget")Note("事件接收角色是监听事件的蓝图持有者。修正接收对象是此刻绑定、取值或判断条件的对象。全队绑定时逐人变化，离开修正求值后无效。");
     if(n.Text is "travelFrames" or "weakPoint")Note("从本次命中读取。没有攻击上下文时，帧数为 0，命中弱点为否。");
     break;
    case "eventElement":Choice("元素",SkillImpact.Elements,["冰","火","水","雷","风","岩","草","物理"],n.Element,v=>n.Element=v);
     Note("未连接时匹配本次攻击的伤害元素。接入元素编号时只判断该数值，可接微粒、护盾、扩散或结晶元素。");break;
    case "eventTag":{
      var labels=new Dictionary<string,string>(ModSignature.TagLabels){
        ["hold"]="长按元素战技",["weapon"]="武器技能",["nonStat"]="不计角色增伤"
      };
      labels.Remove("any");
      Choice("伤害类型",[..labels.Keys],[..labels.Values],n.HitTag,v=>n.HitTag=v);break;
    }
    case "eventKey":Field("事件标记",n.Key,v=>n.Key=v);Note("匹配资源编号、反应编号、施放入口或状态编号。");break;
    case "sampleFacing":
     ParameterRows(n);Note("0 为当前帧，最多回看 600 帧。正 Y 方向为 0°，顺时针为正。没有样本时数值均为 0，样本有效输出否。");break;
    case "readScan":
     Choice("取景方式",["","mark","load","volley"],["自定义","纳西妲 · 长按","恰斯卡 · 装填","恰斯卡 · 击发"],n.Text??"",v=>n.Text=v);
     ParameterRows(n);
     Note("按首次进入视野的顺序选取在场敌人。集合在读取时求值，取景名单接到判定命中，改在命中帧选取。截止偏移 0 包含当前帧，数量上限 0 为全部。");
     Note(n.Text switch{
       "mark"=>"长按试验按交互排轴设置读取视角、距离与连续扫过。关闭试验或取景帧数为 0 时，保留原范围判定。",
       "load"=>"使用交互排轴的装填试验。关闭试验时，可用「试验开启」分支跳过空框检查。",
       "volley"=>"使用交互排轴的击发试验。关闭试验时，使用左侧输入的集合。",
       _=>"视角为完整扇形夹角，使用敌人的中心点。连续扫过会检查相邻样本之间的转向。"
     });break;
    case "gateSet":Note("检查同一记录节点的逐目标间隔。刚好到期时可以再命中。读取不会写入或消耗次数。");break;
    case "recordHit":
     ParameterRows(n);Note("将「命中时」接到执行，把当前命中对象接到对象集合。只在执行时写入，空集合走失败出口。按接触帧起算可消除延后一帧结算的影响。关闭或没有本次命中时从执行帧起算。元素附着冷却独立计算。");break;
    case "objects":
     Options("对象",SharedNodes.Sets,n.Text,v=>n.Text=v);
     if(n.Text=="member")ParameterRows(n);
     Note(n.Text switch{
       "target"=>"先取外层事件的实际目标。例如行秋剑雨由前台普攻动作触发，这里取到的是前台角色。要降低被水剑命中的敌人的抗性，请选「当前命中或遍历对象」。",
       "current"=>"在攻击的「命中时」逐个取得本击目标。例如剑雨命中后，延时一帧仍可对该敌人减抗。进入「遍历对象」后，这里改为本轮成员。",
       "enemies"=>"包含仍保留在场上的目标槽位。可复活敌人和在击破后继续记录伤害的木桩也可能留在集合中。",
       "undefeated"=>"排除已被击败的有限生命目标，复活后重新纳入。不限生命的练习木桩仍可选取。",
       "enemyGadgets"=>"可被技能选取的战斗物件，包括草原核和开启此选项的召唤物受击体。排除普通领域和晶片。",
       "gadgets"=>"所有仍在场的战斗物件，包括草原核、晶片和可选取的召唤物实体。",
       "auraCarriers"=>"包含能附着元素的敌人、场上物件与玩家本体。接「筛选集合」并选择元素时，检查实体当前的附着。可将多个分支按顺序连接来决定元素转化的优先级。",
       "source"=>"触发原事件的行为者。例如队友普攻触发协同攻击时，动作事件的来源是普攻的队友。",
       "publisher"=>"最近一次发布此事件的对象。转发事件时，发布者可以改变，原行为来源保留。",
       _=>"按执行时的状态查询。接入「集合快照」可以冻结成员。"
     });break;
    case "filterSet":
     Choice("范围中心",["player","primary","victim","origin","fixed","current","object","impact","towardObject"],["玩家当前位置","主要目标","事件目标","事件发生位置","世界坐标原点","当前命中或遍历对象","来源实例或周期宿主","攻击范围中心","角色朝向来源实例"],n.Text,v=>n.Text=v);
     Choice("元素",["any",..SkillImpact.Elements[..7]],["不限","冰","火","水","雷","风","岩","草"],n.Element,v=>n.Element=v);
     Choice("排序",["stable","distance","low","hp","reverse","lowRatio","highRatio"],["对象编号","距离由近到远","生命值升序","生命值降序","编号倒序","生命值比例升序","生命值比例降序"],n.Status,v=>n.Status=v);
     ParameterRows(n);
     Field("角色编号",n.Stack,v=>n.Stack=v);
     Note("角色编号留空表示不限，多个编号用英文逗号分隔，匹配任意一个即可。");
     Field("敌人标签",n.Key,v=>n.Key=v);
     Field("须有状态",n.WithStatus??"",v=>n.WithStatus=string.IsNullOrWhiteSpace(v)?null:v.Trim());
     Field("排除状态",n.WithoutStatus??"",v=>n.WithoutStatus=string.IsNullOrWhiteSpace(v)?null:v.Trim());
     Note("范围口可接「范围查询」。默认判断中心点。打开「按碰撞体」后，敌人碰到边缘也会入选。排序仍按中心距离。后台角色无独立位置。上限 0 表示全部。");break;
    case "combineSet":Choice("运算",["union","intersect","except"],["并集","交集","差集 A − B"],n.Text,v=>n.Text=v);break;
    case "snapshotSet":
     ParameterRows(n);
     Note("执行时固定成员和顺序，属性在读取时采样。随机排列使用战斗随机数，每次执行只抽一次完整排列。重复读取不重新抽取。");break;
    case "forObjects":Note("按顺序逐个执行，完成后从「继续」输出。空集合跳过逐个执行。");break;
    case "sampleObject":ParameterRows(n);Note("首项序号为 0。越界返回无效对象，不会退回持有者。");break;
    case "property":Options("属性",SharedNodes.Properties,n.Text,v=>{n.Text=v;ChangeRead(v);});Stat(n.Text);
     if(n.Text=="enemyCount"){Field("计数编号",n.Stat,x=>n.Stat=x);Note("读取此敌人在当前持有者名下的计数。未写入时为 0。");}
     if(n.Text is "memberMark" or "memberMarkLeft"){
       Field("标记名",n.Stat,x=>n.Stat=x);
       Note("只读取当前来源施加到指定队员的标记。到期帧可能仍生效且剩余 0 帧，请用「持有本来源队员标记」检查。");
     }
     if(n.Text is "gameStatus" or "gameStatusLeft"){Field("状态编号",n.Stat,x=>n.Stat=x);
       Note(n.Text=="gameStatusLeft"?"按所选角色或敌人读取剩余帧数，已到期和无限期返回 0。可用「持有战斗状态」区分。":"按所选角色或敌人检查引擎战斗状态。例如 polestar-field 表示极星辉域。");
     }
     if(n.Text is "nightPoints" or "nightLimit")Note("读取选中角色的实际夜魂值或上限。未初始化的角色返回 0，无上限时上限也为 0。");
          if(n.Text=="supportOnce")Note("取场上角色本次动作起手时的设置。开启时仍能触发第一轮协同，长收势期间不再按间隔追加。");
          if(n.Text is "supportA" or "supportB")Note("取该角色的普攻协同起始延迟，单位为帧。在角色第一段普通攻击的「排队与衔接」里设置。");
     if(n.Text=="motionFrames")Note("返回场上角色进入当前动作状态后的经过帧数。切换到后台后返回 −1。");
     if(n.Text=="sinceEntry")Note("成功切换上场的那一帧为 0，仍在后台或开局就在前台且没有切换时为 −1。");
     if(n.Text=="nonExtra")Note("读取含常规加成的面板属性，排除被标为二次转化的加成。充能效率等百分比以比例值输出。");
     if(n.Text=="weapon")Note("将「武器类型」接到同类型的「按菜单选择」。类别序号沿用单手剑 0、双手剑 1、长柄武器 2、弓 3、法器 4。");
     if(n.Text=="aura")Note("读取该对象当前的元素附着。逐目标的修正条件请接「读取事件上下文 → 实际目标」。");
     break;
    case "summarize":
     Options("统计",SharedNodes.Lists.Where(x=>x.Key is not ("index" or "curve")).ToDictionary(),n.Text,v=>n.Text=v);
     if(n.Text!="count"){Options("属性",SharedNodes.Properties,n.Key,v=>{n.Key=v;ChangeRead(v);});Stat(n.Key);
       if(n.Key=="enemyCount")Field("计数编号",n.Stat,x=>n.Stat=x);
       if(n.Key is "memberMark" or "memberMarkLeft")Field("标记名",n.Stat,x=>n.Stat=x);
       if(n.Key is "gameStatus" or "gameStatusLeft")Field("状态编号",n.Stat,x=>n.Stat=x);
     }
     break;
    case "draw":
     Choice("方式",["real","int","weight","normal","combatNormal","combatReal","combatInt","combatDisk","combatShuffle"],["均匀实数","随机整数","按权重选序号","标准正态","标准正态 · 战斗序列","均匀实数 · 战斗序列","随机整数 · 战斗序列","圆环内取点 · 战斗序列","洗牌交换序号 · 战斗序列"],n.Text,x=>n.Text=x);
     if(n.Text=="weight")Numbers();
     else ParameterRows(n);
     if(n.Text=="combatDisk"){Note("以圆心为原点，按面积均匀抽取一点。内半径为零时覆盖圆盘，两者相等时沿圆周。横纵偏移来自同一次取样，使用战斗随机序列。");break;}
     if(n.Text=="combatShuffle"){Note("从闭区间抽取一个交换序号。要打乱一列数据，从末尾往前逐次缩小上限，与抽中的位置交换。只剩一项时不消耗随机数。");break;}
     Note(n.Text is "combatNormal" or "combatReal" or "combatInt"?"每次执行从战斗随机序列取一个样本，会影响后续暴击等随机结果。用于对照原生模组。":"只在执行时从独立序列抽一次，多条数据线读取同一个结果。");break;
    case "sampleId":Note("读取当前模拟的样本标识。固定种子复跑保持一致。");break;
    case "values":
     Options("运算",SharedNodes.Lists,n.Text,x=>n.Text=x);Numbers();
     ParameterRows(n);
     break;
    case "sharedRead" or "sharedWrite" or "exposeBuff":{
     PublicEffectProps(n);
     break;
    }
   }
 }
}
