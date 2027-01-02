using static Rotation.InventoryView;
namespace Rotation;

partial class MainWin {
 sealed partial class InventoryImport {
  readonly Button folder,help,back,cancel,toggleOptions,toggleCorrection;
  readonly StackPanel extraOptions,correctionPane;
  readonly TextBlock optionNote=Para("",Gold),noticeTitle=T("",White,16,true),noticeBody=Para("");
  readonly FrameworkElement pending;
  readonly WrapPanel guideSources=Wrap(),previewSources=Wrap();
  readonly ScrollViewer guide;
  readonly FrameworkElement preview;
  readonly ScrollViewer side;
  bool showGuide;

  // The same file pickers move into the compact header once there is a preview.
  ScrollViewer BuildGuide(){
   var icon=win.AreaIcon("\uE8E5");
   icon.FontSize=28;icon.Foreground=B(Blue);icon.Margin=M(0,0);
   var title=T("拖入背包文件或扫描目录",White,20,true);
   title.Margin=M(10,0);
   var heading=Row(icon,title);heading.HorizontalAlignment=HorizontalAlignment.Center;
   guideSources.HorizontalAlignment=HorizontalAlignment.Center;
   guideSources.Margin=new Thickness(0,14,0,6);
   var description=Para("可多选 JSON、CSV，也可以拖入一个 GenshinData 文件夹。",Dim);
   description.TextAlignment=TextAlignment.Center;
   var drop=Block(Col(heading,guideSources,description),"#222F3D",22);
   drop.BorderBrush=B("#456381");drop.BorderThickness=new Thickness(1);
   drop.CornerRadius=new CornerRadius(8);drop.Margin=new Thickness(0,0,0,16);
   var rows=Col(drop,T("该选哪个文件？",White,16,true));
   void Entry(string name,string example,string note,bool primary=false){
    var line=Wrap(T(name,primary?Blue:White,14,true),T(example,primary?White:Dim,13));
    var entry=Block(Col(line,Para(note)),PanelBg,6);
    entry.BorderBrush=B("#363D47");entry.BorderThickness=new Thickness(0,0,0,1);
    rows.Children.Add(entry);
   }
   Entry("角色与装备","genshinData_GOOD_*.json",
    "Inventory Kamera 用户优先选这个主文件。也可选 GenshinData 目录，按导出时间选一批。",true);
   Entry("其他背包","GOOD v1 / v2 / v3  ·  JSON",
    "支持 Genshin Optimizer、Amenoma、YAS 等工具的 GOOD 导出。按实际内容读取角色、武器、圣遗物和材料。");
   Entry("仅圣遗物","莫娜 v1 / 原魔  ·  JSON","扫描器里选择莫娜格式或原魔的无版本数组格式。");
   Entry("仅材料","Amenoma 材料包 / 材料 CSV","CSV 表头为 key,count,state,date，可在最后加 source。请用 UTF-8 保存。");
   Entry("扫描附带文件","genshinData_obtained_*.json  /  genshinData_currency_*.json",
    "obtained 只补角色获取日期，currency 只供临时查看。与主文件合选时，请选同目录、同一时间的文件。");
   var note=Para("单次最多 16 个文件，每个不超过 16 MiB，合计不超过 32 MiB。排轴方案和 Lunaris 战斗记录请从「文件」菜单打开。");
   note.Margin=new Thickness(6,14,6,2);rows.Children.Add(note);
   rows.MaxWidth=780;rows.Margin=new Thickness(18,20,18,20);
   rows.VerticalAlignment=VerticalAlignment.Center;
   var pane=Scroll(rows);pane.VerticalContentAlignment=VerticalAlignment.Stretch;
   pane.Tag="inventory-file-guide";return pane;
  }

  void ToggleGuide(bool show){
   showGuide=show;
   if(WalletVisible)RefreshKamera();
   RefreshImportView();
   if(show){guide.ScrollToTop();choose.Focus();}
   else help.Focus();
  }
  string FileProblem(string problem){
   var number=Regex.Match(problem,@"文件\s*(\d+)\s*·");
   int index=int.TryParse(number.Groups[1].Value,out int n)?n-1:names.Length==1?0:-1;
   if(index<0||index>=names.Length||index>=files.Count||manual||fromRoster)return problem;
   var name=names[index];
   var content=files[index]["text"].Str().TrimStart('\uFEFF');
   if(name.EndsWith(".csv",StringComparison.OrdinalIgnoreCase)&&
      !Regex.IsMatch(content,@"\Akey,count,state,date(?:,source)?(?:\r?\n|\z)"))
    return $"「{name}」的材料表头不匹配。请把第一行改成 key,count,state,date，也可在最后加 ,source。请用 UTF-8 保存后重新选取文件。";
   if(!problem.Contains("未识别的格式"))return problem;
   if(content.Contains("\"gameVersion\"")&&content.Contains("\"hits\"")&&content.Contains("\"abilities\""))
     return $"「{name}」是战斗记录。请在主窗口选择「文件 → 导入 Lunaris 战斗记录」。";
   if(content.Length<=1024*1024&&content.Contains("\"team\"")&&content.Contains("\"steps\"")){
    try{
     using var json=JsonDocument.Parse(content,new JsonDocumentOptions{MaxDepth=32});
     if(json.RootElement.ValueKind==JsonValueKind.Object&&
       json.RootElement.TryGetProperty("team",out var team)&&team.ValueKind==JsonValueKind.Array&&
       json.RootElement.TryGetProperty("steps",out var steps)&&steps.ValueKind==JsonValueKind.Array)
      return $"「{name}」是排轴方案。请在主窗口用「文件 → 打开方案」。要导入练度，请改选扫描器导出的 GOOD 文件。";
    }catch(JsonException){return problem;}
   }
   return $"无法识别「{name}」。请在扫描器里选 GOOD、莫娜或原魔格式导出。使用 Inventory Kamera 时，优先选 genshinData_GOOD_*.json。";
  }
  void RefreshImportView(){
   bool intro=files==null||showGuide,busy=running!=null,selectable=!manual&&!fromRoster;
   guide.Visibility=intro?Visibility.Visible:Visibility.Collapsed;
   preview.Visibility=intro?Visibility.Collapsed:Visibility.Visible;
   var sources=intro?guideSources:previewSources;
   if(choose.Parent!=sources){
    (intro?previewSources:guideSources).Children.Clear();
    sources.Children.Add(choose);sources.Children.Add(folder);
    choose.Content=intro?"选择文件":"更换文件…";
    choose.Background=B(intro?"#396AA3":"#363A41");
    choose.MinWidth=folder.MinWidth=intro?132:0;
    choose.MinHeight=folder.MinHeight=intro?38:0;
   }
   choose.IsEnabled=folder.IsEnabled=!busy&&selectable;
   previewSources.Visibility=help.Visibility=selectable&&!intro?Visibility.Visible:Visibility.Collapsed;
   options.Visibility=files is {Count:>0}&&!WalletVisible?Visibility.Visible:Visibility.Collapsed;
   // A malformed row correction keeps the editor, so the draft can be repaired in place.
   bool waiting=files is {Count:>0}&&Report==null&&!WalletVisible&&(busy||rows.Count==0);
   pending.Visibility=waiting?Visibility.Visible:Visibility.Collapsed;
   body.Visibility=waiting?Visibility.Collapsed:Visibility.Visible;
   back.Visibility=showGuide&&files!=null?Visibility.Visible:Visibility.Collapsed;
   back.IsEnabled=!busy;help.IsEnabled=!busy;
   cancel.IsEnabled=!writing;
   cancel.Content=intro||WalletVisible||files is {Count:0}?"关闭":"取消并关闭";
   stop.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
   bool canPreview=!intro&&!busy&&!WalletVisible&&files is {Count:>0};
   run.Visibility=canPreview?Visibility.Visible:Visibility.Collapsed;
   run.IsEnabled=canPreview;
   run.Background=B(Report==null?"#396AA3":"#363A41");
   commit.Visibility=canPreview&&Report!=null?Visibility.Visible:Visibility.Collapsed;
   commit.IsEnabled=canPreview&&Report?["state"]!=null;
  }
  void UpdateOptions(){
   bool expanded=extraOptions.Visibility==Visibility.Visible;
   toggleOptions.Content=expanded?"收起选项 ▴":"导入选项 ▾";
   var notes=new List<string>();
   if(format.SelectedIndex>0)notes.Add(format.SelectedItem.ToString());
   if(mode.SelectedIndex>0)notes.Add(mode.SelectedItem.ToString());
   foreach(var item in new[]{subtract,repeat,missing,clear})
    if(item.IsChecked==true&&item.Visibility==Visibility.Visible)notes.Add(item.Content.ToString());
   optionNote.Text=string.Join("  ·  ",notes);
   optionNote.Visibility=!expanded&&notes.Count>0?Visibility.Visible:Visibility.Collapsed;
  }
  void ToggleCorrection(){
   bool expand=correctionPane.Visibility!=Visibility.Visible;
   correctionPane.Visibility=expand?Visibility.Visible:Visibility.Collapsed;
   toggleCorrection.Content=expand?"收起原始字段 ▴":"纠正原始字段 ▾";
   if(expand){correctionPane.UpdateLayout();Correction.BringIntoView();}
  }
  void ImportKeys(object sender,KeyEventArgs e){
   if(e.Handled||e.IsRepeat)return;
   var mods=Keyboard.Modifiers;
   if(e.Key==Key.Escape&&mods==ModifierKeys.None){
    if(running!=null)running.Cancel();
    else if(showGuide)ToggleGuide(false);
    else if(WalletVisible)RefreshKamera();
    else if(search.IsKeyboardFocusWithin&&search.Text.Length>0)search.Clear();
    else Close();
   }else if(e.Key==Key.O&&choose.IsEnabled&&mods==ModifierKeys.Control)PickFiles();
   else if(e.Key==Key.O&&folder.IsEnabled&&mods==(ModifierKeys.Control|ModifierKeys.Shift))PickFolder();
   else if(e.Key==Key.F&&mods==ModifierKeys.Control&&search.IsVisible&&search.IsEnabled){
    search.Focus();search.SelectAll();
   }else return;
   e.Handled=true;
  }
 }
}
