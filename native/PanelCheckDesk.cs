namespace Rotation;

// F0 comes from a real engine sample. A comparison never applies changes to
// the loaded plan. Only a verified copy may leave this dialog.
sealed class PanelCheckDesk {
 internal readonly Window View;
 readonly J source;
 readonly CancellationTokenSource close=new();
 readonly Grid sheet=new(){Margin=M(4,4)};
 readonly TextBlock message=Para(""),notes=Para("");
 readonly Button compare,save;
 readonly Dictionary<(int Who,string Key),(TextBox Field,TextBlock Number,int Digits)> fields=new();
 J copy,baseline;
 bool running;
 internal PanelCheckDesk(Window owner,J plan){
  source=plan.Copy();
  View=Dialog(owner,"开局面板核对",Math.Min(978,SystemParameters.WorkArea.Width-26),Math.Min(750,SystemParameters.WorkArea.Height-44));
  var heading=Block(Col(T("F0   /   "+source["title"].Str(),White,16,true),
   Para("上行为开局模拟值，下方填实测读数。百分比直接填数字，未测项留空。请确认装备、前台角色及起手增益一致。")),Bar,9);
  compare=Btn("核对读数",()=>Run(false),true);
  save=Btn("另存校准副本…",Save);save.IsEnabled=false;
  var cancel=Btn("关闭",View.Close);cancel.IsCancel=true;
  var body=Scroll(Col(sheet,Block(notes,Back,8)));
  body.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;notes.MaxWidth=900;
  var bottom=Block(Col(message,Docked(Para("仅在合法强化档位内核对，不改动原方案和背包。"),right:Wrap(compare,save,cancel))),Bar,6);
  View.Content=Docked(body,heading,bottom);
  View.Loaded+=(_,_)=>Run(true);
  View.Closed+=(_,_)=>{close.Cancel();close.Dispose();};
 }
 static string Value(J cell,int digits)=>cell.D().ToString("F"+digits,CultureInfo.InvariantCulture);
 void Build(J data){
  var columns=data["columns"].AsArray();var rows=data["rows"].AsArray();
  void Cell(FrameworkElement child,int y,int x){
   Grid.SetRow(child,y);Grid.SetColumn(child,x);sheet.Children.Add(child);
  }
  sheet.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  sheet.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(146)});
  Cell(T("角色",Dim,12,true),0,0);
  for(int j=0;j<columns.Count;j++){
   sheet.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=95,Width=new GridLength(1,GridUnitType.Star)});
   Cell(T(columns[j]["label"].Str(),Dim,12,true),0,j+1);
  }
  for(int i=0;i<rows.Count;i++){
   var row=rows[i];var who=row["name"].Str();
   sheet.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   var legend=T(who,White,14,true);legend.ToolTip=who;
   Cell(Col(legend,T("等级 "+source["team"][i]["level"].Str(),Dim,12)),i+1,0);
   for(int j=0;j<columns.Count;j++){
    var col=columns[j];string key=col["key"].Str(),label=col["label"].Str();int precision=col["digits"].I();
    var input=Box("",double.NaN,_=>Invalidate());
    input.ToolTip=who+" · "+label+(precision==0?"，填整数":"，最多两位小数");
    input.Tag=$"{i}/{key}";input.MaxLength=12;
    System.Windows.Automation.AutomationProperties.SetName(input,who+" "+label);
    var number=T(Value(row["before"][key],precision),Blue,14,true);
    fields[(i,key)]=(input,number,precision);
    Cell(Block(Col(number,input),i%2==0?Back:PanelBg,3),i+1,j+1);
   }
  }
 }
 void Update(J data){
  foreach(var ((who,key),(field,number,digits)) in fields){
   var row=data["rows"][who];
   string start=Value(row["before"][key],digits),end=Value(row["after"][key],digits);
   bool mismatch=row["missed"].AsArray().Any(m=>m.Str()==key);
   number.Text=end;
   number.Foreground=B(mismatch?Gold:data==baseline||field.Text.Trim().Length==0?Blue:Green);
   number.ToolTip="开局模拟 "+start+(start==end?"":"    核对后 "+end);
  }
 }
 void Status(string text,string color){message.Text=text;message.Foreground=B(color);}
 void Invalidate(){
  if(baseline==null)return;
  Update(baseline);save.IsEnabled=false;copy=null;notes.Text="";
  Status("录入值已修改，请核对读数。",Dim);
 }
 Arr Observed(){
  var rows=new Arr();foreach(var _ in source["team"].AsArray())rows.Add(new Obj());
  foreach(var ((who,key),(field,_,digits)) in fields){
   var text=field.Text.Trim();
   if((key is "cr" or "cd" or "er")&&(text.EndsWith('%')||text.EndsWith('％')))text=text[..^1].Trim();
   if(text.Contains(',')&&System.Text.RegularExpressions.Regex.IsMatch(text,@"^\d{1,3}(,\d{3})+(\.\d+)?$"))text=text.Replace(",","");
   if(field.Text.Trim().Length==0)continue;
   if(!decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal n)||n<0||n>100000000||Math.Round(n,digits)!=n){
    field.Focus();throw new InvalidDataException(field.ToolTip.ToString());
   }
   rows[who][key]=n;
  }
  return rows;
 }
 async void Run(bool first){
  if(running)return;
  var token=close.Token;
  running=true;compare.IsEnabled=save.IsEnabled=sheet.IsEnabled=false;copy=null;notes.Text="";
  try{
   var extra=first?null:new Obj{["observed"]=Observed()};
   Status(first?"正在读取开局属性…":"正在逐组核对可能的强化档位…",Blue);
   var result=await Bridge("panel-calibrate",source,extra,token);
   if(token.IsCancellationRequested)return;
   if(baseline==null){baseline=result;Build(result);}
   Update(result);
   notes.Text=string.Join("\n\n",result["notes"].AsArray().Select(x=>x.Str()));
   Status(result["summary"].Str(),result["accepted"].Yes()?Green:result["measured"].I()==0?Dim:Gold);
   copy=result["copy"];save.IsEnabled=copy!=null;
  }catch(Exception ex){
   if(!token.IsCancellationRequested){if(baseline!=null)Update(baseline);Status(ex.Message,Gold);}
  }finally{
   running=false;if(!token.IsCancellationRequested){sheet.IsEnabled=true;compare.IsEnabled=baseline!=null;}
  }
 }
 internal void WriteNew(string path){
  if(copy==null||!save.IsEnabled)throw new InvalidOperationException("请先核对读数。");
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,copy.ToJsonString(Pretty),new UTF8Encoding(false));
   File.Move(temp,path,false);
  }catch(IOException)when(File.Exists(path)){
   throw new InvalidDataException("该文件已存在，请为校准副本换个名称。");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void Save(){
  var pick=new Microsoft.Win32.SaveFileDialog{Title="另存面板校准副本",Filter="排轴方案 (*.json)|*.json",
    DefaultExt=".json",AddExtension=true,FileName="面板校准副本.json",OverwritePrompt=false};
  if(pick.ShowDialog(View)!=true)return;
  try{WriteNew(pick.FileName);Status("已保存 "+Path.GetFileName(pick.FileName),Green);}
  catch(Exception ex){Status(ex.Message,Gold);}
 }
}
