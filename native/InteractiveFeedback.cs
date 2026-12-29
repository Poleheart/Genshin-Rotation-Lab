namespace Rotation;
using static InteractiveFeedback;
using Popup=Rotation.InteractiveFeedback.Popup;

partial class MainWin {
 sealed partial class InteractivePane {
  Button FeedbackTool(){
   Button button=null;
   void Update(){
    Current(button,map.ShowFeedback);
    button.ToolTip=map.ShowFeedback?"隐藏伤害、元素反应、生命变动和角色旁的普攻提示":"显示伤害、元素反应、生命变动和角色旁的普攻提示";
    System.Windows.Automation.AutomationProperties.SetName(button,"战斗跳字，"+(map.ShowFeedback?"已开启":"已关闭"));
   }
   button=Tool("跳字",()=>{map.ShowFeedback=!map.ShowFeedback;Update();map.InvalidateVisual();});
   Update();return button;
  }
 }

 sealed partial class InputMap {
  internal bool ShowFeedback=true;
  const double Rise=17;
  // Cache glyph outlines only, never an engine, an event's anchor, or a frame.
  // The two brushes resolve through the user's battle and accessibility palette.
  readonly record struct GlyphKey(string Number,string Caption,string Color,string Accent,bool Crit);
  sealed record Glyph(DrawingGroup Drawing,Size Size);
  readonly Dictionary<GlyphKey,Glyph> textCache=[];
  readonly List<(DrawingGroup ink,Point at,double opacity)> numbers=new(12);
  int textRevision=-1;
  double textDpi;

  internal static string Quantity(Popup item){
   if(item.Hit.Type==Kind.Evade)return "规避";
   if(item.Amount<=0)return "";
   var sign=item.Hit.Type switch{Kind.Heal=>"+",Kind.Hurt or Kind.Drain=>"−",_=>""};
   return sign+(item.Amount<.01?"<0.01":item.Amount<1?item.Amount.ToString("0.##",CultureInfo.InvariantCulture):F(item.Amount));
  }
  internal static string Caption(Popup item,bool previousFrame=false){
   var h=item.Hit;
   string actor=h.Actor>=0?(h.Actor+1)+"号 · ":"";
   var label=h.Type switch {
    Kind.Damage when h.Slot==1&&h.Wave>0=>"本体",
    Kind.Shield=>"削盾",Kind.Duck=>h.Slot>=2?"小鸭 "+(h.Slot-1):"小鸭",Kind.Recoil=>h.Wave>0?"撞击返伤":"反噬",
    Kind.Heal=>actor+"治疗",Kind.Hurt=>actor+"受击",Kind.Drain=>actor+"流失",Kind.Absorb=>actor+"护盾吸收",_=>""
   };
   var caption=string.Join("  ",new[]{label,h.Reaction,h.Crit?"暴击":"",item.Parts>1?item.Parts+"段合计":""}.Where(s=>!string.IsNullOrEmpty(s)));
   return previousFrame?"F"+h.Frame+(caption==""?"":"\n"+caption):caption;
  }
  static string NumberColor(InteractiveFeedback.Strike h)=>h.Type switch{
   Kind.Heal or Kind.Evade=>"@battle.ally",Kind.Hurt or Kind.Drain=>"@battle.enemy",
   Kind.Absorb or Kind.Shield=>Aim,Kind.Recoil=>"@battle.hit",
   _=>BattleColors.Element(h.Element)
  };
  Glyph TextFor(Popup item,bool previousFrame){
   var hit=item.Hit;
   string tint=NumberColor(hit);
   var key=new GlyphKey(Quantity(item),Caption(item,previousFrame),tint,BattleColors.Reaction(hit.Reaction)??(hit.Crit?"@battle.hit":tint),hit.Crit);
   if(textCache.TryGetValue(key,out var glyph))return glyph;
   if(textCache.Count>=128)textCache.Clear();
   FormattedText Text(string value,double size,string color)=>new(value,CultureInfo.InvariantCulture,
    FlowDirection.LeftToRight,heavy,PreferenceTheme.TypeSize(size),B(color),textDpi);
   var number=Text(key.Number,hit.Crit?23:18,key.Color);
   // Keep the timestamp in its own row so a crowded group of targets still fits.
   var titles=key.Caption.Split('\n',StringSplitOptions.RemoveEmptyEntries)
    .Select((s,i)=>i==0&&previousFrame?Text(s,10,Dim):Text(s,11.5,key.Accent)).ToArray();
   double width=Math.Ceiling(titles.Aggregate(number.Width,(w,x)=>Math.Max(w,x.Width)))+6;
   double top=titles.Sum(t=>Math.Ceiling(t.Height));
   double height=top+(key.Number==""?0:Math.Ceiling(number.Height))+5;
   DrawingGroup group=new();
   using(var ink=group.Open()){
    void Line(FormattedText ft,double y){
     Point at=new((width-ft.Width)*.5,y+2);
     var halo=new Pen(B(Floor),3.5){LineJoin=PenLineJoin.Round};
     ink.DrawGeometry(null,halo,ft.BuildGeometry(at));
     ink.DrawText(ft,at);
    }
    double offset=0;
    foreach(var title in titles){Line(title,offset);offset+=Math.Ceiling(title.Height);}
    if(key.Number!="")Line(number,top);
   }
   group.Freeze();
   return textCache[key]=new(group,new(width,height));
  }

  internal void DrawFeedback(DrawingContext dc,IReadOnlyList<Popup> events,int frame,Rect bounds,List<Rect> busy){
   numbers.Clear();
   if(!ShowFeedback||events.Count==0||bounds.Width<80||bounds.Height<32)return;
   double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   if(textRevision!=PreferenceTheme.Revision||dpi!=textDpi){
    textCache.Clear();textRevision=PreferenceTheme.Revision;textDpi=dpi;
   }
   bool dense=bounds.Height<135&&events.Count>2;
   for(int i=events.Count-1;i>=0&&numbers.Count<12;i--){
    var item=events[i];var hit=item.Hit;
    int age=frame-hit.Frame;
    if(age<0||age>=Life)continue;
    var p=Screen(hit.At);
    if(p.X<0||p.Y<0||p.X>ActualWidth||p.Y>ActualHeight)continue;
    // A paused review can still show the previous arrow's number while the
    // next attack is winding up. Do not attribute old damage to the new input.
    var glyph=TextFor(item,age>0&&pane?.desk?.Recording!=true);
    if(glyph.Size.Height>bounds.Height)continue;
    double rise=Math.Min(Rise,bounds.Height-glyph.Size.Height);
    // Reserve the whole rise in one pass. Arrowheads, slot labels and hostile
    // warnings take priority. Extra hits must not push text through them.
    var envelope=new Size(glyph.Size.Width,glyph.Size.Height+rise);
    double y=Math.Clamp(p.Y-envelope.Height/2,bounds.Top,Math.Max(bounds.Top,bounds.Bottom-envelope.Height));
    Point anchor=new(Math.Clamp(p.X,bounds.Left,bounds.Right),y+envelope.Height/2);
    // Close to the player a large boss and multiple tells often reserve the
    // entire vertical strip. Expand sideways before dropping a second value.
    Rect box=Rect.Empty;Point? leader=null;
    for(int gap=hit.Target==0?44:25;gap<=Math.Min(360,bounds.Width);gap+=30){
     if(MapCaptions.Place(anchor,gap,envelope,bounds,busy,out box,out leader))break;
    }
    if(box.IsEmpty)continue;
    double t=age/(double)Life,opacity=Math.Min(1,(Life-age)/14d);
    numbers.Add((glyph.Drawing,new Point(box.Left,box.Top+rise*(1-t)*(1-t)),opacity));
    if(!dense){
     var color=NumberColor(hit);
     if(leader is Point tail&&(tail-p).Length>26){
      var dir=tail-p;dir.Normalize();
      dc.DrawLine(PenFor(color,1,(int)(opacity*110)),p+dir*13,tail);
     }
     if(age<10){
      double r=11+age*1.2;
      dc.DrawEllipse(null,PenFor(color,1.5,190-age*17),p,r,r);
     }
    }
   }
   // Draw all text last so other contacts' stems never cross a number.
   foreach(var item in numbers){
    dc.PushOpacity(item.opacity);
    dc.PushTransform(new TranslateTransform(item.at.X,item.at.Y));
    dc.DrawDrawing(item.ink);
    dc.Pop();dc.Pop();
   }
  }
 }
}
