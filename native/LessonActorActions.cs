namespace Rotation;

sealed partial class FrostDesk {
  static string ListName(J package,string slot)=>ActorLayout.Label(package,slot);
  static void Appoint(J package,string slot,BlueprintDoc graph){
    if(package["actor"]["moves"]?[slot] is {} move)move["name"]=graph.Name;
    if(ActorLayout.Definition(package,slot) is {} row)row["name"]=graph.Name;
    ActorLibrary.Attach(package,slot,graph);
  }
  void SaveDraft(J package,string slot,string command,string text){
    Invalidate();
    Data["package"]=package;
    Data.Remove("registered");
    State["slot"]=slot;
    State["page"]="craft";
    State["pending"]=string.Join(",",State["pending"].Str().Split(',',StringSplitOptions.RemoveEmptyEntries).Where(v=>v!=command));
    State["applied."+command]=true;
    Message(text,Green);
  }
  void BuildPart(J p,string cmd,ref string slot){
    var a=p["actor"];
    switch(cmd){
      case "profile":{
        string name=TextOf("name").Trim();
        if(name.Length is <1 or >40)throw new InvalidDataException("请输入不超过 40 字的练习角色名称。");
        a["name"]=name;a["el"]=TextOf("element","hydro");a["type"]=TextOf("weapon","SWORD");
        a["asc"]=TextOf("asc","cd");a["charges"]=N("charges",1);a["energy"]=N("cost",60);
        var row=a["curve"][7];
        row[0]=D("hp",12025);row[1]=D("atk",287);row[2]=D("def",762);row[3]=D("bonus",19.2);
        break;
      }
      case "cast":{
        slot=TextOf("target","charge");
        if(string.IsNullOrWhiteSpace(TextOf("ability")))throw new InvalidDataException("请为战技命名。");
        int total=N("length",45),at=N("offset",12);
        if(at>=total)throw new InvalidDataException("发射偏移要在动作结束之前。");
        FrostGraphs.ActionStem(p,slot,TextOf("ability").Trim(),total,at);
        if(slot=="skill"&&State["misplaced"].Yes()){ActorLibrary.Bind(p,"charge",null);State.Remove("misplaced");}
        else if(slot=="charge")State["misplaced"]=true;
        break;
      }
      case "scope":{
        slot="skill";
        if(TextOf("probe","candidates")!="area")throw new InvalidDataException("候选集合不能直接接入发射攻击。请先通过「判定命中」得到判定。");
        FrostGraphs.Radius(p,D("radius",4));break;
      }
      case "request":{
        slot="skill";
        var el=TextOf("damage","physical");
        double units=D("units",0);
        if(units>0&&el=="physical")throw new InvalidDataException("本节使用同元素伤害和附着。请先选择元素伤害。");
        FrostGraphs.Request(p,D("ratio",100),D("growth",0),el,TextOf("tag","normal"),units);
        break;
      }
      case "shift":slot="skill";FrostGraphs.Shift(p,N("offset",20));break;
      case "a1" or "a2" or "a3":{
        int index=cmd[^1]-'0';
        slot="attack"+index;
        FrostGraphs.Normal(p,index,N(cmd+".offset",10),D(cmd+".ratio",80));
        break;
      }
      case "stock":{
        slot="skill";FrostGraphs.Accumulate(p,N("cap",2),N("gain",1),TextOf("scope","local")=="shared",TextOf("callback","complete")=="each");
        break;
      }
      case "spend":{
        slot="charge";FrostGraphs.Charge(p,false,N("cap",2),shared:TextOf("scope","local")=="shared",perTarget:TextOf("spendTiming","complete")=="each");
        break;
      }
      case "counter":{
        slot="charge";
        if(State["counter"]==null)throw new InvalidDataException("计数版尚未保存。");
        Appoint(p,slot,Blueprint.Parse(State["counter"].ToJsonString()));
        State.Remove("applied.branch");
        break;
      }
      case "branch":{
        slot="charge";
        var use=TextOf("snapshot","none");
        if(use=="none")throw new InvalidDataException("请选择判断本次强化的时点。");
        FrostGraphs.Charge(p,true,3,D("extra",100),perTarget:TextOf("spendTiming","each")=="each");
        if(use=="live"){
          var doc=FrostGraphs.Read(p,"charge");
          foreach(var node in FrostGraphs.Nodes(doc).Where(n=>n.Type=="varGet"&&n.Stack==FrostGraphs.ChargeStock))node.Stack=FrostGraphs.SealName;
          ActorLibrary.Bind(p,"charge",doc);
        }
        break;
      }
      case "c1":slot="c1";FrostGraphs.First(p,N("permanent",30));break;
      case "boost":slot="skill";FrostGraphs.Boost(p,N("limited",15),N("life",60));break;
      case "publish":{
        slot="skill";
        FrostGraphs.Public(p,D("rate",100),N("gain",1),D("extra",100));
        foreach(var (host,title,key) in new[]{("skill",FrostGraphs.BaseRatio,"rate"),("skill",FrostGraphs.Gain,"gain"),("charge",FrostGraphs.Extra,"extra")}){
          var doc=FrostGraphs.Read(p,host);
          var input=doc.Nodes.Single(n=>n.Type=="input"&&n.Name==title);
          input.Unit=TextOf(key+".unit","number");
          input.ParameterHint=TextOf(key+".hint").Trim();
          ActorLibrary.Bind(p,host,doc);
        }
        break;
      }
      case "low" or "high":{
        bool high=cmd=="high";slot=high?"high_plunge":"low_plunge";
        FrostGraphs.Plunge(p,high,D(cmd+".ratio",100),N(cmd+".offset",20));break;
      }
      case "roster":slot="a1";FrostGraphs.Roster(p,N("count",1));break;
      case "burst":slot="burst";FrostGraphs.Burst(p,N("cost",60),N("cd",600));break;
      case "zone":slot="burst";FrostGraphs.Zone(p,N("life",180),D("radius",4),N("anchor",0));break;
      case "pulse":slot="burst";FrostGraphs.Pulses(p,N("first",15),N("gap",30),D("rate",100));break;
      case "share":slot="burst";FrostGraphs.Share(p,N("em",40),TextOf("stack","max"));break;
      case "forms":slot="attack1";FrostGraphs.Forms(p,D("form",100),N("cancel",29));break;
      case "passive":{
        slot="charge";
        FrostGraphs.Passives(p,N("a1",0),N("a4",50),N("c2",0),N("c3",1),N("c4",4),N("c5",1),N("c6",50),N("delay",6));
        break;
      }
      case "group":slot="burst";FrostGraphs.GroupPulse(p,D("radius",6),N("first",30),N("gap",60),D("rate",100));break;
      case "title":{
        var title=TextOf("roleTitle",a["name"].Str()).Trim();
        if(title.Length is <1 or >40)throw new InvalidDataException("角色名称须在 1 至 40 字之间。");
        a["name"]=title;
        var doc=FrostGraphs.Read(p,"burst");
        var label=TextOf("label",doc.Name).Trim();
        if(label.Length is <1 or >40)throw new InvalidDataException("节点组名称须在 1 至 40 字之间。");
        doc.Name=label;
        Appoint(p,"burst",doc);slot="burst";break;
      }
      default:throw new InvalidDataException("未定义的课程操作。");
    }
  }

  async Task Modify(string cmd,CancellationToken ct){
    if(cmd=="create"){
      if(Package!=null)throw new InvalidDataException("已创建独立角色。可继续填入角色资料。");
      var initial=await FrostGraphs.Blank();ct.ThrowIfCancellationRequested();
      var a=initial["actor"];
      a["name"]="";a["el"]="hydro";a["type"]="SWORD";a["asc"]="cd";a["charges"]=1;
      SaveDraft(initial,"skill",cmd,"独立编号已分配。请填写角色资料，确认战技次数和突破属性。");
      return;
    }
    if(Package==null)throw new InvalidDataException("请先创建练习角色。");
    if(cmd=="discard"){
      State.Remove("draft");State.Remove("draftSlot");State["page"]="craft";Message("已回到上次挂载的版本。");
      return;
    }
    if(cmd is "register" or "enlist"){
      if(cmd=="register"){
        var saved=await library.Save(Package);
        ct.ThrowIfCancellationRequested();
        Invalidate();
        Data["package"]=saved;Data["registered"]=true;
        Message("已注册到本次练习库 · 修订 "+saved["actor"]["revision"]+"。队伍仍保留原快照。",Green);
      }else{
        if(!Data["registered"].Yes())throw new InvalidDataException("请先保存并注册当前角色草稿。");
        // A resumed lab reconstructs its private registry from the frozen
        // draft, then enlists the compiler output of that registration.
        var id=Hero["id"].Str();
        if(!library.Members.ContainsKey(id))await library.Save(Package);
        var member=library.Members[id].Copy();
        ct.ThrowIfCancellationRequested();
        Invalidate();
        Data["member"]=ReleaseInputs.NewMember(member);
        Message("队伍已使用修订 "+member["avatar"]["revision"]+"。",Green);
      }
      return;
    }
    var next=Package.Copy();
    string slot=Card.Slot;
    BuildPart(next,cmd,ref slot);
    if(cmd=="profile"){
      await ActorLibrary.Compile(next);
      ct.ThrowIfCancellationRequested();
    }
    SaveDraft(next,slot,cmd,(cmd=="profile"?"角色资料已保存":ListName(next,slot)+" 已更新")+"。可在「源图」查看和继续编辑。");
  }

  static J[] Steps(Arr list)=>list.Select(x=>x.Copy()).ToArray();
  async Task Assess(FrostTrials suite,J package,CancellationToken ct,J queued=null){
    switch(Id[0]){
      case 'S':
        if(Id is "S5" or "S6"){
          if(queued==null)throw new InvalidDataException("练习队伍尚无角色。保存并注册后加入队伍。");
          if(Axis.Count!=1||Axis[0]["key"].Str()!="skill"||Axis[0]["times"].I()!=1)
            throw new InvalidDataException("试排轴只放一次 E。");
        }
        await suite.VerifyS(Id,package,ct,queued,queued==null?null:Steps(Axis));break;
      case 'M':await suite.VerifyM(Id,package,ct,Steps(Axis));break;
      case 'D' when Id=="D8":
        await suite.VerifyDelivery(package,Steps(Axis),Steps(Second),TextOf("cause"),ct,Data["fixEvidence"].Str());break;
      case 'D':await suite.VerifyD(Id,package,ct);break;
    }
  }

  async Task Validate(CancellationToken ct){
    if(Package==null)throw new InvalidDataException("先创建练习角色并保存草稿。");
    if(Id=="S6"&&State["restored"].Yes()){
      var original=new FrostTrials(lab);
      await original.VerifyS("S5",Package.Copy(),ct,Queue.Copy(),Steps(Axis));
      SyncAxis(original);State["page"]="result";
      Message("初版复放仍在 F21 命中。",Green);return;
    }
    int started=version;
    var tests=new FrostTrials(lab);
    tests.Proof.Slot=Card.Slot;
    try{
      Message("正在试排 · "+Card.Label,Blue);
      var member=Id is "S5" or "S6"?Queue?.Copy():null;
      await Assess(tests,Package.Copy(),ct,member);
      SyncAxis(tests);
      if(Id=="S5")Data["previousAxis"]=Axis.Copy();
      if(Id=="S6")State["late"]=true;
      if(Id=="D8")delivery=tests.Delivery;
      tests.Proof.Passed=true;
    }catch(Exception ex)when(ex is not OperationCanceledException){
      tests.Proof.Message=ex.Message;
    }
    ct.ThrowIfCancellationRequested();
    if(started!=version)return;
    SaveProof(tests.Proof);
    if(!tests.Proof.Passed&&lab.IsDemo)throw new InvalidDataException(Id+" 示范　"+tests.Proof.Message);
  }
  void SyncAxis(FrostTrials tests){
    if(tests.Primary==null)return;
    lab.SetPlan(tests.Primary);Data["hasAxis"]=true;
  }
  void SaveProof(FrostProof proof){
    proof.Basis=Basis();
    State["proof"]=JsonSerializer.SerializeToNode(proof);
    State["stamp"]=State["revision"].I();
    State["sample"]=0;
    State["page"]="result";
    if(!proof.Passed){
      State.Remove("picked");State.Remove("faultFixed");State.Remove("chart");
      if(proof.Slot!="")State["slot"]=proof.Slot;
    }
    Message(proof.Message,proof.Passed?Green:Gold);
  }
  async Task Restore(CancellationToken ct){
    if(!State["late"].Yes()||State["original"]==null||State["oldMember"]==null)
      throw new InvalidDataException("先将新修订更新到队伍，并确认 F27 的命中。");
    var old=State["original"].Copy();var member=State["oldMember"].Copy();
    var tests=new FrostTrials(lab);
    await tests.VerifyS("S5",old,ct,member,Steps(Axis));
    ct.ThrowIfCancellationRequested();
    SyncAxis(tests);
    var result=tests.Proof;
    var late=State["proof"]?.Deserialize<FrostProof>();
    var first=late?.Samples.FirstOrDefault();
    if(first!=null){
      result.Samples.Insert(0,first with{Name="撤销前 · F27"});
      result.Criteria.InsertRange(0,late.Criteria.Select(x=>x with{Name="新修订 · "+x.Name}));
    }
    result.Samples[1]=result.Samples[1] with{Name="还原初版 · F21"};
    result.Message="新修订在 F27 命中，初版仍在 F21 命中。已还原初版，可在下一难度继续。";
    result.Passed=true;
    // Restoring an older draft must not overwrite the exercise registry's
    // newer revision. Start an independent branch on the next registration.
    library=new ActorLibrary(Path.Combine(FrostDelivery.Temporary(),"characters"));
    await library.Save(old);ct.ThrowIfCancellationRequested();
    Data["package"]=old;Data["member"]=member;Data["registered"]=true;
    State["restored"]=true;State.Remove("late");
    Values["offset"]=20;
    SaveProof(result);
    State["sample"]=1;
  }
  async Task Archive(CancellationToken ct){
    if(lab.IsDemo)throw new InvalidOperationException("示范不会打开另存窗口。");
    if(State["proof"]?["Passed"].Yes()!=true)throw new InvalidDataException("请先完成本节验收。");
    if(delivery==null){
      var tests=new FrostTrials(lab);
      await Assess(tests,Package.Copy(),ct);
      delivery=tests.Delivery;
    }
    ct.ThrowIfCancellationRequested();
    var picker=new Microsoft.Win32.SaveFileDialog{Title="另存毕业包",Filter="霜印练习包 (*.zip)|*.zip",
      FileName="霜印-毕业包.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=true};
    if(picker.ShowDialog(Window.GetWindow(Root))!=true)return;
    var file=Path.GetFullPath(picker.FileName);
    var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
      using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))delivery.Write(stream);
      File.Move(temp,file,true);
    }finally{if(File.Exists(temp))File.Delete(temp);}
    Message("已保存 "+Path.GetFileName(file)+"，其中包含源图、两条排轴、发布包、独立回放和结课记录。",Green);
  }
}
