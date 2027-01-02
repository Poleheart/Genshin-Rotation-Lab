namespace Rotation;

partial class MainWin {
  sealed partial class ReleaseDesk {
    void Records(){
      var history=Col(T("模组库批次",Blue,14,true));
      int count=0;
      foreach(var batch in ReleaseStore.History(Home)){
        count++;
        var row=Col(T(batch.Title+"   ·   "+batch.Count+" 项",White,13,true),T(batch.Time+"   "+batch.Id[..8],Dim,11));
        history.Children.Add(Block(Docked(row,right:TaskButton("预检回退",async ()=>{
          var undo=await Prepare(_=>Task.FromResult(ReleaseStore.Undo(Home,batch.Id)));
          Present("回退批次 "+batch.Id[..8],"检查通过，等待确认。将更改 "+undo.Edits.Count+" 项。",
            undo.Notes.Concat(["","原批次记录"]).Concat(batch.Notes));
          actions.Children.Add(TaskButton("确认回退",()=>Commit(undo),true));
          Hint("回退按批次执行，不改变排轴快照。");
        })),Bar,4));
      }
      if(count==0)history.Children.Add(Para("暂时没有写入批次。"));
      history.Children.Add(T("排轴修订",Blue,14,true));count=0;
      foreach(var file in ReleaseRevision.Files(Home).Take(50)){
        count++;
        try{
          var rev=ReleaseRevision.Read(Home,file);
          var info=Col(T(rev["title"]+"   ·   "+rev["after"]["title"],White,13,true),T(rev["time"].Str(),Dim,11));
          history.Children.Add(Block(Docked(info,right:Btn("查看修订",()=>{
            Present("排轴修订",ReleaseCodec.Difference(rev["baseline"],rev["result"]),
              new[]{"记录于 "+rev["time"],"变更前    "+rev["before"]["title"],"变更后    "+rev["after"]["title"],""}.Concat(rev["notes"].AsArray().Select(x=>x.Str())));
            void Offer(string label,string section){
              actions.Children.Add(TaskButton(label,async ()=>{
                var b=new ReleaseBatch(label,[],[],["选用记录 "+rev["time"]]){Plan=rev[section].Copy()};
                ShowRevision(await ReleaseRevision.Compare(label,w.plan,b));
              }));
            }
            Offer("预览恢复旧版","before");Offer("预览应用新版","after");
            Hint("这里显示已保存的对照，预览恢复时会使用本机引擎重新试算。");
          })),Bar,4));
        }catch(Exception ex){history.Children.Add(Para("记录无法使用 · "+ex.Message,Gold));}
      }
      if(count==0)history.Children.Add(Para("暂时没有应用过新修订。"));
      body.Child=Block(Scroll(history),PanelBg,9);
    }
    void Play(J source)=>Start(async ()=>{
      var sample=source.Copy();sample["iterations"]=1;sample["fixedSeed"]??=90317;
      var data=await Bridge("run",sample);
      var replay=Replay(sample,data);
      Hint("本次试算使用独立副本。");
      replay.ShowDialog();
    });
    sealed record ReplayHit(int F,string Time,string Who,string Name,string Element,string Reaction,string Damage);
    internal Window Replay(J sample,J data){
      var view=Dialog(View,"只读回放   /   "+sample["title"],Math.Min(1030,View.Width),Math.Min(620,View.Height));
      var party=sample["team"].AsArray().Select(x=>x["avatar"]?["name"].Str()??w.people.GetValueOrDefault(x["id"].Str())?["name"].Str()??x["id"].Str()).ToArray();
      string Who(int i)=>i>=0&&i<party.Length?party[i]:"其他";
      var hits=Table(("帧","F",68),("时间","Time",86),("角色","Who",140),("伤害来源","Name",0),("元素","Element",75),("反应","Reaction",93),("伤害","Damage",128));
      hits.ItemsSource=data["hits"].AsArray().Select(h=>new ReplayHit(h[0].I(),(h[0].D()/60d).ToString("0.000")+" s",Who(h[1].I()),h[2].Str(),
        h[3].Str(),h[4].Str(),F(h[7].D(),2))).ToList();
      var frames=data["frames"].AsArray();
      // A queued hit and the engine's damage counter may be separated by a
      // frame. The table is a hit log, so sum through the selected frame.
      var totals=new double[frames.Count];
      for(int i=0;i<frames.Count;i++)totals[i]=(i==0?0:totals[i-1])+frames[i][5].D();
      var frame=Para("",White);
      var skills=new FrameSkillStates(data,sample);
      var bar=new Slider{Minimum=0,Maximum=frames.Count-1,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=M(9,6)};
      var index=new NumericField("0",0,frames.Count-1,true,s=>bar.Value=int.Parse(s),90);
      void At(){
        int i=(int)bar.Value;
        index.Text=i.ToString();
        var f=frames[i];
        var state=skills.At(i,f);
        frame.Text="F"+i+"   "+Who(f[0].I())+"    "+state.Caption+"    ·    体力 "+F(f[3].D(),1)+"    ·    当帧伤害 "+F(f[5].D(),2)+"    ·    命中累计 "+F(totals[i],2);
        frame.ToolTip=state.Active.Count==0?null:state.Summary(i,Who);
      }
      bar.ValueChanged+=(_,_)=>At();
      hits.SelectionChanged+=(_,_)=>{if(hits.SelectedItem is ReplayHit h)bar.Value=h.F;};
      At();
      var controls=Docked(bar,left:Row(Btn("−1",()=>bar.Value--),index,Btn("+1",()=>bar.Value++)));
      var heading=Wrap(T(sample["title"].Str(),White,15,true),T("只读  /  固定种子 "+sample["fixedSeed"]+"  ·  第 1 个样本",Blue),
        T("每秒伤害 "+F(data["dps"].D(),2),Green,14,true));
      view.Content=Block(Docked(hits,top:Col(heading,controls,frame),bottom:Wrap(T("点击一次命中定位对应帧。回放不会替换当前排轴。",Dim,12),Btn("关闭",view.Close))),PanelBg,12);
      return view;
    }
  }
}
