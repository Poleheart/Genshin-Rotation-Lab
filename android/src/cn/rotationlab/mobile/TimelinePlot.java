package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Picture;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;
import java.util.function.IntConsumer;
import org.json.JSONArray;
import static cn.rotationlab.mobile.J.*;

/** The playhead and the displayed interval are independent: pinching never seeks. */
final class TimelinePlot extends View {
    static final class Interval {
        int first,last=-1;
        int span(){return last-first;}
        void place(int end,double start,double frames){
            int length=clamp((int)Math.round(frames),Math.min(12,end),end);
            first=clamp((int)Math.round(start),0,end-length);
            last=first+length;
        }
    }

    private final JSONArray bars,hits;
    final int end,people;
    final int[] colors;
    final String[] names;
    final Interval range;
    final IntConsumer seek;
    final float d;
    private final int slop;
    private final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Picture track=new Picture();
    private double peak=1;
    private boolean dirty=true,multi,dragging;
    private float left,downX;
    private double startWidth,startSpan,pivot;
    private int frame;

    TimelinePlot(MainActivity host,JSONArray bars,JSONArray hits,int[] colors,String[] names,int end,
                 IntConsumer seek,Interval interval,int initial){
        super(host);
        this.bars=bars;this.hits=hits;this.end=end;this.people=colors.length;this.seek=seek;
        this.colors=colors;this.names=names;this.range=interval;this.frame=initial;
        d=getResources().getDisplayMetrics().density;
        slop=ViewConfiguration.get(host).getScaledTouchSlop();
        if(range.last<0||range.last>end)range.place(end,0,end);
        for(int i=0;i<hits.length();i++)peak=Math.max(peak,row(hits,i).optDouble(7,0));
        describe();
    }
    private void describe(){
        setContentDescription("动作时间轴。F"+range.first+" 至 F"+range.last+"。按队伍顺序分行，底部短线为逐击伤害。双指缩放或平移。");
    }
    private float width(){return Math.max(1,getWidth()-left-8*d);}
    private float x(int f){return left+width()*(f-range.first)/Math.max(range.span(),1);}
    private double fraction(float x){return Math.max(0,Math.min(1,(x-left)/width()));}
    private double at(float x){return range.first+fraction(x)*range.span();}
    private void show(double start,double span){
        int a=range.first,b=range.last;
        range.place(end,start,span);
        if(a!=range.first||b!=range.last){dirty=true;describe();invalidate();}
    }
    void reset(){show(0,end);}
    void pan(int direction){show(range.first+direction*.8*range.span(),range.span());}
    void zoom(double magnification){
        int span=clamp((int)Math.round(range.span()/magnification),Math.min(12,end),end);
        double middle=frame>=range.first&&frame<=range.last?frame:(range.first+range.last)*.5;
        show(middle-span*.5,span);
    }
    void marker(int value){
        if(value==frame)return;
        frame=value;
        if(frame<range.first||frame>range.last)show(frame-range.span()*.5,range.span());
        invalidate();
    }
    @Override protected void onSizeChanged(int w,int h,int oldW,int oldH){
        left=names==null?20*d:Math.min(80*d,w*.24f);
        dirty=true;
    }
    @Override protected void onDraw(Canvas c){
        // The display list changes on zoom and resize, not on every playback tick.
        if(dirty&&getWidth()>0&&getHeight()>0){
            drawTrack(track.beginRecording(getWidth(),getHeight()));
            track.endRecording();dirty=false;
        }
        c.drawPicture(track);
        p.setColor(Ui.DARK);p.setStrokeWidth(1.5f*d);
        if(frame>=range.first&&frame<=range.last)c.drawLine(x(frame),0,x(frame),getHeight()-20*d,p);
        else{
            p.setTextAlign(frame<range.first?Paint.Align.LEFT:Paint.Align.RIGHT);
            c.drawText(frame<range.first?"◀ F"+frame:"F"+frame+" ▶",
                    frame<range.first?left:getWidth()-8*d,getHeight()-23*d,p);
        }
    }
    private void drawTrack(Canvas c){
        p.setTextSize(11*d);p.setTextAlign(Paint.Align.CENTER);
        float h=(getHeight()-39*d)/Math.max(people,1);
        float right=left+width();
        for(int k=0;k<people;k++){
            float y=k*h;
            p.setColor(Ui.BG);c.drawRoundRect(left,y+2*d,right,y+h-2*d,5*d,5*d,p);
            p.setColor(colors[k]);
            String tag=Integer.toString(k+1);
            if(names!=null){
                String full=tag+" "+names[k];
                if(p.measureText(full)<=left-3*d)tag=full;
                else if(p.measureText(names[k])<=left-3*d)tag=names[k];
            }
            c.drawText(tag,(left-2*d)/2,y+h/2+4*d,p);
        }
        for(int k=0;k<bars.length();k++){
            JSONArray bar=row(bars,k);
            int actor=bar.optInt(2);
            if(actor<0||actor>=people||bar.optInt(1)<range.first||bar.optInt(0)>range.last)continue;
            float y=actor*h,l=Math.max(left,x(bar.optInt(0)));
            float r=Math.min(right,Math.max(l+2*d,x(bar.optInt(1))-d));
            p.setColor(colors[actor]);c.drawRoundRect(l,y+3*d,r,y+h-3*d,3*d,3*d,p);
            String label=str(bar,4);
            if(r-l>p.measureText(label)+3*d){
                p.setColor(Ui.PAPER);c.drawText(label,(l+r)/2,y+h/2+4*d,p);
            }
        }
        float base=h*people+18*d;
        p.setStrokeWidth(1.5f*d);
        for(int k=0;k<hits.length();k++){
            JSONArray hit=row(hits,k);int f=hit.optInt(0);
            if(f<range.first||f>range.last)continue;
            int who=hit.optInt(1,-1);
            p.setColor(who>=0&&who<people?colors[who]:Elements.ink(""));
            float x=x(f);
            c.drawLine(x,base,x,base-2*d-(float)(hit.optDouble(7,0)/peak*15*d),p);
        }
        p.setColor(Ui.HINT);
        boolean whole=range.span()==end;
        int n=width()<255*d?3:4;
        for(int i=0;i<=n;i++){
            p.setTextAlign(i==0?Paint.Align.LEFT:i==n?Paint.Align.RIGHT:Paint.Align.CENTER);
            int f=range.first+Math.round(i*range.span()/(float)n);
            c.drawText(whole?num(f/60d)+" s":"F"+f,x(f),getHeight()-4*d,p);
        }
    }
    private static double distance(MotionEvent e){
        return Math.max(1,Math.hypot(e.getX(0)-e.getX(1),e.getY(0)-e.getY(1)));
    }
    @Override public boolean onTouchEvent(MotionEvent e){
        switch(e.getActionMasked()){
            case MotionEvent.ACTION_DOWN:
                if(getParent()!=null)getParent().requestDisallowInterceptTouchEvent(true);
                multi=dragging=false;downX=e.getX();break;
            case MotionEvent.ACTION_POINTER_DOWN:
                if(e.getPointerCount()==2){
                    multi=true;startWidth=distance(e);startSpan=range.span();
                    pivot=at((e.getX(0)+e.getX(1))*.5f);
                }
                break;
            case MotionEvent.ACTION_MOVE:
                if(multi&&e.getPointerCount()==2){
                    double span=Math.max(Math.min(12,end),Math.min(end,startSpan*startWidth/distance(e)));
                    show(pivot-fraction((e.getX(0)+e.getX(1))*.5f)*span,span);
                }else if(!multi&&(dragging||Math.abs(e.getX()-downX)>slop)){
                    dragging=true;seek.accept((int)Math.round(at(e.getX())));
                }
                break;
            case MotionEvent.ACTION_UP:
                if(!multi){seek.accept((int)Math.round(at(e.getX())));performClick();}
                if(getParent()!=null)getParent().requestDisallowInterceptTouchEvent(false);
                break;
            case MotionEvent.ACTION_CANCEL:
                if(getParent()!=null)getParent().requestDisallowInterceptTouchEvent(false);
                break;
        }
        return true;
    }
    @Override public boolean performClick(){super.performClick();return true;}
}
