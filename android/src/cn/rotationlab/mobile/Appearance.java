package cn.rotationlab.mobile;

import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Canvas;
import android.graphics.ColorFilter;
import android.graphics.Paint;
import android.graphics.PixelFormat;
import android.graphics.Rect;
import android.graphics.drawable.Drawable;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.util.Arrays;
import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;

/** Local view preferences only. These never become part of a rotation or an imported profile. */
final class Appearance extends Panel {
    static final int LIST=0, GROUP=1, GRID=2, QUICK=3;
    static final String[] NAMES={"松烟朱印","青瓷花窗","枫红账簿"};
    static final String[] MODES={"逐步列表","按上场分组","头像顺序","经典快捷布局"};
    static final String[] SHORT={"列表","分组","头像","经典"};
    private static final String[] PAGES={"队伍配置","排轴","敌人设置","战斗复盘","工具"};
    private static final String[] HELP={"每行一步，拖右侧手柄排序","长按单招移动，拖手柄移动整段","按顺序排列，长按头像拖动","恢复原版页面和常驻动作快捷栏"};
    private static final String[] THEMES={"ink","celadon","maple"}, MODES_KEY={"list","group","avatars","classic"};
    private static final int[][] COLORS={
        // canvas, paper, text, secondary, divider, primary, selected, accent, swatch, dark background
        {0xfffaf9f3,0xfffffef9,0xff1d302e,0xff5e6965,0xffdfe2d9,0xff213e39,0xffe9eee8,0xffa63f2b,0xffad7849,0xff213e39},
        {0xfff3f8f5,0xfffdfffc,0xff183931,0xff526d64,0xffd4e4db,0xff0c6958,0xffdfefe7,0xff116d5b,0xff987745,0xff103f37},
        {0xfffff9f0,0xfffffdfa,0xff352b27,0xff746258,0xffeadfd0,0xffa43826,0xfff9eae0,0xffaa3b28,0xffb47c37,0xff602a22}
    };
    private final SharedPreferences prefs;
    int theme,layout;

    private static SharedPreferences prefs(Context c){return c.getSharedPreferences("appearance",Context.MODE_PRIVATE);}
    private static int index(String[] names,String value){
        int i=Arrays.asList(names).indexOf(value);
        return i<0?1:i;
    }
    static void loadPalette(MainActivity activity){
        setColors(index(THEMES,prefs(activity).getString("palette","")));
        systemBars(activity);
    }
    private static void systemBars(MainActivity host){
        // Android 15 draws the edge-to-edge app surface under the system bars.
        if(android.os.Build.VERSION.SDK_INT<35){
            host.getWindow().setStatusBarColor(BG);
            host.getWindow().setNavigationBarColor(BG);
        }
    }
    private static void setColors(int theme){
        int[] a=COLORS[theme];
        BG=a[0];PAPER=a[1];INK=a[2];HINT=a[3];BORDER=a[4];PRIMARY=a[5];MINT=a[6];ACCENT=a[7];DARK=a[9];
    }
    Appearance(Lab lab) {
        super(lab);
        prefs=prefs(host);
        theme=index(THEMES,prefs.getString("palette",""));
        layout=index(MODES_KEY,prefs.getString("layout",""));
    }
    void choose(int palette,int mode){
        if(palette<0||palette>=NAMES.length||mode<0||mode>=MODES.length)throw new IllegalArgumentException("请选择可用的主题与排法。");
        if(palette==theme&&mode==layout)return;
        boolean reshape=layout!=mode;
        Rotation r=lab.rotation;
        if(r.drag!=null)r.drag.abort();
        int anchor=reshape&&lab.page==1&&r.drag!=null?r.drag.firstVisible():-1;
        theme=palette;layout=mode;
        setColors(theme);systemBars(host);
        prefs.edit().putString("palette",THEMES[theme]).putString("layout",MODES_KEY[layout]).apply();
        if(reshape){
            Arrays.fill(r.zoneOffsets,0);
            lab.positions[1]=0;
        }
        lab.render(!(reshape&&lab.page==1));
        if(anchor>=0&&r.drag!=null)r.drag.reveal(anchor,1);
    }
    private int width(){return host.getResources().getConfiguration().screenWidthDp-(lab.stage==lab.root?0:73);}
    private boolean narrow(){return width()<360||host.getResources().getConfiguration().fontScale>1.17f;}

    static final class Mark extends Drawable {
        final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        final int stroke;
        final boolean vertical;
        boolean bottom;
        Mark(int color,int thickness,boolean vertical){
            stroke=Math.max(1,thickness);this.vertical=vertical;paint.setColor(color);
        }
        @Override public void draw(Canvas c){
            Rect b=getBounds();
            float len=Math.min(b.width()*.29f,stroke*8.5f);
            float y=bottom?b.bottom-stroke:b.top;
            if(vertical)c.drawRoundRect(b.left,b.centerY()-len,b.left+stroke,b.centerY()+len,stroke,stroke,paint);
            else c.drawRoundRect(b.exactCenterX()-len,y,b.exactCenterX()+len,y+stroke,stroke,stroke,paint);
        }
        @Override public int getOpacity(){return PixelFormat.TRANSLUCENT;}
        @Override public void setAlpha(int alpha){paint.setAlpha(alpha);}
        @Override public void setColorFilter(ColorFilter filter){paint.setColorFilter(filter);}
    }
    private LinearLayout tool(int shape,String name,boolean enabled,Runnable click){
        LinearLayout cell=line();cell.setGravity(Gravity.CENTER);
        cell.addView(new Glyph(host,shape,INK),size(dp(21),dp(21)));
        cell.setContentDescription(name);cell.setTooltipText(name);cell.setMinimumHeight(dp(48));
        clickable(cell,click);cell.setEnabled(enabled);cell.setAlpha(enabled?1f:.38f);
        return cell;
    }
    private TextView link(String text,Runnable click){
        TextView t=soft(text,click);pad(t,6,1);t.setMaxLines(1);sizeText(t,14);return t;
    }
    LinearLayout header(boolean full){
        LinearLayout bar=line();
        int margin=narrow()?12:18;
        bar.setPadding(dp(margin),0,dp(3),0);
        bar.setMinimumHeight(dp(landscape()?48:54));
        if(full)bar.addView(link("退出全屏",lab::toggleList));
        if(lab.page==1&&!full){
            LinearLayout title=line();title.setMinimumHeight(dp(48));
            String text=plan().optString("title","未命名方案");
            TextView value=label(text,narrow()?17:19,INK,true);
            value.setSingleLine();value.setEllipsize(TextUtils.TruncateAt.END);
            title.addView(value,new LinearLayout.LayoutParams(WRAP_CONTENT,WRAP_CONTENT,0));
            title.addView(new Glyph(host,Glyph.DOWN,INK),size(dp(20),dp(20)));
            title.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
                int max=Math.max(dp(20),r-l-dp(21));
                if(value.getMaxWidth()!=max)value.setMaxWidth(max);
            });
            clickable(title,lab.library::show);title.setContentDescription("方案库，当前方案 "+text);
            title.setTooltipText(text);flex(bar,title);
            if(width()>=305){
                LinearLayout time=line();
                time.setGravity(Gravity.CENTER);time.setMinimumWidth(dp(48));time.setMinimumHeight(dp(48));
                if(!narrow()){time.addView(new Glyph(host,Glyph.CLOCK,HINT),size(dp(16),dp(16)));gap(time,4);}
                String secs=plan().optString("duration")+" 秒";
                TextView num=label(secs,13,HINT,false);num.setSingleLine();num.setMaxWidth(dp(74));
                time.addView(num);time.setContentDescription("模拟设置，时长 "+secs);
                clickable(time,lab.rotation::settings);
                bar.addView(time);gap(bar,narrow()?1:7);
            }
        }else{
            TextView text=label(PAGES[lab.page],full?16:20,INK,true);
            text.setSingleLine();text.setEllipsize(TextUtils.TruncateAt.END);
            flex(bar,text);
        }
        if(lab.page==1){
            bar.addView(tool(Glyph.UNDO,"撤销",!lab.past.isEmpty(),()->lab.history(true)),size(dp(48),dp(48)));
            bar.addView(tool(Glyph.REDO,"重做",!lab.future.isEmpty(),()->lab.history(false)),size(dp(48),dp(48)));
        }else if(!full){
            bar.addView(link("查看排轴",()->lab.go(1)));
        }
        bar.addView(tool(Glyph.MORE,"更多操作",true,this::menu),size(dp(48),dp(48)));
        return bar;
    }
    void footer(LinearLayout stage,String secondary,Runnable left,String confirm,Runnable right){
        LinearLayout actions=line();
        pad(actions,narrow()?12:18,landscape()?2:9);
        if(left!=null){
            TextView button=action(secondary,PRIMARY,PAPER,left);
            button.setBackground(bg(PAPER,11,BORDER));
            button.setMinHeight(dp(landscape()?48:52));pad(button,3,3);
            actions.addView(button,new LinearLayout.LayoutParams(0,WRAP_CONTENT,1));
            gap(actions,10);
        }
        LinearLayout run=line();run.setGravity(Gravity.CENTER);run.setBackground(bg(PRIMARY,11,0));
        run.setMinimumHeight(dp(landscape()?48:52));pad(run,2,4);
        run.addView(new Glyph(host,Glyph.PLAY,PAPER),size(dp(17),dp(17)));gap(run,5);
        run.addView(label(confirm,16,PAPER,true));run.setContentDescription(confirm);
        clickable(run,right);
        actions.addView(run,new LinearLayout.LayoutParams(0,WRAP_CONTENT,width()<360?1.3f:1.55f));
        stage.addView(actions);
    }
    void menu(){
        Sheet menu=new Sheet(lab.page==1?"排轴操作":PAGES[lab.page]);
        menu.option("外观与排法",NAMES[theme]+" · "+MODES[layout],this::show);
        if(lab.page!=3)menu.option(lab.fullList()?"退出全屏":"全屏","显示或隐藏主导航",lab::toggleList);
        if(lab.page==1){
            Rotation r=lab.rotation;
            menu.option(r.batch?"退出多选":"多选动作","一起移动、复制或删除",r::toggleBatch);
            menu.option("模拟设置",plan().optString("duration")+" 秒 · "+plan().optInt("cycles")+" 轮 · "+plan().optInt("iterations")+" 次",r::settings);
            menu.option("交互输入",lab.track()?"已启用 · 走位和瞄准":"走位、施法方向与请求帧",r.track::show);
            menu.option("逐步试演","停在下一次命中或事件",()->new LiveTrial(lab).show());
        menu.option("分析当前排轴","DPS 对照、组合试排、按键容错与走位复核",()->new RotationAdvice(lab).show());
            menu.option("排轴脚本",plan().optBoolean("custom")?"已启用":"使用引擎动作语法",r::script);
            menu.option("导出按键宏","雷蛇 Synapse 4 和按键时序表",r::exportKeys);
            menu.option("更多","连段、等待空档和清空动作",r::more);
        }else{
            if(!lab.past.isEmpty())menu.option("撤销","撤销对方案的上一次更改",()->lab.history(true));
            if(!lab.future.isEmpty())menu.option("重做","恢复刚撤销的方案更改",()->lab.history(false));
            menu.option("方案库",plan().optString("title","打开方案"),lab.library::show);
            menu.option("模拟设置","时长、循环、随机种子",lab.rotation::settings);
            menu.option("开始模拟","计算当前方案",lab::simulate);
        }
        menu.option("安卓触控指南","查看操作与功能说明",()->new Guide(lab).show());
        menu.show();
    }
    private final class Swatch extends View {
        final int[] c;
        final Paint dot=new Paint(Paint.ANTI_ALIAS_FLAG);
        Swatch(int id){super(Appearance.this.host);c=COLORS[id];setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);}
        @Override protected void onDraw(Canvas canvas){
            float mid=getWidth()/2f,cy=getHeight()/2f;
            int[] inks={c[9],c[7],c[8]};
            for(int n=0;n<3;n++){
                dot.setColor(inks[n]);canvas.drawCircle(mid+(n-1)*dp(17),cy,dp(8),dot);
            }
        }
    }
    void show(){
        Sheet s=new Sheet("排轴视图");
        final int[] draft={theme,layout};
        LinearLayout[] modes=new LinearLayout[4],swatches=new LinearLayout[3];
        Runnable preview=()->{
            for(int i=0;i<4;i++){
                boolean on=i==draft[1];
                LinearLayout v=modes[i];
                v.setSelected(on);
                v.setBackground(on?bg(MINT,10,0):null);
                v.getChildAt(v.getChildCount()-1).setVisibility(on?View.VISIBLE:View.INVISIBLE);
            }
            for(int i=0;i<3;i++){
                int[] c=COLORS[i];boolean on=i==draft[0];
                LinearLayout cell=swatches[i];
                cell.setSelected(on);
                android.graphics.drawable.GradientDrawable d=bg(c[0],9,on?c[7]:BORDER);
                if(on)d.setStroke(dp(2),c[7]);
                cell.setBackground(d);
                cell.setContentDescription(NAMES[i]+(on?"，已选":""));
            }
        };
        for(int i=0;i<modes.length;i++){
            final int index=i;
            LinearLayout choice=line(),captions=col();
            pad(choice,narrow()?6:12,7);choice.setMinimumHeight(dp(i==QUICK?56:65));
            choice.addView(new Glyph(host,i==QUICK?Glyph.SETTINGS:i,PRIMARY),size(dp(22),dp(22)));gap(choice,12);
            captions.addView(label(MODES[i],16,INK,true));
            captions.addView(label(HELP[i],13,HINT,false));flex(choice,captions);
            choice.addView(new Glyph(host,Glyph.CHECK,PRIMARY),size(dp(21),dp(21)));
            choice.setContentDescription(MODES[i]+"，"+HELP[i]);
            clickable(choice,()->{draft[1]=index;preview.run();});
            modes[i]=choice;
            if(i!=QUICK)s.body.addView(choice);
        }
        gap(s.body,14);s.body.addView(label("界面主题",15,INK,true));gap(s.body,11);
        LinearLayout row=line();row.setBaselineAligned(false);
        for(int i=0;i<swatches.length;i++){
            final int index=i;
            int[] c=COLORS[i];LinearLayout option=col();option.setGravity(Gravity.CENTER);
            pad(option,1,10);
            option.addView(new Swatch(i),size(MATCH_PARENT,dp(30)));gap(option,4);
            TextView title=label(NAMES[i],narrow()?13:14,c[2],true);
            title.setGravity(Gravity.CENTER);option.addView(title);
            clickable(option,()->{draft[0]=index;preview.run();});
            swatches[i]=option;
            if(i>0)gap(row,7);
            flex(row,option);
        }
        add(s.body,row,space(14));divider(s.body);gap(s.body,4);s.body.addView(modes[QUICK]);
        preview.run();
        s.submit("完成",()->choose(draft[0],draft[1]));
        s.show();
    }
}
