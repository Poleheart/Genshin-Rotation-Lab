namespace Rotation;

partial class MainWin {
 sealed partial class VideoDesk {
  internal sealed record Choice(string Name,string Key,string Cue=null,bool Hold=false);
  // A correction changes the interpretation of a single timestamp. It
  // cannot promote an estimated onset to an observed press or a hit.
  List<Choice> Choices(J e,int position){
   var kind=e["kind"].Str();
   string[] keys=kind switch{
    "active"=>["swap"],"cooldown" or "ready"=>["skill","burst"],
    "hit"=>contactKeys,"estimate"=>["attack","skill","charge","dash"],
    _ when e["key"].Str()=="swap"=>["swap"],_=>[..contactKeys,"dash","jump"]};
   var list=keys.Select(k=>new Choice(Move(k),k)).ToList();
   bool state=kind is "ready" or "cooldown";
   if(keys.Contains("skill")&&!state)list.Add(new("长按战技","skill",null,true));
   var id=recordingOnly?"":ActorIds[position];
   if(kind=="estimate"&&BattleVideoPatterns.Find(id) is { } pattern)
    for(int n=1;n<=Math.Min(pattern.Stages.Length,6);n++)list.Add(new("普攻 · 第 "+n+" 段","attack","normal"+n));
   if(id=="anastasya"&&!state){
    if(keys.Contains("attack"))for(int n=1;n<=5;n++)list.Add(new("第 "+n+" 枪","attack","spear"+n));
    if(keys.Contains("skill")){
     list.Add(new("长按战技 · 开启枪击","skill","stance",true));
     for(int n=1;n<=3;n++)list.Add(new("裁灭 · 第 "+n+" 段","skill","verdict"+n));
    }
   }
   if(id=="odette"&&keys.Contains("skill")&&kind!="ready")list.Add(new("二次战技","skill","recast"));
   if(id=="nefer"&&!state){
    if(keys.Contains("skill"))list.Add(new("战技 · 次数消耗","skill","shadow"));
    if(keys.Contains("charge")){
     list.Add(new("重击 · 幻戏","charge","phantasm"));
     list.Add(new("普通重击","charge","ordinary"));
    }
   }
   if(id=="nilou"&&!state&&keys.Contains("skill"))
    for(int n=0;n<=3;n++)list.Add(new(n==0?"战技 · 起舞":"旋舞步 · 第 "+n+" 段","skill","dance"+n));
   return list;
  }
  static int CurrentChoice(List<Choice> choices,J e){
   int index=choices.FindIndex(x=>x.Key==e["key"].Str()&&(x.Cue??"")==e["cue"].Str()&&x.Hold==e["hold"].Yes());
   return index>=0?index:choices.FindIndex(x=>x.Key==e["key"].Str());
  }
  void Correct(){
   if(work!=null||Selected is not Entry row)return;
   var e=Observations.At(row.Index);
   int slot=e["slot"].I()-1;
   if(slot<0||slot>=names.Length||e["key"].Str()=="unknown")return;
   Pause();
   var dlg=Dialog(View,"修正动作",478,294);
   var actor=Pick(names.Select((s,i)=>(i+1)+"  "+s),slot,null,161);
   var choices=Choices(e,slot);
   var action=Pick(choices.Select(p=>p.Name),CurrentChoice(choices,e),null,180);
   var ok=Btn("保存修正",()=>{
    if(action.SelectedIndex<0)return;
    ApplyCorrection(actor.SelectedIndex,choices[action.SelectedIndex]);dlg.Close();
   },true);
   void Refresh(){
    var selected=action.SelectedIndex;
    ok.IsEnabled=selected>=0&&(slot!=actor.SelectedIndex||selected!=CurrentChoice(choices,e));
   }
   actor.SelectionChanged+=(_,_)=>{
    if(actor.SelectedIndex<0)return;
    choices=Choices(e,actor.SelectedIndex);
    action.ItemsSource=choices.Select(p=>p.Name).ToArray();
    action.SelectedIndex=CurrentChoice(choices,e);
    Refresh();
   };
   action.SelectionChanged+=(_,_)=>Refresh();Refresh();
   dlg.Content=Block(Docked(Col(T(row.Time+" 秒    ·    "+row.Actor+"    "+row.Move,White,15,true),
    Para("依据为"+row.Evidence+"。只修改这条记录的队员和动作，原时间、证据类型与读数保留。"),
    Wrap(T("队员"),actor,T("动作"),action),
    Para("原先待核对或忽略的记录仍需另点「采用」。修改后可撤销，复核后再另存。",Blue)),
    bottom:Wrap(ok,Btn("取消",dlg.Close))),PanelBg,14);
   dlg.ShowDialog();
  }
  internal void ApplyCorrection(int position,Choice choice){
   if(work!=null||Selected is not Entry row||position<0||position>=names.Length)return;
   var next=Observations.Copy().AsArray();
   var e=next[row.Index].AsObject();
   if(e["key"].Str()=="unknown"||!Choices(e,position).Contains(choice))return;
   string prior=row.Actor+" "+row.Move;
   e["slot"]=position+1;e["key"]=choice.Key;e["source"]="manual";
   e["note"]="手动修正，原标记为 "+prior+"。";
   e.Remove("confirmedMiss");e.Remove("cue");e.Remove("hold");e.Remove("restart");
   if(choice.Cue!=null)e["cue"]=choice.Cue;
   if(choice.Hold)e["hold"]=true;
   Edit(next,row.Index);
   status.Text="已修正为 "+names[position]+" · "+choice.Name+"。点「复核草稿」更新模拟。";
  }
 }
}
