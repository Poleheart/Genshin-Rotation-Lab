namespace Rotation;

partial class MainWin {
 sealed record WorkshopTemplate(string Key,string Name,string Kind,string Description);
 // Examples are optional starting points. They don't add rows to the library
 // until the user explicitly saves and registers a character.
 static readonly WorkshopTemplate[] actorTemplates=[
   new("@salon","芙宁娜","完整角色","四名召唤物、荒芒切换、气氛值、固有天赋与六层命之座。"),
   new("@full","桑多涅","完整角色","独立的战斗天赋、固有天赋与六层命之座。"),
   new("@ice","遐蝶","改编角色","战技消耗队员生命，新蕊充满后施放爆发，重击指挥死龙吐息。"),
   new("@ember","白厄","改编角色","积累火种开爆发，变身后点按战技反击，长按消耗毁伤弹射。"),
   new("@motion","动作状态","动作","战技松手或再按收尾，重击等待草露。"),
   new("@stamp","霜印","动作","战技获得两枚霜印，重击消耗一枚，上限三枚。"),
   new("@lineup","换人与强制前台","动作","连按两次战技换人，爆发限制换人，普攻接重击提前解除。"),
   new("@summon","召唤物周期","召唤物","周期触发与存续时间。"),
   new("@flame","白厄 · 境界","领域","测试白厄境界与其他境界的互斥。"),
   new("@dragon","遐蝶 · 境界","领域","测试遐蝶境界与其他境界的互斥。"),
   new("@overlap","双领域 · 双目标","领域","调整范围、授予与叠加方式。"),
   new("@sanctuary","遐蝶 · 境界减抗","领域","检查范围内的目标减抗。")
 ];
 Task<J> CreateWorkshopActor(string key)=>key switch{
   "@overlap" or "@sanctuary"=>ObjectExamples.FieldActor(key=="@sanctuary"),
   "@summon" or "@dragon" or "@flame"=>ObjectExamples.Actor(key[1..]),
   "@ice"=>IceBlueprint.Create(),"@ember"=>EmberBlueprint.Create(),
   "@lineup"=>LineupBlueprint.Create(),"@salon"=>FurinaBlueprint.Create(),
   "@full"=>SandroneBlueprint.Create(),"@motion"=>MotionExample(),"@stamp"=>ActorExample(),
   _=>ActorLibrary.Blank(key)
 };
 void ChooseActorTemplate(Window owner,bool native,Action<string> create){
   var options=native?db["people"].AsArray().Where(p=>!p["id"].Str().StartsWith("labactor"))
     .OrderBy(p=>p["name"].Str()).Select(p=>new WorkshopTemplate(p["id"].Str(),p["name"].Str(),
       db["elements"][p["el"].Str()]+"元素",db["types"][p["type"].Str()]+"   ·   "+p["id"])).ToArray():actorTemplates;
   ChooseWorkshopTemplate(owner,"角色",options,create,native);
 }
 static void ChooseWorkshopTemplate(Window owner,string subject,WorkshopTemplate[] options,Action<string> create,bool native=false){
   var d=Dialog(owner,native?"复制内置角色":"从模板新建",690,530);
   var search=Box();search.Tag=subject+"模板搜索";
   search.ToolTip=native?"搜索角色、元素、武器或编号。":"按名称、类型或机制搜索。按 Enter 使用选中的模板。";
   var table=Table(("名称","Name",180),(native?"元素":"类型","Kind",90),(native?"武器与编号":"说明","Description",0));
   table.Tag=subject+"模板列表";table.ToolTip=null;
   var help=new Style(typeof(TextBlock));
   help.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
   help.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
   help.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding("Description")));
   ((DataGridTextColumn)table.Columns[2]).ElementStyle=help;
   void Accept(){if(table.SelectedItem is WorkshopTemplate) d.DialogResult=true;}
   var ok=Btn(native?"创建副本":"使用模板",Accept,true,"基于选中项创建独立副本，保留原件。");
   var counter=T("",Dim,12);
   void Filter(){
     var key=search.Text.Trim();
     var rows=options.Where(x=>(x.Name+" "+x.Key+" "+x.Kind+" "+x.Description).Contains(key,StringComparison.OrdinalIgnoreCase)).ToList();
     table.ItemsSource=rows;
     table.SelectedItem=rows.FirstOrDefault();ok.IsEnabled=rows.Count!=0;
     if(table.SelectedItem!=null)table.ScrollIntoView(table.SelectedItem);
     counter.Text=rows.Count==0?"没有匹配结果":rows.Count+" 项";
   }
   search.TextChanged+=(_,_)=>Filter();
   table.MouseDoubleClick+=(_,e)=>{if(e.ChangedButton==MouseButton.Left&&e.OriginalSource is DependencyObject o&&ItemsControl.ContainerFromElement(table,o) is DataGridRow)Accept();};
   d.PreviewKeyDown+=(_,e)=>{
     if(e.Key==Key.Escape){e.Handled=true;d.Close();}
     else if(e.Key==Key.Enter&&(search.IsKeyboardFocusWithin||table.IsKeyboardFocusWithin)){e.Handled=true;Accept();}
   };
   d.Content=Block(Docked(table,Block(Docked(search,left:T("搜索",Dim)),Bar,4),
     Block(Docked(counter,right:Row(Btn("取消",d.Close),ok)),Bar,4)),Back,8);
   Filter();d.Loaded+=(_,_)=>search.Focus();
   if(d.ShowDialog()==true&&table.SelectedItem is WorkshopTemplate option)create(option.Key);
 }
}
