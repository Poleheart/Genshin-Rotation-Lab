package cn.rotationlab.mobile;

import android.content.res.Configuration;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.graphics.drawable.InsetDrawable;
import android.text.TextUtils;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.EditText;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONObject;

import java.math.BigDecimal;

import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** Native enemy controls. The same plan and advanced editors back both appearances. */
final class EnemyOverview extends Panel {
    private static final String[] TYPES={"pyro","hydro","electro","cryo","anemo","geo","dendro","physical"};
    private final Environment enemy;
    private final int theme;
    private final boolean compact;

    EnemyOverview(Environment enemy){
        super(enemy.lab);
        this.enemy=enemy;
        theme=lab.appearance.theme;
        compact=host.getResources().getConfiguration().screenHeightDp<800;
    }

    void show(LinearLayout page){
        Configuration screen=host.getResources().getConfiguration();
        int width=screen.screenWidthDp-(screen.screenWidthDp<360?24:36)-(lab.stage==lab.root?0:73);
        target(page);
        if(enemy.monster()||enemy.blueprint())mechanism(page);
        LinearLayout options=page,details=page;
        if(width>=600&&screen.orientation==Configuration.ORIENTATION_LANDSCAPE){
            LinearLayout columns=line();
            columns.setGravity(Gravity.TOP);
            options=col();
            details=col();
            columns.addView(options,new LinearLayout.LayoutParams(0,WRAP_CONTENT,.54f));
            gap(columns,20);
            columns.addView(details,new LinearLayout.LayoutParams(0,WRAP_CONTENT,.46f));
            page.addView(columns);
            width=Math.round((width-20)*.46f);
        }
        for(Field field:Field.values())control(options,field);
        if(plan().has("dummyLayout")||lab.track()&&o(plan(),"interactive").has("placement"))
            options.addView(item("独立摆位","单独设置的位置和半径优先于默认值","编辑",enemy::layout));
        resistances(details,width);
        gap(details,compact?4:10);
        details.addView(item("更多设置","摆位、行为、环境受击与蓝图","",this::more));
    }

    private void target(LinearLayout page){
        LinearLayout row=line(),identity=line();
        row.setMinimumHeight(dp(compact?54:61));
        pad(row,5,0);
        String name=enemy.monster()||enemy.blueprint()?lab.target():"木桩";
        String count=BossPreset.duck(o(plan(),"monster"))?"1 + 5":plan().optInt("targets")==1?"单目标":"多目标";
        row.addView(new NavigationIcon(host,2,ACCENT),size(dp(24),dp(24)));
        gap(row,12);
        TextView title=label(name,20,INK,true);
        title.setMaxLines(2);
        title.setEllipsize(TextUtils.TruncateAt.END);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        identity.addView(title,size(WRAP_CONTENT,WRAP_CONTENT));
        gap(identity,9);
        identity.addView(new Glyph(host,Glyph.DOWN,HINT),size(dp(17),dp(17)));
        identity.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            int max=Math.max(dp(20),r-l-dp(27));
            if(title.getMaxWidth()!=max)title.setMaxWidth(max);
        });
        flex(row,identity);
        gap(row,4);
        row.addView(label(count,15,HINT,false));
        row.setContentDescription("更换敌人，当前"+name+"，"+count);
        row.setTooltipText("更换敌人 · "+name);
        clickable(row,enemy::choose);
        page.addView(row);
        divider(page);
    }

    private void mechanism(LinearLayout page){
        if(enemy.monster()){
            JSONObject m=BossPreset.monster(plan()),preset=enemy.preset();
            LinearLayout info=col();
            pad(info,6,9);
            info.addView(label(BossPreset.difficulty(preset,m),15,ACCENT,true));
            info.addView(note(BossPreset.rule(preset,m)));
            String hp=BossPreset.hp(m);
            if(!BossPreset.duck(m)&&!BossPreset.anchor(m))hp+=" · 机制阈值 "+num(m.optDouble("gate"));
            info.addView(item("机制与生命",hp,"调整",enemy::mechanics));
            int id=m.optInt("id",-1);
            if(enemy.hasEncounter(id))
                info.addView(button("切换为独立多目标遭遇",()->enemy.encounter(id)));
            page.addView(info);
        }else{
            JSONObject p=enemy.program();
            String summary=enemy.scene()?"每个成员独立结算生命、护盾和位置。":
                    "生命上限 "+rounded(p.optDouble("hp"))+" · "+a(p,"events").length()+" 项事件";
            page.addView(item("阶段与行动蓝图",summary,"查看",enemy::blueprintMenu));
        }
        divider(page);
    }

    private enum Field {
        LEVEL("enemy","敌人等级"," 级",1,200,1,true),
        COUNT("targets","目标数量"," 个",1,5,1,true),
        DISTANCE("distance","初始距离"," 米",0,20,.1,false),
        RADIUS("radius","目标半径"," 米",.1,10,.1,false),
        RES("res","基础抗性","%",-200,500,1,false);

        final String key,label,unit;
        final double lo,hi,step;
        final boolean integer;

        Field(String key,String label,String unit,double lo,double hi,double step,boolean integer){
            this.key=key;this.label=label;this.unit=unit;
            this.lo=lo;this.hi=hi;this.step=step;this.integer=integer;
        }
    }

    private void control(LinearLayout parent,Field field){
        double value=field==Field.COUNT?BossPreset.count(plan()):plan().optDouble(field.key);
        boolean fixed=field==Field.COUNT&&(enemy.monster()||enemy.scene());
        LinearLayout row=line(),controls=line();
        row.setMinimumHeight(dp(landscape()?52:compact?59:71));
        row.setPadding(dp(8),0,dp(3),0);
        TextView name=label(field.label,17,INK,false);
        name.setMinHeight(dp(48));
        row.addView(name,new LinearLayout.LayoutParams(0,WRAP_CONTENT,.42f));
        TextView amount=metric(value,field.unit,18,INK,true);
        amount.setMinHeight(dp(48));
        if(fixed){
            flex(controls,amount);
            controls.addView(label("固定",14,HINT,false));
            controls.setContentDescription("目标数量由敌人设定，固定为 "+num(value)+" 个");
        }else{
            Runnable open=()->number(field);
            clickable(name,open);
            name.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            amount.setContentDescription("编辑"+field.label+"，当前 "+decimal(value)+field.unit);
            clickable(amount,open);
            controls.addView(step(field,-1,value>field.lo),size(dp(48),dp(48)));
            flex(controls,amount);
            controls.addView(step(field,1,value<field.hi),size(dp(48),dp(48)));
        }
        row.addView(controls,new LinearLayout.LayoutParams(0,WRAP_CONTENT,.58f));
        parent.addView(row);
        divider(parent);
    }

    private View step(Field field,int direction,boolean enabled){
        View button=symbol(direction>0?Sign.PLUS:Sign.MINUS,PRIMARY);
        if(theme!=0)button.setBackground(new InsetDrawable(bg(MINT,theme==1?16:2,0),dp(8)));
        String action=(direction>0?"增加":"减少")+field.label;
        button.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_YES);
        button.setContentDescription(action);
        button.setTooltipText(action+" "+num(field.step)+field.unit);
        // Bounded steps need no modal engine round trip. A full redraw keeps the
        // count, inherited resistances and undo history in sync after each tap.
        clickable(button,()->{
            double old=plan().optDouble(field.key);
            double next=BigDecimal.valueOf(old).add(BigDecimal.valueOf(direction*field.step)).doubleValue();
            next=Math.max(field.lo,Math.min(field.hi,next));
            if(next!=old)lab.apply(changed(field,next));
        });
        button.setEnabled(enabled);
        if(!enabled)button.setAlpha(.45f);
        return button;
    }

    private JSONObject changed(Field field,double value){
        JSONObject next=cloneObj(plan());
        if(field.integer)put(next,field.key,(int)value);else put(next,field.key,value);
        if(field==Field.COUNT)enemy.alignTargets(next);
        return next;
    }

    private static String decimal(double value){
        if(!Double.isFinite(value))return "";
        return BigDecimal.valueOf(value).stripTrailingZeros().toPlainString();
    }

    private TextView metric(double value,String unit,int sp,int color,boolean bold){
        String exact=decimal(value);
        TextView text=label((!exact.isEmpty()&&exact.length()<=8?exact:num(value))+unit,sp,color,bold);
        text.setGravity(Gravity.CENTER);
        text.setMaxLines(1);
        if(bold)text.setTypeface(Typeface.DEFAULT_BOLD);
        text.setAutoSizeTextTypeUniformWithConfiguration(dp(9),Math.max(dp(10),Math.round(text.getTextSize())),1,TypedValue.COMPLEX_UNIT_PX);
        return text;
    }

    private void number(Field field){
        Form f=new Form(field.label,obj("value",decimal(plan().optDouble(field.key))));
        f.number("value",field.label+field.unit,field.lo,field.hi,field.integer);
        f.hint("范围 "+num(field.lo)+" 至 "+num(field.hi)+field.unit+(field.integer?"，仅限整数。":"。"));
        if(field==Field.RES)f.hint("单独设置的抗性不随基础抗性变化。");
        f.checked("应用",v->changed(field,v.optDouble("value")));
    }

    private void resistances(LinearLayout parent,int width){
        LinearLayout heading=line();
        heading.setMinimumHeight(dp(compact?48:56));
        heading.setPadding(0,dp(6),0,0);
        heading.addView(symbol(Sign.SECTION,ACCENT),size(dp(18),dp(18)));
        gap(heading,7);
        TextView captionTitle=title("初始抗性");
        sizeText(captionTitle,17);
        captionTitle.setTypeface(Typeface.DEFAULT_BOLD);
        flex(heading,captionTitle);
        clickable(heading,enemy::targets);
        heading.setContentDescription("初始抗性，编辑全部目标与抗性");
        parent.addView(heading);
        int columns=width/4>=30+30*host.getResources().getConfiguration().fontScale?4:2;
        LinearLayout row=null;
        for(int i=0;i<TYPES.length;i++){
            if(i%columns==0){row=line();parent.addView(row);}
            String key=TYPES[i],name=lab.element(key);
            JSONObject overrides=o(plan(),"overrides");
            boolean custom=overrides.has(key);
            double value=overrides.optDouble(key,plan().optDouble("res"));
            LinearLayout cell=col(),caption=line();
            cell.setGravity(Gravity.CENTER);
            cell.setMinimumHeight(dp(compact?64:76));
            if(key.equals("physical"))caption.addView(symbol(Sign.SWORD,HINT),size(dp(20),dp(20)));
            else{
                ImageView icon=new ImageView(host);
                icon.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                caption.addView(icon,size(dp(23),dp(23)));
                Art.element(icon,key);
            }
            gap(caption,4);
            caption.addView(label(name,15,INK,false));
            cell.addView(caption,size(WRAP_CONTENT,WRAP_CONTENT));
            gap(cell,3);
            TextView result=metric(value,"%",15,custom?ACCENT:HINT,custom);
            cell.addView(result,size(MATCH_PARENT,WRAP_CONTENT));
            cell.setContentDescription(name+"抗性 "+decimal(value)+"%，"+(custom?"单独设置":"沿用基础抗性"));
            clickable(cell,()->resistance(key,name));
            flex(row,cell);
        }
    }

    private void resistance(String key,String name){
        JSONObject overrides=o(plan(),"overrides");
        String current=overrides.has(key)?decimal(overrides.optDouble(key)):"";
        Form f=new Form(name+"抗性",obj("value",current));
        EditText input=f.number("value",name+"抗性 %",-200,500,false,true);
        String base=decimal(plan().optDouble("res"))+"%";
        input.setHint(base);
        f.hint("范围 -200% 至 500%。留空时沿用基础抗性 "+base+"。");
        flex(f.sheet.footer,soft("沿用基础",()->input.setText("")));
        f.checked("应用",v->{
            JSONObject next=cloneObj(plan()),values=o(next,"overrides");
            put(values,key,v.opt("value"));
            put(next,"overrides",values);
            return next;
        });
    }

    private void more(){
        Sheet s=new Sheet("更多设置");
        if(!enemy.monster()&&!enemy.blueprint()){
            s.option("布置木桩","单独设置每个目标的位置与半径",enemy::layout);
            s.option("元素附着","起始元素量与常驻附着",enemy::auras);
        }else if(lab.track())s.option("布置目标","单独设置每个目标的位置与半径",enemy::layout);
        s.option("目标与抗性","等级、距离、半径、冻结、石化、牵引",enemy::targets);
        s.option("环境受击",plan().optInt("hurt")==0?"已关闭":"每次伤害 "+plan().optInt("hurt"),enemy::environmentHurt);
        s.body.addView(title("敌人行为"));
        LinearLayout modes=line();
        for(int i=0;i<Environment.MODES.length;i++){
            int index=i;
            if(i>0)gap(modes,5);
            flex(modes,tab(Environment.LABELS[i],enemy.mode()==i,()->{s.close();enemy.mode(index);}));
        }
        s.body.addView(modes);
        s.body.addView(note(Environment.HELP[enemy.mode()]));
        s.option("判定设置","敌方攻击基数 "+num(enemy.behavior().optDouble("damage",2200))+" · 闪避与无敌帧",enemy::behaviorForm);
        String graph=o(o(enemy.behavior(),"graph"),"program").optString("name","查看敌人出招、范围和时刻");
        s.option("招式与行动方案",graph,enemy::profiles);
        s.option("敌人蓝图","导入、导出或使用演练守卫",enemy::blueprintMenu);
        if(lab.track())s.option("交互排轴","移动、冲刺、朝向与锁定",lab.rotation.track::show);
        s.show();
    }

    private enum Sign { MINUS, PLUS, SECTION, SWORD }

    private View symbol(Sign glyph,int color){
        return new View(host){
            final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
            {
                setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
                pen.setColor(color);
                pen.setStyle(Paint.Style.STROKE);
                pen.setStrokeCap(Paint.Cap.ROUND);
                pen.setStrokeJoin(Paint.Join.ROUND);
                pen.setStrokeWidth(1.7f);
            }
            @Override protected void onDraw(Canvas c){
                if(glyph==Sign.MINUS||glyph==Sign.PLUS){
                    c.translate(getWidth()/2f,getHeight()/2f);
                    float density=getResources().getDisplayMetrics().density;
                    c.scale(density,density);
                    c.drawLine(-7,0,7,0,pen);
                    if(glyph==Sign.PLUS)c.drawLine(0,-7,0,7,pen);
                    return;
                }
                c.scale(getWidth()/24f,getHeight()/24f);
                switch(glyph){
                    case SWORD:
                        c.drawLine(6,15,16,5,pen);c.drawLine(16,5,22,3,pen);c.drawLine(22,3,20,9,pen);
                        c.drawLine(20,9,10,19,pen);c.drawLine(4,13,12,21,pen);
                        c.drawLine(8,17,3,22,pen);c.drawLine(12,13,18,7,pen);break;
                    case SECTION:
                        if(theme==0){
                            c.drawRoundRect(5,5,19,19,1,1,pen);c.drawRect(10,10,14,14,pen);
                        }else if(theme==1){
                            c.drawArc(4,3,20,19,180,180,false,pen);
                            c.drawLine(4,11,4,19,pen);c.drawLine(20,11,20,19,pen);
                            c.drawLine(4,19,20,19,pen);c.drawLine(12,10,12,19,pen);
                        }else{
                            c.drawLine(8,4,8,20,pen);c.drawLine(15,4,15,20,pen);
                        }
                        break;
                }
            }
        };
    }
}
