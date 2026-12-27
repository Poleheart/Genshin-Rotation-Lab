namespace Rotation;

partial class MainWin {
 static async Task<Obj> PhonePage(CancellationToken token){
   var folder=Path.Combine(Root,"sync");
   var info=StartInfo(MiyousheImport.Python,folder,"-I","-B","-u","mobile.py");
   using var process=Process.Start(info);
   using var cancel=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch{}});
   process.StandardInput.Close();
   var drain=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
   string text=await process.StandardOutput.ReadToEndAsync();
   await process.WaitForExitAsync();await drain;token.ThrowIfCancellationRequested();
   if(process.ExitCode!=0||text.Length is 0 or >50000)throw new InvalidDataException();
   var reply=J.Parse(text);
   if(reply["type"].Str()=="error")throw new InvalidOperationException(reply["data"].Str());
   if(reply["type"].Str()!="page"||reply["data"] is not Obj page)throw new InvalidDataException();
   return page;
 }
 Window PhoneImport(Window owner,string chosen,Action<AccountUpdate> saved,Func<CancellationToken,Task<Obj>> fetch=null){
   var view=Dialog(owner,"手机详情页  /  米游社",916,660);
   var lifetime=new CancellationTokenSource();
   var token=lifetime.Token;
   var dir=Path.Combine(Home,"roster");
   var accounts=(Directory.Exists(dir)?Directory.EnumerateFiles(dir,"*.json"):Array.Empty<string>())
     .Select(Path.GetFileNameWithoutExtension).Append(chosen).Where(x=>Regex.IsMatch(x??"",@"\A[0-9]{9,10}\z"))
     .Distinct().Order().ToArray();
   var uidChoice=Pick(accounts.Select(x=>"UID "+InventoryUid(x)).Append("输入其他 UID"),
     chosen!=null?Array.IndexOf(accounts,chosen):accounts.Length,null,172);
   var uidInput=Box("",140);uidInput.ToolTip="输入 9 或 10 位游戏 UID，只用于本机归档。";
   void Mode()=>uidInput.Visibility=uidChoice.SelectedIndex==accounts.Length?Visibility.Visible:Visibility.Collapsed;
   uidChoice.SelectionChanged+=(_,_)=>Mode();Mode();
   string Uid()=>uidChoice.SelectedIndex>=0&&uidChoice.SelectedIndex<accounts.Length?accounts[uidChoice.SelectedIndex]:uidInput.Text.Trim();

   Obj page=null;
   var pending=new Dictionary<string,Obj>();
   var statusLine=Para("请在已连接的安卓手机上打开米游社「原神 → 我的角色 → 角色详情」，并停留在顶部。",Blue);
   var preview=Col();
   var list=Table(("角色","Name",0),("命座","Cons",55),("基础天赋","Levels",98),("圣遗物","Pieces",66));
   var equipment=Para("");
   var rawName=T("尚未读取",White,15,true);
   var roster=people.Keys.Where(k=>!k.StartsWith("custom:")).OrderBy(k=>Name(k),StringComparer.CurrentCulture).ToArray();
   var who=Pick(roster.Select(Name),-1,null,180);who.ToolTip="旅行者或改名角色需手动选择对应的角色与元素。";
   var cons=Pick(Enumerable.Range(0,7).Select(x=>x+" 命"),-1,null,94);
   var weapon=T("",White,13,true);
   var refine=Pick(Enumerable.Range(1,5).Select(x=>"精炼 "+x+" 阶"),-1,null,113);
   var talents=Enumerable.Range(0,3).Select(_=>Pick(Enumerable.Range(1,15).Select(n=>n.ToString()),-1,null,68)).ToArray();
   var deduct=Check("扣除命座天赋加成",false,_=>{});
   deduct.ToolTip="仅当页面显示的天赋含命座加成时勾选。超过 10 级时自动扣除。";
   var help=Para("命座根据锁图标估算，请核对。没有识别出的字段请手动选择。",Gold);
   var editor=Col(rawName,Wrap(T("角色",Dim),who,T("命座",Dim),cons),
     Wrap(T("普攻",Dim),talents[0],T("战技",Dim),talents[1],T("爆发",Dim),talents[2]),deduct,
     Wrap(weapon,refine),help,preview);
   bool busy=false,committed=false;
   var count=T("待保存  0",Blue,14,true);
   Button read=null,add=null,remove=null,confirm=null,export=null;
   read=Btn("读取当前角色",async()=>await Read(),true);
   add=Btn("加入待保存列表",async()=>await Add(),true);
   remove=Btn("移除选中",Remove);
   confirm=Btn("保存到练度库",Commit,true);
   export=Btn("导出角色数据",Export);
   void SetBusy(bool value){
     busy=value;
     read.IsEnabled=!busy;
     add.IsEnabled=editor.IsEnabled=!busy&&page!=null;
     confirm.IsEnabled=export.IsEnabled=!busy&&pending.Count>0;
     remove.IsEnabled=!busy&&list.SelectedIndex>=0;
   }
   void Fill(Obj detail){
     page=detail;
     rawName.Text=page["name"].Str()+"   Lv."+page["level"].Str();
     who.SelectedIndex=Array.FindIndex(roster,x=>Name(x)==page["name"].Str());
     cons.SelectedIndex=page["actived_constellation_num"].I(-1);
     for(int i=0;i<talents.Length;i++)talents[i].SelectedIndex=page["talentLevels"].At(i).I()-1;
     weapon.Text=page["weapon"]["name"].Str()+"    Lv."+page["weapon"]["level"].Str();
     refine.SelectedIndex=page["weapon"]["affix_level"].I()-1;
     static string Stat(J property)=>property.At(1).Str()+" "+property.At(2).Str();
     preview.Children.Clear();
     foreach(var relic in page["relics"].AsArray()){
       var label=relic["position"].Str()+"  "+relic["name"].Str()+"  +"+relic["level"].Str();
       preview.Children.Add(Block(Col(Para(label+"    "+Stat(relic["main"]),Green),
         Para(string.Join("   ",relic["subs"].AsArray().Select(Stat)),White)),Bar,3));
     }
     statusLine.Text=$"已读取 {page["name"]} 和 {page["relics"].AsArray().Count} 件圣遗物。请核对后再加入列表。";
   }
   async Task Read(){
     if(busy)return;
     page=null;SetBusy(true);
     statusLine.Text="正在读取手机画面，请暂时不要切换角色或滚动页面…";
     try{
       var detail=await (fetch??PhonePage)(token);
       if(!token.IsCancellationRequested)Fill(detail);
     }catch(OperationCanceledException) when(token.IsCancellationRequested){}
      catch(InvalidOperationException e){statusLine.Text=e.Message;}
      catch{statusLine.Text="未能读取角色详情，请检查 sync 文件夹和 Android 平台工具。";}
     finally{SetBusy(false);}
   }
   void ReloadList(string key=null){
     count.Text=$"待保存  {pending.Count} 人";
     list.SelectedValuePath="Id";
     list.ItemsSource=pending.Select(pair=>{
       var record=pair.Value["record"];var c=record["c"];
       return new{Id=pair.Key,Name=Name(pair.Key),Cons=c["cons"].I(),Levels=string.Join(" / ",c["talents"].AsArray().Select(x=>x.Str())),Pieces=record["count"].Str()+" / 5"};
     }).ToList();
     if(key!=null)list.SelectedValue=key;
     else if(pending.Count>0)list.SelectedIndex=0;
     SetBusy(busy);
   }
   list.SelectionChanged+=(_,_)=>{
     remove.IsEnabled=!busy&&list.SelectedIndex>=0;
     if(list.SelectedValue is not string id||!pending.TryGetValue(id,out var entry)){equipment.Text="";return;}
     var w=entry["row"]["weapon"];
     var notes=string.Join("  ",entry["record"]["notes"].AsArray().Select(x=>x.Str()));
     equipment.Text=$"{Name(id)}  ·  {w["name"]}  Lv.{w["level"]}   精{w["affix_level"]}   {notes}";
   };
   async Task Add(){
     if(busy||page==null)return;
     if(who.SelectedIndex<0||cons.SelectedIndex<0||refine.SelectedIndex<0||talents.Any(x=>x.SelectedIndex<0)){
       statusLine.Text="请核对角色、命之座、三项天赋和武器精炼，补齐空白项。";return;
     }
     var key=roster[who.SelectedIndex];
     var input=page.Copy();input["actived_constellation_num"]=cons.SelectedIndex;
     input["weapon"]["affix_level"]=refine.SelectedIndex+1;
     input["talentLevels"]=new Arr(talents.Select(t=>(J)(t.SelectedIndex+1)).ToArray());
     SetBusy(true);
     try{
       var item=await Bridge("mobile-character",extra:new Obj{{"page",input},{"key",key},{"subtract",deduct.IsChecked==true}},token:token);
       token.ThrowIfCancellationRequested();
       bool replace=pending.ContainsKey(key);
       pending[key]=item.AsObject();ReloadList(key);
       statusLine.Text=Name(key)+(replace?" 已更新待保存记录。":" 已加入待保存列表。")+"可在手机上换人，然后再点「读取当前角色」。";
     }catch(OperationCanceledException) when(token.IsCancellationRequested){}
      catch(Exception e){statusLine.Text="无法加入本次记录。"+e.Message;}
     finally{SetBusy(false);}
   }
   void Remove(){
     if(!busy&&list.SelectedValue is string key){pending.Remove(key);ReloadList();statusLine.Text="只移除了待保存项。本机已有练度保持不变。";}
   }
   void Export(){
     if(busy||pending.Count==0)return;
     var output=new Microsoft.Win32.SaveFileDialog{Title="导出待保存的角色",Filter="角色数据 JSON|*.json",FileName="米游社-手机角色数据.json"};
     if(output.ShowDialog(view)!=true)return;
     try{
       var rows=new Arr(pending.Values.Select(v=>v["row"].Copy()).ToArray());
       Atomic(output.FileName,MiyousheImport.ExportData(rows));statusLine.Text="已导出核对后的角色数据。未包含 UID。";
     }catch{statusLine.Text="无法写入所选位置，请检查文件权限。";}
   }
   void Commit(){
     if(busy||pending.Count==0)return;
     var uid=Uid();
     if(!Regex.IsMatch(uid,@"\A[0-9]{9,10}\z")){statusLine.Text="请先选择或输入用于本机归档的游戏 UID。";return;}
     try{
       var records=new Arr(pending.Values.Select(v=>v["record"].Copy()).ToArray());
       var (n,skipped)=SaveRoster(uid,records,"手机详情");
       if(n==0){statusLine.Text="已有练度更完整，未覆盖原记录。";return;}
       committed=true;saved(new(uid,n,skipped,"手机详情"));view.Close();
     }catch{statusLine.Text="无法写入本机练度库。请检查文件和目录权限。";}
   }
   var left=Docked(Scroll(editor),Wrap(read),Wrap(add));
   var right=Docked(list,Wrap(count,remove),equipment);
   var head=Col(Para("仅在点击读取时使用 ADB。识别米游社当前详情页的文字和命座图标，不保存屏幕截图，不操作手机。"),statusLine);
   var footer=Col(Para("角色详情不能核实 UID。请确认列表中的角色属于同一账号，选择正确的本机档案再保存。"),
     Wrap(T("保存到"),uidChoice,uidInput,confirm,export,Btn("关闭",view.Close)));
   var pane=Docked(Split(true,Block(left,PanelBg,6),Block(right,PanelBg,6),.53,387,329),Block(head,Bar,5),Block(footer,Bar,5));
   view.Content=InventoryView.Fit(pane,746,440);
   view.Closing+=(_,e)=>{
     if(!committed&&pending.Count!=0&&MessageBox.Show(view,"尚有待保存的角色。关闭后放弃本次列表？","手机详情页",
       MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
   };
   view.Closed+=(_,_)=>{lifetime.Cancel();lifetime.Dispose();};
   SetBusy(false);return view;
 }
}
