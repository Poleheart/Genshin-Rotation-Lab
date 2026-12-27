namespace Rotation;
partial class MainWin {
 sealed partial class CurvePane {
   static readonly Dictionary<string,string> Pages=new(){
     ["role"]="队员",["team"]="全队",["enemy"]="敌人",["hit"]="逐击",["stats"]="统计",["log"]="记录"
   };
   static readonly string[] Priority=["生命与能量","伤害与命中","技能冷却","战斗属性","角色资源与状态",
     "在场与动作","效果生效状态","效果剩余帧","效果到期帧"];
   static readonly Regex Seat=new(@"^(f:\[6,|x:\[""\w+"",)\d+,",RegexOptions.Compiled);
   readonly Dictionary<string,Button> tabs=[];
   readonly HashSet<string> closed=[];
   readonly TextBlock footer=T("",Dim,11);
   readonly Border context=new(),matrixHeading=new();
   readonly StackPanel pickerTools=new(),pickerNote=new();
   readonly TextBox search=Box();
   readonly CurveRows choices=new();
   Button pickerClose,selected,clear;
   List<CurvePin> removed;
   bool only,silent;
   internal int results;
   bool Searching=>!string.IsNullOrWhiteSpace(search.Text);
   internal bool Matrix=>!only&&!Searching&&settings.Page=="role";
   UIElement BuildPicker(){
     pickerClose=Chip("收起",()=>OpenPicker(false),false,"收起选择区");
     selected=Chip("已选  0",()=>{
       only=!only;ClearSearch();ListChoices();
     },false,"只看已选曲线，包括本次没有记录的项目");
     clear=Chip("清空",ClearOrRestore);
     var title=Docked(T("选择数据",White,13,true),right:Row(selected,clear,pickerClose));
     var nav=new UniformGrid{Rows=1,Columns=Pages.Count,Margin=M(3,2)};
     foreach(var (id,label) in Pages){
       var b=Chip(label,()=>Page(id));b.Padding=M(2,2);
       tabs.Add(id,b);nav.Children.Add(b);
     }
     var placeholder=T("搜索全部数据   角色 / 属性 / 技能   Ctrl F",Dim,12);
     placeholder.Margin=M(11,3);placeholder.IsHitTestVisible=false;
     search.ToolTip="空格分隔关键词，可搜索角色、属性、效果名、变量路径等。";
     System.Windows.Automation.AutomationProperties.SetName(search,"搜索全部数据");
     var text=new Grid();text.Children.Add(search);text.Children.Add(placeholder);
     var reset=Chip("×",()=>{search.Clear();search.Focus();},false,"清除搜索");
     reset.Width=25;reset.Padding=M(2,0);reset.Visibility=Visibility.Collapsed;
     search.TextChanged+=(_,_)=>{
       reset.Visibility=search.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
       placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
       if(!silent){only=false;ListChoices();}
     };
     search.PreviewKeyDown+=(_,e)=>{
       if(e.Key==Key.Enter&&Searching&&searchMatches?.Length>0){
         SelectItems([searchMatches[0]]);e.Handled=true;
       }
     };
     var field=Docked(text,right:reset);field.Margin=M(2,1);
     pickerTools.Children.Add(field);pickerTools.Children.Add(nav);
     pickerNote.Children.Add(Rule());pickerNote.Children.Add(footer);
     var top=Col(Block(title,PanelBg,3),pickerTools,Rule(),context,matrixHeading);
     var dock=Docked(choices,top,pickerNote);
     dock.ClipToBounds=true;
     return dock;
   }
   internal void ClearOrRestore(){
     if(book==null)return;
     if(lines.Count>0){
       removed=lines.Select(l=>l.Pin).ToList();ReplaceLines([]);
     }else if(removed!=null){
       foreach(var pin in removed){
         var l=new CurveLine(book,book.Find(pin.Id),pin);
         lines.Add(l);chosen.Add(pin.Id,l);
       }
       removed=null;SelectionChanged();
     }else ReplaceLines(Energy());
   }
   void ClearSearch(){silent=true;search.Clear();silent=false;}
   internal void Page(string id){
     only=false;settings.Page=id;ClearSearch();ListChoices();Save();
   }
   void StartPicker(){
     removed=null;
     if(queryActor>=book.Names.Length)queryActor=-1;
     if(queryTarget>book.Targets)queryTarget=0;
     if(queryStart>book.End)queryStart=0;
   }
   void RefreshPicker(bool reset){
     if(lines.Count>0)removed=null;
     selected.Content="已选 "+lines.Count;
     clear.Content=lines.Count>0?"清空":removed!=null?"恢复":"回能";
     clear.ToolTip=lines.Count>0?"清空所有曲线":removed!=null?"恢复刚才清空的曲线":"添加全队元素能量";
     if(reset||only)ListChoices(false);
     else choices.Paint();
   }
   static int GroupRank(string name){
     int n=Array.IndexOf(Priority,name);return n<0?Priority.Length:n;
   }
   CurveItem[] searchMatches;
   internal CurveItem[] FindMatches(string term){
     var words=term.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
     return book.Items.Concat(HitChoices()).Concat(lines.Where(l=>l.Item?.Query!=null).Select(l=>l.Item)).DistinctBy(x=>x.Id)
       .Where(t=>words.All(s=>t.Search.Contains(s,StringComparison.OrdinalIgnoreCase)))
       .OrderByDescending(t=>words.Any(s=>s.Equals(t.Name,StringComparison.OrdinalIgnoreCase)))
       .ThenBy(t=>GroupRank(t.Group))
       .ToArray();
   }
   void ListChoices(bool top=true,bool keepContext=false){
     if(book==null)return;
     bool find=Searching;
     string page=settings.Page;
     foreach(var (id,b) in tabs)Paint(b,!only&&!find&&id==page);
     Paint(selected,only);
     if(!keepContext){
       bool was=filterActive;filterActive=!only&&!find&&page=="hit";
       if(filterActive&&!was)foldFilters=ActualHeight>0&&ActualHeight<375;
       context.Child=filterActive?HitPicker():null;
     }
     AdjustFilters(ActualHeight);
     matrixHeading.Child=Matrix?MatrixHeader():null;
     var rows=new List<CurveRow>();results=0;
     searchMatches=null;
     if(only){
       results=lines.Count;
       foreach(var line in lines){
         if(line.Item!=null)rows.Add(Choice(line.Item,true));
         else rows.Add(new(r=>Docked(T(line.Name+"  ·  本次未记录",Gold,12),right:Chip("移除",()=>Remove(line.Id)))));
       }
       footer.Text="去掉勾选即可移除，点击「已选」返回。";
     }else{
       CurveItem[] items=find?searchMatches=FindMatches(search.Text):
         page=="hit"?HitChoices():book.Items.Where(t=>t.Area==page).ToArray();
       results=items.Length;
       string Group(CurveItem t)=>find?Pages.GetValueOrDefault(t.Area,t.Area)+"  /  "+t.Group:t.Group;
       var groups=items.GroupBy(Group).ToList();
       if(Matrix)groups=groups.OrderBy(g=>GroupRank(g.Key)).ToList();
       foreach(var g in groups){
         string key=(find?"search":page)+" / "+g.Key;
         bool folded=closed.Contains(key);
         var all=g.ToArray();
         rows.Add(Header(key,g.Key,all));
         if(folded)continue;
         if(Matrix){
           // Match the same field across seats, even when two different
           // effects have the same translated display name.
           foreach(var row in all.GroupBy(t=>Seat.Replace(t.Id,"$1*,")))
             rows.Add(MatrixRow(row.ToArray()));
         }else foreach(var t in all)rows.Add(Choice(t,find));
       }
       footer.Text=find?$"找到 {results:N0} 项   ·   Enter 切换第一项":
         page switch{
           "role"=>"点击行名对比全队   ·   — 表示该队员无此数据",
           "stats"=>$"{results:N0} 项   ·   全程统计用虚线，分段统计按区间显示",
           "log"=>"仅在记录帧显示数值，悬停查看同帧取值规则",
           "hit"=>"勾选时保存筛选条件，改条件可再添加一组",
           _=>$"{results:N0} 项   ·   点击分组标题折叠或展开"
         };
     }
     if(rows.Count==0){
       string msg=only?"还没有勾选曲线。点击上方分类选择数据。":
         book.Items.Length==0?"这份结果没有曲线数据，请重新运行模拟。":
         find?"没有匹配的可用数据。试试角色名、元素能量或伤害。":"本次模拟没有这类数据。";
       rows.Add(new(_=>Block(Para(msg),PanelBg,9)));
     }
     choices.Load(rows,top);
   }
   CurveRow Header(string key,string text,CurveItem[] group)=>new(row=>{
     var amount=T("",Dim,11);var title=T((closed.Contains(key)?"▸  ":"▾  ")+text,Blue,12,true);
     title.ToolTip=text;
     var p=Docked(title,right:amount);p.Height=27;p.Background=B("#1D2229");p.Cursor=Cursors.Hand;
     row.Refresh=()=>{
       int used=group.Count(t=>chosen.ContainsKey(t.Id));
       amount.Text=(used>0?used+" / ":"")+group.Length;
       amount.Foreground=B(used>0?Green:Dim);
     };
     p.MouseLeftButtonUp+=(_,e)=>{
       if(!closed.Add(key))closed.Remove(key);
       ListChoices(false,true);e.Handled=true;
     };
     return p;
   });
   CheckBox Flag(CurveItem t){
     var check=new CheckBox{Style=Application.Current.TryFindResource("CurveFlag") as Style,
       Cursor=Cursors.Hand,ToolTip=t.Description,HorizontalContentAlignment=HorizontalAlignment.Center,
       VerticalContentAlignment=VerticalAlignment.Center};
     System.Windows.Automation.AutomationProperties.SetName(check,t.Caption);
     void Toggled(object sender,RoutedEventArgs e){
       if((check.IsChecked==true)!=chosen.ContainsKey(t.Id))SelectItems([t]);
     }
     check.Checked+=Toggled;check.Unchecked+=Toggled;
     return check;
   }
   void UpdateFlag(CheckBox c,CurveItem t){
     bool on=chosen.TryGetValue(t.Id,out var x);
     c.IsChecked=on;c.Background=B(on?x.Ink:"#191E24");
     c.BorderBrush=B(on?x.Ink:"#637183");c.Opacity=on&&!x.Visible?.6:1;
   }
   Grid MatrixColumns(){
     var g=Columns(-2.9,-1,-1,-1,-1);
     int n=book.Names.Length;
     if(n<4){
       int count=Math.Max(n,1);
       while(g.ColumnDefinitions.Count>count+1)g.ColumnDefinitions.RemoveAt(g.ColumnDefinitions.Count-1);
       g.ColumnDefinitions[0].Width=new GridLength(2.9,GridUnitType.Star);
     }
     return g;
   }
   Grid MatrixHeader(){
     var g=MatrixColumns();g.Margin=new Thickness(0,0,12,0);g.Height=31;
     var title=T("指标  /  全队",Dim,11);title.ToolTip="点击下方指标名称，同时勾选这一行的全部队员。";Place(g,title,0);
     for(int i=0;i<book.Names.Length;i++){
       var name=book.Names[i];var h=T(name,book.Colors[i],11.5,true);
       h.TextAlignment=TextAlignment.Center;h.Margin=M(1,2);h.ToolTip=$"{i+1}   {name}";
       Place(g,h,i+1);
     }
     return g;
   }
   CurveRow MatrixRow(CurveItem[] group)=>new(row=>{
     var cells=MatrixColumns();cells.Height=27;
     var first=group[0];
     var dot=T("",Dim,10);dot.Margin=M(2,0);dot.Width=12;dot.TextAlignment=TextAlignment.Center;
     var label=T(first.Name,White,12);label.Margin=M(2,0);
     var pick=Docked(label,left:dot);
     pick.ToolTip=first.Name+(first.Unit==""?"":"  ("+first.Unit+")")+"\n勾选或取消本行全部队员";
     pick.Background=Brushes.Transparent;pick.Cursor=Cursors.Hand;
     pick.MouseLeftButtonDown+=(_,e)=>{SelectItems(group);e.Handled=true;};
     Place(cells,pick,0);
     var flags=new List<(CheckBox Check,CurveItem Value)>();
     for(int i=0;i<book.Names.Length;i++){
       var t=group.FirstOrDefault(q=>q.Who==i);
       if(t==null){
         var blank=T("—","#596678",11);blank.TextAlignment=TextAlignment.Center;Place(cells,blank,i+1);
       }else{
         var flag=Flag(t);flags.Add((flag,t));Place(cells,flag,i+1);
       }
     }
     row.Refresh=()=>{
       foreach(var (c,t) in flags)UpdateFlag(c,t);
       int n=flags.Count(e=>e.Check.IsChecked==true);
       dot.Text=n==flags.Count?"●":n>0?"◐":"";
       dot.Foreground=B(Green);label.Foreground=B(n>0?"#C6F3E7":White);
       cells.Background=n>0?B("#24323A"):Brushes.Transparent;
     };
     return cells;
   });
   CurveRow Choice(CurveItem t,bool full)=>new(row=>{
     var hit=t.Area=="hit";
     string name=full?t.Caption:(t.Who>=0&&!hit?book.Owner(t.Who)+" · ":"")+t.Name;
     if(t.Reference)name="┄  "+name;
     var flag=Flag(t);flag.Width=29;
     var text=T(name,White,12);text.Margin=M(2,1);
     var unit=T(t.Unit,Dim,11);
     if(t.Area=="stats"&&t.Reference)unit.Text=CurveLine.Number(t.Data[0])+" "+t.Unit;
     var line=Docked(text,left:flag,right:unit);line.Height=28;
     line.ToolTip=t.Description;line.Cursor=Cursors.Hand;
     line.MouseLeftButtonDown+=(_,e)=>{SelectItems([t]);e.Handled=true;};
     row.Refresh=()=>{
       UpdateFlag(flag,t);bool on=flag.IsChecked==true;
       line.Background=on?B("#24323A"):Brushes.Transparent;
       text.Foreground=B(on?"#C6F3E7":White);
     };
     return line;
   });
 }
}
