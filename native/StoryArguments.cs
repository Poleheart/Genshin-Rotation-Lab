namespace Rotation;

// Offer only switches actually read by this version of the active character.
// This keeps older published copies independent of later changes to recipes.
static class StoryArguments {
  internal record Option(string Key,string Label,bool Default);
  static readonly Option[] options=[
    new("base_atk_buff","须弥主线 · 基础攻击力",true),
    new("skirk_story_buff","丝柯克传说任务",true),
    new("true_moon_story_buff","真实之月 · 属性与特殊重击",true),
    new("gosoythoth","剧情战 · 对抗古斯托特",false)
  ];
  internal static bool IsTraveler(string id)=>id?.Length>6&&
    (id.StartsWith("aether",StringComparison.Ordinal)||id.StartsWith("lumine",StringComparison.Ordinal))&&
    id[6..] is "pyro" or "cryo" or "anemo" or "hydro" or "electro" or "geo" or "dendro";
  internal static IEnumerable<Option> For(string id,J avatar){
    var identity=WeaponArguments.Identity(id,avatar);
    var fast=identity is "anastasya" or "danica";
    var early=new Option("early_verdict","裁灭提前接普攻 · 试验",false);
    var cancel=new Option("quick","快速衔接 · 木桩录像",false);
    if(avatar!=null){
      var keys=new HashSet<string>(StringComparer.Ordinal);
      void Read(J node){
        if(node is Obj o){
          if(o["query"]?.Str()=="actor"&&o["key"]?.Str() is string k)keys.Add(k);
          foreach(var pair in o)Read(pair.Value);
        }else if(node is Arr a)foreach(var value in a)Read(value);
      }
      Read(avatar["traits"]?["innate"]);
      var found=options.Where(x=>keys.Contains("startArg."+x.Key)).ToArray();
      if(fast){
        Read(avatar["moves"]);
        if(keys.Contains("startArg.quick"))found=[..found,cancel];
        if(identity=="anastasya"&&keys.Contains("startArg.early_verdict"))return found.Append(early);
      }
      return found;
    }
    if(identity=="anastasya")return [cancel,early];
    if(fast)return [cancel];
    if(IsTraveler(id))
      return options.Where(x=>x.Key!="gosoythoth"||id[6..]=="pyro");
    return [];
  }
}
