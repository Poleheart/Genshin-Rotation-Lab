namespace Rotation;

// The lesson catalog is application code. A user file, imported diagram or
// copied manual link cannot supply a command, a path or an arbitrary course.
partial class MainWin {
 internal IEnumerable<GuidePage> CourseGuidePages(){
   var lessons=LessonCatalog();
   foreach(var c in lessons){
     var p=new GuidePage("lesson/"+c.Id,c.Title,"交互教程",c.Summary,
       c.Id+" "+c.Route+" 练习 教程 制作 实操",c.Route+"  /  约 "+c.Minutes+" 分钟");
     var links=new List<string>();
     if(c.Previous!=null&&lessons.FirstOrDefault(x=>x.Id==c.Previous) is {} earlier){
       p.Add("上一课",earlier.Title);links.Add("lesson/"+earlier.Id);
     }
     if(c.Disabled!=null){yield return p.Add("暂不可用",c.Disabled,"unavailable");continue;}
     p.Add("从哪里开始","先在教程目录中选择开始或继续。练习运行在独立窗口，使用随包样例，原排轴和个人库存保持原样。");
     int number=0;
     foreach(var step in c.Steps){
       p.Add($"{++number}  {step.Title}",step.Goal,"step/"+step.Id);
       if(!string.IsNullOrEmpty(step.Manual))links.Add(step.Manual);
     }
     foreach(var next in lessons.Where(x=>x.Previous==c.Id))links.Add("lesson/"+next.Id);
     yield return p with{Related=links.Distinct(StringComparer.Ordinal).ToArray()};
   }
 }
 internal static string SuggestedCourse(string id){
   if(id.StartsWith("lesson/",StringComparison.Ordinal))return id["lesson/".Length..];
   return id switch{
     "faq/flow" or "faq/frame" or "faq/hit" or "action/skill"=>"intro",
     "faq/loop" or "cmd/editor.actions.add"=>"topic.loop",
     "faq/sakura" or "faq/wheel" or "faq/move" or "cmd/editor.battlefield"=>"topic.movement",
     "faq/bloom" or "faq/stellar" or "cmd/editor.elements"=>"topic.elements",
     "faq/slot" or "faq/mod" or "faq/source"=>"topic.buff",
     "faq/time" or "faq/field"=>"actor.hard",
     "faq/noflow" or "cmd/editor.blueprint" or "cmd/blueprint.mute"=>"topic.blueprint",
     "faq/library" or "cmd/editor.inventory" or "cmd/inventory.import"=>"topic.inventory",
     "faq/optimize" or "cmd/editor.optimizer"=>"topic.optimize",
     "cmd/editor.curves"=>"topic.curves",
     "doc/交互排轴/4" or "node/sceneMain" or "node/sceneUnit"=>"topic.probes",
     _ when id=="cmd/editor.interactive"||id.StartsWith("doc/交互排轴/")=>"topic.steer",
     _=>""
   };
 }
}
sealed partial class GuideReader {
 void LessonLink(GuidePage page){
   if(MainWin.InLesson)return;
   string id=MainWin.SuggestedCourse(page.Id);
   if(id==""||!index.ById.TryGetValue("lesson/"+id,out var lesson)||lesson.Rows.Any(r=>r.Key=="unavailable"))return;
   var link=Btn("进入交互练习",()=>session.Owner.OpenTutorials(id),true,"先查看课程目录，确认后在独立窗口练习。");
   var group=Wrap(link);
   if(page!=lesson)group.Children.Add(Btn(lesson.Title,()=>Visit(new(lesson.Id)),false,"查看课程步骤和相关条目"));
   article.Children.Add(group);
 }
}
