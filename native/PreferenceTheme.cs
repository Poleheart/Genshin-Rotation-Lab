using System.Runtime.CompilerServices;
using System.Windows.Documents;
using Microsoft.Win32;

namespace Rotation;

// Brushes remain frozen so DrawingGroup / Pen caches can be frozen too. Keep
// their semantic keys weakly, including those of hidden or virtualized views.
internal static partial class PreferenceTheme {
  internal const string FontStack="Microsoft YaHei UI, Microsoft YaHei, Segoe UI, Segoe UI Symbol, Segoe MDL2 Assets";
  static readonly Dictionary<string,SolidColorBrush> brushes=[];
  static readonly ConditionalWeakTable<SolidColorBrush,string> origin=new();
  static readonly HashSet<double> typeSizes=[];
  static readonly HashSet<string> inlineKeys=[],nodeCaptions=[];
  static readonly ConditionalWeakTable<FrameworkElement,object> reusable=new();
  static readonly Dictionary<string,string> elementIds=Palette.ToDictionary(x=>x.Value,x=>"battle.element."+x.Key);
  static readonly string[] themed="A8B0BC 83B9FA 132438 171A1F 1B1D21 1D2024 202226 24272C 292D32 30353D 303640 303944 31353C 32557C 344960 36577B 365D88 373B42 373C43 3C6796 424750 454A51 4984B9 4C627E 51565D 555C66 75A9EC 7ACFFF B9C1CB BCC6D2 CCD0D4 E0E6ED E1E6EC ECF5FF F1F3F5 E6E9EE".Split();
  static readonly string[][] safeColors=[
    ["#5CB8FF","#FFAB45","#CCA7FF","#93EDF1","#66DEAF","#E9CF70","#C1D476"],
    ["#ACADFF","#FFAF85","#E2A5EC","#89DEFF","#8BE8CF","#FFDA90","#97DF7C"]
  ];
  static readonly string[] elOrder=["hydro","pyro","electro","cryo","anemo","geo","dendro"];
  static string theme="深色";
  internal static int Revision{get;private set;}
  internal static double FontRatio=>Preferences.Current.Number("appearance.font")/13d;
  internal static double TypeSize(double size)=>Math.Round(Math.Max(8,size*FontRatio),1);
  internal static double RowHeight=>Math.Max(Preferences.Current.Number("appearance.row"),TypeSize(13)+10);
  internal static double WireScale=>Preferences.Current.Number("canvas.stroke")/100d;
  internal static bool Shapes=>Preferences.Current.Flag("battle.shapes");
  internal static string ActiveTheme=>theme;
  internal static string Element(string el)=>"@battle.element."+el;
  internal static string NameBrush(string original)=>"@name:"+original;
  internal static string BaseColor(string name)=>name.StartsWith("@name:",StringComparison.Ordinal)?name[6..]:name;
  internal static SolidColorBrush BrushFor(string key){
    lock(brushes){
      if(brushes.TryGetValue(key,out var hit))return hit;
      var b=new SolidColorBrush(Resolve(key));b.Freeze();
      origin.Add(b,key);brushes.Add(key,b);return b;
    }
  }
  static string SystemTheme(){
    if(SystemParameters.HighContrast)return "高对比度";
    try{
      return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        "AppsUseLightTheme",1) is 0?"深色":"浅色";
    }catch{return "深色";}
  }
  static Color Raw(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
  static Color Blend(Color a,Color b,double f){
    byte Mix(byte p,byte q)=>(byte)Math.Clamp(Math.Round(p*(1-f)+q*f),0,255);
    return Color.FromArgb(a.A,Mix(a.R,b.R),Mix(a.G,b.G),Mix(a.B,b.B));
  }
  static double Luminance(Color c){
    static double Y(byte v){double f=v/255d;return f<=.04045?f/12.92:Math.Pow((f+.055)/1.055,2.4);}
    return .2126*Y(c.R)+.7152*Y(c.G)+.0722*Y(c.B);
  }
  internal static double Contrast(Color a,Color b){
    double x=Luminance(a)+.05,y=Luminance(b)+.05;return Math.Max(x,y)/Math.Min(x,y);
  }
  // Preserve hue when bringing saturated battle colors into a readable range.
  static Color Readable(Color c,Color surface,double target=4.5){
    var ink=Luminance(surface)>.18?Colors.Black:Colors.White;
    if(Contrast(c,surface)>=target)return c;
    double low=0,high=1;
    for(int i=0;i<9;i++){
      double mid=(low+high)/2;
      if(Contrast(Blend(c,ink,mid),surface)>=target)high=mid;else low=mid;
    }
    return Blend(c,ink,high);
  }
  static Color Resolve(string key){
    var cfg=Preferences.Current;
    if(key.StartsWith("@alpha:",StringComparison.Ordinal)){
      var c=BrushFor(key[10..]).Color;c.A=byte.Parse(key.AsSpan(7,2),NumberStyles.HexNumber);return c;
    }
    if(key.StartsWith("@name:",StringComparison.Ordinal))key=cfg.Text("battle.names")=="统一颜色"?"@battle.name":BaseColor(key);
    if(elementIds.TryGetValue(key,out var element))key="@"+element;
    if(key==Blue)key="@appearance.accent";
    if(key[0]=='@'){
      string id=key[1..];
      string value=cfg.Text(id);
      int assist=cfg.Text("battle.assist") switch {"蓝橙分色"=>0,"紫绿分色"=>1,_=>-1};
      if(assist>=0&&!cfg.Changed(id)){
        int n=id.StartsWith("battle.element.")?Array.IndexOf(elOrder,id[15..]):
          id.StartsWith("battle.reaction.")?id.Aggregate(0,(hash,ch)=>(hash*31+ch)%7):-1;
        if(n>=0)value=safeColors[assist][n];
      }
      var c=Raw(value);
      if(theme=="浅色")return Readable(c,Raw("#DCE9F8"));
      if(theme=="高对比度")return Readable(c,Raw("#102133"),7);
      return cfg.Changed(id)?Readable(c,Raw("#30343A")):c;
    }
    var original=Raw(key);
    if(original.A==0)return original;
    var hex=key.Length==9?"#"+key[3..]:key;
    bool surface=Math.Max(original.R,Math.Max(original.B,original.G))<=115||
      original.R<=90&&original.G<=105&&original.B<=150||
      hex is "#396AA3" or "#365D88" or "#3C6796" or "#4C627E" or "#32557C" or "#355E87" or "#375E87" or "#36577B" or "#315174";
    Color result=original;
    if(theme=="浅色"){
      result=hex switch {
        Back=>Raw("#F0F3F8"),PanelBg=>Colors.White,Bar=>Raw("#E6ECF4"),Line=>Raw("#BCC8D8"),
        White or "#F1F3F5" or "#E0E6ED" or "#E1E6EC"=>Raw("#18273A"),
        Dim or "#BCC6D2" or "#B9C1CB"=>Raw("#45596F"),
        "#171A1F"=>Raw("#FAFCFF"),"#555C66"=>Raw("#8A9CB1"),
        "#396AA3" or "#3C6796" or "#365D88" or "#32557C" or "#375E87" or "#355E87" or "#345B84" or "#335D82" or "#365B83"=>Raw("#CADFF7"),
        "#344960" or "#4C627E" or "#36577B"=>Raw("#D9E8F8"),
        "#363A41" or "#373B42"=>Raw("#E6ECF4"),
        _ when surface=>Color.FromRgb((byte)(255-original.B*55/120),(byte)(255-original.G*46/120),(byte)(255-original.R*35/120)),
        _=>Readable(original,Raw("#DCE9F8"))
      };
    }else if(theme=="高对比度"){
      result=hex switch {
        White=>Colors.White,Dim=>Raw("#D7E7FF"),Back or PanelBg=>Colors.Black,Line or "#555C66"=>Raw("#95AFD1"),
        "#396AA3" or "#365D88" or "#32557C" or "#375E87" or "#355E87"=>Raw("#124876"),
        _ when surface=>Luminance(original)<.022?Colors.Black:Raw("#102133"),
        _=>Readable(original,Raw("#102133"),7)
      };
    }else if(cfg.Changed("appearance.background")&&surface){
      var bg=Raw(cfg.Text("appearance.background"));
      if(Luminance(bg)>.05)bg=Readable(bg,Colors.White,10.5);
      result=hex==Back?bg:Blend(original,bg,hex==PanelBg?.55:.25);
    }
    result.A=original.A;return result;
  }
  internal static void Install(Application app){
    RepaintResources();
    Preferences.Changed+=(before,after)=>{
      if(!PreferenceCatalog.All.Any(s=>s.Portable&&!Equals(before.Values[s.Id],after.Values[s.Id])))return;
      Refresh();
    };
    void UpdateSystemTheme(){
      if(app.Dispatcher.HasShutdownStarted)return;
      if(!app.Dispatcher.CheckAccess()){app.Dispatcher.BeginInvoke(new Action(UpdateSystemTheme));return;}
      if(Preferences.Current.Text("appearance.theme")=="跟随系统"&&theme!=SystemTheme())Refresh();
    }
    SystemParameters.StaticPropertyChanged+=(_,_)=>UpdateSystemTheme();
    // Windows can change AppsUseLightTheme without changing a system metric.
    app.Activated+=(_,_)=>UpdateSystemTheme();
    EventManager.RegisterClassHandler(typeof(FrameworkElement),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{
      if(sender is not FrameworkElement el)return;
      if(el is Window win)Scale(win);
      if(Revision>1||el.ToolTip!=null||el is DataGrid)Paint(el);
    }));
  }
  internal static void Scale(Window window){
    if(window is PreferenceEditor)return;
    window.FontSize=Preferences.Current.Number("appearance.font");
    if(window.Content is not FrameworkElement root)return;
    var scale=Preferences.Current.Number("appearance.scale")/100d;
    if(root.LayoutTransform is ScaleTransform t&&Math.Abs(t.ScaleX-scale)<1e-6&&Math.Abs(t.ScaleY-scale)<1e-6)return;
    if(!root.LayoutTransform.Value.IsIdentity&&root.LayoutTransform is not ScaleTransform)return;
    root.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
  }
  static void RepaintResources(){
    var cfg=Preferences.Current;
    theme=cfg.Text("appearance.theme");if(theme=="跟随系统")theme=SystemTheme();
    Revision++;lock(brushes)brushes.Clear();
    var res=Application.Current.Resources;
    foreach(var s in themed)res["Ink"+s]=BrushFor("#"+s);
    res[SystemColors.HighlightBrushKey]=BrushFor(theme=="深色"?"#304967":"#344960");
    res[SystemColors.InactiveSelectionHighlightBrushKey]=BrushFor("#344960");
    res[SystemColors.HighlightTextBrushKey]=res[SystemColors.InactiveSelectionHighlightTextBrushKey]=BrushFor(White);
    foreach(string template in nodeCaptions)res["NodeKeys"+template]=NodeKeys(template);
    res["HintDelay"]=cfg.Number("table.delay");
    res["HintFontSize"]=TypeSize(13);
    res["NormalPadding"]=cfg.Text("appearance.density") switch {"紧凑"=>M(6,3),"宽松"=>M(12,7),_=>M(9,5)};
    res["ParagraphHeight"]=Math.Max(18,TypeSize(20));
    res["ReportRowHeight"]=RowHeight;
    res["HeadingHeight"]=Math.Max(29,TypeSize(13)+12);
    foreach(var size in typeSizes)res["UiSize"+size]=TypeSize(size);
    foreach(string color in inlineKeys)res["RunInk"+color]=BrushFor(color);
  }
  static string NodeKeys(string template)=>template
    .Replace("{search}",Preferences.Shortcut("blueprint.search").Replace("+"," + "))
    .Replace("{mute}",Preferences.Shortcut("blueprint.mute").Replace("+"," + "));
  internal static T BindNodeKeys<T>(T view,DependencyProperty property,string template) where T:FrameworkElement {
    if(Application.Current==null){view.SetValue(property,NodeKeys(template));return view;}
    string key="NodeKeys"+template;
    if(nodeCaptions.Add(template))Application.Current.Resources[key]=NodeKeys(template);
    view.SetResourceReference(property,key);
    return view;
  }
  internal static Run Ink(string text,string color){
    var run=new Run(text);
    if(Application.Current==null){run.Foreground=BrushFor(color);return run;}
    string key="RunInk"+color;
    if(inlineKeys.Add(color))Application.Current.Resources[key]=BrushFor(color);
    run.SetResourceReference(TextElement.ForegroundProperty,key);
    return run;
  }
  internal static void SetTextSize(TextBlock label,double size){
    if(Application.Current==null){label.FontSize=size;return;}
    string key="UiSize"+size;
    if(typeSizes.Add(size))Application.Current.Resources[key]=TypeSize(size);
    label.SetResourceReference(TextBlock.FontSizeProperty,key);
    label.SetResourceReference(ToolTipService.InitialShowDelayProperty,"HintDelay");
  }
  static void Refresh(){
    RepaintResources();
    foreach(Window window in Application.Current.Windows.Cast<Window>().ToArray()){
      Scale(window);Visit(window);
    }
  }
  // Workspace panels can be taken out of the visual tree for several revisions.
  // An explicit root handler also reaches children with no local Loaded handler.
  internal static void Watch(FrameworkElement view){
    if(view==null||reusable.TryGetValue(view,out _))return;
    reusable.Add(view,new object());
    view.Loaded+=(_,_)=>{if(Revision>1)Visit(view);};
  }
  static void Visit(DependencyObject item){
    if(item is FrameworkElement element)Paint(element);
    if(item is not Visual)return;
    for(int i=VisualTreeHelper.GetChildrenCount(item)-1;i>=0;i--){
      if(i<VisualTreeHelper.GetChildrenCount(item))Visit(VisualTreeHelper.GetChild(item,i));
    }
  }
  static void Paint(FrameworkElement el){
    if(el.ToolTip!=null&&ToolTipService.GetInitialShowDelay(el)!=Preferences.Current.Number("table.delay"))
      el.SetResourceReference(ToolTipService.InitialShowDelayProperty,"HintDelay");
    if(el is DataGrid table)PreferenceTables.Update(table);
    if(Revision<=1)return;
    if(el is BlueprintPane canvas)canvas.RefreshAppearance();
    if(el is PreferenceNumber amount)amount.Refresh();
    if(el is TextBlock{Tag:PreferenceTotal total} summary)summary.Text=total.Formatted;
    if(el is Timeline or BattleMap or BattlefieldStrip or CurvePlot||el.GetType().Assembly==typeof(MainWin).Assembly)el.InvalidateVisual();
    var entries=el.GetLocalValueEnumerator();
    while(entries.MoveNext()){
      var entry=entries.Current;
      if(entry.Value is SolidColorBrush old&&origin.TryGetValue(old,out var id)&&old!=BrushFor(id)&&
        el.ReadLocalValue(entry.Property) is SolidColorBrush)el.SetValue(entry.Property,BrushFor(id));
    }
  }
}
