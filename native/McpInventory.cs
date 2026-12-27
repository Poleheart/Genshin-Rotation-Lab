using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 // A plan, job, editor or capture grant never implies inventory access.
 // The desktop owns the preview and the per-connection, one-read request.
 static McpException NoInventoryAccess()=>new("permission_denied",
   "本次请求没有有效的背包授权。请与用户核对本机实例和预览字段，在脱敏摘要窗口完成确认。");
 Obj McpInventory(string command,Obj args,string instanceId){
   if(mcp?.Running!=true||mcp.InstanceId!=instanceId)throw NoInventoryAccess();
   string owner=McpEditCommands.Text(args,"_client");
   if(McpEditCommands.Text(args,"task")!="inventory-advice")throw McpEditCommands.Bad("任务仅限 inventory-advice");
   bool request=command=="request_inventory_summary";
   if(args.Count!=3||!args.ContainsKey(request?"fields":"approvalId"))throw McpEditCommands.Bad("参数不符合背包摘要接口");
   if(!request){
     string id=McpEditCommands.Text(args,"approvalId");
     if(!Guid.TryParseExact(id,"N",out _))throw McpEditCommands.Bad("需要本次请求编号");
     return openDigest?.ReadMcp(owner,id)??throw NoInventoryAccess();
   }
   if(args["fields"] is not Arr fields||fields.Count<1||fields.Count>InventoryDigest.Fields.Length)
     throw McpEditCommands.Bad("需要非空字段列表");
   var keys=new HashSet<string>(StringComparer.Ordinal);
   foreach(var j in fields){
     if(j?.GetValueKind()!=JsonValueKind.String||!InventoryDigest.Fields.Any(f=>j.Str()==f.Key)||!keys.Add(j.Str()))
       throw McpEditCommands.Bad("请指定不重复的摘要字段");
   }
   return openDigest?.RequestMcp(owner,keys)??throw NoInventoryAccess();
 }

 sealed partial class InventoryAdvice {
   sealed record Request(string Owner,string Id,string[] Keys,DateTimeOffset Until,bool Allowed=false) {
     public string Code=>Id[..6].ToUpperInvariant();
     public string ProcessId=>Owner.Split('.').Last();
   }
   Request pending;
   readonly StackPanel sharing=Col();
   string session;
   internal bool OwnsMcp(string client)=>pending?.Owner==client;
   internal void ClientLeft(string client){
     if(OwnsMcp(client))Revoke("请求方已断开，背包读取授权已撤销。");
   }
   void ResetMcp(){
     var notify=pending!=null;
     session=null;pending=null;sharing.Children.Clear();
     if(notify){Display(Preview,false);win.mcp?.Notify();}
   }
   void UpdateMcp(){
     if(pending==null)return;
     if(now()>=pending.Until||!Current()||win.mcp?.Running!=true||session!=win.mcp.InstanceId)
       Revoke("请求已过期或预览已失效，未开放后续读取。");
   }
   bool CanReadMcp()=>Active()&&session!=null&&win.mcp?.Running==true&&session==win.mcp.InstanceId;
   void ShowMcp(Request request){
     sharing.Children.Clear();
     string labels=string.Join(" · ",InventoryDigest.Fields.Where(f=>request.Keys.Contains(f.Key)).Select(f=>f.Label));
     var caption=T($"MCP  请求码 {request.Code}    本机进程 {request.ProcessId}    练度提升建议    {request.Until.LocalDateTime:HH:mm:ss} 前有效",Gold,13,true);
     var hint=Para(request.Allowed?"已准许匹配的客户端读取一次。读取前可以撤销，读取后无法收回。":
       "请在发起请求的客户端核对请求码。请只允许可信客户端，接收方可能把数据发送给外部模型。",White);
     var controls=Wrap();
     if(!request.Allowed)controls.Children.Add(Btn("允许此请求读取一次",()=>AllowMcp(request.Id),false,"仅允许显示的本机客户端与字段。"));
     controls.Children.Add(Btn(request.Allowed?"撤回此授权":"拒绝请求",()=>{
       if(pending==request)Revoke("已拒绝本次读取。重新申请需再次开启本机查询。");
     }));
     sharing.Children.Add(Block(Col(caption,Para("申请字段　"+labels,Blue),hint,controls),PanelBg,6));
   }
   internal Obj RequestMcp(string owner,HashSet<string> fields){
     UpdateMcp();
     if(!CanReadMcp()||fields.Any(k=>!approved.Contains(k)))throw NoInventoryAccess();
     if(pending==null){
       var until=now().AddSeconds(90);
       pending=new Request(owner,McpId(),approved.Where(fields.Contains).ToArray(),until<expires?until:expires);
       Display(digest.Select(pending.Keys),true);
       ShowMcp(pending);
     }else if(!OwnsMcp(owner)||!fields.SetEquals(pending.Keys))throw NoInventoryAccess();
     // Never return profile/revision, file names, totals, or grant handles.
     return new Obj{["approvalId"]=pending.Id,["code"]=pending.Code,["task"]="inventory-advice",
       ["fields"]=new Arr(pending.Keys.Select(k=>(J)k).ToArray()),
       ["expiresUtc"]=pending.Until.ToString("O",CultureInfo.InvariantCulture),
       ["status"]=pending.Allowed?"approved":"pending"};
   }
   internal void AllowMcp(string id){
     UpdateMcp();
     if(!CanReadMcp()||pending==null||pending.Id!=id||pending.Allowed)return;
     pending=pending with {Allowed=true};
     ShowMcp(pending);
   }
   internal Obj ReadMcp(string owner,string id){
     UpdateMcp();
     if(!CanReadMcp()||!OwnsMcp(owner)||pending.Id!=id)throw NoInventoryAccess();
     if(!pending.Allowed)throw new McpException("pending_approval","请等待桌面用户核对请求码并允许本次读取。");
     Obj result;
     try{result=ReadApproved(handle,revision,pending.Keys);}
     catch(InvalidOperationException){throw NoInventoryAccess();}
     Revoke("已向指定的 MCP 客户端提供一次所选摘要，授权已结束。已经提供的数据无法收回。");
     return result;
   }
 }
}
