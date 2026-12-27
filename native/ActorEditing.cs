namespace Rotation;

// Keep undo local to a character draft. An action edit must not rewind
// a separately edited character level curve or the active rotation.
sealed class ActorHistory(J pkg) {
  readonly List<J> undo=[],redo=[];
  internal bool CanUndo=>undo.Count>0;
  internal bool CanRedo=>redo.Count>0;
  static readonly string[] Keys=["normals","moves","traitSlots"];
  static readonly string[] Tables=["bindings","sources","normalIds"];
  J Save(){
    var frame=new Obj();
    foreach(string key in Keys)if(pkg["actor"][key]!=null)frame[key]=pkg["actor"][key].Copy();
    foreach(string key in Tables)if(pkg[key]!=null)frame[key]=pkg[key].Copy();
    return frame;
  }
  void Restore(J frame){
    void Put(J host,string field){
      if(frame[field]==null)host.AsObject().Remove(field);
      else host[field]=frame[field].Copy();
    }
    foreach(string key in Keys)Put(pkg["actor"],key);
    foreach(string key in Tables)Put(pkg,key);
  }
  internal void Apply(Action change){
    var before=Save();
    try{change();}catch{Restore(before);throw;}
    if(undo.Count>=40)undo.RemoveAt(0);
    undo.Add(before);redo.Clear();
  }
  internal void Step(bool reverse){
    var from=reverse?undo:redo;var to=reverse?redo:undo;
    if(from.Count==0)return;
    to.Add(Save());Restore(from[^1]);from.RemoveAt(from.Count-1);
  }
}

partial class MainWin {
  static bool ConfirmSlots(Window owner,J pkg,IEnumerable<string> keys){
    var list=keys.ToList();
    if(list.Count==0)return true;
    var rows=Col(T("确认移除 "+list.Count+" 项",White,16,true),
      Para("以下定义及关联源图将从当前草稿移除。保存并注册前不影响已入队的角色。可在工坊内撤销本次调整。"));
    foreach(string key in list){
      var graph=pkg["sources"][key];var refs=ActorLayout.UsedBy(pkg,key);
      rows.Children.Add(Block(Col(T(ActorLayout.Label(pkg,key),Blue,14,true),Para("挂载  "+(graph?["name"].Str()??"无")+"    ·    外部读写引用  "+refs.Count+"  "+string.Join("、",refs))),Back,6));
    }
    var dialog=Dialog(owner,"移除角色定义",610,Math.Min(580,244+list.Count*74));
    dialog.Content=Block(Docked(Scroll(rows),bottom:Wrap(Btn("取消",dialog.Close),Btn("确认移除",()=>dialog.DialogResult=true,true))),PanelBg,10);
    return dialog.ShowDialog()==true;
  }
  static string UnlockLabel(int value)=>value==0?"常驻":"突破 "+value+" 阶";
  static Button ActorCommand(string name,string key,Action change,bool enabled=true,bool accent=false){
    var button=Btn(name,change,accent);button.IsEnabled=enabled;button.Tag=key;return button;
  }
  static StackPanel PassiveEditor(J pkg,string slot,Window dialog,Action<Action> apply){
    var row=ActorLayout.Definition(pkg,slot);
    var constellation=row["cons"].I()>0;
    var name=Box(row["name"].Str(),210,text=>row["name"]=text);
    name.Tag="名称-"+slot;
    var bar=Wrap(T(constellation?"命之座":"固有天赋",Blue,14,true),name);
    if(constellation){
      var available=Enumerable.Range(1,6).Where(i=>i==row["cons"].I()||!ActorLayout.IsTrait(pkg,"c"+i)).ToArray();
      var select=Pick(available.Select(n=>n+" 命启用"),Array.IndexOf(available,row["cons"].I()),
        i=>apply(()=>ActorLayout.MoveCons(pkg,slot,available[i])),145);
      select.ToolTip="仅列出当前层和空缺层。改变层级不会挤动其他定义。";
      select.Tag="解锁-"+slot;bar.Children.Add(select);
    }else{
      var select=Pick(Enumerable.Range(0,7).Select(UnlockLabel),row["ascension"].I(),
        level=>apply(()=>row["ascension"]=level),145);
      select.Tag="解锁-"+slot;bar.Children.Add(select);
    }
    bar.Children.Add(ActorCommand(constellation?"删除命之座":"删除天赋",slot,()=>{
      if(ConfirmSlots(dialog,pkg,[slot]))apply(()=>ActorLayout.RemoveTrait(pkg,slot));
    }));
    return Col(bar);
  }
  static StackPanel PassiveNew(J pkg,Action<Action> apply){
    var free=Enumerable.Range(1,6).Where(i=>!ActorLayout.IsTrait(pkg,"c"+i)).ToList();
    int index=0;
    var bar=Wrap(Btn("添加固有天赋",()=>apply(()=>ActorLayout.AddPassive(pkg)),true));
    if(free.Count>0){
      var pick=Pick(free.Select(i=>i+" 命"),0,i=>index=i,96);pick.Tag="新命之座层级";
      bar.Children.Add(pick);bar.Children.Add(Btn("添加命之座",()=>apply(()=>ActorLayout.AddCons(pkg,free[index])),true));
    }else bar.Children.Add(T("六层均有定义。移除后可重新添加。",Dim,12));
    return Col(bar,Para("命座按指定层级启用。删除中间一层保留空缺，角色当前命座等级仍在角色配置中选择。"));
  }
  static WrapPanel NormalActions(J pkg,Window dialog,int at,Action<Action> apply){
    int count=pkg["actor"]["normals"].I();var id="attack"+at;
    void Change(string op){
      var order=Enumerable.Range(1,count).ToList();
      switch(op){
        case "上移":(order[at-2],order[at-1])=(order[at-1],order[at-2]);break;
        case "下移":(order[at-1],order[at])=(order[at],order[at-1]);break;
        case "复制本段":order.Insert(at,at);break;
        case "删除本段":if(!ConfirmSlots(dialog,pkg,[id]))return;order.RemoveAt(at-1);break;
      }
      apply(()=>ActorLayout.Reorder(pkg,order));
    }
    var buttons=Wrap();
    foreach(var (op,active) in new[]{("上移",at>1),("下移",at<count),("复制本段",count<6),("删除本段",count>1)})
      buttons.Children.Add(ActorCommand(op,id,()=>Change(op),active));
    buttons.Children.Add(T(at==count?"收尾 → 第 1 段":"接第 "+(at+1)+" 段",Dim,12));return buttons;
  }
  static void PassiveValues(StackPanel host,J raw,string slot){
    if(raw?["nodes"] is not Arr nodes)return;
    foreach(var input in nodes.Where(x=>x["type"].Str()=="input"&&x["exposed"]?.Yes()!=false)){
      if(MenuCatalog.Find(input["menuId"]?.Str()) is {} menu){
        var pick=Pick(menu.Labels,input["value"].I(),i=>input["value"]=i,158);
        pick.Tag="角色参数-"+slot+"-"+input["id"].Str();
        host.Children.Add(Wrap(T(input["name"].Str(),Dim,12),pick));
        continue;
      }
      var n=new NumericField(input["value"].Str(),-1e9,1e9,false,text=>input["value"]=double.Parse(text,CultureInfo.InvariantCulture),158);
      n.Tag="角色参数-"+slot+"-"+input["id"].Str();
      host.Children.Add(Wrap(T(input["name"].Str()+(input["unit"].Str()=="percent"?" %":""),Dim,12),n));
    }
    if(raw["gear"]?["modifiers"] is Arr {Count:>0} children){
      foreach(var group in children){
        if(group["inputs"] is not Arr {Count:>0} inputs)continue;
        var fields=InputFields(inputs);fields.IsEnabled=group["enabled"].Yes();
        host.Children.Add(Col(T(group["name"].Str()+" · "+group["mount"].Str(),Blue,12),fields));
      }
    }
  }
}
