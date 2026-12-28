namespace Rotation;

sealed partial class BlueprintPane {
  ScrollViewer timelineScroll;
  NumericField cursorInput;
  string timelineDocument;
  int castStart=1;

  void RememberTimeline() {
    if(timelineDocument==null || !timelineMode)return;
    TimelineLocations[timelineDocument]=(playhead,tlPx,timelineScroll.HorizontalOffset,selTrack?.Id,selEvent?.Id);
  }

  void SyncTimelineDocument(bool skill) {
    if(timelineDocument!=s.Doc.Id) {
      RememberTimeline();
      timelineDocument=s.Doc.Id;
      playhead=0; tlPx=6; selTrack=null; selEvent=null;
      if(TimelineLocations.TryGetValue(timelineDocument,out var view)) {
        playhead=view.Frame; tlPx=view.Scale;
        selTrack=s.Doc.Tracks.FirstOrDefault(t=>t.Id==view.Track);
        selEvent=selTrack?.Events.FirstOrDefault(e=>e.Id==view.Event);
        timelineScroll.ScrollToHorizontalOffset(view.Scroll);
      } else timelineScroll.ScrollToHorizontalOffset(0);
      timelineMode=skill && wantTimeline;
      tlRoot.Visibility=timelineMode?Visibility.Visible:Visibility.Collapsed;
      viewport.Visibility=timelineMode?Visibility.Collapsed:Visibility.Visible;
      ResetCentreColumns();
    }
    // Undo and redo replace the complete document. Never edit stale objects.
    if(selTrack!=null && !s.Doc.Tracks.Contains(selTrack)) {
      selTrack=s.Doc.Tracks.FirstOrDefault(t=>t.Id==selTrack.Id);
      selEvent=selTrack?.Events.FirstOrDefault(e=>e.Id==selEvent?.Id);
    }
    if(selEvent!=null && selTrack?.Events.Contains(selEvent)!=true)selEvent=null;
  }

  internal bool LocateEvent(string id) {
    foreach(var track in s.Doc.Tracks) {
      var ev=track.Events.FirstOrDefault(e=>e.Id==id);
      if(ev==null)continue;
      selTrack=track;selEvent=ev;playhead=ev.Frame;timelineFocus=true;
      if(!timelineMode)SetTimeline(true);
      RenderTimeline();TimelineProps();
      timelineScroll.ScrollToHorizontalOffset(Math.Max(0,FrameX(playhead)-100));
      timelineScroll.ScrollToVerticalOffset(Math.Max(0,s.Doc.Tracks.IndexOf(track)*TlRow-30));
      return true;
    }
    return false;
  }

  // Reconcile only actual interface removals. Renaming and reordering keep
  // both wires and per-instance/clip overrides keyed by their declaration.
  internal static void ApplySkillDefinition(BlueprintDoc parent,BlueprintGroup group,BlueprintDoc draft){
    var prior=parent.Groups.ToDictionary(g=>g.Id,g=>GroupInterface.Exposed(g.Nodes).Select(x=>x.Id).ToHashSet());
    var sockets=parent.Groups.ToDictionary(g=>g.Id,g=>g.Nodes.Where(x=>ClockNodes.Boundary(x.Type)).Select(ClockNodes.Port).ToHashSet());
    var priorResults=parent.Groups.ToDictionary(g=>g.Id,g=>GroupInterface.Returns(g.Nodes).Select(x=>x.Id).ToHashSet());
    EvidenceBook.Merge(parent,group.Id,draft);
    group.Name=draft.Name;group.Nodes=draft.Nodes;group.Links=draft.Links;group.Panels=draft.Panels;
    foreach(var nested in draft.Groups){
      int index=parent.Groups.FindIndex(g=>g.Id==nested.Id);
      if(index<0)parent.Groups.Add(nested);else parent.Groups[index]=nested;
    }
    foreach(var def in parent.Groups){
      var removed=prior.GetValueOrDefault(def.Id)??new HashSet<string>();
      removed.ExceptWith(GroupInterface.Exposed(def.Nodes).Select(x=>x.Id));
      var missing=sockets.GetValueOrDefault(def.Id)??[];
      missing.ExceptWith(def.Nodes.Where(x=>ClockNodes.Boundary(x.Type)).Select(ClockNodes.Port));
      var dropped=priorResults.GetValueOrDefault(def.Id)??[];
      dropped.ExceptWith(GroupInterface.Returns(def.Nodes).Select(x=>x.Id));
      void Update(List<BlueprintNode> nodes,List<BlueprintLink> links){
        foreach(var caller in nodes.Where(t=>t.Type=="skillGroup"&&t.Key==def.Id)){
          if(def.Id==group.Id)caller.Name=def.Name;
          links.RemoveAll(l=>l.From.Node==caller.Id&&missing.Contains(l.From.Port)||l.To.Node==caller.Id&&missing.Contains(l.To.Port));
          foreach(string key in removed)caller.Overrides.Remove(key);
          links.RemoveAll(l=>l.From.Node==caller.Id&&l.From.Port.StartsWith("out.")&&dropped.Contains(l.From.Port[4..]));
          links.RemoveAll(l=>l.To.Node==caller.Id&&l.To.Port.StartsWith("arg.")&&removed.Contains(l.To.Port[4..]));
        }
      }
      Update(parent.Nodes,parent.Links);
      foreach(var nested in parent.Groups)Update(nested.Nodes,nested.Links);
      foreach(var block in parent.Tracks.SelectMany(t=>t.Events)){
        if(block.Group==def.Id)foreach(string key in removed)block.Overrides.Remove(key);
        foreach(var hook in block.Clip?.Hooks??[])if(hook.Group==def.Id)foreach(string key in removed)hook.Overrides.Remove(key);
      }
    }
    GroupInterface.Sync(parent);
  }

  // Edit the shared definition in a private undo session. Only Apply changes
  // the parent graph, and all references retain their stable group ID.
  void OpenTimelineGroup(string id,bool inline=false,string focusNode=null) {
    var group=s.Doc.Groups.FirstOrDefault(g=>g.Id==id);
    if(group==null){Tell("节点组引用已失效。",Gold);return;}
    var fragment=Blueprint.Parse(Blueprint.Serialize(new BlueprintDoc{
      Id=Blueprint.NewObjectId(),Name=group.Name,Kind="skill",Panels=group.Panels,Nodes=group.Nodes,Links=group.Links,Groups=s.Doc.Groups.Where(g=>g.Id!=id).ToList()
    }));
    EvidenceBook.Project(s.Doc,id,fragment);
    SocketInterfaces.Prepare(fragment);
    var edit=new BlueprintSession(s.Folder,fragment){Fragment=true,
      FragmentClips=s.Doc.Tracks.Where(t=>!t.Disabled&&t.Kind=="action").SelectMany(t=>t.Events).ToArray(),
      FragmentVariables=[..s.FragmentVariables,..s.Doc.Nodes.Where(n=>n.Type=="skillVar").Select(n=>n.Key)]};
    edit.Refresh();
    var pane=new BlueprintPane(w,edit){traceGroup=id};
    var original=JsonSerializer.Serialize(s.Doc.Groups);
    string ValidateGroup(){
      var draft=edit.Doc;
      var issues=Blueprint.CheckRaw(draft);
      var roots=draft.Nodes.Count(n=>Blueprint.HasExecIn(n.Type)&&!draft.Links.Any(l=>l.To.Node==n.Id&&l.To.Port=="in"));
      if(issues.Any(i=>i.Level==IssueLevel.Error)||roots!=1||draft.Nodes.Any(n=>n.Type is "skillEntry" or "skillVar" or "skillRealm" or "skillPowerRules")){
        return "需要一个执行起点和有效连线。请检查节点组。";
      }
      return null;
    }
    ShowFragment(pane,"节点组 · "+group.Name,"应用到全部引用",inline,ValidateGroup,
      ()=>ApplySkillDefinition(s.Doc,group,edit.Doc),
      ()=>s.Doc.Groups.Contains(group)&&original==JsonSerializer.Serialize(s.Doc.Groups),focusNode);
  }
}
