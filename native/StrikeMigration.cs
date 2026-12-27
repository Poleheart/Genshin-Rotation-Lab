namespace Rotation;

// Conversion is a transaction on a deep copy. Originals (including older
// compiled-only packages) remain runnable without passing through this code.
static class StrikeMigration {
  internal sealed record Plan(BlueprintDoc Source,BlueprintDoc Copy,List<string> Report,List<string> Conflicts){
    internal int Count;
    internal bool Ready=>Count>0&&Conflicts.Count==0;
  }
  internal static bool Old(BlueprintNode n)=>n.Type=="skillSubmit"||n.Type=="skillLaunch"&&n.AttackVersion==0;
  internal static bool Has(BlueprintDoc d)=>d.Nodes.Any(Old)||d.Groups.Any(g=>g.Nodes.Any(Old));
  internal static BlueprintDoc Template(BlueprintDoc d){
    if(!Has(d))return d;
    var p=Preview(d);
    if(!p.Ready)throw new InvalidOperationException(string.Join(" · ",p.Conflicts));
    return p.Copy;
  }
  internal static Plan Preview(BlueprintDoc source){
    var d=Blueprint.CopyGraph(source);
    var plan=new Plan(source,d,[],[]);
    if(!Has(d))return plan;
    var groups=d.Groups.ToArray();
    try{
      Convert(plan,d.Nodes,d.Links,"主图");
      foreach(var g in groups)Convert(plan,g.Nodes,g.Links,g.Name);
      GroupInterface.Sync(d);
      foreach(var list in groups.Select(g=>g.Nodes).Prepend(d.Nodes))Space(list);
      if(d.Kind is "skill" or "weapon" or "modifier" or "set"){
        var test=d.Kind=="skill"?SkillIr.Compile(d):BlueprintIr.Compile(d);
        foreach(var issue in test.Issues.Where(x=>x.Level==IssueLevel.Error).Take(8))
          plan.Conflicts.Add(issue.NodeId+" · "+issue.Message);
      }
    }catch(Exception e){plan.Conflicts.Add(e.Message);}
    return plan;
  }
  // Preserve authored coordinates when possible. A converted card is often
  // much taller; move only cards which would now overlap it.
  internal static void Space(List<BlueprintNode> nodes){
    var placed=new List<BlueprintNode>();
    foreach(var n in nodes.OrderBy(x=>x.Y).ThenBy(x=>x.X)){
      double width=Blueprint.NodeWidth(n)+22,height=Blueprint.NodeHeight(n)+22;
      foreach(var x in placed.OrderBy(x=>x.Y)){
        if(x.X>=n.X+width||n.X>=x.X+Blueprint.NodeWidth(x)+22||n.Y+height<=x.Y)continue;
        n.Y=Math.Max(n.Y,x.Y+Blueprint.NodeHeight(x)+22);
      }
      placed.Add(n);
    }
  }
  static void Convert(Plan plan,List<BlueprintNode> nodes,List<BlueprintLink> edges,string where){
    var old=nodes.Where(Old).ToArray();
    if(old.Length==0)return;
    var d=plan.Copy;
    var ids=nodes.ToDictionary(n=>n.Id);
    BlueprintLink Edge(BlueprintNode n,string socket)=>n==null?null:edges.FirstOrDefault(x=>x.To.Node==n.Id&&x.To.Port==socket);
    BlueprintNode Source(BlueprintNode n,string socket)=>Edge(n,socket) is {} link?ids.GetValueOrDefault(link.From.Node):null;
    void Link(BlueprintNode a,string output,BlueprintNode b,string input)=>edges.Add(new(){Id=Blueprint.NewLinkId(),From=new(a.Id,output),To=new(b.Id,input)});
    void Move(BlueprintNode from,string socket,BlueprintNode dest,string key=null){
      key??=socket;
      if(Edge(from,socket) is {} wire)wire.To=new(dest.Id,key);
      if(from.ParameterOutputs?.Remove(socket)==true){
        dest.ParameterOutputs??=[];dest.ParameterOutputs.Add(key);
        foreach(var w in edges.Where(l=>l.From.Node==from.Id&&l.From.Port==ParameterFields.Tap(socket)))
          w.From=new(dest.Id,ParameterFields.Tap(key));
      }
      if(from.ConfigurationInputs?.Remove(socket)==true){dest.ConfigurationInputs??=[];dest.ConfigurationInputs.Add(key);}
    }
    bool Used(BlueprintNode n,string k)=>Edge(n,k)!=null||n.ParameterOutputs?.Contains(k)==true||n.ConfigurationInputs?.Contains(k)==true;
    void Conflict(BlueprintNode n,string message)=>plan.Conflicts.Add(where+" · "+n.Id+" · "+message);
    double tail=nodes.Max(x=>x.Y+Blueprint.NodeHeight(x))+48;
    BlueprintNode Add(string type,BlueprintNode near,string label=null){
      var node=StrikeNodes.Make(type,Blueprint.NewNodeId(),label,near.X-345,tail);
      nodes.Add(node);ids[node.Id]=node;tail+=Blueprint.NodeHeight(node)+30;
      return node;
    }
    foreach(var n in old){
      var oldSubmit=n.Type=="skillSubmit";
      var opt=n.Launch;
      var probe=Source(n,"probe");var hit=Source(n,"damage");var aura=Source(n,"aura");var follow=Source(n,"follow");
      if(probe?.Type!="skillProbe"||!oldSubmit&&(opt==null||hit==null)||hit==null&&aura==null){
        Conflict(n,"原攻击缺少判定或请求，无法确定迁移方式。");continue;
      }
      if(probe.AttackVersion==2){Conflict(n,"旧判定已被另一个发射点使用，请先复制判定。");continue;}
      if(hit!=null&&edges.Count(x=>x.From.Node==hit.Id&&x.From.Port=="damage")>1&&
        (hit.Delay!=0||Used(hit,"delay")||hit.Beam||Used(hit,"beam")||!oldSubmit&&string.IsNullOrWhiteSpace(hit.Text))){
        Conflict(n,"共享旧伤害含有独立延迟、射线或默认来源，请先为各次攻击复制一份伤害请求。");continue;
      }
      n.Type="skillLaunch";n.AttackVersion=2;n.Launch=null;n.Width=Math.Max(330,n.Width);
      if(n.Name=="提交命中")n.Name="发射攻击";
      probe.AttackVersion=2;probe.Text=oldSubmit?"lock":"impact";probe.Width=Math.Max(290,probe.Width);
      BlueprintNode Param(string type,string k){
        var node=Add(type,n);
        Link(node,"setting",n,k);StrikeNodes.Show(n,k);return node;
      }
      void Combined(string type,string socket,Action<BlueprintNode> set,params string[] keys){
        var q=Add(type,n);set(q);foreach(var k in keys)Move(n,k,q);
        Link(q,"setting",n,socket);StrikeNodes.Show(n,socket);
      }
      void Help(BlueprintNode dm,bool extra){
        dm.AttackVersion=2;
        if(extra||dm.Beam||Used(dm,"beam")){
          var label=Add("skillLabels",dm);label.PerCast=oldSubmit;label.Shared=extra;label.Beam=dm.Beam;
          Link(label,"setting",dm,"labels");Move(dm,"beam",label);dm.Beam=false;
        }
      }
      if(hit!=null){
        Help(hit,false);
        if(!oldSubmit&&string.IsNullOrWhiteSpace(hit.Text))hit.Text=n.Name;
        if(hit.Delay!=0||Used(hit,"delay")||opt?.Travel!=""&&opt!=null||Used(n,"cfg.travel")){
          var flight=Param("skillFlight","flight");flight.Delay=hit.Delay;hit.Delay=0;
          flight.Key=opt?.Travel??"";Move(hit,"delay",flight);Move(n,"cfg.travel",flight,"cfg.key");
        }
      }
      if(oldSubmit){
        var sort=Add("skillSort",probe);sort.Text="near";Link(sort,"setting",probe,"sort");
        if(probe.Rotate||Used(probe,"rotate")){
          var turn=Add("skillRotate",probe);turn.Rotate=probe.Rotate;Move(probe,"rotate",turn);probe.Rotate=false;
          Link(turn,"setting",probe,"pick");
          var read=Add("skillCounterRead",turn);read.Key=probe.Id;read.Text="cursor";
          var write=Add("skillCounterWrite",n);write.Key=probe.Id;write.Text="cursor";
          var one=Add("constant",turn,"步长");one.Value=1;
          var next=Add("add",turn,"推进游标");
          Link(read,"value",turn,"index");Link(read,"value",next,"a");Link(one,"value",next,"b");Link(next,"sum",write,"value");
          var info=Add("skillAttackRead",n);Link(n,"attack",info,"ref");
          var zero=Add("constant",turn,"0");zero.Value=0;
          var check=Add("gt",n,"锁定了目标");Link(info,"locked",check,"a");Link(zero,"value",check,"b");
          var enabled=Add("and",n,"正在轮换且选到目标");Link(check,"value",enabled,"a");Link(info,"rotating",enabled,"b");
          var advance=Add("skillTest",n,"只在轮换时推进");
          Link(enabled,"value",advance,"test");Link(advance,"then",write,"in");
          var seq=Add("skillSequence",n,"轮换与原继续出口");
          foreach(var link in edges.Where(l=>l.From.Node==n.Id&&l.From.Port=="then"))link.From.Node=seq.Id;
          Link(n,"then",seq,"in");Link(seq,"first",advance,"in");
        }
        if(aura!=null&&aura.AttackVersion!=2){
          aura.AttackVersion=2;
          var icd=Add("skillICD",aura);icd.Text="custom";icd.Key=aura.Key;icd.ICD=aura.ICD;icd.Max=aura.Max;icd.TimerOnly=aura.TimerOnly;
          foreach(string k in new[]{"cfg.key","frames","every","timerOnly"})Move(aura,k,icd);
          Link(icd,"setting",aura,"icd");
        }
        if(follow!=null){
          var counter=Source(follow,"count");var bonus=Source(follow,"damage");
          if(counter==null||bonus==null||Used(counter,"shared")||Used(counter,"every")||Used(bonus,"delay")||
             edges.Count(l=>l.From.Node==counter.Id&&l.From.Port=="count")>1||edges.Count(l=>l.From.Node==bonus.Id&&l.From.Port=="damage")>1){
            Conflict(n,"追击的次数、共享范围或延迟由外部驱动，或追击请求被共享。请先拆成独立请求。");continue;
          }
          Help(bonus,true);
          var group=MakeFollow(counter,bonus.Delay,false);
          bonus.Delay=0;
          d.Groups.Add(group);
          var groupLink=Edge(n,"follow");var damageEdge=Edge(follow,"damage");var countEdge=Edge(follow,"count");
          nodes.Remove(counter);edges.Remove(countEdge);
          follow.Type="skillGroup";follow.Key=group.Id;follow.Width=298;
          if(follow.Name=="追击请求")follow.Name=group.Name;
          groupLink.From=new(n.Id,"submitted");groupLink.To=new(follow.Id,"in");
          damageEdge.To=new(follow.Id,"socket."+group.Nodes.First(x=>x.Type=="strikeInDamage").Id);
          Link(n,"attack",follow,"socket."+group.Nodes.First(x=>x.Type=="strikeInAttackRef").Id);
          plan.Report.Add(where+" · "+counter.Id+" / "+follow.Id+" → "+group.Name+" · 接逐目标提交后");
        }
      }else{
        if(opt.Center!="owner"||Used(n,"center")){
          var origin=Add("skillCenter",probe);origin.Text=opt.Center;Move(n,"center",origin);Link(origin,"setting",probe,"center");
        }
        if(opt.Units!=0||Used(n,"units")){
          var application=Add("skillAura",n,"随伤害元素附着");application.Shared=true;application.Value=opt.Units;
          Link(application,"aura",n,"aura");Move(n,"units",application);
          var cd=Add("skillICD",application);cd.HitTag=opt.ICD;Move(n,"icd",cd);Link(cd,"setting",application,"icd");
        }else if(opt.ICD!="none"||Used(n,"icd")){
          // Even at 0 U some native groups participate in damage grouping.
          var cd=Add("skillICD",n);cd.HitTag=opt.ICD;Move(n,"icd",cd);
          var application=Add("skillAura",n,"原生分组 · 0 U");application.Shared=true;application.Value=0;
          Link(cd,"setting",application,"icd");Link(application,"aura",n,"aura");
        }
        if(opt.Snapshot!=0||Used(n,"snapshot"))Combined("skillSnapshot","snapshot",x=>x.Delay=opt.Snapshot,"snapshot");
        if(opt.Blunt||Used(n,"blunt"))Combined("skillBlunt","blunt",x=>x.Shared=opt.Blunt,"blunt");
        if(opt.Poise!=0||opt.AlternatePoise!=0||Used(n,"poise")||Used(n,"alternatePoise"))
          Combined("skillPoise","poise",x=>{x.Value=opt.Poise;x.OffsetY=opt.AlternatePoise;},"poise","alternatePoise");
        if(opt.Hitlag!=0||opt.Factor!=0||opt.DefenseHalt||Used(n,"hitlag")||Used(n,"factor")||Used(n,"defenseHalt"))
          Combined("skillHalt","halt",x=>{x.Value=opt.Hitlag;x.OffsetY=opt.Factor;x.Shared=opt.DefenseHalt;},"hitlag","factor","defenseHalt");
        if(Edge(n,"reaction") is {} oldReaction){
          var q=Add("skillReaction",n);oldReaction.To=new(q.Id,"reaction");
          Link(q,"setting",n,"reaction");StrikeNodes.Show(n,"reaction");
        }
      }
      plan.Count++;
      plan.Report.Add(where+" · "+n.Id+(oldSubmit?" 提交命中 → 发射时锁定目标 · 即时快照":" 发射攻击 → 命中时检查范围 · 快照延迟 "+opt.Snapshot+" 帧")+
        (hit==null?" · 单独附着":oldSubmit&&aura==null?" · 仅伤害":""));
    }
  }

  internal static BlueprintGroup MakeFollow(BlueprintNode count,int delay,bool positive){
    var g=new BlueprintGroup{Id=Blueprint.NewNodeId(),Name=(count.PerCast?"施放共享":"逐目标")+" · "+count.Max+" 击追击"};
    BlueprintNode Add(string type,string title,double x,double y){
      var node=StrikeNodes.Make(type,Blueprint.NewNodeId(),title,x,y);
      g.Nodes.Add(node);return node;
    }
    void Wire(BlueprintNode a,string port,BlueprintNode b,string input)=>g.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(a.Id,port),To=new(b.Id,input)});
    var reference=Add(positive?"strikeInResultRef":"strikeInAttackRef",positive?"上次结算":"主攻击",0,170);
    var view=Add(positive?"skillResultRead":"skillAttackRead",positive?"读取实际伤害":"主攻击标记",300,175);
    Wire(reference,"value",view,"ref");
    var zero=Add("constant","0",620,470);zero.Value=0;
    var test=Add(positive?"gt":"not",positive?"实际伤害大于零":"排除追击",644,168);
    Wire(view,positive?"damage":"follow",test,"a");
    if(positive)Wire(zero,"value",test,"b");
    var gate=Add("skillDecide",positive?"确认造成伤害":"只计主攻击",943,20);Wire(test,"value",gate,"test");
    var read=Add("skillCounterRead","本次计数",640,636);read.Text=count.PerCast?"cast":"target";read.Key=count.Id;
    var one=Add("constant","每击加 1",640,820);one.Value=1;
    var inc=Add("add","增加计数",955,650);Wire(read,"value",inc,"a");Wire(one,"value",inc,"b");
    var times=Add("constant","追击间隔",955,824);times.Value=count.Max;
    var mod=Add("modulo","计算余数",1260,626);Wire(inc,"sum",mod,"a");Wire(times,"value",mod,"b");
    count.Type="skillCounterWrite";count.Text=read.Text;count.Key=read.Key;count.X=1260;count.Y=20;count.Width=265;
    g.Nodes.Add(count);
    Wire(gate,"then",count,"in");Wire(mod,"value",count,"value");
    var eq=Add("eq","计数归零",1580,246);Wire(read,"value",eq,"a");Wire(zero,"value",eq,"b");
    var fire=Add("skillDecide","达到追击间隔",1580,20);Wire(count,"then",fire,"in");Wire(eq,"value",fire,"test");
    var target=Add("objects","当前命中目标",1580,496);target.Text="current";
    var probe=Add("skillProbe","锁定本次目标",1900,316);probe.Text="lock";Wire(target,"objects",probe,"objects");
    var dmg=Add("strikeInDamage","追击伤害",1900,172);
    var flight=Add("skillFlight","追击延迟",1900,654);flight.Delay=delay;
    var launch=Add("skillLaunch","追击",2250,20);StrikeNodes.Show(launch,"flight");
    Wire(fire,"then",launch,"in");Wire(probe,"probe",launch,"probe");Wire(dmg,"value",launch,"damage");Wire(flight,"setting",launch,"flight");
    Space(g.Nodes);
    return g;
  }
}
