using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace Rotation;

internal static class AboutInfo {
  internal const string Badge="由粉丝制作";
  internal const string BriefNotice="本工具"+Badge+"，与《原神》官方无隶属或合作关系。模拟结果仅供参考。";
  internal const string Disclaimer="原神排轴是一款"+Badge+"的非官方战斗模拟与分析工具。米哈游及其关联公司未参与本工具的制作或发行。本工具与《原神》官方没有隶属或合作关系，也未获得官方背书。游戏名称、角色名称及相关标识归各自权利人所有。模拟结果受模型、版本和输入影响，实战表现请以游戏内为准。";
  // Only the fixed marker beside the executable selects a portable data directory.
  internal static bool Portable=>File.Exists(Path.Combine(Root,"portable.flag"));
  internal static string UserDirectory=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GenshinRotationLab","Desktop");
  internal static string DataDirectory=>Portable?Path.Combine(Root,"Data"):UserDirectory;
  internal static string McpDirectory=>Path.Combine(UserDirectory,"mcp","instances");
  internal static string VersionInfo(){
    var assembly=typeof(MainWin).Assembly;
    string info=assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"";
    var git=Regex.Match(info,@"\+([0-9a-f]{40,64})$");
    string revision=git.Success?git.Groups[1].Value:"未登记";
    string build="本地构建",target=RuntimeInformation.RuntimeIdentifier;
    try{
      var release=ReadManifest("RELEASE.json","genshin-rotation/distribution");
      if(release!=null&&Regex.IsMatch(release["commit"].Str(),@"\A[a-f0-9]{40,64}\z")&&
        Regex.IsMatch(release["target"].Str(),@"\A[a-z0-9-]{1,32}\z")&&Regex.IsMatch(release["release"].Str(),@"\A[0-9.]{1,24}\z")){
        revision=release["commit"].Str();target=release["target"].Str();build="发行版 "+release["release"].Str()+(Portable?"（便携版）":"");
      }
    }catch{build="本地构建（发行清单不可用）";}
    static string Fingerprint(string path){
      try{
        using var file=File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(file))[..12];
      }catch{return "不可用";}
    }
    return $"原神排轴　·　{Badge}\n桌面程序　{build}　{Fingerprint(assembly.Location)}\n"+
      $"模拟引擎　gcsim v2.50.0 本地修改版　{Fingerprint(Path.Combine(Root,"engine/gcsim.exe"))}\n"+
      $"数据版本　原模拟数据与 7.3 校准记录　{Fingerprint(Path.Combine(Root,"core/data.js"))}\n"+
      $"源码修订　{revision}\n发行目标　{target}　·　.NET {Environment.Version}";
  }
  internal static string Diagnostics(string version,bool hidePaths)=>version+
    (hidePaths?"\n路径已隐藏。":"\n程序目录　"+Root+"\n本机保存目录　"+Home);
  internal static Obj ReadManifest(string name,string format){
    string path=Path.Combine(Root,name);
    var f=new FileInfo(path);
    if(!f.Exists||f.Length>12*1024*1024)return null;
    var doc=J.Parse(File.ReadAllText(path),documentOptions:new(){MaxDepth=24}) as Obj;
    return doc?["format"].Str()==format&&doc["version"].I()==1?doc:null;
  }
  // Component manifests are local data. Do not open URLs, launch files, or
  // load arbitrary paths into the licence reader, even for a modified manifest.
  internal static string Text(string reference){
    if(reference.StartsWith("sync:",StringComparison.Ordinal)){
      var notices=ReadManifest("third_party/sync-notices.json","genshin-rotation/sync-notices");
      var entry=notices?["items"]?.AsArray().FirstOrDefault(x=>x["name"].Str()==reference[5..]);
      return entry?["text"]?.GetValue<string>()??throw new InvalidDataException("未找到角色同步组件的许可原文。");
    }
    if(reference.StartsWith("go:",StringComparison.Ordinal)){
      var go=ReadManifest("third_party/go-notices.json","genshin-rotation/go-notices");
      var group=reference=="go:runtime"?go:go?["modules"]?.AsArray().FirstOrDefault(m=>m["module"].Str()==reference[3..]);
      if(group?["notices"] is not Arr notices||notices.Count==0)throw new InvalidDataException("未找到该模块的许可原文。");
      return string.Join("\n\n",notices.Select(x=>x["name"].Str()+"\n\n"+x["text"].Str()));
    }
    string home=Root,file=reference;
    if(reference is "system:LICENSE.txt" or "system:ThirdPartyNotices.txt"){
      home=new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory()).Parent?.Parent?.Parent?.FullName??throw new InvalidDataException();
      file=reference[7..];
    }else if(reference is not ("LICENSE.txt" or "engine/LICENSE" or "engine/LICENSE-MIT" or "engine/js/LICENSE" or
        "runtime/LICENSE.txt" or "runtime/ThirdPartyNotices.txt" or
        "third_party/NSIS-LICENSE.txt" or "core/inventory-data.LICENSE.txt" or
        "docs/开发/构建与复测.md" or "docs/校准/机制与资料.md"))
      throw new InvalidDataException("此路径不是已登记的许可或说明文件。");
    var path=home;
    foreach(var part in file.Split('/')){
      path=Path.Combine(path,part);
      if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException("不读取重定向的许可文件。");
    }
    if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("许可文件过大。");
    var body=File.ReadAllText(path);
    if(file.EndsWith("/METADATA",StringComparison.Ordinal)){
      var match=Regex.Match(body,@"(?m)^License: .*(?:\r?\n[ \t].*)*");
      if(match.Success)return match.Value;
    }
    return body;
  }
}

partial class MainWin {
  void OpenAbout()=>AboutDialog(false).ShowDialog();
  void OpenLicenses()=>AboutDialog(true).ShowDialog();
  void ShowFirstNotice(){
    if(Content is not DockPanel shell)return;
    var seen=Path.Combine(Home,"notice-v1.txt");
    bool first=!File.Exists(seen);
    if(!first&&Preferences.Notice.Length==0)return;
    var notice=Para((first?AboutInfo.BriefNotice+" "+(AboutInfo.Portable?"便携版把个人资料保存在程序旁的 Data 文件夹。 ":""):"")+Preferences.Notice,White);
    var bar=new Border{Background=B("#283342"),Padding=M(8,3)};
    void Dismiss(){
      if(first)try{Atomic(seen,"1");}catch(Exception){status.Text="本次已关闭说明，未能保存关闭记录。";}
      shell.Children.Remove(bar);
    }
    var details=Btn("完整声明",OpenAbout);var close=Btn("知道了",Dismiss,true);
    var body=Docked(notice,right:Row(details,close));body.Background=Brushes.Transparent;
    bar.Child=body;DockPanel.SetDock(bar,Dock.Top);shell.Children.Insert(0,bar);
  }
  internal Window AboutDialog(bool licenses){
    var win=Dialog(this,"关于原神排轴　·　"+AboutInfo.Badge,Math.Min(924,SystemParameters.WorkArea.Width),Math.Min(694,SystemParameters.WorkArea.Height));
    var tabs=new TabControl();
    var title=Wrap(T("原神排轴",White,20,true),T(AboutInfo.Badge,Gold,13,true));
    string version=AboutInfo.VersionInfo();
    var foot=T("离线可查阅　·　不会自动访问外部链接",Dim,12);
    void Copy(string text){
      try{Clipboard.SetText(text);foot.Text="已复制到剪贴板。";}
      catch(ExternalException){foot.Text="剪贴板正忙，请稍后重试。";}
    }
    var diag=Btn("复制诊断信息",()=>{
      bool hide=Preferences.Saved.Flag("save.hidePaths");
      if(!hide&&MessageBox.Show(win,"诊断信息会包含本机目录和 Windows 用户名。仍要复制吗？","复制诊断信息",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
      Copy(AboutInfo.Diagnostics(version,hide));
    });
    var intro=Col(T("项目声明",Blue,15,true),Para(AboutInfo.Disclaimer,White),
      T("版本信息",Blue,15,true),Block(Para(version,White),Back,9),
      Wrap(Btn("复制脱敏版本信息",()=>Copy(version),true),diag,Btn("查看开源与第三方组件",()=>tabs.SelectedIndex=1)),
      Para("版本旁的 12 位标识取自本机文件摘要。复制脱敏版本信息不会带入 UID、路径、排轴或连接信息。"),
      T("源码与构建",Blue,15,true),
      Para("公开仓库的 native、core 和 engine/source 分别提供桌面、数据处理与修改版模拟器源码。可在组件页选中 gcsim，阅读当前 AGPL、历史 MIT 声明、构建步骤与参考资料。",White));
    tabs.Items.Add(new TabItem{Header="关于与版本",Content=Scroll(Block(intro,PanelBg,14))});
    tabs.Items.Add(new TabItem{Header="开源与第三方组件",Content=LicensePanel(Copy)});
    tabs.SelectedIndex=licenses?1:0;
    win.Content=Docked(tabs,Block(title,Back,8),Block(Docked(foot,right:Btn("关闭",win.Close)),PanelBg,6));
    win.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;win.Close();}};
    return win;
  }
  static FrameworkElement LicensePanel(Action<string> copy){
    Obj manifest;
    try{manifest=AboutInfo.ReadManifest("third_party/components.json","genshin-rotation/components");}
    catch{manifest=null;}
    if(manifest?["items"] is not Arr items||items.Count<1||items.Count>1000)
      return Block(Para("本地组件清单不可用。请核对 third_party/components.json。原始声明位于 LICENSE.txt、engine、runtime 和 third_party。",Gold),PanelBg,15);
    var search=Box("",178);search.ToolTip="按名称、用途或版本搜索";
    var groups=Pick(new[]{"全部分类"}.Concat(items.Select(i=>i["group"].Str()).Distinct()),0,null,142);
    var list=new ListBox{Background=B(Back),Foreground=B(White),BorderThickness=new Thickness(0),
      HorizontalContentAlignment=HorizontalAlignment.Stretch};
    ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
    var count=T("",Dim,12);
    var body=Box();body.IsReadOnly=true;body.TextWrapping=TextWrapping.Wrap;body.VerticalContentAlignment=VerticalAlignment.Top;
    body.AcceptsReturn=true;body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;body.Padding=M(10,7);
    var summary=new Border();var choose=Pick([], -1);var link=Btn("复制上游网址",()=>{});
    List<J> matches=[];string[] references=[];
    void Read(){
      int i=choose.SelectedIndex;
      if(i<0||i>=references.Length){body.Text="";return;}
      try{body.Text=AboutInfo.Text(references[i]);}
      catch(Exception){body.Text="本地说明不可用，请核对发行包是否完整。\n"+references[i];}
      body.ScrollToHome();
    }
    void Show(){
      int index=list.SelectedIndex;
      if(index<0||index>=matches.Count){summary.Child=Para("未找到匹配的组件。");references=[];choose.ItemsSource=null;link.IsEnabled=false;body.Text="";return;}
      var row=matches[index];var upstream=row["upstream"].Str();
      string location=row["location"].Str(),source=row["source"].Str();
      var heading=Wrap(T(row["name"].Str(),White,15,true),T(row["version"].Str(),Blue,12,true));
      var details=Para($"{row["use"]}　·　{row["change"]}\n位置　{location}\n源码或依据　{source}"+(upstream==""?"":"\n上游　"+upstream),White);
      var meta=Col(heading,details);if(row["note"].Str().Length>0)meta.Children.Add(Para(row["note"].Str()));
      summary.Child=meta;link.IsEnabled=upstream.StartsWith("https://",StringComparison.Ordinal);
      references=row["texts"].AsArray().Select(x=>x.Str()).ToArray();
      choose.ItemsSource=references.Select(p=>p.StartsWith("go:")?"模块许可原文　·　third_party/go-notices.json":
        p.StartsWith("sync:")?"同步组件许可原文　·　third_party/sync-notices.json":p).ToArray();
      choose.SelectedIndex=0;
    }
    link.Click+=(_,_)=>{if(list.SelectedIndex>=0)copy(matches[list.SelectedIndex]["upstream"].Str());};
    void FilterRows(){
      string q=search.Text.Trim();
      matches=items.Where(item=>(groups.SelectedIndex<=0||groups.SelectedItem?.ToString()==item["group"].Str())&&
        (item["name"].Str()+" "+item["use"]+" "+item["version"]+" "+item["group"]).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
      list.ItemsSource=matches.Select(x=>new ListBoxItem{Content=Col(T(x["name"].Str(),White,12,true),T(x["group"]+" · "+x["version"],Dim,11)),
        ToolTip=x["name"].Str(),Padding=M(4,3)}).ToArray();
      count.Text=$"{matches.Count} / {items.Count} 项";
      list.SelectedIndex=matches.Count>0?0:-1;Show();
    }
    search.TextChanged+=(_,_)=>FilterRows();groups.SelectionChanged+=(_,_)=>FilterRows();
    choose.SelectionChanged+=(_,_)=>Read();list.SelectionChanged+=(_,_)=>Show();
    FilterRows();
    var detail=Docked(body,Col(new ScrollViewer{Content=summary,MaxHeight=224,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
      Docked(choose,right:link)));
    var panel=Split(true,list,Block(detail,PanelBg,5),.29,145,255);
    return Docked(panel,Wrap(T("查找",Dim,12),search,groups,count,Btn("维护者核对项",()=>{
      body.Text=string.Join("\n\n",manifest["review"].AsArray().Select(t=>"•  "+t.Str()));body.ScrollToHome();
    })));
  }
}
