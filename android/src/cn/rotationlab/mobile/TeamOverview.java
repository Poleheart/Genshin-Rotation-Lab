package cn.rotationlab.mobile;

import android.content.res.Configuration;
import android.graphics.Canvas;
import android.graphics.ColorFilter;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.PixelFormat;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONObject;

import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** Three views of the same four seats. All edits go through Team and Rotation. */
final class TeamOverview extends Panel {
    private static final int LIST=0, GRID=1, TABLE=2;
    private final Team team;
    private final int style;
    private final Configuration screen;
    private int width;
    private boolean narrow,wide;

    TeamOverview(Team team){
        super(team.lab);
        this.team=team;
        style=lab.appearance.theme;
        screen=host.getResources().getConfiguration();
    }
    void show(LinearLayout page){
        width=dp(screen.screenWidthDp-(lab.stage==lab.root?0:73))-page.getPaddingLeft()-page.getPaddingRight();
        narrow=width<dp(318)||screen.fontScale>1.18f;
        wide=width>=dp(470)&&screen.screenWidthDp>screen.screenHeightDp;
        heading(page);
        if(style==GRID||wide)grid(page);
        else list(page);
        parameters(page);
    }
    // Let the portraits and whitespace share extra height. A smaller window
    // keeps the same text sizes and touch targets, with scrolling as a fallback.
    private int fit(int compact,int full){
        return compact+Math.round((full-compact)*clamp(screen.screenHeightDp-680,0,210)/210f);
    }
    private TextView text(String value,int sp,int color,boolean bold){
        TextView t=label(value,sp,color,bold);
        t.setIncludeFontPadding(false);
        t.setSingleLine();
        t.setEllipsize(TextUtils.TruncateAt.END);
        return t;
    }
    private void heading(LinearLayout page){
        LinearLayout head=line(),left=line();
        String title=str(plan(),"title","未命名方案");
        if(title.trim().isEmpty())title="未命名方案";
        TextView name=text(title,narrow?18:20,INK,true);
        name.setCompoundDrawablesRelative(null,null,new Mark(DOWN,18,HINT),null);
        name.setCompoundDrawablePadding(dp(7));
        left.addView(name,size(WRAP_CONTENT,WRAP_CONTENT));
        left.setMinimumHeight(dp(fit(48,58)));
        left.setContentDescription("方案库与队伍预设，当前方案 "+title);
        left.setTooltipText(title);
        clickable(left,lab.library::show);
        flex(head,left);
        gap(head,5);
        TextView profiles=soft("练度库",()->team.profiles(-1));
        sizeText(profiles,15);
        profiles.setTextColor(ACCENT);
        profiles.setCompoundDrawablesRelative(null,null,new Mark(RIGHT,17,ACCENT),null);
        profiles.setCompoundDrawablePadding(dp(4));
        profiles.setContentDescription("练度库，"+host.files.account()+"，可切换档案和同步角色");
        pad(profiles,2,0);
        head.addView(profiles);
        page.addView(head);
    }
    private FrameLayout avatar(CharacterGrid.Entry e,int side){
        FrameLayout frame=new FrameLayout(host);
        frame.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
        int px=dp(side),ink=Elements.ink(e.element);
        int tint=e.custom?ink:(ink&0x00ffffff)|0x20000000;
        GradientDrawable background=bg(tint,style==TABLE?3:side/2,style==TABLE?BORDER:0);
        if(style==GRID){
            float r=px*.5f;
            background.setCornerRadii(new float[]{r,r,r,r,0,0,0,0});
        }
        CharacterCard.LetterImage portrait=new CharacterCard.LetterImage(this,false);
        portrait.setBackground(background);
        if(style!=GRID)portrait.setClipToOutline(true);
        portrait.letter(e.name);
        Art.portrait(portrait,e.id);
        frame.addView(portrait,new FrameLayout.LayoutParams(px,px));
        if(!e.element.isEmpty()){
            CharacterCard.LetterImage badge=new CharacterCard.LetterImage(this,true);
            badge.setBackground(bg(PAPER,14,0));
            badge.letter(e.elementName);
            Art.element(badge,e.element);
            int edge=dp(side>=70?24:20);
            frame.addView(badge,new FrameLayout.LayoutParams(edge,edge,Gravity.BOTTOM|Gravity.END));
        }
        frame.setLayoutParams(size(px+dp(2),px+dp(2)));
        return frame;
    }
    private void vertical(LinearLayout row,int inset){
        View bar=new View(host);
        bar.setBackgroundColor(BORDER);
        LinearLayout.LayoutParams p=size(Math.max(1,dp(1)),MATCH_PARENT);
        p.topMargin=p.bottomMargin=dp(inset);
        row.addView(bar,p);
    }
    private void grid(LinearLayout page){
        int columns=wide?4:2;
        int side=wide&&screen.screenHeightDp<480?54:fit(60,84);
        for(int i=0;i<4;i+=columns){
            if(i>0)divider(page);
            LinearLayout row=line();
            row.setBaselineAligned(false);
            for(int j=0;j<columns;j++){
                if(j>0)vertical(row,fit(4,10));
                LinearLayout seat=seat(i+j,true,side);
                row.addView(seat,new LinearLayout.LayoutParams(0,MATCH_PARENT,1));
            }
            page.addView(row);
        }
        gap(page,fit(5,13));
        divider(page);
    }
    private void list(LinearLayout page){
        boolean table=style==TABLE;
        int side=table?(narrow?44:fit(44,58)):(narrow?48:fit(48,64));
        if(table){
            LinearLayout titles=line();
            pad(titles,6,0);
            titles.setBackgroundColor(MINT);
            titles.setMinimumHeight(dp(fit(32,36)));
            TextView first=text("角色",13,HINT,false);
            pad(first,4,0);
            titles.addView(first,new LinearLayout.LayoutParams(0,WRAP_CONTENT,1.2f));
            flex(titles,text("武器",13,HINT,false));
            constellation(titles,"命座",true);
            page.addView(titles);
        }
        for(int i=0;i<4;i++){
            page.addView(seat(i,false,side));
            if(!table&&i==3)continue;
            LinearLayout separator=col();
            if(!table)separator.setPadding(dp(side+20),0,0,0);
            divider(separator);
            page.addView(separator);
        }
    }
    private void constellation(LinearLayout row,String value,boolean title){
        vertical(row,0);
        TextView n=text(value,title?13:narrow?14:16,title?HINT:ACCENT,!title);
        n.setGravity(Gravity.CENTER);
        row.addView(n,size(dp(narrow?44:56),WRAP_CONTENT));
    }
    private LinearLayout seat(int index,boolean tile,int side){
        LinearLayout cell=tile?col():line();
        if(tile)cell.setGravity(Gravity.CENTER);
        pad(cell,tile?3:6,fit(4,8));
        cell.setMinimumHeight(dp(side+(tile?fit(73,102):fit(14,30))));
        if(index>=members().length()){
            TextView plus=text("＋",24,ACCENT,true);
            plus.setGravity(Gravity.CENTER);
            plus.setBackground(bg(MINT,style==TABLE?4:side/2,0));
            cell.addView(plus,size(dp(side),dp(side)));
            gap(cell,tile?6:10);
            cell.addView(text("添加角色",14,ACCENT,true),size(WRAP_CONTENT,WRAP_CONTENT));
            cell.setContentDescription("＋ 添加角色，空位 "+(index+1));
            clickable(cell,()->team.chooseActor(-1));
            return cell;
        }

        CharacterGrid.Entry e=new CharacterGrid.Entry(lab,CharacterGrid.TEAM_DATA,index,actor(index));
        String level=(e.level<0?"—":Integer.toString(e.level))+"级";
        String cons=(e.cons<0?"—":Integer.toString(e.cons))+"命";
        String weapon=e.member.isNull("weapon")?"":lab.weapon(e.member);
        if(weapon.isEmpty())weapon="未装备";
        int refine=CharacterGrid.Entry.integer(e.member,"refine",1,5);
        String rank=refine<0?"—":Integer.toString(refine);
        String key="w/"+e.member.optString("weapon");
        int star=GearRank.weapon(catalog(),e.member);
        String facts=level+" · "+cons;
        boolean small=narrow||wide&&width<dp(590);
        TextView name=text(e.name,small?16:17,INK,true);
        TextView info=text(tile||style!=TABLE?facts:level,small?13:14,HINT,false);
        if(tile){
            TextView gear=text(weapon+" · 精"+rank,small?13:14,INK,false);
            gear.setEllipsize(TextUtils.TruncateAt.MIDDLE);
            gear.setMinimumHeight(dp(fit(20,24)));
            Art.beside(this,gear,key,fit(20,24),false,star);
            cell.addView(avatar(e,side));
            gap(cell,fit(3,7));
            for(TextView t:new TextView[]{name,info,gear}){
                t.setGravity(Gravity.CENTER);
                cell.addView(t,size(WRAP_CONTENT,WRAP_CONTENT));
                if(t!=gear)gap(cell,fit(2,4));
            }
        }else{
            boolean table=style==TABLE;
            LinearLayout who=line(),bio=col(),equipment=line(),detail=col();
            add(bio,name,space(5),info);
            who.addView(avatar(e,side));
            gap(who,small?5:table?12:14);
            flex(who,bio);
            gap(who,3);
            cell.addView(who,new LinearLayout.LayoutParams(0,WRAP_CONTENT,table?1.2f:1.1f));
            TextView gear=text(weapon,small?13:15,INK,false);
            gear.setSingleLine(false);
            gear.setMaxLines(2);
            add(detail,gear,space(5),text("精炼 "+rank+" 阶",small?12:14,HINT,false));
            if(o(catalog(),"weapons").has(e.member.optString("weapon"))){
                int icon=small?28:table?40:44;
                TextView art=label("",12,INK,false);
                Art.beside(this,art,key,icon,false,star);
                art.setCompoundDrawablePadding(0);
                equipment.addView(art,size(dp(icon),dp(icon)));
                gap(equipment,small?2:5);
            }
            flex(equipment,detail);
            gap(equipment,3);
            flex(cell,equipment);
            if(table)constellation(cell,cons,false);
            else{
                TextView open=label("",1,HINT,false);
                open.setCompoundDrawablesRelative(null,null,new Mark(RIGHT,17,HINT),null);
                cell.addView(open);
            }
        }
        cell.setContentDescription("查看第 "+(index+1)+" 位，"+e.name+"，"+e.details+"，精炼 "+rank+" 阶");
        cell.setTooltipText(e.name+" · "+facts+" · "+weapon+" · 精"+rank);
        clickable(cell,()->team.memberSheet(index));
        return cell;
    }
    private void parameters(LinearLayout page){
        JSONObject data=plan();
        String[] names={"模拟时长","循环轮数","模拟次数","随机种子"};
        String[] values={
                str(data,"duration","—")+" 秒",str(data,"cycles","—")+" 轮",
                str(data,"iterations","—")+" 次",str(data,"fixedSeed","随机")};
        LinearLayout panel=col();
        TextView label=text("模拟参数",17,INK,true);
        label.setCompoundDrawablesRelative(new Mark(SECTION,17,ACCENT),null,new Mark(TUNE,21,ACCENT),null);
        label.setCompoundDrawablePadding(dp(7));
        label.setMinimumHeight(dp(fit(48,style==GRID?68:58)));

        // Keep an unsigned 32-bit seed and fractional durations fully readable.
        // A second line of cells is preferable to a shortened or rounded value.
        TextView[] captions=new TextView[4],numbers=new TextView[4];
        StringBuilder spoken=new StringBuilder("编辑模拟参数");
        int count=wide||style==GRID?4:2;
        int max=0,pair=0;
        for(int i=0;i<4;i++){
            TextView caption=captions[i]=text(names[i],narrow?13:14,HINT,false);
            TextView number=numbers[i]=text(values[i],narrow?17:style==GRID?20:18,INK,true);
            int a=(int)Math.ceil(caption.getPaint().measureText(names[i]));
            int b=(int)Math.ceil(number.getPaint().measureText(values[i]));
            max=Math.max(max,Math.max(a,b));
            pair=Math.max(pair,a+b);
            spoken.append("，").append(names[i]).append(" ").append(values[i]);
        }
        while(count>1&&width/count<max+dp(8))count/=2;
        int titleWidth=(int)Math.ceil(label.getPaint().measureText("模拟参数"))+dp(64);
        boolean beside=wide&&screen.screenHeightDp<480&&count==4&&width-titleWidth>=(max+dp(10))*4;
        int spacePerItem=(width-(beside?titleWidth:0))/count;
        boolean inline=style==TABLE&&spacePerItem>=pair+dp(28);
        boolean signs=style==LIST&&spacePerItem>=max+dp(46);
        if(beside){
            panel.setOrientation(LinearLayout.HORIZONTAL);
            panel.setGravity(Gravity.CENTER_VERTICAL);
            panel.addView(label,size(titleWidth,WRAP_CONTENT));
        }else{
            panel.addView(label);
            if(style==GRID)gap(panel,fit(0,14));
        }
        for(int i=0;i<4;i+=count){
            if(i>0&&style==TABLE)divider(panel);
            LinearLayout row=line();
            row.setBaselineAligned(false);
            row.setMinimumHeight(dp(fit(48,style==TABLE?57:64)));
            for(int j=i;j<i+count;j++){
                if((j!=i||beside)&&!signs)vertical(row,style==TABLE?0:2);
                TextView name=captions[j],value=numbers[j];
                LinearLayout item=line(),content=inline?line():col();
                if(signs){
                    pad(item,5,0);
                    TextView symbol=label("",1,ACCENT,false);
                    symbol.setCompoundDrawablesRelative(new Mark(CLOCK+j,22,ACCENT),null,null,null);
                    add(item,symbol,space(10));
                }
                if(inline){
                    pad(content,10,0);
                    flex(content,name);
                    content.addView(value);
                }else{
                    if(!signs){
                        name.setGravity(Gravity.CENTER);
                        value.setGravity(Gravity.CENTER);
                    }
                    add(content,name,space(fit(4,style==GRID?10:5)),value);
                }
                flex(item,content);
                flex(row,item);
            }
            if(beside)flex(panel,row);else panel.addView(row);
        }
        panel.setContentDescription(spoken.toString());
        clickable(panel,lab.rotation::settings);
        page.addView(panel);
    }

    private static final int DOWN=0,RIGHT=1,SECTION=2,TUNE=3,CLOCK=4,CYCLES=5,TRIALS=6,SEED=7;

    /** The small ink marks follow the active palette and scale with display density. */
    private final class Mark extends Drawable {
        private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path path=new Path();
        private final int type;
        Mark(int type,int size,int color){
            this.type=type;
            pen.setStyle(Paint.Style.STROKE);
            pen.setStrokeCap(Paint.Cap.ROUND);
            pen.setStrokeJoin(Paint.Join.ROUND);
            pen.setStrokeWidth(1.65f);
            pen.setColor(color);
            setBounds(0,0,dp(size),dp(size));
        }
        @Override public void setAlpha(int alpha){pen.setAlpha(alpha);}
        @Override public void setColorFilter(ColorFilter filter){pen.setColorFilter(filter);}
        @Override public int getOpacity(){return PixelFormat.TRANSLUCENT;}
        @Override public void draw(Canvas canvas){
            int save=canvas.save();
            canvas.translate(getBounds().left,getBounds().top);
            canvas.scale(getBounds().width()/24f,getBounds().height()/24f);
            path.rewind();
            switch(type){
                case DOWN:
                    path.moveTo(5,9);path.lineTo(12,16);path.lineTo(19,9);break;
                case RIGHT:
                    path.moveTo(9,5);path.lineTo(16,12);path.lineTo(9,19);break;
                case SECTION:
                    if(style==LIST){
                        canvas.drawRect(5,5,19,19,pen);
                        canvas.drawRect(10,10,14,14,pen);
                    }else if(style==TABLE){
                        canvas.drawLine(6,3,6,21,pen);
                        canvas.drawLine(13,6,13,21,pen);
                    }else{
                        path.moveTo(4,20);path.lineTo(4,11);path.arcTo(4,3,20,19,180,180,false);
                        path.lineTo(20,20);path.close();path.moveTo(12,11);path.lineTo(12,20);
                    }
                    break;
                case TUNE:
                    for(int i=0;i<3;i++){
                        int x=i==1?8:16,y=5+i*7;
                        canvas.drawLine(3,y,x-2.5f,y,pen);canvas.drawLine(x+2.5f,y,21,y,pen);
                        canvas.drawRoundRect(x-2.5f,y-2,x+2.5f,y+2,1,1,pen);
                    }
                    break;
                case CLOCK:
                    canvas.drawCircle(12,12,8.5f,pen);
                    path.moveTo(12,7);path.lineTo(12,12);path.lineTo(16,14);break;
                case CYCLES:
                    canvas.drawArc(3,3,21,21,200,128,false,pen);
                    canvas.drawArc(3,3,21,21,20,128,false,pen);
                    path.moveTo(20,3);path.lineTo(20,9);path.lineTo(14,9);
                    path.moveTo(4,21);path.lineTo(4,15);path.lineTo(10,15);break;
                case TRIALS:
                    path.moveTo(2,9);path.lineTo(12,3);path.lineTo(22,9);path.lineTo(12,15);path.close();
                    for(int i=0;i<2;i++){
                        path.moveTo(3,13+4*i);path.lineTo(12,18+4*i);path.lineTo(21,13+4*i);
                    }
                    break;
                case SEED:
                    path.moveTo(12,21);path.lineTo(12,12);
                    path.quadTo(12,4,21,4);path.quadTo(21,13,12,13);
                    path.quadTo(10,8,3,8);path.quadTo(3,17,12,17);break;
            }
            canvas.drawPath(path,pen);
            canvas.restoreToCount(save);
        }
    }
}
