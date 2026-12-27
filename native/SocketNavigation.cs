namespace Rotation;

sealed partial class BlueprintPane {
  // Tab enters a draft in this area. Each draft has private undo history and
  // returns to its parent as a single edit. The property buttons still offer a
  // separate editor window for narrow split workspaces.
  readonly Grid editorStack=new();
  BlueprintPane activeChild;
  Action applyFragment,cancelFragment;
  string parentPath;
  string PathLabel=>string.IsNullOrWhiteSpace(parentPath)?s.Doc.Name:parentPath+"   ›   "+s.Doc.Name;

  // Modal parent actions must apply the deepest draft first. A rejected
  // validation leaves the child mounted with its unsaved changes intact.
  internal bool ApplyChildren(){
    if(activeChild==null)return true;
    activeChild.applyFragment?.Invoke();
    return activeChild==null;
  }

  void ShowFragment(BlueprintPane pane,string name,string applyTitle,bool inline,
      Func<string> validate,Action commit,Func<bool> stillCurrent,string focus=null){
    pane.traceParent=this;pane.traceRevision=pane.s.Revision;
    var dialog=inline?null:NestedWindow(name);
    var error=T("",Gold,12);error.TextWrapping=TextWrapping.Wrap;
    void Exit(){
      if(dialog!=null){dialog.Close();return;}
      if(activeChild!=pane)return;
      activeChild=null;
      editorStack.Children.RemoveAt(1);
      editorStack.Children[0].Visibility=Visibility.Visible;
      viewport.Focus();
    }
    void Apply(){
      if(!pane.ApplyChildren())return;
      pane.viewport.Focus();
      if(!stillCurrent()){
        error.Visibility=Visibility.Visible;
        error.Text="外层已在其他工作区修改或移除这个节点组。当前草稿无法覆盖新版本，请取消后重新进入。";
        return;
      }
      string problem=validate();
      if(!string.IsNullOrEmpty(problem)){error.Visibility=Visibility.Visible;error.Text=problem;return;}
      s.Edit(commit);
      Exit();
    }
    pane.applyFragment=Apply;pane.cancelFragment=Exit;
    if(dialog!=null){
      var actions=Wrap(Btn(applyTitle,Apply,true,"Tab 应用本层修改并返回"),Btn("取消",Exit,false,"Esc 放弃本层修改"),error);
      dialog.Content=Docked(pane,bottom:actions);
      dialog.PreviewKeyDown+=(_,e)=>pane.HandleKey(e);
      if(focus!=null)dialog.ContentRendered+=(_,_)=>pane.SelectNode(focus);
      dialog.ShowDialog();
      return;
    }
    if(activeChild!=null)return;
    activeChild=pane;
    pane.parentPath=PathLabel;
    var path=T(PathLabel+"   ›   "+name,White,12,true);
    path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=path.Text;
    var nav=Block(Docked(path,left:Btn("‹  返回   Tab",Apply,false,"应用本层修改并返回"),right:Btn("放弃本层   Esc",Exit)), "#203C42",3);
    var content=Docked(pane,top:nav,bottom:error);
    error.Visibility=Visibility.Collapsed;
    editorStack.Children[0].Visibility=Visibility.Collapsed;
    editorStack.Children.Add(content);
    pane.Loaded+=Ready;
    void Ready(object sender,RoutedEventArgs args){
      pane.Loaded-=Ready;
      pane.viewport.Focus();
      if(focus!=null)pane.SelectNode(focus);
    }
  }
}
