namespace Rotation;

// Catalog recipes author standard workshop actions. The graph stores the
// original talent tables, editable timeline marks and independent state.
sealed partial class AtomicActors(string id):Adaptation {
  // Generated recipes have no interactive replacement step. A second write
  // would silently drop existing abilities from every newly created copy.
  static void CheckTraitSlot(J pkg,string key,string name){
    if((key is "innate" or "a1" or "a4" or "c1" or "c2" or "c3" or "c4" or "c5" or "c6")&&pkg["sources"][key] is J previous)
      throw new InvalidOperationException($"{pkg["actor"]["name"]} 的 {key} 已挂载「{previous["name"]}」，请将「{name}」并入同一张源图。");
  }
  static void BindSource(J pkg,string key,BlueprintDoc doc){
    CheckTraitSlot(pkg,key,doc.Name);
    ActorLibrary.Bind(pkg,key,doc);
  }
  new static void Bind(J pkg,string key,SkillCanvas g,int length=0,int cd=0,bool elemental=false){
    CheckTraitSlot(pkg,key,g.Doc.Name);
    Adaptation.Bind(pkg,key,g,length,cd,elemental);
  }
  BlueprintNode Ratio(SkillCanvas g,int kind,int row,string name)=>
    g.N("talent",name,n=>n.Table=AtomicGrowth.Talent(id,kind,row));
  int Fixed(int kind,int row){
    double value=AtomicGrowth.Talent(id,kind,row).Distinct().Single();
    if(value!=Math.Truncate(value))throw new InvalidDataException("该参数需按天赋等级读取。");
    return checked((int)value);
  }
  static SkillCanvas Move(string name,int frames){
    var g=new SkillCanvas(name){WorldCues=true};g.Motion(frames-1,new());return g;
  }
  string Title(int index)=>AtomicGrowth.Title(id,index);
  BlueprintNode Hit(SkillCanvas g,string label,string tag,string el,BlueprintNode damage,BlueprintNode flat=null)=>
    Shot(g,label switch{"元素战技"=>Title(1),"元素爆发"=>Title(2),_=>label},el,tag,damage,flat,radius:2.5,icd:tag,primary:true);
  static void Plus(J pkg,int level,string slot){
    var g=new SkillCanvas(ActorLibrary.SlotName(slot)+"天赋等级提升");
    g.Chain(g.Entry("角色初始化","init"),Upgrade(g,slot));
    Bind(pkg,"c"+level,g);
  }
  void Basic(J pkg,string el,int plungeRow){
    for(int i=1;i<=3;i++){
      var label="普通攻击 · 第 "+i+" 段";
      var root=Move(label,31);
      var g=root.Cue("normal",label,11);
      Hit(g,"普通攻击 "+i,"normal",el,Ratio(g,0,i,"普通攻击倍率"));
      Bind(pkg,"attack"+i,root,31,elemental:el!="physical");
    }
    foreach(bool high in new[]{false,true}){
      var slot=high?"high_plunge":"low_plunge";
      var root=Move(ActorLibrary.SlotName(slot),44);
      var g=root.Cue("impact","下落攻击 · 坠地冲击",27);
      Hit(g,"下落攻击","plunge",el,Ratio(g,0,plungeRow+(high?1:0),"坠地冲击倍率"));
      Bind(pkg,slot,root,44,elemental:el!="physical");
    }
  }
}
