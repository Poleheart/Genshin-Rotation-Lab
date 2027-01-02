namespace Rotation;

partial class MainWin {
 // Short forms are for the view only. Sorting, clipboard, tooltips and the
 // underlying plan all keep the original value.
 static Dictionary<string,string> StepInitials(IEnumerable<string> names){
   static IEnumerable<string> Units(string full){
     var stem=full.Split('·','（','(')[0].Trim();
     var units=StringInfo.GetTextElementEnumerator(stem);
     while(units.MoveNext()){
       var unit=units.GetTextElement();
       if(!string.IsNullOrWhiteSpace(unit))yield return unit;
     }
   }
   var choices=names.Distinct().ToDictionary(n=>n,n=>Units(n).Distinct().ToArray());
   var initials=choices.Values.Where(chars=>chars.Length!=0).GroupBy(chars=>chars[0]).ToDictionary(g=>g.Key,g=>g.Count());
   var usage=choices.Values.SelectMany(chars=>chars).GroupBy(c=>c).ToDictionary(g=>g.Key,g=>g.Count());
   var result=new Dictionary<string,string>();var taken=new HashSet<string>();
   // Reserve unambiguous initials before assigning characters to names with
   // a common prefix, so a shared surname never steals a teammate's initial.
   foreach(var (name,chars) in choices)
     if(chars.Length>0&&initials[chars[0]]==1){result[name]=chars[0];taken.Add(chars[0]);}
   foreach(var (name,chars) in choices){
     if(result.ContainsKey(name))continue;
     var label=chars.FirstOrDefault(c=>usage[c]==1&&!taken.Contains(c))??chars.FirstOrDefault(c=>!taken.Contains(c));
     if(label==null){
       int digit=1;while(taken.Contains(digit.ToString()))digit++;
       label=digit.ToString();
     }
     taken.Add(label);result[name]=label;
   }
   return result;
 }
 string ActionInitial(StepRow row){
   var key=row.Step["key"].Str();
   var code=db["actions"]?[key]?[0].Str();
   if(string.IsNullOrEmpty(code))code=key switch{"wait"=>"等","returnpos"=>"回",_=>"·"};
   var param=row.Step["params"].Str();
   if(key=="skill"&&param.Length>0){
     if(Regex.IsMatch(param,@"(?:^|[ ,;])hold=1(?:$|[ ,;])"))return "长"+code;
     if(Regex.IsMatch(param,@"(?:^|[ ,;])special=1(?:$|[ ,;])"))return "特"+code;
   }
   if(row.Step["dashAfter"].Yes())return row.Step["lateDash"].Yes()?code+"·D":code+"D";
   return param.Length>0?code+"*":code;
 }
 sealed class StepLabelColumn(bool member):DataGridTextColumn {
   protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
     var label=new AdaptiveCaption(member);
     void Show(object context){
       if(context is not StepRow row)return;
       if(member){
         var layout=WorkspaceParent<DataGrid>(cell)?.Tag as ActionColumnLayout;
         label.Set(row.Who,layout?.ShortName(row.Who)??StepInitials([row.Who])[row.Who]);
       }else label.Set(row.Zone,row.Zone[..1]);
     }
     label.DataContextChanged+=(_,e)=>Show(e.NewValue);
     label.Loaded+=(_,_)=>Show(label.DataContext);
     Show(item);return label;
   }
 }
 internal class AdaptiveCaption:TextBlock {
   readonly string field;
   string full="",shortForm="";
   double need,measured;
   bool? compact;
   internal AdaptiveCaption(bool member=false,string field=null){
     this.field=member?"Who":field;
     VerticalAlignment=VerticalAlignment.Center;
     TextTrimming=TextTrimming.CharacterEllipsis;
     SizeChanged+=(_,_)=>Refresh();
     Loaded+=(_,_)=>Refresh();
   }
   internal void Set(string text,string abbreviation){
     if(compact.HasValue&&text==full&&abbreviation==shortForm&&Text.Length>0)return;
     full=text;shortForm=abbreviation;ToolTip=text;
     System.Windows.Automation.AutomationProperties.SetName(this,text);
     compact=null;measured=0;
     Refresh();
   }
   void Write(TextBlock target,string display){
     if(field==null){target.Text=display;return;}
     BattleColors.Cell(target,field,full,display);
   }
   void Refresh(){
     if(measured!=FontSize){
       double MeasureFull(){
         var probe=new TextBlock{FontSize=FontSize,FontFamily=FontFamily,FontWeight=FontWeight};
         Write(probe,full);probe.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
         return probe.DesiredSize.Width-.3;
       }
       need=Tag is BattleColumn column?column.MeasureCaption(this,full,MeasureFull):MeasureFull();
       measured=FontSize;
     }
     bool small=ActualWidth>0&&ActualWidth<need;
     if(compact==small&&(full.Length==0||Text.Length>0))return;
     compact=small;Write(this,small?shortForm:full);
   }
 }
}
