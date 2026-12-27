namespace Rotation;

partial class MainWin {
  sealed class TopicDisplacement(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("movement","位移与命中","申鹤连续点按两次战技，观察落点、转身和回位消耗。",6,l=>new TopicDisplacement(l),[
      new("stay","留在穿桩落点","开启强制位移，不回位，模拟连续两次点按元素战技。","看第二次战技起手时角色所处的位置与朝向。","faq/move"),
      new("back","给回程留出时间","在两次战技之间插入 60 帧回位，保持强制位移开启，再运行一次。","改变回位开关和回程帧数。和第一次的第二击相比，注意动作衔接也可能改变。","action/returnpos"),
      new("compare","对照第二次战技起手","分别跳到「留在落点」与「先回位」的第二次战技起手，比较纵坐标和朝向。","点每条记录后的起手帧。也可以拖动二维战场下方的帧滑块。","doc/二维战场/0"),
      new("off","关闭强制位移重测","保留回位动作，关闭强制位移再运行，核对回位有无占帧。","没有待返回的起点时，回位会跳过。数一数两次战技是否都能命中。","faq/move")
    ],["二维战场/shenhe-turn.json"]);
    bool Motion=>Flag("motion");
    bool Return=>Flag("go");
    int Length=>Int("length",1,180,60);
    string Track=>!Motion?"off":Return?"back":"stay";
    static string Title(string track)=>track switch{"back"=>"先回位","stay"=>"留在落点",_=>"关闭位移"};
    string Signature=>$"{Track}/{Return}/{(Return?Length:0)}";
    readonly Border inspector=Block(null,Back);
    static readonly string[] Tracks=["stay","back","off"];
    string Showing=>State["show"].Str();
    string Delta{
      get{
        if(State["back"] is not J b||State["stay"] is not J s)return "完成两条对照，查看第二次起手的帧差。";
        int diff=b["start"].I()-s["start"].I();
        return $"回位用时 {b["cost"]} 帧。第二次战技晚 {diff} 帧，其中动作衔接变化 {diff-b["cost"].I():+0;-0;0} 帧。";
      }
    }
    bool StayOk=>State["stay"] is J a&&a["y"].D()>2.4&&a["facing"].D()<0&&a["hits"].AsArray().Count==2;
    bool BackOk=>State["back"] is J b&&b["cost"].I()==60&&Math.Abs(b["y"].D())<.0001&&b["facing"].D()>0&&b["hits"].AsArray().Count==2;
    bool Compared=>StayOk&&BackOk&&State["back"]["seen"].Yes()&&State["stay"]["seen"].Yes();
    bool FixedOk=>State["off"] is J f&&f["cost"].I()==0&&f["skip"].Yes()&&f["still"].Yes()&&f["hits"].AsArray().Count==2;
    Obj Draft(){
      var p=Sample("二维战场/shenhe-turn");
      var e=ActionRow("skill",args:"rush_cm=400");
      p["steps"]=Return?new Arr(e,ActionRow("returnpos",Length),e.Copy()):new Arr(ActionRow("skill",2,args:"rush_cm=400"));
      p["simulateDisplacement"]=Motion;p["title"]="专题 · 申鹤 · "+Title(Track);return p;
    }
    internal override void Begin(){State["motion"]=true;Lab.SetPlan(Draft());}
    internal override LessonVerdict Evaluate(string step)=>step switch{
      "stay"=>Need(Signature==State["stay"]?["key"].Str()&&StayOk,"站在木桩另一侧转身，两次战技均命中。",!Motion?"需要开启强制位移。":Return?"先取消回位。":"先运行两次点按战技。"),
      "back"=>Need(StayOk&&Signature==State["back"]?["key"].Str()&&BackOk,Delta,
        !StayOk?"缺少留在落点的基线。":!Return?"请在两次战技间回位。":Length!=60?$"回程现为 {Length} 帧，目标 60 帧。":!Motion?"回位需要强制位移开启。":"请重新运行带回位的排轴。"),
      "compare"=>Need(Compared,Delta,!StayOk||!BackOk?"缺少两种位移路线的完整模拟。":State["stay"]["seen"].Yes()?"请看先回位的起手帧。":"请先看留在落点的第二次起手。"),
      _=>Need(Compared&&Return&&!Motion&&Length==60&&Signature==State["off"]?["key"].Str()&&FixedOk,Summary(),
        !Compared?"两种路线的起手帧还没看完。":Motion?"请关闭强制位移。":!Return||Length!=60?"保留 60 帧的回位动作再模拟。":"请运行关闭位移的对照轴。")
    };
    internal override string Summary()=>FixedOk?Delta+"　关闭位移后无可回起点，回位跳过，两次命中。":Delta;
    async Task RunSample(CancellationToken ct){
      string signature=Signature,key=Track;var draft=Draft();
      var result=await Lab.SimulateAsync(draft,ct,new(){["spatial"]=true});
      ct.ThrowIfCancellationRequested();if(signature!=Signature)return;
      var data=Strip(result);
      data["spatial"]=result["spatial"].Copy();
      data["frames"]=new Arr(result["frames"].AsArray().Select(r=>(J)new Arr(r[0].Copy(),r[1].Copy(),null,null,null,null,null,null,r[8].Copy())).ToArray());
      var bars=Segments(data);
      var skill=bars.Where(b=>b.Tag=="E").ToArray();
      Require(skill.Length==2,"第二次战技没有排入本次模拟。请减小回程帧数。");
      var origin=ReadScene(data).Track("t0",0);
      Require(origin!=null,"本次模拟没有输出二维位置。");
      var start=skill[1].Start;
      var pose=origin.At(start);
      var action=bars.FirstOrDefault(b=>b.Tag=="回位");
      data["cost"]=action==null?0:action.End-action.Start;
      data["skip"]=result["events"].AsArray().Any(v=>v.At(2).Str()=="动作"&&v.At(3).Str().Contains("回位")&&v.At(3).Str().Contains("跳过"));
      data["still"]=origin.Steps.All(s=>s.Center==origin.Steps[0].Center);
      data["start"]=start;data["y"]=pose.Y;data["facing"]=pose.DY;data["key"]=signature;
      Lab.SetPlan(draft);State[key]=data;
      State["show"]=key;State["frame"]=data["hits"].At(0)?.At(0).I()??0;
      ShowReport();Tell(!Motion&&data["skip"].Yes()?"动作记录显示回位已跳过。":Delta);
    }
    static FieldScene ReadScene(J data)=>FieldScene.Read(data,["申鹤"],[Palette["cryo"]],Hits(data,"申鹤"),"训练木桩",0);
    void Visit(string key){
      if(State[key]==null)return;
      State["show"]=key;State["frame"]=State[key]["start"].I();State[key]["seen"]=true;
      ShowReport();Lab.Changed();
    }
    void ShowReport(){
      var rows=Col();
      foreach(string track in Tracks){
        if(State[track] is not J record)continue;
        string arrow=record["facing"].D()<0?"−Y":"+Y";
        var jump=Command("locate."+track,$"第二次起手  F{record["start"]}",()=>Visit(track),false,"在二维战场切换记录并定位到这次起手。");
        rows.Children.Add(Wrap(T(Title(track),Showing==track?Green:White,13,true),jump,
          T($"纵坐标 {record["y"].D():0.##} m　朝向 {arrow}　命中 {record["hits"].AsArray().Count} 次　回位 {record["cost"]} 帧",Dim)));
      }
      var body=Col(Anchor("compare",rows));
      if(Tracks.Contains(Showing)&&State[Showing] is J data){
        string context=Showing;
        var scene=ReadScene(data);
        var map=Anchor("map",new BattleMap(new(){Hold=8}){Height=267});
        var pos=Para("",Blue);
        int frame=Int("frame",0,scene.Last,0);
        var slider=Anchor("position",Accessible(new Slider{Maximum=scene.Last,Minimum=0,Value=frame,TickFrequency=1,IsSnapToTickEnabled=true,
          SmallChange=1,LargeChange=10,Margin=M(8,4)},"二维战场当前帧"));
        void Seek(int f){
          if(!Lab.Active||Showing!=context)return;
          State["frame"]=f;map.SetScene(scene,f);
          var player=scene.Track("t0",f).At(f);
          pos.Text=$"{Title(context)}　{HintFrame(f)}　纵坐标 {player.Y:0.##} 米　朝向 {(player.DY<0?"−Y":"+Y")}";
        }
        slider.ValueChanged+=(_,_)=>{
          if(!Lab.Active||Showing!=context)return;
          int f=(int)slider.Value;Seek(f);if(f==data["start"].I())data["seen"]=true;
          Lab.Changed();
        };
        Seek(frame);body.Children.Add(pos);body.Children.Add(map);body.Children.Add(slider);
      }else body.Children.Add(Para("申鹤从 (0, 0) 起步，木桩在纵向 2.4 米。每次点按战技的突进距离设为 4 米。"));
      inspector.Child=body;
    }
    protected override UIElement Draw(){
      if(inspector.Parent is Panel old)old.Children.Remove(inspector);
      void Changed(){Tell("选项已更改，当前查看的是已有记录。请运行新的对照。",true);}
      var movement=Toggle("motion","模拟强制位移",Changed);
      var back=Toggle("go","两次战技之间回位",Changed);
      ShowReport();if(State["stay"]==null)Anchor("compare",movement);Tell(Delta);
      return Scroll(Col(Heading("申鹤  ·  二维战场","连续点按 E 两次　·　木桩纵坐标 2.4 米　·　突进 4 米"),
        Wrap(Anchor("off",movement),Anchor("back",back),Count("length","回位用时",1,180,60,Changed),T("帧",Dim),
        Job("stay","运行模拟",RunSample)),inspector));
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      void Options(bool on,bool go){State["motion"]=on;State["go"]=go;State["length"]=60;}
      if(step=="stay"||!StayOk){Options(true,false);await RunSample(ct);}
      if(step=="stay")return;
      if(step=="back"||!BackOk){Options(true,true);await RunSample(ct);}
      if(step=="back")return;
      Visit("stay");Visit("back");
      if(step=="off"){Options(false,true);await RunSample(ct);}
    }
    internal override async Task Verify(CancellationToken ct){
      State["motion"]=true;State["go"]=true;State["length"]=45;await RunSample(ct);
      Require(State["back"]["cost"].I()==45&&!BackOk&&!Compared,"非目标回程与旧记录隔离。");
      State["length"]=60;await RunSample(ct);Require(BackOk&&!Compared,"重算后需要再次查看对应记录。");
    }
  }
}
