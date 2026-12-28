namespace Rotation;

// Load the common UTF-8 case directly, without creating a UTF-16 string
// for every source graph. Preserve BOM-marked UTF-16 and UTF-32 archives
// which could also be opened through File.ReadAllText.
static class ModJson {
 internal static string Legacy(FileStream input){
   int first=input.ReadByte();input.Position=0;
   if(first is not (0 or 0xFF or 0xFE))return null;
   using var reader=new StreamReader(input,Encoding.UTF8,true,leaveOpen:true);
   return reader.ReadToEnd();
 }
 internal static J Tree(string path,bool unique=false){
   using var input=File.OpenRead(path);
   var options=new JsonDocumentOptions{AllowDuplicateProperties=!unique};
   return Legacy(input) is string text?J.Parse(text,documentOptions:options):J.Parse(input,documentOptions:options);
 }
 internal static T Read<T>(string path,JsonSerializerOptions options){
   using var input=File.OpenRead(path);
   return Legacy(input) is string text?JsonSerializer.Deserialize<T>(text,options):JsonSerializer.Deserialize<T>(input,options);
 }
}
