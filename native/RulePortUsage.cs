using static Rotation.RuleBook;
namespace Rotation;

// The code array also contains disconnected nodes and the unbound bodies of
// parameterized groups. Follow the actual entry points and lowered call args.
// Advisory data never becomes part of a published rule or its digest.
sealed class RulePortUsage {
  internal sealed record Site(string Wire,string Action){
    internal string Node=>RuleGraph.Base(Wire[(Wire.LastIndexOf('/')+1)..]);
  }
  internal sealed record Repeat(string Port,Site At);
  internal readonly Dictionary<string,List<Site>> Reads=[];
  internal readonly List<Repeat> Repeated=[];
  internal readonly HashSet<Repeat> Confirmed=[];
  internal IEnumerable<Repeat> Pending=>Repeated.Where(x=>!Confirmed.Contains(x));
  internal RulePortUsage(J pkg){
    var doc=pkg["source"];
    foreach(var p in List(doc,"ports").Where(ModSignature.IsDirect))Reads[Id(p)]=[];
    var code=List(pkg,"code");
    var byWire=code.Select((n,i)=>(n,i)).ToDictionary(x=>x.n["node"].Str(),x=>x.i);
    var step=Step(doc);
    var used=new bool[code.Count];
    foreach(var key in new[]{"output","crit"}){
      var root=Find(doc,"groups",step[key].Str());
      if(root!=null&&byWire.TryGetValue(root["output"].Str(),out int i))used[i]=true;
    }
    for(int i=code.Count-1;i>=0;i--){
      if(!used[i])continue;
      foreach(var arg in List(code[i],"args"))used[arg.I()]=true;
    }
    // A factor is tracked only along unbroken products. Muted nodes have
    // already become an identity call or a constant. Never merge mutually
    // exclusive select inputs as if the evaluator multiplied them together.
    var factors=new HashSet<string>[code.Count];
    for(int i=0;i<code.Count;i++){
      if(!used[i])continue;
      var n=code[i];string op=Op(n),port=Ref(n);
      var site=new Site(n["node"].Str(),op);
      switch(op){
        case "port":case "present":case "count":
          if(Reads.TryGetValue(port,out var reads))reads.Add(site);
          if(op=="port"&&n["unit"].Str()=="factor")factors[i]=[port];
          break;
        case "call":
          factors[i]=factors[n["args"][0].I()];
          break;
        case "mul":{
          var left=factors[n["args"][0].I()];
          var right=factors[n["args"][1].I()];
          if(left==null||right==null){factors[i]=left??right;break;}
          foreach(string common in left.Intersect(right).Order(StringComparer.Ordinal))
            Repeated.Add(new(common,site));
          factors[i]=[..left,..right];
          break;
        }
        case "select":{
          var yes=factors[n["args"][1].I()];var no=factors[n["args"][2].I()];
          if(yes!=null&&no!=null)factors[i]=[..yes.Intersect(no)];
          break;
        }
      }
    }
  }
}

sealed partial class RulesPane {
  RulePortUsage usage;
  void ReviewPorts(J pkg){
    if(usage!=null)return;
    usage=new(pkg);RefreshTree();
  }
  string PortTitle(string port)=>Title(Find(doc,"ports",port));
  void ShowUsageInTree(){
    if(usage==null)return;
    var pending=usage.Pending.ToArray();
    if(pending.Length==0)return;
    tree.Children.Add(T("检查乘区   "+pending.Length,Gold,12,true));
    foreach(var item in pending.Take(6)){
      var b=Btn("",()=>JumpToSite(item.At),false,PortTitle(item.Port)+" 同时出现在乘法两侧。点击查看并确认。\n"+item.At.Wire);
      b.Content=T("×  "+PortTitle(item.Port)+"  ·  重复相乘",Gold,12);
      b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
      tree.Children.Add(b);
    }
    if(pending.Length>6)tree.Children.Add(Para("其余 "+(pending.Length-6)+" 处可在对应端口查看。"));
  }
  void JumpToSite(RulePortUsage.Site s){
    canvas.Trail.Clear();
    // Origin identifies the source node. Recover the relevant invocation too,
    // so inspecting an arithmetic node shows this call's values, not a sibling's.
    foreach(string call in s.Wire.Split('/').SkipLast(1)){
      var from=Owner(doc,call);
      if(from!=null)canvas.Trail.Push((Id(from),call));
    }
    OpenGroup(Id(Owner(doc,s.Node)),s.Node,true);
    SetTab(0);
  }
  void InspectUsage(string id,string kind){
    if(usage==null)return;
    if(kind=="ports"&&usage.Reads.TryGetValue(id,out var uses)){
      int values=uses.Count(x=>x.Action=="port");
      if(uses.Count==0)inspect.Children.Add(Para("未接入普通直伤或暴击判定。此端口尚未参与计算。",Gold));
      else if(values==0)inspect.Children.Add(Para("只检查数量或是否存在。当前公式未读取此端口的聚合值。"));
      else inspect.Children.Add(Para("通往结算的数值读取有 "+values+" 处。分支实际取值见逐击记录。",Green));
    }
    if(kind=="nodes"&&Node(doc,id) is {} n&&Op(n) is ("port" or "present" or "count")&&canvas.Used.Contains(id)&&!n["muted"].Yes()&&
       usage.Reads.TryGetValue(Ref(n),out var readers)&&!readers.Any(r=>r.Node==id&&canvas.ViewingSite(r.Wire)))
      inspect.Children.Add(Para("当前组内有连线，但未通过有效调用接入伤害或暴击判定。",Gold));
    foreach(var item in usage.Repeated.Where(x=>kind=="ports"?x.Port==id:x.At.Node==id&&canvas.ViewingSite(x.At.Wire))){
      bool keep=usage.Confirmed.Contains(item);
      if(kind=="ports"){
        string label=Title(Owner(doc,item.At.Node))+" › "+Title(Node(doc,item.At.Node));
        inspect.Children.Add(Btn((keep?"已确认相乘   ":"检查乘法   ")+label,()=>JumpToSite(item.At),false,item.At.Wire));
        continue;
      }
      inspect.Children.Add(Para(PortTitle(item.Port)+" 同时出现在乘法的两侧。执行这条路径时，两侧的倍率都会计入结果。",keep?Dim:Gold));
      if(item.At.Wire.Contains('/')){
        var callPath=string.Join(" › ",item.At.Wire.Split('/').Select(k=>Title(Node(doc,k))));
        var path=Para("调用路径   "+callPath,Dim);path.ToolTip=item.At.Wire;inspect.Children.Add(path);
      }
      var current=usage;
      inspect.Children.Add(Wrap(Btn(keep?"恢复提示":"保留此乘法",()=>{
        if(usage!=current)return;
        if(keep)usage.Confirmed.Remove(item);else usage.Confirmed.Add(item);
        RefreshTree();Inspector();
      },false,"只确认当前草稿中的这条提示。更改草稿后重新检查，不改变公式、版本或排轴。"),
        Btn("查看端口",()=>Go(item.Port))));
    }
  }
}
