namespace Rotation;

partial class MainWin {
 static WorkArg[] BagGapFields()=>[
  WorkInt("slot","本次比较的部位，花、羽、沙、杯、冠依次为 0 至 4",0,4,true),
  WorkString("set","只选择此套装的单件，取圣遗物的 key",96),
  WorkString("main","只选择此主词条，取圣遗物的 main",32),
  WorkInt("minLevel","最低强化等级，含该等级",0,20),
  WorkString("itemId","固定本档案本次返回的空闲物品编号",96)];
 sealed partial record GapTrial {
  internal Arr Filters{get;init;}=[];
  Dictionary<int,int> OriginalCounts{get;init;}
  Dictionary<int,string> PinnedChoice{get;init;}=new();
  internal decimal Combinations=>AllParts?Available.Values.Sum(ids=>ids.Count):Available.Values.Aggregate(1m,(n,ids)=>n*ids.Count);
  // Both entry points can narrow the same frozen pool, never widen it.
  // Local identifiers are retained only inside the inventory calculation.
  internal GapTrial Narrow(Arr rules,Func<string,string> resolve=null){
   if(rules==null||rules.Count==0)return this;
   WorkRequire(rules.Count<=Slots.Length,"每个部位最多设置一组筛选条件。");
   var included=new Dictionary<int,List<string>>(Available);
   var seen=new HashSet<int>();
   var summary=new Arr();
   var fixedItems=new Dictionary<int,string>();
   foreach(var rule in rules){
     var fields=rule as Obj;
     WorkCheck(fields,BagGapFields());
     int slot=rule["slot"].I(),level=rule["minLevel"].I();
     WorkRequire(Available.ContainsKey(slot)&&seen.Add(slot),"只能为本次比较的部位设置筛选条件，每个部位一次。");
     string set=rule["set"].Str(),main=rule["main"].Str(),id=rule["itemId"].Str();
     WorkRequire(fields.Count>1&&fields.All(k=>k.Value.GetValueKind()!=JsonValueKind.String||k.Value.Str().Trim().Length>0),
       "请指定套装、主词条、最低等级或一件实物。");
     if(id!=""){
       if(resolve!=null)id=resolve(id);
       fixedItems.Add(slot,id);
       WorkRequire(Available[slot].Contains(id),EquippedParts[slot]+"的指定件不在本次可用的空闲库存。","gap_unavailable");
     }
     included[slot]=Available[slot].Where(k=>{
       var x=Eligible[k];
       return (id==""||id==k)&&(set==""||x["key"].Str()==set)&&(main==""||x["main"].Str()==main)&&x["level"].I()>=level;
     }).ToList();
     var spec=fields.Copy().AsObject();
     if(spec.Remove("itemId"))spec["specified"]=true;
     summary.Add(spec);
   }
   return this with {Available=included,PinnedChoice=fixedItems,OriginalCounts=Available.ToDictionary(x=>x.Key,x=>x.Value.Count),Filters=summary};
  }
 }
}
