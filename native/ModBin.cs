namespace Rotation;

partial class MainWin {
  sealed partial class ModManager {
    partial void Actions(ModEntry item,WrapPanel actions){
      if(item.State==ModState.Trash){
        actions.Children.Add(Btn("还原",()=>Restore(item,false),true,"保留原编号、修订和启用状态"));
        actions.Children.Add(Btn("恢复为副本",()=>Restore(item,true),false,"新建独立编号，原回收站条目保留"));
        actions.Children.Add(Btn("永久删除",()=>ConfirmPurge(item)));
      }else if(item.Registered||item.State==ModState.Draft)
        actions.Children.Add(Btn(item.State==ModState.Draft?"删除草稿":"删除",()=>RemovalDialog(item).ShowDialog(),false,"查看引用后移入回收站"));
    }

    void RefreshGear(string file=null){
      w.GearMods.Reload();
      w.RefreshMods();Refresh();
      if(file!=null)Select(catalog.Items.FirstOrDefault(x=>x.File==file));
    }
    async void Restore(ModEntry item,bool copy){
      IsEnabled=false;
      try{
        ModStorage.Verify(Home,item);
        var target=ModStorage.Original(Home,item.File,"trash");
        var section=Path.GetFileName(Path.GetDirectoryName(target));
        string file;
        if(section=="mods"){
          var pkg=w.GearMods.Read(item.File);
          if(copy){
            var graph=Blueprint.CopyGraph(pkg.Graph);graph.Id=Blueprint.NewObjectId();
            var duplicate=w.GearMods.Register(graph,graph.Gear,graph.Name[..Math.Min(graph.Name.Length,57)]+" · 副本",graph.Kind,true);
            file=Path.Combine(Home,"mods",duplicate.Gear.Id+".json");
          }else file=ModStorage.Restore(Home,item);
        }else if(section=="blueprints"){
          var doc=Blueprint.Parse(item.Data.ToJsonString());
          if(copy){
            doc.Id=Blueprint.NewObjectId();doc.Name+=" · 副本";
            if(doc.Gear!=null){doc.Gear.Id="";doc.Gear.Revision=0;}
            file=Path.Combine(Home,"blueprints",doc.Id+".json");
            if(File.Exists(file))throw new InvalidDataException("副本编号冲突，请重试。");
            Atomic(file,Blueprint.Serialize(doc,true));
          }else file=ModStorage.Restore(Home,item);
        }else if(section is "characters" or "character-drafts"){
          bool draft=section=="character-drafts";
          var pkg=copy?ActorLibrary.Duplicate(item.Data):item.Data;
          if(!draft)await ActorLibrary.Compile(pkg);
          if(!copy)file=ModStorage.Restore(Home,item);
          else{
            file=Path.Combine(Home,section,pkg["actor"]["id"]+".json");
            if(File.Exists(file))throw new InvalidDataException("副本编号冲突。");
            if(draft)w.actors.SaveDraft(pkg);else await w.actors.Save(pkg);
          }
          if(!draft){await w.actors.Read();w.RefreshActors();}
        }else if(section=="enemies"){
          bool draft=Path.GetFileName(target).StartsWith("draft-");
          var doc=draft?Blueprint.Parse(item.Data.ToJsonString()):EnemyLibrary.Unpack(item.Data);
          if(copy){
            doc=EnemyLibrary.Copy(doc);
            if(draft)w.EnemyBook.StoreDraft(doc);else w.EnemyBook.Register(doc);
            file=Path.Combine(Home,section,(draft?"draft-":"enemy-")+doc.Id+".json");
          }else file=ModStorage.Restore(Home,item);
          w.EnemyBook.Reload();foreach(var p in w.EnemyPanes())p.Paint();
        }else if(section==ElementLibrary.Folder){
          bool draft=Path.GetFileName(target).StartsWith("draft-");
          if(copy){
            var data=ElementLibrary.CopyObject(item.Data);
            file=draft?ElementLibrary.SaveDraft(Home,data):(await ElementLibrary.Publish(Home,data)).File;
          }else{
            if(!draft){
              if(item.Kind==ElementLibrary.Set)await ElementLibrary.Published(item.Data);
              else await ElementLibrary.Compile(item.Data);
            }
            file=ModStorage.Restore(Home,item);
          }
        }else if(section=="rules"){
          await w.Rules.Start();
          bool draft=item.Data["source"]==null;
          if(!draft)await RuleBook.Tool("verify",binding:RuleBook.Binding(item.Data));
          if(!copy){
            if(draft&&File.Exists(w.Rules.DraftFile(item.Id)))throw new InvalidDataException("同编号草稿已存在，请选择「恢复为副本」。");
            file=ModStorage.Restore(Home,item);
          }else{
            var source=RuleBook.CloneDefinition(item.Source);
            if(draft)file=w.Rules.StoreDraft(source);
            else{
              var pkg=await w.Rules.PublishSource(source);
              file=w.Rules.Library().Single(x=>RuleBook.Id(x.Package["source"])==RuleBook.Id(pkg["source"])).Path;
            }
          }
        }else throw new InvalidDataException("此类型需要从对应库还原。");
        RefreshGear(file);
        Tell(copy?"已恢复为独立副本，回收站保留原件。":"已按原编号还原。现有排轴的快照保持不变。");
      }catch(Exception ex){Tell(ex.Message,true);}
      finally{IsEnabled=true;}
    }

    void ConfirmPurge(ModEntry item){
      int count=catalog.Uses(item).Count();
      var dlg=Dialog(w,"永久删除所选条目",560,318);
      var ack=Box("",260);var code=item.Id[^Math.Min(6,item.Id.Length)..];
      var ok=Btn("永久删除",()=>{
        try{
          if(code==""||ack.Text!=code)return;
          ModStorage.Purge(Home,item);dlg.Close();Refresh();Tell("已永久删除所选回收站条目。");
        }catch(Exception e){dlg.Close();Tell(e.Message,true);}
      });
      ok.IsEnabled=false;ack.TextChanged+=(_,_)=>ok.IsEnabled=code!=""&&ack.Text==code;
      dlg.Content=Block(Col(T(item.Name+"  "+item.Version,White,16,true),T(item.Id,Dim),
        Para("共查到 "+count+" 处同编号引用。永久删除后无法从回收站还原此文件。其他修订、引用者和排轴快照将保留。",Gold),
        Labelled("输入 "+code,ack),Wrap(Btn("取消",dlg.Close,true),ok)),PanelBg,16);
      dlg.ShowDialog();
    }
    internal Window RemovalDialog(ModEntry item){
      var links=item.State==ModState.Draft?new List<ModUse>():catalog.Uses(item).ToList();
      var dlg=Dialog(w,"移入回收站   /   "+item.Name,810,Math.Min(700,SystemParameters.WorkArea.Height));
      var rows=Col();
      var note=Para("保留快照不修改引用者。替换或移除会更新对应对象，已加入队伍的版本保持不变。");
      var options=w.GearMods.Items.Where(x=>x.Graph.Kind=="modifier"&&x.Enabled&&x.Gear.Id!=item.Id)
        .OrderBy(x=>x.Graph.Name).ToArray();
      var choices=new List<(ModUse link,ComboBox box)>();
      int frozen=links.Count(x=>x.Snapshot);
      foreach(var link in links){
        FrameworkElement ctl;
        if(link.Mount&&link.Owner.Equipment&&!link.Snapshot){
          var select=Pick(new[]{"保留独立快照","解除挂载"}.Concat(options.Select(x=>"替换为 "+x.Graph.Name+" v"+x.Gear.Revision+" · "+x.Gear.Id[^6..])),0,null,242);
          select.Tag="处理挂载";choices.Add((link,select));ctl=select;
        }else ctl=T(link.Snapshot?"排轴快照 · 保留":"源图副本 · 保留",Dim,12);
        var left=Col(T(link.Owner.Name+"   "+link.Owner.Version+"    "+link.Owner.Status,White,13,true),
          Para(link.Location+"   ·   "+link.Version));
        var line=Block(Docked(left,right:ctl),Back,7);line.Margin=M(1,2);rows.Children.Add(line);
      }
      if(links.Count==0)rows.Children.Add(Para(item.State==ModState.Draft?"仅移除此草稿，已发布版本不受影响。":"未找到其他引用。"));
      var top=Col(T(item.Name+"   "+item.Version,White,17,true),T(item.Type+"   ·   "+item.Id,Dim,12),
        T("引用 "+links.Count+" 处    ·    其中当前排轴 "+frozen+" 处",Blue,14,true),
        Para("仅移走所选本地文件。可以在回收站还原。导入来源、外部排轴和已保存回看不受影响。"));
      void Confirm(){
        try{
          var actions=choices.Where(x=>x.box.SelectedIndex>0).Select(x=>new ModChoice(x.link,
            x.box.SelectedIndex==1?null:options[x.box.SelectedIndex-2])).ToList();
          var updates=ModReferences.Prepare(item,actions,w.db);
          foreach(var action in actions.Where(x=>x.Replacement!=null)){
            var next=action.Replacement;
            if(w.GearMods.Read(Path.Combine(Home,"mods",next.Gear.Id+".json")).Serialize()!=next.Serialize())
              throw new InvalidOperationException("替代组已被修改，请刷新后重试。");
          }
          string current=w.blueprints?.File;
          if(w.blueprints is {Dirty:true}&&(updates.Any(u=>u.Entry.File==current)||item.File==current))
            throw new InvalidOperationException("蓝图尚有未保存的改动，请先保存再继续。");
          ModStorage.Recycle(Home,item,updates);
          if(updates.Any(u=>u.Entry.File==current))w.blueprints.Load(current);
          if(item.File==current)w.blueprints.DetachDraft();
          if(item.Kind=="actor"&&item.Registered){
            w.actors.Members.Remove(item.Id);w.actors.Packages.Remove(item.Id);w.RefreshActors();
          }
          if(item.Kind=="enemy"){
            w.EnemyBook.Reload();
            if(item.State==ModState.Draft)w.EnemyBook.Detached(item.Id);
            foreach(var pane in w.EnemyPanes())pane.Paint();
          }
          if(item.Kind=="rules"&&item.State==ModState.Draft)w.ruleBook?.Detached(item.Id);
          dlg.Close();RefreshGear();
          Tell("已移入回收站。更新 "+updates.Count+" 个引用对象。可在「回收站」中还原。");
        }catch(Exception ex){note.Text=ex.Message;note.Foreground=B(Gold);}
      }
      dlg.Content=Block(Docked(Scroll(rows),top:top,bottom:Col(note,
        Wrap(Btn("取消",dlg.Close),Btn("移入回收站",Confirm,true)))),PanelBg,12);
      return dlg;
    }
  }
}
