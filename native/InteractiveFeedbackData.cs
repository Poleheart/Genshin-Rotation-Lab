namespace Rotation;

// A reply can cover one frame or an entire seek. Keep only the useful tail
// of this session, with positions resolved at contact, never at render time.
internal sealed class InteractiveFeedback {
 internal const int Life=48,Capacity=96;
 internal enum Kind {Damage,Shield,Duck,Recoil,Heal,Hurt,Drain,Absorb,Evade}
 internal readonly record struct Strike(int Frame,Kind Type,Point At,int Actor,int Target,int Slot,int Wave,
    string Element,string Reaction,bool Crit);
 internal readonly record struct Popup(Strike Hit,double Amount,int Parts=1);
 readonly List<Popup> visible=[];
 internal IReadOnlyList<Popup> Visible=>visible;
 int last=-1;
 Point? player;

 static Point? Position(J item){
  if(item is not Obj o||o["x"]==null&&o["y"]==null)return null;
  return new Point(o["x"].D(),o["y"].D());
 }
 static string Reaction(J value)=>value.Str() switch{"" or "—" or "无" or "none"=>"",var s=>s};

 internal void Receive(J reply){
  int now=reply["frame"].I();
  if(now==last)return;
  if(now<last){visible.Clear();player=null;last=-1;}
  int since=Math.Max(now-Life+1,last+1);
  last=now;
  visible.RemoveAll(x=>now-x.Hit.Frame>=Life);
  var bodies=reply["bodies"] as Arr;
  Point? current=Position(bodies?.FirstOrDefault(b=>b["kind"].Str()=="player")?["steps"].At(0));
  if(reply["hits"]==null&&reply["heals"]==null&&reply["enemyActions"]==null){player=current??player;return;}

  // Older live builds expose the exact damage ordinal on the spatial check.
  // A respawn gets a new instance key even when it reuses the same slot.
  var checks=new Dictionary<(int frame,int instance,int ordinal),Point>();
  if(reply["attacks"] is Arr shots)foreach(var shot in shots){
   int f=shot["f"].I();
   if(f<since||f>now||shot["checks"] is not Arr rows)continue;
   foreach(var row in rows){
    if(row["state"].Str()!="hit"||Position(row) is not Point at)continue;
    if(row["kind"].Str()=="player")checks[(f,0,0)]=at;
    else checks[(f,row["key"].I(),row["hit"].I())]=at;
   }
  }
  Point? Front(int f){
   if(checks.TryGetValue((f,0,0),out var pos))return pos;
   if(reply["trail"] is Arr trail){
    int lo=0,hi=trail.Count;
    while(lo<hi){int mid=(lo+hi)/2;if(trail[mid]["f"].I()<=f)lo=mid+1;else hi=mid;}
    if(lo>0&&Position(trail[lo-1]) is Point p)return p;
   }
   return f==now?current??player:player??current;
  }

  var pending=new Dictionary<Strike,Popup>();
  void Push(Strike h,double amount){
   if(amount<0||!double.IsFinite(amount)||amount==0&&h.Type!=Kind.Evade&&h.Reaction=="")return;
   // Only simultaneous parts of the very same kind, actor and target add up.
   if(pending.TryGetValue(h,out var prior))pending[h]=new(h,prior.Amount+amount,prior.Parts+1);
   else pending[h]=new(h,amount);
  }
  if(reply["hits"] is Arr hits)foreach(var h in hits){
   int f=h.At(0).I(),target=h.At(5).I();
   if(f<since||f>now||target<=0)continue;
   var meta=h.At(8) as Obj;
   var kind=meta?["kind"].Str() switch {"shield"=>Kind.Shield,"duck"=>Kind.Duck,"feedback"=>Kind.Recoil,_=>Kind.Damage};
   Point? pos=Position(meta);
   if(pos==null&&checks.TryGetValue((f,target,h.At(7).I()),out var actual))pos=actual;
   if(pos==null&&bodies!=null){
    var body=bodies.FirstOrDefault(b=>b["kind"].Str()=="enemy"&&
       (b["instance"]!=null?b["instance"].I()==target:b["id"].Str()=="t"+target));
    pos=Position(body?["steps"].At(0));
   }
   if(pos==null)continue;
   double effective=h.At(6).D();
   Push(new(f,kind,pos.Value,h.At(1).I(),target,meta?["slot"].I()??0,meta?["wave"].I()??0,
    h.At(3).Str(),Reaction(meta?["reaction"]),h.At(4).Yes()),meta?["display"].D(effective)??effective);
  }
  if(reply["heals"] is Arr heals)foreach(var h in heals){
   int f=h["frame"].I();
   if(f<since||f>now||h["amount"].D()<=0||(Position(h)??Front(f)) is not Point at)continue;
   Push(new(f,Kind.Heal,at,h["actor"].I(),0,0,0,"","",false),h["amount"].D());
  }
  if(reply["enemyActions"] is Arr events)foreach(var move in events){
   int f=move["frame"].I();
   if(f<since||f>now)continue;
   double lost=move["lost"].D(),shield=move["absorbed"].D();
   string state=move["state"].Str();
   if(lost<=0&&shield<=0&&state!="规避"||Front(f) is not Point at)continue;
   var h=new Strike(f,Kind.Hurt,at,move["actor"].I(),0,0,0,move["element"].Str(),"",false);
   string reaction=Reaction(move["contact"]?["name"]);
   if(shield>0)Push(h with{Type=Kind.Absorb,Reaction=lost>0?"":reaction},shield);
   if(lost>0)Push(h with{Type=state=="生命流失"?Kind.Drain:Kind.Hurt,Reaction=reaction},lost);
   if(state=="规避")Push(h with{Type=Kind.Evade},0);
  }
  visible.AddRange(pending.Values.OrderBy(x=>x.Hit.Frame));
  if(visible.Count>Capacity)visible.RemoveRange(0,visible.Count-Capacity);
  player=current??player;
 }
}
