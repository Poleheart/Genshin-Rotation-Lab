namespace Rotation;

sealed partial class AtomicActors {
  const string UshiSlot="阿丑",UshiIndex="阿丑 · 已安排受击次数",UshiNext="阿丑 · 下次最早受击帧";
  void OniSkill(SkillCanvas root,CastData p){
    OniVars(root);root.Resource(UshiIndex,3);root.Resource(UshiNext,480);
    var current=Slot(root,UshiSlot,root.N("skillSummonRead","读取阿丑"));
    root.Wire(current,root.N("skillReadout","阿丑耐久"),"value","hp");
    var g=root.Cue("throw",Title(1),0,false,"hits","投掷阿丑");
    var h=p.Hits[0];
    var hit=ActionHit(g,"赤牛发破",h,"skill","元素战技");
    var count=g.Op("min",g.Const(3),g.Op("max",g.Const(0),Param(g,"ushihit","阿丑受击次数","模拟存续期间受击 0 至 3 次，间隔至少 120 帧")));
    var body=Slot(g,UshiSlot,g.N("skillHost",UshiSlot,n=>{n.Duration=360;n.Text="replace";}));
    var hp=g.Query("hp","","阿丑继承全部生命值上限");
    g.Data(hp,body,"maxHP");g.Data(hp,body,"hp");
    var place=Iterate(g,Members(g,"primary"),"读取落点");
    var move=Slot(g,UshiSlot,g.N("skillRelocate","置于目标位置",n=>n.Shared=true));
    g.Data(Property(g,place,"x","object"),move,"offsetX");g.Data(Property(g,place,"y","object"),move,"offsetY");
    var obj=Slot(g,UshiSlot,g.N("skillConstruct","阿丑 · 岩元素创造物",n=>{n.Text="itto";n.Shared=true;n.Max=1;}));
    g.Wire(body,place,"in","created");g.Wire(place,move,"in","each");g.Wire(move,obj);
    g.Wire(body,OniGain(g,1),"in","end");
    // 从剩余时间窗口依次抽取。下一次起点至少比上次晚两秒。
    var first=Param(g,"ushiframe","首次受击帧","0 表示随机，1 至 359 表示固定帧，给后续受击预留间隔");
    var damage=Param(g,"ushidmg","单次受伤","每次直接扣除阿丑的耐久，填 0 只触发受击");
    var cost=g.Op("min",g.Const(1000000000),g.Op("max",damage,g.Const(0)));
    var fixedTime=g.Op("gt",first,g.Const(0));
    var last=g.Op("subtract",g.Const(479),Scale(g,g.Op("subtract",count,g.Get(UshiIndex)),120));
    var roll=g.N("draw","本次受击帧",n=>{n.Text="combatInt";n.BoxW=0;n.BoxL=359;});
    g.Data(g.Get(UshiNext),roll,"min");g.Data(last,roll,"max");
    var spend=Slot(g,UshiSlot,g.Cmd("skillVitality","阿丑受击 · 扣除耐久",value:Scale(g,cost,-1)));
    g.Wire(spend,OniGain(g,1));
    var add=g.Timer(1,"存续期间承受一次攻击",spend,"independent");
    g.Data(g.Get(UshiNext),add,"delay");
    var advance=g.Add(UshiNext,120);
    var start=g.Choose(g.Op("eq",g.Get(UshiIndex),g.Const(0)),g.Op("min",first,last),g.Get(UshiNext));
    var choose=If(g,fixedTime,"指定首次帧和两秒间隔",g.Write(UshiNext,start),Steps(g,roll,g.Write(UshiNext,roll)));
    var draw=Seq(g,choose,Steps(g,add,advance,g.Add(UshiIndex,1)));
    var events=Repeat(g,count,draw,"抽取各次受击时机");
    var random=DrawReal(g,"产球数判定");
    var number=g.Choose(g.Op("lt",random,g.Const(.5)),g.Const(4),g.Const(3));
    var particle=g.Cmd("skillParticle","产生岩元素微粒","赤牛发破",value:number,configure:n=>{n.Element="geo";n.ICD=12;n.Hitlag=true;});
    FirstResponse(g,hit,Seq(g,OniGain(g,1),Steps(g,body,g.Set(UshiIndex,0),g.Set(UshiNext,0),Seq(g,events,Steps(g,random,particle)))));
  }
}
