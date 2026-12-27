namespace Rotation;

partial class MainWin {
  internal static FrameworkElement InputFields(Arr inputs) {
    var rows=Col();
    foreach(var p in inputs){
      if(p["choices"] is Arr choices){
        var pick=Pick(choices.Select(x=>x.Str()).ToArray(),p["value"].I(),i=>ReleaseInputs.Set(p,i));
        pick.Width=162;pick.Tag="公开参数-"+p["id"].Str();
        rows.Children.Add(Docked(T(p["name"].Str(),White),right:Row(pick,Btn("重置",()=>{pick.SelectedIndex=p["default"].I();ReleaseInputs.Reset(p);}))));
        continue;
      }
      var field=new NumericField(p["value"].Str(),p["min"]?.D()??-1e9,p["max"]?.D()??1e9,p["integer"]?.GetValue<bool>()==true,
        v=>ReleaseInputs.Set(p,double.Parse(v,CultureInfo.InvariantCulture)),162);
      field.Typed=()=>p["overridden"]=true;
      field.Tag="公开参数-"+p["id"].Str();
      string unit=p["unit"].Str()=="percent"?" %":"";
      var title=T(p["name"].Str()+unit,White);
      title.ToolTip=title.Text;
      var reset=Btn("重置",()=>{field.SetValueText(p["default"].Str());ReleaseInputs.Reset(p);},false,"默认值 "+p["default"]+unit);
      rows.Children.Add(Docked(title,right:Row(field,reset)));
    }
    return rows;
  }

  // All changes target the configuration dialog's private copy. Templates and
  // other instances stay unchanged, even when the same graph is used twice.
  FrameworkElement ModifierPanel(Arr list,string label,GearContext context=null,int depth=0,bool setGate=false){
    var root=Col();
    var options=GearMods.Items.Where(x=>x.Enabled && x.Graph.Kind=="modifier"&&x.Gear.Id!=context?.Owner.Id).OrderBy(x=>x.Graph.Name).ToList();
    int selection=0;
    void Draw(){
      root.Children.Clear();
      var top=Wrap(T(label+"  ·  "+list.Count,Blue,14,true));
      if(options.Count>0){
        var select=Pick(options.Select(x=>x.Graph.Name+"  ·  v"+x.Gear.Revision+(context!=null?"  ·  "+x.Gear.Id[^6..]:"")),selection,i=>selection=i,context==null?212:250);
        select.Tag="可挂载节点组";
        top.Children.Add(select);
        top.Children.Add(Btn("添加节点组",()=>{
          if(select.SelectedIndex<0)return;
          var chosen=options[select.SelectedIndex];
          if(context!=null){
            if(GearSources.Walk(chosen.Gear.Modifiers).Any(x=>x["id"].Str()==context.Owner.Id)){
              context.Report("该组已挂载当前对象，不能循环挂载。",true);return;
            }
            GearSources.Embed(context.Owner,chosen);
          }
          list.Add(GearDefinition.Instance(chosen.Snapshot));Draw();
        },true));
      }else top.Children.Add(T("在「模组 → 新建节点组」中注册后可添加。",Dim,12));
      root.Children.Add(top);
      if(context!=null)root.Children.Add(Wrap(
        Btn("新建节点组",()=>LocalGroup(context,list,-1,Draw,true),false,"从空白组开始"),
        Btn("从示例新建",()=>LocalGroup(context,list,-1,Draw),false,"以可调元素精通为起点")));
      for(int index=0;index<list.Count;index++){
        int i=index;
        var group=list[i];
        bool active=group["enabled"].Yes();
        void Move(int target){
          list.RemoveAt(i);list.Insert(target,group);Draw();
        }
        var up=Btn("↑",()=>Move(i-1),false,"上移");up.IsEnabled=i>0;
        var down=Btn("↓",()=>Move(i+1),false,"下移");down.IsEnabled=i+1<list.Count;
        var bar=Wrap(Check("启用",active,v=>{group["enabled"]=v;Draw();}),up,down,
          Btn("复制",()=>{list.Insert(i+1,GearDefinition.Instance(group));Draw();}),
          Btn("移除",()=>{
            try{if(context!=null)ModReferences.Optional(group,context.Owner.Modifiers);list.RemoveAt(i);Draw();}
            catch(Exception ex){if(context!=null)context.Report(ex.Message,true);else Warn(ex.Message);}
          }));
        var next=options.FirstOrDefault(x=>x.Gear.Id==group["id"].Str()&&x.Gear.Revision>group["revision"].I());
        if(next!=null&&context==null)bar.Children.Add(Btn("更新到 v"+next.Gear.Revision,()=>{
          try{list[i]=GearDefinition.Upgrade(group,next.Snapshot);Draw();}
          catch(Exception ex){Warn(ex.Message);}
        },false,"保留同编号、同单位且改过的参数"));
        var header=T($"{i+1}   {group["name"]}   ·   v{group["revision"]}",active?White:Dim,13,true);
        header.ToolTip=header.Text;
        var body=Col(Docked(header,right:bar));
        if(context!=null){
          Button versions=null;
          versions=Btn("版本与替换",()=>VersionMenu(versions,context,list,i,Draw));
          var actions=Wrap(Btn("编辑独立副本",()=>LocalGroup(context,list,i,Draw)),versions);
          if(context.Set&&depth==0){
            var gate=Pick(Enumerable.Range(1,5).Select(k=>k+" 件及以上"),group["minPieces"].I(1)-1,k=>group["minPieces"]=k+1,126);
            gate.Tag="套装门槛";actions.Children.Add(gate);
          }
          var src=GearMods.Find(group["id"].Str());
          actions.Children.Add(T(src!=null?"库中 v"+src.Gear.Revision:context.Owner.Sources?[GearSources.Key(group)]!=null?"内嵌源图":"独立快照",Dim,12));
          body.Children.Add(actions);
        }
        if(context==null&&setGate&&depth==0){
          var select=Pick(Enumerable.Range(1,5).Select(k=>k+" 件及以上"),group["minPieces"].I(1)-1,k=>group["minPieces"]=k+1,148);
          select.Tag="套装门槛";body.Children.Add(Labelled("生效条件",select,80));
        }
        var identifier=Box(group["mount"].Str(),175,v=>group["mount"]=v.Trim());
        identifier.ToolTip="稳定挂载编号。跨组读写通过此编号绑定，同级组不能重复。";
        body.Children.Add(Labelled("挂载编号",identifier,80));
        if(group["inputs"] is Arr {Count:>0} inputs){
          var fields=InputFields(inputs);fields.IsEnabled=active;body.Children.Add(fields);
        }else body.Children.Add(T("无公开参数",Dim,12));
        if(group["modifiers"] is Arr {Count:>0} children){
          var expander=new Expander{Header="子节点组  ·  "+children.Count,Foreground=B(White)};
          expander.Expanded+=(_,_)=>expander.Content??=ModifierPanel(children,"子节点组",context,depth+1);
          body.Children.Add(expander);
        }
        var card=Block(body,Back,6);card.Margin=M(2,3);root.Children.Add(card);
      }
    }
    Draw();
    return root;
  }

  FrameworkElement SharedGearEffects(J member){
    var panel=Col(T("装备效果",Blue,15,true),
      Para("这里的套装效果每个角色只结算一次。单件效果请在生之花等部位页调整。"));
    foreach(var pair in member["equipment"].Pairs()){
      var m=pair.Value;
      panel.Children.Add(T(m["name"].Str()+"   ·   v"+m["revision"],White,15,true));
      if(m["inputs"] is Arr {Count:>0} inputs)panel.Children.Add(InputFields(inputs));
      m["modifiers"]??=new Arr();
      panel.Children.Add(ModifierPanel(m["modifiers"].AsArray(),m["kind"].Str()=="weapon"?"武器节点组":"套装节点组",setGate:m["kind"].Str()=="set"));
    }
    if(!member["equipment"].Pairs().Any())panel.Children.Add(Para("选择自定义武器或套装后，可在这里修改整件武器或整套圣遗物的参数。"));
    return Scroll(Block(panel,PanelBg,14));
  }
}
