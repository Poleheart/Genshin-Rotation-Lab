namespace Rotation;

partial class MainWin {
 // Use the same immutable row set as read_workbench_mods(section=changes).
 Window ReviewWindow(Window owner,WorkPages pages,Obj review,string foot=null){
  var d=Dialog(owner,"本批改动  /  查看差异",1050,664);
  var table=Table(("对象","Caption",166),("挂载位","SlotTitle",148),("类型","Kind",85),("字段","Property",130),("修改前","Old",0),("修改后","New",0));
  var field=InventoryView.TextArea(104,true);field.TextWrapping=TextWrapping.Wrap;
  var header=T($"本批共 {pages.Rows.Count} 处改动",Gold,16,true);
  var info=T("",Blue);
  var query=Box("",200);query.ToolTip="按节点编号、字段、名称、旧值或新值查找";
  ComboBox PickFilter(string caption,IEnumerable<string> list,double width)=>Pick(new[]{caption}.Concat(list),0,null,width);
  var keys=pages.Rows.DistinctBy(x=>x.Key).ToList();
  var targets=PickFilter("全部对象",keys.Select(x=>x.Caption),177);
  var choices=pages.Rows.Where(x=>x.Slot!="").DistinctBy(x=>x.Slot).OrderBy(x=>x.Slot).ToArray();
  var slots=PickFilter("全部挂载位",choices.Select(x=>x.SlotTitle+" · "+x.Slot),160);
  var kinds=PickFilter("全部改动",pages.Rows.Select(x=>x.Kind).Distinct().Order(),132);
  var order=Col();
  if(review["action"].Str() is "batch" or "revert"){
   int i=0;
   foreach(var row in review["steps"].AsArray()){
    string key=row["objectKey"].Str(),title=row["before"]["name"].Str();
    string[] requirements=row["requires"].AsArray().Select(x=>keys.FirstOrDefault(k=>k.Key==x.Str())?.Caption??x.Str()).ToArray();
    var chip=Btn($"{++i}  {title}  ·  {pages.Rows.Count(x=>x.Key==key)} 处",()=>targets.SelectedIndex=1+keys.FindIndex(x=>x.Key==key));
    order.Children.Add(Wrap(chip,T("v"+row["before"]["revision"]+" → "+(row["item"]==null?"移出":"v"+row["item"]["revision"]),Dim),
      T(requirements.Length==0?"":"先更新  "+string.Join("、",requirements),Blue)));
   }
  }
  void Render(){
   var matches=pages.Filter(targets.SelectedIndex<=0?"":keys[targets.SelectedIndex-1].Key,
    slots.SelectedIndex<=0?"":choices[slots.SelectedIndex-1].Slot,kinds.SelectedIndex<=0?"":kinds.SelectedItem.ToString(),query:query.Text.Trim()).ToList();
   table.ItemsSource=matches;info.Text=$"{matches.Count} / {pages.Rows.Count}";
   table.SelectedIndex=matches.Count>0?0:-1;
   if(matches.Count==0)field.Text="没有符合筛选条件的改动。";
  }
  targets.SelectionChanged+=(_,_)=>Render();slots.SelectionChanged+=(_,_)=>Render();kinds.SelectionChanged+=(_,_)=>Render();
  table.SelectionChanged+=(_,_)=>{
   if(table.SelectedItem is WorkDelta row)
    field.Text=row.Location+"  ·  "+row.Key+"\n"+row.Field+"\n修改前    "+row.Old+"\n修改后    "+row.New;
  };
  query.TextChanged+=(_,_)=>Render();
  var top=Col(Wrap(header,T("方案修订 "+review["baseRevision"],Dim),T("预览 "+review["digest"].Str()[..12],Dim)));
  if(order.Children.Count>0){var scroll=Scroll(order);scroll.MaxHeight=132;top.Children.Add(scroll);}
  top.Children.Add(Wrap(targets,slots,kinds,T("查找"),query,Btn("重置",()=>{
    query.Clear();targets.SelectedIndex=slots.SelectedIndex=kinds.SelectedIndex=0;
  }),info));
  var footer=Wrap(T(foot??"选择一行可查看完整定位。关闭后在「AI 连接」批准或放弃。",Dim),Btn("返回审阅",d.Close,true));
  d.Content=Block(Docked(Split(false,table,field,.77,108,83),top,footer),PanelBg,10);
  Render();return d;
 }
 void ShowWorkReview(WorkPages pages,Obj review)=>ReviewWindow(mcpWindow??this,pages,review).ShowDialog();
}
