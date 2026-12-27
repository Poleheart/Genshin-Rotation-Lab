namespace Rotation;

sealed partial class AtomicEffects {
  // A single loop and one cycle suffice even when every party member has a
  // different hitlag clock. The callback restores the iterated recipient.
  void MemberTicks(BlueprintNode from,string group,BlueprintNode task,string name,int interval=120,int count=3){
    var loop=g.N("forObjects","逐个设置"+name);
    var members=g.N("objects",SharedNodes.Sets[group],n=>n.Text=group);
    var current=g.N("objects","当前队员",n=>n.Text="current");
    var slot=g.N("skillSlot","按队员分槽",n=>{n.Key=name;n.PerObject=true;});
    var repeat=g.N("skillCycle","按接收者计时",n=>{n.Text="replace";n.Delay=interval;n.Num=interval;n.Max=count;n.Duration=0;});
    g.Wire(from,loop);
    g.Wire(members,loop,"objects","objects");
    g.Wire(loop,repeat,"in","each");
    g.Wire(slot,repeat,"slot","slot");
    g.Wire(current,repeat,"clock","objects");
    g.Wire(repeat,task,"in","pulse");
    g.Wire(current,task,"objects","objects");
  }
  internal void Amber(){
    var burst=Own("burst");
    var repeat=g.N("skillCycle","持有者回能",n=>{n.Text="replace";n.Delay=120;n.Num=120;n.Max=3;n.Duration=0;});
    g.Wire(burst,repeat);
    g.Wire(g.N("objects","按持有者计时",n=>n.Text="self"),repeat,"clock","objects");
    var energy=g.Cmd("skillEnergy","持有者恢复元素能量","试作金珀",value:Flat(4,.5,"每次回能"));
    g.Wire(repeat,energy,"in","pulse");
    var heal=g.Cmd("skillHealPercent","按当前队员生命值上限治疗","试作金珀",value:Refined(4,.5,"每次治疗比例"));
    MemberTicks(repeat,"team",heal,"试作金珀治疗");
  }
  internal void Exile(){
    const string key="exile-4pc";
    var occupied=Team("max","gameStatus","任一队员持有流放者状态");
    occupied.Stat=key;
    var ready=Op("eq",occupied,g.Const(0),"全队均未持有");
    var mark=Grant("回能期间禁止重复触发",360,1);
    mark.UniqueStatus=key;
    g.Wire(g.N("objects","其他队员",n=>n.Text="others"),mark,"objects","objects");
    g.Wire(Own("burst",true,ready),mark);
    var energy=g.Cmd("skillEnergy","当前队员恢复元素能量","流放者",value:Number(2,"每次回能"));
    MemberTicks(mark,"others",energy,"流放者回能");
  }
  internal void Noblesse(){
    const string key="nob-4pc";
    var boost=Percent(20,"攻击力");
    var start=Own("burst",true);
    var others=Timed(start,"队友攻击力",720,ModSignature.Panel,"atk%",boost,target:"others");
    ReplaceShared(others,key);
    var self=g.N("objects","持有者",n=>n.Text="self");
    var delayed=g.N("filterSet","爆发先锁面板的角色",n=>{
      n.Text="player";n.Status="stable";n.Element="any";
      n.Stack="beidou,aloy,ganyu,ningguang,sayu,lumineanemo,aetheranemo,luminecryo,aethercryo";
    });
    g.Wire(self,delayed,"input","objects");
    var who=g.N("summarize","命中特例的数量",n=>n.Text="count");
    g.Wire(delayed,who,"objects","objects");
    var gate=Test(others,Op("gt",who,g.Const(0),"需要延迟"),"爆发先锁面板");
    g.Wire(others,gate,"in","fail");
    var after=g.N("skillCycle","按持有者延迟一帧",n=>{n.Text="replace";n.Num=1;n.Delay=1;n.Max=1;n.Duration=0;});
    g.Wire(gate,after);
    g.Wire(self,after,"clock","objects");
    var buff=Grant("自身攻击力",720,1,("攻击力",Definition(ModSignature.Panel,"atk%",boost,null,false)));
    ReplaceShared(buff,key);
    g.Wire(after,buff,"in","pulse");g.Wire(gate,buff,"in","else");
  }
}
