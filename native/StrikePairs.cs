namespace Rotation;

// Semantic keys are persisted in the graph. The compact evaluator uses the
// stable menu positions.
static class StrikePairs {
  static Dictionary<string,string[][]> Load(){
    using var data=typeof(StrikePairs).Assembly.GetManifestResourceStream("Rotation.StrikePairs.json");
    return JsonSerializer.Deserialize<Dictionary<string,string[][]>>(data);
  }
  static readonly Dictionary<string,string[][]> menus=Load();
  internal static readonly string[] Tags=menus["Tag"].Select(e=>e[0]).ToArray(),TagNames=menus["Tag"].Select(e=>e[1]).ToArray();
  internal static readonly string[] Rules=menus["Group"].Select(e=>e[0]).ToArray(),RuleNames=menus["Group"].Select(e=>e[1]).ToArray();
  internal static readonly string[] Modes=["native","custom","pair"],Names=["原生预设","自定义","标签与规则"];
  internal static string Tag(BlueprintNode n)=>n.IcdTag??"ElementalArt";
  internal static string Rule(BlueprintNode n)=>n.IcdGroup??"Default";
}
