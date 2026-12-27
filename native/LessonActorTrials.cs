namespace Rotation;
using Lab=MainWin.LessonLab;

// Validate the character with real members and normal engine requests.
// Never substitute a projected damage value for an engine result.
sealed partial class FrostTrials(Lab lab){
  internal const int Seed=90317;
  internal static J Step(string key,int count=1,int actor=0,string parameters="")=>
      new Obj{["key"]=key,["who"]=actor,["times"]=count,["params"]=parameters,["zone"]=1};
  internal static J Plan(J catalog,J member,params J[] actions){
    var p=catalog["presets"][3].Copy();
    var hero=member.Copy();
    hero["weapon"]="apprenticesnotes";hero["wl"]=1;hero["wcap"]=20;
    hero["talents"]=new Arr(1,1,1);hero["cons"]=0;hero["energy"]=60;
    p["team"]=new Arr(hero);p["title"]="霜印 · 实操对照";
    p["duration"]=7;p["iterations"]=1;p["cycles"]=1;p["hitlag"]=false;p["ignore"]=false;
    p["simulateDisplacement"]=true;p["fixedSeed"]=Seed;p["custom"]=false;p["script"]="";p["particles"]=0;p["hurt"]=0;
    p["targets"]=1;p["distance"]=3;p["radius"]=1;
    p["steps"]=new Arr(actions.Select(x=>x.Copy()).ToArray());
    return p;
  }
  internal J TestPlan(J member,params J[] actions)=>Plan(lab.Catalog,member,actions);
  internal Task<J> Run(J plan,CancellationToken ct)=>lab.SimulateAsync(plan,ct);
  internal static Arr Hits(J result)=>result["hits"].AsArray();
  internal static J Unit(J result,int frame,int who=0)=>result["frames"][frame][7][who];
  internal static double Value(J result,int frame,string key,int who=0)=>Unit(result,frame,who)[15]?["资源 · "+key].D()??0;
  internal static int Seal(J result,int frame,int who=0)=>(int)Value(result,frame,FrostGraphs.SealName,who);
}
