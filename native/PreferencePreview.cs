namespace Rotation;

internal sealed record PreviewFrame(int Frame,string[] Names,string[] Colors,Hit[] Hits,double[] Damage,string Action);
partial class MainWin {
  internal PreviewFrame PreferenceSample(){
    if(result?["frames"] is not Arr rows||rows.Count==0)return new(0,[],[],[],[0],"尚未模拟");
    int frame=Math.Clamp(current,0,rows.Count-1);
    int start=Math.Max(0,frame-120),end=Math.Min(rows.Count-1,frame+120);
    return new(frame,chart.Names.ToArray(),chart.Colors.ToArray(),chart.Hits.Where(h=>h.Frame==frame).Take(4).ToArray(),
      Enumerable.Range(start,end-start+1).Select(i=>rows[i][6].D()).ToArray(),rows[frame][1].Str());
  }
}

// A stable slice from the currently displayed sample. Never seek or rerun
// combat while a preference is being edited.
internal sealed class PreferencePreview:Border {
  readonly PreviewFrame sample;
  internal PreferencePreview(PreviewFrame sample){
    this.sample=sample;Padding=M(10,9);Background=B(Back);Refresh();
  }
  internal void Refresh(){
    var frame=sample.Frame;
    var title=Wrap(T("同帧预览",White,15,true),T("F"+frame+"　"+(frame/60d).ToString("0.000")+" 秒",Blue,12));
    var names=Col();
    for(int i=0;i<sample.Names.Length;i++){
      var actor=T($"{i+1}　  {sample.Names[i]}",sample.Colors[i],13,true);
      names.Children.Add(actor);
    }
    var hits=Col();
    foreach(var hit in sample.Hits){
      var line=T("",White,12);
      BattleColors.Highlight(line.Inlines,$"{hit.Who}　{hit.Reaction}　{PreferenceTables.Damage(hit.Damage,1)}");
      hits.Children.Add(line);
    }
    if(sample.Hits.Length==0)hits.Children.Add(T("本帧没有命中",Dim,12));
    var reaction=BattleColors.Reaction("月绽放");
    var preview=Col(T("队伍　·　"+sample.Action,Dim,12,true),names,T("反应记录",Dim,12,true),hits,
      Wrap(T("示例色",Dim,11),T("水元素",Palette["hydro"],12,true),T(PreferenceTheme.Shapes?"■ 月绽放":"月绽放",reaction,12,true)),
      T("累计伤害　·　前后各 2 秒",Dim,12,true),new SampleVisual(sample,false),
      T("蓝图连线示例",Dim,12,true),new SampleVisual(sample,true));
    preview.LayoutTransform=new ScaleTransform(Preferences.Current.Number("appearance.scale")/100d,Preferences.Current.Number("appearance.scale")/100d);
    var scroll=Scroll(preview);scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
    Child=Docked(scroll,Block(title,Bar,6),Block(Para("随主窗口一起预览。颜色会按背景校正，确保文字可读。"),Back,4));
  }
  sealed class SampleVisual:FrameworkElement {
    readonly PreviewFrame sample;
    readonly bool canvas;
    internal SampleVisual(PreviewFrame source,bool blueprint){
      sample=source;canvas=blueprint;Width=208;Height=blueprint?82:88;HorizontalAlignment=HorizontalAlignment.Left;Margin=M(4,4);
    }
    protected override void OnRender(DrawingContext dc){
      dc.DrawRectangle(B(Back),null,new Rect(RenderSize));
      dc.PushTransform(new ScaleTransform(Width/227,1));
      if(canvas){
        dc.DrawRectangle(BlueprintPane.PreviewGrid(),null,new Rect(RenderSize));
        var ink=B("@canvas.selection");
        var border=new Pen(ink,1.6);
        dc.DrawRoundedRectangle(B(Bar),border,new(12,14,62,42),4,4);
        dc.DrawRoundedRectangle(B(Bar),new Pen(B(Line),1.6),new(148,27,62,40),4,4);
        double r=Preferences.Current.Number("canvas.port")*.5;
        Point a=new(74,35),b=new(148,47);
        var arc=new PathGeometry([new PathFigure(a,[new BezierSegment(new(125,35),new(99,47),b,true)],false)]);
        dc.DrawGeometry(null,new Pen(B(Gold),1.85*PreferenceTheme.WireScale),arc);
        dc.DrawEllipse(B(Gold),null,a,r,r);dc.DrawEllipse(B(Gold),null,b,r,r);dc.Pop();
        return;
      }
      int n=sample.Damage.Length;
      double min=sample.Damage.Min(),max=sample.Damage.Max();
      Point At(int i)=>new(6+214*i/Math.Max(1d,n-1),75-61*(sample.Damage[i]-min)/Math.Max(1,max-min));
      var stroke=new Pen(B(Palette["hydro"]),1.8);
      for(int i=1;i<n;i++)dc.DrawLine(stroke,At(i-1),At(i));
      dc.DrawLine(new Pen(B("@battle.curve"),1.3){DashStyle=DashStyles.Dash},new(6,38),new(220,38));
      var point=At(Math.Clamp(sample.Frame,0,Math.Min(120,n-1)));
      dc.DrawLine(new Pen(B("@timeline.cursor"),1.4),new(point.X,4),new(point.X,82));
      dc.DrawEllipse(B("@timeline.cursor"),new Pen(B(Back),1),point,4,4);dc.Pop();
    }
  }
}
