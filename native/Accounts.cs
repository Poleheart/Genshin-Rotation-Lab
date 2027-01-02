namespace Rotation;
partial class MainWin {
 static J ImportedBuild(J original,J imported){
   var c=imported.Copy();
   if(original!=null&&original["id"].Str()==c["id"].Str()){
     foreach(var key in new[]{"hp","energy","params"})c[key]=original[key].Copy();
     if(original["weapon"].Str()==c["weapon"].Str())c["wp"]=original["wp"].Copy();
   }
   return c;
 }
 void Accounts()=>OpenAccounts(-1,false);
 void OpenMiyoushe()=>OpenSync(false);
 void OpenSync(bool phone){
   var outcome=ReadMiyoushe(this,phone);
   if(outcome!=null){status.Text=outcome.Message;OpenAccounts(-1,false,outcome.Uid);}
 }
 internal record AccountUpdate(string Uid,int Saved,int Skipped,string Source){
   public string Message=>$"{Source}  ·  UID {InventoryUid(Uid)}  更新 {Saved} 人，跳过 {Skipped} 人。";
 }
 AccountUpdate ReadMiyoushe(Window owner,bool phone){
   if(InLesson){Warn("请退出练习，再使用个人账号。");return null;}
   string uid=null;
   if(!phone){
     if(!MiyousheImport.Available){Warn(MiyousheImport.SetupHint);return null;}
     var flow=new MiyousheImport(owner);
     flow.Window.ShowDialog();
     if(!flow.UsePhone)return flow.SavedUid==null?null:new(flow.SavedUid,flow.Saved,flow.Skipped,"米游社");
     uid=flow.SelectedUid;
   }
   if(!MiyousheImport.PhoneAvailable){Warn(MiyousheImport.SetupHint);return null;}
   AccountUpdate saved=null;
   PhoneImport(owner,uid,receipt=>saved=receipt).ShowDialog();
   return saved;
 }
 void Accounts(int slot)=>OpenAccounts(slot,false);
 void OpenArtifactImport()=>OpenAccounts(-1,true);
 void OpenAccounts(int slot,bool importing,string prefer=null){
   if(InLesson){Warn("练习只使用示例库存。查看或导入个人资料请返回原工作区。");return;}
   if(!importing&&prefer==null)RecordCommandUse("inventory.open");
   var area=OpenEditorWorkspace("练度与背包");
   if(area?.Live?.Content is InventoryShelf shelf)shelf.Navigate(slot,importing,prefer);
 }
 FrameworkElement CreateInventoryPane()=>AccountsPane();
 FrameworkElement AccountsPane(int slot=-1,Action close=null,bool showcase=false,bool importing=false,string prefer=null){
   if(InLesson)return Block(T("练习只使用示例库存，公开展柜和个人档案已关闭。",Dim),PanelBg,8);
   return new InventoryShelf(this,importing,slot,close,showcase,prefer);
 }
 static string InventoryUid(string uid)=>Preferences.ShowUid(uid);
}
