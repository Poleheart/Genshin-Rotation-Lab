using System.ComponentModel;

namespace Rotation;

partial class MainWin {
 // Keep the grid, its column widths, current cell and sort attached while
 // seeking. Rows are identified by party position, not the current sort.
 internal sealed class FrameMember(int actor,string name):INotifyPropertyChanged {
   public event PropertyChangedEventHandler PropertyChanged;
   public int Actor=>actor;
   public string Who=>name;
   public string Health {get;private set;}
   public string Energy {get;private set;}
   public string Cooldowns {get;private set;}
   public string Stats {get;private set;}
   public string Rates {get;private set;}
   static string Read(J row,int index)=>Math.Round((decimal)row[index].D(),2,MidpointRounding.AwayFromZero).ToString("F2",CultureInfo.InvariantCulture);
   void Notify(string key)=>PropertyChanged?.Invoke(this,new(key));
   internal void Update(J u){
     string hp=$"{F(u[0].D())} / {F(u[1].D())}",energy=$"{u[2].D():0.#} / {u[3]}";
     string cds=$"{u[4]}f ×{u[6]} / {u[5]}f";
     string stats=Read(u,8)+" · "+Read(u,9)+" · "+F(u[10].D());
     string rates=Read(u,11)+" · "+Read(u,12)+" · "+Read(u,13);
     if(Health!=hp){Health=hp;Notify(nameof(Health));}
     if(Energy!=energy){Energy=energy;Notify(nameof(Energy));}
     if(Cooldowns!=cds){Cooldowns=cds;Notify(nameof(Cooldowns));}
     if(Stats!=stats){Stats=stats;Notify(nameof(Stats));}
     if(Rates!=rates){Rates=rates;Notify(nameof(Rates));}
   }
 }

 sealed class FrameResourceRow {
   readonly WrapPanel items=Wrap();
   readonly string color;
   int count;
   internal readonly DockPanel Panel;
   internal FrameResourceRow(string who,string color){
     this.color=color;
     var title=T(who,color,12,true);
     title.Width=PreferenceTheme.TypeSize(75);title.ToolTip=who;title.VerticalAlignment=VerticalAlignment.Top;
     Panel=Docked(items,left:title);
   }
   internal void Add(string text,string tip,bool skill=false){
     if(items.Children.Count==count)items.Children.Add(T("",White,12));
     var item=(TextBlock)items.Children[count++];
     item.Text=text;item.ToolTip=tip;item.Foreground=B(skill?color:White);
     item.FontWeight=skill?FontWeights.SemiBold:FontWeights.Normal;
   }
   internal void Finish(){
     if(count<items.Children.Count)items.Children.RemoveRange(count,items.Children.Count-count);
     Panel.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
     count=0;
   }
 }

 // Each host owns a single current view. No history of frames or JSON
 // snapshots is kept, even if several layouts are cached.
 sealed class FrameDisplay:StackPanel {
   internal readonly long Report;
   internal readonly int Theme=PreferenceTheme.Revision;
   internal readonly FrameMember[] Members;
   internal readonly FrameResourceRow[] Rows;
   internal readonly TextBlock Position=T("",Blue,14,true),Active=T("",White,13,true),Action=T(""),
     Stamina=T(""),Swap=T(""),Damage=FrameDamageLabel(0,false),Total=FrameDamageLabel(0,true),
     Targets=Para("",White),Stars=Para("",White),Shields=Para("",Gold),NoteCount=T("",Dim,12,true),Notes=Para("",White);
   internal readonly StackPanel Hits=Col(),Effects=Col();
   internal readonly Button Zeros,Expand;
   internal int Frame=-1;
   internal bool Expanded,ShowZeros;
   internal string TargetText,StarText;
   internal FrameDisplay(MainWin w,Border host,EffectVisibility settings){
     Report=w.reportRevision;
     Children.Add(Block(Wrap(Position,Active,Action,Stamina,Swap,Damage,Total),"#283342",3));
     Members=Enumerable.Range(0,w.chart.Names.Length).Select(i=>new FrameMember(i,w.Who(i))).ToArray();
     Rows=[new("全队",Dim),..Members.Select(m=>new FrameResourceRow(m.Who,w.chart.Colors[m.Actor]))];
     foreach(var row in Rows)Children.Add(row.Panel);
     Zeros=QuietAction("",()=>{
       settings.ShowZeros=!settings.ShowZeros;w.DrawFrame(host);w.SaveWorkspace();
     },"切换当前分区的零值资源。角色完整属性、本帧 JSON 和全帧 CSV 始终保留所有值。");
     WorkspaceControl(Zeros,"frame.zeros","显示或收起零值资源");
     Children.Add(Docked(Targets,right:Zeros));
     Children.Add(Stars);Children.Add(Shields);
     var grid=Table(("角色","Who",95),("生命值","Health",144),("能量","Energy",86),("战技 / 爆发","Cooldowns",113),("攻击 · 防御 · 精通","Stats",199),("充能 · 暴击率 · 暴伤 %","Rates",183));
     grid.EnableRowVirtualization=false;
     BattleColumn.UseRoster(grid,w.reportInitials.Count==0?StepInitials(w.chart.Names):w.reportInitials);
     grid.Height=50+PreferenceTheme.RowHeight*Members.Length;
     grid.ItemsSource=Members;
     grid.MouseDoubleClick+=(_,_)=>{
       if(grid.SelectedItem is not FrameMember row||w.result==null||w.reportRevision!=Report)return;
       var u=w.result["frames"][Frame][7][row.Actor];
       w.Info(row.Who+" · F"+Frame,string.Join("\n",attributes.Select((l,j)=>l+"   "+u[j]))+"\n\n"+w.Resources(u)+"\n\n"+w.Effects(u,Frame));
     };
     Children.Add(grid);
     Expand=QuietAction("",()=>{settings.Expanded=!settings.Expanded;w.DrawFrame(host);w.SaveWorkspace();},emphasis:true);
     Children.Add(Wrap(Expand,QuietAction("核对开局面板",()=>new PanelCheckDesk(w,w.actual).View.ShowDialog()),
       QuietAction("本帧 JSON",w.ExportFrame),T("双击队员查看完整属性",Dim,11)));
     Children.Add(Effects);Children.Add(Hits);Children.Add(NoteCount);Children.Add(Notes);
   }
 }

 void DrawFrame(Border frameBody,bool standalone=false){
   if(result==null)return;
   var settings=frameEffects.GetOrCreateValue(frameBody);
   var view=frameBody.Child as FrameDisplay;
   if(view==null||view.Report!=reportRevision||view.Theme!=PreferenceTheme.Revision)
     view=new(this,frameBody,settings);
   else if(view.Frame==current&&settings.Expanded==view.Expanded&&settings.ShowZeros==view.ShowZeros)return;
   var x=result["frames"][current];int active=x[0].I();
   var skills=FrameSkills.At(current,x);
   view.Frame=current;view.Expanded=settings.Expanded;view.ShowZeros=settings.ShowZeros;
   view.Position.Text="F"+current;
   view.Active.Text=Who(active);view.Active.Foreground=B(chart.Colors[active]);
   view.Action.Text=skills.Caption;
   view.Action.ToolTip=skills.Primary is {} stance?$"{stance.Name}  {stance.Range}\n当前动画  {x[1]} · 第 {current-x[2].I()+1} 帧":null;
   view.Stamina.Text="体力 "+x[3];view.Swap.Text="切人 "+(x[4].I()==0?"就绪":x[4]+"帧");
   view.Damage.Text="当帧 "+PreferenceTables.Damage(x[5].D(),1);
   view.Total.Text="累计 "+PreferenceTables.Damage(x[6].D());
   FrameResources(view,x,skills);
   string stars=x[10].AsArray().Count==0?"":Stars(x);
   if(stars!=view.StarText){
     view.StarText=stars;view.Stars.Inlines.Clear();Display(view.Stars,stars!="");
     if(stars!="")BattleColors.Highlight(view.Stars.Inlines,stars);
   }
   var shields=Shields(x[9]);
   view.Shields.Text=shields;Display(view.Shields,shields!="");
   foreach(var row in view.Members)row.Update(x[7][row.Actor]);
   view.Expand.Content=view.Expanded?"▾ 收起状态":"▸ 状态与增益";
   if(view.Expanded){
     foreach(var row in view.Members){
       if(row.Actor>=view.Effects.Children.Count)view.Effects.Children.Add(Para("",chart.Colors[row.Actor]));
       ((TextBlock)view.Effects.Children[row.Actor]).Text=row.Who+"    "+Effects(x[7][row.Actor],current);
     }
   }else if(view.Effects.Children.Count!=0)view.Effects.Children.Clear();
   FrameDetails(view);
   if(frameBody.Child!=view)frameBody.Child=view;
 }

 void FrameDetails(FrameDisplay view){
   if(view.Hits.Children.Count>0)view.Hits.Children.Clear();
   foreach(var hit in FrameHits(current)){
     var btn=Btn("",()=>InspectHit(hit));btn.Background=B("#283342");
     var line=T("",White,13);BattleColors.AddName(line.Inlines,hit.Who,true);
     BattleColors.Highlight(line.Inlines,$"   {hit.Skill}   {hit.Reaction}   ");
     line.Inlines.Add(PreferenceTheme.Ink(hit.DisplayLabel,hit.Separate?Blue:hit.Kind=="feedback"?Gold:Green));
     btn.Content=line;view.Hits.Children.Add(btn);
   }
   var notes=FrameEvents(current).OrderByDescending(e=>e.Kind=="草种子"||e.Kind=="星烁反应").ToArray();
   view.NoteCount.Text="本帧事件   "+notes.Length;
   var lines=view.Notes.Inlines;
   if(lines.Count!=0)lines.Clear();
   Display(view.Notes,notes.Length>0);
   foreach(var a in notes){
     if(lines.Count>0)lines.Add(new System.Windows.Documents.LineBreak());
     BattleColors.AddName(lines,a.Who);
     BattleColors.Highlight(lines,$"   {a.Kind}   {a.Desc}");
   }
 }
}
