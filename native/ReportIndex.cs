using System.Runtime.CompilerServices;

namespace Rotation;

// Large replays can contain tens of thousands of events. Build exactly the
// index used by frame queries while the desktop pipe is still reading the
// separate frame arrays. No WPF objects or live plan state are accessed.
static class ReportFrameIndex {
 static readonly ConditionalWeakTable<Arr,ILookup<int,int>> index=new();
 static ILookup<int,int> Build(Arr rows)=>Enumerable.Range(0,rows.Count)
   .Where(i=>rows[i] is Arr).ToLookup(i=>rows[i].At(0).I());
 internal static IEnumerable<int> Find(Arr rows,int frame)=>index.GetValue(rows,Build)[frame];
 internal static Task Prepare(Obj report,CancellationToken token){
   if(report["events"] is not Arr events||events.Count<4096)return Task.CompletedTask;
   var hits=report["hits"] as Arr;
   return Task.Run(()=>{
     index.GetValue(events,Build);
     token.ThrowIfCancellationRequested();
     if(hits!=null)index.GetValue(hits,Build);
   },token);
 }
}

partial class MainWin {
 // Report arrays are immutable after binding. Key by the actual row set: the
 // active view, a detached MCP trial and the debug history may coexist.
 readonly ConditionalWeakTable<Hit[],ILookup<int,Hit>> hitFrames=new();
 readonly ConditionalWeakTable<Item[],ILookup<int,Item>> eventFrames=new();
 readonly ConditionalWeakTable<J,DecisionIndex> trialDecisions=new();
 static IEnumerable<int> AtFrame(Arr rows,int frame)=>ReportFrameIndex.Find(rows,frame);
 IEnumerable<Hit> FrameHits(int frame)=>hitFrames.GetValue(chart.Hits,static rows=>rows.ToLookup(h=>h.Frame))[frame];
 IEnumerable<Item> FrameEvents(int frame)=>eventFrames.GetValue(events,static rows=>rows.ToLookup(e=>e.Frame))[frame];
 DecisionIndex DecisionsFor(J data,string[] names)=>ReferenceEquals(data,result)?CurrentDecisions():
   trialDecisions.GetValue(data,report=>new DecisionIndex(report,names));
}
