namespace Rotation;

partial class MainWin {
 sealed partial class EquippedWindow {
  int[] idleCounts;
  void OfferReplacement(EquippedBuild found){
   if(!found.Ready)return;
   // This window uses a single immutable snapshot. Count once even if the
   // selected actor, list mode or available width changes.
   if(idleCounts==null){
    idleCounts=new int[5];
    foreach(var x in win.IdlePieces(snapshot,Enumerable.Range(0,5)))idleCounts[x["slot"].I()]++;
   }
   int who=source["team"].AsArray().ToList().FindIndex(x=>x["id"].Str()==found.Id);
   string teamProblem=who<0?"这名角色未在当前队伍。":source["custom"].Yes()?"当前队伍需要结构化排轴。":EquipmentBlock(source,who,found);
   bool solo=teamProblem!=null;
   bool canSolo=found.Gear.All(x=>x["reserve"].Str()=="");
   var mode=Wrap(T("试换一件",Blue,13,true));
   if(teamProblem==null&&canSolo){
    Button team=null,practice=null;
    void SelectScope(bool one){
     solo=one;team.Background=B(one?Bar:"#356497");practice.Background=B(one?"#356497":Bar);
    }
    team=Btn("当前队伍",()=>SelectScope(false),false,"保留当前队伍与排轴，只换所选部位。");
    practice=Btn("单人普攻",()=>SelectScope(true),false,"只比较一次单人普攻，不能写回当前排轴。");
    team.Tag="swap-team";practice.Tag="swap-solo";
    mode.Children.Add(team);mode.Children.Add(practice);SelectScope(false);
   }else mode.Children.Add(T(solo?"单人普攻":"当前队伍",Dim,12));
   var buttons=Wrap();
   int total=Enumerable.Range(0,5).Where(i=>!found.Gear[i]["pinned"].Yes()).Sum(i=>idleCounts[i]);
   var all=Btn("全部位单件对比  "+total,()=>ShowGaps(solo,allParts:true),true,
    total==0?"暂无可用的空闲圣遗物。":"五个部位一起比较。每次只换一件，按同一套原装计算收益。");
   all.Tag="swap-all";all.IsEnabled=total>0&&(!solo||canSolo);buttons.Children.Add(all);
   for(int i=0;i<5;i++){
    int part=i,count=idleCounts[i];
    bool pinned=found.Gear[i]["pinned"].Yes();
    string reason=pinned?"这件圣遗物已禁止拆借。":count==0?"暂无此部位的可用空闲装备。":
      solo&&!canSolo?"本人已穿戴预留物品，无法单人试换。":null;
    var btn=Btn(EquippedParts[i]+(pinned?" · 禁借":"  "+count),()=>ShowGaps(solo,part),false,
      reason??"按扫描配装只换"+EquippedParts[i]+"，对比当前身上这件与空闲库存。");
    btn.Tag="swap-part-"+i;btn.IsEnabled=reason==null;buttons.Children.Add(btn);
   }
   var panel=Col(mode,buttons,Para("数字为空闲可用件数。选择全部位或指定一个部位，每次只换一件。"));
   if(teamProblem!=null&&who>=0)panel.Children.Add(Para(teamProblem,Gold));
   if(solo&&!canSolo)panel.Children.Add(Para("本人已穿戴预留物品，无法单人试换。",Gold));
   card.Children.Add(Block(panel,Bar,6));
  }
 }
 sealed partial class InventoryTrials {
  bool Swapping=>gaps?.Swapping==true;
  bool SinglePractice=>Swapping&&gaps.Solo;
  bool AllParts=>gaps?.AllParts==true;
  string OriginalLabel(int? part=null){
   var x=part is int i?gaps.Entry.Gear[i]:gaps.Original;
   var line=new InventoryLine(win,x);
   return line.Name+"  "+line.Value+"\n"+string.Join("　",x["subs"].AsArray().Select(s=>win.InventStat(s[0].Str(),s[1])));
  }
  static string SwapAdvice(J data){
   var eligible=data["groups"]["now"].AsArray();
   if(eligible.Count==0)return "已试物品未通过所选约束。请核对条件和试算范围。";
   return eligible[0]["delta"].D()>0?"已试物品中有优于原件的候选。请复算并核对换装明细。":
    "已试物品均未超过原件，可保留原件。";
  }
 }
}
