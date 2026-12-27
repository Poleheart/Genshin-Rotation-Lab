namespace Rotation;

partial class MainWin {
  sealed class TopicRotation(LessonLab lab):TopicDesk(lab){
    internal static LessonCourse Course()=>Topic("loop","排轴与循环","从 22 秒起步，让第三轮普通攻击出现在原先的截止线以后。",5,l=>new TopicRotation(l),[
      new("opening","把起手和循环分开","让凯亚只在起手施放元素战技。在循环区连续普通攻击 3 次。","调整两行的分区，再改 A 行次数。次数只控制这一行。","faq/loop"),
      new("pause","把等待放进循环区","在每轮普通攻击后加入 600 帧等待，再把循环次数改为 3。","点「＋ 等待」，把它放到循环区末尾。10 秒对应 600 帧。","action/wait"),
      new("run","让第三轮也打满","延长统计时间，再运行模拟。要在 22 秒后看见完整的第三轮普通攻击。","等待也会占用统计时间。可以先填 32 秒，再运行并数一数命中。","faq/loop"),
      new("late","找到 22 秒以后的命中","在时间轴上选择 22 秒之后任意一次普通攻击命中，查看帧号与伤害。","点击下方竖线，或用「下一次命中」和列表里的命中帧。","doc/排轴与逐帧/0")
    ]);
    int E=>Int("e",0,2,1);
    int A=>Int("a",0,2,1);
    int CountA=>Int("times",1,5,1);
    int Wait=>Int("frames",1,1200,60);
    int W=>Int("zone",0,2,1);
    int Turns=>Int("turns",1,6,1);
    int End=>Int("duration",1,90,22);
    bool Added=>Flag("add");
    bool Opening=>E==0&&A==1&&CountA==3;
    bool Pausing=>Opening&&Added&&W==1&&Wait==600&&Turns==3;
    string Signature=>$"{E}/{A}/{CountA}/{(Added?W:-1)}/{(Added?Wait:0)}/{Turns}/{End}";
    J Report=>State["version"].Str()==Signature?State["result"]:null;
    int Picked=>State["focus"].I(-1);
    Hit[] List=>Report==null?[]:Hits(Report,"凯亚");
    Hit Late=>List.FirstOrDefault(h=>h.Frame>1320&&h.Frame==Picked);
    bool Complete=>Pausing&&End>22&&Report!=null&&Report["end"].I()==End*60&&List.Length==10&&List.Count(h=>h.Frame>1320)==3&&
      Segments(Report).Count(b=>b.Tag=="A×3")==3;
    readonly Border output=Block(null,PanelBg,6);
    Timeline timeline;TextBlock focus;
    Obj Draft(){
      var plan=Lab.Catalog["presets"].AsArray().First(p=>p["team"].AsArray().Count==1&&p["team"][0]["id"].Str()=="kaeya").Copy().AsObject();
      plan["title"]="专题 · 一次起手与三轮普攻";plan["fixedSeed"]=44147;plan["iterations"]=1;
      plan["duration"]=End;plan["cycles"]=Turns;
      var rows=new List<Obj>{ActionRow("skill",zone:E),ActionRow("attack",CountA,A)};
      if(Added)rows.Add(ActionRow("wait",Wait,W));
      plan["steps"]=new Arr(rows.OrderBy(x=>x["zone"].I()).Cast<J>().ToArray());
      return plan;
    }
    internal override void Begin(){Lab.SetPlan(Draft());}
    string Measured=>Report==null?"运行后显示实测结果。":
      $"{End} 秒　 ·　共 {List.Length} 次命中　 ·　22 秒后 {List.Count(h=>h.Frame>1320)} 次";
    internal override LessonVerdict Evaluate(string step)=>step switch{
      "opening"=>Need(Opening,"元素战技只做一次，普通攻击每轮做 3 次。",
        E!=0?"当前元素战技没有放在起手。":A!=1?"请把普通攻击移到循环区。":$"当前每轮普通攻击 {CountA} 次，目标为 3 次。"),
      "pause"=>Need(Pausing,"循环区已设为「A × 3 → 等待 600 帧」，重复 3 轮。",
        !Opening?"先保留起手 E 和循环区 A × 3。":!Added?"还没有等待动作。":W!=1?"让等待跟随每一轮。":Wait!=600?$"等待 {Wait} 帧，距目标还差 {Math.Abs(600-Wait)} 帧。":$"目前重复 {Turns} 轮，目标为 3 轮。"),
      "run"=>Need(Complete,Measured,!Pausing?"检查动作分区、等待和循环次数。":End<=22?"当前限时不超过 22 秒。":Report==null?"当前设置尚未模拟。":Measured+"　请再延长统计时间。"),
      _=>Need(Complete&&Late!=null,Summary(),!Complete?"先重算完整的三轮动作。":Picked<0?"请在时间轴定位一次命中。":$"当前 F{Picked}，请选择 F1320 之后的命中。")
    };
    internal override string Summary()=>Late is {} h?$"{Measured}。所选 F{h.Frame}，{h.Skill}造成 {h.Amount} 点伤害。":Measured;
    async Task RunAxis(CancellationToken ct){
      var sign=Signature;var plan=Draft();
      var result=await Lab.SimulateAsync(plan,ct);
      ct.ThrowIfCancellationRequested();if(sign!=Signature)return;
      Lab.SetPlan(plan);
      State["version"]=sign;State["result"]=Strip(result);State["focus"]=-1;
      Display();
    }
    void SelectFrame(int f){
      if(!Lab.Active||Report==null)return;
      State["focus"]=f;timeline.Center(f);
      var h=List.FirstOrDefault(h=>h.Frame==f);
      focus.Text=HintFrame(f)+(h==null?"　该帧没有命中。":$"　{h.Skill}　{h.Amount} 点");
      Lab.Changed();
    }
    void Display(){
      if(Report==null){
        Anchor("late",Lab.Find("run"));
        output.Child=Para("上排显示动作条，下排显示出伤。统计截止帧为 F"+End*60+"。");
        Tell(State["result"]==null?"编辑动作后点「运行模拟」。":"设置已更改，旧时间轴已隐藏，请重算。",true);return;
      }
      var hits=List;
      timeline=Axis(Report,"凯亚",Palette["cryo"],SelectFrame);
      var late=hits.Where(h=>h.Frame>1320).ToArray();
      var shortcuts=Wrap(T("22 秒后",Dim));
      foreach(var h in late)shortcuts.Children.Add(Command("hit."+h.Frame,"F"+h.Frame,()=>SelectFrame(h.Frame)));
      if(late.Length==0)shortcuts.Children.Add(Para("没有命中",Gold));
      focus=Para("点按下方出伤竖线可定位。",Blue);
      output.Child=Col(Wrap(Command("previous","上次命中",()=>{
        if(hits.Length>0)SelectFrame((hits.LastOrDefault(h=>h.Frame<Picked)??hits[^1]).Frame);
      }),Command("next","下一次命中",()=>{
        if(hits.Length>0)SelectFrame((hits.FirstOrDefault(h=>h.Frame>Picked)??hits[0]).Frame);
      }),focus),timeline,Anchor("late",shortcuts));
      if(Picked>=0&&Picked<=End*60)SelectFrame(Picked);
      Tell(Measured,!Complete);
    }
    protected override UIElement Draw(){
      string[] zones=["起手","循环区","收尾"];
      var list=Col(Heading("凯亚  ·  动作编辑器","从上到下按起手、循环区和收尾执行，同区内按行号执行。"));
      var opening=Choice("e","元素战技分区",zones,1,Display,100);
      list.Children.Add(Wrap(Anchor("opening",opening),T("1   E   元素战技 · 霜袭",Blue),T("一次",Dim)));
      list.Children.Add(Wrap(Choice("a","普通攻击分区",zones,1,Display,100),T("2   A   普通攻击",Blue),Count("times","普攻次数",1,5,1,Display),T("次",Dim)));
      void Change(){State["add"]=!Added;Redraw();Lab.Changed();}
      if(Added){
        list.Children.Add(Wrap(Choice("zone","等待分区",zones,1,Display,100),T("3   T   等待",Gold),
          Anchor("pause",Count("frames","等待帧数",1,1200,60,Display,116)),T("帧",Dim),Command("remove","移除等待",Change)));
      }else list.Children.Add(Wrap(Command("pause","＋ 等待",Change)));
      list.Children.Add(Heading("模拟条件","60 帧 = 1 秒　 ·　原截止线 F1320"));
      list.Children.Add(Wrap(T("循环次数",Dim),Count("turns","循环次数",1,6,1,Display),
        T("统计时间",Dim),Count("duration","统计秒数",1,90,22,Display),T("秒",Dim),Job("run","运行模拟",RunAxis)));
      Display();
      if(output.Parent is Panel old)old.Children.Remove(output);
      list.Children.Add(output);
      return Scroll(list);
    }
    internal override async Task Demonstrate(string step,CancellationToken ct){
      State["e"]=0;State["a"]=1;State["times"]=3;
      if(step=="opening")return;
      State["add"]=true;State["zone"]=1;State["frames"]=600;State["turns"]=3;
      if(step=="pause")return;
      State["duration"]=32;await RunAxis(ct);
      if(step=="late")SelectFrame(List.First(h=>h.Frame>1320).Frame);
    }
    internal override async Task Verify(CancellationToken ct){
      State["duration"]=22;await RunAxis(ct);
      Require(!Complete&&List.All(h=>h.Frame<=1320),"22 秒时仍应被截止。");
      State["duration"]=45;await RunAxis(ct);Require(Complete,"45 秒替代路径也应完成。");
      State["zone"]=2;Require(!Complete&&Report==null,"收尾等待不应冒充循环等待。");
    }
  }
}
