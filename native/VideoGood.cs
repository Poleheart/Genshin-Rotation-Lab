namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  readonly bool fromGood;

  async Task OpenGood(){
   if(fromGood||work!=null||closed||host==null)return;
   if(path==null){
    Open();
    if(path==null)return;
    await PreviewTask;
    if(closed||work!=null)return;
   }
   Pause();
   var choose=new Microsoft.Win32.OpenFileDialog{Title="选择有角色、武器和圣遗物的 GOOD",Filter="GOOD 文件|*.json"};
   if(choose.ShowDialog(View)!=true)return;
   using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(WorkTimeout));
   work=cts;Update();
   GoodLineup dialog;
   try{
    status.Text="正在核对已装备的物品，读取区间开头最多 8 秒的队伍和木桩…";
    dialog=await PrepareGood(choose.FileName,cts.Token);
    cts.Token.ThrowIfCancellationRequested();
    status.Text="临时组队不影响本窗口的记录和原方案。";
   }catch(OperationCanceledException){status.Text="已停止组队，未修改练度库。";return;}
   catch(Exception ex){status.Text=ex.Message;return;}
   finally{work=null;Update();}
   if(!closed&&dialog.View.ShowDialog()==true){
    try{
     var next=dialog.CreateDesk();
     next.View.ContentRendered+=(_,_)=>next.Last=next.Scan();
     next.View.ShowDialog();
    }catch(Exception ex){status.Text=ex.Message;}
   }
  }

  internal async Task<GoodLineup> PrepareGood(string file,CancellationToken token){
   int start=Millis(Start.Text),end=Millis(End.Text);
   if(end<=start||end-start>600000)throw new InvalidDataException("请先设好录像区间，时长不超过 600 秒。");
   var clip=path??throw new InvalidDataException("请先选择战斗录像。");
   // A clean, detached preview. No account lookup, no merge into an active
   // UID, no commit and no borrowing missing gear from the current team.
   var blank=new InventorySnapshot(new InventoryProfile("","","","","",0,""),new Obj{["items"]=new Arr()},new Arr(),null);
   var files=await Task.Run(()=>InventoryStore.ReadFiles([file],token),token);
   var result=await InventoryStore.Preview(blank,files,new Obj(),token);
   token.ThrowIfCancellationRequested();
   if(result["files"]?[0]?["format"].Str()!="good"||result["state"] is not Obj state)
    throw new InvalidDataException("请选择 GOOD 格式的 JSON，包含角色、武器和圣遗物。");
   var builds=host.EquippedIndex(blank with{State=state});
   if(!builds.Values.Any(b=>b.Ready))throw new InvalidDataException("这份 GOOD 没有可直接使用的完整配装。需要角色练度、本人武器和五件已装备的圣遗物。");
   var labels=host.people.Where(x=>x.Value["default"]?["avatar"]==null&&GearOwner(x.Key)!="traveler")
    .Select(x=>host.Name(x.Key));
   BattleVideoRoster.Pick[] found;BattleVideoRoster.TargetReadout target=null;string warning=null;
   try{
    var reader=new BattleVideoRoster(labels);
    found=await Task.Run(()=>reader.Read(clip,start,end,token),token);
    target=reader.Dummy;
   }catch(OperationCanceledException){throw;}
   catch(Exception ex)when(ex is not OutOfMemoryException){
    found=new BattleVideoRoster.Pick[4];
    warning="未能预读队伍，请手动选人。"+ex.Message;
   }
   token.ThrowIfCancellationRequested();
   return new GoodLineup(this,builds,found,target,warning,start,end);
  }

  internal sealed class GoodLineup {
   internal readonly Window View;
   readonly VideoDesk desk;
   readonly EquippedBuild[] ready;
   internal readonly ComboBox[] Slots=new ComboBox[4];
   readonly TextBlock[] gear=new TextBlock[4];
   readonly TextBlock note=Para("",Blue);
   readonly Button confirm;
   internal readonly ComboBox Count=Pick(["1 人","2 人","3 人","4 人"],3,null,84),
    Energy=Pick(["零能量","满能量"],0,null,110);
   internal readonly TextBox Level=Box("100",62),Res=Box("10",62),Seed=Box("74581",90);
   readonly int start,end;
   readonly Dictionary<string,EquippedBuild> index;
   EquippedBuild Chosen(int i)=>Slots[i].SelectedIndex>0?ready[Slots[i].SelectedIndex-1]:null;
   internal bool Allowed=>confirm.IsEnabled;
   internal GoodLineup(VideoDesk parent,Dictionary<string,EquippedBuild> builds,BattleVideoRoster.Pick[] names,
    BattleVideoRoster.TargetReadout target,string warning,int from,int to){
    desk=parent;start=from;end=to;index=builds;
    ready=builds.Values.Where(b=>b.Ready).OrderBy(b=>b.Title,StringComparer.CurrentCulture).ToArray();
    View=Dialog(desk.View,"核对录像队伍与配装",Math.Min(790,SystemParameters.WorkArea.Width-30),Math.Min(593,SystemParameters.WorkArea.Height-45));
    var top=Col(Docked(T("按录像顺序核对队员",White,17,true),right:Row(T("录像人数"),Count)),
     Para("仅读取这份 GOOD 中已装备的物品，不写入练度库。可选完整配装 "+ready.Length+" 套。\n"+
      (warning??"从 "+Seconds(from)+" 秒起读取最多 8 秒。自动识别适用于四人中文队伍，遮挡处请手动选人。")));
    var rows=Col();
    var options=ready.Select(b=>b.Title).Prepend("请选择角色").ToArray();
    for(int i=0;i<4;i++){
     var seen=names[i];
     var matches=builds.Values.Where(b=>b.Title==seen?.Name).ToArray();
     var entry=matches.Length==1?matches[0]:null;
     var combo=Slots[i]=Pick(options,entry?.Ready==true?Array.IndexOf(ready,entry)+1:0,null,163);
     string text=seen==null?"未读清队员名":seen.Name+"   ·   "+(seen.Party&&seen.Meter?"队伍栏和木桩":seen.Party?"队伍栏":"木桩统计")+" "+seen.Frames+" 帧";
     if(seen!=null&&entry?.Ready!=true)text+=matches.Length>1?"，同名需核对":entry==null?"，文件中未找到":"，"+entry.Summary;
     var evidence=Para(text,seen!=null&&entry?.Ready==true?Green:Blue);
     gear[i]=Para("",White);
     var row=Docked(Col(gear[i],evidence),left:Row(T((i+1).ToString("00"),Blue,15,true),combo));
     rows.Children.Add(Block(row,PanelBg,6));
    }
    var targetInfo=Col();
    if(target==null)targetInfo.Children.Add(Para("未读清完整木桩设置。暂用 100 级、全抗 10%，请手动核对。",Gold));
    else{
     var observed=target.Values;
     void ResetTarget(){
      Level.Text=observed.Level.ToString();Res.Text=observed.Resistance.ToString();
     }
     ResetTarget();
     var reset=Btn("恢复录像值",ResetTarget,false,"只恢复木桩等级和全抗，保留初始能量、种子和队员。");
     void Changed()=>reset.IsEnabled=Level.Text!=observed.Level.ToString()||Res.Text!=observed.Resistance.ToString();
     Level.TextChanged+=(_,_)=>Changed();Res.TextChanged+=(_,_)=>Changed();Changed();
     targetInfo.Children.Add(Docked(Para("录像木桩  ·  "+observed.Level+" 级   全抗 "+observed.Resistance+"%   防御 "+
      observed.Defense+"%   ·  "+target.Samples+" 帧一致",Green),right:reset));
     if(observed.Defense!=100)targetInfo.Children.Add(Para("录像使用了非标准防御。此处按 100% 防御模拟，伤害不可直接对比。",Gold));
     if(target.Custom)targetInfo.Children.Add(Para("画面提示已开启自定义词条。额外词条效果未自动带入，请核对。",Gold));
    }
    var settings=Col(T("模拟条件",White,14,true),targetInfo,
     Wrap(T("初始能量"),Energy,T("木桩等级"),Level,T("全抗 %"),Res,T("种子"),Seed),
     Para("单个木桩，角色满生命，切人延迟 12 帧，计入命中停顿。不会带入当前方案的动作和增益。"));
    confirm=Btn("用这队扫描",()=>View.DialogResult=true,true);
    View.Content=Block(Docked(Scroll(Col(rows,settings)),top,Docked(note,right:Row(confirm,Btn("取消",View.Close)))),PanelBg,15);
    foreach(var c in Slots)c.SelectionChanged+=(_,_)=>Refresh();
    Count.SelectionChanged+=(_,_)=>Refresh();
    foreach(var box in new[]{Level,Res,Seed})box.TextChanged+=(_,_)=>Refresh();
    Refresh();
   }
   string Loadout(EquippedBuild b){
    var m=b.Member;var db=desk.host.db;
    var sets=m["pieces"].AsArray().GroupBy(x=>x["set"].Str()).Where(g=>g.Count()>=2)
      .Select(g=>db["sets"][g.Key].Str()+" × "+(g.Count()>=4?4:2));
    return "Lv."+m["level"]+"  "+m["cons"]+" 命    "+db["weapons"][m["weapon"].Str()]["name"].Str()+
      "  Lv."+m["wl"]+" 精 "+m["refine"]+"    "+string.Join("  ·  ",sets.DefaultIfEmpty("散件"));
   }
   string Invalid(){
    var used=new HashSet<string>();
    for(int i=0;i<=Count.SelectedIndex;i++){
     var b=Chosen(i);
     if(b==null)return "请选择 "+(i+1)+" 号位的角色。";
     if(!used.Add(GearOwner(b.Id)))return "同一角色不能占两个位置。";
    }
    if(!int.TryParse(Level.Text,out var level)||level is <1 or >200)return "木桩等级可填 1 至 200。";
    if(!double.TryParse(Res.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var res)||!double.IsFinite(res)||res is <-200 or >500)
     return "木桩全抗可填 −200 至 500。";
    if(!uint.TryParse(Seed.Text,out uint seed)||seed==0)return "请填 1 至 4294967295 之间的整数种子。";
    return null;
   }
   void Refresh(){
    for(int i=0;i<4;i++){
     Slots[i].IsEnabled=i<=Count.SelectedIndex;
     gear[i].Text=!Slots[i].IsEnabled?"不使用此位置":Chosen(i) is {} build?Loadout(build):"尚未选用配装";
    }
    string reason=Invalid();
    confirm.IsEnabled=reason==null;
    note.Text=reason??"将新开临时窗口扫描 "+Seconds(start)+" 至 "+Seconds(end)+" 秒。";
   }
   internal J Plan(){
    if(Invalid() is string why)throw new InvalidDataException(why);
    var team=new Arr();
    var copy=new Obj{
     ["version"]=1,["title"]="录像还原 · "+Chosen(0).Title,["team"]=team,["steps"]=new Arr(),["script"]="",["custom"]=false,
     ["duration"]=Math.Clamp((end-start+999)/1000,1,600),["iterations"]=1,["cycles"]=1,["ignore"]=false,["hitlag"]=true,
     ["delay"]=12,["particles"]=0,["hurt"]=0,["hurtEvery"]=3,["hurtPoise"]=0,["overrides"]=new Obj(),["targets"]=1,
     ["enemy"]=int.Parse(Level.Text),["res"]=double.Parse(Res.Text,CultureInfo.InvariantCulture),["radius"]=2,["distance"]=2.4,
     ["freeze"]=0,["fixedSeed"]=long.Parse(Seed.Text)
    };
    for(int i=0;i<=Count.SelectedIndex;i++){
     var member=EquippedMember(copy,i,index[Chosen(i).Id]);
     member["energy"]=Energy.SelectedIndex==0?0:-1;team.Add(member);
    }
    return copy;
   }
   internal VideoDesk CreateDesk(){
    var copy=Plan();
    var labels=copy["team"].AsArray().Select(m=>desk.host.Name(m["id"].Str())).ToArray();
    var child=new VideoDesk(desk.View,copy,labels,()=>true,temporary:true);
    child.Load(desk.path);
    child.adjustEnd=false;
    child.Start.Text=Seconds(start);child.End.Text=Seconds(end);
    child.Keys.IsChecked=desk.Keys.IsChecked==true;
    return child;
   }
  }
 }
}
