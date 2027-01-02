using System.Runtime.CompilerServices;
using System.ComponentModel;

namespace Rotation;

// Formatting is confined to presentation. Source rows and exports keep the
// original numbers. Numeric clipboard bindings deliberately bypass converters.
internal static class PreferenceTables {
  sealed class State {
    internal readonly Dictionary<DataGridColumn,DataGridLength> Widths=[];
    internal int Scale=100,Frozen;
    internal string Sort="时间顺序";
  }
  static readonly ConditionalWeakTable<DataGrid,State> tables=new();
  internal static string Damage(double value,int normal=0,bool axis=false){
    var cfg=Preferences.Current;
    string unit=cfg.Text("table.wan");
    bool wan=Math.Abs(value)>=10000&&unit!="关闭"&&(axis||unit=="总览与逐击");
    int digits=cfg.Number("table.digits");
    if(wan&&digits<0&&axis)return (value/10000d).ToString("0.#",CultureInfo.InvariantCulture)+"万";
    if(digits<0)digits=wan?2:normal;
    return (wan?value/10000d:value).ToString((cfg.Flag("table.group")?"N":"F")+digits,CultureInfo.InvariantCulture)+(wan?"万":"");
  }
  internal static string Percent(double value)=>value.ToString("F"+Preferences.Current.Number("table.percent"),CultureInfo.InvariantCulture)+"%";
  internal static void Register(DataGrid table){
    tables.Add(table,new());
    table.SetResourceReference(DataGrid.RowHeightProperty,"ReportRowHeight");
    table.Loaded+=(_,_)=>Update(table);
    var columns=table.Columns.OfType<DataGridTextColumn>().ToArray();
    bool perHit=columns.Any(c=>(c.Binding as Binding)?.Path.Path=="Critical");
    bool numeric=false;
    foreach(var column in columns){
      var field=(column.Binding as Binding)?.Path.Path;
      if(field is not ("Amount" or "SourceDps" or "SourceShare"))continue;
      numeric=true;
      column.SortMemberPath=field=="Amount"?(perHit?"Damage":"Total"):field;
      column.ClipboardContentBinding=new Binding(column.SortMemberPath);
    }
    if(numeric)table.CopyingRowClipboardContent+=(_,e)=>{
      for(int i=0;i<e.ClipboardRowContent.Count;i++){
        var cell=e.ClipboardRowContent[i];
        if(cell.Column is DataGridTextColumn{Binding:Binding binding}&&PreferenceNumber.Raw(e.Item,binding.Path.Path) is double value)
          e.ClipboardRowContent[i]=new(e.Item,cell.Column,value.ToString("R",CultureInfo.InvariantCulture));
      }
    };
  }
  // Workspace files store logical column widths. A user's drag, a layout
  // restore and the appearance scale can happen in any order.
  internal static DataGridLength OriginalWidth(DataGrid source,DataGridColumn column){
    if(!column.Width.IsAbsolute||!tables.TryGetValue(source,out var state))return column.Width;
    if(state.Widths.TryGetValue(column,out var width)&&Math.Abs(column.Width.Value-width.Value*state.Scale/100)<=.1)return width;
    return new DataGridLength(column.Width.Value*100/state.Scale);
  }
  internal static void ApplyWidth(DataGrid table,DataGridColumn column,DataGridLength logical){
    if(!tables.TryGetValue(table,out var state)){column.Width=logical;return;}
    if(!logical.IsAbsolute){state.Widths.Remove(column);column.Width=logical;return;}
    state.Widths[column]=logical;
    column.Width=new DataGridLength(logical.Value*state.Scale/100);
  }
  internal static void Update(DataGrid table,bool replace=false){
    if(!tables.TryGetValue(table,out var state)||table.Columns.Count==0)return;
    var cfg=Preferences.Current;
    int width=cfg.Number("table.width"),frozen=Math.Min(cfg.Number("table.frozen"),Math.Max(0,table.Columns.Count-1));
    if(state.Scale!=width){
      foreach(var c in table.Columns){
        if(!c.Width.IsAbsolute)continue;
        if(!state.Widths.TryGetValue(c,out var original)||Math.Abs(c.Width.Value-original.Value*state.Scale/100)>.1)
          state.Widths[c]=original=new DataGridLength(c.Width.Value*100/state.Scale);
        c.Width=new DataGridLength(original.Value*width/100);
      }
      state.Scale=width;
      if(table.Tag is MainWin.ActionColumnLayout layout)layout.Fit();
    }
    if(state.Frozen!=frozen){table.FrozenColumnCount=frozen;state.Frozen=frozen;}
    if(table.Columns.All(c=>c.SortMemberPath!="Damage")||table.ItemsSource==null)return;
    string sort=cfg.Text("table.sort");
    if(sort!=state.Sort||replace&&sort!="时间顺序"){
      state.Sort=sort;
      table.Items.SortDescriptions.Clear();
      foreach(var c in table.Columns)c.SortDirection=null;
      if(sort!="时间顺序"){
        var direction=sort=="伤害从高到低"?ListSortDirection.Descending:ListSortDirection.Ascending;
        table.Items.SortDescriptions.Add(new(nameof(Hit.Damage),direction));
        table.Columns.First(c=>c.SortMemberPath=="Damage").SortDirection=direction;
      }
    }
  }
}

internal sealed class PreferenceGrid:DataGrid {
  protected override void OnItemsSourceChanged(System.Collections.IEnumerable oldItems,System.Collections.IEnumerable newItems){
    base.OnItemsSourceChanged(oldItems,newItems);
    PreferenceTables.Update(this,true);
  }
}

internal sealed record PreferenceTotal(string Prefix,double Value){
  internal string Formatted=>Prefix+PreferenceTables.Damage(Value,1);
}

internal sealed class PreferenceNumber:TextBlock {
  internal static string HitAmount(Hit hit)=>hit.Separate
    ?(hit.Kind=="shield"?"盾 ":"机关 ")+PreferenceTables.Damage(hit.DisplayDamage,1)
    :PreferenceTables.Damage(hit.Damage,1);
  readonly string field;
  internal PreferenceNumber(object item,string key){
    field=key;VerticalAlignment=VerticalAlignment.Center;TextTrimming=TextTrimming.CharacterEllipsis;
    DataContextChanged+=(_,_)=>Refresh();Loaded+=(_,_)=>Refresh();
    Refresh(item);
  }
  internal static double? Raw(object item,string key)=>(item,key) switch {
    (Hit hit,"Amount")=>hit.Damage,(MainWin.TargetLine row,"Amount")=>row.Total,
    (Item row,"SourceDps")=>row.SourceDps,(Item row,"SourceShare")=>row.SourceShare,
    _=>null
  };
  internal void Refresh(object item=null){
    if(Raw(item??DataContext,field) is not double value)return;
    Text=field=="SourceShare"?PreferenceTables.Percent(value):PreferenceTables.Damage(value,field=="SourceDps"?0:1);
    ToolTip=value.ToString("R",CultureInfo.InvariantCulture);
    if((item??DataContext) is Hit hit&&hit.Separate){
     Text=HitAmount(hit);
     ToolTip=hit.DisplayLabel+"，不计入本体扣血。排序和合计按实际计入的伤害。";
    }else if((item??DataContext) is MainWin.TargetLine line&&line.Other>0){
     if(value==0)Text=(line.First.Kind=="duck"?"机关 ":"盾 ")+PreferenceTables.Damage(line.Other,1);
     ToolTip=$"实际计入 {F(value,1)}　机关承伤 {F(line.Child,1)}　护盾吸收 {F(line.Shield,1)}";
    }
  }
}
