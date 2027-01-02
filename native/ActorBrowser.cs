namespace Rotation;

partial class MainWin {
 sealed record ActorRow(J Package,string Element,string Weapon,string Prototype,int Slot,int PartyRevision){
   J Source=>Package["actor"];
   public string Name=>Source["name"].Str();
   public string Id=>Source["id"].Str();
   public bool Enabled=>Package["enabled"].Yes();
   public int Revision=>Source["revision"].I();
   public string DisplayName=>"• "+Name;
   public string Hint=>Name+"   ·   "+Id;
   public Brush NameBrush=>B(Palette.GetValueOrDefault(Source["el"].Str(),White));
   public Brush StateBrush=>B(Enabled?Green:Dim);
   public string Stars=>Source["stars"]+"★";
   public string Version=>"v"+Revision;
   public string State=>Enabled?"已启用":"已停用";
   public string Position=>Slot<0?"—":$"{Slot+1} 号位   v{PartyRevision}";
 }
 FrameworkElement ActorBrowserPane(Window d,Action close=null){
   var pane=new Border{Background=B(Back),Padding=new Thickness(6)};
   var list=Table(("角色","DisplayName",0),("星级","Stars",57),("元素","Element",61),("武器","Weapon",81),
     ("原型","Prototype",120),("修订","Version",66),("状态","State",80),("队伍","Position",116));
   list.Columns[2].MinWidth=55;list.Columns[5].MinWidth=55;list.Columns[6].MinWidth=66;
   list.Tag="工坊角色";LibraryCell(list,0,"NameBrush","Hint");LibraryCell(list,6,"StateBrush","State");
   var party=new UniformGrid{Tag="工坊队伍"};
   var status=T("",Dim,12);var summary=T("",Dim,12);
   var search=Box();search.Tag="工坊搜索";search.ToolTip="搜索角色名、编号、元素、武器或原型";
   var state=Pick(["全部状态","已启用","已停用"],0,null,110);state.Tag="工坊状态";
   state.ToolTip="按本机启用状态筛选。停用的角色仍可编辑，启用后才能加入队伍。";
   ActorRow Selected()=>list.SelectedItem as ActorRow;
   bool HasSelection()=>Selected()!=null;
   void Tell(string text,bool bad=false){status.Text=text;status.ToolTip=text;status.Foreground=B(bad?Gold:Dim);}
   void Edit(J pkg){
     var id=pkg["actor"]["id"].Str();
     EditActor(d,pkg,()=>Refresh(id));
   }
   async void Start(string key){
     try{
       var pkg=await CreateWorkshopActor(key);
       if(pane.IsVisible)Edit(StrikePackages.Template(pkg));
     }catch(Exception ex){Tell(ex.Message,true);}
   }
   void EditCurrent(){
     if(Selected() is {} row)Edit(actors.Draft(row.Package)??row.Package.Copy());
   }
   void Duplicate(){
     if(Selected() is {} row)Edit(ActorLibrary.Duplicate(row.Package));
   }
   void Toggle(){
     if(Selected() is not {} row)return;
     try{
       actors.Toggle(row.Package);Refresh();RefreshMods();
       Tell((row.Enabled?"已停用":"已启用")+row.Name+"，已保存的排轴不变。");
     }catch(Exception e){Tell(e.Message,true);}
   }
   async void Read(){
     try{await actors.Read();Refresh();RefreshMods();}
     catch(Exception e){Tell(e.Message,true);}
   }
   void Trial(){
     if(Selected() is not {Enabled:true} row)return;
     if(busy){Tell("请等当前模拟结束后再试排。",true);return;}
     var next=SingleActorPlan(ReleaseInputs.NewMember(actors.Members[row.Id].Copy()));
     close?.Invoke();Use(next);
     if(close==null)OpenEditorWorkspace("动作编辑器");
   }
   async void Import(){
     var dialog=new Microsoft.Win32.OpenFileDialog{Filter="角色包|*.json"};
     if(dialog.ShowDialog(d)!=true)return;
     try{
       var input=J.Parse(File.ReadAllText(dialog.FileName));
       var pkg=await actors.Save(input,true);
       string id=pkg["actor"]["id"].Str();
       Refresh(id);RefreshMods();Tell(input["actor"]["id"].Str()==id?"已导入 "+pkg["actor"]["name"]:"编号已存在，已另存为独立副本。");
     }catch(Exception e){Tell(e.Message,true);}
   }
   async void Export(){
     if(Selected() is not {} row)return;
     try{
       var save=new Microsoft.Win32.SaveFileDialog{Filter="角色包|*.json",FileName="角色-"+row.Id[^8..]+".json"};
       if(save.ShowDialog(d)!=true)return;
       var portable=await ActorLibrary.Portable(row.Package);
       Atomic(save.FileName,portable.ToJsonString(Pretty));Tell("已导出 "+row.Name+" 的角色包。");
     }catch(Exception e){Tell(e.Message,true);}
   }
   var toolbar=Row();
   Button add=null;
   var emptyTitle=T("",White,16,true);
   emptyTitle.HorizontalAlignment=HorizontalAlignment.Center;
   var create=Row();
   var empty=Col(emptyTitle,create);
   bool filtering=false;
   add=Btn("加入队伍",UseActor,true);
   toolbar.Children.Add(Btn("编辑",EditCurrent,false,"编辑选中的角色和技能，有草稿时继续上次的修改。"));toolbar.Children.Add(add);
   ToolTipService.SetShowOnDisabled(add,true);
   create.Children.Add(Btn("新建角色",()=>Start(""),true,LibraryItemHelp("新建角色")));
   create.Children.Add(Btn("导入角色包",Import,false,LibraryItemHelp("导入角色包")));
   var menus=LibraryMenus("actors",
     ("文件",[new("导入角色包",Import),new("导出角色包",Export,"导出所选角色、蓝图与技能快照",HasSelection),null,new("刷新",Read)]),
     ("新建",[new("新建角色",()=>Start("")),new("复制内置角色",()=>ChooseActorTemplate(d,true,Start)),
       null,new("从模板新建",()=>ChooseActorTemplate(d,false,Start),"挑选完整角色或单项机制")]),
     ("角色",[new("复制为新角色",Duplicate,null,HasSelection),
       new("单人试排",Trial,"切换到独立的测试方案并运行，可撤销回到原排轴",()=>Selected() is {Enabled:true}),
       null,new("停用角色",Toggle,"不影响历史排轴",HasSelection,()=>Selected() is {Enabled:false}?"启用角色":"停用角色")]));
   empty.VerticalAlignment=VerticalAlignment.Center;empty.HorizontalAlignment=HorizontalAlignment.Center;
   var grid=new Grid();grid.Children.Add(list);grid.Children.Add(empty);
   RoleDrag CurrentRole(){
     if(Selected() is not {Enabled:true} row){Tell("请先启用角色。",true);return null;}
     return LibraryRole(row.Id,row.Name,row.Revision,()=>list.IsLoaded&&ReferenceEquals(row,Selected()),s=>Tell(s));
   }
   async void UseActor(){
     if(Selected() is not {Enabled:true} row||CurrentRole() is not {} role)return;
     async Task Assign(int slot){
       if(busy){Tell("模拟进行中，请稍后再调整队伍。",true);return;}
       if(role.Blocked(slot) is {} why){Tell(why,true);return;}
       try{await role.Apply(slot);}catch(Exception e){Tell(e.Message,true);}
     }
     if(row.Slot>=0||Team.Count<4){await Assign(row.Slot>=0?row.Slot:Team.Count);return;}
     var slots=Col();
     for(int i=0;i<Team.Count;i++){
       int slot=i;
       var why=role.Blocked(slot);
       var entry=MenuAction($"{i+1}   {Name(Id(i))}",async()=>{HideWorkspacePopup();await Assign(slot);},why==null);
       if(why!=null){entry.ToolTip=why;ToolTipService.SetShowOnDisabled(entry,true);}
       slots.Children.Add(entry);
     }
     ShowWorkspacePopup(add,slots);
   }
   void ShowSelection(){
     var row=Selected();
     Display(toolbar,row!=null);
     Display(add,row is {Enabled:true});
     if(row==null){Tell("");return;}
     add.Content=row.Slot>=0?(row.PartyRevision<row.Revision?"更新队内版本":"已在队伍"):
       Team.Count<4?"加入队伍":"替换队员 ▾";
     add.IsEnabled=row.Slot<0||row.PartyRevision<row.Revision;
     add.ToolTip=row.Slot>=0?(add.IsEnabled?"把队内角色更新到所选修订并保留配装。":"当前队伍已包含这个角色版本。"):
       Team.Count<4?"把角色加到下一个空位，也可拖到下方的队伍栏。":"选择要替换的队员，也可拖到对应位置。";
     Tell(!row.Enabled?"该角色已停用，可在「角色」菜单启用。":
       row.Slot>=0&&row.PartyRevision<row.Revision?"队内使用旧版，更新时保留配装。":"双击编辑，拖到队伍位置加入或替换。");
   }
   void Filter(string select=null){
     if(filtering)return;
     filtering=true;
     try{
       if(select!=null){state.SelectedIndex=0;search.Clear();}
       string id=select??Selected()?.Id;
       var words=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
       var rows=new List<ActorRow>();
       var team=Team.Select(m=>m["id"].Str()).ToList();
       foreach(var (key,pkg) in actors.Packages){
         if(state.SelectedIndex>0&&pkg["enabled"].Yes()!=(state.SelectedIndex==1))continue;
         var a=pkg["actor"];string parent=a["base"].Str();
         int slot=team.IndexOf(key);
         var row=new ActorRow(pkg,db["elements"][a["el"].Str()].Str(),db["types"][a["type"].Str()].Str(),
           parent==""?"独立角色":Name(parent),slot,slot<0?0:Team[slot]["avatar"]?["revision"].I()??0);
         var text=row.Hint+" "+row.Element+" "+row.Weapon+" "+row.Prototype;
         if(words.All(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase)))rows.Add(row);
       }
       rows=rows.OrderByDescending(r=>r.Enabled).ThenBy(r=>r.Name).ToList();
       list.ItemsSource=rows;
       list.SelectedItem=rows.Find(r=>r.Id==id)??rows.FirstOrDefault();
       if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
       bool none=actors.Packages.Count==0;
       summary.Text=rows.Count+" 位角色";
       Display(empty,rows.Count==0);Display(create,none);
       emptyTitle.Text=none?"还没有自定义角色":"没有匹配的角色";
       Display(party,rows.Any(r=>r.Enabled));
     }finally{filtering=false;}
     ShowSelection();
   }
   void Roster(){
     FillTeamStrip(party);Filter();
   }
   void Refresh(string select=null){
     RefreshActors();FillTeamStrip(party);Filter(select);
     if(actors.Errors.Any())Tell(string.Join("\n",actors.Errors),true);
   }
   list.SelectionChanged+=(_,_)=>{if(!filtering)ShowSelection();};
   list.SizeChanged+=(_,e)=>{
     double width=UiUnits(e.NewSize.Width);
     list.Columns[4].Visibility=width>=710?Visibility.Visible:Visibility.Collapsed;
     list.Columns[3].Visibility=width>=588?Visibility.Visible:Visibility.Collapsed;
     list.Columns[1].Visibility=width>=505?Visibility.Visible:Visibility.Collapsed;
     list.Columns[7].Visibility=width>=448?Visibility.Visible:Visibility.Collapsed;
     list.Columns[5].Visibility=width>=346?Visibility.Visible:Visibility.Collapsed;
     list.Columns[2].Visibility=width>=271?Visibility.Visible:Visibility.Collapsed;
   };
   list.MouseDoubleClick+=(_,e)=>{
     if(e.ChangedButton==MouseButton.Left&&e.OriginalSource is DependencyObject o&&ItemsControl.ContainerFromElement(list,o) is DataGridRow)EditCurrent();
   };
   list.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;EditCurrent();}};
   DragSource(list,CurrentRole);
   state.SelectionChanged+=(_,_)=>Filter();search.TextChanged+=(_,_)=>Filter();
   var header=Col(Docked(menus,right:summary),LibrarySearchBar(state,search,"清除搜索并重置状态"));
   var foot=Col(party,Docked(status,right:toolbar));
   pane.Child=Docked(grid,Block(header,Bar,4),Block(foot,Back,4));
   pane.Loaded+=(_,_)=>{RosterChanged+=Roster;Refresh();if(close!=null)search.Focus();};
   pane.Unloaded+=(_,_)=>{RosterChanged-=Roster;if(areaPopup?.PlacementTarget is {} target&&pane.IsAncestorOf(target))HideWorkspacePopup();};
   pane.PreviewKeyDown+=(_,e)=>{
     if(e.Handled||state.IsDropDownOpen)return;
     if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;search.Focus();search.SelectAll();}
     if(e.Key==Key.Escape){
       e.Handled=true;
       if(search.Text!=""||state.SelectedIndex>0){search.Clear();state.SelectedIndex=0;}
       else if(close!=null)close();else e.Handled=false;
     }
   };
   return pane;
 }
}
