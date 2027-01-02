namespace Rotation;
partial class MainWin {
 sealed partial class BattlefieldPane {
   readonly StackPanel lines=new();
   readonly List<DetailLine> pool=[];
   Button tests,objects;
   ScrollViewer scroll;
   int used;
   bool listMode;
   sealed class DetailLine:Border {
     readonly TextBlock left=T("",Dim,12),right=T("",White,12);
     Action click;
     string bg;
     public DetailLine(){
       Margin=M(3,1);CornerRadius=new(3);Padding=M(3,1);ClipToBounds=true;
       Child=Docked(left,right:right);((DockPanel)Child).Background=Brushes.Transparent;
       MouseLeftButtonUp+=(_,e)=>{if(click!=null){e.Handled=true;click();}};
       MouseEnter+=(_,_)=>Paint();MouseLeave+=(_,_)=>Paint();
     }
     void Paint()=>Background=B(IsMouseOver&&click!=null?"#384C61":bg??"#20262E");
     internal void Show(string title,string value,string color,string ink,bool emphasis,Action action,string hint,bool section){
       click=action;Cursor=action==null?Cursors.Arrow:Cursors.Hand;
       left.Text=title;left.Foreground=B(color);
       right.Text=value;right.Foreground=B(ink);
       right.Visibility=value.Length>0?Visibility.Visible:Visibility.Collapsed;
       left.FontWeight=section||emphasis?FontWeights.SemiBold:FontWeights.Normal;
       left.FontSize=section?12.5:12;
       bg=emphasis?"#304B65":section?"#292F38":action!=null?"#272F39":"#20262E";
       BorderThickness=new Thickness(section||emphasis?2:0,0,0,0);BorderBrush=B(color);
       Visibility=Visibility.Visible;ToolTip=hint??(title.Length>10||value.Length>10?title+"  "+value:null);
       Paint();
     }
   }
   void BuildInspector(){
     tests=Tool("攻击判定",()=>Switch(false));objects=Tool("场上对象",()=>Switch(true));
     var tabs=new UniformGrid{Rows=1,Columns=2,Margin=M(5,5)};
     tabs.Children.Add(tests);tabs.Children.Add(objects);
     scroll=Scroll(lines);scroll.Padding=new(1,0,2,6);
     inspector.Child=Docked(scroll,Block(tabs,"#20262E"));((DockPanel)inspector.Child).Background=Brushes.Transparent;
   }
   void Switch(bool list){listMode=list;scroll.ScrollToTop();Refresh();}
   void ResetInspector(){scroll.ScrollToTop();}
   void LineItem(string title,string value="",string color=Dim,string ink=White,bool chosen=false,
     Action click=null,string tip=null,bool section=false){
     if(used>=pool.Count){var x=new DetailLine();pool.Add(x);lines.Children.Add(x);}
     pool[used++].Show(title,value,color,ink,chosen,click,tip,section);
   }
   static string Coord(Point p)=>$"({p.X:0.###}, {p.Y:0.###}) m";
   void Overview(FieldTrack t){
     var f=map.Frame;var pos=t.At(f);
     string name=scene.Caption(t,f);
     var ink=scene.Tint(t,f);
     LineItem(name,t.TypeText+(pos.Primary?" · 主目标":""),ink,Dim,section:true,click:()=>map.Select(t.Id,true),tip:name+" · 单击居中");
     LineItem(t.Kind is "enigma" or "manifest"?"判定中心":"中心坐标",Coord(pos.Center));
     if(t.Kind=="enigma")LineItem("待显化",pos.Count+" 枚 · 共用主目标中心",ink:ink,tip:"蓝图按池内数量记录元虚，圆环仅标注显化中心，不影响碰撞。");
     if(t.Kind=="manifest")LineItem("显化时点",$"F{f} · {f/60d:0.000} 秒",ink:ink);
     if(pos.R>0)LineItem("碰撞半径",$"{pos.R:0.###} m");
     if(t.Kind is "player" or "enemy"&&(pos.DX!=0||pos.DY!=0))
       LineItem("朝向",$"{FieldScene.Bearing(pos.DX,pos.DY):0.##}°",tip:"正 Y 为 0°，顺时针方向增加");
     if(t.Kind=="player"){
       var row=scene.Row(f);var who=row[0].I();var c=row[7][who];
       if(c.At(15)?["无法战斗"].I()==1)LineItem("当前状态","无法战斗",ink:Gold);
       LineItem("当前动作",row[1].Str(),ink:ink);
       LineItem("生命值",F(c[0].D())+" / "+F(c[1].D()));
       LineItem("元素能量",F(c[2].D(),1)+" / "+F(c[3].D()));
     }else{
       if(scene.Track("t0",f)?.At(f) is {} player){
         var dist=(pos.Center-player.Center).Length;
         LineItem("距前台中心",$"{dist:0.###} m");
         if(pos.R>0){
           double gap=dist-player.R-pos.R;
           LineItem(gap>=0?"碰撞体间距":"碰撞体重叠",$"{Math.Abs(gap):0.###} m",ink:gap<0?Gold:White);
         }
       }
       if(t.Kind=="enemy"){
         var row=scene.Target(t.Key,f);
         if(row.At(18) is Obj slot&&slot["id"]!=null){
           LineItem("槽位 "+slot["slot"]+" · 实例 #"+t.Key,"第 "+slot["generation"]+" 次登场");
           if(t.Height>0)LineItem("最低触达（近似）",$"{t.Height:0.##} 米");
           if(slot["sharedShield"]!=null)LineItem("共享护盾",F(slot["sharedShield"].D(),1));
           if(slot["shaved"].D()>0)LineItem("累计削减",F(slot["shaved"].D(),2));
           if(slot["clocks"] is Obj clocks)foreach(var (label,left) in clocks)LineItem(label,left+" 帧");
         }
         var aura=row.At(1).Str();
         LineItem("元素附着",aura==""?"无":aura,ink:aura==""?Dim:BattleColors.Element(Regex.Split(aura,"[ 、]")[0]));
         if(row.At(4).Str()!="")LineItem("当前阶段",row[4].Str());
         // Ordinary targets have an empty placeholder at index 2. Unlimited
         // health is not a dead enemy. Blueprint rows carry MaxHP at 12.
         if(row.At(2).Str()!=""&&(row.At(9)==null||row.At(12).D()>0))
           LineItem("生命值",F(row[2].D())+(row.At(12).D()>0?" / "+F(row[12].D()):""));
         else if(row.At(9)==null)LineItem("生命值","不限");
         if(EncounterReadout.Anchor(row)){
           var state=row[18];
           LineItem("当前豪胆",$"{row[3].D():0.##} / {state["cap"]}");
           if(state["shieldMax"].D()>0){
             LineItem("蓝盾余量",F(state["shield"].D())+" / "+F(state["shieldMax"].D()),ink:Blue);
             LineItem("待反噬",F(row[8].D(),1),tip:"解除急袭时从本体生命值扣除，击打蓝盾时不会提前计入总伤。");
           }
           if(state["stunned"].I()>0)LineItem("麻痹剩余",state["stunned"]+" 帧");
           else if(state["stunMax"].D()>0)LineItem("麻痹积累",$"{state["stun"].D():0.##} / {state["stunMax"]}");
           if(state["interference"].Yes())LineItem("饮用干扰","星烁");
         }else if(EncounterReadout.Duck(row)){
           var state=row[18];
           if(state["slot"].I()==1){
             LineItem("冲鸭机关",$"在场 {state["live"]} / 5　冲撞中 {state["pending"]}");
             LineItem("累计撞击",F(state["feedback"].D(),1));
           }else{
             LineItem("干扰进度",$"{state["charged"]} / {state["needed"]}");
             LineItem("本轮承伤",F(state["recorded"].D(),1));
             if(state["collisionIn"].I()>0)LineItem("即将撞回",state["collisionIn"]+" 帧");
           }
         }else if(row.At(3).D()>0)LineItem(row.At(9)!=null?"护盾":"阶段计量",F(row[3].D(),2));
         if(row.At(6).Str()!="")LineItem("免疫",row[6].Str());
         if(scene.Row(f).At(11) is Arr motion&&motion.FirstOrDefault(m=>m[0].I()==t.Key) is {} body){
           LineItem("重量",body[3].I()>0?body[3].Str():"固定");
           if(body.At(5).I()>0)LineItem("石化剩余",body[5].Str()+" 帧");
         }
       }
       if(t.Owner>=0)LineItem("归属",scene.Who(t.Owner),ink:scene.ActorColor(t.Owner));
       if(t.Kind=="enemy"&&scene.LastChoice(t.Key,f) is {} decision)
         LineItem("选招 F"+decision["frame"].I(),EnemyChoice.Title(decision)+"  ›",ink:Green,
          click:()=>EnemyChoice.Detail(w,decision,scene.Who,Go).ShowDialog(),tip:EnemyChoice.Short(decision,scene.Who)+"　单击查看所有候选");
       if(pos.Intent is {} action){
       LineItem("当前行动",action.State,ink:action.Tint);
       if(!string.IsNullOrEmpty(action.Reason))LineItem(action.Timed?"选招依据":"行动原因",action.Reason,tip:action.Reason);
       if(!string.IsNullOrEmpty(action.Focus))LineItem(action.Zone?"原瞄准对象":"瞄准对象",action.Focus,Gold);
       if(action.Timed){
         LineItem(action.Zone?"危险区域":"当前招式",action.Move,ink:action.Tint,tip:action.Move+(action.Node==null?"":" · "+action.Node));
         if(!action.Zone){
           LineItem("起手 / 第 "+action.Part+" 段","F"+action.Start,click:()=>Go(action.Start));
           LineItem("锁定","F"+action.Lock,click:()=>Go(action.Lock));
           LineItem("瞄准点",Coord(new(action.X,action.Y)));
         }
         LineItem(action.Zone?"区域跳数 "+action.Part:"判定窗口",action.Zone?"F"+action.Strike:$"F{action.Strike} – F{action.End-1}",
           ink:action.Tint,click:()=>Go(action.Strike),tip:"单击定位判定起始帧，超过本次模拟时长时停在最后一帧。");
         if(action.Strike>f)LineItem("距判定",(action.Strike-f)+" 帧",ink:Gold);
       }
     }
     if(pos.Area is {} area){
         var title=t.Kind switch{"danger"=>"危险区","enemy"=>"敌方判定","field"=>"领域范围","orbit"=>"命中范围",_=>"作用范围"};
         LineItem(title+" · "+area.Title,area.SizeText,ink:pos.Intent?.Tint??Green,click:map.FitArea,tip:"单击适配当前范围");
         if(t.Kind=="orbit"&&scene.Track("t0",f)?.At(f) is {} center){
           var delta=pos.Center-center.Center;
           LineItem("环绕中心",scene.Who(scene.Active(f)),ink:scene.ActorColor(scene.Active(f)));
           LineItem("轨道半径",$"{delta.Length:0.###} m",tip:"环绕中心至攻击圆心的距离");
           if(delta.Length>.0001)LineItem("当前方位",$"{FieldScene.Bearing(delta.X,delta.Y):0.##}°",tip:"正 Y 为 0°，顺时针方向增加");
         }else if(scene.Track("t0",f)?.At(f) is {} active){
           bool inside=area.Contains(active.Center);
           LineItem("前台中心",inside?"范围内":"范围外",ink:inside?Green:Gold,
             tip:"这里只比较前台中心和几何范围。实际生效还取决于碰撞体、对象选取和检查周期。");
         }
         if((area.Center-pos.Center).Length>.001)LineItem("范围起点",Coord(area.Center));
         if(area.Kind is "fan" or "box")LineItem("范围朝向",$"{area.Bearing:0.#}°");
       }
       if(pos.Members is {} members)LineItem(t.Kind is "enigma" or "manifest"?"定位目标":"当前成员",string.Join("、",members.Select(id=>scene.Caption(id,f))));
       if(t.Start>0||t.End<scene.End)
         LineItem("帧末在场区间",$"F{t.Start} – F{t.End}",click:()=>Go(t.Start),tip:"单击定位第一次记录，最后一帧可能是样本截止帧");
     }
   }
   void ListObjects(){
     foreach(var t in map.VisibleObjects){
       var p=t.At(map.Frame);
       LineItem(scene.Caption(t,map.Frame),Coord(p.Center),scene.Tint(t,map.Frame),Dim,t.Id==map.Selected,
         ()=>map.Select(t.Id),$"{t.TypeText} · {scene.Caption(t,map.Frame)}  {Coord(p.Center)}");
     }
   }
   void FocusTest(FieldAttack a,FieldTest probe){
     if(a.F!=map.Frame)Go(a.F);
     if(scene.Track(probe.Id,map.Frame)!=null)map.Select(probe.Id);
     if(scene.Damage(probe) is {} hit)Inspect(hit);
   }

   void ShowMeasures(FieldAttack a,FieldTest first=null){
     var d=MeasurementWindow(w,scene,a,t=>FocusTest(a,t),first);d.ShowDialog();
   }
   void ListAttacks(){
     int f=map.Frame;
     if(scene.Version!=1){LineItem("没有空间记录","",Gold,tip:scene.Report?["spatialWarning"].Str());return;}
     if(f>scene.Last){LineItem("超过空间记录上限","F"+f,Gold);return;}
     if(!settings.Attacks)LineItem("已隐藏攻击判定","点击显示",Gold,White,click:()=>{settings.Attacks=true;ChangeLayers();});
     if(map.Attack is {} a){
       bool past=a.F!=f;
       LineItem(past?$"判定余迹 · F{a.F}":$"当帧判定 · F{a.F}",past?"回到该帧":map.Batch.Length+" 次",
         past?Gold:Blue,past?Gold:Dim,click:past?()=>Go(a.F):null,section:true);
       if(map.Batch.Length>1||settings.Solo)
         LineItem("同帧判定",settings.Solo?"仅选中":"全部显示",Dim,Blue,settings.Solo,
           ToggleSolo,"单击或按 S 切换显示方式，PageUp / PageDown 切换同帧判定");
       for(int i=0;i<map.Batch.Length;i++){
         var v=map.Batch[i];
         LineItem(map.Batch.Length>1?$"{i+1} · {v.DisplayName}":v.DisplayName,v.Outcome,v.Color,v.Lands==0?Gold:Green,v==a,
           ()=>map.FocusAttack(v),$"判定 #{v.Number} · {scene.Publisher(v)} · {v.Name} · {v.Element} · {(v.Selection?.View==null?v.Shape.Title:"取景名单")}");
       }
       LineItem(scene.Publisher(a),a.Element,a.Hostile?"#FF998E":scene.ActorColor(a.Actor),a.Color);
       if(a.Selection?.View is {} window){
         LineItem(window.Swept?"连续取景":"逐帧取景",$"F{window.Start} → F{window.End}",click:()=>Go(window.Start));
         LineItem($"视角 {window.Angle:0.#}° · 半径 {window.Radius:0.#} 米",$"{window.Seen.Length} 个目标");
         foreach(var item in window.Seen)
           LineItem("入框 "+scene.Caption("t"+item.Key,item.F),$"F{item.F} · {item.Bearing:0.#}°",click:()=>Go(item.F),
             tip:$"点按跳转至首次入框帧。施放者 {Coord(item.Origin)}，目标 {Coord(item.Position)}。帧内转向进度 {item.Part:0.##%}。");
       }else{
       LineItem(a.Shape.Title,a.Shape.SizeText,ink:White,click:map.FitArea,tip:"适配当前所有判定范围");
       if(a.Shape.Kind is "box" or "fan" or "circle")
         LineItem(a.Shape.Kind=="box"?"起始边中点":"圆心",Coord(a.Shape.Center));
       if(a.Shape.Kind is "box" or "fan")LineItem("范围朝向",$"{a.Shape.Bearing:0.##}°");
       }
       if(a.Selection?.View==null&&a.Selection?.Sweep is {} sw){
         LineItem($"第 {sw.Number} 束  ·  "+(sw.Swept?"连续扫过":"帧采样"),$"F{sw.Start} → F{a.F}",click:()=>Go(sw.Start),tip:"定位射线起点。虚线区域示意中心线扫过的轨迹，命中取决于实际采样。");
         LineItem($"{sw.From:0.#}° → {sw.To:0.#}°",$"共 {sw.Travel:0.#}°");
         foreach(var (key,first) in sw.First){
           if(first.f>a.F)continue;
           var point=first.test.Contact;
           LineItem("初触 #"+key,$"F{first.f} · {point.Angle:0.#}°",ink:first.test.State=="picked"?Green:Gold,
            click:()=>{Go(first.f);map.Select("t"+key,true);},
            tip:$"目标中心 {Coord(point.Position)}，帧内路径 {point.Part:P1}。"+(first.test.State=="picked"?"已送往结算":first.test.Label));
         }
       }else if(a.Selection is {View:null} sel&&a.Locked){
         LineItem(sel.Only?"集合选取":"锁定目标",$"F{sel.F} → F{a.F}",click:()=>Go(sel.F),tip:"单击定位选取时刻");
       }else if(a.Source>=0&&a.Source<a.F)LineItem("来源帧",$"F{a.Source} → F{a.F}",click:()=>Go(a.Source));
       if(a.Tests.Length>0)LineItem("逐目标判定","距离与角度  ›",Green,Blue,click:()=>ShowMeasures(a),
         tip:"逐个对照命中、边缘距离、转向、选取顺序和去重原因");
       foreach(var test in a.Tests){
         var hit=scene.Damage(test);
         string where=scene.Caption(test.Id,a.F);
         string state=hit==null?test.Label:hit.DisplayLabel+(hit.Crit?" ✦":"");
         var m=scene.Measure(a,test);
         string tip="判定位置 "+Coord(test.Center)+"\n"+m.Explain();
         if(a.Selection?.Checks?.FirstOrDefault(x=>x.Key==test.Key) is {} picked&&picked.Center!=test.Center)
           tip+="\n锁定位置 "+Coord(picked.Center);
         if(hit!=null)tip+="\n"+hit.Skill+"，点击查看逐击详情";
         string reaction=hit!=null&&hit.Reaction is not ("" or "—")?" · "+hit.Reaction:"";
         LineItem(where+reaction,state,White,hit==null?test.Landed?Green:Dim:BattleColors.Reaction(hit.Reaction)??a.Color,
           click:()=>FocusTest(a,test),tip:tip);
         LineItem(m.DistanceText,m.Direction,Dim,Dim,click:()=>ShowMeasures(a,test),tip:tip);
       }
       if(a.Tests.Length==0)LineItem("没有可判定的目标");
     }else if(settings.Attacks){
       LineItem("本帧没有攻击判定","F"+f,Dim,Dim,section:true);
       int prior=scene.Next(f,-1);
       if(prior>=0)LineItem("上一判定", "F"+prior,Dim,Blue,click:()=>Go(prior));
       int n=f;
       for(int i=0;i<3;i++){
         int at=scene.Next(n,1);if(at<0)break;
         var attack=scene.At(at)[0];
         LineItem(attack.Name,"F"+at,attack.Color,White,click:()=>Go(at),tip:"跳到 F"+at+" · "+attack.Name);n=at;
       }
     }
   }
   void ListThreats(){
     if(!settings.Threats)return;
     var incoming=scene.ThreatsAt(map.Frame);
     if(incoming.Length==0)return;
     LineItem("敌人行动","F"+map.Frame,"#FFA177",section:true);
     foreach(var a in incoming.Take(40)){
       string state=a["state"].Str(),rx=EnemyActions.ContactLabel(a);
       LineItem($"#{a["slot"]} · {a["name"]}",state,White,FieldIntent.Color(state));
       if(a["focus"].Str()!="")LineItem("瞄准对象",a["focus"].Str(),Gold);
       if(state=="生命流失")LineItem("流失者",scene.Who(a["actor"].I()));
       if(a["why"].Str()!="")LineItem(a["why"].Str(),"",Dim,tip:a["why"].Str());
       if(rx!="")LineItem(rx,"",Gold);
       if(a["absorbed"].D()>0||a["lost"].D()>0)
        LineItem($"护盾吸收 {a["absorbed"].D():N0}",$"生命损失 {a["lost"].D():N0}",Dim,White);
     }
     if(incoming.Length>40)LineItem("同帧其余行动",(incoming.Length-40)+" 条");
   }
   void UpdateInspector(){
     used=0;
     Light(tests,!listMode);Light(objects,listMode);
     tests.Content="攻击判定  "+scene.At(map.Frame).Length;
     objects.Content="场上对象  "+map.VisibleObjects.Length;
     var sel=map.Selection??scene.Track("t0",map.Frame);
     if(sel!=null&&(listMode||map.Selected!=null||map.Attack==null))Overview(sel);
     if(listMode)ListObjects();
     else{
       ListThreats();ListAttacks();
       if(sel!=null&&map.Selected==null&&map.Attack!=null)Overview(sel);
     }
     for(int i=used;i<pool.Count;i++)pool[i].Visibility=Visibility.Collapsed;
   }
 }
}
