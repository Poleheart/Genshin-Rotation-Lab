namespace Rotation;

partial class MainWin {
  sealed class TopicInventory(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("inventory","练度与库存","导入两件同词条生之花，核对强化和换装，再给凯亚与丽莎生成不重复占用的试配建议。",9,l=>new TopicInventory(l),[
      new("load","保留两件同词条装备","预检合成 GOOD 文件，确认导入。看同样的两件花是否获得各自的实例编号。","先预检，再导入。两件的属性相同，一件闲置，一件由凯亚持有。自动重复核对同一文件时应为两件重复。","faq/library"),
      new("reconcile","关联强化后的原件","复核第二次盘点。闲置的花强化到了 +4，原来凯亚的花转给了丽莎。把 +4 的花关联到原件。","点「预检第二次盘点」。选择「关联闲置原件」再确认。可先试选「新增一件」，查看为什么会多出第三件。","faq/library"),
      new("trial","检查占用冲突","允许队内借用，运行试配。选中秒伤最高且两人佩戴不同实例的方案，按相同种子复算。","两人各有两种选择，同一件不能占两个位置。查看冲突排除数量，选中一行，点「复算并生成建议」。","faq/library"),
      new("summary","预览脱敏摘要","勾选「基线与试算」和「装备与借用关系」，生成本地摘要并核对两件匿名物品。","取消所有字段可观察空选区。导出到临时练习目录是可选操作，不会连接外部模型或上传。","faq/library")
    ],unavailable:Availability());

    static string Availability(){
#if LESSON_INVENTORY
      foreach(var file in new[]{"inventory.cjs","inventory-read.cjs","inventory-merge.cjs","inventory-trial.cjs","inventory-budget.cjs","inventory-data.json"})
        if(!File.Exists(Path.Combine(Root,"core",file)))return "背包模块不完整，缺少 "+file+"。请使用含练度库的版本。";
      return null;
#else
      return "当前版本尚未装入练度库与库存模块。安装对应版本后可以练习。";
#endif
    }

    static readonly string[] Fields=["trial","equipment","coverage"];
    static readonly string[] Labels=["基线与试算","装备与借用关系","覆盖与更新时间"];
    static readonly string[] Choices=["本次先跳过","新增一件","关联闲置原件"];
    static string Synthetic(bool second){
      static Obj Stat(string key,double value)=>new(){["key"]=key,["value"]=value};
      static Obj Flower(string owner,bool leveled){
        var stats=new Arr(Stat("critRate_",3.9),Stat("critDMG_",7.8),Stat("eleMas",23));
        if(leveled)stats.Add(Stat("atk_",5.8));
        return new(){["slotKey"]="flower",["setKey"]="EmblemOfSeveredFate",["mainStatKey"]="hp",
          ["rarity"]=5,["level"]=leveled?4:0,["lock"]=false,["location"]=owner,["substats"]=stats};
      }
      return new Obj{["format"]="GOOD",["version"]=1,["source"]="yas",
        ["artifacts"]=new Arr(Flower("",second),Flower(second?"Lisa":"Kaeya",false))}.ToJsonString();
    }
    Obj Plan(){
      var p=Lab.Catalog["presets"].AsArray().First(a=>a["team"].AsArray().Count==1&&a["team"][0]["id"].Str()=="kaeya").Copy().AsObject();
      p["team"].AsArray().Add(Lab.Catalog["people"].AsArray().Single(a=>a["id"].Str()=="lisa")["default"].Copy());
      p["title"]="教学数据 · 两件同词条的生之花";p["duration"]=6;p["cycles"]=1;p["iterations"]=1;p["fixedSeed"]=3919;
      p["steps"]=new Arr(ActionRow("skill"),ActionRow("skill",who:1));return p;
    }
    internal override void Begin(){State["hasAxis"]=false;Lab.SetPlan(Plan());}
    J Bag=>State["bag"];
    Arr Items=>Bag?["items"] as Arr;
    J Report=>State["trialResult"];
    Arr Results=>Report?["groups"]?["now"] as Arr;
    int Decision=>Int("decision",0,2,0);
    int Picked=>State["candidate"].I(-1);
    bool Team=>Int("borrow",0,1,0)==1;
    bool Loaded=>Items is {Count:2}&&State["initialIds"] is Arr {Count:2} ids&&
        ids.Select(v=>v.Str()).ToHashSet().SetEquals(Items.Select(i=>i["id"].Str()))&&
        Items.Select(i=>i["id"].Str()).Distinct().Count()==2&&State["repeated"].I()==2;
    bool Linked=>Loaded&&Flag("linked")&&Items.SingleOrDefault(x=>x["level"].I()==4)?["id"].Str()==State["idle"].Str()&&
        Items.Count(x=>x["location"].Str()=="lisa"&&x["level"].I()==0)==1;
    bool Exclusive=>Linked&&Team&&Picked>=0&&Results?.At(Picked) is J choice&&Flag("verified")&&
        Report["stats"]["complete"].Yes()&&Report["stats"]["conflicts"].I()>0&&
        choice["selection"]["ids"].AsArray().Select(x=>x.Str()).ToHashSet().SetEquals(Items.Select(i=>i["id"].Str()))&&
        choice["swaps"].AsArray().Select(x=>x["owner"].Str()).Distinct().Count()==2&&
        choice["outcome"]["dps"].D()==Results.Max(r=>r["outcome"]["dps"].D());
    J Digest=>State["digest"];
    bool Anonymized=>Exclusive&&Digest?["fields"]?["trial"]?["canApply"].Yes()==true&&
        Digest["fields"]["equipment"] is Arr {Count:2} gear&&gear.Select(x=>x["item"].Str()).Distinct().Count()==2&&Private(Digest);
    bool Private(J doc){
      if(doc==null||Items==null||doc["format"].Str()!="genshin-rotation/inventory-summary"||
          doc["fields"] is not Obj {Count:>0} fields||fields.Any(kv=>!Fields.Contains(kv.Key))||
          doc.Pairs().Any(kv=>kv.Key is not ("version" or "format" or "fields")))return false;
      var json=doc.ToJsonString();
      return Items.All(i=>!json.Contains(i["id"].Str(),StringComparison.Ordinal))&&
        !Regex.IsMatch(json,"(kaeya|lisa|uid|sourceFile|roster|userName|\\\\Users\\\\)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    internal override string Summary()=>Anonymized?
      $"两件装备都有独立编号。试配排除 {Report["stats"]["conflicts"]} 种重复占用，复算了两人方案。已生成本地脱敏摘要，未发送。":"仅使用合成的 GOOD 练习文件。";
    internal override LessonVerdict Evaluate(string step){
      if(step=="load"||!Loaded)return Need(Loaded,"两件花有两个实例编号。同文件复查两件重复，没有新增。",State["pending"]==null?"先预检两件同词条的生之花。":"确认导入本次预检的两件物品。");
      if(step=="reconcile"||!Linked)return Need(Linked,"保留了两个原编号。一件强化至 +4，另一件转给丽莎。",State["review"]==null?"请预检第二次盘点。":
          Decision==2?"请确认复核结果。":"强化后仍是原来的闲置物品。试着关联原件。");
      if(step=="trial"||!Exclusive)return Need(Exclusive,"两人各用一件花。已按同一随机种子复算候选。",
          !Team?"请选择队内借用。":Report==null?"请运行试配。":Picked<0?"选择一个候选。":!Flag("verified")?"请点击复算并生成建议。":"比较两种合法方案，选择秒伤较高的候选。");
      return Need(Anonymized,Summary(),!Flag("fields.trial")||!Flag("fields.equipment")?"同时勾选试算和装备两个字段。":"重新生成摘要，检查匿名物品与试算。");
    }
    async Task<J> Request(Obj q,CancellationToken ct){
      using var cancel=CancellationTokenSource.CreateLinkedTokenSource(ct,Lab.Token);
      cancel.Token.ThrowIfCancellationRequested();
      var response=await Bridge("inventory",null,q,cancel.Token);
      cancel.Token.ThrowIfCancellationRequested();
      return response;
    }
    Task<J> Preview(J source,bool second,CancellationToken ct,Obj options=null)=>Request(new(){
      ["op"]="preview",["state"]=source.Copy()??new Obj{["items"]=new Arr(),["receipts"]=new Arr()},
      ["time"]=second?"2026-01-11":"2026-01-10",["options"]=options??new Obj(),
      ["files"]=new Arr(new Obj{["text"]=Synthetic(second)})
    },ct);
    async Task Load(CancellationToken ct){
      if(Loaded){Tell("这批教学数据已在练习库存中，重复导入不会增加实例。");return;}
      var test=await Preview(null,false,ct);
      var pair=test["state"]?["items"] as Arr;
      Require(pair is {Count:2}&&J.DeepEquals(pair[0]["subs"],pair[1]["subs"])&&pair[0]["id"].Str()!=pair[1]["id"].Str()&&
        test["counts"]["新增"].I()==2,"同词条的两件生之花没有识别成两个独立实例。");
      State["pending"]=test["state"].Copy();Redraw();Lab.Changed();Tell("预检新增两件。确认后才写入本课的内存副本。");
    }
    async Task Accept(CancellationToken ct){
      if(Loaded||State["pending"] is not J bag){Tell("请先预检合成的 GOOD 文件。",true);return;}
      var check=await Preview(bag,false,ct);
      Require(check["state"]==null&&check["counts"]["重复"].I()==2,"重复预检时不应再次新增。");
      State["bag"]=bag.Copy();
      State["initialIds"]=new Arr(Items.Select(i=>i["id"].Copy()).ToArray());
      State["idle"]=Items.Single(i=>i["location"].Str()=="")["id"].Str();
      State["repeated"]=check["counts"]["重复"].I();State.Remove("pending");
      Redraw();Lab.Changed();Tell("导入两件，重复预检同一文件时两件均识别为重复。");
    }
    async Task Scan(CancellationToken ct){
      if(!Loaded||Linked){Tell(Linked?"强化后的装备已关联。":"请先导入第一次盘点的装备。",true);return;}
      var preview=await Preview(Bag,true,ct);
      var check=preview["rows"].AsArray().Single(x=>x["status"].Str()=="复核");
      Require(check["candidates"].AsArray().Count==1&&check["candidates"][0].Str()==State["idle"].Str(),"没有唯一待核对的强化候选。");
      State["review"]=new Obj{["token"]=check["token"].Str(),["reason"]=check["reason"].Str(),["candidate"]=check["candidates"][0].Str()};
      Redraw();Lab.Changed();Tell("第二次盘点中，闲置的生之花新增了攻击力词条。请确认与原件的关系。");
    }
    async Task Reconcile(CancellationToken ct){
      if(!Loaded||Linked||State["review"] is not J review){Tell(Linked?"两条记录已经合并到原件。":"请先预检第二次盘点。",true);return;}
      string option=Decision switch{0=>"skip",1=>"new",_=>"link:"+review["candidate"].Str()};
      var preview=await Preview(Bag,true,ct,new Obj{["decisions"]=new Obj{[review["token"].Str()]=option}});
      var updated=preview["state"]?["items"] as Arr;
      if(updated==null||updated.Count!=2||!updated.Any(i=>i["id"].Str()==State["idle"].Str()&&i["level"].I()==4)){
        Tell(updated?.Count>2?"这会产生第三件装备。练习只强化了已有物品，请改为关联闲置原件。":"跳过后闲置物品仍是 +0，请关联到对应的强化记录。",true);
        return;
      }
      Require(Items.All(item=>updated.Any(i=>i["id"].Str()==item["id"].Str())),"合并时原件编号不应改变。");
      State["bag"]=preview["state"].Copy();State["linked"]=true;
      Redraw();Lab.Changed();Tell("两条记录都已更新，物品总数仍为 2。");
    }
    Obj TrialQuery(bool verify){
      Obj Role(int who)=>new(){["team"]=0,["who"]=who,["slots"]=new Arr(0)};
      var q=new Obj{
        ["op"]=verify?"verify":"trial",["state"]=Bag.Copy(),["plans"]=new Arr(Plan()),
        ["options"]=new Obj{["seed"]=3919,["samples"]=2,["budget"]=6,["roles"]=new Arr(Role(0),Role(1)),
          ["upgrades"]="none",["stable"]=false,["borrow"]=Team?"team":"none"}
      };
      if(verify)q["candidate"]=Results[Picked].Copy();
      return q;
    }
    void ForgetSummary(){
      State.Remove("digest");State.Remove("export");
    }
    void Invalidate(){
      ForgetSummary();
      State.Remove("verified");State.Remove("sections");State.Remove("recommendation");
    }
    async Task Trial(CancellationToken ct){
      if(!Linked){Tell("请先合并第二次盘点的复核结果。",true);return;}
      var outcome=await Request(TrialQuery(false),ct);
      Require(outcome["groups"]["now"] is Arr {Count:>0},"没有找到两人都能使用的生之花。");
      State["trialResult"]=outcome;State.Remove("candidate");Invalidate();Redraw();Lab.Changed();
      Tell("已检查 "+Report["stats"]["checked"]+" 个候选，排除重复占用 "+Report["stats"]["conflicts"]+" 种。");
    }
    async Task VerifyCandidate(CancellationToken ct){
      if(!Linked||Results?.At(Picked) is not J selected){Tell("在试配候选表中选中一行后再复算。",true);return;}
      var verified=await Request(TrialQuery(true),ct);
      Require(verified["applicable"].Yes()&&verified["row"]["proof"].Str()==selected["proof"].Str(),"候选复算不一致，已保留原配装。");
      Invalidate();
#if LESSON_INVENTORY
      // InventoryDigest only needs a snapshot. Avoid loading, creating or
      // saving any user, offline profile, UID, file import or cloud resource.
      var data=new InventorySnapshot(new InventoryProfile("lesson","","教学样本","1","",Items.Count,""),
          Bag.Copy().AsObject(),new Arr(),null);
      var digest=new InventoryDigest(data,new Arr(Plan()),Report,selected,verified);
      var full=digest.Select(Fields.Intersect(digest.Available));
      Require(Private(full),"摘要含有物品编号或身份字段。");
      State["sections"]=full;State["recommendation"]=InventoryDigest.Explain(full);
      State["verified"]=true;
#endif
      Redraw();Lab.Changed();Tell(Exclusive?"试配已经复算。可在下方选择脱敏字段。":"可比较其他分配或打开队内借用。",!Exclusive);
    }
    void Summarize(){
      ForgetSummary();
      if(!Exclusive){Tell("请先复算双人试配建议。",true);Lab.Changed();return;}
      var doc=State["sections"].Copy().AsObject();
      var fields=doc["fields"].AsObject();
      foreach(string field in fields.Select(i=>i.Key).ToList())if(!Fields.Contains(field)||!Flag("fields."+field))fields.Remove(field);
      if(fields.Count==0){Tell("未选择字段，未生成摘要。",true);Redraw();Lab.Changed();return;}
      Require(Private(doc),"预览不能包含本机实例编号。");
      State["digest"]=doc;Redraw();Lab.Changed();
      if(Lab.Find("preview") is {} preview)preview.Loaded+=(_,_)=>{if(Lab.Active)preview.BringIntoView();};
      Tell("已生成 "+fields.Count+" 组字段。仅供本地预览，未发送。");
    }
    void Export(){
      if(!Anonymized){Tell("请先用试算和装备两个字段生成摘要。",true);return;}
      string path=Path.Combine(PracticeFolder("inventory"),"教学数据-试配摘要.json");
      Atomic(path,Digest.ToJsonString(Pretty));
      var read=J.Parse(File.ReadAllText(path));
      Require(Private(read)&&J.DeepEquals(read,Digest),"导出后回读与预览不一致。");
      State["export"]=true;Tell("已在临时练习目录导出并回读「教学数据-试配摘要.json」。退出后丢弃。");Lab.Changed();
    }
    static string ID(J item)=>item["id"].Str()[^8..];
    FrameworkElement InventoryPanel(){
      var first=Items??State["pending"]?["items"] as Arr;
      var box=Col(Heading("01  ·  练习库存","教学数据  ·  两次盘点均为本地合成 GOOD，无真实账号"),
        Wrap(Job("load","预检两件生之花",Load,!Loaded&&first==null),Job("apply","确认导入",Accept,!Loaded&&first!=null),
          T(Loaded?"已导入 2 件　·　同一文件复查重复 2 件":first==null?"尚未预检":"预检新增 2 件，尚未写入",Green)));
      if(first!=null)foreach(var x in first){
        string hero=x["location"].Str() switch{"kaeya"=>"凯亚","lisa"=>"丽莎",_=>"闲置"};
        box.Children.Add(Wrap(T("…"+ID(x),Blue),T(x["name"].Str()+"　+"+x["level"]+"　"+hero),T(
          string.Join("　",x["subs"].AsArray().Select(s=>Lab.Catalog["stats"][s[0].Str()].Str()+" "+s[1])),Dim)));
      }
      var pick=Choice("decision","强化候选的处理方式",Choices,0,null,147);
      pick.IsEnabled=!Linked;
      box.Children.Add(Wrap(Job("reconcile","预检第二次盘点",Scan,Loaded&&!Linked),pick,Job("resolve","确认复核",Reconcile,false)));
      if(State["review"] is {} review)box.Children.Add(Para(!Linked?
        $"闲置 +4  ·  {review["reason"]}　候选编号 …{review["candidate"].Str()[^8..]}":"复核通过。强化与转移没有改变物品编号。",Linked?Green:Gold));
      return box;
    }
    FrameworkElement SummaryPanel(){
      var content=Col();
      void Update(){
        content.Children.Clear();
        if(!Flag("verified")){
          content.Children.Add(T("尚未复算。试配和装备摘要尚未生成。",Dim));return;
        }
        if(!Fields.Any(f=>Flag("fields."+f)))content.Children.Add(T("未选择字段，不会导出空摘要。",Dim));
        else if(Digest==null)content.Children.Add(T("请生成当前选中字段的摘要。",Dim));
        if(Digest==null)return;
        var fields=Digest["fields"];
        if(fields["trial"] is {} trial)content.Children.Add(T("试算　"+trial["candidate"]+"　基线 "+F(trial["baseline"].D(),2)+"　复算 "+F(trial["result"].D(),2),Green));
        if(fields["equipment"] is Arr gear)content.Children.Add(Para(gear.Count==0?"装备　0 件":"装备　"+
          string.Join("　",gear.Select(g=>g["role"]+" 使用 "+g["item"])),Blue));
        if(fields["coverage"] is {} coverage){
          static string Number(J entry)=>entry?["provided"].Yes()==true?entry["records"].I()+" 条":"未提供";
          content.Children.Add(Para("覆盖　圣遗物 "+Number(coverage["artifacts"])+"　角色 "+Number(coverage["characters"])+
            "　武器 "+Number(coverage["weapons"])+"　材料 "+Number(coverage["materials"]),Dim));
        }else content.Children.Add(T("本次预览没有包含覆盖与更新时间。",Dim));
        var json=Anchor("preview",Accessible(Box(Digest.ToJsonString(Pretty)),"本机生成的教学摘要"));
        json.IsReadOnly=true;json.AcceptsReturn=true;json.TextWrapping=TextWrapping.Wrap;json.Height=128;
        json.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;content.Children.Add(json);
      }
      var choices=Wrap();
      foreach(int i in Enumerable.Range(0,Fields.Length)){
        var toggle=Toggle("fields."+Fields[i],Labels[i],()=>{ForgetSummary();Update();});
        choices.Children.Add(toggle);
      }
      var panel=Col(Heading("03  ·  本地脱敏摘要","教学用数据　·　临时练习目录　·　未连接外部模型"),
        choices,Wrap(Command("summary","生成摘要",Summarize,true),Command("export","练习导出",Export)),content);
      Update();return panel;
    }
    protected override UIElement Draw(){
      string text=State["recommendation"].Str();
      var advice=Para(string.Join("　",text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Take(2)),Green);
      if(text!="")advice.ToolTip=text;
      var bottom=Block(SummaryPanel(),Back);
      var mode=Choice("borrow","允许借用的范围",["仅本人及闲置","队内借用"],0,()=>{
        State.Remove("trialResult");State.Remove("candidate");Invalidate();Redraw();
      },141);
      var mid=Col(Heading("02  ·  两人试配","凯亚 E → 丽莎 E　·　只替换生之花　·　其余装备固定"),
        Wrap(mode,Job("trial","运行试配",Trial,Linked),Job("verify","复算并生成建议",VerifyCandidate,false)));
      if(Results!=null){
        var grid=Anchor("offers",Accessible(Table(("凯亚","Kaeya",146),("丽莎","Lisa",146),("秒伤","Dps",105),("提升","Delta",0)),"生之花试配建议"));
        grid.Height=97;grid.SelectionUnit=DataGridSelectionUnit.FullRow;
        grid.ItemsSource=Results.Select(r=>{
          string Item(int slot){
            var swap=r["swaps"].AsArray().Single(x=>x["who"].I()==slot);
            return "…"+ID(swap)+"　+"+swap["level"];
          }
          return new{Kaeya=Item(0),Lisa=Item(1),Dps=F(r["outcome"]["dps"].D(),2),Delta=F(r["delta"].D(),2)};
        }).ToList();
        if(Picked>=0)grid.SelectedIndex=Picked;
        grid.SelectionChanged+=(_,_)=>{
          if(!Lab.Active||grid.SelectedIndex<0||Results==null)return;
          State["candidate"]=grid.SelectedIndex;Invalidate();advice.Text="";bottom.Child=SummaryPanel();Lab.Changed();
        };
        mid.Children.Add(T("排除重复占用 "+Report["stats"]["conflicts"]+" 种。保留 "+Results.Count+" 种可用方案。",Dim));
        mid.Children.Add(grid);
      }
      mid.Children.Add(advice);return Scroll(Col(InventoryPanel(),mid,bottom));
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      if(!Loaded){await Load(ct);await Accept(ct);}
      if(step=="load")return;
      if(!Linked){await Scan(ct);State["decision"]=2;await Reconcile(ct);}
      if(step=="reconcile")return;
      if(!Exclusive){
        State["borrow"]=1;await Trial(ct);
        ((DataGrid)Lab.Find("offers")).SelectedIndex=0;await VerifyCandidate(ct);
      }
      if(step=="trial")return;
      foreach(string f in Fields)State["fields."+f]=true;
      Summarize();
    }
    internal override async Task Verify(CancellationToken ct){
      Require(Anonymized,"摘要未完成匿名化。");
      Require(Digest["fields"]["coverage"]["artifacts"]["provided"].Yes()&&
          !Digest["fields"]["coverage"]["weapons"]["provided"].Yes(),"未导入的记录不能当作确认为空。");
      Export();Require(Flag("export"),"没有回读脱敏练习摘要。");
      var request=TrialQuery(true);
      var ids=request["candidate"]["selection"]["ids"];
      ids[1]=ids[0].Copy();
      bool refused=false;
      try{await Request(request,ct);}catch(Exception e) when(e is not OperationCanceledException){refused=true;}
      Require(refused,"复算允许两人占用同一件装备。");
      foreach(var f in Fields)State["fields."+f]=false;Summarize();
      Require(Digest==null&&!Flag("export"),"空选区不应保留上次的摘要。");
    }
  }
}
