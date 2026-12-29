package cn.rotationlab.mobile;

import android.app.AlertDialog;
import android.app.Dialog;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.os.Build;
import android.text.Editable;
import android.text.InputType;
import android.text.TextUtils;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.widget.AbsListView;
import android.widget.BaseAdapter;
import android.widget.CheckBox;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.HorizontalScrollView;
import android.widget.LinearLayout;
import android.widget.ListView;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import org.json.JSONArray;
import org.json.JSONObject;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Locale;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.function.IntConsumer;
import java.util.function.Supplier;

import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

class Ui {
    // Process-wide application palette. Applied on the UI thread before creating any views.
    static int BG, PAPER, INK, HINT, PRIMARY, MINT, BORDER, DARK, ACCENT;
    static final int GOLD = 0xffffdb94, WARNING = 0xff9d470b, ERROR = 0xffad3131;
    static final int[] TEAM = {0xff007c77, 0xff6c55ad, 0xffa65414, 0xff286aa7};
    final MainActivity host;

    Ui(MainActivity host) { this.host = host; }

    boolean landscape() {
        android.content.res.Configuration c = host.getResources().getConfiguration();
        return c.screenWidthDp >= 520 && c.screenHeightDp < 480;
    }
    int dp(int n) { return Math.round(n * host.getResources().getDisplayMetrics().density); }
    static LinearLayout.LayoutParams size(int w, int h) { return new LinearLayout.LayoutParams(w,h); }
    static LinearLayout.LayoutParams grow() { return new LinearLayout.LayoutParams(0, WRAP_CONTENT, 1); }
    static LinearLayout.LayoutParams expand() { return new LinearLayout.LayoutParams(MATCH_PARENT, 0, 1); }
    static void flex(LinearLayout parent, View view) { parent.addView(view, grow()); }
    static void add(LinearLayout parent, View... views) {
        for (View view : views) parent.addView(view);
    }
    void pad(View view, int x, int y) { view.setPadding(dp(x),dp(y),dp(x),dp(y)); }
    View space(int n) { View v = new View(host); v.setLayoutParams(size(dp(n),dp(n))); return v; }
    void gap(LinearLayout parent, int n) { parent.addView(space(n)); }
    LinearLayout col() {
        LinearLayout v = new LinearLayout(host);
        v.setOrientation(LinearLayout.VERTICAL);
        return v;
    }
    LinearLayout line() {
        LinearLayout v = new LinearLayout(host);
        v.setOrientation(LinearLayout.HORIZONTAL);
        v.setGravity(Gravity.CENTER_VERTICAL);
        return v;
    }
    LinearLayout rowButtons(View... views) {
        LinearLayout row = line();
        for (View v : views) { if (row.getChildCount() > 0) gap(row, 6); flex(row,v); }
        return row;
    }
    GradientDrawable bg(int color, int radius, int stroke) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(radius));
        if (stroke != 0) d.setStroke(Math.max(1, dp(1)), stroke);
        return d;
    }
    LinearLayout card(LinearLayout parent) {
        LinearLayout box = col();
        box.setBackground(bg(PAPER,12,0));
        pad(box,14,12);
        LinearLayout.LayoutParams p=size(MATCH_PARENT,WRAP_CONTENT);
        p.bottomMargin=dp(12);
        parent.addView(box,p);
        return box;
    }
    static void sizeText(TextView view,int sp){
        view.setTag(sp);
        view.setTextSize(sp);
    }
    // Keep the source sp value. Applying a density ratio twice would compound rounding,
    // and newer Android builds can scale text non-linearly.
    private static void resizeText(View view){
        if(view instanceof TextView&&view.getTag() instanceof Integer)
            ((TextView)view).setTextSize(((Integer)view.getTag()).floatValue());
        if(view instanceof ViewGroup){
            ViewGroup parent=(ViewGroup)view;
            for(int i=0;i<parent.getChildCount();i++)resizeText(parent.getChildAt(i));
        }
    }
    TextView label(String text,int sp,int color,boolean bold) {
        TextView t = new TextView(host);
        t.setText(text);
        t.setTextColor(color);
        sizeText(t,sp);
        t.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        if(bold&&host.lab!=null&&host.lab.themed())t.setTypeface(Typeface.DEFAULT_BOLD);
        else t.setTypeface(Typeface.create(bold ? "sans-serif-medium" : "sans-serif", Typeface.NORMAL));
        t.setLineSpacing(dp(1),1);
        return t;
    }
    TextView title(String text) {
        TextView t=label(text,18,INK,true);
        t.setMinimumHeight(dp(34));
        if (Build.VERSION.SDK_INT>=28) t.setAccessibilityHeading(true);
        return t;
    }
    TextView note(String text) {
        TextView t=label(text,13,HINT,false);
        t.setLineSpacing(dp(3),1);
        pad(t,0,4);
        return t;
    }
    TextView warn(String text) {
        TextView t=label(text,13,WARNING,false);
        pad(t,10,8);
        t.setBackground(bg(0xfffff0dd,12,0));
        return t;
    }
    TextView fixed(String text) {
        TextView v = label(text,13,INK,false);
        v.setTypeface(Typeface.MONOSPACE);
        v.setTextIsSelectable(true);
        v.setLineSpacing(dp(3),1);
        return v;
    }
    TextView badge(String text, int color, int background) {
        TextView t=label(text,13,color,true);
        pad(t,9,5);
        t.setGravity(Gravity.CENTER);
        t.setBackground(bg(background,9,0));
        return t;
    }
    void run(Runnable action) {
        if (action==null || host.isFinishing() || host.isDestroyed()) return;
        try { action.run(); }
        catch (RuntimeException e) { alert("这一步还没完成",msg(e)); }
    }
    void clickable(View v, Runnable click) {
        v.setClickable(true);
        v.setFocusable(true);
        v.setOnClickListener(x -> run(click));
        v.setForeground(new RippleDrawable(android.content.res.ColorStateList.valueOf(0x23000000 | (PRIMARY & 0xffffff)),null,bg(PAPER,12,0)));
        v.setAccessibilityDelegate(new View.AccessibilityDelegate() {
            @Override public void onInitializeAccessibilityNodeInfo(View target, android.view.accessibility.AccessibilityNodeInfo info) {
                super.onInitializeAccessibilityNodeInfo(target,info);
                info.setClassName(android.widget.Button.class.getName());
            }
        });
    }
    TextView action(String text,int ink,int background,Runnable click) {
        TextView t=label(text,14,ink,true);
        t.setGravity(Gravity.CENTER);
        t.setMinHeight(dp(48));
        t.setMinWidth(dp(48));
        pad(t,10,8);
        if (background!=0) t.setBackground(bg(background,10,0));
        clickable(t,click);
        return t;
    }
    TextView button(String text,Runnable click) { return action(text,PRIMARY,MINT,click); }
    TextView soft(String text,Runnable click) { return action(text,PRIMARY,0,click); }
    TextView primary(String text,Runnable click) { return action(text,PAPER,PRIMARY,click); }
    TextView danger(String text,Runnable click) { return action(text,ERROR,0xfffbe9e7,click); }
    TextView tab(String text, boolean selected,Runnable click) {
        TextView t=action(text,selected?PAPER:HINT,selected?DARK:PAPER,click);
        t.setSelected(selected);
        return t;
    }
    LinearLayout section(LinearLayout parent,String heading,String actionText,Runnable action) {
        LinearLayout row=line();
        flex(row,title(heading));
        if (action!=null) row.addView(soft(actionText,action));
        parent.addView(row);
        return row;
    }
    LinearLayout item(String heading,String hint,String value,Runnable action) {
        LinearLayout l=line(), info=col();
        l.setMinimumHeight(dp(54));
        pad(l,2,7);
        info.addView(label(heading,15,INK,true));
        if (hint!=null&&!hint.isEmpty()) info.addView(label(hint,13,HINT,false));
        flex(l,info);
        if (value!=null&&!value.isEmpty()) {
            gap(l,6);
            TextView t=label(value,14,PRIMARY,true);
            t.setMaxWidth(dp(134));
            t.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
            l.addView(t);
        }
        if (action!=null) {
            l.addView(label("  ›",22,HINT,false));
            clickable(l,action);
            l.setContentDescription(heading+(hint==null?"":"，"+hint)+(value==null?"":"，"+value));
        }
        return l;
    }
    void divider(LinearLayout parent) {
        View v=new View(host);
        v.setBackgroundColor(BORDER);
        parent.addView(v,size(MATCH_PARENT,Math.max(1,dp(1))));
    }
    LinearLayout pair(LinearLayout parent,String name,String value) {
        LinearLayout row=line();
        TextView t=label(value,14,INK,true);
        t.setGravity(Gravity.END);
        row.addView(label(name,13,HINT,false));
        gap(row,10);
        flex(row,t);
        pad(row,0,5);
        parent.addView(row);
        return row;
    }
    HorizontalScrollView strip(LinearLayout row) {
        HorizontalScrollView scroll=new HorizontalScrollView(host);
        scroll.setHorizontalScrollBarEnabled(false);
        scroll.setOverScrollMode(View.OVER_SCROLL_NEVER);
        scroll.addView(row);
        return scroll;
    }
    HorizontalScrollView tabs(String[] labels,int selected,IntConsumer choose) {
        LinearLayout row = line();
        for(int i=0;i<labels.length;i++) {
            int index=i;
            if(i>0)gap(row,6);
            row.addView(tab(labels[i],i==selected,()->choose.accept(index)));
        }
        HorizontalScrollView scroll=strip(row);
        if (selected > 0 && selected < labels.length) scroll.post(() -> scroll.scrollTo(
                Math.max(0,row.getChildAt(2*selected).getRight()-scroll.getWidth()+dp(20)),0));
        return scroll;
    }
    void toast(String message) { Toast.makeText(host,message,Toast.LENGTH_SHORT).show(); }
    void alert(String heading,String message) {
        if (host.isFinishing() || host.isDestroyed()) return;
        new AlertDialog.Builder(host).setTitle(heading).setMessage(message).setPositiveButton("知道了",null).show();
    }
    void confirm(String heading,String message,String yes,Runnable action) {
        new AlertDialog.Builder(host).setTitle(heading).setMessage(message)
                .setNegativeButton("取消",null).setPositiveButton(yes,(dialog,which)->run(action)).show();
    }

    /** Phone bottom sheet with a fixed header and always-reachable action row. */
    final class Sheet {
        final Dialog dialog;
        boolean expanded;
        final TextView full;
        final SheetHandle handle=new SheetHandle(Ui.this,this);
        private View plot;
        private int plotHeight;
        final LinearLayout outer=new LinearLayout(host) {
            @Override protected void onMeasure(int widthSpec,int heightSpec) {
                if(expanded && MeasureSpec.getMode(heightSpec)!=MeasureSpec.UNSPECIFIED){
                    super.onMeasure(widthSpec,MeasureSpec.makeMeasureSpec(MeasureSpec.getSize(heightSpec),MeasureSpec.EXACTLY));
                    return;
                }
                int max=(int)(host.getResources().getDisplayMetrics().heightPixels*.90);
                int limit=MeasureSpec.getMode(heightSpec)==MeasureSpec.UNSPECIFIED ? max : Math.min(max,MeasureSpec.getSize(heightSpec));
                super.onMeasure(widthSpec,MeasureSpec.makeMeasureSpec(limit,MeasureSpec.AT_MOST));
            }
        }, body=col(), footer=line();
        final ScrollView scroll=new ScrollView(host);
        final TextView heading;
        Sheet(String text) {
            dialog=new Dialog(host,android.R.style.Theme_Material_Light_Dialog_NoActionBar){
                @Override public void dismiss(){
                    // Back, tapping the scrim and navigation should retire a sheet
                    // immediately, even if Android detaches its window later.
                    host.openSheets.remove(Sheet.this);
                    super.dismiss();
                }
                @Override public void onBackPressed(){
                    if(expanded)toggleFull();
                    else super.onBackPressed();
                }
            };
            dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);
            dialog.setCanceledOnTouchOutside(true);
            outer.addOnAttachStateChangeListener(new View.OnAttachStateChangeListener(){
                @Override public void onViewAttachedToWindow(View v){host.openSheets.add(Sheet.this);}
                @Override public void onViewDetachedFromWindow(View v){host.openSheets.remove(Sheet.this);}
            });
            outer.setOrientation(LinearLayout.VERTICAL);
            outer.setBackground(bg(PAPER,20,0));
            outer.setPadding(dp(16),0,dp(16),dp(8));
            LinearLayout header=line();
            heading=title(text);
            dragTitle(heading);
            heading.setMaxLines(2);
            heading.setEllipsize(TextUtils.TruncateAt.END);
            heading.setTooltipText(text);
            flex(header,heading);
            gap(header,4);
            full=button("全屏",this::toggleFull);
            sizeText(full,13);pad(full,2,4);
            mountFull(header);
            header.addView(soft("关闭",this::close));
            outer.addView(header);
            divider(outer);
            pad(body,1,10);
            scroll.addView(body);
            scroll.setFillViewport(false);
            scroll.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->resizePlot());
            outer.addView(scroll,new LinearLayout.LayoutParams(MATCH_PARENT,WRAP_CONTENT,1));
            pad(footer,0,6);
            outer.addView(footer,size(MATCH_PARENT,WRAP_CONTENT));
            dialog.setContentView(outer);
            Window window=dialog.getWindow();
            window.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            window.setGravity(Gravity.BOTTOM|Gravity.CENTER_HORIZONTAL);
            window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
            window.setDimAmount(.38f);
        }
        void dragTitle(TextView title){
            title.setMinHeight(dp(48));
            title.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
            title.setOnTouchListener(handle);
        }
        // A custom grid replaces the header. Move the same action into its toolbar.
        void mountFull(LinearLayout header){
            if(full.getParent() instanceof ViewGroup)((ViewGroup)full.getParent()).removeView(full);
            header.addView(full,size(dp(48),dp(48)));
        }
        private AbsListView listIn(View view){
            if(view instanceof AbsListView)return (AbsListView)view;
            if(view instanceof ViewGroup){
                ViewGroup group=(ViewGroup)view;
                for(int i=0;i<group.getChildCount();i++){
                    AbsListView found=listIn(group.getChildAt(i));
                    if(found!=null)return found;
                }
            }
            return null;
        }
        void addPlot(View view,int heightDp){
            plot=view;plotHeight=dp(heightDp);
            body.addView(view,size(MATCH_PARENT,plotHeight));
            resizePlot();
        }
        private void resizePlot(){
            if(plot==null)return;
            int h=expanded?Math.max(dp(96),scroll.getHeight()-dp(68)):plotHeight;
            if(plot.getLayoutParams().height!=h){
                plot.getLayoutParams().height=h;
                plot.post(plot::requestLayout);
            }
        }
        void toggleFull(){
            // Keep the live dialog, including focused edits, filters and adapter identities.
            AbsListView list=listIn(outer);
            int first=list==null?-1:list.getFirstVisiblePosition();
            int top=list==null||list.getChildCount()==0?0:list.getChildAt(0).getTop()-list.getPaddingTop();
            int y=scroll.getScrollY();
            expanded=!expanded;
            full.setText(expanded?"还原":"全屏");
            full.setContentDescription(expanded?"退出全屏":"全屏");
            full.setSelected(expanded);
            outer.setBackground(bg(PAPER,expanded?0:20,0));
            resizePlot();
            resize(false);
            if(list!=null&&first>=0){
                int size=list.getCount();
                list.setSelectionFromTop(first,top);
                // AbsListView can re-centre the selected item during a height change.
                // Restore the first visible row again once the resized window is laid out.
                list.post(()->{
                    if(dialog.isShowing()&&list.getCount()==size)list.setSelectionFromTop(first,top);
                });
            }else if(y!=0)scroll.post(()->scroll.scrollTo(0,y));
        }
        void show() {
            if(handle.getParent()==null)outer.addView(handle,0,size(MATCH_PARENT,dp(12)));
            dialog.show();
            host.openSheets.add(this);
            resize(false);
        }
        void resize(boolean fonts){
            if(!dialog.isShowing())return;
            if(fonts)resizeText(outer);
            outer.requestLayout();
            Window window=dialog.getWindow();
            int width=host.getResources().getDisplayMetrics().widthPixels;
            window.setLayout(expanded?MATCH_PARENT:Math.min(width,dp(660)),expanded?MATCH_PARENT:WRAP_CONTENT);
        }
        void close() { dialog.dismiss(); }
        void submit(String name,Runnable save) {
            pending(name,()->{save.run();close();});
        }
        // Keep the form and the entered text alive until the engine accepts the edit.
        void pending(String name,Runnable save) {
            TextView button=primary(name,()->{
                try { save.run(); }
                catch (RuntimeException e) { alert("请检查填写内容",msg(e)); }
            });
            if (footer.getChildCount()>0) gap(footer,6);
            flex(footer,button);
        }
        void option(String title,String desc,Runnable select) {
            option(title,desc,"",select);
        }
        void option(String title,String desc,String image,Runnable select) {
            option(title,desc,image,0,select);
        }
        void option(String title,String desc,String image,int star,Runnable select) {
            body.addView(Art.prepend(Ui.this,item(title,desc,"",()->{close();select.run();}),image,42,star));
        }
    }
    void details(String title,String text) {
        Sheet s=new Sheet(title);
        s.body.addView(fixed(text));
        s.show();
    }
    EditText input(String value,boolean multi) {
        EditText e=new EditText(host);
        e.setBackground(bg(BG,12,0));
        pad(e,11,9);
        e.setMinHeight(dp(48));
        sizeText(e,15);
        e.setTextColor(INK);
        e.setHintTextColor(HINT);
        e.setSingleLine(!multi);
        if(multi) {
            e.setGravity(Gravity.TOP|Gravity.START);
            e.setMinLines(4);
            e.setMaxLines(15);
            e.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_MULTI_LINE|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
            e.setVerticalScrollBarEnabled(true);
        }
        e.setMinimumHeight(dp(48));
        e.setText(value);
        e.setSelectAllOnFocus(!multi);
        e.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
        return e;
    }
    static void onText(EditText e,Consumer<String> consumer) {
        e.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable value){consumer.accept(value.toString());}
        });
    }
    static final class Choice {
        final String key,label,desc,search,group;
        String artKey="";
        int artStar;
        Choice art(String icon){return art(icon,0);}
        Choice art(String icon,int star){artKey=icon;artStar=star;return this;}
        Choice(String key,String label,String desc) { this(key,label,desc,""); }
        Choice(String key,String label,String desc,String extra) {this(key,label,desc,extra,"");}
        Choice(String key,String label,String desc,String extra,String group) {
            this.group=group;
            this.key=key;
            this.label=label;
            this.desc=desc;
            this.search=(key+" "+label+" "+desc+" "+extra+" "+group).toLowerCase(Locale.ROOT);
        }
        String actorName,actorElement;
        private List<String[]> otherActors;
        void tint(View row){
            if(actorName==null)return;
            Elements.tone(row,actorName,actorElement);
            if(otherActors!=null)for(String[] item:otherActors)Elements.tone(row,item[0],item[1]);
        }
        Choice colored(String name,String element){
            if(actorName==null){actorName=name;actorElement=element;}
            else{
                if(otherActors==null)otherActors=new ArrayList<>();
                otherActors.add(new String[]{name,element});
            }
            return this;
        }
    }
    static List<Choice> choices(String... pairs) {
        List<Choice> list=new ArrayList<>();
        for(int i=0;i<pairs.length;i+=2)list.add(new Choice(pairs[i],pairs[i+1],""));
        return list;
    }
    static List<Choice> choices(JSONObject dictionary) {
        List<Choice> list=new ArrayList<>();
        for(String k:keys(dictionary))list.add(new Choice(k,dictionary.optString(k),""));
        return list;
    }
    static String chosen(List<Choice> list,String key) {
        for(Choice c:list)if(c.key.equals(key))return c.label;
        return key;
    }
    void pick(String title,List<Choice> list,String selected,Consumer<String> choose) {
        pick(title,list,selected,choose,false);
    }
    void pick(String title,List<Choice> list,String selected,Consumer<String> choose,boolean searchAlways) {
        if(list.isEmpty()){alert(title,"暂时没有可选项。");return;}
        Sheet s=new Sheet(title);
        EditText search=input("",false);
        search.setHint("输入名称、别名或关键词");
        search.setContentDescription("搜索"+title);
        List<String> groups=new ArrayList<>();
        for(Choice c:list)if(!c.group.isEmpty()&&!groups.contains(c.group))groups.add(c.group);
        if(!groups.isEmpty())groups.add(0,"全部");
        int[] group={0};
        if(searchAlways||list.size()>7||!groups.isEmpty())s.outer.addView(search,2,size(MATCH_PARENT,WRAP_CONTENT));
        ListView results=new ListView(host);
        results.setDivider(new ColorDrawable(BORDER));
        results.setDividerHeight(1);
        ArrayList<Choice> visible=new ArrayList<>(list);
        BaseAdapter adapter=new BaseAdapter() {
            @Override public int getCount(){return visible.size();}
            @Override public Choice getItem(int i){return visible.get(i);}
            @Override public long getItemId(int i){return i;}
            @Override public View getView(int i,View old,ViewGroup parent){
                Choice c=getItem(i);
                boolean checked=c.key.equals(selected);
                LinearLayout item=item(c.label,c.desc,checked?"已选":"",null);
                if(!c.artKey.isEmpty())Art.prepend(Ui.this,item,c.artKey,42,c.artStar);
                if(checked)item.setBackground(bg(MINT,12,0));
                c.tint(item);
                return item;
            }
        };
        results.setAdapter(adapter);
        results.setOnItemClickListener((parent,view,pos,id)->{
            Choice c=visible.get(pos);s.close();run(()->choose.accept(c.key));
        });
        Consumer<String> filter=text->{
            visible.clear();
            String[] tokens=text.toLowerCase(Locale.ROOT).trim().split("\\s+");
            for(Choice c:list){
                if(group[0]>0&&!groups.get(group[0]).equals(c.group))continue;
                boolean match=true;
                for(String token:tokens)if(!c.search.contains(token)){match=false;break;}
                if(match)visible.add(c);
            }
            adapter.notifyDataSetChanged();
            results.setSelection(0);
            s.heading.setText(visible.isEmpty()?"没有找到匹配项":title+" · "+visible.size());
        };
        onText(search,filter);
        if(!groups.isEmpty()){
            LinearLayout bar=line();
            for(int i=0;i<groups.size();i++){
                int idx=i;
                TextView choice=tab(groups.get(i),i==0,()->{
                    group[0]=idx;
                    for(int j=0;j<bar.getChildCount();j++){
                        TextView other=(TextView)bar.getChildAt(j);
                        other.setSelected(j==idx);
                        other.setTextColor(j==idx?PAPER:HINT);
                        other.setBackground(bg(j==idx?DARK:PAPER,13,0));
                    }
                    filter.accept(search.getText().toString());
                });
                bar.addView(choice);
            }
            s.outer.addView(strip(bar),3,size(MATCH_PARENT,WRAP_CONTENT));
        }
        int index=s.outer.indexOfChild(s.scroll);
        s.outer.removeView(s.scroll);
        int h=Math.min(dp(Math.min(8,list.size())*74),(int)(host.getResources().getDisplayMetrics().heightPixels*.64));
        s.outer.addView(results,index,new LinearLayout.LayoutParams(MATCH_PARENT,h,1));
        s.show();
    }

    /** Values are staged in a private copy and only published after validation. */
    final class Form {
        final Sheet sheet;
        final JSONObject data;
        final LinearLayout body;
        final List<Runnable> reads=new ArrayList<>();
        final List<Runnable> refreshes=new ArrayList<>();
        Form(String title,JSONObject original) {
            sheet=new Sheet(title);
            body=sheet.body;
            data=cloneObj(original);
        }
        void group(String heading) { gap(body,8);body.addView(title(heading)); }
        void hint(String text) { body.addView(note(text)); }
        CheckBox check(String key,String text,boolean fallback) {
            CheckBox cb=new CheckBox(host);
            cb.setText(text);
            cb.setTextColor(INK);
            sizeText(cb,15);
            cb.setMinHeight(dp(48));
            cb.setChecked(data.optBoolean(key,fallback));
            cb.setOnCheckedChangeListener((v,on)->put(data,key,on));
            body.addView(cb);
            return cb;
        }
        EditText field(String key,String name,boolean multi) {
            TextView label=note(name);
            EditText e=input(str(data,key,""),multi);
            e.setId(View.generateViewId());
            label.setLabelFor(e.getId());
            add(body,label,e);
            gap(body,4);
            return e;
        }
        EditText text(String key,String name,int limit,boolean multi) {
            EditText e=field(key,name,multi);
            reads.add(()->{
                String v=e.getText().toString();
                if(v.length()>limit)throw new IllegalArgumentException(name+"最多 "+limit+" 个字符。");
                put(data,key,v);
            });
            return e;
        }
        EditText number(String key,String name,double lo,double hi,boolean integer) {
            return number(key,name,lo,hi,integer,false);
        }
        EditText number(String key,String name,double lo,double hi,boolean integer,boolean optional) {
            LinearLayout row=line();
            TextView label=label(name,14,INK,false);
            EditText e=input(str(data,key,""),false);
            e.setId(View.generateViewId());
            label.setLabelFor(e.getId());
            e.setGravity(Gravity.CENTER);
            e.setInputType(InputType.TYPE_CLASS_NUMBER|(integer?0:InputType.TYPE_NUMBER_FLAG_DECIMAL)|
                    (lo<0?InputType.TYPE_NUMBER_FLAG_SIGNED:0));
            e.setMinimumHeight(dp(48));
            e.setHint(optional?"默认":num(lo)+"～"+num(hi));
            flex(row,label);
            gap(row,8);
            row.addView(e,new LinearLayout.LayoutParams(0,WRAP_CONTENT,.9f));
            pad(row,0,3);
            body.addView(row);
            reads.add(()->{
                String raw=e.getText().toString().trim();
                if(raw.isEmpty()&&optional){data.remove(key);return;}
                double value;
                try {value=Double.parseDouble(raw);}
                catch(NumberFormatException ex){value=Double.NaN;}
                if(!Double.isFinite(value)||value<lo||value>hi||(integer&&value!=Math.rint(value))){
                    e.requestFocus();
                    throw new IllegalArgumentException(name+"应为 "+num(lo)+" 至 "+num(hi)+(integer?" 的整数。":"。"));
                }
                if(integer)put(data,key,(long)value);else put(data,key,value);
            });
            return e;
        }
        void integer(String key,String name,int lo,int hi){number(key,name,lo,hi,true);}
        void talent(String key,String name,String image){
            EditText field=number(key,name,1,10,true);
            ((LinearLayout.LayoutParams)field.getLayoutParams()).weight=.46f;
            Art.prepend(Ui.this,(LinearLayout)field.getParent(),image,34);
        }
        TextView select(String key,String name,List<Choice> options){return select(key,name,options,null);}
        TextView select(String key,String name,List<Choice> options,Consumer<String> after){
            LinearLayout row=line();
            flex(row,label(name,14,INK,false));
            TextView value=button("",null);
            Runnable refresh=()->{
                String current=str(data,key,""),image="";
                int star=0;
                value.setText(chosen(options,current)+"  ›");
                for(Choice c:options)if(c.key.equals(current)){image=c.artKey;star=c.artStar;c.tint(value);break;}
                Art.beside(Ui.this,value,image,28,image.startsWith("t/"),star);
            };
            clickable(value,()->pick(name,options,str(data,key,""),k->{
                put(data,key,k);
                if(after!=null)after.accept(k);
                refresh.run();
            }));
            refresh.run();
            refreshes.add(refresh);
            row.addView(value,new LinearLayout.LayoutParams(0,WRAP_CONTENT,1.45f));
            pad(row,0,3);
            body.addView(row);
            return value;
        }
        void refresh(){for(Runnable r:refreshes)r.run();}
        JSONObject read(){for(Runnable r:reads)r.run();return data;}
        void save(String title,Consumer<JSONObject> done){
            sheet.submit(title,()->done.accept(cloneObj(read())));
            sheet.show();
        }
        void checked(String title,Function<JSONObject,JSONObject> next){
            checked(title,next,null);
        }
        void checked(String title,Function<JSONObject,JSONObject> next,Runnable after){
            sheet.pending(title,()->host.lab.checked(next.apply(cloneObj(read())),()->{
                sheet.close();
                if(after!=null)after.run();
            }));
            sheet.show();
        }
    }
}
