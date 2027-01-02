namespace Rotation;

sealed partial class BlueprintPane {
 internal bool EvidenceSelected(string id)=>activeChild?.EvidenceSelected(id)??selected.Contains(CanvasId(id));
 internal void RevealEvidence(EvidenceNote note){
  if(EvidenceBook.Node(s.Doc,note.Group,note.Node)==null){Tell("节点已断开。请先核对草稿和注册修订。",Gold);return;}
  if(note.Group.Length>0)OpenTimelineGroup(note.Group,true,note.Node);
  else SelectNode(note.Node);
 }
 void AddEvidenceButton(BlueprintNode node){
  if(s.Doc.Kind=="rules")return;
  var found=EvidenceBook.Notes(s.Doc).Where(e=>e.Node==node.Id&&e.Group=="").ToList();
  if(found.Count==0&&EvidenceBook.Choices(node).Length==0)return;
  bool changed=found.Any(r=>r.Recorded!=EvidenceBook.Value(node,r.Field));
  string text=changed?"待复测":found.Count==0?"未标注":found.Count==1?found[0].State:found.Count+" 项";
  var button=Btn("参数依据   ·   "+text,()=>EditEvidence(node),false,"查看或编辑资料、换算与复测场景。标注不会修改节点数值。");
  button.Tag="evidence-edit";
  if(changed||found.Any(x=>x.State is "暂定" or "来源冲突"))button.Foreground=B(Gold);
  props.Children.Add(button);
 }
 internal void EditEvidence(BlueprintNode node){
  var doc=s.Doc;long revision=s.Revision;
  var window=Dialog(Window.GetWindow(this),"参数依据   /   "+node.Name,680,744);
  var title=Box();var version=Box();var source=Box();var date=Box();var unit=Box();var input=Box();
  var condition=Box();var test=Box();var verified=Box();var clip=Box();
  var states=Pick(EvidenceBook.States,Array.IndexOf(EvidenceBook.States,EvidenceNote.Pending));
  var old=EvidenceBook.Notes(doc).Where(x=>x.Node==node.Id&&x.Group=="").ToList();
  var fields=old.Select(x=>x.Field).Concat(EvidenceBook.Choices(node)).Distinct().ToArray();
  var message=Para("",Gold);
  CalibrationStudy study=null;
  var calibration=Para("",Blue);
  var selected=Pick(fields.Select(f=>(old.Any(x=>x.Field==f)?"●  ":"")+EvidenceBook.Caption(node,f)+"    ·    "+f),0);
  string Field()=>fields[selected.SelectedIndex];
  void ShowStudy(){
   var current=Calibration.Number(EvidenceBook.Value(node,Field()));
   calibration.Text=study==null?"可记录录像帧率、误差和独立复核片段。":study.Subject+"    "+Calibration.Analyze(study,current).Caption;
  }
  void Calibrate(){
   var value=EvidenceBook.Value(node,Field());
   if(Calibration.Number(value) is not double v){message.Text="只有数值参数可以直接校准。";return;}
   var note=old.FirstOrDefault(x=>x.Field==Field())??new EvidenceNote{Title=node.Name};
   var desk=new CalibrationDesk(window,study??CalibrationExamples.Create(note with{Version=version.Text.Trim(),Unit=unit.Text.Trim(),Title=title.Text.Trim(),Condition=condition.Text.Trim()},value),
    record=>{
     study=record;ShowStudy();
     if(condition.Text.Trim()==""&&source.Text.Trim()=="")condition.Text=study.Condition.Length==0?"校准记录待核实":study.Condition;
     if(unit.Text.Trim()=="")unit.Text=Calibration.Units(study);
     message.Text="已放入本次编辑，保存依据后随节点保留。";
    },v);
   desk.View.ShowDialog();
  }
  var label=T("",Green,15,true);var info=Para("");
  void Load(){
   var key=Field();
   var value=EvidenceBook.Value(node,key);
   var rec=old.FirstOrDefault(x=>x.Field==key)??new EvidenceNote{Title=node.Name};
   title.Text=rec.Title;version.Text=rec.Version;source.Text=rec.Source;date.Text=rec.Date;
   unit.Text=rec.Unit;input.Text=rec.Input;condition.Text=rec.Condition;test.Text=rec.Test;
   verified.Text=rec.Checked;clip.Text=rec.Clip;study=rec.Study;ShowStudy();
   states.SelectedIndex=Array.IndexOf(EvidenceBook.States,rec.State);
   label.Text="当前参数   "+(value??"已断开")+"   "+rec.Unit;
   info.Text=rec.Recorded==""?"还未记录这个参数。":rec.Recorded==value?"上次记录的值与当前一致。":"待复测   ·   原记录 "+rec.Recorded+rec.Unit;
   message.Text="";
  }
  selected.SelectionChanged+=(_,_)=>Load();Load();
  void Save(bool remove){
   try{
    if(doc!=s.Doc||revision!=s.Revision)throw new InvalidDataException("蓝图已变化，请重新打开依据。");
    var entry=new EvidenceNote{Node=node.Id,Field=Field(),Title=title.Text.Trim(),Version=version.Text.Trim(),
     State=states.SelectedItem.ToString(),Source=source.Text.Trim(),Date=date.Text.Trim(),Input=input.Text.Trim(),Unit=unit.Text.Trim(),
     Condition=condition.Text.Trim(),Test=test.Text.Trim(),Checked=verified.Text.Trim(),Clip=clip.Text.Trim(),Study=study};
    s.Edit(()=>EvidenceBook.Update(doc,entry,remove),true,true,true);
    window.Close();RefreshProps();Tell(remove?"已移除依据，可撤销。":"已记下当前值。参数本身没有改动。");
   }catch(Exception ex){message.Text=ex.Message;}
  }
  var rows=Col(T(node.Name,White,17,true),Labelled("参数",selected),Block(Col(label,info),Back,8),
   Block(Docked(calibration,right:Wrap(Btn("实测校准…",Calibrate),Btn("解除",()=>{study=null;ShowStudy();message.Text="保存后解除校准记录。";}))),Bar,5),
   Labelled("记录标题",title),Labelled("游戏版本",version),Labelled("依据状态",states),
   Labelled("资料来源",source),Labelled("资料日期",date),Labelled("原值与换算",input),Labelled("当前单位",unit),
   Labelled("条件与假设",condition),Labelled("复测场景",test),Labelled("视频时间码",clip),
   Labelled("复测日期",Docked(verified,right:Btn("今天",()=>verified.Text=DateTime.Now.ToString("yyyy-MM-dd")))),
   Para("日期用 年-月-日。标注随蓝图一起导出，请只填公开来源和时间码。保存会把当前参数记作比对基准。"));
  window.Content=Block(Docked(Scroll(rows),bottom:Col(message,Docked(Btn("移除这条",()=>Save(true)),right:Wrap(Btn("取消",window.Close),Btn("保存依据",()=>Save(false),true))))),PanelBg,12);
  window.ShowDialog();
 }
}

partial class MainWin {
 sealed partial class ModManager {
  internal sealed record EntryEvidence(ModEntry Item,EvidenceRow Row){
   public string Label=>Item.Name+"   "+Item.Version;
   public string State=>Row?.Status??"未标注";
   public string Verified=>Row?.CalibrationStatus is {Length:>0} label?label:"待验证";
   public string Title=>Row?.Title??"打开对象添加依据";
   public string Amount=>Row?.Amount??"";
   public string Version=>Row?.Note.Version??"";
   public string Path=>Row?.Path??Item.Type;
  }
  static List<EntryEvidence> EvidenceFor(ModEntry item){
   if(item.Builtin||item.State==ModState.Trash)return [];
   try{return EvidenceBook.Collect(item.Kind,item.Data).Select(x=>new EntryEvidence(item,x)).ToList();}
   catch(InvalidDataException){return [];}
   catch(Exception) when(item.State==ModState.Draft){return [];}
  }
  void AddEvidenceSummary(ModEntry item){
   if(item.Builtin||item.State==ModState.Trash)return;
   var rows=EvidenceFor(item);
   if(rows.Count==0)return;
   int review=rows.Count(r=>r.State is "已断开" or "待复测" or "来源冲突" or "暂定");
   var bar=Docked(T("参数依据   "+rows.Count+" 项"+(review>0?"   ·   "+review+" 项需核对":""),review>0?Gold:Green,13,true),
     right:Btn("全部依据",()=>ShowEvidenceList(item)));
   var group=Col(bar);
   foreach(var x in rows.OrderByDescending(r=>r.State is "已断开" or "待复测").Take(3)){
    var btn=Btn(x.Title+"   ·   "+x.Amount+"   ›",()=>Locate(x),false,x.Path+"  ·  "+x.State);
    btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Tag="evidence-locate";
    group.Children.Add(btn);
   }
   detail.Children.Add(Block(group,Back,5));
  }
  void Locate(EntryEvidence x){
   var actor=x.Item;var row=x.Row;
   if(row==null){Edit(actor);return;}
   if(row.Current==null){Tell("此条依据已断开，原节点编号为 "+row.Note.Node,true);return;}
   if(actor.Kind=="actor"&&actor.State!=ModState.History){
    var pkg=actor.Registered?w.actors.Draft(actor.Data)??actor.Data.Copy():actor.Data.Copy();
    if(pkg["sources"]?[row.Slot]==null){Tell("已有草稿移除了该挂载位，请先核对草稿。",true);return;}
    w.ActorWindow(w,pkg,()=>{w.RefreshActors();Refresh();},row.Slot,row.Note).ShowDialog();return;
   }
   var raw=EvidenceBook.Sources(actor.Kind,actor.Data).FirstOrDefault(r=>r.Slot==row.Slot).Raw;
   if(raw==null){Tell("未找到对应源图。",true);return;}
   var d=Dialog(w,"查看参数   ·   "+actor.Name,1220,800);
   var copy=new BlueprintSession(Home,Blueprint.Parse(raw.ToJsonString())){Embedded=true};
   var pane=new BlueprintPane(w,copy);
   d.Content=Docked(pane,bottom:Block(Docked(Para("此处只查看源图，关闭后不会改变已注册对象。"),right:Btn("关闭",d.Close)),Bar,6));
   d.ContentRendered+=(_,_)=>pane.RevealEvidence(row.Note);d.ShowDialog();
  }
  internal void ShowEvidenceList(ModEntry single){
   if(single==null&&catalog==null)Refresh();
   var rows=new List<EntryEvidence>();
   foreach(var item in single!=null?[single]:catalog.Items.Where(e=>!e.Builtin&&e.State!=ModState.Trash)){
    var list=EvidenceFor(item);if(list.Count>0)rows.AddRange(list);else rows.Add(new(item,null));
   }
   var d=Dialog(w,"参数依据   /   "+(single?.Name??"本机模组库"),1070,680);
   var table=Table(("对象","Label",168),("版本","Version",82),("状态","State",88),("实测校准","Verified",115),("参数","Title",175),("数值","Amount",96),("节点位置","Path",0));
   table.Tag="evidence-table";
   var search=Box("",196);var total=T("",Dim);var info=Para("");var title=T("",White,15,true);
   var versions=Pick(new[]{"全部版本"}.Concat(rows.Select(r=>r.Version).Where(x=>x!="").Distinct().Order()),0,null,132);
   var states=Pick(new[]{"全部状态"}.Concat(EvidenceBook.Statuses),0,null,122);
   var checkedStates=Pick(new[]{"全部校准结果"}.Concat(rows.Select(r=>r.Verified).Distinct().Order()),0,null,136);
   EntryEvidence Current()=>table.SelectedItem as EntryEvidence;
   void RefreshRows(){
    var list=rows.Where(r=>(checkedStates.SelectedIndex<=0||r.Verified==checkedStates.SelectedItem.ToString())&&(states.SelectedIndex<=0||r.State==states.SelectedItem.ToString())&&(versions.SelectedIndex<=0||r.Version==versions.SelectedItem.ToString())
     &&(r.Label+" "+r.Item.Id+" "+r.Row?.Search).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
    table.ItemsSource=list;table.SelectedIndex=list.Count>0?0:-1;total.Text=list.Count+" 条";
   }
   table.SelectionChanged+=(_,_)=>{
    var x=Current();var note=x?.Row?.Note;
    title.Text=x==null?"没有符合条件的条目":x.Title+"   ·   "+x.State;
    info.Text=note==null?"选择对象后可打开源图编辑。":string.Join("\n",new[]{x.Path, "记录值 "+note.Recorded+note.Unit+"    当前 "+x.Amount+"    "+note.Input,
     note.Source+"    "+note.Date+"    "+note.Clip,note.Condition,"复测   "+note.Test+"    "+note.Checked}.Where(s=>!string.IsNullOrWhiteSpace(s)));
   };
   void Export(){
    var pick=new Microsoft.Win32.SaveFileDialog{Title="导出当前筛选的参数依据",Filter="JSON 文件|*.json",FileName="参数依据.json"};
    if(pick.ShowDialog(d)!=true)return;
    try{
     var entries=table.Items.OfType<EntryEvidence>().Where(x=>x.Row!=null).Select(x=>new{
      kind=x.Item.Kind,id=x.Item.Id,revision=x.Item.Revision,slot=x.Row.Slot,status=x.State,calibration=x.Verified,current=x.Row.Current,note=x.Row.Note
     }).ToList();
     Atomic(pick.FileName,JsonSerializer.Serialize(new{format="rotation/evidence",version=1,entries},new JsonSerializerOptions(Pretty){PropertyNamingPolicy=JsonNamingPolicy.CamelCase}));
     title.Text="已导出 "+entries.Count+" 条依据。";
    }catch(Exception ex){title.Text="未能导出。"+ex.Message;}
   }
   void Calibrate(){
    var row=Current()?.Row;
    var study=row?.Note.Study??(row!=null?CalibrationExamples.Create(row.Note,row.Current):CalibrationExamples.Get("aloha"));
    new CalibrationDesk(d,study).View.ShowDialog();
   }
   void Go(){if(Current() is {} x){d.Close();Locate(x);}}
   table.MouseDoubleClick+=(_,_)=>Go();search.TextChanged+=(_,_)=>RefreshRows();versions.SelectionChanged+=(_,_)=>RefreshRows();states.SelectionChanged+=(_,_)=>RefreshRows();checkedStates.SelectionChanged+=(_,_)=>RefreshRows();
   d.Content=Block(Docked(table,top:Wrap(T("查找",Dim),search,versions,states,checkedStates,total),bottom:Block(Col(title,info,Wrap(Btn("定位节点",Go,true),Btn("实测校准…",Calibrate,false,"始终可另存独立记录。要保存在源图中，请定位节点后打开参数依据。"),Btn("导出筛选结果",Export),Btn("关闭",d.Close))),Back,9)),PanelBg,10);
   RefreshRows();d.ShowDialog();
  }
 }
}
