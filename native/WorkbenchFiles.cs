namespace Rotation;

partial class MainWin {
 // Picks are local and session-scoped. The protocol knows the resulting handles,
 // never the user's folders, neighboring filenames or an arbitrary Windows path.
 sealed record WorkFile(string Id,string FullName,string Kind,string Digest,long Length){
  internal Obj Info()=>McpObj(("fileId",Id),("name",Path.GetFileName(FullName)),("kind",Kind),("bytes",Length),("digest",Digest));
 }
 sealed class WorkShelf {
  internal string Id=McpId(),Folder;
  internal readonly Dictionary<string,WorkFile> Files=[];
  internal Obj Info()=>McpObj(("shelfId",Id),("canExport",Folder!=null),("files",McpArr(Files.Values.Select(x=>x.Info()))));
  internal void Output(string path){
   var target=new DirectoryInfo(Path.GetFullPath(path));
   if(!target.Exists||target.Attributes.HasFlag(FileAttributes.ReparsePoint))throw McpEditCommands.Bad("请选择存在的普通文件夹");
   Folder=target.FullName;Id=McpId();
  }
  static string Hash(byte[] bytes)=>Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
  internal WorkFile Remember(string file,string kind,byte[] bytes){
   var item=new WorkFile(McpId(),file,kind,Hash(bytes),bytes.LongLength);
   if(Files.Count>=64)Files.Remove(Files.Keys.First());
   Files.Add(item.Id,item);return item;
  }
  static byte[] Read(string file){
   var info=new FileInfo(file);
   WorkRequire(info.Exists&&!info.Attributes.HasFlag(FileAttributes.ReparsePoint)&&info.Length is >0 and <=134217728,
    "文件不存在、已重定向或超过 128 MiB，请重新选择","file_changed");
   using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
   WorkRequire(stream.Length==info.Length,"文件已变更，请重新选择","file_changed");
   var bytes=new byte[checked((int)info.Length)];stream.ReadExactly(bytes);return bytes;
  }
  internal WorkFile Select(string path){
   var file=Path.GetFullPath(path);
   WorkRequire(Path.GetExtension(file).Equals(".json",StringComparison.OrdinalIgnoreCase),"请选择 JSON 方案或模组包");
   var bytes=Read(file);var root=Parse(bytes);
   var kind=root["format"].Str()==ReleaseCodec.Format?"bundle":root["Format"].Str()==LayoutFormat?"layout":"plan";
   if(kind=="plan")CheckFilePlan(root);
   Id=McpId();return Remember(file,kind,bytes);
  }
  static J Parse(byte[] data){
   ReadOnlySpan<byte> bytes=data;
   if(bytes.StartsWith(Encoding.UTF8.Preamble))bytes=bytes[Encoding.UTF8.Preamble.Length..];
   return J.Parse(bytes,documentOptions:new(){AllowDuplicateProperties=false}) as Obj??throw McpEditCommands.Bad("请选择工作台方案或模组包");
  }
  internal J Open(string id,string kind){
   if(!Files.TryGetValue(id,out var item)||item.Kind!=kind)throw new McpException("file_not_selected","请在「AI 连接」选择对应文件");
   var bytes=Read(item.FullName);
   WorkRequire(item.Digest==Hash(bytes),"所选文件的内容已变化，请重新选择","file_changed");
   return Parse(bytes);
  }
  internal WorkFile SaveNew(string name,string kind,string extension,byte[] data){
   WorkRequire(Folder!=null&&Directory.Exists(Folder)&&(File.GetAttributes(Folder)&FileAttributes.ReparsePoint)==0,
    "请在「AI 连接」选择交付文件夹","folder_not_selected");
   WorkRequire(name.Length is >0 and <=80&&name.Trim()==name&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&
     name==Path.GetFileName(name)&&!name.Contains('.')&&!Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com[0-9]|lpt[0-9]|conin\$|conout\$)$",RegexOptions.IgnoreCase),
     "只填文件名主体，扩展名由工作台添加，不能指定路径或保留名");
   var dest=Path.Combine(Folder,name+extension);ModStorage.SafePath(Folder,dest);
   WorkRequire(!File.Exists(dest)&&!Directory.Exists(dest),"同名文件已存在，请指定新名称。覆盖操作请在桌面完成","destination_exists");
   WorkRequire(data.Length is >0 and <=134217728,"导出为空或超过 128 MiB，请缩小范围","budget_exceeded");
   var tmp=Path.Combine(Folder,".rotation-"+McpId()+".tmp");bool created=false;
   try{
    using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     created=true;stream.Write(data);stream.Flush(true);
    }
    File.Move(tmp,dest,false);created=false;
   }finally{if(created&&File.Exists(tmp))File.Delete(tmp);}
   return Remember(dest,kind,data);
  }
 }
 static void CheckFilePlan(J p){
  WorkRequire(p is Obj&&p["team"] is Arr{Count:>=1 and <=4}&&p["steps"] is Arr&&p["duration"]!=null,
   "需要包含队伍、动作和持续时间的排轴方案");
  WorkRequire(!p["custom"].Yes()&&string.IsNullOrWhiteSpace(p["script"].Str()),"自定义脚本只允许在桌面打开","unsupported_capability");
 }
 void ChooseWorkFiles(){
  var g=workGrant;if(g?.Mode!="full")return;
  var pop=new ContextMenu();
  void Pick(string caption,Action action){
   var button=new MenuItem{Header=caption};button.Click+=(_,_)=>{
    if(workGrant!=g)return;
    try{action();if(workGrant==g)mcp.Notify();}
    catch(McpException ex){Warn(ex.Message);}catch{Warn("无法读取所选内容，请检查文件格式和读写权限。");}
   };pop.Items.Add(button);
  }
  Pick(g.Shelf.Folder==null?"选择交付文件夹…":"更换交付文件夹…",()=>{
   var d=new Microsoft.Win32.OpenFolderDialog{Title="只允许新建文件，助手无法浏览文件夹中的其他内容"};
   if(d.ShowDialog(mcpWindow)==true&&workGrant==g)g.Shelf.Output(d.FolderName);
  });
  Pick("选择排轴、布局或模组包…",()=>{
   var d=new Microsoft.Win32.OpenFileDialog{Title="允许本次连接使用所选文件",Filter="排轴与模组包|*.json"};
   if(d.ShowDialog(mcpWindow)==true&&workGrant==g)g.Shelf.Select(d.FileName);
  });
  if(g.Shelf.Folder!=null||g.Shelf.Files.Count>0)Pick("撤回文件与文件夹授权",()=>g.Shelf=new());
  pop.IsOpen=true;
 }
 static readonly string[] FileOps=["new","open","plan","layout","layoutImport","bundle","import","curveCsv","curvePng","report","frame","verification","energyReview","gapReview","differenceReview"];
 Obj WorkFileGuide(Obj args){
  var g=RequireWork(args,true,true);
  return McpObj(("storage",g.Shelf.Info()),("actions",McpStrings(FileOps)),
   ("project","new 新建空白项目，open 以 fileId 打开。两者均保留权限档位。请重新读取 get_context.workbench 和文件列表。plan 保存当前方案或指定 runId 对应输入。"),
   ("layout","layout 保存当前标签，all=true 保存所有标签。layoutImport 选 layout 的 fileId，以新标签导入。"),
   ("charts","curveCsv、curvePng 需 runId、ids，可指定 first、last 帧和 rightRunId 对照。report 导出完整报告，frame 需指定 frame，verification 导出核验摘要。"),
   ("reviews","energyReview 需充能诊断的 jobId。gapReview 需空档比较的 jobId。differenceReview 需基准 runId 和当前 rightRunId。只导出本次授权与文档修订的匿名离线 HTML。"),
   ("bundle","bundle 需要 entryIds 条目列表或 runId 示例。import 用所选模组包 fileId，默认并存，可指定 copy=true 强制制作独立副本，不覆盖已有对象。"),
   ("name","导出 name 只填文件名主体。只可新建，不浏览文件夹。选择文件、切换目录或撤权后须重新读取 shelfId。"));
 }
}
