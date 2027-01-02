namespace Rotation;

sealed partial class FieldScene {
 internal readonly record struct EnigmaEvent(int Frame,FieldTrack Track,int Count);
 internal EnigmaEvent[] Enigmas {get;private set;}=[];
 void IndexEnigmas(){
   var events=new List<EnigmaEvent>();
   foreach(var t in Tracks){
     if(t.Kind=="manifest"){
       events.Add(new(t.Start,t,0));
       // E can manifest without a damage row. Only match the owner's
       // same-frame circle at this center, never a teammate's adjacent hit.
       var center=t.At(t.Start).Center;
       var matches=At(t.Start).Where(a=>!a.Hostile&&a.Actor==t.Owner&&a.Manifest==null&&
         a.Shape is {Kind:"circle"}&&(a.Shape.Center-center).LengthSquared<1e-8).ToArray();
       var attack=matches.FirstOrDefault(a=>a.Name==t.Name);
       if(attack==null&&matches.Where(a=>a.Aura).ToArray() is [var aura])attack=aura;
       if(attack!=null)attack.Manifest=t;
     }
     if(t.Kind!="enigma")continue;
     int before=0;
     foreach(var p in t.Steps){
       if(p.Count>before)events.Add(new(p.F,t,p.Count));
       before=p.Count;
     }
   }
   Enigmas=events.Where(x=>x.Frame<=Last).OrderBy(x=>x.Frame).ToArray();
 }
 internal int FirstEnigmaAt(int f){
   int lo=0,hi=Enigmas.Length;
   while(lo<hi){int mid=(lo+hi)/2;if(Enigmas[mid].Frame<f)lo=mid+1;else hi=mid;}
   return lo;
 }
}

partial class MainWin {
 sealed partial class BattlefieldPane {
   readonly Button enigmaButton;
   void RefreshEnigmas(){
     bool show=scene.Enigmas.Length>0&&ActualWidth>=355;
     enigmaButton.Visibility=show?Visibility.Visible:Visibility.Collapsed;
     if(!show)return;
     int f=map.Frame,n=0;
     bool now=false;
     foreach(var t in scene.Alive(f)){
       if(t.Kind=="enigma")n+=t.At(f).Count;
       if(t.Kind=="manifest")now=true;
     }
     enigmaButton.Content=$"元虚 ×{n} ▾";Light(enigmaButton,n>0||now);
   }
   internal void LocateEnigma(FieldScene.EnigmaEvent item){
     if(!settings.Objects){settings.Objects=true;ChangeLayers();}
     Go(item.Frame);
     map.Select(item.Track.Id,true);
   }
   void OpenEnigmas(){
     Pause();
     var snapshot=scene;
     var list=scene.Enigmas;
     var popup=new ContextMenu{PlacementTarget=enigmaButton,Placement=PlacementMode.Bottom};
     void Item(string title,int i){
       bool valid=i>=0&&i<list.Length;
       var button=new MenuItem{Header=title,IsEnabled=valid};
       if(valid)button.Click+=(_,_)=>{if(scene==snapshot)LocateEnigma(list[i]);};
       popup.Items.Add(button);
     }
     int at=scene.FirstEnigmaAt(map.Frame);
     Item("上一次生成或显化",at-1);
     Item("下一次生成或显化",scene.FirstEnigmaAt(map.Frame+1));
     popup.Items.Add(new Separator());
     int start=Math.Max(0,Math.Min(list.Length-15,at-6));
     for(int i=start;i<Math.Min(list.Length,start+15);i++){
       var ev=list[i];
       string name=ev.Count>0?$"生成   ·   现有 {ev.Count} 枚":"显化   ·   "+ev.Track.Name;
       Item($"{(ev.Frame==map.Frame?"●  ":"    ")}F{ev.Frame}   {ev.Frame/60d:0.00} 秒　{name}",i);
     }
     popup.IsOpen=true;
   }
 }
}

sealed partial class BattleMap {
 // These are guides around a shared point, never new colliders. A wider
 // outer ring keeps the manifestation visible on top of the enemy number.
 void EnigmaGlyph(DrawingContext dc,FieldTrack t,bool history=false){
   int f=history?t.Start:Frame;
   var p=Screen(t.At(f).Center);
   if(p.X< -30||p.Y< -30||p.X>ActualWidth+30||p.Y>ActualHeight+30)return;
   bool pending=t.Kind=="enigma";
   double r=pending?17:t.Name=="树下琴"?26:22;
   string color=Scene.Tint(t,f);
   bool focus=!history&&(Selected==t.Id||Hover==t.Id);
   var pen=Stroke(color,focus?2.5:1.6,history?130:245,history);
   if(!history)dc.DrawEllipse(null,Stroke("#0C1B31",4,192),p,r,r);
   dc.DrawEllipse(null,pen,p,r,r);
   if(!history){
     var mark=Stroke(focus?White:color,1.35);
     int n=pending?1:4;
     for(int i=0;i<n;i++){
        var axis=Normal(45+90*i);var cross=new Vector(-axis.Y,axis.X);
        var c=p+axis*r;
        Path(dc,[c-axis*5,c-cross*3,c+axis*5,c+cross*3],B(pending?"#143754":color),mark);
     }
     busy.Add(new Rect(p.X-r-3,p.Y-r-3,2*r+6,2*r+6));
   }
   if(Options.Names||focus){
     string text=history?$"{t.Name} · 余迹 F{f}":Scene.Caption(t,f);
     tags.Add((p,text,color,history?"":t.Id,!history,r+10));
   }
 }
 void EnigmaAfterimages(DrawingContext dc){
   if(!Options.Objects||Options.Hold==0||Scene.Enigmas.Length==0)return;
   int i=Scene.FirstEnigmaAt(Frame)-1;
   // Keep simultaneous forms together and label the time of the last
   // manifestation. Never put expired objects in hit-testing or the inspector.
   int last=-1;
   for(;i>=0;i--){
     var item=Scene.Enigmas[i];
     if(item.Frame<Frame-Options.Hold||last>=0&&last!=item.Frame)break;
     if(item.Track.Kind!="manifest")continue;
     last=item.Frame;
     EnigmaGlyph(dc,item.Track,true);
   }
 }
}
