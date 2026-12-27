using System.Windows.Shapes;

namespace Rotation;

sealed partial class BlueprintPane {
  readonly StackPanel nodeTools = new(), charTools = new();
  readonly WrapPanel effectsRow = new();
  readonly Canvas chart = new() { Width = 840, Height = 492, IsHitTestVisible = false };
  int talentIndex = 8, sweepIndex;

  void FitAbility() {
    double width = viewport.ActualWidth, height = viewport.ActualHeight;
    if (width <= 0 || height <= 0) return;
    double z = Math.Clamp(Math.Min((width - 36) / chart.Width, (height - 36) / chart.Height), .25, 1.35);
    scale.ScaleX = scale.ScaleY = z;
    shift.X = (width - chart.Width * z) / 2;
    shift.Y = (height - chart.Height * z) / 2;
    UpdateZoomText(); PersistView();
  }

  // Nominal event schedule only. Runtime cancellation and power thresholds
  // are evaluated in the engine, never inferred from the preview.
  void DrawAbility() {
    var a = s.Doc.Ability ??= new CharacterAbility();
    if (!world.Children.Contains(chart)) {
      world.Children.Add(chart);
      FitAbility();
    }
    chart.Children.Clear();
    charTools.Children.Clear();
    void Section(string title, string detail) {
      charTools.Children.Add(T(title, Blue, 13, true));
      charTools.Children.Add(Para(detail, Dim));
    }
    Section("重击  /  解算功率", $"每 12 帧增加 {a.HeatGain:0.#}，每束增加 {a.BeamGain:0.#}。一命起两项减半。");
    Section("功率过载", $"达到 99.5 后进入过载。持续按住时，经过 {a.OverdriveFirstTick} 帧开始过载扫射，每 24 帧一次。");
    Section("收尾与冷却", $"达到束数上限后 15 帧补满功率。期间施放元素战技会提前结算。停止重击后每 30 帧冷却，前台 {a.CoolActive:0.#}，后台 {a.CoolOffField:0.#}。");
    Section("编辑方法", "在右侧选择间隔序号或天赋等级，修改对应数值。点击「替换重击」后查看逐帧结果。");
    void Add(UIElement item, double x, double y) {
      Canvas.SetLeft(item,x); Canvas.SetTop(item,y); chart.Children.Add(item);
    }
    void Text(string v, double x, double y, string color = White, int size = 13, bool bold = false) {
      var t = T(v,color,size,bold); t.Margin = new Thickness(0); Add(t,x,y);
    }
    void BoxAt(double x,double y,double w,double h,string color) =>
      Add(new Rectangle { Width=w,Height=h,Fill=B(color),RadiusX=2,RadiusY=2 },x,y);
    BoxAt(0,0,840,222,"#262A31");
    Text("重击命中帧",20,16,White,17,true);
    Text("F1 起手  ·  无卡肉  ·  计划帧，提前过载或取消会截断后续命中",302,21,Dim,12);
    int first = 1 + a.Windup + a.FirstTick;
    int beams = Math.Max(a.MaxBeams,a.MaxBeamsC1);
    double dx = 698.0 / beams;
    for (int i = 0; i <= beams; i++) {
      double x = 104 + dx * i;
      BoxAt(x,70,1,108,"#454B56");
      Text("F" + (first + i*a.BeamRate),x-16,49,Dim,12);
    }
    void Track(string label, int count, int y, string color) {
      Text(label,18,y-9,color,13,true);
      BoxAt(104,y,698,1,"#535C6B");
      for (int i=1;i<=count;i++) BoxAt(100+i*dx,y-9,9,18,color);
    }
    Track("零命射线",a.MaxBeams,89,Blue);
    Track("一命射线",a.MaxBeamsC1,128,Green);
    Track("扫射",0,167,Gold);
    double last = -1;
    for (int f=0,i=0; f<=beams*a.BeamRate; f+=a.SweepIntervals[i++%24]) {
      double x=104+f*dx/a.BeamRate;
      if (x-last>=2) { BoxAt(x-1,160,3,14,Gold); last=x; }
    }
    Text($"扫射间隔   {sweepIndex+1} / 24    ·    {a.SweepIntervals[sweepIndex]} 帧",18,191,Gold,12);
    Text("起手 " + a.Windup + " 帧    +    首次扫射 " + a.FirstTick + " 帧    ·    射线间隔 " + a.BeamRate + " 帧",488,191,Dim,12);
    BoxAt(0,236,840,256,"#262A31");
    Text("普通攻击天赋倍率",20,253,White,17,true);
    Text($"Lv. {talentIndex+1}",363,255,White,14,true);
    Text($"冷凝射线   {a.BeamMult[talentIndex]*100:0.###}%",470,255,Blue,14,true);
    Text($"扫射   {a.SweepMult[talentIndex]*100:0.###}%",685,255,Gold,14,true);
    double top = Math.Max(1,Math.Ceiling(Math.Max(a.BeamMult.Max(),a.SweepMult.Max())*2)/2);
    for(int i=0;i<=4;i++){
      Text($"{top*25*i:0.#}%",18,439-37*i,Dim,11);
      BoxAt(79,446-37*i,724,1,"#404752");
    }
    for(int i=0;i<15;i++){
      double x=90+i*50;
      if (i==talentIndex) BoxAt(x-16,289,32,190,"#415468");
      Text((i+1).ToString(),x-6,455,i==talentIndex?White:Dim,12);
    }
    void Curve(List<double> values,string color) {
      var line = new Polyline { Stroke = B(color), StrokeThickness = 2 };
      Add(line,0,0);
      for(int i=0;i<15;i++) {
        double x=90+i*50,y=446-148*values[i]/top;
        line.Points.Add(new Point(x,y));
        int r=i==talentIndex?5:3;
        Add(new Ellipse { Width=2*r,Height=2*r,Fill=B(color) },x-r,y-r);
      }
    }
    Curve(a.BeamMult,Blue); Curve(a.SweepMult,Gold);
  }
}
