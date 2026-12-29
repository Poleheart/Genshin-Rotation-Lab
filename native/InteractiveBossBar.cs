namespace Rotation;

partial class MainWin {
 sealed partial class InputMap {
  internal Rect BossBar {get;private set;}

  // The normal inspection panel is optional. Keep the two different health
  // pools and the condition for ending a phase readable on the canvas.
  void DrawBossBar(DrawingContext dc,double w,double h,bool aiming){
   BossBar=Rect.Empty;
   if(h<255||w<288||Desk.Plan?["monster"] is not Obj m)return;
   var row=pane.EnemyAt(1);
   if(row.At(2).Str()=="")return;
   bool duck=EncounterReadout.Duck(row),wave=EncounterReadout.Anchor(row);
   double hp=Math.Max(0,row[2].D()),max=row.At(12).D();
   if(max<=0)max=m["targetHP"].At(0).D(m["hp"].D());
   if(max<=0||!duck&&!wave&&m["targetHP"] is Arr {Count:>1})return;
   double width=Math.Min(w-32,480),x=(w-width)*.5,y=8+(aiming?21:0)+(Desk.Preview!=null?21:0);
   double line=Math.Ceiling(PreferenceTheme.TypeSize(12)*1.55);
   bool more=(duck||wave)&&hp>0;
   var rect=new Rect(x,y,width,line+17+(more?line+8:0));
   if(rect.Height>h*.29||rect.Bottom>h*.38||reserved.Any(r=>rect.IntersectsWith(r)))return;
   BossBar=rect;reserved.Add(rect);
   dc.DrawRoundedRectangle(Tint(Floor,234),PenFor(GridLine,1,190),rect,6,6);
   x+=12;y+=5;width-=24;
   var data=row.At(18);
   string name=duck?"重拳出击鸭":wave?"浪涛锚定者":pane.NativeName(m);
   string phase=hp<=0?"已击破":row.At(4).Str();
   if(duck&&hp>0&&row.At(7).I()==1&&width>=385)phase+=" · 小鸭干扰";
   double right=width*.29;
   bool wide=width>=385;
   Ink(dc,name+(phase==""?"":"  ·  "+phase),x,y+line*.5,White,12,true,max:width-right-4);
   string amount=wide?F(hp):$"{hp/max:P1}";
   Ink(dc,amount,rect.Right-12-right*.5,y+line*.5,hp<=0?Green:White,12,true,true,right);
   void Bar(double start,double top,double length,double factor,string color,double size){
    dc.DrawRoundedRectangle(Tint(GridLine,202),null,new Rect(start,top,length,size),2,2);
    double fill=length*Math.Clamp(factor,0,1);
    if(fill>0)dc.DrawRoundedRectangle(B(color),null,new Rect(start,top,fill,size),2,2);
   }
   y+=line+1;
   Bar(x,y,width,hp/max,Target,5);
   if(!more)return;
   y+=7;
   if(wave){
    var cap=Math.Max(1,data["cap"].D());
    var shieldMax=data["shieldMax"].D();
    string progress=$"豪胆 {row[3].D():0.#} / {cap:0}";
    if(shieldMax>0){
     progress+=wide?$"    蓝盾 {F(data["shield"].D())}    待反噬 {F(row[8].D())}":$"    蓝盾 {data["shield"].D()/shieldMax:P0}";
    }else if(data["drinking"].I()>0)progress+=$"    饮用还需 {HudTime(data["drinking"])}";
    else if(data["stunned"].I()>0)progress+=$"    麻痹剩余 {HudTime(data["stunned"])}";
    else if(data["drinkIn"].I()>=0)progress+=$"    下次饮用 {HudTime(data["drinkIn"])}";
    Ink(dc,progress,x,y+line*.5,shieldMax>0?Aim:Gold,11,true,max:width);
    if(shieldMax>0){
     Bar(x,y+line,width*.48,row[3].D()/cap,Gold,3);
     Bar(x+width*.5,y+line,width*.5,data["shield"].D()/shieldMax,Aim,3);
    }else Bar(x,y+line,width,row[3].D()/cap,Gold,3);
   }else if(row.At(7).I()==1){
    // One segment per active mechanism. Slots remain stable on redeployment.
    for(int i=0;i<5;i++){
     var child=pane.EnemyAt(i+2);var s=child.At(18);
     if(s==null)continue;
     double unit=width/5,start=x+i*unit;
     bool flight=s["collisionIn"].I()>0,done=child[4].Str()=="已撞击";
     double filled=flight||done?1:s["charged"].D()/Math.Max(1,s["needed"].D());
     var caption=done?"已撞":flight?"冲撞":$"{s["charged"].D():0.#}/{s["needed"]}";
     string color=done?Green:flight?Gold:Aim;
     Ink(dc,(wide?"鸭"+(i+1)+"  ":"")+caption,start+unit*.5,y+line*.5,color,11,true,true,unit-3);
     Bar(start+2,y+line,unit-4,filled,color,3);
    }
   }else{
    string time=row[5].I()>0?HudTime(row[5]):"";
    Ink(dc,(row[7].I()==0?"下次歼灭 ":"瘫痪剩余 ")+time+"    撞击返伤 "+F(data["feedback"].D()),x,y+line*.5,Aim,11,true,max:width);
   }
  }
  static string HudTime(J frames)=>$"{Math.Ceiling(frames.D()/6)/10:0.0} 秒";
 }
}
