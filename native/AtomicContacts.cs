namespace Rotation;

sealed partial class AtomicActors {
  // A captured callback count is a review trigger. It is not the number of
  // wires in a graph. A listener can also dispatch it, as on Lightfall Sword.
  sealed record ContactMap(string Title,Dictionary<string,int[]> Slots,string[] Required);
  static readonly Lazy<Dictionary<string,ContactMap>> contacts=new(()=>{
    using var data=typeof(AtomicActors).Assembly.GetManifestResourceStream("Rotation.AtomicContacts.json");
    return JsonSerializer.Deserialize<Dictionary<string,ContactMap>>(data);
  });
  static string ContactScope(string id,Combo combo){
    var expected=contacts.Value.GetValueOrDefault(id)?.Slots??[];
    var steps=combo.Steps.Select((step,i)=>(Key:"attack"+(i+1),Step:step));
    if(additions.Value.TryGetValue(id,out var more))steps=steps.Concat(more.Select(pair=>(pair.Key,pair.Value)));
    HashSet<string> found=[];
    foreach(var (slot,step) in steps){
      var counts=(step.Hits??[]).Select(h=>h.Callbacks).ToArray();
      if(!counts.Any(c=>c>0))continue;
      if(expected.TryGetValue(slot,out var want)&&counts.SequenceEqual(want))found.Add(slot);
      else return ActorLibrary.SlotName(slot)+"的命中附带效果待补。";
    }
    var missing=expected.Keys.FirstOrDefault(slot=>!found.Contains(slot));
    return missing==null?"":ActorLibrary.SlotName(missing)+"的命中附带效果需重新复核。";
  }
}
