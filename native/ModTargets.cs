namespace Rotation;

partial class MainWin {
  internal async Task ApplyLibraryTarget(J candidate){
    if(busy)throw new InvalidOperationException("正在模拟，请等待当前样本结束。");
    var prior=plan.ToJsonString();
    var data=await Bridge("run",candidate,new Obj{["series"]=true,["spatial"]=true});
    if(busy||plan.ToJsonString()!=prior)throw new InvalidOperationException("试算期间排轴已改变，保留当前方案。");
    plan=candidate;Mark();Reload();actual=plan.Copy();result=data;BindReport();dirty=false;
    foreach(var pane in EnemyPanes())pane.Paint();
    RuleResult?.Invoke();RefreshMods();
  }
  sealed partial class ModManager {
    void Locate(string obj,string id,int revision=0){
      Refresh();
      var found=catalog.Find(obj,id,revision);
      if(revision==0)found=catalog.Items.FirstOrDefault(x=>x.Kind==obj&&x.Id==id&&x.State==ModState.Draft)??found;
      if(found!=null)Select(found);
    }
    void OpenTarget(BlueprintDoc doc){
      try{
        BlueprintDoc saved=null;
        w.EnemyWindow(w,doc,local=>saved=local).ShowDialog();
        if(saved!=null){
          var pkg=w.EnemyBook.Registered.GetValueOrDefault(saved.Id);
          int rev=pkg!=null&&J.DeepEquals(pkg["source"],EnemyLibrary.CompileSource(saved))?pkg["revision"].I():0;
          Locate("enemy",saved.Id,rev);
        }
      }catch(Exception ex){Tell(ex.Message,true);}
    }
    async void NewRules(J source=null){
      try{
        await w.Rules.Start();
        var definition=RuleBook.CloneDefinition(source??w.Rules.Template);
        if(source==null)definition["name"]="新规则集 · 普通直伤";
        var d=Dialog(w,"新建战斗规则",635,404);
        var name=Box(definition["name"].Str(),314);name.Tag="规则集名称";
        var info=Para("",Gold);
        async void Save(string mode){
          d.IsEnabled=false;
          try{
            string title=name.Text.Trim();
            if(title.Length is 0 or >64)throw new InvalidDataException("名称长度应为 1 至 64 个字符。");
            definition["name"]=title;
            if(mode=="publish")await w.Rules.PublishSource(definition);else w.Rules.StoreDraft(definition);
            d.Close();w.RefreshMods();Locate("rules",RuleBook.Id(definition));
            if(mode=="edit"){w.Rules.Open(definition);w.OpenModArea("战斗规则");}
          }catch(Exception ex){info.Text=ex.Message;d.IsEnabled=true;}
        }
        var body=Col(T("战斗规则",Blue,16,true),Labelled("名称",name,84),Labelled("编号",T(RuleBook.Id(definition),Dim,12),84),
          Para("以「"+RuleBook.Title(source??w.Rules.Template)+"」为起点。公式组和内部编号独立，公开修正端口保留兼容编号。"),
          Para("在战斗规则工作区调整公式、修正端口和分组。保存并注册后仍需单独选择只读对照或局部启用。"));
        d.Content=Block(Docked(body,bottom:Col(info,Wrap(Btn("取消",d.Close),Btn("保存草稿",()=>Save("draft")),
          Btn("编辑节点",()=>Save("edit")),Btn("保存并注册",()=>Save("publish"),true)))),PanelBg,14);
        d.ShowDialog();
      }catch(Exception ex){Tell(ex.Message,true);}
    }
    async void CopyNative(ModEntry item,string mode=null){
      try{
        if(mode=="growth"&&item.Kind=="actor"){
          w.EditActor(w,await AtomicGrowth.Create(item.Id),()=>{w.RefreshActors();Refresh();});return;
        }
        if(mode=="nodes"&&item.Nodes is {} recipe){
          if(recipe.Actor!=null)w.EditActor(w,await recipe.Actor(),()=>{w.RefreshActors();Refresh();});
          else OpenGear(recipe.Equipment(item,w.db),false);
          return;
        }
        var info=item.Data["info"];
        switch(item.Kind){
          case "rules":NewRules();break;
          case "actor":
            w.EditActor(w,await ActorLibrary.Blank(item.Id),()=>{w.RefreshActors();Refresh();});
            break;
          case "enemy":
            if(info==null){OpenTarget(EnemyLayout.New("训练木桩"));break;}
            var profile=info["modes"][mode??info["modes"].Pairs().First().Key];
            var doc=EnemyLayout.New(item.Name+" · 参数副本",profile);
            doc.Nodes.Single(n=>n.Type=="enemyProfile").Value=profile["monster"]["hp"].D(10000);
            doc.Enemy.Tags=info["family"].Str()+" · "+profile["monster"]["difficulty"]+" · 基础参数副本";
            OpenTarget(doc);break;
          case "weapon":case "set":
            var gear=new GearDefinition();
            if(item.Kind=="weapon"){gear.Type=info["type"].Str();gear.Star=info["star"].I();gear.Curve=item.Id;}
            OpenGear(new BlueprintDoc{Kind=item.Kind,Name=item.Name+" · 副本",Id=Blueprint.NewObjectId(),Gear=gear},false);break;
        }
      }catch(Exception ex){Tell(ex.Message,true);}
    }
    void NativeActions(ModEntry item,WrapPanel actions){
      if(item.Kind=="enemy"){
        if(item.Data["info"] is {} native){
          foreach(var (key,profile) in native["modes"].Pairs()){
            var label=string.Join(" / ",profile["monster"]["targetHP"].AsArray().Select(h=>F(h.D())));
            detail.Children.Add(Para(w.ModeName(key)+"    Lv."+profile["enemy"]+"   ·   生命值 "+label+"   ·   抗性 "+profile["res"]+"%",Blue));
            actions.Children.Add(Btn("选用 "+key,()=>SelectTarget(item,key)));
            actions.Children.Add(Btn("复制 "+key+" 参数",()=>CopyNative(item,key)));
          }
          detail.Children.Add(Para("直接选用保留原生近似机制。参数副本只取首个目标的基础生命值、等级、数量与抗性。同组目标共用初始属性，阶段需自行挂载。",Gold));
        }else{
          actions.Children.Add(Btn("选用木桩",()=>SelectTarget(item)));
          actions.Children.Add(Btn("新建有限生命木桩",()=>CopyNative(item)));
        }
      }else if(item.Kind is not ("element" or "reaction")){
        if(item.Nodes is {AttributesOnly:false} recipe){
          actions.Children.Add(Btn("从节点创建",()=>CopyNative(item,"nodes"),true,"创建可独立编辑的副本，保留内置对象"));
          detail.Children.Add(Para(recipe.Scope,recipe.Partial?Gold:Blue));
          detail.Children.Add(Para((item.Kind=="actor"?"在角色工坊中打开各技能的源图。":"打开「管理节点组」，在对应效果下点击「编辑独立副本」。")+
            (recipe.Partial?"副本仅含列出的效果，不会自动补齐原生效果。":"副本可独立保存和发布。")));
        }
        if(item.Kind=="actor"&&AtomicGrowth.Has(item.Id)){
          actions.Children.Add(Btn("仅复制成长",()=>CopyNative(item,"growth"),false,"独立角色，带成长与突破表，技能从零搭建"));
          detail.Children.Add(Para("「仅复制成长」保留元素、武器类型、成长与突破数据。技能与天赋需要自行搭建，动作默认倍率为零。"));
        }
        if(item.Nodes is {AttributesOnly:true} data)detail.Children.Add(Para(data.Scope,Blue));
        actions.Children.Add(Btn(item.Kind=="rules"?"复制规则":"复制基础资料",()=>CopyNative(item),item.Nodes is not {AttributesOnly:false}));
      }
    }
    async void SelectTarget(ModEntry item,string difficulty=null){
      IsEnabled=false;
      try{
        var candidate=w.plan.Copy();
        if(item==null)EnemyLibrary.Restore(candidate);
        else if(item.Builtin){
          EnemyLibrary.RemoveOverlay(candidate);
          EnemyLibrary.Restore(candidate);
          candidate.AsObject().Remove("monster");
          if(difficulty!=null)foreach(var (key,value) in item.Data["info"]["modes"][difficulty].Pairs())candidate[key]=value.Copy();
        }else{
          ModStorage.Verify(Home,item);
          if(item.State!=ModState.Published)throw new InvalidOperationException("请先启用目标。");
          EnemyLibrary.Bind(candidate,item.Data);
        }
        await w.ApplyLibraryTarget(candidate);
        Refresh();Tell(item==null?"已切回原敌人。":"已使用 "+item.Name+" 试算，排轴保存了本次选择。");
      }catch(Exception ex){Tell(ex.Message,true);}
      finally{IsEnabled=true;}
    }
    async void SelectRule(ModEntry item,string mode){
      IsEnabled=false;
      try{
        if(item!=null)ModStorage.Verify(Home,item);
        await w.BindRules(item==null?null:RuleBook.Binding(item.Data,mode));
        w.RefreshMods();Refresh();Tell(TitleOf(w.BoundRules));
      }catch(Exception ex){Tell(ex.Message,true);}
      finally{IsEnabled=true;}
    }
    void TargetActions(ModEntry item,WrapPanel actions){
      if(item.State==ModState.Published&&item.Kind=="enemy")actions.Children.Add(Btn(item.Data?["program"]?["overlay"].Yes()==true?"挂载行动并模拟":"选为目标并模拟",()=>SelectTarget(item),true));
      if(item.Kind=="enemy"&&(w.plan["enemyBlueprint"]!=null||EnemyLibrary.OverlayOf(w.plan)!=null))actions.Children.Add(Btn(EnemyLibrary.OverlayOf(w.plan)!=null?"移除行动方案":"切回原敌人",()=>SelectTarget(null)));
      if(item.Kind=="rules"){
        if(item.State==ModState.Published){
          actions.Children.Add(Btn("只读对照",()=>SelectRule(item,"compare"),true));
          actions.Children.Add(Btn("局部启用",()=>SelectRule(item,"local"),false,"先在当前方案试算，通过后接管普通直伤。"));
        }
        if(w.BoundRules!=null)actions.Children.Add(Btn("切回原生结算",()=>SelectRule(null,"native")));
      }
    }
  }
}
