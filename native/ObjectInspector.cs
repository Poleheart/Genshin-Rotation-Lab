namespace Rotation;

sealed partial class BlueprintPane {
  void ObjectProperties(BlueprintNode n){
    void Label(string text, FrameworkElement control)=>props.Children.Add(Labelled(text,control,88));
    void Note(string text)=>props.Children.Add(Para(text,Dim));
    void Integer(string text,int value,int min,int max,Action<int> setter,string socket=null){
      if(socket!=null&&s.Doc.Links.Any(e=>e.To.Node==n.Id&&e.To.Port==socket)){
        Label(text,T("由连线提供",Blue,12));return;
      }
      Label(text,new NumericField(value.ToString(),min,max,true,x=>{
        if(int.TryParse(x,out var v))s.Edit(()=>setter(v),false);
      },116){Tag=text});
    }
    void Key(string label){
      var field=Box(n.Key);
      field.LostKeyboardFocus+=(_,_)=>{var key=field.Text.Trim();if(n.Key!=key)s.Edit(()=>n.Key=key,false);};
      Label(label,field);
    }
    void Select(string name,Dictionary<string,string> choices,string value,Action<string> set){
      var keys=choices.Keys.ToList();
      Label(name,Pick(choices.Values.ToList(),Math.Max(0,keys.IndexOf(value)),i=>s.Edit(()=>set(keys[i]))));
    }
    void Number(string name,string port,double value,Action<double> set,double limit){
      if(s.Doc.Links.Any(e=>e.To.Node==n.Id&&e.To.Port==port)){Label(name,T("由连线提供",Blue,12));return;}
      Label(name,new NumericField(Blueprint.Fmt(value),-limit,limit,false,x=>{
        if(double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out var v))s.Edit(()=>set(v),false);
      },116){Tag=name});
    }
    switch(n.Type){
      case "skillSlot":
        Key("槽位编号");
        Select("分槽方式",new(){["one"]="共用一个槽",["many"]="按当前对象分槽"},n.PerObject?"many":"one",key=>n.PerObject=key=="many");
        if(n.PerObject)Note("在「遍历对象」或领域成员回调中使用。每名队员或敌人各有一个槽，周期回调保留创建时的对象。没有当前对象时不能创建。");
        Note("连接到创建、读取、刷新和销毁节点。同一角色的多个技能可填写相同编号来访问同一槽位。改显示名不会改变引用。");
        return;
      case "skillField":
      case "skillSpawn":{
        ParameterRows(n);
        if(n.Type=="skillField"){
          var f=n.Area??=new AreaSettings();
          Note("将「选取对象」接到候选集合。接入「范围查询」可按距离筛选，留空则采用全部候选。移动和换人时立即检查，宽限期内只保留已授予效果。");
          Note("进入、持续、周期和离开按成员执行。可用「选取对象」的「本次遍历对象」读取本人。结束时只执行一次。");
          if(f.Bind)Note("请接在独占境界的「进入时」或其他对象的存续回调上。父对象结束后立即撤销。");
          return;
        }
        Note("从创建帧算起，首次填 0 可立即触发。切换角色后继续计时。到期帧不触发周期。替换、到期或主动销毁时，旧实例只执行一次「结束时」。");
        return;
      }
      case "fieldModifier":
        Select("修正类型",ObjectNodes.EnemyEffects,n.Text,v=>n.Text=v);
        if(n.Text=="resist")Select("抗性",ObjectNodes.Elements,n.Element,v=>n.Element=v);
        Note("只定义比例与作用对象。连到「绑定领域修正」，由领域成员的执行线决定何时应用。");
        Note(n.Text=="taken"?"仅作用于普通直伤。不同组的倍率相乘。":"负值降低对应属性。百分比输入 −20 表示降低 20%。");
        return;
      case "bindFieldModifier":
        Key("效果组");
        Select("同组叠加",ObjectNodes.Policies,n.Status,v=>n.Status=v);
        Note("接入成员进入、持续或周期执行线。对敌人使用「构造敌方修正」，对角色使用「构造修正」的面板属性。");
        Note("每次执行取得当前值。同一成员重复执行只更新本条。按效果组驱散，离开滞留和补发沿用领域设置。");
        return;
      case "skillFieldGrant":{
        Select("效果类型",ObjectNodes.Effects,n.Text,v=>n.Text=v);
        if(n.Text=="resist")Select("抗性",ObjectNodes.Elements,n.Element,v=>n.Element=v);
        if(n.Text=="stat")Label("属性",Pick(Blueprint.Stats.Select(StatName).ToArray(),Math.Max(0,Array.IndexOf(Blueprint.Stats,n.Stat)),i=>s.Edit(()=>n.Stat=Blueprint.Stats[i])));
        Key("效果组");
        Select("同组叠加",ObjectNodes.Policies,n.Status,v=>n.Status=v);
        bool ratio=ObjectNodes.IsRatio(n);
        Number(ratio?"数值 %":"数值","value",ratio?n.Value*100:n.Value,v=>n.Value=ratio?v/100:v,1000000);
        Note("接到「创建领域」的成员进入、持续或周期出口。相同成员重复执行此节点只更新原有授予。");
        if(n.Text=="taken")Note("只作用于敌人受到的普通直伤。不同组各自计算倍率后相乘。");
        if(ratio)Note("面板填 10 表示 10%。连线使用百分比输入 10 或普通数值 0.1。负数降低对应属性。");
        return;
      }
      case "skillMembers":
        Note("读取选定领域的圈内成员集合。宽限期内已离开的对象不在集合中，可继续接筛选、逐个执行或命中判定。");
        return;
      case "skillPurge":
        Key("效果组");
        Note("只撤销此领域对所选对象的授予，留空匹配全部效果组。是否在下次检查时补发由「创建领域」决定。");
        return;
      case "skillPull":
        ParameterRows(n);
        Note("沿平面向给定世界坐标牵引一步，最多到达中心。重量为 0 的目标固定。每次距离由连线决定，可接入周期、重量与距离衰减公式。未移动任何对象时走「未生效」。");return;
      case "skillTravel":
        ParameterRows(n);
        Note("移动帧数为 0 时直接落位，正数按当前动作逐帧推进，受命中停顿与打断影响。移动距离受移速影响。正角顺时针，负角逆时针，非零偏角同时改变本次朝向。触敌停止按敌人半径加接触半径检测。仅检测路径时不改位置和里程。");
        Note("继续端口在提交时触发。需要在移动结束时结算，请在对应时间点用「选取对象 → 本次位移接触的敌人」。");
        return;
      case "skillMove":
        ParameterRows(n);
        Note("落地转向仅适用于前台角色。将所选敌人或当前场上角色移动到绝对坐标，单位为米。立即更新领域成员。后台角色没有独立位置。");
        return;
      case "skillRetime":
        Integer("距下次触发帧数",n.Duration,1,36000,v=>n.Duration=v,"duration");
        Note("从当前帧重新安排下一次周期，之后继续原间隔。不会延长寿命。对象不存在或未接周期时走「未找到」。");
        return;
      case "skillObjects":
        ParameterRows(n);
        Note("默认只选取当前角色或本修改器的存续实例。「含队伍公开对象」同时选取队友和其他修改器明确公开的同类召唤物，需指定非零分类编号。关闭时分类编号 0 不限，数量上限 0 取全部。两个范围取并集，重叠处只访问一次。随机不重复使用战斗随机序列。「本次对象」仅在本次遍历中可读取、刷新或销毁。");
        return;
      case "skillRenew":
        Integer("新剩余帧",n.Duration,1,36000,v=>n.Duration=v,"duration");
        Note("从现在开始重新计算到期时间，保留实例、创建帧和下一次触发时点。");
        return;
      case "skillDismiss":
        Note("移除本角色槽里的对象，释放它持有的独占组，取消后续周期。空槽走「未找到」。");
        return;
      case "skillObject":
        Note("读取本角色对象槽。空槽的存续状态为假，数值为 0。归属队员从 1 开始。对象种类 1 表示召唤物，2 表示领域，3 表示独占境界，4 表示周期。结束原因仅在该实例的结束回调中读取。");
        return;
      case "skillRealm":{
        Key("互斥组");
        Integer("持续帧",n.Duration,1,36000,v=>n.Duration=v,"duration");
        var variables=s.Doc.Nodes.Where(x=>x.Type=="skillVar"&&x.Shared&&!string.IsNullOrWhiteSpace(x.Key)).ToList();
        var keys=new List<string>{""};keys.AddRange(variables.Select(x=>x.Key).Distinct());
        if(!keys.Contains(n.Stack))keys.Add(n.Stack);
        var labels=keys.Select(k=>k==""?"元素能量":variables.FirstOrDefault(x=>x.Key==k) is {} v?
            (v.Name==k?k:v.Name+" · "+k):"缺失 · "+k).ToList();
        Label("爆发消耗",Pick(labels,keys.IndexOf(n.Stack),i=>s.Edit(()=>{
          n.Stack=keys[i];n.Num=i==0?0:Math.Max(1,n.Num);
        })));
        if(n.Stack!="")Integer("消耗量",n.Num,1,100000000,v=>n.Num=v,"cost");
        else if(variables.Count==0)Note("添加「技能变量」并开启角色共享，即可改为消耗专属资源。");
        Note("只挂载到自建角色的元素爆发。全队同一互斥组只能存在一个境界。冲突时跳过本次爆发，保留资源和冷却。可连接「销毁对象」提前释放。切换角色不触发境界开关，进入与离开范围由领域成员检测处理。");
        return;
      }
    }
  }
}
