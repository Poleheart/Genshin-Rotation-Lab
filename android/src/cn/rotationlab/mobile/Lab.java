package cn.rotationlab.mobile;

import android.app.AlertDialog;
import android.graphics.Typeface;
import android.os.Handler;
import android.os.Looper;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.ScrollView;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Consumer;
import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** Single owner of the editable plan, immutable simulation snapshot and private draft. */
final class Lab extends Ui {
    static final String[] PAGES={"队伍","排轴","敌人","复盘","工具"};
    static final String[] ZONES={"起手","循环","收尾"};
    final LinearLayout root;
    // The content column is also the coordinate space for the drag overlay.
    LinearLayout stage;
    final Handler scheduler=new Handler(Looper.getMainLooper());
    final Map<String,JSONObject> people=new HashMap<>();
    final ArrayDeque<String> past=new ArrayDeque<>(), future=new ArrayDeque<>();
    final int[] positions=new int[PAGES.length];
    final Appearance appearance;
    final GearRank ranks;
    boolean themed() { return appearance.layout != Appearance.QUICK; }
    final Team team;
    final Rotation rotation;
    final Environment enemy;
    final Review review;
    final Workshop tools;
    final Library library;
    final EngineHost engine;
    ScrollView scroll;
    LinearLayout content;
    JSONObject catalog,plan,snapshot,report,baseline,state;
    int page=1;
    private int expandedList=-1;
    private boolean closed, dirty, initialized;
    private long writeSerial;
    private AlertDialog waiting;
    private TextView progress;
    private final Runnable autosave=()->save(null);
    Consumer<String> customError;

    Lab(MainActivity host,LinearLayout root) {
        super(host);
        this.root=root;
        stage=root;
        appearance=new Appearance(this);
        ranks=new GearRank(host.getAssets());
        team=new Team(this);
        rotation=new Rotation(this);
        enemy=new Environment(this);
        review=new Review(this);
        tools=new Workshop(this);
        library=new Library(this);
        engine=new EngineHost(host,text->{ if(progress!=null)progress.setText(text); });
    }
    void open() {
        root.removeAllViews();
        LinearLayout intro=col();
        intro.setGravity(Gravity.CENTER);
        pad(intro,22,12);
        add(intro,note("正在读取本机角色和排轴…"),space(18),new ProgressBar(host));
        root.addView(intro,expand());
        engine.open(()->engine.submit(obj("cmd","catalog"), value->{
            catalog=(JSONObject)value;
            host.files.workspace.read(Lab::validateState,this::start,reason->{
                if(closed)return;
                start(null);
                alert("旧存档无法读取","原文件已保留，这次使用独立副本。可从「工具 → 备份方案与练度」导出待修复的旧存档。\n\n"+reason);
            });
        }),this::failure);
    }
    static void validateState(JSONObject initial){
        if(initial.optInt("version")!=1)
            throw new IllegalArgumentException("本机存档版本与当前软件不兼容。");
        LibraryArchive.validatePlan(o(initial,"plan"));
        for(String group:LibraryArchive.GROUPS){
            if(!initial.has(group))continue;
            JSONArray entries=initial.optJSONArray(group);
            if(entries==null)throw new IllegalArgumentException("本机存档中的副本列表不完整。");
            for(int i=0;i<entries.length();i++){
                JSONObject entry=at(entries,i);
                if(group.equals("plans"))LibraryArchive.validatePlan(o(entry,"plan"));
                else if(str(o(entry,"member"),"id","").isEmpty())
                    throw new IllegalArgumentException("本机存档中的角色练度缺少编号。");
            }
        }
    }
    void start(JSONObject initial) {
        if(closed)return;
        for(int i=0;i<a(catalog,"people").length();i++){
            JSONObject p=at(a(catalog,"people"),i);
            people.put(p.optString("id"),p);
        }
        if(initial==null) initial=obj("version",1,"plans",arr(),"profiles",arr(),"series",true,"spatial",true);
        state=initial;
        plan=state.optJSONObject("plan");
        if (plan==null || a(plan,"team").length()==0 || plan.optJSONArray("steps")==null) {
            plan=cloneObj(at(a(catalog,"presets"),0));
            put(plan,"iterations",1);
            put(plan,"fixedSeed",74581);
            put(state,"plan",plan);
        }
        if(!state.has("plans"))put(state,"plans",arr());
        if(!state.has("profiles"))put(state,"profiles",arr());
        rotation.openPopulatedZone();
        initialized=true;
        render(false);
        host.resumeImport();
    }
    void pause() {
        if(rotation.drag!=null)rotation.drag.abort();
        review.stop();
        if(dirty)save(null);
    }
    void close() {
        if(closed)return;
        pause();
        closed=true;
        scheduler.removeCallbacksAndMessages(null);
        finishWait();
        engine.close();
    }
    void changed() {
        dirty=true;
        scheduler.removeCallbacks(autosave);
        scheduler.postDelayed(autosave,350);
    }
    void save(Runnable done) { save(done,null); }
    void save(Runnable done,Runnable failed) {
        if(closed||state==null)return;
        scheduler.removeCallbacks(autosave);
        put(state,"plan",plan);
        String body=state.toString();
        long serial=++writeSerial;
        host.files.workspace.write(body,()->{
            if(!closed&&done!=null)done.run();
        },reason->{
            if(failed!=null)failed.run();
            if(serial!=writeSerial||closed)return;
            dirty=true;
            if(host.isFinishing()||host.isDestroyed())return;
            new AlertDialog.Builder(host).setTitle("本次更改尚未保存").setMessage(reason)
                    .setNegativeButton("稍后重试",null)
                    .setNeutralButton("导出草稿",(dialog,which)->run(library::exportPlan))
                    .setPositiveButton("备份资料",(dialog,which)->run(()->new LibraryArchive(this).export()))
                    .show();
        });
        dirty=false;
    }
    void progress(String text) {
        if(progress!=null)progress.setText(text);
    }
    void failure(String reason) {
        finishWait();
        if(closed)return;
        Consumer<String> handler=customError;
        customError=null;
        if(!initialized || !engine.available()){
            root.removeAllViews();
            LinearLayout panel=col();
            pad(panel,22,24);
            add(panel,title("暂时无法开始计算"),note(reason),space(18),primary("重新启动计算组件",host::recreate));
            if (plan!=null) panel.addView(soft("导出当前方案",library::exportPlan));
            root.addView(panel);
        }else if(handler!=null)handler.accept(reason);
        else alert("这次计算未完成",reason);
    }
    interface Runner { void execute(JSONObject request,Consumer<Object> onResult); }
    Runner runner;
    void request(JSONObject request,String text,Consumer<Object> done) {
        request(request,text,done,null);
    }
    void request(JSONObject request,String text,Consumer<Object> done,Consumer<String> onError) {
        if(closed)return;
        if(engine.busy()){toast("请等当前计算完成。");return;}
        customError=onError;
        if(runner!=null){runner.execute(request,done);return;}
        LinearLayout body=line();
        pad(body,22,20);
        ProgressBar spinner=new ProgressBar(host);
        body.addView(spinner,size(dp(32),dp(32)));
        gap(body,15);
        progress=label(text,15,INK,true);
        flex(body,progress);
        waiting=new AlertDialog.Builder(host).setView(body).setNegativeButton("取消",(d,w)->cancel()).create();
        waiting.setCanceledOnTouchOutside(false);
        waiting.setOnCancelListener(d->cancel());
        waiting.show();
        try {
            engine.submit(request,value->{
                finishWait();
                customError=null;
                if(!closed)run(()->done.accept(value));
            });
        } catch(RuntimeException e){failure(msg(e));}
    }
    void cancel() {
        engine.cancel();
        customError=null;
        finishWait();
        toast("已取消，原方案保持不变");
    }
    private void finishWait(){
        if(waiting!=null)waiting.dismiss();
        waiting=null;progress=null;
    }

    JSONArray members() { return a(plan,"team"); }
    JSONArray steps() { return a(plan,"steps"); }
    JSONObject person(JSONObject actor) {
        JSONObject person=people.get(actor.optString("id"));
        return person==null?o(actor,"avatar"):person;
    }
    String name(JSONObject actor) {return str(person(actor),"name",str(actor,"id","未知角色"));}
    String member(int i) {return i<0||i>=members().length()?"系统":name(at(members(),i));}
    String element(String el){return o(catalog,"elements").optString(el,el);}
    String actorElement(JSONObject actor){return str(person(actor),"el",o(actor,"avatar").optString("element",""));}
    String stat(String key){return o(catalog,"stats").optString(key,key);}
    String setName(JSONObject actor,String key){
        if(key.isEmpty())return "散件";
        return o(catalog,"sets").optString(key,o(o(actor,"equipment"),key).optString("name",key));
    }
    String weapon(JSONObject actor) {
        String key=actor.optString("weapon");
        return str(o(o(catalog,"weapons"),key),"name",o(o(actor,"equipment"),key).optString("name",key));
    }
    String actionName(JSONObject actor,String key) {
        return o(person(actor),"actions").optString(key,str(o(catalog,"actions").optJSONArray(key),1));
    }
    String shortAction(String key){return str(o(catalog,"actions").optJSONArray(key),0);}
    List<Choice> memberChoices() {
        List<Choice> items=new ArrayList<>();
        for(int i=0;i<members().length();i++) items.add(new Choice(""+i,member(i),"队伍第 "+(i+1)+" 位").colored(member(i),actorElement(at(members(),i))));
        return items;
    }
    boolean track(){return plan.optJSONObject("interactive")!=null&&o(plan,"interactive").optBoolean("enabled",true);}
    boolean stale(){ return report!=null && (snapshot==null || !snapshot.toString().equals(plan.toString())); }
    String target() {return target(plan);}
    String target(JSONObject plan) {
        if (plan.optJSONObject("monster")!=null) {
            JSONObject m=o(plan,"monster");
            return at(a(catalog,"monsters"),m.optInt("id",-1)).optString("name","原生敌人");
        }
        return str(o(o(plan,"enemyBlueprint"),"program"),"name",plan.optInt("targets")+" 个木桩");
    }
    void apply(JSONObject next) {apply(next,null);}
    void apply(JSONObject next,Runnable beforeRender) {
        String before=plan.toString(), after=next.toString();
        if(before.equals(after))return;
        JSONObject previous=plan;
        boolean hadRedo=!future.isEmpty();
        remember(past,before);
        future.clear();
        replace(next);
        if(beforeRender!=null)beforeRender.run();
        showEdit(previous,hadRedo);
    }
    private void showEdit(JSONObject previous,boolean hadRedo){
        if(page!=1||rotation.drag==null||!rotation.drag.updateRows(previous)){
            render(true);return;
        }
        boolean hasRedo=!future.isEmpty();
        if(hadRedo!=hasRedo||themed()){
            stage.removeViewAt(0);
            stage.addView(pageHeader(expandedList==page),0);
        }
    }
    void change(Consumer<JSONObject> edit) {
        JSONObject draft=cloneObj(plan);
        edit.accept(draft);
        apply(draft);
    }
    void checked(JSONObject next,Runnable after){checked(next,null,after);}
    void checked(JSONObject next,Runnable beforeRender,Runnable after) {
        request(obj("cmd","check","plan",next),"正在检查方案…",ok->{
            apply(next,beforeRender);
            if(after!=null)after.run();
        });
    }
    void replace(JSONObject next) {
        plan=next;
        put(state,"plan",plan);
        rotation.reset();
        team.reset();
        changed();
    }
    void remember(ArrayDeque<String> stack,String value){
        stack.addFirst(value);
        int chars=0;
        for(String entry:stack)chars+=entry.length();
        while(stack.size()>1 && (stack.size()>30||chars>3000000))chars-=stack.removeLast().length();
    }
    void history(boolean undo) {
        ArrayDeque<String> source=undo?past:future;
        if(source.isEmpty()){toast(undo?"还没有可撤销的更改":"没有可重做的更改");return;}
        JSONObject previous=plan;
        boolean hadRedo=!future.isEmpty();
        remember(undo?future:past,plan.toString());
        replace(parseObject(source.removeFirst()));
        if(rotation.count(rotation.zone)==0)rotation.openPopulatedZone();
        showEdit(previous,hadRedo);
        announceEdit(undo?"已撤销":"已重做");
    }

    void simulate(){
        if(!plan.optBoolean("custom") && !track() && steps().length()==0) {
            go(1);
            toast("先点下方动作按钮添加一步");
            return;
        }
        JSONObject current=cloneObj(plan);
        JSONObject q=obj("cmd","run","plan",current,"series",state.optBoolean("series",true),
                "spatial",state.optBoolean("spatial",true));
        request(q,"正在模拟 "+current.optInt("iterations")+" 次…",value->{
            JSONObject result=(JSONObject)value;
            if(!result.has("dps")||a(result,"frames").length()==0) throw new IllegalArgumentException("没有收到完整的逐帧结果。");
            acceptResult(current,result);
        });
    }
    boolean fromComparison;
    void acceptResult(JSONObject current,JSONObject result){acceptResult(current,result,false);}
    void acceptResult(JSONObject current,JSONObject result,boolean comparison){
        fromComparison=comparison;
        report=result;snapshot=current;review.reset();
        if(!state.optBoolean("ranOnce")){put(state,"ranOnce",true);changed();}
        openPage(3);
    }
    boolean back() {
        if(!initialized)return false;
        if(page==3&&review.back())return true;
        if(page==1&&rotation.back())return true;
        if(expandedList==page){toggleList();return true;}
        if(page!=1){go(1);return true;}
        return false;
    }
    // Leave the main navigation out of list focus. The rotation dock stays usable.
    void addListFocus(LinearLayout row){
        if(expandedList==page)return;
        TextView control=button("全屏",this::toggleList);
        sizeText(control,13);pad(control,3,4);
        row.addView(control);
    }
    boolean fullList(){return expandedList==page;}
    void toggleList(){
        expandedList=expandedList==page?-1:page;
        render(true);
    }
    void openPage(int index) {
        if(page!=index && scroll!=null)positions[page]=scroll.getScrollY();
        page=index;
        positions[page]=0;
        render(false);
    }
    void go(int index) {
        if(page==index){if(scroll!=null)scroll.smoothScrollTo(0,0);return;}
        if(scroll!=null)positions[page]=scroll.getScrollY();
        page=index;
        render(false);
    }
    void bottom() {
        ScrollView current=scroll;
        if(current==null)return;
        // Wait for the added rows to be measured, even when the same ScrollView
        // survives several edits before the next vsync.
        current.getViewTreeObserver().addOnPreDrawListener(new android.view.ViewTreeObserver.OnPreDrawListener(){
            @Override public boolean onPreDraw(){
                current.getViewTreeObserver().removeOnPreDrawListener(this);
                if(scroll==current)current.scrollTo(0,current.getChildAt(0).getHeight());
                return true;
            }
        });
    }
    private TextView contextLine;
    private CharSequence contextTitle;
    private int announcement;
    void announceEdit(String message){
        // Reuse the subtitle next to Undo instead of placing a toast over the action keys.
        TextView current=contextLine;
        if(current==null||!current.isAttachedToWindow()){toast(message);return;}
        if(current.getAccessibilityLiveRegion()==View.ACCESSIBILITY_LIVE_REGION_NONE)contextTitle=current.getText();
        int id=++announcement;
        current.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        current.setTextColor(PRIMARY);current.setText(message);
        current.postDelayed(()->{
            if(contextLine!=current||announcement!=id||!message.contentEquals(current.getText()))return;
            current.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_NONE);
            current.setTextColor(HINT);current.setText(contextTitle);
        },3500);
    }
    private TextView historyButton(String title,Runnable action){
        TextView item=soft(title,action);
        pad(item,4,4);sizeText(item,13);
        return item;
    }
    private LinearLayout pageHeader(boolean wideList){
        LinearLayout header=line();
        String pageName=PAGES[page];
        contextLine=null;
        if(themed())return appearance.header(wideList);
        if(wideList){
            pad(header,8,0);
            TextView exit=button("退出全屏",this::toggleList);
            sizeText(exit,13);pad(exit,4,4);
            header.addView(exit);
            gap(header,6);
            flex(header,label(pageName,13,INK,true));
        }else{
            LinearLayout nameBox=col();
            pad(header,14,landscape()?1:6);
            boolean first=page==1&&!state.optBoolean("ranOnce");
            String longTitle=first?"点模拟开始试排":pageName;
            String shortTitle=first?"先点模拟":pageName;
            TextView top=label(longTitle,12,HINT,false);
            top.setSingleLine();
            top.setEllipsize(TextUtils.TruncateAt.END);
            // Fit the actual space left by the actions, including cutouts and system font scaling.
            top.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
                int width=r-l-top.getCompoundPaddingLeft()-top.getCompoundPaddingRight()-dp(1);
                if(top.getAccessibilityLiveRegion()!=View.ACCESSIBILITY_LIVE_REGION_NONE)return;
                String visible=top.getPaint().measureText(longTitle)<=width?longTitle:
                        top.getPaint().measureText(shortTitle)<=width?shortTitle:pageName;
                if(!visible.contentEquals(top.getText()))top.setText(visible);
            });
            TextView name=label(plan.optString("title","未命名方案")+"  ▾",18,INK,true);
            name.setSingleLine();
            name.setEllipsize(TextUtils.TruncateAt.MIDDLE);
            if(!landscape()){nameBox.addView(top);contextLine=top;}
            nameBox.addView(name);
            nameBox.setMinimumHeight(dp(landscape()?48:52));
            nameBox.setGravity(Gravity.CENTER_VERTICAL);
            clickable(nameBox,library::show);
            nameBox.setContentDescription("方案库，当前方案 "+plan.optString("title"));
            nameBox.setTooltipText(plan.optString("title"));
            flex(header,nameBox);
            if(landscape()&&page==1)header.addView(soft("排轴设置",rotation::landscapeMenu));
            else if(page==1)header.addView(historyButton("指南",()->new Guide(this).show()));
        }
        android.content.res.Configuration config=host.getResources().getConfiguration();
        if(!future.isEmpty()&&(page!=1||wideList||config.screenWidthDp>=370&&config.fontScale<=1.25f))
            header.addView(historyButton("重做",()->history(false)));
        TextView undo=historyButton("撤销",()->history(true));
        if(!future.isEmpty()){
            undo.setTooltipText("点按撤销，长按重做");
            undo.setOnLongClickListener(v->{history(false);return true;});
        }
        header.addView(undo);
        gap(header,3);
        header.addView(primary("▶  模拟",this::simulate));
        if(landscape()){
            for(int i=0;i<header.getChildCount();i++){
                View v=header.getChildAt(i);
                if(v instanceof TextView){
                    v.setPadding(v.getPaddingLeft(),0,v.getPaddingRight(),0);
                    ((TextView)v).setIncludeFontPadding(false);
                }
            }
        }
        return header;
    }
    boolean useRail(){
        android.content.res.Configuration c=host.getResources().getConfiguration();
        return c.screenWidthDp>=600 && c.screenHeightDp>=260;
    }
    private void layoutStage(boolean rail){
        root.setOrientation(rail?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        stage=root;
        if(!rail)return;
        // Keep a short window usable when system bars or a large font take up more room.
        ScrollView edge=new ScrollView(host);
        edge.setFillViewport(true);
        edge.setBackgroundColor(PAPER);
        LinearLayout nav=navigation(true);
        nav.setGravity(Gravity.CENTER);
        edge.addView(nav);
        root.addView(edge,size(dp(72),MATCH_PARENT));
        View border=new View(host);border.setBackgroundColor(BORDER);
        root.addView(border,size(Math.max(1,dp(1)),MATCH_PARENT));
        stage=col();
        root.addView(stage,new LinearLayout.LayoutParams(0,MATCH_PARENT,1));
    }
    void render(boolean keepPosition) {
        if(!initialized||closed)return;
        review.stop();
        root.setBackgroundColor(BG);
        if(keepPosition&&scroll!=null)positions[page]=scroll.getScrollY();
        root.removeAllViews();
        if(expandedList!=page)expandedList=-1;
        boolean wideList=expandedList==page;
        boolean focus=page==3&&review.focus();
        boolean rail=useRail()&&!focus&&!wideList;
        layoutStage(rail);
        if(!focus){
            stage.addView(pageHeader(wideList));
            if(themed())divider(stage);
        }
        scroll=new ScrollView(host);
        scroll.setVerticalScrollBarEnabled(false);
        content=col();
        if(themed())pad(content,page==1?0:host.getResources().getConfiguration().screenWidthDp<360?12:18,page==1?0:4);
        else content.setPadding(dp(13),dp(landscape()?2:6),dp(13),dp(12));
        scroll.addView(content);
        stage.addView(scroll,expand());

        switch(page) {
            case 0: team.show(content);break;
            case 1: rotation.show(content);break;
            case 2: enemy.show(content);break;
            case 3: review.show(content);break;
            case 4: tools.show(content);break;
        }
        if(themed()&&page==0)team.themedDock(stage);
        if(page==1)rotation.dock(stage);
        if(themed()&&page==2)enemy.themedDock(stage);
        if(page==3)review.dock(stage);
        if(focus)return;
        restoreScroll();
        if(wideList||rail)return;
        divider(root);
        root.addView(navigation(false));
    }
    private LinearLayout navigation(boolean rail) {
        LinearLayout nav=rail?col():line();
        nav.setBackgroundColor(themed()?BG:PAPER);
        pad(nav,rail?6:5,landscape()?0:3);
        boolean dense=landscape()&&!rail;
        for(int i=0;i<PAGES.length;i++) {
            final int index=i;
            boolean selected=page==i;
            int color=selected?(themed()?ACCENT:PRIMARY):HINT;
            LinearLayout cell=dense?line():col();
            cell.setGravity(Gravity.CENTER);
            pad(cell,1,rail&&landscape()?1:4);
            cell.setMinimumHeight(dp(rail?(landscape()?48:68):dense?48:54));
            if(selected)cell.setBackground(themed()?new Appearance.Mark(ACCENT,dp(3),rail):bg(MINT,14,0));
            cell.addView(new NavigationIcon(host,i,color),size(dp(25),dp(25)));
            TextView caption=label(PAGES[i],12,color,selected);
            caption.setGravity(Gravity.CENTER);
            cell.addView(caption,size(WRAP_CONTENT,WRAP_CONTENT));
            cell.setSelected(selected);
            cell.setContentDescription(PAGES[i]);
            clickable(cell,()->go(index));
            if(rail)nav.addView(cell,size(MATCH_PARENT,WRAP_CONTENT));
            else flex(nav,cell);
        }
        return nav;
    }
    private void restoreScroll(){
        ScrollView installed=scroll;
        int pos=positions[page];
        installed.post(()->{if(scroll==installed)installed.scrollTo(0,pos);});
    }
}
