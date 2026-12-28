using System.Security.Cryptography;

namespace Rotation;

sealed partial class BlueprintPane {
 internal bool EditingChildOrDragging=>activeChild!=null||mode!=Mode.None||s.HasPendingEdit;
}

partial class MainWin {
 const string McpStage="M6";
 static string McpHash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
 // Preserve array order (notably batches) while allowing JSON clients to
 // reorder object members when retrying the same request.
 static string McpFingerprint(string kind,Obj args){
  static J Ordered(J value){
   if(value is Arr a)return McpArr(a.Select(Ordered));
   if(value is not Obj o)return value.Copy();
   var sorted=new Obj();foreach(var item in o.OrderBy(k=>k.Key,StringComparer.Ordinal))sorted[item.Key]=Ordered(item.Value);
   return sorted;
  }
  return McpHash(kind+"|"+Ordered(args).ToJsonString());
 }
 static string McpId()=>Guid.NewGuid().ToString("N");
 static Arr McpStrings(IEnumerable<string> values)=>McpArr(values.Select(x=>(J)x));
 sealed record McpChange(string Id,string Digest,long Revision,string Before,BlueprintDoc After,Obj Review){
  public bool Approved;
  internal string Owner;
 }
 sealed class McpDraft {
  internal BlueprintPane Pane;
  internal Window Window;
  internal J Actor;
  internal string Slot;
  internal string DocumentId=>"bp:"+Session.Doc.Id;
  internal BlueprintSession Session=>Pane.Session;
  internal string Grant;
  internal bool Continuous;
  internal McpChange Pending;
  internal long LastRevision;
  internal Stack<string> Applied=new(),Undone=new();
  internal Dictionary<string,(string Fingerprint,Obj Reply)> Receipts=new();
  internal void Revoke(){
   Grant=null;Pending=null;Continuous=false;Applied.Clear();Undone.Clear();Receipts.Clear();
  }
 }
 McpDraft mcpDraft;
 McpDraft GrantedDraft=>mcpDraft?.Grant!=null&&mcp?.Running==true?mcpDraft:null;
 string McpMode=>GrantedDraft!=null?"draft":mcpDebugId!=null?"debug":"read_only";
 internal void EndMcpSession(McpBridge bridge){
  if(bridge!=mcp)return;
  workGrant=null;
  InventoryPreviewRevoke();
  StopMcpDebug();
  mcpDraft?.Revoke();
 }
 void AuthorizeDraft(McpDraft draft,bool continuous){
  if(!Mcp.Running||draft!=mcpDraft)throw new McpException("permission_denied","需要开启连接并选择草稿副本");
  DropDraftJobs();
  draft.Revoke();
  draft.Grant=McpId();draft.Continuous=workGrant==null?continuous:workGrant.Mode=="full";
  Mcp.UpdateMode(McpMode);
 }
 void RevokeDraft(){
  DropDraftJobs();
  mcpDraft?.Revoke();
  Mcp.UpdateMode(McpMode);
 }
 void OpenFrostDraft(J actor,bool continuous){
  var graph=Blueprint.Parse(actor["sources"]["skill"].ToJsonString());
  // The example predates the taller spatial controls. Separate the cards in the copy.
  foreach(var n in graph.Nodes){
   if(n.Type=="talent")n.Y=510;
   if(n.Type=="skillDamage")n.Y=345;
   if(n.Type=="skillAura")n.Y=560;
  }
  OpenDraft(graph,continuous,actor,"skill");
 }
 void ChooseActorDraft(bool continuous){
  var items=actors.Packages.Values.SelectMany(a=>a["sources"].Pairs().Select(p=>(Package:a,Slot:p.Key,Source:p.Value))).ToArray();
  if(items.Length==0){Warn("角色工坊还没有带源图的角色。可先使用霜印战技副本。");return;}
  var win=Dialog(mcpWindow,"选择一个角色挂载位生成临时副本",600,480);
  var view=new ListBox{ItemsSource=items.Select(x=>x.Package["actor"]["name"].Str()+"   /   "+x.Slot+"   ·   "+x.Source["name"].Str()).ToList(),SelectedIndex=0,
    Background=B(PanelBg),Foreground=B(White)};
  win.Content=Docked(view,top:Block(Para("客户端只会读到所选挂载位的蓝图。试排时，其他挂载位沿用复制时的版本。"),Bar,8),
   bottom:Block(Wrap(Btn(continuous?"复制并连续授权":"复制并逐批审阅",()=>{if(view.SelectedIndex>=0)win.DialogResult=true;},true),Btn("取消",win.Close)),Bar,6));
  if(win.ShowDialog()!=true)return;
  var item=items[view.SelectedIndex];
  OpenDraft(Blueprint.Parse(item.Source.ToJsonString()),continuous,item.Package,item.Slot);
 }
 void OpenDraft(BlueprintDoc source,bool continuous=false,J actor=null,string slot=null){
  if(mcpDraft!=null)throw new McpException("draft_open","已有临时副本，请先完成编辑并关闭副本窗口");
  var copy=Blueprint.CopyGraph(source);
  copy.Id=Blueprint.NewObjectId();copy.Name+=" · MCP 副本";
  var session=new BlueprintSession(Home,copy){Embedded=true};
  var pane=new BlueprintPane(this,session);
  var draft=mcpDraft=new(){Pane=pane,Actor=actor==null?null:ActorLibrary.Duplicate(actor),Slot=slot};
  var win=draft.Window=Dialog(this,"临时蓝图   /   "+copy.Name,Math.Min(1400,DesktopBounds.Visible.Width),Math.Min(900,DesktopBounds.Visible.Height));
  win.Content=Docked(pane,bottom:Block(Docked(Para("仅在内存中编辑。停止 MCP 会保留这个窗口和撤销记录。关闭窗口将丢弃副本。"),right:Wrap(
    Btn("审阅改动",()=>ReviewMcpChange(draft),true),Btn("停止草稿授权",RevokeDraft),Btn("另存蓝图副本",()=>SaveMcpCopy(draft)))),Bar,5));
  win.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
  win.Closed+=(_,_)=>{if(draft==mcpDraft){RevokeDraft();mcpDraft=null;}};
  win.Show();AuthorizeDraft(draft,continuous);
 }
 void SaveMcpCopy(McpDraft draft){
  // Only a user gesture can reach this dialog. Never allow overwriting a file.
  if(draft.Pane.EditingChildOrDragging){Warn("请先完成当前拖动或组内编辑。");return;}
  var picker=new Microsoft.Win32.SaveFileDialog{FileName="MCP-"+draft.Session.Doc.Id+Blueprint.Ext,Filter="蓝图副本|*"+Blueprint.Ext,AddExtension=true,DefaultExt=Blueprint.Ext};
  if(picker.ShowDialog(draft.Window)!=true)return;
  try{
   string content=Blueprint.Serialize(draft.Session.Doc,true);Blueprint.Parse(content);
   using var output=new FileStream(picker.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);
   output.Write(Encoding.UTF8.GetBytes(content));
  }catch(IOException){Warn("不能覆盖已有文件或目标不可写，请换一个新文件名。");}
  catch(Exception ex){Warn(ex.Message);}
 }
 void ReviewMcpChange(McpDraft draft){
  if(draft?.Pending is not {} pending||draft!=GrantedDraft){Warn("当前没有待批准的预览。");return;}
  var win=Dialog(draft.Window,"审阅临时蓝图改动",790,650);
  var detail=new TextBox{IsReadOnly=true,AcceptsReturn=true,Text=pending.Review.ToJsonString(Pretty),TextWrapping=TextWrapping.Wrap,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B("#121921"),Foreground=B(White),Padding=M(10,10),FontSize=13};
  win.Content=Docked(detail,top:Block(Para($"{draft.Session.Doc.Name}　·　基于修订 {pending.Revision}\n批准仅允许客户端提交这一批。修改或关闭副本后原预览失效。"),Bar,8),
   bottom:Block(Wrap(Btn("批准这一批",()=>{if(!ApproveMcpChange(draft,pending))Warn("草稿或待审阅批次已变化，请重新预览。");win.Close();},true),
    Btn("拒绝并丢弃",()=>{if(draft.Pending==pending)draft.Pending=null;Mcp.Notify();win.Close();}),Btn("稍后处理",win.Close)),Bar,6));
  win.ShowDialog();
 }
 bool ApproveMcpChange(McpDraft draft,McpChange change){
  if(draft!=GrantedDraft||draft.Pending!=change||draft.Session.Revision!=change.Revision||draft.Pane.EditingChildOrDragging||McpGraphHash(draft.Session.Doc)!=change.Before)return false;
  change.Approved=true;Mcp.Notify();return true;
 }
 static string McpGraphHash(BlueprintDoc graph){
  // Navigation can change the view while a preview is open. It is not an edit.
  var obj=J.Parse(Blueprint.Serialize(graph)).AsObject();
  foreach(string key in new[]{"zoom","panX","panY","updated"})obj.Remove(key);
  return McpHash(obj.ToJsonString());
 }
 static Arr McpDiff(BlueprintDoc before,BlueprintDoc after){
  var previous=J.Parse(Blueprint.Serialize(before));var next=J.Parse(Blueprint.Serialize(after));
  var changes=new Arr();
  foreach(string section in new[]{"nodes","links","groups","tracks"}){
   var oldList=previous[section].AsArray().ToDictionary(v=>v["id"].Str());
   var newList=next[section].AsArray().ToDictionary(v=>v["id"].Str());
   foreach(string id in oldList.Keys.Union(newList.Keys)){
    var old=oldList.GetValueOrDefault(id);var current=newList.GetValueOrDefault(id);
    if(J.DeepEquals(old,current))continue;
    var left=new Obj();var right=new Obj();
    foreach(string key in old.Pairs().Select(p=>p.Key).Union(current.Pairs().Select(p=>p.Key))){
     if(J.DeepEquals(old?[key],current?[key]))continue;
     // Default fields on simple nodes are verbose; keep full non-default data on add/remove.
     if(section=="nodes"&&(old==null||current==null)&&key is not ("id" or "type" or "name" or "x" or "y" or "value" or "unit")){
      var value=(old??current)[key];
      if(value==null||value.ToJsonString() is "false" or "0" or "\"\"" or "[]" or "{}")continue;
     }
     if(old!=null)left[key]=old[key].Copy();
     if(current!=null)right[key]=current[key].Copy();
    }
    changes.Add(new Obj{["section"]=section,["id"]=id,["before"]=old==null?null:left,["after"]=current==null?null:right});
   }
  }
  if(!J.DeepEquals(previous["gear"],next["gear"]))changes.Add(new Obj{["section"]="gear",["before"]=previous["gear"].Copy(),["after"]=next["gear"].Copy()});
  return changes;
 }
 static McpException RevisionConflict(BlueprintSession session,long expected)=>new("revision_conflict","草稿已变动，请读取最新修订并重新预览",new Obj{
  ["expectedRevision"]=expected,["revision"]=session.Revision,["refresh"]=new Arr("read_graph","read_timeline")});
 BlueprintSession EditMcpGraph(BlueprintDoc document,Arr commands,out Obj created){
  var source=Blueprint.Serialize(document);
  if(Encoding.UTF8.GetByteCount(source)>3_000_000)throw new McpException("budget_exceeded","草稿过大，请拆分后再编辑");
  var shadow=new BlueprintSession(Home,Blueprint.Parse(source)){Embedded=true};
  var edit=new McpEditCommands(shadow);
  for(int i=0;i<commands.Count;i++){
   try{
    edit.Apply(commands[i] as Obj??throw McpEditCommands.Bad("命令必须是对象"));
    if(shadow.Doc.Nodes.Count>1500||shadow.Doc.Links.Count>4000||shadow.Doc.Tracks.Count>128)throw new McpException("budget_exceeded","草稿对象数量超限");
   }catch(McpException e){throw new McpException(e.Code,e.Message,new Obj{["commandIndex"]=i});}
   catch(Exception){throw new McpException("invalid_edit","命令无法应用到此图",new Obj{["commandIndex"]=i});}
  }
  BlueprintSession checkedCopy;
  try{
   string text=shadow.Snapshot();
   if(Encoding.UTF8.GetByteCount(text)>3_000_000)throw new McpException("budget_exceeded","草稿预览超过 3 MB");
   checkedCopy=new BlueprintSession(Home,Blueprint.Parse(text)){Embedded=true};
  }catch(McpException){throw;}
  catch(Exception){throw new McpException("invalid_graph","结构校验失败，请修复该批命令");}
  created=edit.Created;return checkedCopy;
 }
 Obj McpPreview(McpDraft draft,Obj args,int revision){
  if(args["commands"] is not Arr {Count:>0 and <=64} commands)throw McpEditCommands.Bad("每批允许 1 到 64 条命令");
  var s=draft.Session;
  if(draft.Pending!=null)throw new McpException("pending_change","请先处理或丢弃已有预览",new Obj{["changeId"]=draft.Pending.Id});
  var checkedCopy=EditMcpGraph(s.Doc,commands,out var created);
  var after=checkedCopy.Doc;
  var validation=McpValidation(checkedCopy,draft.DocumentId);
  validation.Remove("revision");validation["baseRevision"]=revision;
  if(checkedCopy.Issues.Any(i=>i.Level==IssueLevel.Error&&i.Code!="input.missing"))
   throw new McpException("invalid_graph","有无效引用、类型错误、回路或编译错误，整批未提交",validation);
  var changes=McpDiff(s.Doc,after);
  if(changes.Count==0)throw new McpException("no_changes","这批命令没有造成改动");
  string id=McpId(),before=McpGraphHash(s.Doc),digest=McpHash($"{draft.Grant}|{id}|{revision}|{before}|{McpGraphHash(after)}");
  var reply=new Obj{["changeId"]=id,["documentId"]=draft.DocumentId,["baseRevision"]=revision,["digest"]=digest,
   ["approvalRequired"]=!draft.Continuous,["created"]=created,["changes"]=changes,["validation"]=validation,
   ["layoutOnly"]=commands.All(c=>c["op"].Str() is "align_nodes" or "move_node")};
  if(Encoding.UTF8.GetByteCount(reply.ToJsonString())>800000)throw new McpException("budget_exceeded","预览差异过大，请拆分命令");
  draft.Pending=new(id,digest,revision,before,after,(Obj)reply.Copy()){Owner=McpText(args,"_client")};
  return reply;
 }
 Obj McpEdit(string command,Obj args){
  var draft=GrantedDraft;
  if(WorkOtherClient(args)||draft==null||McpText(args,"sessionId")!=draft.Grant||McpText(args,"documentId")!=draft.DocumentId)
   throw new McpException("permission_denied","仅允许操作桌面明确授权的单个内存副本，请查看 get_context");
  var s=draft.Session;
  string request=McpEditCommands.Text(args,"requestId",96);
  string fingerprint=McpFingerprint(command,args);
  if(draft.Receipts.TryGetValue(request,out var receipt)){
   if(receipt.Fingerprint!=fingerprint)throw new McpException("request_conflict","请求编号已用于不同命令或参数");
   return (Obj)receipt.Reply.DeepClone();
  }
  if(draft.Receipts.Count>=256)throw new McpException("budget_exceeded","本次草稿授权已达 256 个请求，请重新授权");
  Obj Remember(Obj reply){
   draft.Receipts[request]=(fingerprint,(Obj)reply.Copy());
   return reply;
  }
  if(command=="discard_edits"){
   if(draft.Pending==null||draft.Pending.Owner!=McpText(args,"_client")||draft.Pending.Id!=McpEditCommands.Text(args,"changeId"))throw new McpException("preview_not_found","本客户端没有对应预览");
   draft.Pending=null;
   return Remember(new Obj{["discarded"]=true,["revision"]=s.Revision});
  }
  int revision=McpEditCommands.Int(args,"baseRevision",0,int.MaxValue);
  if(s.Revision!=revision||draft.Pane.EditingChildOrDragging)throw RevisionConflict(s,revision);
  if(command=="preview_edits")return Remember(McpPreview(draft,args,revision));
  string id=McpEditCommands.Text(args,"changeId");
  Obj created=null;
  if(command=="apply_edits"){
   var pending=draft.Pending;
   if(pending==null||pending.Owner!=McpText(args,"_client")||pending.Id!=id)throw new McpException("preview_not_found","本客户端没有对应预览");
   if(pending.Revision!=revision||McpGraphHash(s.Doc)!=pending.Before)throw RevisionConflict(s,pending.Revision);
   if(pending.Digest!=McpEditCommands.Text(args,"digest"))throw new McpException("digest_mismatch","预览摘要不匹配");
   if(!draft.Continuous&&!pending.Approved)throw new McpException("approval_required","请用户在 MCP 面板中审阅并批准这一批后，使用相同参数重试");
   var after=pending.After;
   after.PanX=s.Doc.PanX;after.PanY=s.Doc.PanY;after.Zoom=s.Doc.Zoom;
   if(draft.LastRevision!=s.Revision)draft.Applied.Clear();
   s.ApplyDraft(after);
   draft.Pending=null;draft.Undone.Clear();draft.Applied.Push(id);created=(Obj)pending.Review["created"].Copy();
  }else{
   bool undo=command=="undo_edit";
   var from=undo?draft.Applied:draft.Undone;var to=undo?draft.Undone:draft.Applied;
   if(draft.Pending!=null||s.Revision!=draft.LastRevision||!from.TryPeek(out var head)||head!=id||!(undo?s.Undo():s.Redo()))
    throw new McpException("history_conflict","只能撤销或重做当前历史顶部的 MCP 批次，请保留后续手工操作");
   to.Push(from.Pop());
  }
  draft.LastRevision=s.Revision;
  return Remember(new Obj{["changeId"]=id,["documentId"]=draft.DocumentId,["revision"]=s.Revision,["created"]=created,
   ["canUndo"]=draft.Applied.Count>0,["canRedo"]=draft.Undone.Count>0,["persisted"]=false});
 }
}
