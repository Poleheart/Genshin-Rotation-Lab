using static Rotation.RuleBook;
using EL=Rotation.ElementLibrary;
namespace Rotation;

partial class MainWin {
 internal J BoundElements=>plan?["elementRules"];
 internal J ElementCandidate(J pkg,string mode,bool trace){
   var next=plan.Copy();
   if(pkg==null)next.AsObject().Remove("elementRules");
   else next["elementRules"]=EL.Binding(pkg,mode,trace);
   return next;
 }
 internal async Task SelectElements(ModEntry item,string mode,bool trace){
   var prior=plan.ToJsonString();
   J pkg=null;
   if(item!=null){
     if(item.Kind!=EL.Set||item.State!=ModState.Published)throw new InvalidDataException("请选择已发布且启用的元素规则集。");
     pkg=await EL.Published(item.Data);
     ModStorage.Verify(Home,item);
   }
   if(plan.ToJsonString()!=prior)throw new InvalidOperationException("校验期间排轴已改变，请重试。");
   await ApplyLibraryTarget(ElementCandidate(pkg,mode,trace));
 }
 internal Task<J> CompareElements(J pkg)=>Bridge("element-compare",ElementCandidate(pkg,"local",true));
 internal static string Contrast(J diff){
   string frame(string k)=>diff[k]==null?"相同":"F"+diff[k]["index"].I();
   string hit=diff["hit"]==null?"相同":"第 "+(diff["hit"]["index"].I()+1)+" 击";
   return "种子 "+diff["fixedSeed"]+"   ·   原生 DPS "+F(diff["native"]["dps"].D(),2)+"    →    实验 DPS "+F(diff["local"]["dps"].D(),2)+
     "    ·    首次差异    逐击 "+hit+"    附着 "+frame("aura")+"    伤害 "+frame("damage");
 }
 internal async Task<ModEntry> ElementDialog(string kind,J existing=null){
   var tools=await EL.Catalog();
   var editor=new ElementEditor(this,tools,existing??EL.Create(Home,tools,kind));
   var bounds=SystemParameters.WorkArea;
   var dialog=Dialog(this,ModCatalog.Label(EL.Kind(editor.Data))+"    /    "+Title(EL.Source(editor.Data)),
        Math.Min(1220,bounds.Width-24),Math.Min(826,bounds.Height-34));
   dialog.MinWidth=Math.Min(680,dialog.Width);
   dialog.Content=editor;
   dialog.PreviewKeyDown+=(_,e)=>{
     if(e.Handled)return;
     if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;editor.Save();}
     if(e.Key==Key.Escape&&Keyboard.Modifiers==ModifierKeys.None&&Keyboard.FocusedElement is not (ComboBox or TextBox)){
       e.Handled=true;dialog.Close();
     }
   };
   dialog.Closing+=(_,e)=>{
     if(editor.Working){e.Cancel=true;return;}
     if(editor.Changed&&MessageBox.Show(dialog,"尚有未保存的修改。关闭并放弃修改？","元素与反应",MessageBoxButton.YesNo,
        MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
   };
   dialog.ShowDialog();RefreshMods();
   return editor.Saved;
 }
 sealed partial class ModManager {
   async void EditElement(string type,J data=null){
     try{
       var saved=await w.ElementDialog(type,data);
       Refresh();
       if(saved!=null){Select(saved);Tell(saved.Status+"    "+saved.Name+"  "+saved.Version);}
     }catch(Exception ex){Tell(ex.Message,true);}
   }
   async void UseElements(ModEntry item,string mode){
     IsEnabled=false;
     try{
       await w.SelectElements(item,mode,true);
       Tell(item==null?"已切回原生反应并复算。":item.Name+"   ·   "+(mode=="local"?"已应用":"只读对照")+"   ·   详见「元素与反应」工作区。");
     }catch(Exception ex){Tell(ex.Message,true);}
     finally{IsEnabled=true;}
   }
   void ElementActions(ModEntry item,WrapPanel actions){
     if(!EL.Accepts(item.Kind))return;
     if(item.Kind==EL.Set){
       if(item.State==ModState.Published){
         actions.Children.Add(Btn("应用到排轴",()=>UseElements(item,"local"),true));
         actions.Children.Add(Btn("只读对照",()=>UseElements(item,"compare"),false,"沿用原生反应，仅试算挂载的原生公式。"));
       }
       if(w.BoundElements!=null)actions.Children.Add(Btn("切回原生反应",()=>UseElements(null,"native")));
     }
     actions.Children.Add(Btn("元素与反应",()=>w.OpenModArea("元素与反应")));
   }
 }
}