namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  readonly bool recordingOnly;
  readonly TextBlock lineup=Para("");
  // Maps the recording's party buttons to zero-based team indices. HUD,
  // counters and button observations use the original layout until Finish.
  // Analysis, editor actions and saved records always use the plan's order.
  int[] screenOrder;
  string[] ActorIds=>source["team"].AsArray().Select(m=>m["id"].Str()).ToArray();
  string Lineup(int[] order)=>string.Join("    ",order.Select((n,i)=>(i+1)+"  "+names[n]));
  void DescribeOrder(){
   lineup.Text=fromGood?"GOOD 临时队伍    "+Lineup(screenOrder)+"    ·    "+source["enemy"]+" 级木桩  /  全抗 "+source["res"]+"%":
    recordingOnly?"只记 "+names.Length+" 个录像槽位。可从 GOOD 临时组队，或导出记录后再对应。":
    "录像队序    "+Lineup(screenOrder)+"    ·    记录表使用方案队员编号";
  }
  internal static Arr Mapped(Arr original,int[] order){
   if(order.Length is <1 or >4||!order.OrderBy(n=>n).SequenceEqual(Enumerable.Range(0,order.Length)))
    throw new InvalidDataException("录像槽位需要和队伍一一对应。");
   var events=original.Copy().AsArray();
   foreach(var e in events){
    if(e is not Obj obj)throw new InvalidDataException("观察记录格式无效。");
    if(obj["slot"]==null)continue;
    if(obj["slot"] is not JsonValue slot||!slot.TryGetValue<int>(out int n)||n<1||n>order.Length)
     throw new InvalidDataException("观察记录的槽位超出队伍范围。");
    obj["slot"]=order[n-1]+1;
   }
   return events;
  }
  BattleVideoHud.Scan ScanMovie(string file,int a,int b,CancellationToken token,Action<int> report,bool keys,int[] order){
   var ids=recordingOnly?null:ActorIds;
   var scan=BattleVideoHud.Read(file,a,b,order.Length,token,report,keys,ids==null?null:order.Select(n=>ids[n]).ToArray());
   return scan with{Events=Mapped(scan.Events,order),Totals=MappedTotals(scan.Totals,order)};
  }
  internal static Arr MappedTotals(J source,int[] order){
   if(source==null)return null;
   if(source is not Arr rows||rows.Count is <1 or >1600||
     order.Length is <1 or >4||!order.Order().SequenceEqual(Enumerable.Range(0,order.Length)))
    throw new InvalidDataException("请核对木桩伤害记录数量和队员位置。");
   var output=new Arr();
   int last=-1;
   foreach(var row in rows){
    if(row is not Obj item||item.Count!=3||item["firstMs"] is not JsonValue a||!a.TryGetValue<int>(out int from)||
       item["lastMs"] is not JsonValue b||!b.TryGetValue<int>(out int to)||from<=last||to<0||to>10800000||to-from<50||
       item["values"] is not Arr values||values.Count!=order.Length)
     throw new InvalidDataException("木桩伤害时间范围或队员人数无效。");
    last=to;
    var sorted=new J[order.Length];
    for(int i=0;i<order.Length;i++){
     if(values[i] is not JsonValue value||!value.TryGetValue<int>(out int n)||n is <0 or >999999999)
      throw new InvalidDataException("木桩伤害读数无效。");
     sorted[order[i]]=n;
    }
    output.Add(new Obj{["firstMs"]=from,["lastMs"]=to,["values"]=new Arr(sorted)});
   }
   return output;
  }
  int[] SelectOrder(Window owner,string action,string note){
   Pause();
   var dlg=Dialog(owner,"录像队员对应关系",490,225+names.Length*43);
   var items=Col(T("录像中的位置    →    当前方案中的队员",White,15,true),Para(note));
   var options=names.Select((s,i)=>(i+1)+"  "+s).ToArray();
   var boxes=screenOrder.Select((n,i)=>{
    var box=Pick(options,n,null,232);
    items.Children.Add(Wrap(T("录像 "+(i+1)+" 号位    "),box));
    return box;
   }).ToArray();
   var warning=Para("",Blue);items.Children.Add(warning);
   int[] result=null;
   var ok=Btn(action,()=>{result=boxes.Select(b=>b.SelectedIndex).ToArray();dlg.Close();},true);
   void Check(){
    bool valid=boxes.All(b=>b.SelectedIndex>=0)&&boxes.Select(b=>b.SelectedIndex).Distinct().Count()==boxes.Length;
    ok.IsEnabled=valid;
    warning.Text=valid?"方案中的队员位置和装备保持原样。":"同一名队员只能对应一个录像位置。";
   }
   foreach(var box in boxes)box.SelectionChanged+=(_,_)=>Check();
   Check();
   dlg.Content=Block(Docked(items,bottom:Wrap(ok,Btn("按方案队序",()=>{
    for(int i=0;i<boxes.Length;i++)boxes[i].SelectedIndex=i;
   }),Btn("取消",dlg.Close))),PanelBg,14);
   dlg.ShowDialog();return result;
  }
  void OrderDialog(){
   if(work!=null||recordingOnly)return;
   bool rescan=Observations.Count>0;
   if(rescan&&path==null){status.Text="已导入的记录按角色对应。需要重新扫描时请先打开原片。";return;}
   var chosen=SelectOrder(View,rescan?"按此队序重扫":"确定队序",rescan?
    "更换队序后需要重新扫描。手动标记和复验会暂时清空，可用撤销恢复。":"按录像右侧的队伍列表依次选择。扫描和复验都会使用这个顺序。");
   if(chosen==null||screenOrder.SequenceEqual(chosen))return;
   if(rescan)Last=Process(true,null,null,chosen);
   else{screenOrder=chosen;DescribeOrder();}
  }
  internal static void CaptureSlots(Window parent,J original,Func<bool> fresh,bool offerGood=false){
   var dlg=Dialog(parent,offerGood?"录像转排轴":"先按槽位记录录像",490,offerGood?305:245);
   var count=Pick(["1 人","2 人","3 人","4 人"],3,null,110);
   bool start=false,good=false;
   var choose=Btn("录像 + GOOD…",()=>{good=start=true;dlg.Close();},true);
   if(!offerGood)choose.Visibility=Visibility.Collapsed;
   dlg.Content=Block(Docked(Col(T(offerGood?"先选录像中的队伍":"只按录像队伍栏记录",White,15,true),
    Para((offerGood?"有 GOOD 文件时可以直接按录像组队，读取已装备的武器和圣遗物。\n":"")+
      "只记槽位时先导出位置和通用动作，配好队伍再导入。角色专属连段需重新扫描原片。"),
    Wrap(T("只记槽位时的队员人数"),count)),bottom:Wrap(choose,Btn(offerGood?"只记槽位":"开始记录",()=>{start=true;dlg.Close();},!offerGood),Btn("取消",dlg.Close))),PanelBg,15);
   dlg.ShowDialog();
   if(!start)return;
   var desk=new VideoDesk(parent,original,[],fresh,good?4:count.SelectedIndex+1);
   if(good)desk.View.Loaded+=(_,_)=>desk.Last=desk.OpenGood();
   desk.View.ShowDialog();
  }
  internal ObservationSet BindRecords(Window owner,J value,int[] explicitOrder=null){
   var obj=value as Obj;
   var events=value as Arr??obj?["events"] as Arr??throw new InvalidDataException("请导入观察数组或含 events 的文件。");
   if(obj?["validationEvents"]!=null&&obj["validationEvents"] is not Arr)throw new InvalidDataException("复验观察应为数组。");
   var secondary=obj?["validationEvents"] as Arr;
   int[] totalMap=Enumerable.Range(0,names.Length).ToArray();
   int[] order=screenOrder;
   if(obj?["slotCount"] is J count){
    if(obj["recordingTeam"]!=null||count is not JsonValue n||!n.TryGetValue<int>(out int size)||size!=names.Length)
     throw new InvalidDataException("录像槽位数量与队伍人数不符，请先配好对应人数的队伍。");
    order=explicitOrder??SelectOrder(owner,"导入记录","这份记录只标了录像位置，请指定每个位置对应的角色。");
    if(order==null)return null;
    events=Mapped(events,order);
    totalMap=order;
    if(secondary!=null)secondary=Mapped(secondary,order);
   }else if(obj?["recordingTeam"] is J team){
    if(team is not Arr actors||actors.Count!=names.Length)throw new InvalidDataException("录像队伍人数和当前方案不符。");
    var ids=ActorIds;
    var saved=actors.Select(s=>s.Str()).ToArray();
    var map=saved.SequenceEqual(ids)?Enumerable.Range(0,ids.Length).ToArray():saved.Select(s=>Array.IndexOf(ids,s)).ToArray();
    if(map.Any(n=>n<0)||map.Distinct().Count()!=ids.Length)throw new InvalidDataException("录像记录中的队员和当前方案不同，请核对角色。");
    events=Mapped(events,map);
    totalMap=map;
    if(secondary!=null)secondary=Mapped(secondary,map);
    order=map;
    if(obj["screenSlots"] is J layout){
     if(layout is not Arr a||a.Count!=ids.Length||a.Any(s=>s is not JsonValue num||!num.TryGetValue<int>(out int slot)||slot<1||slot>ids.Length)
       ||a.Select(s=>s.I()).Distinct().Count()!=a.Count)throw new InvalidDataException("录像队序无效。");
     order=a.Select(s=>map[s.I()-1]).ToArray();
    }
   }
   static string Code(J n){
    if(n==null)return null;
    var code=n.Str();
    if(code.Length!=64||!code.All(Uri.IsHexDigit))throw new InvalidDataException("无效的录像标识。");
    return code.ToUpperInvariant();
   }
   static Arr Timer(J node)=>node==null?null:node as Arr??throw new InvalidDataException("计时记录应为数组。");
   int? duration=null;
   if(obj?["videoDuration"] is J length){
    if(length is not System.Text.Json.Nodes.JsonValue valueNode||!valueNode.TryGetValue<int>(out int n)||n is <5 or >600)
     throw new InvalidDataException("录像复算时长需为 5 至 600 的整数秒。");
    duration=n;
   }
   return new(events,Code(obj?["recordingId"]),secondary,Code(obj?["validationId"]),"导入的复验记录",order,
    Timer(obj?["timerRuns"]),Timer(obj?["validationTimerRuns"]),MappedTotals(obj?["damageTotals"],totalMap),duration);
  }
 }
}
