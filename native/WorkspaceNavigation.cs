namespace Rotation;

partial class MainWin {
 // Commands in the main menu and sidebars navigate by function. The two
 // selectors in a panel header are the explicit, local ChangeArea operation.
 Area OpenEditorWorkspace(string kind,Func<Area,bool> accept=null){
   if(workspace==null||EditorId(kind)==null||!FinishWorkspaceInput())return null;
   bool Match(Area a)=>a.Kind==kind&&a.Frozen==null&&(accept==null||accept(a));
   string layout=EditorId(kind) switch{
     "actor"=>"characters","enemy"=>"enemies","mods" or "blueprint" or "skills"=>"blueprint",
     "inventory"=>"inventory","optimizer"=>"gear","inversion"=>"experiment","manual"=>"manual",
     "rules" or "debug"=>"rules","elements"=>"elements","interactive"=>"interactive",
     "battlefield"=>"battlefield","curves"=>"curves","difference"=>"comparison",
     "hits" or "log" or "frame" or "damage" or "reactions"=>"frames",
     "advice"=>"advice","video"=>"video",_=>"rotation"
   };
   var tab=workspaceBook.Tabs.Where(t=>t.Root.Leaves().Any(Match))
     .OrderByDescending(t=>t==currentTab).ThenByDescending(t=>t.Source==layout).FirstOrDefault();
   if(tab==null){
     var template=WorkspaceTemplates().FirstOrDefault(t=>t.Id==layout);
     if(template==null)return null;
     tab=FromTemplate(template);
     // A previously customized workspace may no longer include the requested
     // tool. Never overwrite it or change another editor as a side effect.
     if(!tab.Root.Leaves().Any(Match))return null;
     if(!AddWorkspace(tab))return null;
   }else if(!SwitchWorkspace(tab))return null;
   var area=tab.Root.Leaves().Where(Match).OrderByDescending(a=>a.Panel?.IsVisible==true).First();
   if(maximized!=null){maximized=null;DrawWorkspace();}
   RevealArea(area);
   var target=area.Live;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
     if(currentTab==tab&&area.Live==target&&lastWorkspaceArea==area&&area.Panel?.IsVisible==true&&
        !area.Panel.IsKeyboardFocusWithin&&IsActive&&areaPopup?.IsOpen!=true)
       AreaButton(area,"area.editor")?.Focus();
   }));
   return area;
 }
}
