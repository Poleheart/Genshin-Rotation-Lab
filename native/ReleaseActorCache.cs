using System.Security.Cryptography;
namespace Rotation;

// Local to one volume preview. Only the output returned by the local actor
// compiler is cached. Supplied package runtimes are never a cache source.
sealed class ReleaseActorCache {
 readonly J environment;
 readonly Dictionary<string,byte[]> compiled=new(StringComparer.Ordinal);
 bool consumed;
 internal int Hits{get;private set;}
 internal ReleaseActorCache(J environment)=>this.environment=environment.Copy();
 static string Fingerprint(J data)=>Convert.ToHexString(SHA256.HashData(
    JsonSerializer.SerializeToUtf8Bytes(data,ReleaseVolume.Compact)));
 internal async Task<J> Compile(J package){
   var key=Fingerprint(package);
   var member=await ActorLibrary.Compile(package);
   // Store a private representation. Further editing the preview or the
   // reloaded actor must not mutate another view of the same character.
   compiled[key]=JsonSerializer.SerializeToUtf8Bytes(member,ReleaseVolume.Compact);
   return member;
 }
 internal bool BeginRefresh(){
   if(consumed||compiled.Count==0)return false;
   consumed=true;
   // The cache is optional. If a program file was replaced or cannot be
   // read, fall back to normal per-actor compilation and its diagnostics.
   try{
     if(J.DeepEquals(environment,ReleaseCodec.EnvironmentId()))return true;
   }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ }
   compiled.Clear();
   return false;
 }
 internal J Take(J current){
   if(!consumed||compiled.Count==0||!compiled.Remove(Fingerprint(current),out var data))return null;
   Hits++;
   return J.Parse(data);
 }
}
