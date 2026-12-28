namespace Rotation;

// Directory picker enumerates only known export names in the selected level.
// The user picks a batch before any file is read.
sealed class KameraBatch {
 internal readonly Dictionary<string,string> Parts=new(StringComparer.OrdinalIgnoreCase);
 internal readonly DateTime Moment;
 KameraBatch(DateTime when){Moment=when;}
 public string Time=>Moment.ToString("yyyy-MM-dd  HH:mm:ss",CultureInfo.InvariantCulture);
 public string Good=>Parts.ContainsKey("good")?"角色与背包":"—";
 public string Dates=>Parts.ContainsKey("obtained")?"获取日期":"—";
 public string Currency=>Parts.ContainsKey("currency")?"仅查看":"—";
 internal static KameraBatch[] Discover(string path,CancellationToken token){
  var folder=InventoryStore.LocalInput(path);
  if(!Directory.Exists(folder))throw new IOException("扫描目录不可用。");
  var batches=new Dictionary<string,KameraBatch>();
  foreach(string file in Directory.EnumerateFiles(folder,"genshinData_*.json",SearchOption.TopDirectoryOnly)){
   token.ThrowIfCancellationRequested();
   var tag=KameraFiles.Part(Path.GetFileName(file));if(!tag.Success)continue;
   var moment=tag.Groups[2].Value;
   if(!DateTime.TryParseExact(moment,["yyyy_MM_dd_HH_mm","yyyy_MM_dd_HH_mm_ss"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var time))continue;
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
   if(!batches.TryGetValue(moment,out var entry))batches.Add(moment,entry=new(time));
   if(!entry.Parts.TryAdd(tag.Groups[1].Value,file))throw new IOException("同一批出现同类型的多个文件，请改用手动多选。");
  }
  return batches.Values.OrderByDescending(v=>v.Moment).ToArray();
 }
}
sealed class KameraPicker:Window {
 internal readonly DataGrid List=Table(("导出时间","Time",194),("GOOD 主文件","Good",0),("角色获取日期","Dates",132),("货币","Currency",106));
 readonly Button go;
 readonly CheckBox main,dates,wallet;
 internal string[] Selected{get;private set;}
 internal string[] Selection(){
  if(List.SelectedItem is not KameraBatch selected)return [];
  return new[]{("good",main),("obtained",dates),("currency",wallet)}.Where(x=>x.Item2.IsChecked==true&&selected.Parts.ContainsKey(x.Item1))
   .Select(x=>selected.Parts[x.Item1]).ToArray();
 }
 internal KameraPicker(Window parent,KameraBatch[] batches){
  Owner=parent;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
  Background=B(PanelBg);Foreground=B(White);FontFamily=parent.FontFamily;FontSize=13;UseLayoutRounding=true;
  Title="选择 Inventory Kamera 扫描批次";Width=Math.Min(760,DesktopBounds.Visible.Width);Height=Math.Min(485,DesktopBounds.Visible.Height);
  MinHeight=355;MinWidth=620;
  go=Btn("预检所选文件",()=>{Selected=Selection();if(Selected.Length>0)DialogResult=true;},true);
  void Enable()=>go.IsEnabled=Selection().Length>0;
  main=Check("角色与物品",false,_=>Enable());dates=Check("角色获取日期",false,_=>Enable());wallet=Check("货币 · 仅本次查看",false,_=>Enable());
  var note=Para("",Dim);
  void Change(){
   if(List.SelectedItem is not KameraBatch s){go.IsEnabled=false;return;}
   foreach(var (name,field) in new[]{("good",main),("obtained",dates),("currency",wallet)}){
    field.IsEnabled=s.Parts.ContainsKey(name);
    field.IsChecked=field.IsEnabled;
   }
   note.Text=main.IsEnabled?"按文件名中的导出时间分批。请确认扫描使用的账号与目标档案一致。":
    "这批没有 GOOD 主文件。获取日期只会匹配已入库的角色。";
   Enable();
  }
  List.SelectionChanged+=(_,_)=>Change();
  List.ItemsSource=batches;
  List.SelectedItem=batches.FirstOrDefault(x=>x.Parts.ContainsKey("good"))??batches.FirstOrDefault();
  Change();
  if(List.SelectedItem!=null)List.ScrollIntoView(List.SelectedItem);
  Content=Block(Docked(List,Block(Col(T("选择一次扫描",White,17,true),Para("只列当前目录下的标准导出文件。其他文件和子目录保持不动。",Dim)),Bar,7),
    Block(Col(Wrap(main,dates,wallet),note,Wrap(go,Btn("取消",Close))),Bar,7)),PanelBg,8);
 }
}
partial class MainWin {
 sealed partial class InventoryImport {
  async void PickFolder(){
   if(running!=null)return;
   var picker=new Microsoft.Win32.OpenFolderDialog{Title="选择 Inventory Kamera 的 GenshinData 导出目录"};
   if(picker.ShowDialog(this)==true)await Open([picker.FolderName]);
  }
  async Task<string[]> PickBatch(string path){
   using var cts=running=new CancellationTokenSource();Busy(true);
   try{
    if(WalletVisible)RefreshKamera();
    message.Text="正在按导出时间整理批次…";
    var entries=await Task.Run(()=>KameraBatch.Discover(path,cts.Token));
    if(closing||cts.IsCancellationRequested)return null;
    if(entries.Length==0){message.Text="本层没有标准命名的扫描文件。改过文件名时可直接多选 JSON。";return null;}
    var dialog=new KameraPicker(this,entries);
    if(dialog.ShowDialog()==true)return dialog.Selected;
    message.Text="已取消选择，没有载入新文件。";return null;
   }catch(Exception e){message.Text=cts.IsCancellationRequested?"已取消选择。":e.Message;return null;}
   finally{running=null;Busy(false);}
  }
 }
}
