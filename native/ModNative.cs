namespace Rotation;

sealed partial class ModCatalog {
  void Builtins(J db){
    void Put(string kind,string id,string name,string text,J data=null){
      if(AtomicCatalog.Find(kind,id)!=null)text=kind switch{
        "weapon"=>data["star"]+"★   ·   "+db["types"][data["type"].Str()]+"   ·   沿用基础属性曲线",
        "actor"=>"角色   ·   "+db["elements"][data["el"].Str()]+"元素",_=>"圣遗物套装   ·   按穿戴件数启用节点组"};
      var value=new Obj{["description"]=text,["info"]=data?.Copy()};
      Items.Add(new(kind,id,0,name,ModState.Native,"native/"+kind+"/"+id,value));
    }
    int i=0;
    foreach(var item in db["monsters"] as Arr??new Arr()){
      var levels=string.Join(" / ",item["modes"].Pairs().Select(x=>x.Key));
      Put("enemy","native.enemy."+i,item["name"].Str(),(i<29?"幽境危战":"地方传奇")+"  ·  "+levels+"   "+item["family"]+"\n"+item["mechanic"],item);i++;
    }
    Put("enemy","native.dummy","训练木桩","沿用环境中的等级、位置和抗性。清除首领阶段及增援，恢复无限生命木桩。");
    foreach(var (id,title) in db["elements"].Pairs())
      if(id!="physical")Put("element",id,title.Str()+"元素","原生元素   ·   保留附着槽与抗性。可在元素规则集中作为触发方，或把指定攻击映射到扩展元素。");
    foreach(var (id,title) in db["reactions"].Pairs())
      Put("reaction",id,title.Str(),"原生反应   ·   原生顺序和特殊状态由引擎处理。可在元素规则集内挂载伤害公式或添加实验反应。");
    Put("rules","native.direct","普通直伤等价图","可复制为独立规则集。用只读对照核对结果后，可选择局部启用普通直伤。");
    foreach(var c in db["people"] as Arr??new Arr()){
      string key=c["id"].Str();
      if(key.StartsWith("labactor"))continue;
      Put("actor",key,c["name"].Str(),"内置原型   ·   "+db["elements"][c["el"].Str()]+"元素。复制后保留原型，可追加天赋和命之座。",new Obj{["el"]=c["el"].Copy()});
    }
    foreach(var (id,weapon) in db["weapons"].Pairs()){
      if(!GearDefinition.Types.Contains(weapon["type"].Str())||weapon["star"].I() is <1 or >5||id=="labblueprint")continue;
      Put("weapon",id,weapon["name"].Str(),weapon["star"]+"★   ·   "+db["types"][weapon["type"].Str()]+"。可复制属性曲线，武器效果需要自行挂载。",weapon);
    }
    foreach(var (id,title) in db["sets"].Pairs())if(id!=""&&id!="labblueprint")
      Put("set",id,title.Str(),"复制后创建同名独立套装。请设置星级和部位名称，自行挂载套装效果。");
  }
  void EnemyOrigins(ModEntry owner,J source){
    if(source?["enemy"]?["mounts"] is not Arr mounts)return;
    foreach(var row in mounts){
      string id=row["origin"].Str();
      if(id!=""&&id!=source["id"].Str())References.Add(new(owner,"enemy",id,row["revision"].I(),
        "事件组 / "+row["name"]+" ["+row["id"]+"]",row,row["id"].Str()));
    }
  }
}
