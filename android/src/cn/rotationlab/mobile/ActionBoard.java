package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONObject;
import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** Three projections of the same step array. A visit ends at a change of actor or zone. */
final class ActionBoard extends Panel {
    final Rotation rotation;
    final Appearance appearance;
    ActionBoard(Rotation parent){super(parent.lab);rotation=parent;appearance=lab.appearance;}
    private boolean small(){
        android.content.res.Configuration c=host.getResources().getConfiguration();
        return c.screenWidthDp-(lab.stage==lab.root?0:73)<365||c.fontScale>1.12f;
    }
    static String num(int n){return n<10?"0"+n:Integer.toString(n);}
    private int ink(int who){return Elements.ink(lab.actorElement(actor(who)));}
    static int wash(int color){return 0x19000000|(color&0x00ffffff);}
    TextView text(String value,int sp,int ink,boolean bold){
        TextView t=label(value,sp,ink,bold);
        t.setIncludeFontPadding(false);t.setMaxLines(1);
        t.setEllipsize(TextUtils.TruncateAt.END);t.setGravity(Gravity.CENTER);
        return t;
    }
    ImageView portrait(int who,int diameter,boolean rim){
        int color=ink(who);
        CharacterCard.LetterImage image=new CharacterCard.LetterImage(this,false);
        image.setScaleType(ImageView.ScaleType.CENTER_CROP);
        image.setBackground(bg(0xff000000|blend(color,BG,actor(who).has("avatar")?90:19),diameter,rim?color:0));
        image.letter(name(who));image.setClipToOutline(true);
        image.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        if(!actor(who).has("avatar"))Art.portrait(image,actor(who).optString("id"),dp(diameter));
        return image;
    }
    private static int blend(int a,int b,int weight){
        int result=0;
        for(int shift=0;shift<24;shift+=8){
            int v=(((a>>>shift)&255)*weight+((b>>>shift)&255)*(100-weight))/100;
            result|=v<<shift;
        }
        return result;
    }
    static String general(Lab lab,String key){
        String n=str(o(lab.catalog,"actions").optJSONArray(key),1);
        return n.isEmpty()?key:n;
    }
    static String shortKey(Lab lab,String key){
        String n=lab.shortAction(key);
        return n.isEmpty()?key:n;
    }
    private String keyLabel(JSONObject step,boolean grid){
        String key=step.optString("key");
        int times=step.optInt("times",1);
        String code=shortKey(lab,key);
        if(grid&&"charge".equals(key))code="重击";
        if(Rotation.length(key))return ("wait".equals(key)?"T":"回")+times+"f";
        return times==1?code:code+"×"+times;
    }
    String description(int i,JSONObject s){
        int who=s.optInt("who");String key=s.optString("key");
        String tip=lab.actionName(actor(who),key);
        if(tip.isEmpty())tip=general(lab,key);
        String extra=parameters(s);
        return "第 "+(i+1)+" 步，"+name(who)+"，"+tip+"，"+s.optInt("times",1)+(Rotation.length(key)?" 帧":" 次")+(extra.isEmpty()?"":"，"+extra);
    }
    private String parameters(JSONObject s){
        String extra=s.optString("params","");
        if(lab.track()&&s.optInt("at")>0)extra="F"+s.optInt("at")+"  "+extra;
        return extra.trim();
    }
    private void edit(int index){new ActionEditor(rotation,index).show();}
    void addStep(){edit(-1);}
    private void alt(LinearLayout row,int i){row.setOnLongClickListener(v->{rotation.selectStep(i);return true;});}
    void show(LinearLayout page){
        int mode=appearance.layout;
        LinearLayout nav=line();nav.setMinimumHeight(dp(50));
        pad(nav,small()?6:12,0);nav.setBaselineAligned(false);
        TextView activeTab=null;
        for(int z=0;z<3;z++){
            final int target=z;
            if(z>0)gap(nav,2);
            boolean on=rotation.zone==z;
            TextView t=action(Lab.ZONES[z]+" "+rotation.count(z),on?ACCENT:HINT,0,()->rotation.switchZone(target));
            pad(t,0,1);sizeText(t,small()?13:14);
            if(!on)t.setTypeface(Typeface.DEFAULT);
            t.setSelected(on);
            if(on){
                Appearance.Mark mark=new Appearance.Mark(ACCENT,dp(3),false);
                mark.bottom=true;t.setBackground(mark);
                activeTab=t;
            }
            flex(nav,t);
        }
        View split=new View(host);split.setBackgroundColor(BORDER);
        nav.addView(split,size(Math.max(1,dp(1)),dp(20)));
        LinearLayout pick=line();pick.setMinimumHeight(dp(48));pick.setGravity(Gravity.CENTER);
        pick.addView(new Glyph(host,mode,INK),size(dp(17),dp(17)));gap(pick,5);
        pick.addView(text(Appearance.SHORT[mode],14,INK,true));
        pick.addView(new Glyph(host,Glyph.DOWN,INK),size(dp(17),dp(17)));
        pick.setContentDescription("排轴视图，"+Appearance.MODES[mode]+"，"+Appearance.NAMES[appearance.theme]);
        clickable(pick,appearance::show);nav.addView(pick,size(dp(small()?84:98),WRAP_CONTENT));
        lab.stage.addView(nav,lab.stage.indexOfChild(lab.scroll));
        View rule=new View(host);rule.setBackgroundColor(BORDER);
        lab.stage.addView(rule,lab.stage.indexOfChild(lab.scroll),size(MATCH_PARENT,Math.max(1,dp(1))));
        if(plan().optBoolean("custom")){
            LinearLayout custom=col();pad(custom,15,10);
            add(custom,warn("排轴脚本已启用。下方动作保留，暂不参与模拟。"),fixed(plan().optString("script")),button("编辑脚本",rotation::script));
            page.addView(custom);
        }
        int first=Rotation.endOf(steps(),rotation.zone-1),end=Rotation.endOf(steps(),rotation.zone);
        if(mode==Appearance.LIST&&first<end){page.addView(captions());divider(page);}
        LinearLayout box=col();
        box.setBaselineAligned(false);page.addView(box,size(MATCH_PARENT,WRAP_CONTENT));
        ActionDrag drag=new ActionDrag(rotation,nav,box,null,activeTab);
        rotation.drag=drag;
        if(first==end){
            LinearLayout blank=col();blank.setGravity(Gravity.CENTER);pad(blank,16,landscape()?10:42);
            String part=Lab.ZONES[rotation.zone];
            add(blank,title(part+"还没有动作"),note("点「添加动作」开始，或从其他分区拖入。"));
            box.addView(blank);
            return;
        }
        if(mode==Appearance.LIST){
            for(int i=first;i<end;i++){
                if(i>first)divider(box);
                LinearLayout row=listRow(i,at(steps(),i));drag.bind(i,row);box.addView(row);
            }
        }else if(mode==Appearance.GROUP){
            int i=first;
            while(i<end){
                if(i>first)divider(box);
                int who=at(steps(),i).optInt("who"),j=i+1;
                while(j<end&&at(steps(),j).optInt("who")==who)j++;
                box.addView(visit(drag,who,i,j));i=j;
            }
        }else{
            if(!small()&&!landscape())gap(page,12);
            Wrap grid=new Wrap(true);
            for(int i=first;i<end;i++){
                LinearLayout cell=tile(i,at(steps(),i));
                drag.bindChip(i,cell);grid.addView(cell);
            }
            if(steps().length()<300)grid.addView(plusTile());
            LinearLayout.LayoutParams gridSize=size(MATCH_PARENT,WRAP_CONTENT);
            if(!small())gridSize.setMargins(dp(10),0,dp(10),0);
            box.addView(grid,gridSize);
            TextView hint=text("点按编辑动作，长按头像拖动排序",13,HINT,false);
            pad(hint,2,16);box.addView(hint);
        }
    }
    private int inset(){return small()?6:11;}
    private int orderWidth(){return small()?26:32;}
    private int headWidth(){return small()?29:35;}
    private int actionWidth(){return small()?100:121;}
    private int codeWidth(){return small()?49:56;}
    private LinearLayout captions(){
        LinearLayout r=line();r.setMinimumHeight(dp(35));r.setPadding(dp(inset()),0,0,0);
        r.addView(text("序号",12,HINT,false),size(dp(orderWidth()),WRAP_CONTENT));
        TextView role=text("角色",12,HINT,false);flex(r,role);
        r.addView(text("动作",12,HINT,false),size(dp(actionWidth()),WRAP_CONTENT));
        r.addView(text("按键",12,HINT,false),size(dp(codeWidth()),WRAP_CONTENT));
        r.addView(text("排序",12,HINT,false),size(dp(48),WRAP_CONTENT));
        return r;
    }
    View skill(int who,String key,int diameter){
        String img=Art.skill(actor(who),key);
        if(img.isEmpty()){
            TextView v=text(shortKey(lab,key),diameter<26?10:12,PAPER,true);v.setBackground(bg(ink(who),diameter,0));return v;
        }
        CharacterCard.LetterImage v=new CharacterCard.LetterImage(this,false);
        v.letter(shortKey(lab,key));v.setScaleType(ImageView.ScaleType.FIT_CENTER);
        v.setBackground(bg(ink(who),diameter,0));pad(v,diameter/8,diameter/8);
        Art.actionIcon(v,img,dp(diameter));
        return v;
    }
    LinearLayout listRow(int i,JSONObject step){
        int who=step.optInt("who");String key=step.optString("key");
        int icon=small()?23:27,gap=small()?3:6;
        LinearLayout row=line();
        row.setMinimumHeight(dp(53));row.setPadding(dp(inset()),dp(2),0,dp(2));
        row.addView(text(num(i+1),13,HINT,false),size(dp(orderWidth()),WRAP_CONTENT));
        gap(row,gap);row.addView(portrait(who,headWidth(),false),size(dp(headWidth()),dp(headWidth())));gap(row,gap);
        TextView actor=text(name(who),small()?13:14,ink(who),true);
        actor.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);actor.setMaxLines(2);
        actor.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_BALANCED);
        flex(row,actor);
        LinearLayout act=line();act.addView(skill(who,key,icon),size(dp(icon),dp(icon)));gap(act,gap);
        LinearLayout details=col();
        TextView label=text(general(lab,key),small()?13:14,INK,false);
        label.setMaxLines(2);label.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        details.addView(label);
        String more=parameters(step);
        if(!more.isEmpty()){
            TextView p=text(more,11,HINT,false);p.setGravity(Gravity.START);details.addView(p);
        }
        flex(act,details);row.addView(act,size(dp(actionWidth()),WRAP_CONTENT));
        String title=keyLabel(step,false);
        TextView keyButton=action(title,INK,0,()->new StepAmount(rotation,i).show());
        pad(keyButton,0,0);sizeText(keyButton,title.length()>4?11:14);
        keyButton.setMaxLines(2);
        keyButton.setContentDescription("修改第 "+(i+1)+" 步"+(Rotation.length(key)?"帧数":"次数")+"，当前 "+step.optInt("times",1));
        row.addView(keyButton,size(dp(codeWidth()),WRAP_CONTENT));
        row.setContentDescription(description(i,step));
        clickable(row,()->edit(i));alt(row,i);
        return row;
    }
    private LinearLayout visit(ActionDrag drag,int who,int first,int end){
        LinearLayout row=line();
        int h=small()?29:34;
        row.setPadding(dp(small()?8:14),dp(5),0,dp(5));
        row.setMinimumHeight(dp(!small()&&host.getResources().getConfiguration().screenHeightDp>=785?71:63));row.setMotionEventSplittingEnabled(false);
        LinearLayout person=line();
        person.addView(portrait(who,h,false),size(dp(h),dp(h)));gap(person,small()?4:7);
        LinearLayout left=col();
        TextView name=text(name(who),small()?12:13,ink(who),true);
        name.setGravity(Gravity.START);name.setMaxLines(2);
        name.setBreakStrategy(android.text.Layout.BREAK_STRATEGY_BALANCED);
        String range=num(first+1)+(first+1==end?"":" – "+num(end));
        TextView span=text(range,range.length()>7?10:11,HINT,false);span.setGravity(Gravity.START);
        add(left,name,space(2),span);flex(person,left);
        person.setMinimumHeight(dp(48));
        person.setContentDescription(name(who)+"，第 "+range+" 步，打开第一招");
        clickable(person,()->edit(first));
        person.setOnLongClickListener(v->{rotation.selectVisit(first,end);return true;});
        row.addView(person,size(dp(small()?92:108),WRAP_CONTENT));
        Wrap actions=new Wrap(false);
        for(int i=first;i<end;i++){
            final int index=i;JSONObject s=at(steps(),i);
            LinearLayout cell=col();cell.setGravity(Gravity.CENTER);
            String title=keyLabel(s,false);
            TextView label=text(title,15,ink(who),true);
            label.setAutoSizeTextTypeUniformWithConfiguration(9,15,1,android.util.TypedValue.COMPLEX_UNIT_SP);
            label.setBackground(bg(wash(ink(who)),9,0));
            if(!parameters(s).isEmpty())label.setBackground(bg(wash(ink(who)),9,ink(who)));
            pad(label,2,1);pad(cell,2,3);
            cell.addView(label,size(MATCH_PARENT,MATCH_PARENT));
            cell.setContentDescription(description(i,s)+"，长按拖动");
            clickable(cell,()->edit(index));
            drag.bindChip(index,cell);actions.addView(cell);
        }
        flex(row,actions);drag.groupGrip(row,first,end-1);
        return row;
    }
    private LinearLayout tile(int i,JSONObject s){
        int who=s.optInt("who");
        int side=small()?43:52;
        LinearLayout cell=col();cell.setGravity(Gravity.CENTER);
        FrameLayout frame=new FrameLayout(host);
        frame.addView(portrait(who,side,true),new FrameLayout.LayoutParams(dp(side),dp(side),Gravity.CENTER));
        TextView badge=text(""+(i+1),i>=99?9:10,PAPER,true);
        badge.setBackground(bg(!parameters(s).isEmpty()?ACCENT:INK,16,0));
        badge.setAutoSizeTextTypeUniformWithConfiguration(8,11,1,android.util.TypedValue.COMPLEX_UNIT_SP);
        frame.addView(badge,new FrameLayout.LayoutParams(dp(i>=99?22:18),dp(18),Gravity.LEFT|Gravity.TOP));
        cell.addView(frame,size(dp(side+10),dp(side+7)));
        TextView label=text(keyLabel(s,true),14,INK,true);
        label.setAutoSizeTextTypeUniformWithConfiguration(10,14,1,android.util.TypedValue.COMPLEX_UNIT_SP);
        cell.addView(label,size(MATCH_PARENT,dp(24)));
        cell.setContentDescription(description(i,s)+"，长按拖动");clickable(cell,()->edit(i));
        return cell;
    }
    private LinearLayout plusTile(){
        LinearLayout cell=col();cell.setGravity(Gravity.CENTER);
        int side=small()?43:52;
        Glyph plus=new Glyph(host,Glyph.PLUS,PRIMARY);pad(plus,10,10);plus.setBackground(bg(PAPER,side,BORDER));
        cell.addView(plus,size(dp(side),dp(side)));gap(cell,3);
        cell.addView(text("添加",14,PRIMARY,true),size(MATCH_PARENT,dp(24)));
        clickable(cell,this::addStep);cell.setContentDescription("添加动作到区尾");
        return cell;
    }
    /** Keep the tap rectangles continuous. Only the tinted inner chip has a visible gap. */
    private final class Wrap extends ViewGroup {
        final boolean avatars;
        final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        int columns,height;
        Wrap(boolean tiles){
            super(ActionBoard.this.host);avatars=tiles;
            setMotionEventSplittingEnabled(false);setWillNotDraw(!tiles);
            paint.setColor(HINT);paint.setStrokeWidth(dp(1));paint.setStrokeCap(Paint.Cap.ROUND);
        }
        @Override protected void onMeasure(int ws,int hs){
            int width=MeasureSpec.getSize(ws);
            int count=getChildCount();
            columns=Math.max(1,Math.min(avatars?5:9,width/dp(avatars?60:48)));
            int cellW=width/columns;
            height=dp(avatars?(small()?96:host.getResources().getConfiguration().screenHeightDp>=785?120:108):50);
            for(int i=0;i<count;i++){
                View v=getChildAt(i);
                v.measure(MeasureSpec.makeMeasureSpec(avatars?cellW:Math.min(cellW,dp(56)),MeasureSpec.EXACTLY),
                        MeasureSpec.makeMeasureSpec(height,MeasureSpec.EXACTLY));
            }
            setMeasuredDimension(width,((count+columns-1)/columns)*height);
        }
        @Override protected void onLayout(boolean change,int l,int t,int r,int b){
            for(int i=0;i<getChildCount();i++){
                View v=getChildAt(i);int left=(i%columns)*v.getMeasuredWidth(),top=i/columns*height;
                v.layout(left,top,left+v.getMeasuredWidth(),top+height);
            }
        }
        @Override protected void onDraw(Canvas c){
            if(!avatars||columns<2||getWidth()/columns<dp(70))return;
            for(int i=1;i<getChildCount();i++){
                if(i%columns==0)continue;
                View child=getChildAt(i);
                float x=child.getLeft(),y=child.getTop()+height*.39f;
                c.drawLine(x-dp(2),y-dp(4),x+dp(2),y,paint);c.drawLine(x+dp(2),y,x-dp(2),y+dp(4),paint);
            }
        }
    }
    void dock(LinearLayout stage){
        boolean script=plan().optBoolean("custom");
        appearance.footer(stage,script?"编辑脚本":"＋ 添加动作",script?rotation::script:this::addStep,"开始模拟",lab::simulate);
    }
}
