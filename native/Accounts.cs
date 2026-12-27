namespace Rotation;
partial class MainWin {
 static J ImportedBuild(J original,J imported){
   var c=imported.Copy();
   if(original!=null&&original["id"].Str()==c["id"].Str()){
     foreach(var key in new[]{"hp","energy","params"})c[key]=original[key].Copy();
     if(original["weapon"].Str()==c["weapon"].Str())c["wp"]=original["wp"].Copy();
   }
   return c;
 }
 void Accounts()=>Accounts(0);
 void OpenMiyoushe()=>OpenSync(false);
 void OpenSync(bool phone){
   var outcome=ReadMiyoushe(this,phone);
   if(outcome!=null){status.Text=outcome.Message;OpenAccounts(0,false,outcome.Uid);}
 }
 internal record AccountUpdate(string Uid,int Saved,int Skipped,string Source){
   public string Message=>$"{Source}  ·  UID {InventoryUid(Uid)}  更新 {Saved} 人，跳过 {Skipped} 人。";
 }
 AccountUpdate ReadMiyoushe(Window owner,bool phone){
   if(InLesson){Warn("请退出练习，再使用个人账号。");return null;}
   string uid=null;
   if(!phone){
     if(!MiyousheImport.Available){Warn(MiyousheImport.SetupHint);return null;}
     var flow=new MiyousheImport(owner);
     flow.Window.ShowDialog();
     if(!flow.UsePhone)return flow.SavedUid==null?null:new(flow.SavedUid,flow.Saved,flow.Skipped,"米游社");
     uid=flow.SelectedUid;
   }
   if(!MiyousheImport.PhoneAvailable){Warn(MiyousheImport.SetupHint);return null;}
   AccountUpdate saved=null;
   PhoneImport(owner,uid,receipt=>saved=receipt).ShowDialog();
   return saved;
 }
 void Accounts(int slot)=>OpenAccounts(slot,false);
 void OpenArtifactImport()=>OpenAccounts(0,true);
 void OpenAccounts(int slot,bool importing,string prefer=null){
   if(InLesson){Warn("练习只使用示例库存。查看或导入个人资料请返回原工作区。");return;}
   var d=Dialog(this,"练度库  /  角色同步与本机背包",1120,754);
   d.Content=AccountsPane(slot,d.Close,!importing,importing,prefer);d.ShowDialog();
 }
 FrameworkElement CreateInventoryPane()=>AccountsPane();
 FrameworkElement AccountsPane(int slot=0,Action close=null,bool showcase=false,bool importing=false,string prefer=null){
   if(InLesson)return Block(T("练习只使用示例库存，公开展柜和个人档案已关闭。",Dim),PanelBg,8);
   var shelf=new InventoryShelf(this,importing);
   var tabs=new TabControl{Background=B(PanelBg),BorderThickness=new Thickness(0),Padding=new Thickness(0)};
   tabs.Items.Add(new TabItem{Header="角色同步",Content=InventoryView.Fit(ShowcasePane(slot,close,prefer),720,438)});
   tabs.Items.Add(new TabItem{Header="练度与背包",Content=shelf});
   tabs.SelectedIndex=showcase?0:1;
   return tabs;
 }
 static string InventoryUid(string uid)=>Preferences.ShowUid(uid);
 FrameworkElement ShowcasePane(int slot,Action close,string prefer){
   var folder=Path.Combine(Home,"roster");
   var select=Pick([], -1,null,182);var uidBox=Box("",126);uidBox.ToolTip="输入 9 或 10 位游戏 UID 查看公开展柜";
   var lookup=Box("",152);lookup.ToolTip="搜索中文名、别名、地区、武器或元素";
   var el=Pick(new[]{"全部元素"}.Concat(db["elements"].Pairs().Select(v=>v.Value.Str()).Where(v=>v!="物理")),0,null,97);
   var order=Pick(["等级优先","命之座优先","最近更新"],0,null,122);
   var position=Pick(Team.Select((c,i)=>(i+1)+"  "+Name(c["id"].Str())).Concat(Team.Count<4?new[]{"＋ 添加到队伍"}:Array.Empty<string>()),slot,null,165);
   var statusLine=Para("同步后按 UID 保存在本机。公开展柜只更新本次返回的角色，原有角色保留。",Blue);
   var preview=Para("");
   var table=Table(("角色","Name",0),("元素","Element",52),("等级","Level",55),("命座","Cons",55),("武器","Weapon",126),("来源","Source",74),("同步时间","Time",135));
   string[] uids=[];string selected=prefer;Obj stash=null;
   Process process=null;bool closed=false;
   bool scanReady=MiyousheImport.Available,phoneReady=MiyousheImport.PhoneAvailable;
   var scan=Btn("米游社扫码",()=>Scan(false),true,"使用米游社 App 确认登录，选择一个国服 UID，预览后再保存。");
   if(!scanReady){
     scan.IsEnabled=false;scan.Focusable=false;scan.ToolTip=MiyousheImport.SetupHint;
   }
   ToolTipService.SetShowOnDisabled(scan,true);
   var phonePage=Btn("手机详情页",()=>Scan(true));
   if(!phoneReady){
     phonePage.IsEnabled=false;phonePage.Focusable=false;phonePage.ToolTip=MiyousheImport.SetupHint;
     ToolTipService.SetShowOnDisabled(phonePage,true);
   }
   void Scan(bool phone){
    if(process!=null||closed){statusLine.Text="请先等待展柜同步完成或取消同步。";return;}
    var update=ReadMiyoushe(Window.GetWindow(select)??this,phone);
    if(update!=null&&!closed){
      lookup.Clear();el.SelectedIndex=0;LoadUids(update.Uid);
      statusLine.Text=update.Message;
    }
   }
   void Show(){
    var id=table.SelectedValue as string;if(id==null||stash==null){preview.Text="选择一个角色查看练度。";return;}
    var row=stash["characters"][id];var c=row["c"];
    var description=Name(id)+"   Lv."+c["level"]+"   "+c["cons"]+" 命\n"+db["weapons"][c["weapon"].Str()]["name"]+"   Lv."+c["wl"]+"   精"+c["refine"]+"\n天赋   "+string.Join(" / ",c["talents"].AsArray().Select(x=>x.Str()))+"\n\n"+string.Join("\n",c["pieces"].AsArray().Select((a,i)=>db["parts"][i]+"   "+(db["sets"][a["set"].Str()].Str() is {Length:>0} s?s:"散件")+"\n"+db["stats"][a["main"].Str()]+"   "+a["value"]))+"\n\n"+string.Join("  ",row["notes"].AsArray().Select(n=>n.Str()));
    preview.Inlines.Clear();BattleColors.Highlight(preview.Inlines,description);
   }
   void Refresh(){
    if(stash==null){table.ItemsSource=null;preview.Text="暂无可用练度。";return;}
    var q=lookup.Text.Trim();
    var rows=stash["characters"].Pairs().Where(z=>people.ContainsKey(z.Key)).Select(z=>{
      var c=z.Value["c"];var model=people[z.Key];var element=db["elements"][model["el"].Str()].Str();
      return new{Id=z.Key,Name=Name(z.Key),Element=element,Level=c["level"].I(),Cons=c["cons"].I(),Weapon=db["weapons"][c["weapon"].Str()]["name"].Str(),Source=z.Value["source"].Str(),Time=z.Value["time"].Str(),Tags=z.Key+" "+model["alias"]+" "+model["info"][1]+" "+db["types"][model["type"].Str()]};
    }).Where(o=>(el.SelectedIndex==0||o.Element==el.SelectedItem.ToString())&&q.Split(' ').All(k=>(o.Name+o.Element+o.Weapon+o.Tags).Contains(k,StringComparison.OrdinalIgnoreCase)));
    table.SelectedValuePath="Id";table.ItemsSource=(order.SelectedIndex==1?rows.OrderByDescending(t=>t.Cons):order.SelectedIndex==2?rows.OrderByDescending(t=>t.Time):rows.OrderByDescending(t=>t.Level)).ToList();table.SelectedIndex=0;Show();
   }
   void Switch(){
    selected=select.SelectedIndex>=0&&select.SelectedIndex<uids.Length?uids[select.SelectedIndex]:null;
    try{stash=selected==null?null:ReadRoster(selected);Refresh();}
    catch(Exception ex){stash=null;Refresh();statusLine.Text=ex.Message;}
   }
   void LoadUids(string prefer=null){
    uids=(Directory.Exists(folder)?Directory.EnumerateFiles(folder,"*.json"):Array.Empty<string>()).Select(Path.GetFileNameWithoutExtension).Where(n=>Regex.IsMatch(n,"^[0-9]{9,10}$")).Order().ToArray();
    select.ItemsSource=uids.Select(s=>"UID  "+InventoryUid(s)).ToArray();select.SelectedIndex=uids.Length==0?-1:Math.Max(0,Array.IndexOf(uids,prefer));Switch();
    if(uids.Length==0)preview.Text="本机暂无练度。\n\n输入游戏 UID 可同步公开展柜。"+(scanReady||phoneReady?"也可使用已启用的角色同步入口。":"扫码和手机详情页需安装可选组件，悬停按钮查看说明。");
   }
   void Equip(){if(table.SelectedValue is string id&&stash!=null&&SetMember(position.SelectedIndex,ImportedBuild(Team.At(position.SelectedIndex),stash["characters"][id]["c"])))close?.Invoke();}
   void EquipTeam(){
     if(stash==null)return;
     var matches=Enumerable.Range(0,Team.Count).Where(i=>stash["characters"][Team[i]["id"].Str()]?["c"]!=null).ToList();
     if(matches.Count==0){statusLine.Text="所选 UID 没有队伍中的角色。";return;}
     foreach(var i in matches)Team[i]=ImportedBuild(Team[i],stash["characters"][Team[i]["id"].Str()]["c"]);
     Mark();Reload();close?.Invoke();
     status.Text=$"UID {InventoryUid(selected)}   已载入 {matches.Count} 位同名角色，保留其余队员与排轴。请重新模拟。";
   }
   void Cancel(){try{if(process!=null&&!process.HasExited)process.Kill(true);}catch{}}
   async Task SyncShowcase(){
    var action=uidBox.Text.Trim();
    if(process!=null){statusLine.Text="已有同步正在进行，请先取消或等待完成。";return;}
    if(!Regex.IsMatch(action,@"\A[0-9]{9,10}\z")){statusLine.Text="请输入完整的游戏 UID";return;}
    try{
      var dir=Path.Combine(Root,"sync");
      using var child=Process.Start(StartInfo(Path.Combine(Root,"engine","js","node.exe"),dir,"showcase.cjs",action));
      process=child;child.StandardInput.Close();var err=child.StandardError.ReadToEndAsync();statusLine.Text="正在连接…";bool got=false;
      while(await child.StandardOutput.ReadLineAsync() is string line){
       if(closed||child!=process)break;
       var msg=J.Parse(line);var kind=msg["type"].Str();var v=msg["data"];
       if(kind=="status"||kind=="error"){if(kind=="error")got=true;statusLine.Text=v.Str();}
       else if(kind=="showcase"){
        got=true;
        string uid=v["uid"].Str();
        if(v["rows"] is not Arr a||a.Count==0){statusLine.Text=InventoryUid(uid)+"  "+(v["error"].Str()==""?"暂无可见角色":v["error"].Str());continue;}
        var records=await Bridge("import",extra:new Obj{{"rows",a.Copy()},{"enka",true}});
        if(closed)return;
        var (saved,skipped)=SaveRoster(uid,records,"公开展柜");
        LoadUids(saved>0?uid:selected);statusLine.Text=$"UID {InventoryUid(uid)}  更新 {saved} 人，跳过 {skipped} 人";
       }
      }
      await child.WaitForExitAsync();await err;
      if(!got&&!closed)statusLine.Text="同步已停止，已有练度未清空。";
    }catch(Exception ex){statusLine.Text="同步失败  "+ex.Message;}
    finally{Cancel();process=null;}
   }
   void Forget(){
    if(selected==null||process!=null)return;
    var kept=InventoryStore.List().FirstOrDefault(p=>p.Uid==selected)?.Count??0;
    if(MessageBox.Show(this,$"删除本机 UID {InventoryUid(selected)} 的 {stash?["characters"]?.AsObject().Count??0} 位展柜角色？\n背包的 {kept} 条记录与已保存方案均保留。","删除本机记录",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    File.Delete(RosterPath(selected));LoadUids();statusLine.Text="已删除选中 UID 的本机记录。";
   }
   lookup.TextChanged+=(_,_)=>Refresh();el.SelectionChanged+=(_,_)=>Refresh();order.SelectionChanged+=(_,_)=>Refresh();select.SelectionChanged+=(_,_)=>Switch();table.SelectionChanged+=(_,_)=>Show();table.MouseDoubleClick+=(_,_)=>Equip();
   var header=Col(Block(Wrap(scan,phonePage,T("或",Dim),uidBox,Btn("同步公开展柜",async()=>await SyncShowcase()),Btn("取消同步",Cancel)),Bar,4),statusLine,Wrap(T("本机账号"),select,el,order,T("查找"),lookup));
   var pane=Docked(Split(true,table,Scroll(Block(preview,PanelBg,6)),.73,398,210),header,Block(Wrap(T("应用至"),position,Btn("载入选中角色",Equip,true),Btn("载入全队同名角色",EquipTeam),Btn("删除本机记录",Forget),T("不保存登录凭据",Dim,12)),Bar,5));
   pane.Unloaded+=(_,_)=>{closed=true;Cancel();};pane.Loaded+=(_,_)=>{closed=false;LoadUids(selected);};return pane;
 }
}

