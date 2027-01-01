package cn.rotationlab.mobile;

import android.graphics.Typeface;
import android.view.Gravity;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.TreeSet;
import java.util.UUID;

import static cn.rotationlab.mobile.J.*;

final class Rotation extends Panel {
    int selectedMember,zone=1;
    boolean batch;
    // A position between two rows of the current plan, never a serialized step id.
    int insertion=-1;
    final int[] zoneOffsets=new int[3];
    final TreeSet<Integer> selected=new TreeSet<>();
    final Track track;
    final ActionBoard board;
    boolean useBoard(){return lab.themed()&&!batch&&insertion<0;}
    ActionDrag drag;
    Rotation(Lab lab){super(lab);track=new Track(lab);board=new ActionBoard(this);}
    void reset() {
        if(drag!=null)drag.abort();
        selected.clear();
        batch=false;
        insertion=-1;
        selectedMember=clamp(selectedMember,0,members().length()-1);
    }
    boolean back(){
        if(drag!=null&&drag.abort())return true;
        if(insertion>=0){finishInsertion();return true;}
        if(!batch)return false;
        reset();redraw();return true;
    }
    static int zone(JSONObject step) {return step.optInt("zone",1);}
    static boolean length(String key){return "wait".equals(key)||"returnpos".equals(key);}
    static String uid(){return "m_"+UUID.randomUUID().toString().replace("-","");}
    // Freeze implicit row_i IDs before reordering. A gesture follows its action,
    // even if several rows are moved or deleted together.
    static void ensureIds(JSONObject plan) {
        if(plan.optJSONObject("interactive")==null)return;
        JSONArray steps=a(plan,"steps");
        for(int i=0;i<steps.length();i++) {
            JSONObject step=at(steps,i);
            if(step.isNull("sid"))put(step,"sid","row_"+i);
        }
    }
    static void removeAt(JSONObject plan,int index) {
        JSONArray steps=a(plan,"steps");
        String id=at(steps,index).optString("sid","row_"+index);
        for(String key:new String[]{"moves","aims"}){
            JSONArray gestures=a(o(plan,"interactive"),key);
            for(int j=gestures.length()-1;j>=0;j--)if(id.equals(at(gestures,j).optString("bind")))gestures.remove(j);
        }
        steps.remove(index);
    }
    static int endOf(JSONArray steps,int zone) {
        int j=0;while(j<steps.length()&&zone(at(steps,j))<=zone)j++;
        return j;
    }
    static void insert(JSONObject dest,int where,JSONArray items) {
        JSONArray before=a(dest,"steps"),after=arr();
        if(items.length()+before.length()>300)throw new IllegalArgumentException("一条排轴最多 300 步。");
        for(int i=0;i<=before.length();i++){
            if(i==where)for(int j=0;j<items.length();j++)after.put(items.opt(j));
            if(i<before.length())after.put(before.opt(i));
        }
        put(dest,"steps",after);
    }
    void addMany(JSONArray items,int where) {
        boolean inserting=where<0&&insertion>=0;
        int start=endOf(steps(),zone-1);
        int end=endOf(steps(),zone);
        int pos=where>=0?where:inserting?insertion:end;
        if(pos<start||pos>end)throw new IllegalArgumentException("插入位置已变化，请重新选择。");
        if(items.length()==0)return;
        JSONObject next=cloneObj(plan());
        ensureIds(next);
        JSONArray fresh=arr();
        for(int j=0;j<items.length();j++){
            JSONObject step=cloneObj(at(items,j));put(step,"zone",zone);
            if(next.has("interactive"))put(step,"sid",uid());
            fresh.put(step);
        }
        insert(next,pos,fresh);
        lab.apply(next,()->{if(inserting)insertion=pos+items.length();});
        if(inserting||where>=0){
            if(drag!=null)drag.reveal(pos-start,items.length());
        }else lab.bottom();
    }
    void beginInsertion(int index,boolean after){
        if(index<0||index>=steps().length()||zone(at(steps(),index))!=zone)return;
        if(plan().optBoolean("custom")){toast("请先关闭排轴脚本");return;}
        reset();
        selectedMember=at(steps(),index).optInt("who");
        insertion=index+(after?1:0);
        redraw();
        if(drag!=null)drag.reveal(index-endOf(steps(),zone-1),1);
    }
    void finishInsertion(){
        int last=Math.max(0,insertion-endOf(steps(),zone-1)-1);
        insertion=-1;
        redraw();
        if(drag!=null)drag.reveal(last,1);
    }
    void switchZone(int next){
        if(zone==next){lab.scroll.smoothScrollTo(0,0);return;}
        zoneOffsets[zone]=lab.scroll.getScrollY();
        reset();zone=next;
        lab.positions[1]=zoneOffsets[next];lab.render(false);
    }
    void quick(String key) {
        int times=length(key)?30:1;
        JSONObject step=obj("who",selectedMember,"key",key,"times",times,"params","","zone",zone);
        addMany(arr(step),-1);
    }
    int count(int z){int n=0;for(int i=0;i<steps().length();i++)if(zone(at(steps(),i))==z)n++;return n;}
    void openPopulatedZone(){
        java.util.Arrays.fill(zoneOffsets,0);
        zone=count(1)>0||steps().length()==0?1:clamp(zone(at(steps(),0)),0,2);
    }
    void toggleBatch(){batch=!batch;insertion=-1;selected.clear();redraw();}
    void landscapeMenu(){
        Sheet s=new Sheet("排轴设置");
        s.option("外观与排法","主题与动作编辑布局",lab.appearance::show);
        s.option("安卓触控指南","入门、使用手册与功能对照",()->new Guide(lab).show());
        s.option("模拟设置",plan().optString("duration")+" 秒 · "+plan().optInt("cycles")+" 轮 · "+plan().optInt("iterations")+" 次",this::settings);
        s.option("交互输入","移动和方向",track::show);
        s.option("分析当前排轴","比较 DPS、组合改动、按键容错和走位",()->new RotationAdvice(lab).show());
        s.option("排轴脚本","编辑自定义动作脚本",this::script);
        s.option("导出按键宏","雷蛇 Synapse 4 和按键时序表",this::exportKeys);
        s.option("更多","连段、等待空档、清空动作",this::more);
        s.show();
    }
    void show(LinearLayout page) {
        if(drag!=null)drag.dispose();
        if(useBoard()){board.show(page);return;}
        LinearLayout hero=card(page);
        if(landscape()||insertion>=0||batch)hero.setVisibility(android.view.View.GONE);
        hero.setBackground(bg(DARK,18,0));
        LinearLayout row=line();
        pad(hero,14,6);
        String summary=plan().optString("duration")+" 秒  ·  "+plan().optInt("cycles")+" 轮  ·  "+plan().optInt("iterations")+" 次";
        android.content.res.Configuration screen=host.getResources().getConfiguration();
        boolean tight=screen.screenHeightDp<650||screen.screenWidthDp<350||screen.fontScale>1.12f;
        boolean collapsed=lab.state.optBoolean(tight?"compactRotationSmall":"compactRotation",tight);
        if(tight)summary=plan().optString("duration")+" 秒  ·  "+plan().optInt("cycles")+" 轮";
        TextView toggle=action(summary+(collapsed?"  ▾":"  ▴"),PAPER,0,()->{
            put(lab.state,tight?"compactRotationSmall":"compactRotation",!collapsed);lab.changed();lab.openPage(1);
        });
        toggle.setTextSize(15);
        pad(toggle,0,5);
        toggle.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        toggle.setContentDescription((collapsed?"展开":"收起")+"排轴快捷入口，"+summary);
        flex(row,toggle);
        row.addView(action("模拟设置",DARK,0xffc2ebdf,this::settings));
        hero.addView(row);
        String env=lab.target()+"  ·  "+(plan().isNull("fixedSeed")?"随机种子":"种子 "+plan().optString("fixedSeed"));
        if(!collapsed)hero.addView(label(env,13,0xffb5dcd5,false));
        LinearLayout commands=line();
        commands.addView(action(lab.track()?"交互已开":"交互输入",GOLD,0,track::show));
        commands.addView(action("逐步试演",GOLD,0,()->new LiveTrial(lab).show()));
        commands.addView(action("更多",GOLD,0,this::more));
        if(!collapsed)hero.addView(commands);
        if(plan().optBoolean("custom")){
            LinearLayout box=card(page);
            add(box,warn("自定义脚本已启用。下方常规动作暂不参与模拟。"),space(8),fixed(plan().optString("script")),button("编辑脚本",this::script));
        }
        LinearLayout nav=line();
        TextView activeTab=null;
        for(int z=0;z<3;z++){
            int index=z;
            if(z>0)gap(nav,5);
            TextView choice=tab(Lab.ZONES[z]+" "+count(z),zone==z,()->{
                switchZone(index);
            });
            pad(choice,tight?1:4,4);
            sizeText(choice,tight?13:14);
            flex(nav,choice);
            if(index==zone)activeTab=choice;
        }
        TextView multi=soft(batch?"退出":"多选",this::toggleBatch);
        sizeText(multi,13);pad(multi,3,4);
        nav.addView(multi);
        lab.addListFocus(nav);
        // Keep the three zones reachable at the end of a long list. The header is
        // a sibling of the ScrollView, so moving a row never re-parents its handle.
        pad(nav,tight?6:12,landscape()?0:3);
        if(insertion<0)lab.stage.addView(nav,lab.stage.indexOfChild(lab.scroll));
        else {
            LinearLayout mode=line();mode.setBackgroundColor(DARK);pad(mode,12,1);
            int start=endOf(steps(),zone-1);
            String location=insertion==start?"区首":"第 "+insertion+" 步后";
            flex(mode,label(Lab.ZONES[zone]+" · "+location+"插入",14,PAPER,true));
            mode.addView(action("定位",GOLD,0,()->{
                if(drag!=null)drag.reveal(Math.max(0,insertion-start-1),1);
            }));
            mode.addView(action("完成",DARK,MINT,this::finishInsertion));
            lab.stage.addView(mode,lab.stage.indexOfChild(lab.scroll));
        }
        TextView status=null;
        if(batch&&!landscape()){
            status=note(selectionText());
            pad(status,15,3);
            lab.stage.addView(status,lab.stage.indexOfChild(lab.scroll));
        }
        LinearLayout box=card(page);
        if(landscape())pad(box,12,1);
        else if(tight)pad(box,7,7);
        drag=new ActionDrag(this,nav,box,status,activeTab);
        if(count(zone)==0)add(box,title("从这里开始"),note("点下方队员，再点战技、爆发或普攻。动作会按顺序加入"+Lab.ZONES[zone]+"区。"));
        int line=0;
        for(int i=0;i<steps().length();i++){
            JSONObject s=at(steps(),i);
            if(zone(s)!=zone)continue;
            if(insertion==i)insertionMark(box);
            else if(line>0)divider(box);
            line++;
            LinearLayout item=stepView(i,s);
            drag.bind(i,item);
            box.addView(item);
        }
        if(insertion==endOf(steps(),zone))insertionMark(box);
        page.addView(note("点次数快改，点动作编辑或插入，长按多选。拖右侧抓手调整顺序，拖到底部分区可跨区。"+
                (lab.track()?"请求帧保持不变，绑定的走位与瞄准跟随动作。":insertion>=0?"新动作加在绿线处。":"快捷动作加在本区末尾。")));
    }
    private void insertionMark(LinearLayout box){
        android.view.View mark=new android.view.View(host);
        mark.setBackground(bg(PRIMARY,2,0));
        mark.setContentDescription("下次插入的位置");
        box.addView(mark,size(-1,dp(3)));
    }
    // Actual space varies with icon, count, display cutout, side rail and font scale.
    // Decide before measuring the row to avoid a second layout after the first draw.
    private final class StepTitle extends TextView {
        final CharSequence single,stacked;
        boolean split;
        StepTitle(String actor,String action,String element,int sp){
            super(Rotation.this.host);
            single=Elements.tint(actor+" · "+action,actor,element);
            stacked=Elements.tint(actor+"\n"+action,actor,element);
            setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
            sizeText(this,sp);
            setTextColor(INK);
            setLineSpacing(dp(1),1);
            setText(single);
        }
        @Override protected void onMeasure(int width,int height){
            int room=MeasureSpec.getSize(width)-getCompoundPaddingLeft()-getCompoundPaddingRight();
            boolean wrap=MeasureSpec.getMode(width)!=MeasureSpec.UNSPECIFIED&&room>0&&
                    android.text.Layout.getDesiredWidth(single,getPaint())>room;
            if(wrap!=split){split=wrap;setText(split?stacked:single);}
            super.onMeasure(width,height);
        }
    }
    LinearLayout stepView(int i,JSONObject s){
        if(useBoard())return board.listRow(i,s);
        int who=s.optInt("who");
        String key=s.optString("key");
        String display=lab.actionName(actor(who),key);
        if(display.isEmpty())display=key;
        String params=s.optString("params");
        display=display.replaceFirst("^(元素战技|元素爆发|普通攻击)·","");
        if(lab.track()&&s.optInt("at")>0)params="F"+s.optInt("at")+"   "+params;
        String n=length(key)?s.optInt("times")+" 帧":"× "+s.optInt("times");
        LinearLayout row=line();
        pad(row,0,landscape()?1:4);
        row.setMinimumHeight(dp(landscape()?49:58));
        TextView index=badge(batch?"○":Integer.toString(i+1),HINT,BG);
        if(batch&&selected.contains(i))markSelection(row,index,true);
        pad(index,5,5);
        index.setMinWidth(dp(27));
        row.addView(index);
        gap(row,5);
        int ink=Elements.ink(lab.actorElement(actor(who)));
        TextView actionKey=badge(lab.shortAction(key),PAPER,ink);
        String image=Art.skill(actor(who),key);
        if(!image.isEmpty()){pad(actionKey,5,4);Art.beside(this,actionKey,image,22,false);}
        row.addView(actionKey);
        gap(row,6);
        LinearLayout text=col();
        String owner=name(who);
        // Keep short labels on one line. Long skill names start below the coloured actor name.
        android.content.res.Configuration screen=host.getResources().getConfiguration();
        boolean compact=screen.screenWidthDp<360||screen.screenHeightDp<400||screen.fontScale>1.12f;
        TextView title=new StepTitle(owner,display,lab.actorElement(actor(who)),compact?13:14);
        // Keep two adjacent drop targets visible even with large text in a short viewport.
        // The whole skill name stays on the row description and in its edit sheet.
        if(compact){
            title.setMaxLines(2);
            title.setIncludeFontPadding(false);
            title.setEllipsize(android.text.TextUtils.TruncateAt.END);
        }
        title.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_BALANCED);
        text.setPaddingRelative(0,0,dp(6),0);
        text.addView(title);
        if(!params.isEmpty())text.addView(label(params,12,HINT,false));
        flex(row,text);
        if(!batch){
            TextView amount=button(n,()->new StepAmount(this,i).show());
            sizeText(amount,13);pad(amount,1,2);
            amount.setContentDescription("修改第 "+(i+1)+" 步"+(length(key)?"帧数":"次数")+"，当前 "+s.optInt("times"));
            amount.setOnLongClickListener(v->{selectStep(i);return true;});
            int width=length(key)?(screen.screenWidthDp<350?52:60):48;
            row.addView(amount,size(dp(width),-2));
        }else if(!landscape()&&(screen.screenWidthDp<350||screen.fontScale>1.12f)&&n.length()>4)
            text.addView(label(n,13,PRIMARY,true));
        else {gap(row,4);row.addView(label(n,14,PRIMARY,true));}
        row.setContentDescription("第 "+(i+1)+" 步，"+name(who)+"，"+display+"，"+n+"，"+params);
        clickable(row,()->{
            if(batch){if(!selected.add(i))selected.remove(i);refreshSelection();}
            else stepMenu(i);
        });
        row.setOnLongClickListener(v->{selectStep(i);return true;});
        return row;
    }
    String selectionText(){return "已选 "+selected.size()+" 步 · 拖动抓手可一起移动";}
    void markSelection(LinearLayout row,TextView badge,boolean active){
        row.setSelected(active);
        row.setBackground(active?bg(0xffeffaf6,10,0):null);
        badge.setText(active?"✓":"○");
        badge.setTextColor(active?PAPER:HINT);
        badge.setBackground(bg(active?PRIMARY:BG,9,0));
    }
    private void refreshSelection(){
        if(drag==null||!drag.refreshSelection())redraw();
    }
    void selectVisit(int first,int end){
        insertion=-1;batch=true;selected.clear();
        for(int i=first;i<end;i++)selected.add(i);
        redraw();if(drag!=null)drag.reveal(first-endOf(steps(),zone-1),end-first);
    }
    void selectStep(int i){
        if(batch){if(selected.add(i))refreshSelection();return;}
        insertion=-1;batch=true;selected.add(i);redraw();
    }
    private void styleMember(TextView chip,int index){
        int ink=chip.getCurrentTextColor();
        boolean active=selectedMember==index;
        chip.setSelected(active);
        chip.setBackground(bg(active?(0x19000000|(ink&0xffffff)):BG,12,active?ink:0));
    }
    private void bindKey(TextView button,String key,String label){
        Art.compact(this,button,Art.skill(actor(selectedMember),key),20,true);
        button.setContentDescription("添加"+name(selectedMember)+label);
    }
    void dock(LinearLayout root) {
        if(useBoard()){board.dock(root);return;}
        if(plan().optBoolean("custom")&&!batch)return;
        LinearLayout box=col();
        pad(box,landscape()?6:10,landscape()?2:5);
        box.setBackground(bg(PAPER,14,0));
        if(batch){
            LinearLayout selection=rowButtons(button("全选本区",()->{for(int i=0;i<steps().length();i++)if(zone(at(steps(),i))==zone)selected.add(i);refreshSelection();}),
                    soft("清空选择",()->{selected.clear();refreshSelection();}),soft("导出按键",this::exportKeys));
            LinearLayout operations=rowButtons(button("复制",()->duplicate(selected)),button("移动",()->move(selected)),danger("删除",()->delete(selected)));
            if(landscape())box.addView(rowButtons(selection,operations));else add(box,selection,space(3),operations);
        } else {
            LinearLayout actors=line();
            actors.setBaselineAligned(false);
            actors.setMinimumHeight(dp(48));
            String[] keys={"skill","burst","attack","charge"};
            String[] labels={"战技","爆发","普攻","重击"};
            TextView[] shortcuts=new TextView[keys.length];
            for(int i=0;i<members().length();i++){
                final int index=i;
                int ink=Elements.ink(lab.actorElement(actor(i)));
                TextView chip=action(name(i),ink,0,()->{
                    if(selectedMember==index||!actors.isAttachedToWindow())return;
                    int previous=selectedMember;
                    selectedMember=index;
                    styleMember((TextView)actors.getChildAt(previous),previous);
                    styleMember((TextView)actors.getChildAt(index),index);
                    for(int j=0;j<keys.length;j++)bindKey(shortcuts[j],keys[j],labels[j]);
                });
                styleMember(chip,i);
                if(!actor(i).has("avatar"))Art.compact(this,chip,"p/"+actor(i).optString("id"),21,false);
                sizeText(chip,name(i).length()>=4?12:13);
                chip.setGravity(Gravity.CENTER);
                chip.setMaxLines(landscape()?1:2);
                chip.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_BALANCED);
                chip.setContentDescription("选择第 "+(i+1)+" 位 · "+name(i));
                chip.setEllipsize(android.text.TextUtils.TruncateAt.END);
                pad(chip,landscape()?0:1,landscape()?0:2);
                if(landscape())chip.setIncludeFontPadding(false);
                // Equal-height children with margins instead of fixed-height spacer views.
                LinearLayout.LayoutParams slot=grow();
                slot.height=LinearLayout.LayoutParams.MATCH_PARENT;
                if(i>0)slot.setMarginStart(dp(4));
                actors.addView(chip,slot);
            }
            LinearLayout actions=line();
            for(int i=0;i<keys.length;i++) {
                String key=keys[i];
                if(i>0)gap(actions,4);
                TextView btn=button(labels[i],()->quick(key));
                pad(btn,2,landscape()?0:3);
                if(landscape()){
                    btn.setMaxLines(1);
                    btn.setIncludeFontPadding(false);
                }
                sizeText(btn,13);
                shortcuts[i]=btn;
                bindKey(btn,key,labels[i]);
                flex(actions,btn);
            }
            gap(actions,4);
            TextView more=primary("＋",this::pickAction);
            more.setContentDescription("更多动作和连段");
            pad(more,2,landscape()?0:7);
            actions.addView(more,size(dp(48),LinearLayout.LayoutParams.WRAP_CONTENT));
            if(landscape()){
                box.addView(landscapeDock(actors,actions));
            }else{
                box.addView(actors);gap(box,4);box.addView(actions);
            }
        }
        root.addView(box);
    }
    private android.widget.HorizontalScrollView landscapeDock(LinearLayout actors,LinearLayout actions){
        int count=actors.getChildCount();
        int actorMin=count*dp(48)+Math.max(0,count-1)*dp(4);
        int actionMin=5*dp(48)+4*dp(4);
        int gapWidth=dp(6);
        // The system navigation bar can reduce the content width after the orientation change.
        // Give both groups their minimum touch area before sharing the remaining space.
        LinearLayout compact=new LinearLayout(host){
            @Override protected void onMeasure(int widthSpec,int heightSpec){
                int width=MeasureSpec.getMode(widthSpec)==MeasureSpec.UNSPECIFIED?0:MeasureSpec.getSize(widthSpec);
                int room=Math.max(actorMin+actionMin,width-gapWidth);
                int left=clamp(Math.round(room*.52f),actorMin,room-actionMin);
                actors.getLayoutParams().width=left;
                actions.getLayoutParams().width=room-left;
                super.onMeasure(MeasureSpec.makeMeasureSpec(room+gapWidth,MeasureSpec.EXACTLY),heightSpec);
            }
        };
        compact.setOrientation(LinearLayout.HORIZONTAL);
        compact.setGravity(Gravity.CENTER_VERTICAL);
        compact.addView(actors);gap(compact,6);compact.addView(actions);
        android.widget.HorizontalScrollView strip=strip(compact);
        strip.setFillViewport(true);
        strip.setHorizontalScrollBarEnabled(true);
        return strip;
    }
    List<Choice> actions(int who){
        List<Choice> list=new ArrayList<>();
        JSONObject person=lab.person(actor(who)),allowed=o(person,"actions");
        for(String k:keys(o(catalog(),"actions"))){
            if(allowed.length()>0&&!allowed.has(k))continue;
            list.add(new Choice(k,lab.actionName(actor(who),k),lab.shortAction(k)).art(Art.skill(actor(who),k)));
        }
        return list;
    }
    void pickAction(){
        List<Choice> options=actions(selectedMember);
        options.add(0,new Choice("tech","常用连段","一次加入多步"));
        pick("添加"+name(selectedMember)+"的动作",options,"",v->{if("tech".equals(v))techniques();else quick(v);});
    }
    void techniques(){
        JSONArray techniques=a(catalog(),"techniques");
        List<Choice> options=new ArrayList<>();
        for(int i=0;i<techniques.length();i++){
            JSONArray entry=row(techniques,i);
            for(int j=0;j<members().length();j++)if(actor(j).optString("id").equals(str(entry,0)))
                options.add(new Choice(""+i,name(j)+" · "+str(entry,1),str(entry,2)+"\n"+str(entry,3)).colored(name(j),lab.actorElement(actor(j))));
        }
        pick("队内可用连段",options,"",k->lab.request(obj("cmd","tech","plan",plan(),"index",Integer.parseInt(k)),
                "准备连段…",value->addMany((JSONArray)value,-1)));
    }
    void stepMenu(int index){
        JSONObject s=at(steps(),index);
        int who=s.optInt("who");
        Sheet menu=new Sheet("第 "+(index+1)+" 步 · "+name(who));
        actorLabel(menu.heading,actor(who));
        menu.body.addView(note(lab.actionName(actor(who),s.optString("key"))));
        menu.option("编辑动作","队员、动作、次数和参数",()->editStep(index));
        if(!lab.track()&&!plan().optBoolean("custom")&&!"returnpos".equals(s.optString("key")))
            menu.option("分析这一步","对照等待、普攻次数或按键偏移",()->new RotationAdvice(lab,index+1).show());
        menu.option("导出本步按键","可在预览里切换到全部动作",()->new ActionMacro(lab,arr(index)).open());
        if(lab.track())menu.option("调整请求帧",FrameAdjust.when("steps",s)+" · 拖动或逐帧微调",()->new FrameAdjust(lab,-1).edit("steps",index));
        if(!plan().optBoolean("custom"))add(menu.body,
                rowButtons(button("在前面插入",()->{menu.close();beginInsertion(index,false);}),
                        button("在后面插入",()->{menu.close();beginInsertion(index,true);})),
                note("插入时可连续点选队员和动作，点「完成」结束。"),space(6));
        add(menu.body,rowButtons(button("上移",()->{menu.close();shift(index,-1);}),button("下移",()->{menu.close();shift(index,1);}),
                button("移至…",()->{menu.close();move(Collections.singleton(index));})),space(6),
                rowButtons(button("复制",()->{menu.close();duplicate(Collections.singleton(index));}),
                        danger("删除",()->{menu.close();delete(Collections.singleton(index));})));
        if(lab.track())menu.option("绑定移动或朝向","相对本动作的实际执行帧",()->track.bind(index));
        menu.show();
    }
    void editStep(int index){
        JSONObject s=at(steps(),index);
        Form f=new Form("编辑第 "+(index+1)+" 步",s);
        int who=s.optInt("who");
        List<Choice> actions=actions(who);
        f.select("who","队员",lab.memberChoices(),key->{actions.clear();actions.addAll(actions(Integer.parseInt(key)));f.refresh();});
        f.select("key","动作",actions,key->f.refresh());
        f.integer("times","次数或帧数",1,36000);
        f.hint("等待、回位填帧数。其余动作填 1 至 50 次。");
        EditText params=f.text("params","动作参数",399,false);
        lab.team.parameters(f,params,()->a(o(lab.person(actor(f.data.optInt("who"))),"params"),f.data.optString("key")));
        android.widget.CheckBox dash=f.check("dashAfter","重击后冲刺",false),late=f.check("lateDash","延后冲刺",false);
        f.refreshes.add(()->{
            boolean nefer="nefer".equals(actor(f.data.optInt("who")).optString("id"))&&"charge".equals(f.data.optString("key"));
            int visibility=nefer?android.view.View.VISIBLE:android.view.View.GONE;
            dash.setVisibility(visibility);late.setVisibility(visibility);
        });
        f.refresh();
        if(lab.track()){
            f.group("交互输入");
            f.number("at","请求帧",0,36000,true,true);
            f.number("buffer","输入缓冲帧",-1,36000,true,true);
            f.number("press","按下帧",0,36000,true,true);
            f.number("release","松开帧",0,36000,true,true);
            f.hint("请求帧 0 表示接续执行。按下与松开需一起填写。");
        }
        f.checked("应用动作",next->{
            int member=next.optInt("who");
            put(next,"who",member);
            String key=next.optString("key");
            if(!s.optString("key").equals(key)||member!=who){
                JSONObject allowed=o(lab.person(actor(member)),"actions");
                if(allowed.length()>0&&!allowed.has(key))throw new IllegalArgumentException("所选队员没有这个动作。");
            }
            if(!length(key)&&next.optInt("times")>50)throw new IllegalArgumentException("动作次数最多 50 次。");
            JSONObject p=cloneObj(plan());
            set(a(p,"steps"),index,next);
            return p;
        });
    }
    void shift(int index,int direction){
        int destination=index+direction;
        if(destination<0||destination>=steps().length()||zone(at(steps(),destination))!=zone){
            toast("已到本区边界，可用「移至」跨区。");return;
        }
        edit(p->{
            ensureIds(p);
            JSONArray list=a(p,"steps");
            Object tmp=list.opt(index);
            set(list,index,list.opt(destination));set(list,destination,tmp);
        });
    }
    void duplicate(Set<Integer> range){
        if(range.isEmpty()){toast("请先选择动作");return;}
        List<Integer> indices=new ArrayList<>(range);
        Collections.sort(indices);
        JSONArray copies=arr();
        for(int i:indices){
            JSONObject c=cloneObj(at(steps(),i));
            c.remove("sid");copies.put(c);
        }
        addMany(copies,indices.get(indices.size()-1)+1);
        if(lab.track())toast("已复制动作，移动和方向绑定仍在原步骤");
    }
    void move(Set<Integer> range){
        if(range.isEmpty()){toast("请先选择动作");return;}
        ActionDrag.Selection items=new ActionDrag.Selection(steps(),range);
        Form f=new Form("移动 "+items.rows.size()+" 步",obj("zone",zone,"pos",0));
        f.select("zone","移入区域",choices("0","起手","1","循环","2","收尾"));
        f.integer("pos","区内新序号",0,300);
        f.hint("填 1 移到第一个位置，填 0 移到末尾。原步骤中的绑定会一起移动。");
        if(items.timed)f.hint("只移动动作顺序，请求帧和按下、松开帧保持不变。");
        f.save("移动到此处",v->{
            int target=v.optInt("zone");
            int n=v.optInt("pos");
            place(items,target,n==0?items.counts[target]:Math.min(n-1,items.counts[target]));
        });
    }
    void place(ActionDrag.Selection items,int target,int before){
        JSONObject original=plan(),next=items.rearrange(original,target,before);
        if(next==null){toast("位置不变");return;}
        ActionDrag session=drag;
        Runnable commit=()->{
            if(plan()!=original||session!=drag||lab.page!=1)return;
            if(zone!=target)zoneOffsets[zone]=lab.scroll.getScrollY();
            zone=target;
            lab.apply(next);
            if(drag!=null)drag.reveal(before,items.rows.size());
            String message="已移至"+Lab.ZONES[target]+"第 "+(before+1)+" 位";
            if(items.timed)message+="，保留原请求帧";
            lab.announceEdit(message);
        };
        // Moving into or out of repeated rounds also expands bound gestures.
        // Use the engine's own limits before changing the plan or its history.
        if(lab.track()&&items.home!=target&&original.optInt("cycles",1)>1)
            lab.request(obj("cmd","check","plan",next),"正在检查循环动作与绑定…",ignored->commit.run(),
                    reason->alert("动作仍在原位",reason));
        else commit.run();
    }
    void delete(Set<Integer> range){
        if(range.isEmpty()){toast("请先选择动作");return;}
        TreeSet<Integer> rows=new TreeSet<>(range);
        Runnable remove=()->{
            edit(p->{ensureIds(p);for(int i:rows.descendingSet())removeAt(p,i);});
            lab.announceEdit("已删除 "+rows.size()+" 步");
        };
        if(rows.size()==1&&!lab.track())remove.run();
        else confirm("删除 "+rows.size()+" 步？","会一并移除与这些动作绑定的交互输入。","删除",remove);
    }
    void settings(){
        Form f=new Form("模拟设置",plan());
        f.number("duration","时长 · 秒",1,600,false);
        f.integer("cycles","循环轮数",1,200);
        f.integer("iterations","模拟次数",1,1000);
        f.number("fixedSeed","固定种子",1,4294967295L,true,!lab.track());
        f.hint(lab.track()?"交互排轴需要固定种子。":"留空随机生成。配装对照请使用相同的固定种子。");
        f.integer("delay","切人延迟 · 帧",1,120);
        f.check("ignore","忽略元素爆发能量消耗限制",false);
        f.check("hitlag","启用命中停顿",true);
        f.check("simulateDisplacement","模拟角色强制位移",true);
        f.group("环境与场地");
        f.number("particles","产球间隔 · 秒",0,60,false);
        f.number("polestarPulseFrames","极星辉域结算帧",1,10800,true,true);
        f.number("polestarFrames","极星辉域持续帧",1,10800,true,true);
        f.group("本机复盘");
        android.widget.CheckBox spatial=toggle("记录二维战场",lab.state.optBoolean("spatial",true));
        android.widget.CheckBox series=toggle("记录完整数据曲线",lab.state.optBoolean("series",true));
        add(f.body,spatial,series);
        f.hint("长轴会使用更多内存。可以关闭附加记录，保留逐帧和逐击明细。");
        f.save("保存设置",next->{
            put(lab.state,"spatial",spatial.isChecked());put(lab.state,"series",series.isChecked());
            lab.changed();
            lab.apply(next);
        });
    }
    android.widget.CheckBox toggle(String label,boolean initial) {
        android.widget.CheckBox cb=new android.widget.CheckBox(host);
        cb.setText(label);cb.setTextColor(INK);sizeText(cb,15);cb.setChecked(initial);cb.setMinHeight(dp(48));
        return cb;
    }
    void script(){
        Form f=new Form("排轴脚本",plan());
        f.check("custom","使用脚本代替动作列表",false);
        f.hint("保留原动作列表。脚本使用引擎动作语法，循环次数沿用模拟设置。交互排轴与脚本不可同时启用。");
        EditText e=f.text("script","动作脚本",24000,true);
        e.setTypeface(Typeface.MONOSPACE);
        e.setHint("kaeya skill;\nkaeya burst;\nkaeya attack:4;");
        f.body.addView(button("查看当前完整配置",this::config));
        f.checked("保存脚本",p->{
            if(p.optBoolean("custom")){
                if(lab.track())throw new IllegalArgumentException("请先在交互输入中关闭交互排轴。");
                if(p.optString("script").trim().isEmpty())throw new IllegalArgumentException("请填写脚本。");
            }
            return p;
        });
    }
    void config(){
        lab.request(obj("cmd","config","plan",plan()),"正在生成配置…",value->{
            Sheet s=new Sheet("模拟配置");
            s.body.addView(fixed((String)value));
            s.submit("导出配置",()->host.export(plan().optString("title")+".txt",(String)value));
            s.show();
        });
    }
    void exportKeys(){
        JSONArray subset=arr();
        if(batch){
            if(selected.isEmpty()){toast("请先选择要导出的动作。");return;}
            for(int index:selected)subset.put(index);
        }
        new ActionMacro(lab,subset).open();
    }
    void more(){
        Sheet s=new Sheet("排轴工具");
        s.option("分析当前排轴","比较 DPS、组合改动、按键容错和走位",()->new RotationAdvice(lab).show());
        s.option("导出按键宏","雷蛇 Synapse 4 和按键时序表",this::exportKeys);
        s.option("排轴脚本","脚本编辑和查看模拟配置",this::script);
        s.option("常用连段","从队伍选择对应的组合技",this::techniques);
        s.option("校验并查看模拟配置","检查传入引擎的原始配置",this::config);
        s.option("试排等待空档","比较用普攻填充等待时间的结果",()->lab.tools.tryGap());
        s.option("另存副本","保留一份当前排轴",lab.library::saveAs);
        s.option("重做","恢复刚才撤销的操作",()->lab.history(false));
        s.option("清空动作","保留队伍、敌人与模拟设置",()->confirm("清空动作？","移除所有动作及与动作绑定的轨道输入。","清空",()->edit(p->{
            ensureIds(p);for(int i=a(p,"steps").length()-1;i>=0;i--)removeAt(p,i);
        })));
        s.show();
    }
}
