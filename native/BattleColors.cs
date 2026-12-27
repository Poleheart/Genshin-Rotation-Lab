using System.Windows.Documents;
namespace Rotation;

// Use the same palette in the main report, detached editors and frame inspector.
public static class BattleColors {
 public static readonly DependencyProperty ChoiceProperty=DependencyProperty.RegisterAttached("Choice",typeof(string),typeof(BattleColors),
   new PropertyMetadata(null,(o,e)=>{
     var t=(TextBlock)o;var text=e.NewValue as string??"";
     t.Inlines.Clear();
     if(Names.ContainsKey(text))AddName(t.Inlines,text);
     else if(Elements.TryGetValue(text,out var color))t.Inlines.Add(Ink(text,color));
     else Highlight(t.Inlines,text);
   }));
 public static void SetChoice(DependencyObject o,string value)=>o.SetValue(ChoiceProperty,value);
 public static string GetChoice(DependencyObject o)=>(string)o.GetValue(ChoiceProperty);
 static readonly Dictionary<string,string> Names=new(),Elements=new();
 static readonly Dictionary<string,string> Reactions=PreferenceCatalog.All
   .Where(s=>s.Id.StartsWith("battle.reaction.",StringComparison.Ordinal)).ToDictionary(s=>s.Name,s=>"@"+s.Id);
 static readonly Dictionary<string,string> words=new(Reactions){
   ["增益"]="@battle.buff",["加成"]="@battle.buff",["减益"]="@battle.debuff",["减抗"]="@battle.debuff"
 };
 static Regex matcher;
 public static void Initialize(J db){
   foreach(var p in db["people"].AsArray()){
     string name=p["name"].Str();
     Names[name]=PreferenceTheme.NameBrush(Palette.GetValueOrDefault(p["el"].Str(),White));
     words[name]=Names[name];
   }
   foreach(var pair in db["elements"].Pairs()){
     string element=pair.Value.Str(),color=pair.Key=="physical"?"@battle.element.physical":Palette.GetValueOrDefault(pair.Key,White);
     Elements[element]=color;
     if(element!="物理")words[element+"元素"]=color;
   }
   matcher=new Regex(string.Join("|",words.Keys.OrderByDescending(k=>k.Length).Select(k=>k.Length==1?@"(?<!\p{IsCJKUnifiedIdeographs})"+Regex.Escape(k)+@"(?!\p{IsCJKUnifiedIdeographs})":Regex.Escape(k))),RegexOptions.Compiled);
 }
 public static string Element(string text){
   var key=(text??"").Replace("元素","");
   return Elements.GetValueOrDefault(key,Reaction(key)??(key=="物理"?White:"#9ABCF3"));
 }
 internal static string ForSeries(string text){
   if(string.IsNullOrWhiteSpace(text))return null;
   string best=null;
   foreach(string name in Reactions.Keys)if(name.Length>(best?.Length??0)&&text.Contains(name,StringComparison.Ordinal))best=name;
   return best==null?null:Reactions[best];
 }
 public static string Reaction(string text){
   if(string.IsNullOrEmpty(text)||text=="—")return null;
   if(Reactions.TryGetValue(text,out var color))return color;
   if(text.StartsWith("扩散"))return Reactions["扩散"];
   if(text.StartsWith("结晶"))return Reactions["结晶"];
   return null;
 }
 static Run Ink(string text,string color)=>PreferenceTheme.Ink(text,color);
 public static void AddName(InlineCollection runs,string name,bool dot=false){
   if(!Names.TryGetValue(name,out var color)){runs.Add(new Run(name));return;}
   if(dot){var mark=Ink("●  ",PreferenceTheme.BaseColor(color));mark.FontSize=9;mark.BaselineAlignment=BaselineAlignment.Center;runs.Add(mark);}
   runs.Add(Ink(name,color));
 }
 public static void Highlight(InlineCollection runs,string text){
   if(matcher==null){runs.Add(new Run(text));return;}
   int start=0;
   foreach(Match m in matcher.Matches(text)){
     if(m.Index>start)runs.Add(new Run(text[start..m.Index]));
     runs.Add(Ink(m.Value,words[m.Value]));start=m.Index+m.Length;
   }
   if(start<text.Length)runs.Add(new Run(text[start..]));
 }
 public static TextBlock Paragraph(string value){
   var t=Para("",White);Highlight(t.Inlines,value);return t;
 }
 public static void Cell(TextBlock t,string key,string value){
   t.Inlines.Clear();
   if(key=="Who"||key=="Name"){AddName(t.Inlines,value,true);return;}
   if(key=="Element"||key=="El"){t.Inlines.Add(Ink(value,Elements.GetValueOrDefault(value,White)));return;}
   if(key=="Reaction"||key=="Kind"){
     t.Inlines.Add(Ink(value,Reaction(value)??(value=="—"?Dim:White)));return;
   }
   Highlight(t.Inlines,value);
 }
}

// Bind separately from TextBlock.Text so that colored runs survive row virtualization.
sealed class BattleColumn(string field):DataGridTextColumn {
 static readonly DependencyProperty LabelProperty=DependencyProperty.RegisterAttached(
   "Label",typeof(string),typeof(BattleColumn),new PropertyMetadata(null,(o,e)=>{
     var t=(TextBlock)o;BattleColors.Cell(t,(string)t.Tag,e.NewValue as string??"");
   }));
 protected override FrameworkElement GenerateElement(DataGridCell cell,object item){
   if(field is "Amount" or "SourceDps" or "SourceShare"&&PreferenceNumber.Raw(item,field).HasValue)
     return new PreferenceNumber(item,field);
   if(field is not ("Name" or "Who" or "Element" or "El" or "Reaction" or "Skill" or "Desc" or "Kind"))
     return base.GenerateElement(cell,item);
   var label=new TextBlock{Tag=field,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
   label.SetBinding(LabelProperty,Binding);label.SetBinding(FrameworkElement.ToolTipProperty,Binding);
   return label;
 }
}
