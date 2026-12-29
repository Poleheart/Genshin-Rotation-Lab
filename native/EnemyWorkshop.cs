namespace Rotation;

partial class MainWin {
  // The modal editor owns a private graph. Only its Apply button can replace
  // the parent draft. Root nodes keep their IDs for links in the combat log.
  Window EnemySourceWindow(Window owner,BlueprintDoc input,string focus,Action<BlueprintDoc> accept){
    var d=Dialog(owner,"目标源图   /   "+input.Name,Math.Min(1440,DesktopBounds.Visible.Width),Math.Min(895,DesktopBounds.Visible.Height));
    var s=new BlueprintSession(Home,Blueprint.CopyGraph(input)){Embedded=true};
    var pane=new BlueprintPane(this,s);
    var note=Para("在同一图上编辑敌人事件和数值。新建的独立节点默认留在主图，可回到挂载页分组。");
    void Save(){
      try{
        if(!pane.ApplyChildren())return;
        var doc=Blueprint.CopyGraph(s.Doc);
        if(doc.Enemy!=null)foreach(var group in doc.Enemy.Mounts)
          group.Members.RemoveAll(id=>!doc.Nodes.Any(n=>n.Id==id));
        accept(doc);d.Close();
      }catch(Exception ex){note.Text=ex.Message;note.Foreground=B(Gold);}
    }
    d.Content=Docked(pane,bottom:Block(Docked(note,right:Wrap(Btn("取消",d.Close),Btn("应用源图",Save,true))),Bar,6));
    d.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
    d.Loaded+=(_,_)=>{pane.FitView();if(focus!=""&&s.Doc.Nodes.Any(n=>n.Id==focus)){pane.SelectNode(focus);pane.SeeEnemy(focus);}};
    return d;
  }
  internal Window EnemyWindow(Window parent,BlueprintDoc input,Action<BlueprintDoc> accept=null){
    var doc=Blueprint.CopyGraph(input);
    var d=Dialog(parent,"目标定义   /   "+doc.Name,934,Math.Min(772,DesktopBounds.Visible.Height));
    var notice=Para("",Gold);var tabs=new TabControl{Tag="目标标签"};
    var basic=Col();var parts=Col();var graph=Col();
    foreach(var (label,page) in new[]{("基本资料",basic),("挂载节点组",parts),("节点与阶段",graph)})
      tabs.Items.Add(new TabItem{Header=label,Content=Scroll(Block(page,PanelBg,13))});
    void Run(Action go){
      try{notice.Text="";go();}catch(Exception ex){notice.Text=ex.Message;notice.Foreground=B(Gold);}
    }
    void Nodes(string first=""){
      EnemySourceWindow(d,doc,first,next=>{doc=next;Draw();}).ShowDialog();
    }
    NumericField Number(string tag,double value,double min,double max,bool whole,Action<double> update){
      var input=new NumericField(value.ToString("0.########",CultureInfo.InvariantCulture),min,max,whole,
        v=>update(double.Parse(v,CultureInfo.InvariantCulture)),128);
      input.Tag=tag;return input;
    }
    void Settings(){
      basic.Children.Clear();var meta=doc.Enemy??=new();
      var name=Box(doc.Name,332,v=>doc.Name=v.Trim());name.Tag="目标名称";
      var tags=Box(meta.Tags,332,v=>meta.Tags=v);tags.Tag="目标标签文本";
      basic.Children.Add(T("目标资料",Blue,16,true));
      basic.Children.Add(Labelled("显示名称",name,106));
      basic.Children.Add(Labelled("检索标签",tags,106));
      basic.Children.Add(Labelled("目标编号",T(doc.Id,Dim,12),106));
      var profile=doc.Nodes.FirstOrDefault(n=>n.Type is "enemyProfile" or "sceneMain" or EnemyActions.Overlay);
      if(profile?.Type==EnemyActions.Overlay){
        basic.Children.Add(Para("独立行动方案只覆盖出招，沿用当前敌人的生命值、抗性、位置及阶段。移除后恢复此前的行动设置。",Green));
        basic.Children.Add(Wrap(Btn("管理节点组",()=>tabs.SelectedIndex=1,true),Btn("编辑源图",()=>Nodes())));
        return;
      }
      if(profile==null)basic.Children.Add(Para("缺少「敌人定义」。请到源图添加。",Gold));
      else if(doc.Links.Any(l=>l.To.Node==profile.Id&&l.To.Port=="value"))basic.Children.Add(Wrap(T("生命值上限由连线传入",Gold),Btn("查看定义",()=>Nodes(profile.Id))));
      else basic.Children.Add(Labelled("生命值上限",Number("目标生命",profile.Value,1,999999999,false,x=>profile.Value=x),106));
      basic.Children.Add(Wrap(Btn("管理节点组",()=>tabs.SelectedIndex=1,true),Btn("编辑源图",()=>Nodes())));
      basic.Children.Add(T("战斗环境",Blue,15,true));
      var env=meta.Environment;
      basic.Children.Add(Check("应用目标时同时载入以下环境",env!=null,on=>{
        meta.Environment=on?EnemyLayout.Settings(plan):null;Settings();
      }));
      if(env==null){
        basic.Children.Add(Para("沿用排轴的等级、抗性、目标数量、位置和初始元素附着。"));return;
      }
      var fields=Wrap();
      if(profile?.Type=="sceneMain")basic.Children.Add(Para("对象数量、位置、半径和触达高度由源图里的对象声明决定。",Green));
      foreach(var f in EnemyLayout.Fields){
        if(profile?.Type=="sceneMain"&&f.Key is "targets" or "radius" or "distance")continue;
        var input=Number("目标-"+f.Key,env[f.Key].D(),f.Min,f.Max,f.Whole,x=>{
          if(f.Whole)env[f.Key]=(int)x;else env[f.Key]=x;
        });
        var line=Labelled(f.Name,input,112);line.Width=277;fields.Children.Add(line);
      }
      basic.Children.Add(fields);
      basic.Children.Add(T("分项抗性",Blue,14,true));
      var per=Wrap();basic.Children.Add(per);
      foreach(var (key,title) in db["elements"].Pairs()){
        var values=env["overrides"];bool on=values[key]!=null;
        var value=Number("抗性-"+key,on?values[key].D():env["res"].D(),-200,500,false,n=>values[key]=n);
        value.IsEnabled=on;
        var enabled=Check(title.Str()+" %",on,v=>{
          if(v)values[key]=env["res"].Copy();else values.AsObject().Remove(key);
          Settings();
        });
        enabled.Width=112;var row=Row(enabled,value);row.Width=277;per.Children.Add(row);
      }
      basic.Children.Add(Para("未勾选的分项沿用基础抗性。初始元素附着继续使用排轴设置。「切回原敌人」会恢复切换前的目标和环境。"));
    }
    void Groups(){
      parts.Children.Clear();var groups=doc.Enemy.Mounts;
      var options=new List<(string label,Action attach)>();
      bool overlay=doc.Nodes.Any(n=>n.Type==EnemyActions.Overlay);
      bool scene=doc.Nodes.Any(n=>n.Type=="sceneMain");
      options.Add(("行动 · 近战横扫与远距落雷",()=>{
        var moves=EnemyActions.Template(true);
        EnemyLayout.Attach(doc,moves,"近战与落雷",moves.Enemy.Mounts.Single().Members);
      }));
      if(!overlay&&!scene)foreach(var item in EnemyLayout.Presets)
        options.Add((item.Name,()=>EnemyLayout.Preset(doc,item.Key)));
      foreach(var pkg in EnemyBook.Options.OrderBy(x=>x["program"]["name"].Str())){
        if(pkg["source"]["id"].Str()==doc.Id)continue;
        if((overlay||scene)&&!pkg["program"]["overlay"].Yes())continue;
        var src=EnemyLibrary.Unpack(pkg);
        if(src.Nodes.Any(n=>n.Type=="sceneMain"))continue;
        var candidates=EnemyLayout.Effective(src).Nodes.Where(n=>n.Type is not ("enemyProfile" or "sceneMain" or EnemyActions.Overlay)).Select(n=>n.Id).ToList();
        if(!candidates.Any())continue;
        int version=pkg["revision"].I();
        options.Add((src.Name+" v"+version+" · 全部启用节点",()=>EnemyLayout.Attach(doc,src,src.Name,candidates,src.Id,version)));
        foreach(var part in src.Enemy?.Mounts??[])
          options.Add((src.Name+" v"+version+" / "+part.Name,()=>EnemyLayout.Attach(doc,src,part.Name,part.Members,src.Id,version)));
      }
      var select=Pick(options.Select(x=>x.label),0,null,266);select.Tag="目标可挂载组";
      parts.Children.Add(Wrap(T("敌人事件组   "+groups.Count,Blue,15,true),select,Btn("添加节点组",()=>Run(()=>{
        options[select.SelectedIndex].attach();Draw();
      }),true),Btn("编辑全部节点",()=>Nodes())));
      parts.Children.Add(Para(overlay||scene?"每个成员使用一个行动主体，可接多个候选招式。为其他成员添加节点组后，请设置成员编号或连接成员。":"事件按主图、各组从上至下编译。同一组可挂载多次，分别修改。增援、阶段和护盾作用于同一首领。"));
      var rest=doc.Nodes.Where(n=>n.Type is not ("enemyProfile" or "sceneMain" or EnemyActions.Overlay)&&!groups.Any(g=>g.Members.Contains(n.Id))).ToList();
      if(rest.Count>0)parts.Children.Add(Wrap(T("主图中未分组   "+rest.Count,Dim),
        Btn("主图事件成组",()=>Run(()=>{
          var free=new EnemyMount{Name="自定义事件组",Members=rest.Select(n=>n.Id).ToList()};
          EnemyLayout.Boundary(doc,free.Members);groups.Insert(0,free);Draw();
        }))));
      for(int pos=0;pos<groups.Count;pos++){
        int i=pos;var group=groups[i];
        var members=doc.Nodes.Where(n=>group.Members.Contains(n.Id)).ToList();
        void Move(int target){groups.RemoveAt(i);groups.Insert(target,group);Draw();}
        var up=Btn("↑",()=>Move(i-1));up.IsEnabled=i>0;
        var down=Btn("↓",()=>Move(i+1));down.IsEnabled=i+1<groups.Count;
        var name=Box(group.Name,242,x=>group.Name=x);name.Tag="目标组-"+group.Id;
        var toggle=Check("启用",group.Enabled,on=>{
          Run(()=>{if(!on)EnemyLayout.Boundary(doc,group.Members);group.Enabled=on;});Draw();
        });
        toggle.Tag="启用组-"+group.Id;
        var head=Wrap(T((i+1).ToString(),Blue,14,true),toggle,name,up,down,Btn("查看节点",()=>Nodes(members.FirstOrDefault()?.Id??"")),
          Btn("复制组",()=>Run(()=>{
            var dup=EnemyLayout.Attach(doc,doc,group.Name[..Math.Min(70,group.Name.Length)]+" · 副本",group.Members,group.Origin,group.Revision);
            dup.Enabled=group.Enabled;groups.Remove(dup);groups.Insert(i+1,dup);Draw();
          })),
          Btn("解除分组",()=>Run(()=>{EnemyLayout.Detach(doc,group,true);Draw();})),
          Btn("移除组",()=>Run(()=>{EnemyLayout.Detach(doc,group,false);Draw();})));
        var body=Col(head,T(members.Count+" 个节点  ·  "+group.Id+(group.Origin==null?"":"  ·  来源 "+group.Origin+" v"+group.Revision),Dim,11));
        var controls=Wrap();controls.IsEnabled=group.Enabled;
        foreach(var member in members)MemberInputs(controls,member);
        body.Children.Add(controls);
        var card=Block(body,Back,8);card.Margin=M(0,3);parts.Children.Add(card);
      }
    }
    void MemberInputs(WrapPanel panel,BlueprintNode member){
      string label=member.Name!=""?member.Name:Blueprint.Title(member.Type);
      void Add(string port,string text,double v,double lo,double hi,bool integer,Action<double> update){
        if(doc.Links.Any(l=>l.To.Node==member.Id&&l.To.Port==port))return;
        var title=T(text,Dim,12);title.Width=125;title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=text;
        var row=Row(title,Number(member.Id+"-"+port,v,lo,hi,integer,update));row.Width=268;
        panel.Children.Add(row);
      }
      if(member.Type is "constant" or "input"){
        Add("value",label+(member.Unit=="percent"?" %":""),member.Value,-1e9,1e9,false,x=>member.Value=x);
      }else if(member.Type=="enemyCross"){
        Add("value",label+" · 血线 %",100*member.Value,.0001,99.9999,false,x=>member.Value=x/100);
      }else foreach(var f in EnemyGraph.Parameters(member)){
        if(f.Choices!=null&&!doc.Links.Any(l=>l.To.Node==member.Id&&l.To.Port==f.Id)){
          panel.Children.Add(Labelled(label+" · "+f.Label,Pick(f.Choices,(int)f.Get(),i=>f.Set(i),128),130));
        }else Add(f.Id,label+" · "+f.Label,f.Get(),f.Min,f.Max,f.Integer,x=>f.Set(x));
      }
    }
    void Draw(){
      Settings();Groups();graph.Children.Clear();
      graph.Children.Add(T("编译来源   /   "+doc.Nodes.Count+" 个节点   "+doc.Links.Count+" 条连线",Blue,15,true));
      graph.Children.Add(Wrap(Btn("编辑全部节点",()=>Nodes(),true),Btn("校验源图",()=>Run(()=>{Draw();Validate();}))));
      foreach(var node in doc.Nodes.Where(n=>EnemyGraph.Entry(n.Type)||n.Type is "enemyProfile" or "sceneMain" or EnemyActions.Overlay or EnemyActions.Actor or EnemyActions.Move)){
        var group=doc.Enemy.Mounts.FirstOrDefault(p=>p.Members.Contains(node.Id));
        graph.Children.Add(Wrap(Btn("定位",()=>Nodes(node.Id)),T(group?.Name??"主图",Dim),T(node.Name,group?.Enabled==false?Dim:White),T(Blueprint.Title(node.Type),Blue)));
      }
      foreach(var error in EnemyGraph.Compile(doc).Issues.Take(10)){
        graph.Children.Add(Wrap(Btn("定位问题",()=>Nodes(error.NodeId)),T(error.Message,Gold)));
      }
    }
    void Validate(){
      var pkg=EnemyLibrary.Package(doc);
      var spec=pkg["program"];int moves=(spec["behaviors"] as Arr??[]).Sum(a=>a["moves"].AsArray().Count);
      string main=spec["overlay"].Yes()?"独立行动方案":"生命值 "+F(spec["hp"].D())+"　·　事件 "+spec["events"].AsArray().Count+" 项";
      notice.Foreground=B(Green);notice.Text="校验通过　·　"+main+"　·　"+moves+" 招";
    }
    void Commit(bool register,bool copy=false){
      var local=copy?EnemyLibrary.Copy(doc):doc;
      if(register){EnemyLibrary.Package(local);EnemyBook.Register(local);}
      if(copy||EnemyBook.Session.Doc.Id==local.Id)EnemyBook.Open(local);
      else EnemyBook.StoreDraft(local);
      RefreshMods();accept?.Invoke(local);d.Close();
    }
    var footer=Wrap(Btn("取消",d.Close),Btn("校验",()=>Run(Validate)),Btn("保存草稿",()=>Run(()=>Commit(false))),
      Btn("另存为副本",()=>Run(()=>Commit(true,true))),Btn("保存并注册",()=>Run(()=>Commit(true)),true));
    d.Content=Block(Docked(tabs,bottom:Block(Col(notice,footer),Bar,7)),Back,10);
    Draw();return d;
  }
}
