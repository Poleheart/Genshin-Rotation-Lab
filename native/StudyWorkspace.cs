namespace Rotation;

partial class MainWin {
 // Analysis runs against a snapshot. Hiding a tab pauses playback but retains
 // observations. Replacing its editor or closing it releases the decoder.
 sealed partial class StudyWorkspace:Border {
   readonly MainWin owner;
   readonly bool video;
   readonly Border content=new();
   readonly Border outdated;
   VideoDesk recording;
   AdviceDesk advice;
   long document,revision;
   bool released;
   int step=-1;
   bool Current()=>!released&&document==owner.planDocument&&revision==owner.planRevision;
   internal bool Busy=>advice?.Busy==true||recording?.Busy==true;
   internal bool HasWork=>Busy||recording?.HasData==true||advice?.Result!=null;
   internal bool CanLeave(bool exiting){
     if(Busy&&!exiting){owner.status.Text="正在计算，可以切换标签，或先停止任务再更换编辑器。";return false;}
     return recording?.ConfirmDiscard()??true;
   }
   internal StudyWorkspace(MainWin owner,bool video){
     this.owner=owner;this.video=video;
     Background=B(Back);ClipToBounds=true;
     outdated=Block(Docked(Para("排轴已变更。下方保留上次的记录，重新载入后才能复算。",Gold),
       right:Btn("载入当前排轴",()=>Reload(-1,true),true)),PanelBg,5);
     outdated.Visibility=Visibility.Collapsed;
     Child=Docked(content,top:outdated);
     Reload(-1,false);
     Loaded+=(_,_)=>Sync();
     Unloaded+=(_,_)=>{
       recording?.PausePreview();
       Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
         if(!IsLoaded&&owner.workspaceBook?.Tabs.Any(t=>t.Root.Leaves().Any(a=>a.Live?.Content==this))!=true)Release();
       }));
     };
   }
   internal void Sync(){
     if(!Current()&&!HasWork){Reload(-1,false);return;}
     Display(outdated,!Current());
     if(!Current()){advice?.RefreshAvailability();recording?.RefreshAvailability();}
   }
   internal void SelectContext(int at,int? energySlot){
     bool retarget=at>=0&&(at!=step||advice!=null&&
       (advice.Form.Step!=at+1||advice.Form.Mode!=advice.Form.DefaultMode(at)));
     if(Busy&&(retarget||energySlot!=null||!Current())){
       owner.status.Text="正在计算，请先等待或停止当前任务。";return;
     }
     if(retarget||(!Current()&&(energySlot!=null||at>=0))){
       if(!Reload(at,true))return;
     }
     if(energySlot is int slot)advice?.RunEnergy(slot>0,slot);
   }
   internal void Release(){
     released=true;
     recording?.Release();advice?.Release();
     recording=null;advice=null;
     content.Child=null;
   }
   bool Reload(int at,bool ask){
     if(Busy){owner.status.Text="请先停止当前任务。";return false;}
     if(ask&&recording!=null&&!recording.ConfirmDiscard())return false;
     if(ask&&advice?.Result!=null&&MessageBox.Show(owner,"载入当前排轴会清除这页的试算结果。继续吗？",
         "重新载入",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
     var previous=at<0&&step<0?advice:null;
     Release();released=false;step=at;document=owner.planDocument;revision=owner.planRevision;
     Display(outdated,false);
     var snapshot=owner.plan.Copy();
     if(InLesson||!video&&(snapshot["custom"].Yes()||snapshot["steps"] is not Arr {Count:>0})){
       content.Child=Block(Para(InLesson?"练习期间请使用示例操作。":"先在动作编辑器添加动作，或退出高级脚本模式。"),PanelBg,15);
       return true;
     }
     if(snapshot["custom"].Yes()){
       snapshot["custom"]=false;snapshot["steps"]=new Arr();snapshot["script"]="";snapshot.AsObject().Remove("interactive");
     }
     var members=snapshot["team"].AsArray().Select(m=>owner.WorkActor(m)["name"].Str()).ToArray();
     if(!video){
       advice=new AdviceDesk(owner,snapshot,members,Current,at,docked:true);
       if(previous!=null)advice.RestoreInputs(previous);
       content.Child=advice.Surface;
     }else{
       void Start(int slots,bool good=false){
         recording=new VideoDesk(owner,snapshot,members,Current,slots,docked:true);
         content.Child=recording.Surface;
         if(good)recording.StartWithGood();
       }
       if(members.Length>0)Start(0);
       else{
         var count=Pick(["1 人","2 人","3 人","4 人"],3);
         content.Child=Block(Col(T("选择录像中的队伍",White,16,true),
           Para("可以用 GOOD 文件核对装备，也可以先按队伍位置记录动作。"),
           Wrap(Btn("录像 + GOOD…",()=>Start(4,true),true),count,Btn("只记槽位",()=>Start(count.SelectedIndex+1)))),PanelBg,12);
       }
     }
     return true;
   }
 }
 void RefreshStudies(){
   if(workspace==null)return;
   foreach(var study in workspace.Leaves().Select(a=>a.Live?.Content).OfType<StudyWorkspace>())
     if(study.IsLoaded)study.Sync();
 }
}
