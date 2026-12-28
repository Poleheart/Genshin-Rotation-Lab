using System.Runtime.CompilerServices;

namespace Rotation;

partial class MainWin {
 // Report arrays are immutable after binding. Key by the actual row set: the
 // active view, a detached MCP trial and the debug history may coexist.
 readonly ConditionalWeakTable<Arr,ILookup<int,int>> rawFrames=new();
 readonly ConditionalWeakTable<Hit[],ILookup<int,Hit>> hitFrames=new();
 readonly ConditionalWeakTable<Item[],ILookup<int,Item>> eventFrames=new();
 readonly ConditionalWeakTable<J,DecisionIndex> trialDecisions=new();
 IEnumerable<int> AtFrame(Arr rows,int frame)=>rawFrames.GetValue(rows,static a=>
   Enumerable.Range(0,a.Count).Where(i=>a[i] is Arr).ToLookup(i=>a[i].At(0).I()))[frame];
 IEnumerable<Hit> FrameHits(int frame)=>hitFrames.GetValue(chart.Hits,static rows=>rows.ToLookup(h=>h.Frame))[frame];
 IEnumerable<Item> FrameEvents(int frame)=>eventFrames.GetValue(events,static rows=>rows.ToLookup(e=>e.Frame))[frame];
 DecisionIndex DecisionsFor(J data,string[] names)=>ReferenceEquals(data,result)?CurrentDecisions():
   trialDecisions.GetValue(data,report=>new DecisionIndex(report,names));
}
