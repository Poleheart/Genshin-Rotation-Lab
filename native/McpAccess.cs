namespace Rotation;

// The only durable permission is a preset selected in the desktop panel.
// Never load it from a project, client request, exported layout or blueprint.
internal sealed partial class McpBridge {
 const string ReadOnlyMode="read_only";
 string ModeFile=>Path.Combine(Store.Home,"mcp","access-mode.json");
 internal string PreferredMode {get;private set;}=ReadOnlyMode;
 internal string PreferenceError {get;private set;}
 internal static string LoadMode(string path){
  if(!File.Exists(path))return ReadOnlyMode;
  try{
   if(new FileInfo(path).Length>256)return ReadOnlyMode;
   var doc=J.Parse(File.ReadAllText(path));
   if(doc is Obj o&&o.Count==2&&doc["version"]?.GetValueKind()==JsonValueKind.Number&&
      doc["version"].D()==1&&doc["mode"]?.GetValueKind()==JsonValueKind.String&&
      doc["mode"].Str() is "experiment" or "collaborate" or "full")return doc["mode"].Str();
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException){}
  return ReadOnlyMode;
 }
 internal void RememberMode(string mode){
  if(mode is not (ReadOnlyMode or "experiment" or "collaborate" or "full"))throw new ArgumentException("未知连接档位");
  PreferredMode=mode;
  PreferenceError=null;
  try{
   // Never persist session handles, client IDs, one-off scopes or credentials.
   if(mode==ReadOnlyMode){if(File.Exists(ModeFile))File.Delete(ModeFile);}
   else Store.Atomic(ModeFile,new Obj{["version"]=1,["mode"]=mode}.ToJsonString());
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
   PreferenceError="本次档位已生效，但无法保存。下次打开时请先核对档位。";
  }
 }
}

partial class MainWin {
 internal static string AccessName(string mode)=>mode switch{
  "experiment"=>"试验","collaborate"=>"协作","full"=>"完全同意",_=>"只读"
 };
 void SelectWorkMode(string mode){
  // Select before opening the pipe. A click on “只读” must never expose the
  // previously saved level, even during the first request of a reconnect.
  Mcp.RememberMode(mode);
  if(!Mcp.Running){Mcp.Start();return;}
  SetWorkMode(mode);
 }
 internal string ActiveWorkMode(McpBridge bridge)=>bridge==mcp?workGrant?.Mode??"read_only":"read_only";
 internal string BeginMcpSession(McpBridge bridge,string requested){
  if(bridge!=mcp)return "read_only";
  if(requested!="read_only")IssueWorkGrant(requested,null,false,false);
  return McpMode;
 }
 // A change of context invalidates the old proposal, targets, receipts and
 // one-off grants. It never changes the user's choice of access level.
 void RenewWorkSession(WorkGrant prior,string owner){
  if(prior==null||prior!=workGrant||mcp?.Running!=true)return;
  IssueWorkGrant(prior.Mode,owner,owner!=null&&GrantedDraft!=null);
 }
}
