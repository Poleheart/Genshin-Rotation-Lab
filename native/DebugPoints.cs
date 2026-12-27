namespace Rotation;
partial class MainWin {
 sealed partial class DebugPane {
   void PointView(){
     Add(Wrap(Btn("添加条件…",()=>EditPoint(null),true),Btn("指定帧",()=>EditPoint(null,true)),Btn("上个断点",()=>w.TraceStep("continue",-1)),Btn("继续  F5",()=>w.TraceStep("continue"))));
     if(w.Points.Warning!="")Add(Para(w.Points.Warning,Gold));
     if(w.Points.Results.Count==0){
       Add(T("尚未添加观察点",White,16,true),Para("选中一条指令，按 F9 切换断点。用「添加条件」指定队员、实例、事件和数值范围。"),
         Para("观察显示当前游标之前最近一次实际读数。断言会在条件不成立时停下。日志和计次只读取已采集数据。"));return;
     }
     if(Run.Dropped>0||Run.Query["port"].Str()!=""||Run.Query["actor"]!=null||!Run.Query["values"].Yes())
       Add(Para("采集结果有过滤或截断，命中数和断言只涵盖现有记录。",Gold));
     foreach(var result in w.Points.Results.ToArray()){
       var p=result.Point;var hits=result.Rows;
       int seq=RowNow?.Seq??(Run.At(Frame).LastOrDefault()?.Seq??(Run.Rows.ElementAtOrDefault(Run.Lower(Frame))?.Seq-1??int.MaxValue));
       var last=result.Previous(seq);
       var toggle=Check(p.Mode,p.Enabled,v=>{p.Enabled=v;w.ChangePoints();});
       toggle.ToolTip=p.Expression;
       var title=Para(p.Summary,p.Enabled?White:Dim);title.ToolTip=p.Expression;
       var card=Col(Docked(title,left:toggle,right:T(result.Count,p.Mode=="断言"&&hits.Count>0?Gold:Green,12,true)));
       if(p.Enabled){
         if(p.Mode=="观察"){
           string value=last==null?Run.Absent(Frame):$"F{last.Frame}   #{last.Seq}   {p.Field}  "+(p.Read(last) is double val?TraceRow.Num(val):last.Result)+(last.Frame==Frame?"":"    最近记录");
           card.Children.Add(Para(value,last!=null?Green:Dim));
         }
         if(p.Mode=="日志")foreach(var x in hits.Where(x=>x.Seq<=seq).TakeLast(5))card.Children.Add(Ref(x));
         var prev=result.Previous(seq==int.MaxValue?seq:seq-1);
         var next=hits.FirstOrDefault(x=>x.Seq>seq);
         var nav=Wrap();
         if(prev!=null)nav.Children.Add(Ref(prev,"◀ F"+prev.Frame));
         if(last!=null)nav.Children.Add(Ref(last,"#"+last.Seq));
         if(next!=null)nav.Children.Add(Ref(next,"F"+next.Frame+" ▶"));
         if(hits.Count>0)nav.Children.Add(Btn("全部记录",()=>PointList(result)));
         if(nav.Children.Count!=0)card.Children.Add(nav);
       }
       card.Children.Add(Wrap(Btn("编辑",()=>EditPoint(p)),Btn("移除",()=>{w.Points.Points.Remove(p);w.ChangePoints();})));
       var wrap=Block(card,Back,5);wrap.Margin=M(2,4);Add(wrap);
     }
   }
   void PointList(ProbeResult result){
     var dialog=Dialog(w,result.Point.Mode+" · "+result.Point.Summary,882,537);
     var grid=Table(("帧","Time",70),("序号","Seq",70),("角色","Who",96),("操作","Operation",90),("节点 / 事件","Desc",0),("记录值","Result",171));
     grid.ItemsSource=result.Rows;
     void Select(){if(grid.SelectedItem is TraceRow row){dialog.DialogResult=true;w.GoTrace(row);}}
     grid.MouseDoubleClick+=(_,_)=>Select();
     dialog.Content=Docked(grid,Para(result.Point.Expression),Btn("定位所选记录",Select,true));
     dialog.ShowDialog();
   }
   void EditPoint(TraceProbe original,bool frameOnly=false){
     var point=original??(frameOnly||RowNow==null?new TraceProbe{AtFrame=Frame,Nth=1}:TraceProbe.For(RowNow));
     var dlg=Dialog(w,"条件与观察点",731,642);
     ComboBox Combo(string[] options,string choice,double width)=>Pick(options,Array.IndexOf(options,choice),null,width);
     var mode=Combo(TraceProbe.Modes,point.Mode,101);
     var field=Combo(TraceProbe.Fields,point.Field,122);
     var test=Combo(TraceProbe.Tests,point.Test,94);
     var threshold=Box(TraceRow.Num(point.Threshold,"G17"),112);
     var nth=Integer(point.Nth,0,200000,84);
     var who=Pick(new[]{"任意队员","队伍 · 共享"}.Concat(Run.Names),point.Actor+2??0,null,141);
     var kinds=Run.Rows.GroupBy(x=>x.Kind).Select(g=>(id:g.Key,label:g.Key=="object"?"召唤物与领域":g.Key=="attack"?"发射与结算":g.First().Operation)).ToList();
     if(point.Kind!=""&&!kinds.Any(k=>k.id==point.Kind))kinds.Add((point.Kind,point.Kind));
     kinds.Insert(0,("","任意事件"));
     var type=Pick(kinds.Select(x=>x.label),kinds.FindIndex(x=>x.id==point.Kind),null,140);
     TextBox Int(int? x)=>Box(x?.ToString()??"",85);
     var target=Int(point.Target);var frame=Int(point.AtFrame);var instance=Int(point.Instance);
     var key=Box(point.Key);var state=Box(point.State,137);var asset=Box(point.Asset);var slot=Box(point.AssetSlot,128);
     var node=Box(point.Node);var port=Box(point.Port,159);var mount=Box(point.Mount);var effect=Box(point.Slot,128);
     var group=Box(point.Group);var call=Box(point.Call);
     var block=Box(point.EventBlock);var cast=Box(point.Cast);var caption=Box(point.Caption);
     var enabled=Check("启用",point.Enabled,_=>{});
     var error=T("",Gold,12);
     void Submit(){
       try{
         int? Read(TextBox box,int max,string label){
           if(box.Text.Trim()=="")return null;
           if(!int.TryParse(box.Text,out int x)||x<0||x>max)throw new ArgumentException(label+"请填 0 至 "+max+" 或留空");
           return x;
         }
         string Option(ComboBox box)=>box.SelectedItem?.ToString()??"";
         if(!double.TryParse(threshold.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number))throw new ArgumentException("请输入有效的条件数值");
         if(mode.SelectedIndex==2&&test.SelectedIndex==0)throw new ArgumentException("请为断言选择要验证的条件");
         var p=new TraceProbe{Mode=Option(mode),Enabled=enabled.IsChecked==true,Caption=caption.Text.Trim(),
            Actor=who.SelectedIndex<1?null:who.SelectedIndex-2,WhoId=Run.Plan["team"].At(who.SelectedIndex-2)?["id"].Str()??"",
            Kind=kinds[type.SelectedIndex].id,State=state.Text.Trim(),Key=key.Text.Trim(),Asset=asset.Text.Trim(),AssetSlot=slot.Text.Trim(),Node=node.Text.Trim(),
            Group=group.Text.Trim(),Call=call.Text.Trim(),Port=port.Text.Trim(),Mount=mount.Text.Trim(),Slot=effect.Text.Trim(),Cast=cast.Text.Trim(),EventBlock=block.Text.Trim(),
            Target=Read(target,int.MaxValue,"目标"),AtFrame=Read(frame,MaxPlanFrames,"帧"),Instance=Read(instance,int.MaxValue,"实例"),
            Test=Option(test),Field=Option(field),Threshold=number,Nth=int.Parse(nth.Text)};
         if(original==null)w.Points.Points.Add(p);else w.Points.Points[w.Points.Points.IndexOf(original)]=p;
         dlg.DialogResult=true;w.ChangePoints();Show(3);
       }catch(Exception e){error.Text=e.Message;}
     }
     var items=Col(Para("空项匹配全部。编号按本次执行记录精确匹配。使用记录中的原始数值，20% 填 0.2，解算功率 33 点填 330。断言的第 N 次按匹配顺序计数，其他类型按满足条件的次数计数。"),
       Labelled("类型",Wrap(mode,enabled,T("第",Dim),nth,T("次    0 表示每次",Dim))),
       Labelled("名称",caption),Labelled("队员与事件",Wrap(who,type,T("状态",Dim),state)),
       Labelled("指定帧",Wrap(frame,T("目标",Dim),target,T("实例编号",Dim),instance)),
       Labelled("事件或变量键",key),Labelled("来源",Docked(asset,right:Row(T("入口",Dim),slot))),
       Labelled("挂载编号",Docked(mount,right:Row(T("效果槽位",Dim),effect))),
       Labelled("节点",Docked(node,right:Row(T("端口",Dim),port))),
       Labelled("节点组",group),Labelled("调用节点",call),
       Labelled("事件块",block),Labelled("施放编号",cast),
       Labelled("条件",Wrap(field,test,threshold)),Para("断言在条件不成立时暂停。缺失的值不参与判断。断点和观察点只存在于本机，回看不会执行任何节点。"));
     var root=Docked(Scroll(items),bottom:Docked(error,right:Row(Btn("取消",dlg.Close),Btn("保存",Submit,true))));root.Margin=M(13,12);dlg.Content=root;dlg.ShowDialog();
   }
 }
}
