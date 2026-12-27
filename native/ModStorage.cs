namespace Rotation;

sealed partial class ModCatalog {
  partial void LoadExtra(){
    foreach(var (section,state) in new[]{("trash",ModState.Trash),("history",ModState.History)}){
      var path=Path.Combine(Folder,"mod-storage",section);
      if(!Directory.Exists(path))continue;
      try{
        foreach(var file in Directory.EnumerateFiles(path,"*.json").Order(StringComparer.Ordinal)){
          try{
            var target=ModStorage.Original(Folder,file,section);
            var entry=Read(Path.GetFileName(Path.GetDirectoryName(target)),target,J.Parse(System.IO.File.ReadAllText(file)));
            Items.Add(entry with{State=state,File=file});
          }catch(Exception ex){Errors.Add(Path.GetFileName(file)+" · "+ex.Message);}
        }
      }catch(Exception ex){Errors.Add(section+" · "+ex.Message);}
    }
  }
}

// Move precisely one local library file to the bin. An exported source is
// never a deletion target. The destination is reconstructed from a verified
// leaf name, never from an arbitrary path in an imported document.
static class ModStorage {
  internal sealed record Update(ModEntry Entry,J Content);
  static readonly string[] Sections=["mods","characters","character-drafts","blueprints","enemies","rules",ElementLibrary.Folder];
  internal static void SafePath(string root,string file){
    var home=Path.GetFullPath(root);
    var rel=Path.GetRelativePath(home,Path.GetFullPath(file));
    if(Path.IsPathRooted(rel)||rel=="."||rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar))
      throw new InvalidDataException("对象不在本机库中。");
    string path=home;
    foreach(var part in rel.Split(Path.DirectorySeparatorChar)){
      if(part.Length==0||part!=Path.GetFileName(part)||part.Contains(':')||part is "." or "..")throw new InvalidDataException("无效的对象路径。");
      path=Path.Combine(path,part);
      if((File.Exists(path)||Directory.Exists(path))&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidDataException("不能修改链接或重定向的目录。");
    }
  }
  static string Child(string home,string directory,string file){
    if(!Sections.Contains(directory)||Path.GetFileName(file)!=file||!file.EndsWith(".json",StringComparison.Ordinal))
      throw new InvalidDataException("对象库或文件名不受支持。");
    var path=Path.Combine(home,directory,file);
    SafePath(home,path);return path;
  }
  internal static string Original(string home,string file,string area){
    SafePath(home,file);
    if(area is not ("trash" or "history")||Path.GetDirectoryName(file)!=Path.Combine(home,"mod-storage",area))
      throw new InvalidDataException("条目不属于此回收站或历史库。");
    var parts=Path.GetFileName(file).Split('_',3);
    if(parts.Length!=3||!Guid.TryParseExact(parts[0],"N",out _))throw new InvalidDataException("归档文件名无效。");
    return Child(home,parts[1],parts[2]);
  }
  static string Archive(string home,string path,string area){
    string dir=Path.GetFileName(Path.GetDirectoryName(path)),file=Path.GetFileName(path);
    if(path!=Child(home,dir,file))throw new InvalidDataException("仅允许操作本机已登记的文件。");
    string output=Path.Combine(home,"mod-storage",area,Guid.NewGuid().ToString("N")+"_"+dir+"_"+file);
    SafePath(home,output);Directory.CreateDirectory(Path.GetDirectoryName(output));return output;
  }
  // Preserve the previous immutable revision when publishing over a package.
  // Standalone test libraries and user-selected export paths do not participate.
  internal static void Publish(string path,string content){
    using var releaseGate=ReleaseStore.Enter();
    path=Path.GetFullPath(path);
    var folder=Path.GetDirectoryName(path);
    if(!File.Exists(path)||Path.GetFileName(folder) is not ("mods" or "characters" or "enemies" or ElementLibrary.Folder)){
      Atomic(path,content);return;
    }
    var home=Path.GetDirectoryName(folder);
    var backup=Archive(home,path,"history");string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{File.WriteAllText(tmp,content);File.Replace(tmp,path,backup,true);}
    finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  static void Same(ModEntry item,J disk){
    if(!J.DeepEquals(disk,item.Data))throw new InvalidDataException(item.Name+" 已在其他窗口更新，请刷新后再操作。");
  }
  static FileStream Hold(string home,ModEntry entry,bool archive=false){
    SafePath(home,entry.File);
    string normal=archive?Original(home,entry.File,"trash"):entry.File;
    var section=Path.GetFileName(Path.GetDirectoryName(normal));
    if(normal!=Child(home,section,Path.GetFileName(normal)))throw new InvalidDataException("对象路径无效。");
    var stream=new FileStream(entry.File,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
    try{
      using var reader=new StreamReader(stream,Encoding.UTF8,true,4096,true);
      var data=J.Parse(reader.ReadToEnd());
      Same(entry,data);
      var check=ModCatalog.Read(section,normal,data);
      if(check.Key!=entry.Key||check.Revision!=entry.Revision||!archive&&check.State!=entry.State)
        throw new InvalidDataException("所选对象的编号、修订或状态已变更。");
      return stream;
    }catch{stream.Dispose();throw;}
  }
  internal static void ArchiveElementDraft(string home,J data){
    var draft=ElementLibrary.FileOf(home,data,true);
    if(!File.Exists(draft))return;
    var old=ModCatalog.Read(ElementLibrary.Folder,draft,J.Parse(File.ReadAllText(draft)));
    if(old.Revision!=ElementLibrary.Source(data)["revision"].I())return;
    using var stream=Hold(home,old);
    File.Move(draft,Archive(home,draft,"history"));
  }
  internal static int LastRevision(string folder,string kind,string id){
    string home=Path.GetDirectoryName(Path.GetFullPath(folder));
    if(home==null||!Directory.Exists(Path.Combine(home,"mod-storage")))return 0;
    return new ModCatalog(home).Items.Where(x=>x.Kind==kind&&x.Id==id&&x.State is ModState.Trash or ModState.History)
      .Select(x=>x.Revision).DefaultIfEmpty().Max();
  }
  internal static J SetEnabled(string home,ModEntry item,bool enabled){
    using var releaseGate=ReleaseStore.Enter();
    if(!item.Registered||!ElementLibrary.Accepts(item.Kind)&&item.Kind is not ("actor" or "enemy" or "rules"))throw new InvalidDataException("请选择有效的注册对象。");
    var data=item.Data.Copy();
    if(enabled&&item.Kind!="actor")data.AsObject().Remove("enabled");else data["enabled"]=enabled;
    using var locked=Hold(home,item);
    string tmp=item.File+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
      File.WriteAllText(tmp,data.ToJsonString(Pretty));
      File.Replace(tmp,item.File,null,true);return data;
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  internal static void Verify(string home,ModEntry item){
    using var locked=Hold(home,item,item.State==ModState.Trash);
  }
  internal static string Recycle(string home,ModEntry item,List<Update> updates){
    using var releaseGate=ReleaseStore.Enter();
    if(!item.Registered&&item.State!=ModState.Draft)throw new InvalidDataException("只能移除已登记对象或草稿。");
    if(updates.Any(x=>x.Entry.File==item.File)||updates.Select(x=>x.Entry.File).Distinct().Count()!=updates.Count)
      throw new InvalidDataException("有重复待写入对象。");
    var bin=Archive(home,item.File,"trash");
    using var selected=Hold(home,item);
    var locked=new List<FileStream>();
    var prepared=new List<(string Tmp,string File,string Backup)>();
    int committed=0;
    try{
      foreach(var change in updates){
        var row=change.Entry;
        locked.Add(Hold(home,row));
        string backup=Archive(home,row.File,"history");
        string tmp=row.File+"."+Guid.NewGuid().ToString("N")+".tmp";
        prepared.Add((tmp,row.File,backup));
        File.WriteAllText(tmp,change.Content.ToJsonString(Pretty));
      }
      foreach(var entry in prepared){
        File.Replace(entry.Tmp,entry.File,entry.Backup,true);committed++;
      }
      File.Move(item.File,bin,false);
      return bin;
    }catch(Exception failure){
      // The preflight handles now refer to the archived originals. On
      // Windows, replacing them back while those handles are open can fail.
      foreach(var stream in locked)stream.Dispose();
      locked.Clear();
      List<string> rollback=[];
      for(int i=committed-1;i>=0;i--){
        var e=prepared[i];
        try{File.Move(e.Backup,e.File,true);}
        catch{rollback.Add(e.Backup);}
      }
      if(rollback.Count>0)throw new IOException("回滚未完成，保留了以下备份 "+string.Join("，",rollback),failure);
      throw;
    }finally{
      foreach(var stream in locked)stream.Dispose();
      foreach(var e in prepared)if(File.Exists(e.Tmp))File.Delete(e.Tmp);
    }
  }
  internal static string Restore(string home,ModEntry item){
    using var releaseGate=ReleaseStore.Enter();
    if(item.State!=ModState.Trash)throw new InvalidDataException("请在回收站选中条目。");
    using var locked=Hold(home,item,true);
    var file=Original(home,item.File,"trash");
    if(File.Exists(file))throw new InvalidOperationException("原编号已经被占用，请选择「恢复为副本」。");
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    File.Move(item.File,file,false);return file;
  }
  internal static void Purge(string home,ModEntry item){
    using var releaseGate=ReleaseStore.Enter();
    if(item.State!=ModState.Trash)throw new InvalidDataException("只能永久删除已选中的回收站条目。");
    using var locked=Hold(home,item,true);File.Delete(item.File);
  }
}
