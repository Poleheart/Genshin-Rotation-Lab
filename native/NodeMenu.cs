namespace Rotation;

sealed partial class BlueprintPane {
  // Each category is assembled from the same allowed choices as direct search.
  // Storing the complete choice at the leaf preserves port and unit variants.
  sealed class MenuBranch(string title,string category,string path="",NodeChoice choice=null) {
    internal readonly string Title=title,Category=category,Path=path;
    internal readonly NodeChoice Choice=choice;
    internal readonly List<MenuBranch> Children=[];
    internal int Count=>Choice!=null?1:Children.Sum(item=>item.Count);
    internal bool Folder=>Choice==null;
    internal IEnumerable<MenuBranch> Leaves(){
      if(!Folder){yield return this;yield break;}
      foreach(var entry in Children)foreach(var child in entry.Leaves())yield return child;
    }
    internal static MenuBranch Build(string title,List<NodeChoice> choices,bool rule){
      var root=new MenuBranch(title,"");
      foreach(var c in choices){
        var names=NodeCategories.PathOf(c.Type,rule);
        var parent=root;
        foreach(string name in names){
          var group=parent.Children.FirstOrDefault(b=>b.Folder&&b.Title==name);
          if(group==null){
            group=new MenuBranch(name,names[0],parent.Path==""?name:parent.Path+"  ›  "+name);
            parent.Children.Add(group);
          }
          parent=group;
        }
        parent.Children.Add(new MenuBranch(c.MenuTitle,names[0],parent.Path,c));
      }
      root.Children.Sort((a,b)=>NodeCategories.Order(a.Title).CompareTo(NodeCategories.Order(b.Title)));
      return root;
    }
  }

  // In-canvas flyouts keep focus, text composition and keyboard navigation in
  // the originating editor, including an embedded dialog or split workspace.
  sealed partial class NodeMenu:Border {
    sealed class Level(MenuBranch parent){
      internal readonly MenuBranch Parent=parent;
      internal List<MenuBranch> Items=>Parent.Children;
      internal int Index=parent.Children.Count==0?-1:0;
      internal MenuBranch Current=>Index<0?null:Items[Index];
    }
    sealed class Column {
      internal readonly Border Panel=new(){Background=B("#202226"),BorderBrush=B("#50555E"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(4)};
      internal readonly TextBlock Caption=T("",Dim,11,true), Count=T("",Dim,11);
      internal readonly ItemsControl Rows=new(){Focusable=false};
      internal readonly ScrollViewer Scroll;
      internal readonly Border Header;
      internal readonly List<Border> Cells=[];
      internal Level Data;
      internal Column(FrameworkElement top){
        Scroll=Ui.Scroll(Rows);
        Scroll.Focusable=false;
        Header=Block(Docked(Caption,right:Count),"#202226",0);
        Header.Height=24;
        var title=Col(Header);
        if(top!=null)title.Children.Add(top);
        Panel.Child=Docked(Scroll,top:title);
        Panel.Focusable=false;
      }
      internal void Highlight(bool reveal=false){
        for(int i=0;i<Cells.Count;i++){
          var cell=Cells[i];
          cell.Background=Data.Index==i?B("#355E87"):Brushes.Transparent;
        }
        if(reveal&&Data.Index>=0)Cells[Data.Index].BringIntoView();
      }
    }

    const double RowHeight=27;
    readonly Point origin;
    readonly MenuBranch root;
    readonly List<MenuBranch> leaves;
    readonly Canvas board=new(){Background=Brushes.Transparent,ClipToBounds=true};
    readonly Column[] columns;
    readonly List<Level> levels=[];
    readonly Action<NodeChoice> choose;
    readonly Action cancel;
    readonly DispatcherTimer hover=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(145)};
    readonly TextBlock placeholder=T("搜索节点…","#9CA6B4",12);
    readonly Button view;
    bool flat,loaded,flipped;
    int capacity,first;
    Column waiting;
    Window owner;
    int requested;
    Point? lastMouse;
    internal readonly TextBox Query=Ui.Box();
    internal ItemsControl Results=>columns[0].Rows;
    internal NodeChoice SelectedGuide=>levels.LastOrDefault()?.Current?.Choice;

    internal NodeMenu(MenuBranch root,Point at,bool list,Action<NodeChoice> choose,Action cancel){
      origin=at;this.root=root;flat=list;this.choose=choose;this.cancel=cancel;
      leaves=root.Leaves().ToList();
      Child=board;Background=Brushes.Transparent;ClipToBounds=true;
      Query.ToolTip="输入名称、分类或英文编号";
      Query.Margin=new Thickness(1,0,3,4);Query.FontSize=13;Query.Height=28;
      Query.Background=B("#14171B");Query.BorderBrush=B("#54677D");Query.Padding=M(7,2);
      placeholder.IsHitTestVisible=false;placeholder.Margin=new Thickness(9,0,5,4);
      var holder=new Grid{Children={Query,placeholder}};
      view=Btn("",Toggle);
      view.Margin=new Thickness(0,0,1,4);view.MinWidth=45;view.Height=28;view.FontSize=12;view.Focusable=false;view.Padding=M(3,0);
      var controls=Docked(holder,right:view);controls.Height=32;
      columns=[new(controls),new(null),new(null)];
      foreach(var col in columns){
        board.Children.Add(col.Panel);
        col.Header.MouseLeftButtonUp+=(_,e)=>{
          if(col.Data!=null&&levels.IndexOf(col.Data)>0){BackTo(levels.IndexOf(col.Data)-1);e.Handled=true;}
        };
        col.Panel.MouseEnter+=(_,_)=>{
          if(waiting!=col)CancelHover();
          // The cursor can cross a neighbouring row diagonally on its way
          // to an open submenu. Restore the still-active parent highlight.
          int depth=levels.IndexOf(col.Data);
          if(depth>first){
            var parent=columns[depth-first-1];
            parent.Data.Index=parent.Data.Items.IndexOf(col.Data.Parent);
            parent.Highlight();
          }
        };
        col.Scroll.ScrollChanged+=(_,e)=>{
          if(e.VerticalChange!=0&&col.Data!=null&&levels.IndexOf(col.Data) is int i&&i>=0&&i+1<levels.Count)
            BackTo(i,false);
        };
      }
      Query.TextChanged+=(_,_)=>Refresh();
      hover.Tick+=(_,_)=>OpenPending();
      KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
      Loaded+=(_,_)=>{
        loaded=true;
        owner=Window.GetWindow(this);
        if(owner!=null){
          owner.PreviewMouseDown+=OutsidePress;
          owner.Deactivated+=Deactivate;
        }
        ArrangeColumns();Query.Focus();
      };
      Unloaded+=(_,_)=>{
        loaded=false;CancelHover();
        if(owner==null)return;
        owner.PreviewMouseDown-=OutsidePress;
        owner.Deactivated-=Deactivate;
        owner=null;
      };
      SizeChanged+=(_,_)=>{if(loaded)ArrangeColumns();};
      PreviewKeyDown+=OnKey;
      PreviewMouseDown+=(_,e)=>{
        if(e.ChangedButton==MouseButton.Right||e.OriginalSource==board||e.OriginalSource==this){
          e.Handled=true;cancel();
        }
      };
      PreviewMouseWheel+=(_,_)=>CancelHover();
      Refresh();
    }

    // Keep the first click on another workspace or inspector usable. Never
    // dismiss the next menu while this detached one is awaiting Unloaded.
    void OutsidePress(object sender,MouseButtonEventArgs e){
      if(Parent!=null&&e.OriginalSource is Visual v&&v!=this&&!IsAncestorOf(v))cancel();
    }
    void Deactivate(object sender,EventArgs e){if(Parent!=null)cancel();}
    bool Listing=>flat||Query.Text.Trim().Length>0;
    void Toggle(){
      flat=!Listing;
      if(Query.Text!="")Query.Clear();else Refresh();
      Query.Focus();
    }
    void Refresh(){
      CancelHover();lastMouse=null;
      placeholder.Visibility=Query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
      view.Content=Listing?"分类":"列表";
      view.ToolTip=Listing?"清除搜索，返回分级菜单":"按列表显示全部可用节点";
      levels.Clear();
      if(!Listing)levels.Add(new(root));
      else{
        var terms=Query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var results=new MenuBranch(root.Title,"");
        bool Match(string label)=>terms.All(p=>label.Contains(p,StringComparison.OrdinalIgnoreCase));
        var hits=leaves.Where(b=>Match(b.Choice.Label+" "+b.Path+" "+b.Choice.Type))
          .OrderBy(b=>terms.Length>0&&!Match(b.Choice.Label)?1:0)
          .ThenBy(b=>b.Choice.Order);
        results.Children.AddRange(hits);
        levels.Add(new(results));
      }
      ArrangeColumns();
    }
    void BackTo(int index,bool focus=true){
      CancelHover();
      if(index<0||index>=levels.Count)return;
      levels.RemoveRange(index+1,levels.Count-index-1);
      ArrangeColumns();
      if(focus)Query.Focus();
    }
    void Open(int index,bool allowLeaf){
      CancelHover();
      if(index<0||index>=levels.Count)return;
      var current=levels[index].Current;
      if(current==null)return;
      if(!current.Folder){if(allowLeaf)choose(current.Choice);return;}
      if(index+1<levels.Count&&current==levels[index+1].Parent)return;
      levels.RemoveRange(index+1,levels.Count-index-1);
      levels.Add(new(current));
      ArrangeColumns();Query.Focus();
    }
    void CancelHover(){hover.Stop();waiting=null;}
    void OpenPending(){
      var col=waiting;
      CancelHover();
      if(!loaded||col?.Data==null||col.Data.Index!=requested||!col.Panel.IsVisible)return;
      int at=levels.IndexOf(col.Data);
      if(at<0)return;
      if(col.Data.Current?.Folder==true)Open(at,false);else if(at+1<levels.Count)BackTo(at);
    }
    void PointAt(Column col,int index,MouseEventArgs e){
      // Repainting a submenu under a stationary pointer must not undo a
      // keyboard selection or immediately descend through the next level.
      Point p=e.GetPosition(board);
      if(lastMouse is Point last&&(last-p).Length<.75)return;
      lastMouse=p;
      if(col.Data==null||waiting==col&&requested==index)return;
      CancelHover();
      int depth=levels.IndexOf(col.Data);
      if(depth<0)return;
      col.Data.Index=index;col.Highlight();
      if(depth-first+1>=capacity||depth+1<levels.Count&&levels[depth+1].Parent==col.Data.Current)return;
      waiting=col;requested=index;
      hover.Interval=TimeSpan.FromMilliseconds(depth+1<levels.Count?245:125);
      hover.Start();
    }
    void OnKey(object sender,KeyEventArgs e){
      if(e.Key==Key.ImeProcessed||e.Key==Key.DeadCharProcessed)return;
      CancelHover();
      var level=levels[^1];
      int count=level.Items.Count;
      switch(e.Key){
        case Key.Escape:e.Handled=true;cancel();return;
        case Key.F3:if(!Listing)Toggle();else{Query.Focus();Query.SelectAll();}break;
        case Key.Enter:Open(levels.Count-1,true);break;
        case Key.Right when !Listing:Open(levels.Count-1,false);break;
        case Key.Left when !Listing:
        case Key.Back when !Listing&&Query.Text.Length==0:
          if(levels.Count>1)BackTo(levels.Count-2);break;
        case Key.Down:case Key.Up:
          if(count>0){
            level.Index=(level.Index+(e.Key==Key.Down?1:-1)+count)%count;
            columns[levels.Count-first-1].Highlight(true);
          }
          break;
        default:return;
      }
      e.Handled=true;
    }

    void ArrangeColumns(){
      double w=Math.Max(1,ActualWidth-10),h=Math.Max(1,ActualHeight-10);
      if(ActualWidth<=0){w=700;h=460;}
      double width=Listing?Math.Min(w,394):Math.Min(w,222);
      if(!Listing&&w>=372&&w<444)width=Math.Floor(w/2);
      if(!Listing&&w>=573&&w<666)width=Math.Floor(w/3);
      int max=Listing?1:Math.Clamp((int)(w/width),1,3);
      // Prefer the pointer side with more space. Reserve one flyout before
      // opening, then use a sliding breadcrumb if another column won't fit.
      double wanted=origin.X-48;
      if(max==3&&w+5-wanted>=3*183)width=Math.Min(width,Math.Floor((w+5-wanted)/3));
      bool oldFlip=flipped;
      flipped=max>1&&wanted+max*width>w+5&&wanted>(w-width)*.5+5;
      double left=flipped?5+width:5;
      double right=5+w-width-(max>1&&!flipped?width:0);
      double x=Math.Clamp(wanted,left,Math.Max(left,right));
      double room=flipped?x-5:w+5-x-width;
      capacity=Math.Clamp(1+(int)((room+.1)/width),1,max);
      if(max>=3&&capacity<3){
        double better=flipped?5+width*2:w+5-width*3;
        if(Math.Abs(x-better)<=width*.53){x=better;capacity=3;}
      }
      first=Math.Max(0,levels.Count-capacity);
      double y=origin.Y-48;
      for(int i=0;i<columns.Length;i++){
        var col=columns[i];int depth=first+i;
        if(depth>=levels.Count){
          col.Panel.Visibility=Visibility.Collapsed;col.Data=null;col.Rows.Items.Clear();col.Cells.Clear();continue;
        }
        var level=levels[depth];
        if(i>0){
          var previous=columns[i-1];
          y+= (i==1?32:0)+previous.Data.Index*RowHeight-previous.Scroll.VerticalOffset;
        }
        bool changed=col.Data!=level||oldFlip!=flipped;
        col.Panel.Visibility=Visibility.Visible;
        col.Data=level;
        col.Caption.Text=(depth>0?"‹   ":"")+level.Parent.Title;
        col.Header.ToolTip=depth>0?"返回上一级   ←":root.Title+"   ·   直接输入可搜索，↑ ↓ 选择，→ 展开，Esc 关闭";
        col.Header.Cursor=depth>0?Cursors.Hand:Cursors.Arrow;
        col.Count.Text=level.Parent.Count.ToString();
        if(changed){
          col.Cells.Clear();col.Rows.Items.Clear();
          for(int j=0;j<level.Items.Count;j++){
            var cell=MakeRow(col,j,level.Items[j]);
            col.Cells.Add(cell);col.Rows.Items.Add(cell);
          }
          if(col.Cells.Count==0)col.Rows.Items.Add(T("没有匹配的节点",Dim,12));
          col.Scroll.ScrollToTop();
          col.Highlight();
        }
        double size=Math.Min(h,Math.Min(548,34+(i==0?32:0)+Math.Max(1,level.Items.Count)*RowHeight));
        y=Math.Clamp(y,5,Math.Max(5,h+5-size));
        col.Panel.Width=width;col.Panel.Height=size;
        Canvas.SetLeft(col.Panel,Math.Round(x+(flipped?-1:1)*i*(width-1)));
        Canvas.SetTop(col.Panel,Math.Round(y));
      }
    }

    Border MakeRow(Column col,int index,MenuBranch item){
      var (symbol,color)=NodeCategories.Style(item.Category);
      var icon=T(item.Folder?symbol:"●",color,item.Folder?16:9);
      icon.FontFamily=new FontFamily("Segoe UI Symbol");
      icon.TextAlignment=TextAlignment.Center;icon.Width=21;icon.Margin=new Thickness(1,0,4,0);
      var name=T(item.Title,White,13);
      name.Margin=M(1,0);
      string suffix=item.Folder?(flipped?"‹":"›"):Listing?item.Path:"";
      var note=T(suffix,item.Folder?White:"#BCC9DB",item.Folder?18:11);
      note.TextAlignment=TextAlignment.Right;note.MaxWidth=Listing?146:26;note.Margin=new Thickness(4,0,6,0);
      var legacy=item.Choice==null?null:LegacyNodes.ForType(item.Choice.Type);
      var lead=new StackPanel{Orientation=Orientation.Horizontal,Children={icon}};
      if(legacy!=null)lead.Children.Add(LegacyNodes.Badge(legacy));
      var layout=Docked(name,left:lead,right:note);
      layout.Background=Brushes.Transparent;
      var cell=new Border{Height=RowHeight,CornerRadius=new CornerRadius(3),Background=Brushes.Transparent,
        Cursor=Cursors.Hand,Tag=item,Child=layout,
        ToolTip=item.Folder?item.Path+"   ·   "+item.Count+" 项":item.Path+"\n"+item.Choice.Label+(legacy==null?"":"\n"+legacy)};
      System.Windows.Automation.AutomationProperties.SetName(cell,(legacy==null?"":"旧版 ")+item.Title);
      cell.MouseMove+=(_,e)=>PointAt(col,index,e);
      cell.MouseLeave+=(_,_)=>{if(waiting==col&&requested==index)CancelHover();};
      cell.MouseLeftButtonUp+=(_,e)=>{
        e.Handled=true;
        var data=col.Data;
        if(data==null||index>=data.Items.Count||data.Items[index]!=item)return;
        data.Index=index;col.Highlight();Open(levels.IndexOf(data),true);
      };
      return cell;
    }
  }
}
