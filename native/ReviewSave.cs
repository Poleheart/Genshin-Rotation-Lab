namespace Rotation;

partial class MainWin {
 static string SaveReview(Window owner,string name,Func<bool> fresh,Func<string> render,Func<string> named=null){
  const string outdated="结果已变化，请重新核对后再导出。";
  if(!fresh())return outdated;
  var picker=new Microsoft.Win32.SaveFileDialog{
   Title=named==null?"保存离线复盘 · 仅含编号与模拟读数":"保存结果对照 · 文件类型可选保留名称",FileName=name+".html",DefaultExt=".html",
   OverwritePrompt=true,AddExtension=true,FilterIndex=1,Filter=named==null?"离线复盘页面|*.html":
    "匿名复盘（可分享）|*.html|保留角色和技能名（含自定义名称）|*.html"
  };
  try{
   if(picker.ShowDialog(owner)!=true)return null;
   if(!fresh())return outdated;
   if(!Path.GetExtension(picker.FileName).Equals(".html",StringComparison.OrdinalIgnoreCase))return "请保存为 .html 文件。";
   var html=named!=null&&picker.FilterIndex==2?named():render();
   if(!fresh())return outdated;
   Atomic(picker.FileName,html);
   return "已保存 "+Path.GetFileName(picker.FileName)+"。可离线阅读。";
  }catch(Exception ex)when(ex is not OutOfMemoryException){
   return ex is InvalidDataException?ex.Message:"未能保存报告。请检查文件是否被占用，或选择其他文件夹。";
  }
 }
}
