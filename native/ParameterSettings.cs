namespace Rotation;

// Layout, type declarations and schema edits belong to the author. All other
// configuration is available as typed sockets. Binding precedes IR validation.
static partial class ParameterFields {
  internal static void Settings(BlueprintNode n,List<ParameterOption> rows){
    void T(string id,string label,Func<string> read,Action<string> write)=>
      rows.Add(new("cfg."+id,label,PortType.Text,()=>read()??"",x=>write((string)x)));
    void B(string id,string label,Func<bool> read,Action<bool> write)=>
      rows.Add(new("cfg."+id,label,PortType.Boolean,()=>read()?1d:0d,x=>write((double)x==1),0,1,true));
    void N(string id,string label,Func<double> read,Action<double> write,double lo,double hi)=>
      rows.Add(new("cfg."+id,label,PortType.Number,()=>read(),x=>write((double)x),lo,hi));
    void I(string id,string label,Func<int> read,Action<int> write,int lo,int hi)=>
      rows.Add(new("cfg."+id,label,PortType.Number,()=>read(),x=>write((int)(double)x),lo,hi,true));
    void E(string id,string label,Func<string> read,Action<string> write,IEnumerable<string> values,IEnumerable<string> labels=null){
      string[] keys=values.ToArray();if(keys.Length==0)return;
      rows.Add(new("cfg."+id,label,PortType.Number,()=>Array.IndexOf(keys,read()),x=>write(keys[(int)(double)x]),
        0,keys.Length-1,true,labels?.ToArray()??keys,keys));
    }
    void Key(string label)=>T("key",label,()=>n.Key,v=>n.Key=v);
    void Mode(string label,Dictionary<string,string> options)=>E("mode",label,()=>n.Text,v=>n.Text=v,options.Keys,options.Values);
    void Stat()=>E("stat","属性",()=>n.Stat,v=>n.Stat=v,Blueprint.Stats,Blueprint.Stats.Select(BlueprintPane.StatName));
    void Variable(string label="变量")=>T("variable",label,()=>n.Stack,v=>n.Stack=v);
    void Compare(string id,string label,Func<string> get,Action<string> set)=>E(id,label,get,set,["gte","lt","eq"],["大于等于","小于","等于"]);
    void Numbers(string label,double lo=-1e9){
      for(int i=0;i<n.Table.Count;i++){
        int k=i;N("item"+k,label+" "+(k+1),()=>n.Table[k],v=>n.Table[k]=v,lo,1e9);
      }
    }
    if(n.Type is "skillAdd" or "skillCap" or "skillRelease"){
      T("variable1","条件变量",()=>n.CondVar,v=>n.CondVar=v);Compare("op1","比较",()=>n.CondOp,v=>n.CondOp=v);
      I("value1","比较值",()=>n.CondValue,v=>n.CondValue=v,-100000000,100000000);
      T("other","比较变量",()=>n.CondVarB,v=>n.CondVarB=v);
      T("variable2","条件变量 2",()=>n.CondVar2,v=>n.CondVar2=v);Compare("op2","比较 2",()=>n.CondOp2,v=>n.CondOp2=v);
      I("value2","比较值 2",()=>n.CondValue2,v=>n.CondValue2=v,-100000000,100000000);
    }
    switch(n.Type){
      case "event":
        E("event","事件",()=>n.Event,v=>n.Event=v,Blueprint.Events,["元素战技","元素爆发","攻击","任意反应","绽放","超绽放","烈绽放","月绽放","治疗","装备生效","套装件数变化","卸下装备","命中敌人","造成伤害","受到外部伤害"]);
        E("who","范围",()=>n.Who,v=>n.Who=v,["self","active","any","sourceActive","sourceBack","background"],["装备者触发","装备者在场","任意角色","来源为前台","来源为后台","装备者在后台"]);
        B("filter","限定反应种类",()=>n.FilterReactions,v=>n.FilterReactions=v);
        if(n.Event=="reaction")foreach(var (tag,label) in StackOptions.Reactions)
          B("allow."+tag,label,()=>n.Allowed.Contains(tag),v=>{n.Allowed.Remove(tag);if(v)n.Allowed.Add(tag);});
        break;
      case "condition":
        E("test","检查",()=>n.Check,v=>n.Check=v,["stacksAtLeast","stacksBelow","status","gameStatus","active","setCount","tag"],["层数至少","层数少于","蓝图状态","游戏状态","装备者在场","套装件数至少","攻击类型"]);
        T("status","状态键",()=>n.Status,v=>n.Status=v);T("tags","标签",()=>n.Tags,v=>n.Tags=v);break;
      case "constructMod" when n.Modifier?.Step is ModSignature.Cooldown or ModSignature.Stamina or ModSignature.Attack or ModSignature.Contributor or ModSignature.Flat or ModSignature.Reaction:
        T("tags","标签",()=>n.Tags,v=>n.Tags=v);break;
      case "stackGroup":T("status","绑定效果",()=>n.Status,v=>n.Status=v);break;
      case "statMod" or "skillHitStat":Stat();break;
      case "buff" or "buffEffect":
        E("kind","效果类型",()=>n.BuffKind,v=>n.BuffKind=v,["stat","react","attack"],["属性","反应加成","攻击加成"]);
        Stat();T("tags","标签",()=>n.Tags,v=>n.Tags=v);T("status","所需状态",()=>n.Status,v=>n.Status=v);
        if(n.Type=="buff"){
          I("duration","持续帧",()=>n.Duration,v=>n.Duration=v,0,36000);
          I("minPieces","套装件数",()=>n.SetCount,v=>n.SetCount=v,0,5);
          B("hitlag","受命中停顿影响",()=>n.Hitlag,v=>n.Hitlag=v);
        }
        break;
      case "createBuff":T("exclusive","覆盖组",()=>n.Exclusive,v=>n.Exclusive=v);
        T("uniqueStatus","同名占用",()=>n.UniqueStatus,v=>n.UniqueStatus=v);break;
      case "writeBuff" or "readBuff":Key("效果槽位");break;
      case "ruleEffect" when n.Offer is {} offer:
        T("port","修正端口",()=>offer.Port,v=>offer.Port=v);
        I("priority","优先级",()=>offer.Priority,v=>offer.Priority=v,-10000,10000);
        I("limit","次数上限",()=>offer.Limit,v=>offer.Limit=v,0,1000000);
        T("quota","次数组",()=>offer.Quota,v=>offer.Quota=v);
        E("policy","扣次条件",()=>offer.Policy,v=>offer.Policy=v,RuleOffer.Conditions.Keys,RuleOffer.Conditions.Values);
        E("native","原生效果",()=>offer.Native,v=>offer.Native=v,RuleOffer.Builtins.Keys,RuleOffer.Builtins.Values);break;
      case "curve":Numbers("采样");break;
      case "talent":Numbers("等级",0);break;
      case "consPick":I("threshold","命座门槛",()=>n.Num,v=>n.Num=v,1,6);break;
      case "skillEntry":
        E("event","事件",()=>n.Event,v=>n.Event=v,ActorOps.Events.Keys,ActorOps.Events.Values);
        Variable("资源");I("delay","延迟帧",()=>n.Num,v=>n.Num=v,0,3600);break;
      case "skillPeriod":I("every","间隔帧",()=>n.Num,v=>n.Num=v,0,600);
        T("intervals","间隔序列",()=>n.Text,v=>n.Text=v);B("overdrive","过载周期",()=>n.Overdrive,v=>n.Overdrive=v);break;
      case "skillVar":
        B("cast","每次施放重置",()=>n.PerCast,v=>n.PerCast=v);
        B("shared","角色内共享",()=>n.Shared,v=>n.Shared=v);
        B("real","保留小数",()=>n.Real,v=>n.Real=v);
        B("visible","逐帧显示原值",()=>n.Exposed,v=>n.Exposed=v);
        I("initial","初值",()=>(int)n.Value,v=>n.Value=v,-100000000,100000000);
        I("max","上限",()=>n.Max,v=>n.Max=v,1,100000000);break;
      case "skillAdd" or "skillSet" or "varGet" or "skillWrite":Variable();break;
      case "skillConsume":Variable("主资源");T("second","备用资源",()=>n.Status,v=>n.Status=v);break;
      case "skillDelay":Key("任务键");E("owner","归属",()=>n.Text,v=>n.Text=v,SkillFlow.Scopes,SkillFlow.ScopeLabels);break;
      case "skillIf" or "skillBranch":
        T("variable","比较变量",()=>n.Status,v=>n.Status=v);Compare("test","比较",()=>n.Check,v=>n.Check=v);
        I("threshold","门槛",()=>n.Num,v=>n.Num=v,-100000000,100000000);break;
      case "skillParam":
        Key("参数名");I("default","缺省值",()=>(int)n.Value,v=>n.Value=v,-100000000,100000000);
        T("hint","参数提示",()=>n.ParameterHint,v=>n.ParameterHint=v);break;
      case "skillClock":
        Mode("读取",StateTracks.Clocks);Key("参数名");N("default","默认值",()=>n.Value,v=>n.Value=v,-1e9,1e9);
        if(n.Text=="param")T("hint","参数提示",()=>n.ParameterHint,v=>n.ParameterHint=v);break;
      case "skillTimeline":E("mode","动作",()=>n.Text,v=>n.Text=v,["start","pause","resume","jump","stop"],["启动","暂停","恢复","跳转","终止"]);break;
      case "skillTransition":Key("目标区块");E("mode","操作",()=>n.Text,v=>n.Text=v,["jump","end","cancel"],["跳至区块","正常退出","中断"]);break;
      case "skillAura" when n.AttackVersion==2:B("inherit","使用伤害元素",()=>n.Shared,v=>n.Shared=v);break;
      case "skillICD":
        E("mode","冷却类型",()=>n.Text,v=>n.Text=v,StrikePairs.Modes,StrikePairs.Names);
        if(n.Text=="custom")Key("冷却组");break;
      case "skillFlight":Key("飞行参数");break;
      case "skillLabels":
        B("follow","追击",()=>n.Shared,v=>n.Shared=v);B("native","原生重击处理",()=>n.PerCast,v=>n.PerCast=v);break;
      case "skillCounterWrite" or "skillCounterRead":
        Key("计数编号");
        E("mode","作用域",()=>n.Text,v=>n.Text=v,StrikeNodes.Modes,["施放与目标","本次施放","轮换游标"]);break;
      case "skillAura":Key("冷却组");break;
      case "skillDamage":T("source","来源",()=>n.Text,v=>n.Text=v);break;
      case "skillLaunch" when n.Launch is {} p:T("travel","飞行参数",()=>p.Travel,v=>p.Travel=v);break;
      case "skillRealm":Key("互斥组");Variable("专属资源");break;
      case "skillSlot":Key("槽位编号");B("perObject","按当前对象分槽",()=>n.PerObject,v=>n.PerObject=v);break;
      case "skillPurge":Key("效果组");break;
      case "fieldModifier":
        Mode("修正类型",ObjectNodes.EnemyEffects);
        E("element","抗性",()=>n.Element,v=>n.Element=v,ObjectNodes.Elements.Keys,ObjectNodes.Elements.Values);
        break;
      case "bindFieldModifier":
        Key("效果组");E("policy","叠加方式",()=>n.Status,v=>n.Status=v,ObjectNodes.Policies.Keys,ObjectNodes.Policies.Values);break;
      case "skillFieldGrant":
        Mode("效果类型",ObjectNodes.Effects);Key("效果组");Stat();
        E("element","抗性",()=>n.Element,v=>n.Element=v,ObjectNodes.Elements.Keys,ObjectNodes.Elements.Values);
        E("policy","叠加方式",()=>n.Status,v=>n.Status=v,ObjectNodes.Policies.Keys,ObjectNodes.Policies.Values);break;
      case "skillRead":{
        var fields=new Dictionary<string,string>(ActorOps.Queries);
        foreach(var k in SkillImpact.Elements[..7])fields["aura."+k]="目标 · "+ActorOps.AuraName(k)+"附着";
        ActorOps.AddSelfQueries(fields);
        Mode("读取",fields);
        if(n.Text=="priorAction")E("key","上一动作",()=>n.Key,v=>n.Key=v,ActorOps.ActionNames.Keys,ActorOps.ActionNames.Values);
        else Key(n.Text is "priorArg" or "startArg" or "hasStartArg"?"参数名":n.Text is "shieldHP" or "shieldLeft"?"护盾名":n.Text=="hasInfusion"?"附魔键":"状态名");break;
      }
      case "skillMotion" when n.Timing is {} t:
        B("channel","持续重击",()=>t.Channel,v=>t.Channel=v);
        // Preserve the original boolean socket on existing actions.
        if(string.IsNullOrEmpty(t.ChargeRule))B("directCharge","允许直接重击",()=>t.DirectCharge,v=>t.DirectCharge=v);
        else E("chargeRule","重击衔接",()=>t.ChargeMode,v=>t.ChargeMode=v,ActorTiming.ChargeModes.Keys,ActorTiming.ChargeModes.Values);
        B("requireAir","下落须腾空并落地",()=>t.RequireAir,v=>t.RequireAir=v);
        B("speed","攻速修正",()=>t.Speed,v=>t.Speed=v);
        I("queue","排队帧",()=>t.Queue,v=>t.Queue=v,0,t.MaxRecovery);
        I("energy","扣能帧",()=>t.EnergyDelay,v=>t.EnergyDelay=v,0,3600);
        foreach(var (k,label) in ActorOps.ActionNames){
          E("cancel."+k,label+"衔接",()=>t.Deny.Contains(k)?"deny":t.Cancel.ContainsKey(k)?"allow":"inherit",x=>{
            t.Deny.Remove(k);if(x=="deny")t.Deny.Add(k);
            if(x=="allow")t.Cancel.TryAdd(k,t.Queue);else{t.Cancel.Remove(k);t.CountHitlag(k,false);}
          },["inherit","allow","deny"],["默认","指定帧","禁止"]);
          if(t.Cancel.ContainsKey(k))I("time."+k,label+"衔接帧",()=>t.Cancel.GetValueOrDefault(k),x=>t.Cancel[k]=x,0,t.MaxRecovery);
        }
        if(t.Support.Count==2){
          I("supportA","行秋协同帧",()=>t.Support[0],v=>t.Support[0]=v,0,600);
          I("supportB","夜兰协同帧",()=>t.Support[1],v=>t.Support[1]=v,0,600);
        }
        break;
      case var k when ActorOps.Commands.TryGetValue(k??"",out var op):
        if(op is "attack" or "stat")Stat();
        if(op is "heal" or "healScaled" or "healPercent" or "energy" or "touch" or "drain")Key("日志来源");
        if(op is "shield" or "dismissShield" or "setShieldLife" or "boostShield")Key("护盾名");
        if(ActorOps.Enemy(op)&&op!="petrify"||op is "cancelTask" or "particle" or "status" or "extend")Key("标识");
        if(op=="talent")E("target","目标",()=>n.Key,v=>n.Key=v,ActorOps.TalentKeys,ActorOps.TalentNames);
        if(op=="stellarRule")E("target","星反应参数",()=>n.Key,v=>n.Key=v,ActorOps.StarKeys,ActorOps.StarLabels);
        if(op=="flag")E("target","特性",()=>n.Key,v=>n.Key=v,ActorOps.Features,ActorOps.FeatureLabels);
        if(op is "reduce" or "extendCD" or "reset" or "useCD")E("target","目标",()=>n.Key,v=>n.Key=v,["skill","burst","special_skill"],["元素战技","元素爆发","独立战技"]);
        if(op=="phase")E("target","阶段",()=>n.Key,v=>n.Key=v,["first","second"],["阶段一","阶段二"]);break;
      case "listen":
        I("priority","优先级",()=>n.Num,v=>n.Num=v,-1000,1000);B("temporary","临时订阅",()=>n.PerCast,v=>n.PerCast=v);break;
      case "eventData":Mode("上下文",SharedNodes.Context);break;
      case "eventKey":Key("事件标记");break;
      case "eventElement":E("element","元素",()=>n.Element,v=>n.Element=v,SkillImpact.Elements,["冰","火","水","雷","风","岩","草","物理"]);break;
      case "eventTag":{
        // Keep the original numeric menu order for existing links and append missing damage kinds.
        string[] existing=[..SkillImpact.Tags,"hold","stellar","beam","weapon","nonStat","swirl","amped","catalyzed","untyped","slash","pierce","nightsoul"];
        var names=new Dictionary<string,string>(ModSignature.TagLabels){["weapon"]="武器技能",["nonStat"]="不计角色增伤"};
        var available=existing.Concat(names.Keys.Where(k=>k!="any")).Distinct().ToArray();
        E("tag","伤害类型",()=>n.HitTag,v=>n.HitTag=v,available,available.Select(k=>names.GetValueOrDefault(k,k)).ToArray());break;
      }
      case "objects":Mode("对象",SharedNodes.Sets);break;
      case "filterSet":
        E("center","范围中心",()=>n.Text,v=>n.Text=v,["player","primary","victim","origin","fixed","current","object","impact","towardObject"],["玩家当前位置","主要目标","事件目标","事件发生位置","世界坐标原点","当前命中或遍历对象","来源实例或周期宿主","攻击范围中心","角色朝向来源实例"]);
        E("element","元素",()=>n.Element,v=>n.Element=v,["any",..SkillImpact.Elements[..7]],["不限","冰","火","水","雷","风","岩","草"]);
        E("order","排序",()=>n.Status,v=>n.Status=v,["stable","distance","low","hp","reverse","lowRatio","highRatio"],["对象编号","距离由近到远","生命值升序","生命值降序","编号倒序","生命值比例升序","生命值比例降序"]);
        Key("敌人标签");T("withStatus","须有状态",()=>n.WithStatus,v=>n.WithStatus=v);T("withoutStatus","排除状态",()=>n.WithoutStatus,v=>n.WithoutStatus=v);Variable("角色编号");break;
      case "combineSet":E("mode","运算",()=>n.Text,v=>n.Text=v,["union","intersect","except"],["并集","交集","差集 A − B"]);break;
      case "property":Mode("属性",SharedNodes.Properties);T("stat","属性编号",()=>n.Stat,v=>n.Stat=v);break;
      case "summarize":
        Mode("统计",SharedNodes.Lists.Where(x=>x.Key is not ("index" or "curve")).ToDictionary());
        E("property","属性",()=>n.Key,v=>n.Key=v,SharedNodes.Properties.Keys,SharedNodes.Properties.Values);
        T("stat","属性编号",()=>n.Stat,v=>n.Stat=v);break;
      case "draw":E("mode","方式",()=>n.Text,v=>n.Text=v,["real","int","weight","normal","combatNormal","combatReal","combatInt","combatDisk","combatShuffle"],["均匀实数","随机整数","按权重选序号","标准正态","标准正态 · 战斗序列","均匀实数 · 战斗序列","随机整数 · 战斗序列","圆环内取点 · 战斗序列","洗牌交换序号 · 战斗序列"]);
        if(n.Text=="weight")Numbers("权重",0);break;
      case "values":Mode("运算",SharedNodes.Lists);Numbers("数据");break;
      case "sharedRead" or "sharedWrite" or "exposeBuff" when n.Binding is {} bind:
        T("host","修改器",()=>bind.Host,v=>bind.Host=v);
        T("name","公开名",()=>bind.Name,v=>bind.Name=v);T("slot","效果槽位",()=>bind.Slot,v=>bind.Slot=v);
        I("version","版本",()=>bind.Version,v=>bind.Version=v,1,1000000);
        if(n.Type=="exposeBuff")B("write","允许写入",()=>bind.Write,v=>bind.Write=v);break;
    }
  }
}
