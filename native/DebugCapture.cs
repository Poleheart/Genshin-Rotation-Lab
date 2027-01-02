namespace Rotation;
partial class MainWin {
 bool reuseSeed=true;
 sealed partial class DebugPane{
   LibraryCommand[] DebugExamples()=>[
       new("奈芙尔 · 双草露",()=>Demo("04/dew-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("冰翎 · 最后一次",()=>Demo("03H/quill-local"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("桑多涅 · 事件块",()=>Demo("03F/sandrone-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("独立乘区 · 差异",()=>Demo("接口/three-zones-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("效果 2 · 跨修改器",()=>Demo("接口/public-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       null,new("召唤物 · 周期",()=>Demo("05A/summon-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("境界互斥 · 白厄先开",()=>Demo("05A/realms-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("遐蝶先开",()=>Demo("05A/reverse-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("双领域 · 双目标",()=>Demo("05B/overlap-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       null,new("境界互斥 · 领域减抗",()=>Demo("05B/sanctuary-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("联合排轴 · 来古士",()=>Demo("05H/joint-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("芙宁娜",()=>Demo("05D/salon-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("白厄",()=>Demo("05E/ember-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("遐蝶",()=>Demo("05F/ice-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       null,new("临时爆发许可",()=>Demo("05G/zandar-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("继续 · 重排一次",()=>Demo("05C1/then-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("命中时 · 逐目标重排",()=>Demo("05C1/contact-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("汇总 · 有效才重排",()=>Demo("05C1/complete-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("按序 · 第二个目标",()=>Demo("05C1/second-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       null,new("纯附着",()=>Demo("05C1/aura-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("周期 · 逐次加速",()=>Demo("05B1/cycle-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("动作参数 · 范围",()=>Demo("05B1/shape-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("角色 · 创建 Buff",()=>Demo("05B1/host-buff-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("装备 · 召唤物",()=>Demo("05B1/host-attack-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。"),
       new("三份领域与角色 Buff",()=>Demo("05B1/host-mixed-plan"),"载入示例并采集，会替换当前排轴，可用 Ctrl + Z 撤销。")
   ];
   UIElement Empty(){
     var card=Col(T("采集一次，再逐帧回看",White,17,true),
       Para("点上方「采集」记录当前排轴。回看时可以单步前进、后退或跳到断点。"),
       Para("在「文件」中设置样本与帧段，也可打开历史记录。",Dim),
       T("F10 单步　F11 下一事件　F8 下一帧",Blue,12),
       T("F5 继续　F9 断点　按住 Shift 反向",Dim,12));
     card.MaxWidth=450;card.HorizontalAlignment=HorizontalAlignment.Center;card.Margin=M(12,18);
     return Scroll(card);
   }
   internal async void Demo(string id)=>await LoadExample(id);
   internal async Task LoadExample(string id){
     if(w.busy)return;
     try{
       var sample=J.Parse(File.ReadAllText(Path.Combine(Root,"examples",id+".json")));
       await Bridge("check",sample);
       if(w.busy)return;
       w.plan=sample;w.zone=1;w.Mark();w.Reload();
       w.capturePrefs=new(){["sample"]=1,["start"]=0,["limit"]=50000,["values"]=true,["port"]=""};
       await w.Simulate(w.capturePrefs);
       if(Run==null||!ReferenceEquals(w.plan,sample)||w.Points.Stops.Count!=0)return;
       var anchor=id switch {
         "05H/joint-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="blocked"),
         "05G/zandar-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="enemyRequest"&&x.Port=="permit"),
         "05D/salon-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="spawn"),
         "05E/ember-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="claim"),
         "05F/ice-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="vitality"),
         "05C1/then-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="attack"&&x.State=="then"),
         "05C1/contact-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="attack"&&x.State=="contact"),
         "05C1/complete-plan" or "05C1/second-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="attack"&&x.State=="complete"),
         "05C1/aura-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="attack"&&x.State=="applied"),
         "05B1/host-buff-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="capture"&&x.Frame==1),
         "05B1/host-mixed-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="grant"&&x.Mount.StartsWith("object/demo_field/")),
         "05B1/shape-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="field"),
         "05B1/cycle-plan" or "05B1/host-attack-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="pulse"),
         "05B/overlap-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="leave"),
         "05B/sanctuary-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="blocked"),
         "05A/summon-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="pulse"),
         "05A/realms-plan" or "05A/reverse-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="object"&&x.State=="blocked"),
         "04/dew-plan"=>Run.Rows.FirstOrDefault(x=>x.Key=="草露"&&x.Kind=="consume"),
         "03F/sandrone-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="timeline"&&x.Group!=""),
         "03H/quill-local"=>Run.At(180).FirstOrDefault(x=>x.Kind=="reserve"&&x.Target==1),
         "接口/public-plan"=>Run.Rows.FirstOrDefault(x=>x.Kind=="store"),
         _=>Run.FirstDifference()};
       if(anchor!=null){w.GoTrace(anchor,"已定位示例");if(id=="04/dew-plan")Scope(6);else if(id.StartsWith("05A/")||id.StartsWith("05B/")||id.StartsWith("05B1/")&&anchor.ObjectRecord)Scope(15);Show(anchor.CombatRule?2:anchor.Kind=="timeline"?1:0);}
     }catch(Exception e){Warn(e.Message);}
   }
   int MaxFrame=>Math.Min(MaxPlanFrames,(int)Math.Floor(w.plan["duration"].D()*60));
   internal void Capture(){
     if(w.busy){w.status.Text="当前模拟进行中，可点击停止模拟后重新采集";return;}
     var q=w.capturePrefs;
     if(q["start"].I()>MaxFrame||q["end"].I()>MaxFrame||q["actor"].I(-1)>=w.Team.Count||q["sample"].I()>w.plan["iterations"].I()){
       CaptureDialog();return;
     }
     long seed=w.reuseSeed?(long)((w.comparison??Run)?.Meta["batchSeed"].D()??0):0;
     _=w.Simulate(q,seed);
   }
   static NumericField Integer(int n,int low,int high,double width=96)=>new(n.ToString(),low,high,true,null,width);
   void CaptureDialog(){
     var q=w.capturePrefs;int max=MaxFrame,runs=w.plan["iterations"].I();
     var dlg=Dialog(w,"采集设置",620,543);
     var sample=Integer(Math.Clamp(q["sample"].I(),1,runs),1,runs);
     var start=Integer(Math.Min(q["start"].I(),max),0,max);
     var end=Integer(Math.Min(q["end"].I(max),max),0,max);
     var all=Check("至战斗结束",q["end"]==null,v=>end.IsEnabled=!v);end.IsEnabled=all.IsChecked!=true;
     var member=Pick(new[]{"全部队员与队伍共享事件"}.Concat(w.Team.Select((x,i)=>(i+1)+"  "+w.Name(x["id"].Str()))),q["actor"].I(-1)<w.Team.Count?q["actor"].I(-1)+1:0,null,254);
     var limit=Integer(q["limit"].I(),1,200000,123);
     var port=Box(q["port"].Str(),231);port.ToolTip="精确匹配引擎端口、变量名、效果槽位、节点编号或编译路径";
     var values=Check("记录中间值与生成进度",q["values"]?.Yes()!=false,_=>{});
     var seeded=Check("复用对照或上次采集的批次种子",w.reuseSeed,_=>{});seeded.IsEnabled=w.plan["fixedSeed"]==null;
     var tip=T("",Gold,12);
     void Apply(bool run){
       int lo=int.Parse(start.Text),hi=all.IsChecked==true?max:int.Parse(end.Text);
       if(hi<lo){tip.Text="结束帧不能早于起始帧";return;}
       if(Encoding.UTF8.GetByteCount(port.Text.Trim())>160){tip.Text="端口名称请控制在 160 字节内";return;}
       var next=new Obj{["sample"]=int.Parse(sample.Text),["start"]=lo,["port"]=port.Text.Trim(),["values"]=values.IsChecked==true,["limit"]=int.Parse(limit.Text)};
       if(all.IsChecked!=true)next["end"]=hi;
       if(member.SelectedIndex>0)next["actor"]=member.SelectedIndex-1;
       w.capturePrefs=next;w.reuseSeed=seeded.IsChecked==true;
       dlg.DialogResult=true;
       if(run)Capture();
     }
     var items=Col(T("记录一个样本",White,17,true),Para("批次统计保留全部样本的均值。逐帧、逐击和战斗日志展示所选样本。"),
       Labelled("样本编号",Row(sample,T("/ "+runs,Dim))),
       Labelled("战斗帧",Wrap(start,T("至",Dim),end,all)),
       Labelled("行为来源",Row(member)),Labelled("端口或变量",Row(port,Btn("当前项",()=>{if(RowNow!=null)port.Text=RowNow.Port!=""?RowNow.Port:RowNow.Key;}))),
       Labelled("记录上限",Row(limit,T("最多 200,000 条",Dim))),values,seeded,
       Para(w.plan["fixedSeed"]!=null?"本方案已固定批次种子 "+w.plan["fixedSeed"]:"未固定种子时，首次采集会生成可复现的临时种子。"),
       Para("只选队员时会略去无归属的队伍共享事件。追踪草露生成时请选全部。过滤或超出上限的内容会标记为「未采集」。"));
     var footer=Docked(tip,right:Row(Btn("取消",dlg.Close),Btn("应用",()=>Apply(false)),Btn("开始采集",()=>Apply(true),true)));
     var layout=Docked(Scroll(items),bottom:footer);layout.Margin=M(17,12);dlg.Content=layout;dlg.ShowDialog();
   }
   void Export(){
     if(Run==null)return;
     var file=new Microsoft.Win32.SaveFileDialog{Filter="调试记录|*.json",FileName=$"逐帧调试-样本{Run.Sample}-F{Run.Interval}.json"};
     if(file.ShowDialog(w)!=true)return;
     try{
       TraceArchive.Write(file.FileName,Run,w.result,Frame,RowNow?.Seq??0);
       w.GoTrace(RowNow,"已导出调试记录及已匹配的源图");
     }catch(Exception e){Warn(e.Message);}
   }
 }
}
