namespace Rotation;

partial class MainWin {
 sealed partial class EquippedWindow {
  string RoleText(J x)=>x==null?"未提供":$"等级 {x["level"]} / {x["cap"]}　·　{x["cons"]} 命\n基础天赋  {string.Join(" / ",x["talents"].AsArray().Select(t=>t.Str()))}";
  string WeaponText(J item,bool equipped){
   if(item==null)return "未提供";
   string key=item[equipped?"key":"weapon"].Str();
   var text=win.db["weapons"][key]?["name"].Str()??"自定义武器";
   var level=item[equipped?"level":"wl"];var max=item[equipped?"cap":"wcap"];
   return $"{text}　{level} / {max}　·　精炼 {item["refine"]} 阶";
  }
  string PieceText(J x,bool equipped){
   if(x==null)return "未提供";
   string key=x[equipped?"key":"set"].Str();
   string set=equipped?x["name"].Str():win.db["sets"][key].Str();
   if(string.IsNullOrEmpty(set))set=key==""?"散件":"自定义套装";
   string stats=string.Join("　",x["subs"].AsArray().Where(p=>p[0].Str()!="").Select(p=>win.InventStat(p[0].Str(),p[1])));
   string value=win.InventStat(x["main"].Str(),x["value"]);
   if(equipped&&StatInteger(x["star"],1,5)&&StatInteger(x["level"],0,20))set+=$"  {x["star"]}★ +{x["level"]}";
   return set+"　·　"+value+(stats.Length>0?"\n"+stats:"");
  }
  static string Marker(J x){
   if(x==null)return "";
   var notes=new List<string>();
   if(x["lock"].Yes())notes.Add("锁定");
   if(x["pinned"].Yes())notes.Add("禁借");
   if(x["reserve"].Str()!="")notes.Add("已预留");
   if(x["omit"].Yes())notes.Add("已忽略");
   if(x["usable"]?.Yes()==false)notes.Add("仅存档");
   return notes.Count==0?"":"　·　"+string.Join(" / ",notes);
  }
  void Present(){
   card.Children.Clear();body.ScrollToTop();
   if(FocusedRow is not EquippedChoice row){
    header.Text="选择角色";summary.Text=all.Count==0?"背包里还没有角色和穿戴记录。":"没有匹配的角色，请调整查找条件。";
    return;
   }
   var found=row.Build;
   var old=source["team"].At(row.Slot);
   bool append=row.Slot==source["team"].AsArray().Count;
   header.Text=row.Name+(append&&!row.Allowed?"　·　队伍外":append?"　·　加入空位 "+(row.Slot+1):row.Slot>=0?"　·　队伍位置 "+(row.Slot+1):"");
   summary.Text=(found!=null?$"{found.Count} / 6 件　·　":"")+(row.Problem??(row.Same?"配装与当前排轴一致":append?"使用默认开局条件，不添加动作":"队员与装备已匹配"));
   summary.Foreground=B(row.Problem!=null?Gold:row.Same?Dim:Green);
   if(found==null){
    card.Children.Add(Para("导入同一档案的角色、武器和五件圣遗物后即可核对。只扫描装备不会补建角色练度。"));
    return;
   }
   OfferGaps(found);
   var note=found.Unleveled>0?$"{found.Unleveled} 件 +0 圣遗物按当前属性计算。":"";
   if(found.Inactive>0)note+=$"{found.Inactive} 条未激活的副词条不计入结算。";
   if(note!="")card.Children.Add(Para(note,Blue));
   if(old!=null&&old["wp"].Str()!=""&&found.Gear[5] is {} w&&w["key"].Str()!=old["weapon"].Str())
    card.Children.Add(Para("武器更换后，原武器的专用参数将清空。",Gold));
   if(!stacked)LineRow("部位","当前排轴","已装备配装",false,0);
   string From(string value)=>old!=null?value:append?"空位":"—";
   var next=found.Member;
   LineRow("练度",From(RoleText(old)),RoleText(found.Actor),next!=null&&
    new[]{"level","cap","cons","talents"}.Any(k=>!J.DeepEquals(old?[k],next[k])),1);
   LineRow("武器",From(WeaponText(old,false)),WeaponText(found.Gear[5],true)+Marker(found.Gear[5]),next!=null&&
    new[]{"weapon","wl","wcap","refine"}.Any(k=>!J.DeepEquals(old?[k],next[k])),2);
   for(int i=0;i<5;i++){
    var current=old?["pieces"].At(i);
    LineRow(EquippedParts[i],From(PieceText(current,false)),PieceText(found.Gear[i],true)+Marker(found.Gear[i]),
     next!=null&&!J.DeepEquals(current,next["pieces"][i]),i+3);
   }
   OfferReplacement(found);
  }
  void LineRow(string label,string old,string now,bool changed,int row){
   string bg=row==0?Back:row%2==0?Bar:PanelBg;
   var name=T(label,changed?Green:Dim,12,true);
   var left=Para(old,Dim);var right=Para(now,row==0?Blue:changed?Green:White);
   if(stacked){
    left.Text="当前　"+old;right.Text="背包　"+now;
    card.Children.Add(Block(Col(name,left,right),bg,6));
   }else{
    var grid=new Grid();
    grid.ColumnDefinitions.Add(new(){Width=new GridLength(72)});
    for(int i=0;i<2;i++)grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
    Grid.SetColumn(left,1);Grid.SetColumn(right,2);
    grid.Children.Add(name);grid.Children.Add(left);grid.Children.Add(right);
    card.Children.Add(Block(grid,bg,row==0?4:6));
   }
  }
 }
}
