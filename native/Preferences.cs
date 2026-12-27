using System.Collections.Frozen;
namespace Rotation;

internal static class PreferenceKeys {
  internal static string Format(Key key,ModifierKeys modifiers){
    if((modifiers&ModifierKeys.Windows)!=0)return "";
    string name=key switch {
      >=Key.A and <=Key.Z=>key.ToString(),>=Key.D0 and <=Key.D9=>(key-Key.D0).ToString(),
      Key.Enter=>"Enter",Key.Space=>"Space",Key.OemComma=>",",Key.OemPeriod=>".",_=>""
    };
    if(name.Length==0)return "";
    return ((modifiers&ModifierKeys.Control)!=0?"Ctrl+":"")+((modifiers&ModifierKeys.Alt)!=0?"Alt+":"")+
      ((modifiers&ModifierKeys.Shift)!=0?"Shift+":"")+name;
  }
  internal static bool Valid(PreferenceSpec spec,string value){
    if(Equals(value,spec.Default))return true;
    if(!Regex.IsMatch(value,@"\A(?:Ctrl\+)?(?:Alt\+)?(?:Shift\+)?(?:[A-Z0-9,.]|Enter|Space)\z"))return false;
    // Reserve editor-native commands, IME controls, recovery and standard text edits.
    if(value is "Ctrl+0" or "Ctrl+A" or "Ctrl+F" or "Ctrl+S" or "Ctrl+C" or "Ctrl+V" or "Ctrl+X"
      or "Ctrl+G" or "Ctrl+Alt+G" or "Ctrl+Shift+Z" or "Shift+D" or "Shift+J" or "Alt+A" or "Alt+Space"
      or "Alt+Enter" or "Ctrl+Z" or "Ctrl+Y" or "Ctrl+P" or "Ctrl+N" or "Ctrl+O" or "Ctrl+Shift+S"
      or "Ctrl+W" or "Ctrl+Tab" or "Ctrl+Shift+Tab")return false;
    if(value.Contains('+'))return true;
    return spec.Context=="蓝图"&&value.Length==1&&char.IsAsciiLetterUpper(value[0])&&!"AXGHTNJS".Contains(value);
  }
  internal static IEnumerable<(PreferenceSpec First,PreferenceSpec Second)> Conflicts(IReadOnlyDictionary<string,object> values){
    var keys=PreferenceCatalog.Keys;
    for(int i=0;i<keys.Length;i++)for(int n=i+1;n<keys.Length;n++){
      var a=keys[i];var b=keys[n];
      if(a.Context!=b.Context&&a.Context!="全局"&&b.Context!="全局")continue;
      if(Equals(values[a.Id],values[b.Id]))yield return (a,b);
    }
  }
  internal static bool InputActive=>Keyboard.FocusedElement is TextBoxBase or ComboBox or PasswordBox or NumericField;
}

internal sealed record PreferenceSnapshot(FrozenDictionary<string,object> Values) {
  internal static readonly PreferenceSnapshot Defaults=new(PreferenceCatalog.All.ToFrozenDictionary(x=>x.Id,x=>x.Default));
  internal int Number(string id)=>(int)Values[id];
  internal string Text(string id)=>(string)Values[id];
  internal bool Flag(string id)=>(bool)Values[id];
  internal bool Changed(string id)=>!Equals(Values[id],PreferenceCatalog.ById[id].Default);
  internal Dictionary<string,object> Edit()=>new(Values);
  internal PreferenceSnapshot SafeAppearance()=>new(PreferenceCatalog.All.ToFrozenDictionary(s=>s.Id,s=>s.Portable?s.Default:Values[s.Id]));
}
internal static class Preferences {
  internal static PreferenceSnapshot Current{get;private set;}=PreferenceSnapshot.Defaults;
  internal static PreferenceSnapshot Saved{get;private set;}=Current;
  internal static PreferenceStore Store{get;private set;}
  internal static bool SafeStart{get;private set;}
  internal static string Notice{get;private set;}="";
  internal static int Version{get;private set;}
  internal static event Action<PreferenceSnapshot,PreferenceSnapshot> Changed;
  internal static void Start(string home,bool safe){
    Store=new(home);SafeStart=safe;
    var data=Store.Read();Notice=string.Join("　",data.Warnings);
    if(data.Legacy&&!safe){
      try{Store.Commit(data.Snapshot,data.Snapshot.Values);}
      catch(Exception){Notice+="　旧设置已读取，暂时无法写入新文件。";}
    }
    Saved=Current=safe?data.Snapshot.SafeAppearance():data.Snapshot;
    if(safe)Notice="本次使用默认界面和布局，已保存的布局仍保留。 "+Notice;
  }
  // Reopen after a conflict picks up the other window's accepted settings.
  // Keep an emergency Ctrl+0 override or a Shift startup in this session.
  internal static void ReloadSaved(){
    if(SafeStart||Saved!=Current||Store==null)return;
    var data=Store.Read();Notice=string.Join("　",data.Warnings);
    if(data.Warnings.Any(w=>w.Contains("暂时不可读")))return;
    if(PreferenceCatalog.All.Any(s=>!Equals(data.Snapshot.Values[s.Id],Saved.Values[s.Id])))Accept(data.Snapshot);
  }
  internal static void Preview(PreferenceSnapshot value){
    var before=Current;
    if(before==value)return;
    Current=value;Version++;
    Changed?.Invoke(before,value);
  }
  internal static void Accept(PreferenceSnapshot value){
    Saved=value;Preview(value);
  }
  internal static string Shortcut(string id)=>Current.Values.GetValueOrDefault("key."+id) as string??"";
  internal static bool Matches(string id,KeyEventArgs e)=>!e.Handled&&Matches(id,e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers);
  internal static bool Matches(string id,Key key,ModifierKeys mods)=>Shortcut(id) is {Length:>0} shortcut&&shortcut==PreferenceKeys.Format(key,mods);
  internal static string ShowUid(string uid)=>Saved.Flag("save.mask")&&uid?.Length>4?new string('•',uid.Length-4)+uid[^4..]:uid;
  internal static bool ZoomIn(int delta)=>(delta>0)!=Current.Flag("input.reverse");
  internal static bool ZoomCenter=>Current.Text("canvas.zoom")=="视图中心";
}

internal sealed record PreferenceRead(PreferenceSnapshot Snapshot,Obj Document,bool Valid,bool Legacy,List<string> Warnings);
internal sealed record PreferenceConflict(PreferenceSpec Field,object Mine,object Disk);
internal sealed record PreferenceSave(PreferenceSnapshot Snapshot,List<PreferenceConflict> Conflicts);
internal sealed record PreferenceImport(Dictionary<string,object> Accepted,List<string> Warnings);

internal sealed class PreferenceStore(string directory) {
  const int Version=2,MaxBytes=1024*1024;
  const string Package="genshin-rotation/appearance";
  internal readonly string FileName=Path.Combine(directory,"preferences.json");
  internal string Backup=>FileName+".bak";
  static J Node(object value)=>JsonSerializer.SerializeToNode(value);
  static Obj ReadJson(string file){
    using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
    if(input.Length>MaxBytes)throw new InvalidDataException("文件超过 1 MB。");
    var body=J.Parse(input,documentOptions:new(){MaxDepth=30}) as Obj??throw new InvalidDataException("文件根节点需要是对象。");
    // Force detection of duplicate fields while a usable backup can still be read.
    _=body.Count;
    return body;
  }
  static Obj TryRead(string path,List<string> warnings,bool legacy=false){
    try{
      var doc=ReadJson(path);
      if(doc["values"] is Obj values){_=values.Count;return doc;}
      if(legacy||doc["version"].I()<=1&&PreferenceCatalog.All.Any(x=>doc.ContainsKey(x.Id)))return doc;
      throw new InvalidDataException();
    }catch(Exception e)when(e is FileNotFoundException or DirectoryNotFoundException){return null;}
    catch(Exception e)when(e is IOException or UnauthorizedAccessException){
      warnings.Add(Path.GetFileName(path)+" 暂时不可读，已跳过该文件。");return null;
    }
    catch(Exception e)when(e is InvalidDataException or JsonException or ArgumentException or InvalidOperationException){
      warnings.Add(Path.GetFileName(path)+" 格式异常。");return null;
    }
  }
  internal PreferenceRead Read(){
    List<string> warnings=[];
    Dictionary<string,object> values=PreferenceSnapshot.Defaults.Edit();
    bool legacy=false;
    void ReadValues(Obj source,bool old){
      if(source==null)return;
      var fields=source["values"] as Obj??source;
      foreach(var (name,raw) in fields){
        string id=old?name switch {
          "theme"=>"appearance.theme","uiScale" or "scale"=>"appearance.scale","fontSize"=>"appearance.font",
          "showThousands"=>"table.group","recentCount"=>"save.recent","maskUid"=>"save.mask",_=>name
        }:name;
        if(!PreferenceCatalog.ById.TryGetValue(id,out var spec))continue;
        if(spec.Accept(raw,out var validated)){values[id]=validated;if(old)legacy=true;}
        else{values[id]=spec.Default;warnings.Add(spec.Name+" 无效，已用默认值。");}
      }
    }
    ReadValues(TryRead(Path.Combine(directory,"settings.json"),warnings,true),true);
    var active=TryRead(FileName,warnings);
    var doc=active;
    if(active==null&&TryRead(Backup,warnings) is {} backup){doc=backup;warnings.Add("使用最近的可用备份。");}
    ReadValues(doc,false);
    // A fallback may itself be a shortcut used by another custom mapping.
    for(int pass=0;pass<PreferenceCatalog.Keys.Length;pass++){
      var bad=PreferenceKeys.Conflicts(values).SelectMany(x=>new[]{x.First,x.Second}).Distinct().ToArray();
      if(bad.Length==0)break;
      foreach(var s in bad.Where(x=>!Equals(values[x.Id],x.Default))){
        values[s.Id]=s.Default;warnings.Add(s.Name+" 键位冲突，已恢复默认。");
      }
    }
    return new(new(values.ToFrozenDictionary()),doc??new(),active!=null,legacy&&doc==null,warnings);
  }
  FileStream Acquire(){
    Directory.CreateDirectory(directory);
    for(int i=0;;i++){
      try{return new FileStream(FileName+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
      catch(IOException)when(i<20){Thread.Sleep(15);}
    }
  }
  internal PreferenceSave Commit(PreferenceSnapshot baseline,IReadOnlyDictionary<string,object> draft){
    using var gate=Acquire();
    var current=Read();
    if(current.Warnings.Any(w=>w.Contains("暂时不可读")))throw new UnauthorizedAccessException("无法安全读取原设置，未覆盖文件。");
    var next=current.Snapshot.Edit();
    List<PreferenceConflict> conflicts=[];
    foreach(var s in PreferenceCatalog.All){
      var v=draft[s.Id];
      if(Equals(baseline.Values[s.Id],v))continue;
      if(!s.Accept(Node(v),out var clean))throw new InvalidDataException(s.Name+" 的值无效。");
      if(!Equals(next[s.Id],baseline.Values[s.Id])&&!Equals(next[s.Id],clean))
        conflicts.Add(new(s,clean,next[s.Id]));
      next[s.Id]=clean;
    }
    if(conflicts.Count>0)return new(current.Snapshot,conflicts);
    foreach(var pair in PreferenceKeys.Conflicts(next))
      throw new InvalidDataException(pair.First.Name+" 与 "+pair.Second.Name+" 快捷键冲突，请先调整。");
    var doc=current.Document;
    if(doc["values"] is not Obj fields){
      fields=new Obj();doc["values"]=fields;
    }
    if(doc["version"].I()<Version)doc["version"]=Version;
    foreach(var pair in next)fields[pair.Key]=Node(pair.Value);
    var pending=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{
      using(var handle=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
        JsonSerializer.Serialize(handle,doc,Pretty);handle.Flush(true);
      }
      if(!J.DeepEquals(ReadJson(pending),doc))throw new InvalidDataException("首选项写入校验失败。");
      // Never replace a good backup with the unreadable primary.
      if(current.Valid)File.Replace(pending,FileName,Backup);
      else File.Move(pending,FileName,true);
    }finally{if(File.Exists(pending))File.Delete(pending);}
    return new(new(next.ToFrozenDictionary()),[]);
  }
  internal static string Export(IReadOnlyDictionary<string,object> values){
    Obj fields=new();
    foreach(var s in PreferenceCatalog.All.Where(s=>s.Portable)){
      if(!s.Accept(Node(values[s.Id]),out var v))throw new InvalidDataException(s.Name+" 未通过校验。");
      fields[s.Id]=Node(v);
    }
    if(PreferenceKeys.Conflicts(values).Any())throw new InvalidDataException("请先处理快捷键冲突。");
    return new Obj{{"format",Package},{"version",1},{"values",fields}}.ToJsonString(Pretty);
  }
  internal static PreferenceImport Inspect(string file,IReadOnlyDictionary<string,object> draft){
    var doc=ReadJson(file);
    if(doc["format"] is not JsonValue format||!format.TryGetValue<string>(out var kind)||kind!=Package||
      doc["version"] is not JsonValue version||!version.TryGetValue<int>(out var number)||number!=1||doc["values"] is not Obj fields)
      throw new InvalidDataException("请选择第 1 版外观配置包。");
    List<string> warnings=[];Dictionary<string,object> accepted=new();
    foreach(var k in doc.Select(p=>p.Key).Where(k=>k is not ("format" or "version" or "values")))warnings.Add("忽略额外字段　"+k);
    foreach(var (k,v) in fields){
      if(!PreferenceCatalog.ById.TryGetValue(k,out var spec)){warnings.Add("未知选项　"+k);continue;}
      if(!spec.Portable){warnings.Add("此项不允许导入　"+spec.Name);continue;}
      if(!spec.Accept(v,out var clean)){warnings.Add("类型、格式或范围错误　"+spec.Name);continue;}
      if(!Equals(clean,draft[k]))accepted[k]=clean;
    }
    var preview=new Dictionary<string,object>(draft);
    foreach(var (id,value) in accepted)preview[id]=value;
    for(int i=0;i<PreferenceCatalog.Keys.Length;i++){
      bool removed=false;
      foreach(var (a,b) in PreferenceKeys.Conflicts(preview).ToArray()){
        foreach(var field in new[]{a,b})if(accepted.Remove(field.Id)){
          warnings.Add($"键位冲突　{a.Name} / {b.Name}，略过{field.Name}");preview[field.Id]=draft[field.Id];removed=true;
        }
      }
      if(!removed)break;
    }
    return new(accepted,warnings);
  }
}
