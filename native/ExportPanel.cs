namespace Rotation;

sealed partial class BlueprintPane {
  string selectedExport;
  void ExportRows(BlueprintNode panel){
    props.Children.Add(Para("将创建 Buff 的 Key 拖到 ＋，再选择要公开的效果。每个公开端口独立授权。",Dim));
    var entries=panel.Arguments;
    foreach(var item in entries){
      string label=item.Binding?.Name??item.Name;
      var host=PublicEffects.Input(s.Doc,item,"target");
      string tag=host?.Type=="createBuff"&&item.Binding!=null?PublicEffects.Describe(s.Doc,host,item.Binding.Slot).Property:"未绑定";
      props.Children.Add(Btn((item.Muted?"[M] ":"")+label+" · "+tag,()=>{
        selectedExport=item.Id;RefreshProps();
      },selectedExport==item.Id,item.Name+"  /  "+item.Binding?.Slot));
    }
    props.Children.Add(Btn("＋ 公开 Buff 效果",()=>NewSocket(new(panel.Id,SocketInterfaces.More,true),PortType.BuffKey)));
    if(entries.Count==0)return;
    var chosen=entries.FirstOrDefault(x=>x.Id==selectedExport)??entries[0];
    selectedExport=chosen.Id;
    int i=entries.IndexOf(chosen);
    props.Children.Add(T("公开 Buff 端口 "+(i+1),Blue,12,true));
    InterfaceRow(chosen.Name,name=>chosen.Name=name,
      i==0?null:()=>s.Edit(()=>SocketInterfaces.Reorder(s.Doc,chosen,-1)),
      i+1==entries.Count?null:()=>s.Edit(()=>SocketInterfaces.Reorder(s.Doc,chosen,1)),
      ()=>DeleteArgument(s.Doc,chosen));
    props.Children.Add(Btn(chosen.Muted?"启用此端口":"禁用此端口",()=>s.Edit(()=>chosen.Muted=!chosen.Muted)));
    PublicEffectProps(chosen);
  }
  void BindExport(PortTag from,PortTag to){
    if(to.PortId!="target"||from.PortId!="key")return;
    var publish=s.Doc.Nodes.FirstOrDefault(x=>x.Id==to.NodeId&&x.Type=="exposeBuff");
    var creator=s.Doc.Nodes.FirstOrDefault(x=>x.Id==from.NodeId&&x.Type=="createBuff");
    if(publish?.Binding==null||creator==null)return;
    var slots=BuffClosure.Slots(creator).ToList();
    var b=publish.Binding;
    // A replacement Key can also contain "first", but the old permission
    // is scoped to the original creator. Restore it only through undo.
    b.Slot=slots.Count==1?slots[0]:"";
    if(b.Slot!="")b.Unit=PublicEffects.Describe(s.Doc,creator,b.Slot).Unit;
    b.Write=false;
    selectedExport=publish.Id;
  }
}
