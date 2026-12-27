namespace Rotation;

partial class MainWin {
  // No path, sample JSON, executable, script or command arrives on the command
  // line. The known course is resolved again from the receiving process.
  internal sealed record LessonRequest(string Id,string Mode,bool Record){
    internal static LessonRequest Parse(string[] args){
      int i=Array.IndexOf(args,"--lesson");
      if(i<0)return null;
      if(i+3>=args.Length||!Regex.IsMatch(args[i+1],@"\A[a-z][a-z0-9._-]{0,63}\z")||
         args[i+2] is not ("new" or "resume" or "previous")||args[i+3] is not ("record" or "volatile")||
         args[i+3]=="volatile"&&args[i+2]!="new")
        throw new ArgumentException("无效的交互练习启动参数。");
      var extra=args.Where((x,j)=>j<i||j>i+3).ToArray();
      if(extra.Length!=0)
        throw new ArgumentException("交互练习不能与其他启动参数同时使用。");
      return new(args[i+1],args[i+2],args[i+3]=="record");
    }
    internal void AddTo(ProcessStartInfo info){
      info.ArgumentList.Add("--lesson");info.ArgumentList.Add(Id);info.ArgumentList.Add(Mode);
      info.ArgumentList.Add(Record?"record":"volatile");
    }
  }
  internal static bool InLesson=>lessonLaunch!=null;
  static LessonRequest lessonLaunch;
  static LessonShelf lessonShelf;
  static DirectoryInfo lessonHome;

  // Called before reading the user preferences, release catalog or workspace.
  static bool PrepareLessonLaunch(string[] args){
    try{
      lessonLaunch=LessonRequest.Parse(args);
      string parent=Home;
      lessonShelf=new(parent);
      if(!InLesson)return true;
      lessonHome=Directory.CreateTempSubdirectory("rotation-lesson-");
      Home=lessonHome.FullName;
      return true;
    }catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException){
      Environment.ExitCode=2;
      return false;
    }
  }

  static void ReleaseLessonHome(){
    var root=lessonHome;
    lessonHome=null;
    if(root==null)return;
    try{
      root.Refresh();
      if(!root.Exists||!root.Name.StartsWith("rotation-lesson-",StringComparison.Ordinal)||
         !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),root.Parent?.FullName,StringComparison.OrdinalIgnoreCase)||
         !string.Equals(root.FullName,Path.GetFullPath(Home),StringComparison.OrdinalIgnoreCase))return;
      // Never follow links. Leave a busy or foreign directory alone.
      bool Clear(DirectoryInfo here,int level){
        if(level>32||here.Attributes.HasFlag(FileAttributes.ReparsePoint))return false;
        foreach(var child in here.EnumerateFileSystemInfos()){
          if(child.Attributes.HasFlag(FileAttributes.ReparsePoint))return false;
          if(child is DirectoryInfo folder){if(!Clear(folder,level+1))return false;}
          else child.Delete();
        }
        here.Delete();return true;
      }
      Clear(root,0);
    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
  }

  internal sealed class LessonPrefs {
    public bool Record {get;set;}=true;
    public bool Highlight {get;set;}=true;
    public bool Welcome {get;set;}=true;
  }
  internal sealed record LessonPoint(string Step,Obj Data,J Plan,int Frame=0,string Layout=null){
    internal LessonPoint ClonePoint()=>this with{Data=Data.Copy().AsObject(),Plan=Plan.Copy()};
  }
  internal sealed class LessonSave {
    public string Format {get;set;}="rotation/lesson";
    public int Version {get;set;}=1;
    public string Course {get;set;}
    public int Revision {get;set;}
    public DateTime Updated {get;set;}
    public LessonPoint Live {get;set;}
    public Dictionary<string,LessonPoint> Starts {get;set;}=new();
    public Dictionary<string,string> Marks {get;set;}=new();
    // Keep help history separate from a later successful manual solution.
    public HashSet<string> Hints {get;set;}=new();
    public HashSet<string> Demos {get;set;}=new();
    public HashSet<string> Skips {get;set;}=new();
    public bool Finished {get;set;}
    internal static LessonSave Empty(LessonCourse course)=>new(){Course=course.Id,Revision=course.Version};
    internal int Position(LessonCourse course){
      if(Live==null)return 0;
      return Math.Max(0,Array.FindIndex(course.Steps,s=>s.Id==Live.Step));
    }
    internal int Earned(LessonCourse course)=>course.Steps.Count(s=>Marks.GetValueOrDefault(s.Id) is "done" or "hint");
    internal bool Complete(LessonCourse course)=>Finished&&Earned(course)==course.Steps.Length;
    internal static string Caption(string mark)=>mark switch{
      "done"=>"亲手完成","hint"=>"提示后完成","skip"=>"已跳过","demo"=>"看过演示","seen"=>"查看过提示",_=>"待练习"
    };
    internal string Status(string id){
      string mark=Marks.GetValueOrDefault(id);
      var text=Caption(mark);
      if(Demos.Contains(id)&&mark!="demo")text+=" · 看过演示";
      return text;
    }
    internal void Invalidate(LessonCourse course,int first){
      foreach(var step in course.Steps.Skip(first)){
        Marks.Remove(step.Id);
        if(step.Id!=course.Steps[first].Id)Starts.Remove(step.Id);
      }
      Finished=false;
    }
    internal void Mark(string id,string mode){
      if(mode=="demo")Demos.Add(id);
      if(mode=="seen")Hints.Add(id);
      if(mode=="skip")Skips.Add(id);
      Marks[id]=mode switch{
        "done" when Hints.Contains(id)=>"hint",
        "seen" when Demos.Contains(id)=>"demo",_=>mode
      };
    }
  }

  internal sealed class LessonShelf(string home){
    const int Limit=64*1024*1024;
    readonly string directory=Path.GetFullPath(Path.Combine(home,"tutorials"));
    static readonly JsonSerializerOptions Codec=new(){MaxDepth=128};
    internal string DirectoryPath=>directory;
    static string Key(LessonCourse course){
      if(!Regex.IsMatch(course.Id??"",@"\A[A-Za-z][A-Za-z0-9_.-]{0,63}\z"))
        throw new InvalidDataException("练习编号无效。");
      return "course-"+course.Id;
    }
    string FileFor(string key){
      string target=Path.GetFullPath(Path.Combine(directory,key+".json"));
      if(!string.Equals(Path.GetDirectoryName(target),directory,StringComparison.OrdinalIgnoreCase)||
         Directory.Exists(directory)&&File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)||
         File.Exists(target)&&File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidDataException("练习存档需要本机独立目录。");
      return target;
    }
    internal LessonPrefs Options(){
      try{
        string path=FileFor("settings");
        if(File.Exists(path)&&new FileInfo(path).Length<4096)return JsonSerializer.Deserialize<LessonPrefs>(File.ReadAllBytes(path))??new();
      }catch(Exception e)when(Recoverable(e)){}
      return new();
    }
    internal void SetOptions(LessonPrefs prefs)=>Atomic(FileFor("settings"),JsonSerializer.Serialize(prefs));
    internal static bool Recoverable(Exception e)=>e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException or InvalidOperationException;
    // Read as few progress files as possible. A user-built character may
    // have a complete graph at every checkpoint, even for a short course.
    internal LessonCourse Recommend(List<LessonCourse> courses){
      var current=new List<(LessonCourse Course,DateTime Time)>();
      foreach(var item in courses.Where(c=>c.Disabled==null)){
        try{
          var file=new FileInfo(FileFor(Key(item)));
          if(file.Exists)current.Add((item,file.LastWriteTimeUtc));
        }catch(Exception ex)when(Recoverable(ex)){}
      }
      LessonCourse follow=null;
      foreach(var entry in current.OrderByDescending(e=>e.Time)){
        var progress=Read(entry.Course,out _);
        if(progress==null)continue;
        if(!progress.Complete(entry.Course))return entry.Course;
        follow??=courses.FirstOrDefault(c=>c.Disabled==null&&c.Previous==entry.Course.Id&&current.All(x=>x.Course.Id!=c.Id));
      }
      return follow;
    }
    internal LessonSave Read(LessonCourse course,out string warning){
      warning="";
      try{
        var file=FileFor(Key(course));
        if(!File.Exists(file))return null;
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(stream.Length>Limit)throw new InvalidDataException("文件过大");
        var save=JsonSerializer.Deserialize<LessonSave>(stream,Codec);
        if(save==null||save.Format!="rotation/lesson"||save.Version!=1||save.Course!=course.Id||
           save.Revision<=0||save.Starts==null||save.Marks==null||save.Live==null||
           save.Starts.Count>256||save.Marks.Count>256||save.Demos==null||save.Hints==null||save.Skips==null)throw new InvalidDataException("格式不符");
        if(save.Revision>course.Version){warning="进度来自新版课程。旧版本不会自动改写它。";return null;}
        var ids=course.Steps.Select(s=>s.Id).ToHashSet(StringComparer.Ordinal);
        save.Hints.IntersectWith(ids);save.Demos.IntersectWith(ids);save.Skips.IntersectWith(ids);
        bool Compatible(LessonPoint point)=>point?.Data!=null&&point.Plan is Obj p&&
          p["team"] is Arr{Count:>0 and <=4}&&p["steps"] is Arr&&ids.Contains(point.Step)&&
          point.Frame is >=0 and <=MaxPlanFrames&&point.Layout?.Length is not >256000;
        foreach(string id in save.Starts.Keys.ToArray())
          if(save.Starts[id]?.Step!=id||!Compatible(save.Starts[id]))save.Starts.Remove(id);
        foreach(string id in save.Marks.Keys.ToArray())
          if(!ids.Contains(id)||save.Marks[id] is not ("done" or "hint" or "skip" or "demo" or "seen"))save.Marks.Remove(id);
        if(save.Revision!=course.Version||!Compatible(save.Live)){
          var retained=Array.FindIndex(course.Steps,s=>s.Id==save.Live.Step);
          var matched=course.Steps.Take(retained<0?course.Steps.Length:retained+1).LastOrDefault(s=>save.Starts.ContainsKey(s.Id));
          if(matched==null){warning="课程结构已变化，未找到可用的检查点。可从新课开始。";return null;}
          save.Live=save.Starts[matched.Id].ClonePoint();
          save.Revision=course.Version;save.Finished=false;
          save.Marks.Clear();save.Hints.Clear();save.Demos.Clear();save.Skips.Clear();warning="课程已更新，回到兼容检查点 "+matched.Id+"。请重新核对完成条件。";
        }
        return save;
      }catch(Exception e)when(Recoverable(e)){
        warning="无法读取这份进度。原文件保留，可重新开始。";return null;
      }
    }
    internal void StoreProgress(LessonSave save,LessonCourse course){
      if(save.Course!=course.Id||save.Live==null)throw new InvalidDataException("没有可保存的练习进度。");
      save.Updated=DateTime.UtcNow;
      string json=JsonSerializer.Serialize(save,Codec);
      if(Encoding.UTF8.GetByteCount(json)>Limit)throw new InvalidDataException("本次练习超过存档容量，请先另存练习轴。");
      Atomic(FileFor(Key(course)),json);
    }
    // Single writer even if two copies of the application are running.
    internal FileStream Acquire(LessonCourse course){
      var path=FileFor(Key(course))+".lock";
      Directory.CreateDirectory(directory);
      if(File.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidDataException("进度锁文件无效。");
      return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    }
  }
}
