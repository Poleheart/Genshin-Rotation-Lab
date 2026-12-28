namespace Rotation;

// Run paired single samples. Both sides get the exact same seed sequence.
// Store summaries and first differences instead of retaining full frame arrays.
sealed record ComparisonRun(long Seed,double DPS,double Total,int Hits,int Reactions,double Pickups,double Wait,Dictionary<string,int> ReactionTypes);
sealed record ComparisonPoint(int Frame,string Topic,string Prior,string Next){
 public string Label=>Frame<0?"一致":"F"+Frame+"  "+Topic+"   "+Prior+" → "+Next;
}
sealed record ComparisonPair(ComparisonRun Before,ComparisonRun After,ComparisonPoint First,ComparisonPoint Hit,ComparisonPoint Pickup);
sealed record PairedComparison(string Label,string BeforeId,string AfterId,List<ComparisonPair> Runs){
 public double Old=>Runs.Average(x=>x.Before.DPS);
 public double New=>Runs.Average(x=>x.After.DPS);
 public string Delta=>Old<=0?F(New-Old,1):((New/Old-1)*100).ToString("+0.00;-0.00;0.00",CultureInfo.InvariantCulture)+"%";
 public ComparisonPoint Earliest=>Runs.Select(x=>x.First).OrderBy(x=>x.Frame<0?int.MaxValue:x.Frame).First();
 public string Summary=>Label+"   ·   "+F(Old,1)+" → "+F(New,1)+" DPS   "+Delta;
 public IEnumerable<string> Lines(){
  yield return Summary;
  yield return "输入摘要   "+BeforeId[..10]+" → "+AfterId[..10];
  yield return "首个差异   "+Earliest.Label;
  string Range(IEnumerable<double> values)=>F(values.Min(),1)+" ～ "+F(values.Max(),1);
  if(Runs.Count>1)yield return "DPS 范围   "+Range(Runs.Select(x=>x.Before.DPS))+" → "+Range(Runs.Select(x=>x.After.DPS));
  foreach(var row in Runs){
   var a=row.Before;var b=row.After;
   yield return $"种子 {a.Seed}    DPS {F(a.DPS,1)} → {F(b.DPS,1)}    命中 {a.Hits} → {b.Hits}";
   yield return "   拾取 "+F(a.Pickups,1)+" → "+F(b.Pickups,1)+" 颗    等待 "+F(a.Wait,2)+" → "+F(b.Wait,2)+" 秒";
   var rx=a.ReactionTypes.Keys.Union(b.ReactionTypes.Keys).Select(k=>k+" "+a.ReactionTypes.GetValueOrDefault(k)+" → "+b.ReactionTypes.GetValueOrDefault(k));
   yield return "   反应伤害记录   "+(rx.Any()?string.Join("、",rx):"无");
   yield return "   逐击   "+row.Hit.Label;
   if(row.Pickup.Frame>=0)yield return "   拾取   "+row.Pickup.Label;
  }
 }
}
static class PairedTrials {
 internal const int MaxSamples=16;
 static ComparisonRun Stats(long seed,J result){
  var hits=result["hits"].AsArray();
  var reactions=hits.Select(h=>h[4].Str()).Where(x=>x is not ("" or "—" or "-")).GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
  return new(seed,result["dps"].D(),result["total"].D(),hits.Count,reactions.Values.Sum(),
   (result["pickups"] as Arr??[]).Sum(r=>r[4].D()),result["energy"].AsArray().Sum(x=>x.AsArray().Skip(3).Sum(t=>t.D())),reactions);
 }
 internal static ComparisonPair Compare(long seed,J a,J b){
  static string Hit(J x)=>x==null?"无":$"F{x[0]} 队员{x[1].I()+1} {x[2]} #{x[6]} {x[3]} {x[4]} {(x[5].Yes()?"暴击":"")} {F(x[7].D(),2)}";
  static string Pickup(J x)=>x==null?"无":$"F{x[0]} {x[2]} × {x[4]}";
  static string Bar(J x)=>x==null?"无":$"F{x[0]}～{x[1]} 队员{x[2].I()+1} {x[3]}";
  var same=new ComparisonPoint(-1,"","","");
  ComparisonPoint Sequence(string key,string title,int fields,Func<J,string> display){
   var x=a[key] as Arr??[];var y=b[key] as Arr??[];
   for(int i=0;i<Math.Max(x.Count,y.Count);i++){
    var one=x.At(i);var two=y.At(i);
    if(one!=null&&two!=null&&Enumerable.Range(0,fields).All(j=>J.DeepEquals(one.At(j),two.At(j))))continue;
    int frame=Math.Min(one.At(0).I(int.MaxValue),two.At(0).I(int.MaxValue));
    if(key=="bars"&&one!=null&&two!=null&&one[0].I()==two[0].I()&&one[2].I()==two[2].I()&&one[3].Str()==two[3].Str())
     frame=Math.Min(one[1].I(),two[1].I());
    return new(frame,title,display(one),display(two));
   }
   return same;
  }
  var hit=Sequence("hits","命中",8,Hit);
  var pickup=Sequence("pickups","微粒拾取",5,Pickup);
  var bar=Sequence("bars","动作",5,Bar);
  var first=new[]{bar,hit,pickup}.Where(x=>x.Frame>=0).MinBy(x=>x.Frame)??same;
  var left=a["frames"].AsArray();var right=b["frames"].AsArray();
  var keys=new[]{"前台","动作","动作帧","体力","换人冷却","当帧伤害","累计伤害","角色状态","敌人状态与附着","护盾","星烁","位移"};
  static string Value(J v){
   string s=v.Str();return s.Length>52?s[..49]+"…":s;
  }
  static (string oldValue,string newValue) Explain(J x,J y){
   if(x is Arr xa&&y is Arr ya){
    for(int i=0;i<Math.Max(xa.Count,ya.Count);i++)if(!J.DeepEquals(xa.At(i),ya.At(i))){
     var (from,to)=Explain(xa.At(i),ya.At(i));return ($"[{i}] "+from,$"[{i}] "+to);
    }
   }
   return(Value(x),Value(y));
  }
  var modifierPairs=new Dictionary<(int,int),bool>();
  bool SameMods(J row,J other){
   int i=row.At(14).I(-1),j=other.At(14).I(-1);
   if(!modifierPairs.TryGetValue((i,j),out bool equal)){
    static IEnumerable<string> Names(J r,int k)=>k<0?[]:(r["mods"].At(k) as Arr??[]).Select(x=>x.ToJsonString()).Order(StringComparer.Ordinal);
    equal=Names(a,i).SequenceEqual(Names(b,j));modifierPairs[(i,j)]=equal;
   }
   return equal;
  }
  for(int f=0;f<Math.Min(left.Count,right.Count)&&(first.Frame<0||f<first.Frame);f++){
   int owner=-1;
   if(left[f].At(7) is Arr oldParty&&right[f].At(7) is Arr newParty)
    owner=Enumerable.Range(0,Math.Min(oldParty.Count,newParty.Count)).FirstOrDefault(i=>!SameMods(oldParty[i],newParty[i]),-1);
   if(owner<0&&J.DeepEquals(left[f],right[f]))continue;
   for(int j=0;j<keys.Length;j++){
    var prev=left[f].At(j);var next=right[f].At(j);
    if((j!=7||owner<0)&&J.DeepEquals(prev,next))continue;
    if(j==7&&prev is Arr pp&&next is Arr np){
     if(owner>=0){
      string Describe(J r,J p)=>Value(r["mods"].At(p.At(14).I()));
      first=new(f,"队员 "+(owner+1)+" · 状态",Describe(a,pp[owner]),Describe(b,np[owner]));break;
     }
     var person=Enumerable.Range(0,Math.Min(pp.Count,np.Count)).FirstOrDefault(i=>!Enumerable.Range(0,16).All(n=>n==14||J.DeepEquals(pp[i].At(n),np[i].At(n))),-1);
     if(person>=0){
      var pa=pp[person];var pb=np[person];
      string[] labels=["生命值","生命值上限","元素能量","能量上限","战技冷却","爆发冷却","战技次数","生命之契","攻击力","防御力","元素精通","充能效率","暴击率","暴击伤害","状态","特殊资源"];
      for(int n=0;n<labels.Length;n++)if(n!=14&&!J.DeepEquals(pa.At(n),pb.At(n))){
       var v=Explain(pa.At(n),pb.At(n));first=new(f,"队员 "+(person+1)+" · "+labels[n],v.oldValue,v.newValue);break;
      }
      if(first.Frame==f)break;
     }else if(pp.Count==np.Count)continue;
    }
    if(j==8&&prev is Arr oldTargets&&next is Arr newTargets){
     int t=Enumerable.Range(0,Math.Min(oldTargets.Count,newTargets.Count)).FirstOrDefault(i=>!J.DeepEquals(oldTargets[i],newTargets[i]),-1);
     if(t>=0){
      var t1=oldTargets[t];var t2=newTargets[t];
      string[] props=["编号","元素附着","生命值","护盾量","阶段","阶段剩余帧","免疫","状态","蓄积","类别","名称","存活","生命值上限","横坐标","纵坐标","所属","吸收量","累计损失","机制数据"];
      int index=Enumerable.Range(0,props.Length).FirstOrDefault(i=>!J.DeepEquals(t1.At(i),t2.At(i)),-1);
      if(index>=0){first=new(f,"目标 #"+t1[0]+" · "+props[index],Value(t1.At(index)),Value(t2.At(index)));break;}
     }
    }
    var change=Explain(prev,next);first=new(f,keys[j],change.oldValue,change.newValue);break;
   }
  }
  if(first.Frame<0&&left.Count!=right.Count)first=new(Math.Min(left.Count,right.Count),"总帧数",left.Count.ToString(),right.Count.ToString());
  return new(Stats(seed,a),Stats(seed,b),first,hit,pickup);
 }
 internal static async Task<PairedComparison> Run(string name,J before,J after,int count,long seed,CancellationToken token,Action<int> progress=null,string temp=null,Action<J,J> inspectFirst=null){
  if(count is <1 or >MaxSamples||seed<=0||seed>uint.MaxValue)throw new InvalidDataException("复测轮数为 1 至 16，种子为正整数。");
  if(before["custom"].Yes()||after["custom"].Yes())throw new InvalidDataException("成对复测仅接受结构化排轴。");
  var a=before.Copy();var b=after.Copy();
  a["iterations"]=1;b["iterations"]=1;a["fixedSeed"]=seed;b["fixedSeed"]=seed;
  var result=new PairedComparison(name,ReleaseCodec.Digest(a),ReleaseCodec.Digest(b),[]);
  foreach(var p in new[]{a,b})await Bridge("check",p,null,token,temp);
  for(int i=0;i<count;i++){
   var s=(seed-1+i)%uint.MaxValue+1;
   a["fixedSeed"]=s;b["fixedSeed"]=s;
   token.ThrowIfCancellationRequested();
   var left=await Bridge("run",a,null,token,temp,160_000_000);
   progress?.Invoke(2*i+1);
   var right=await Bridge("run",b,null,token,temp,160_000_000);
   token.ThrowIfCancellationRequested();
   if(i==0)inspectFirst?.Invoke(left,right);
   result.Runs.Add(Compare(s,left,right));
   progress?.Invoke(2*i+2);
  }
  return result;
 }
}
