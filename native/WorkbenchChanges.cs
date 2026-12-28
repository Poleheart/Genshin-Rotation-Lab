namespace Rotation;

partial class MainWin {
 // Kept with the single live proposal, never in the receipt cache. Store only
 // bounded, filtered values. The request digest still covers the full edit.
 sealed record WorkDelta(string Key,string Caption,string Slot,string Group,string Node,string Kind,string Field,J Before,J After,bool Compact) {
  internal string Location=>string.Join(" · ",new[]{Caption,Slot,Kind}.Where(s=>s.Length!=0));
  public string Old=>Before?.Str()??"—";
  public string New=>After?.Str()??"—";
  public string SlotTitle=>Slot switch{""=>"—","steps"=>"动作","equipment"=>"装备","rules"=>"规则",
   _ when Slot.StartsWith("p")=>"固有天赋",_=>ActorLibrary.SlotName(Slot)};
  public string Property=>new SourceChange(Slot,Group,Node,"",Kind,Field,"","").Label;
  internal string Line=>Field+"    "+(Before?.Str()??"—")+"  →  "+(After?.Str()??"—");
  internal Obj Data()=>McpObj(("objectKey",Key),("slot",Slot),("group",Group),("nodeId",Node),("changeKind",Kind),
   ("field",Field),("before",Before.Copy()),("after",After.Copy()),("compact",Compact));
 }
 sealed class WorkPages {
  internal readonly List<WorkDelta> Rows=[];
  int bytes;
  internal void Add(string key,string title,string slot,string group,string node,string kind,string field,J before,J after){
   bool compact=false;
   J Value(J item){
    if(item==null)return null;
    var clean=McpStripPrivate(item.Copy());
    int size=Encoding.UTF8.GetByteCount(clean.ToJsonString());
    if(size<=4096){bytes+=size;return clean;}
    compact=true;
    return clean switch{
     Arr a=>$"列表 · {a.Count} 项，请读取对应源图",
     Obj o=>$"对象 · {o.Count} 项，请读取对应源图",
     _=>"长文本 · "+size+" 字节，请读取对应源图"
    };
   }
   var a=Value(before);var b=Value(after);
   bytes+=Encoding.UTF8.GetByteCount(field)+100;
   WorkRequire(Rows.Count<32768&&bytes<=16*1024*1024&&field.Length<=4096,"一次预览最多 32768 条、16 MB 差异，请按对象拆分。","change_too_large");
   Rows.Add(new(McpSafeText(key),McpSafeText(title),McpSafeText(slot),McpSafeText(group),McpSafeText(node),kind,McpSafeText(field),a,b,compact));
  }
  internal void Mod(ModEntry old,ModEntry next){
   var item=next??old;
   if(next==null||old==null){
    Add(item.Key,item.Name,"","","",old==null?"新增":"移出","对象",old==null?null:ModInfo(old),next==null?null:ModInfo(next));return;
   }
   int start=Rows.Count;
   VersionInspection.Diff(old.Data,next.Data,capture:(r,a,b)=>Add(item.Key,item.Name,r.Slot,r.Group,r.Node,r.Kind,r.Path,a,b),exclude:McpPrivateName);
   if(Rows.Count==start&&old.Revision!=next.Revision)
    Add(item.Key,item.Name,"","","","修订","revision",old.Revision,next.Revision);
  }
  internal IEnumerable<WorkDelta> Filter(string key="",string slot="",string kind="",string node="",string query="")=>
   Rows.Where(r=>(key==""||r.Key==key)&&(slot==""||r.Slot==slot)&&(kind==""||r.Kind==kind)&&(node==""||r.Node==node)&&
     (query==""||(r.Location+" "+r.Line).Contains(query,StringComparison.OrdinalIgnoreCase)));
  internal static Arr Page(IEnumerable<WorkDelta> rows,int offset,int limit){
   var page=new Arr();int bytes=0;
   foreach(var row in rows.Skip(offset).Take(limit)){
    var value=row.Data();bytes+=Encoding.UTF8.GetByteCount(value.ToJsonString());
    if(bytes>96*1024&&page.Count>0)break;
    page.Add(value);
   }
   return page;
  }
  internal void Describe(Obj review,long revision,string source){
   review["baseRevision"]=revision;review["sourceDigest"]=source;
   review["changeCount"]=Rows.Count;
   var first=Page(Rows,0,64);review["changes"]=first;review["hasMore"]=first.Count<Rows.Count;
   var counts=Rows.GroupBy(x=>new{x.Key,x.Slot,x.Kind}).ToList();
   review["groupCount"]=counts.Count;
   review["summary"]=McpArr(counts.Take(128).Select(g=>McpObj(("objectKey",g.Key.Key),("slot",g.Key.Slot),("changeKind",g.Key.Kind),("count",g.Count()))));
  }
 }
 Obj ReadWorkChanges(Obj args){
  var g=RequireWork(args);WorkRevision(args,false);
  string id=McpEditCommands.Text(args,"changeId");
  var mod=g.Mod?.Id==id?g.Mod:null;
  var change=g.Pending?.Id==id?g.Pending:null;
  var review=mod?.Review??change?.Review;
  var pages=mod?.Pages??change?.Pages;
  WorkRequire(review!=null&&pages!=null,"提案已放弃、应用或被新预览替换。","preview_not_found");
  WorkRequire(McpText(args,"digest")==review["digest"].Str()&&McpText(args,"sourceDigest")==review["sourceDigest"].Str(),
   "预览或源版本的摘要不同，请重新预览。","digest_mismatch");
  if(mod!=null){
   WorkRequire(g.Mode=="full","请先在桌面允许模组编辑。","permission_denied");
   CheckModSources(mod,new ModCatalog(Home,plan));
  }else WorkRequire(change.Before==McpHash(plan.ToJsonString()),"排轴已变动，请重新预览。","revision_conflict");
  var selection=pages.Filter(McpText(args,"objectKey"),McpText(args,"slot"),McpText(args,"changeKind"),McpText(args,"nodeId"),McpText(args,"query")).ToList();
  var offset=McpBounded(args,"offset",0,0,int.MaxValue);int limit=McpBounded(args,"limit",50,1,100);
  var result=WorkSubset(review,"changeId","baseRevision","digest","sourceDigest","changeCount");
  var items=WorkPages.Page(selection,offset,limit);
  result["total"]=selection.Count;result["offset"]=offset;result["items"]=items;
  if(offset<selection.Count-items.Count)result["nextOffset"]=offset+items.Count;
  return result;
 }
}
