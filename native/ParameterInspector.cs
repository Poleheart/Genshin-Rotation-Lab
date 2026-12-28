namespace Rotation;

sealed partial class BlueprintPane {
  string ParameterSource(BlueprintNode node,string port){
    var link=s.Doc.Links.FirstOrDefault(l=>l.To.Node==node.Id&&l.To.Port==port);
    if(link==null)return null;
    var from=s.Doc.Nodes.FirstOrDefault(x=>x.Id==link.From.Node);
    if(from==null)return "失效引用";
    var output=Blueprint.PortMap(from).Out.GetValueOrDefault(link.From.Port);
    return (string.IsNullOrEmpty(from.Name)?Blueprint.Title(from.Type):from.Name)+" · "+(output?.Label??link.From.Port);
  }
  FrameworkElement ParamControl(BlueprintNode n,ParameterField p,bool canvas){
    double width=canvas?Math.Clamp(Blueprint.NodeWidth(n)-186,70,102):130;
    if(canvas&&p.Choices!=null&&StrikeNodes.Handles(n))
      width=Math.Max(width,Math.Min(Blueprint.NodeWidth(n)-132,42+12*p.Choices.Max(v=>v.Length)));
    void Set(double v){
      if(!s.Doc.Nodes.Contains(n)||!p.Accepts(v)||p.Get()==v)return;
      s.Edit(()=>p.Set(v),p.Choices!=null);
      if(canvas&&selected.Contains(n.Id)&&p.Choices==null)RefreshProps();
    }
    string tip=p.Label+" · "+(p.Choices!=null?p.Options:Blueprint.Fmt(p.Min)+" 至 "+Blueprint.Fmt(p.Max)+(p.Integer?" · 整数":""));
    if(n.Type=="skillICD"&&AttachmentGuide.Help(p.Id) is {} note)tip+="\n"+note;
    if(p.Choices!=null){
      var box=Pick(p.Choices,(int)p.Get(),i=>{if(i>=0)Set(i);},width);
      box.ToolTip=tip;box.Tag=p.Id;
      if(canvas){
        box.MinHeight=0;box.Height=21;box.FontSize=11;box.Margin=M(0);box.Padding=M(2,0);
        box.PreviewMouseLeftButtonDown+=(_,_)=>{if(!selected.Contains(n.Id))SelectOnly(n.Id);};
      }
      return box;
    }
    var field=new NumericField(Blueprint.Fmt(p.Get()),p.Min,p.Max,p.Integer,text=>{
      if(double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out double v))Set(v);
    },width){Tag=canvas?p.Id:p.Label};
    field.ToolTip=tip+"\n"+field.ToolTip;
    if(canvas){
      field.Compact();inlineFields[field]=p.Get;
      field.GotKeyboardFocus+=(_,_)=>{if(!selected.Contains(n.Id))SelectOnly(n.Id);};
    }
    return field;
  }
  UIElement ParamAt(BlueprintNode n,PortDef port){
    if(Blueprint.NodeWidth(n)<192||connected.ContainsKey(new(n.Id,port.Id,true)))return null;
    var p=ParameterFields.For(n).FirstOrDefault(x=>x.Id==port.Id);
    if(p==null||n.Type=="skillRealm"&&port.Id=="cost"&&n.Stack==""||n.Type=="skillFieldGrant"&&port.Id=="value"||
       n.Type=="startListener"&&port.Id=="cast"&&s.Doc.Kind!="skill")return null;
    return ParamControl(n,p,true);
  }
  void ParameterRows(BlueprintNode n){
    if(n.Type=="skillICD"&&n.Text=="custom")props.Children.Add(Para(AttachmentGuide.Rule,Dim));
    foreach(var p in ParameterFields.For(n)){
      if(n.Type=="startListener"&&p.Id=="cast"&&s.Doc.Kind!="skill")continue;
      string source=ParameterSource(n,p.Id);
      if(source==null)props.Children.Add(Labelled(p.Label,ParamControl(n,p,false),95));
      else{
        var label=T("← "+source,Blue,12);
        label.TextTrimming=TextTrimming.CharacterEllipsis;label.MaxWidth=134;
        label.ToolTip="由连线提供 · "+source+"\n断线后恢复 "+p.Display;
        props.Children.Add(Labelled(p.Label,label,95));
      }
      if(p.Choices!=null&&!p.Flag)props.Children.Add(Para(p.Options,Dim));
    }
  }
  void ClockProperties(BlueprintNode n){
    ParameterRows(n);
    ClockDocumentation(n,text=>props.Children.Add(Para(text,Dim)),()=>{
        var row=Row();
        if(n.Table.Count<63)row.Children.Add(Btn("＋ 间隔",()=>s.Edit(()=>n.Table.Add(Math.Max(1,n.Num)))));
        if(n.Table.Count>0)row.Children.Add(Btn("移除末项",()=>s.Edit(()=>{
          int tail=n.Table.Count-1;s.Doc.Links.RemoveAll(l=>l.To.Node==n.Id&&l.To.Port=="step"+tail);
          n.Table.RemoveAt(tail);
        })));
        props.Children.Add(row);
    });
  }
  internal static void ClockDocumentation(BlueprintNode n,Action<string> Note,Action configureCycle=null){
    switch(n.Type){
      case "skillCycle":
        Note("开启「并行计时」后，每次创建都独立计时，忽略重施方式。同一周期的触发和结束分支可读自己的实例。其他分支可用「遍历所属对象」逐个访问。");
        Note("周期槽保存周期本身，留空时自动分配。要让周期随已有的召唤物或领域结束，请把对应引用接入「依附对象」。若由此周期创建对象，请将「依附对象」留空。");
        Note("「计时对象」留空按战斗帧计时。接线后优先取集合中第一名角色，否则取首名存活敌人。首次和后续间隔受该对象的命中停顿影响。敌人退场时结束，空集合不创建。持续帧与依附对象仍按战斗帧到期。");
        configureCycle?.Invoke();
        Note("「继续」只执行一次。「周期触发」每次执行。首次延迟为 0 时在继续之后触发。间隔在每次触发时按最新次数求值，多项依次循环。");
        Note("上限 1 即单次定时。上限 0 不限次数。持续帧 0 时，须设置次数上限、依附对象或随动作结束。到期帧不再触发。");
        break;
      case "skillSwap":
        Note("发起角色默认为持有者。目标集合须恰有一名队员。执行时选定目标，延迟后尝试换人。等待上限为 0 时立即决定。技能强制可跳过动作衔接和冷却，仍检查上场资格。");
        Note("受理后经过队伍的换人过渡帧才会到场。到场前被限制会取消。原角色、目标等数据供四条回调读取。");
        Note("原因码 0 成功，1 目标无效，2 已在场，3 限制上场，4 正在换人，5 冷却，6 动作锁定，7 空中，8 中断，9 等待超时，10 回调重入。");break;
      case "skillGate":Note("限制所选队员上场，不会强制当前角色下场。到期或依附对象消失时解除。重施替换同槽限制。可从「创建时」接「本次编号」限定清理范围。");break;
      case "skillOpenGate":Note("仅解除引用所指的限制。接入限定编号后仅在编号相同时解除，可避免延迟任务误清新限制。");break;
      case "skillGateRead":Note("读取指定槽的上场限制。要查看某位角色受到的全部限制，请用「读取对象属性」。");break;
      case "skillHost":Note("生成中心留空时使用当前角色位置。接入集合后，取第一个有坐标的对象在创建时的位置，再按当前角色朝向施加偏移。空集合跳过本次创建并保留原召唤物。");Note("开启并行实例后，每次创建都会生成独立召唤物，忽略重施方式。依附周期也应开启并行计时。在回调内用同一槽操作本次实例，在外部可用「遍历所属对象」逐个操作。");Note("牵引重量 0 表示固定，50 表示可牵引的轻型物件。免疫风眼牵引时，读取「风眼牵引重量」得到 0，普通牵引重量保留。受击体移动后会同步更新召唤物位置。「可被技能选取」允许重击与自动索敌技能将受击体选作目标，例如草灯莲和惊奇猫猫盒。开启时需设置正数的受击半径。");Note("元素受击半径为 0 时关闭。设置正值后，范围内的元素攻击通过附着冷却检查时触发「元素接触时」。用「读取召唤物」读取当前元素编号、队员编号与元素量。离开该分支后这些值归零。");Note("开启「向队伍公开」时请指定非零分类编号。其他角色或修改器可通过同类遍历读取、刷新或销毁此召唤物。");Note("召唤物槽留空时自动分配。要让退场效果只作用于圈内角色，请把领域引用接到「读取领域成员」，将圈内成员接入效果的「接收集合」。");Note("上限 0 表示无独立生命。初始生命未连线且为 0 时取上限。刷新保留本次编号、生命与周期。退场前仍可结算，结束时已撤销依附领域。计作忆灵时只在真正创建时计数。");break;
      case "skillOrder":Note("只执行该召唤物的「接到指令」出口。可连接创建时保存的编号，避免指令误发给下一次召唤。");break;
      case "skillRelocate":
        Note("默认以当前场上角色为原点，按朝向偏移。偏移均为零会把召唤物召回身边。开启场景坐标后可直接输入位置。对象的编号、寿命、独立时钟和关联岩造物保持不变。");break;
      case "skillConstruct":
        Note("将存续的对象登记为岩造物。造物与对象共用寿命，任一方被替换或销毁时另一方随之结束。每个实例只可登记一次。");
        Note("偏移以对象创建位置和登记时的朝向计算。计入数量供统计读取，不改变占用的名额。限定编号可防止延迟任务误用新对象。");break;
      case "skillStorePanel":Note("将「保存角色面板」或「读取对象面板」输出的面板写入该对象。重复写入更新这个实例。对象退场后不能再读取。");break;
      case "skillLoadPanel":Note("成功时取得当前实例的面板副本，可连接快照设置。已排定的攻击保留本次读取值。对象不存在、编号不符或尚未写入时走「未生效」。");break;
      case "skillBodyAura":Note("有受击半径的召唤物可附着冰火水雷供吸收和扩散，或附着可消耗的草元素。接触时通过「读取召唤物」查询本次绽放、燃烧或原激化。到期按任务顺序清除，同帧更早入队的攻击仍可利用。重施替换，持续为零时清除。开启「受击保留所选元素」后，附着量为初始值，可从零开始。被选元素命中时按附着冷却和元素量留存，其他元素可以消耗附着并触发反应。关闭时附着量为零表示清除。");break;
      case "skillVitality":Note("正数恢复，负数扣除，归零时退场。独立于队员生命，不触发队伍扣血和治疗。限定编号可防止旧回调改变新对象。");break;
      case "skillZone":Note("以候选集合与空间范围检测进出。只选场上角色时切人会改变成员，全队且无限制时切人不会。成员持续按检查间隔执行，周期由单独节点启动。");break;
      case "skillEachMember":Note("在「每位成员」上分别处理当前圈内对象，遍历后执行一次「继续」。已离圈的对象不计入。");break;
      case "skillStopCycle":Note("只停止对应周期，保留依附的召唤物或领域。");break;
      case "skillIdentity":Note("对象种类 1 为召唤物，2 为领域，3 为独占境界，4 为周期。");break;
      case "skillCycleRead":Note("周期槽可由「创建周期」或节点组的周期引用提供。触发次数从 1 起算。尚未触发时为 0。无下次触发时剩余间隔为 0。");break;
      default:if(ClockNodes.ReadKinds.ContainsKey(n.Type))Note("仅查询对应类型。空槽或类型不匹配时数值为 0，布尔为假。结束原因仅在本次结束回调中读取。");break;
    }
  }
}
