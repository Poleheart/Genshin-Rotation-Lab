namespace Rotation;

partial class MainWin {
 void DrawEnemySection(StackPanel col,J p){
   var monster=p["monster"];
   var custom=p["enemyBlueprint"]?["program"];
   bool encounter=custom?["scene"]!=null;
   bool preview=SceneGraph.Known(p);
   var overlay=EnemyLibrary.OverlayOf(p);
   string title=monster==null?"训练目标":db["monsters"][monster["id"].I()]["name"].Str();
   int count=p["targets"].I();
   string stats=monster==null?"无限生命"+(count>1?"   × "+count:""):
     ModeName(monster["difficulty"].Str())+"   "+F(monster["hp"].D());
   if(custom!=null){
     title=custom["name"].Str()+" · 蓝图";
     stats=(encounter?"主目标 ":"生命值 ")+F(custom["hp"].D())+
       (encounter?"　·　"+count+" 个对象":count>1?"   × "+count:"");
   }
   Button settings=null;
   void Open(){
     var menu=Col();
     void Entry(string key,string label,string hint,Action act,bool caution=false){
       var b=MenuAction(label,()=>{
         HideWorkspacePopup();
         if(plan==p&&FinishWorkspaceInput())act();
       },caution:caution);
       b.ToolTip=hint;b.Tag="enemy."+key;
       ToolTipService.SetPlacement(b,PlacementMode.Right);
       menu.Children.Add(b);
     }
     Entry("environment","环境设置…","调整目标等级、抗性、距离和受击等参数。",EnvironmentEditor);
     if(monster==null&&!encounter)
       Entry("aura","木桩附着…","直接定位到木桩元素附着，设置元素、附着量和是否持续。",()=>EnvironmentDialog(true).ShowDialog());
     Entry("encounter",preview?"预览多目标版本…":"遭遇设置…","检查对象、护盾和交互方式，预览多目标遭遇。",OpenEncounter);
     menu.Children.Add(MenuSeparator());
     Entry("workshop","怪物工坊",EditorHelp("enemy"),OpenEnemyEditor);
     if(custom!=null||overlay!=null){
       menu.Children.Add(MenuSeparator());
       Entry("restore",overlay==null?"切回原敌人":"移除行动方案","恢复使用这份蓝图前的目标设置，保留工坊里的蓝图。",
         ()=>{EnemyLibrary.Restore(plan);EnemyChanged();},true);
     }
     ShowWorkspacePopup(settings,ScrollCommands(menu));
   }
   settings=QuietAction("设置 ▾",Open,"修改战斗环境、设置遭遇或打开怪物工坊。",true);
   settings.Tag="enemy.settings";settings.Padding=M(5,2);
   var head=TeamHeading("敌人与环境",settings);
   var target=TeamChoice(title,Blue,stats,"Lv."+p["enemy"],Enemies,
     title+"　·　Lv."+p["enemy"]+"\n"+stats+"\n点击更换训练目标、怪物或挑战难度。");
   target.Tag="enemy.target";
   var current=BehaviorModes.Single(m=>m.Key==BehaviorMode(p));
   var behavior=QuietAction("",OpenEnemyBehavior,current.Label+"　·　"+current.Description+"\n点击切换行动模式、调整受击强度或查看招式。");
   var mode=T(BehaviorTitle(p),current.Key=="legacy"?White:Blue,12,true);
   mode.TextAlignment=TextAlignment.Right;mode.TextTrimming=TextTrimming.CharacterEllipsis;
   var label=T("敌人行动",Dim,12);
   var line=Docked(mode,left:label,right:ToolGlyph("\uE76C",Dim,10));
   line.Background=Brushes.Transparent;
   behavior.Content=line;behavior.Tag="behavior.open";behavior.Margin=M(6,1);
   behavior.SetResourceReference(StyleProperty,"WorkbenchEntry");
   behavior.Background=B("#292D32");behavior.Padding=M(8,4);
   behavior.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   behavior.HorizontalAlignment=HorizontalAlignment.Stretch;
   System.Windows.Automation.AutomationProperties.SetName(behavior,"敌人行动　"+BehaviorTitle(p));
   behavior.SizeChanged+=(_,e)=>{
     if(!e.WidthChanged)return;
     double width=e.NewSize.Width/Math.Max(1,PreferenceTheme.FontRatio);
     label.Text=width<194?"行动":"敌人行动";
     label.Visibility=width<142?Visibility.Collapsed:Visibility.Visible;
   };
   foreach(var b in new[]{settings,target,behavior}){
     ToolTipService.SetPlacement(b,PlacementMode.Right);
     ToolTipService.SetHorizontalOffset(b,7);
   }
   col.Children.Add(head);
   col.Children.Add(target);
   col.Children.Add(behavior);
 }
}
