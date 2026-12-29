package cn.rotationlab.mobile;

import android.animation.ValueAnimator;
import android.graphics.Canvas;
import android.graphics.ColorFilter;
import android.graphics.Paint;
import android.graphics.PixelFormat;
import android.graphics.PointF;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.graphics.drawable.Drawable;
import android.os.SystemClock;

import org.json.JSONObject;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import static cn.rotationlab.mobile.J.*;

/** A foreground, so the plot still owns all pan, pinch, and pick gestures. */
final class LiveFeedbackOverlay extends Drawable {
    static final int MAX_VISIBLE=8;
    private static final long RISE_MS=260;
    private final FieldPlot field;
    private final float density,rise;
    private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final List<Line> labels=new ArrayList<>();
    private final List<PointF> dots=new ArrayList<>();
    private final RectF next=new RectF();
    private final LiveNormalCue normal;
    private PointF hero;
    final RectF cueBounds=new RectF();
    final RectF[] bounds=new RectF[MAX_VISIBLE];
    int shown;
    private int opacity=255;
    private long started=-1;
    private final boolean animate;
    private final int segmentStart;

    private static int tone(LiveFeedback.Cue c){
        switch(c.kind){
            case HEAL: case EVADE: return FieldPlot.ALLY;
            case HURT: case DRAIN: return 0xffffa290;
            case ABSORB: case SHIELD: return 0xff9edfff;
            case FEEDBACK: return 0xffffd58a;
            default: break;
        }
        switch(c.element.toLowerCase(Locale.ROOT)){
            case "pyro": case "火": case "火元素": return 0xffffa179;
            case "hydro": case "水": case "水元素": return 0xff80ccff;
            case "electro": case "雷": case "雷元素": return 0xffdaafff;
            case "cryo": case "冰": case "冰元素": return 0xffa4f5ff;
            case "dendro": case "草": case "草元素": return 0xffc1ee74;
            case "anemo": case "风": case "风元素": return 0xff80ffd5;
            case "geo": case "岩": case "岩元素": return 0xffffd387;
            default:return 0xfff3fafa;
        }
    }
    private final class Line {
        final LiveFeedback.Cue cue;
        final String caption,amount;
        final int color;
        final float valueSize,width,height,captionAt,valueAt;
        Line(LiveFeedback.Cue c){
            cue=c; color=tone(c); caption=c.caption(); amount=c.quantity();
            valueSize=density*(c.crit?17:15);
            paint.setTextSize(11*density);
            float w=paint.measureText(caption);
            captionAt=caption.isEmpty()?0:-paint.ascent();
            float captionHeight=caption.isEmpty()?0:captionAt+paint.descent();
            paint.setTextSize(valueSize);
            w=Math.max(w,paint.measureText(amount));
            valueAt=amount.isEmpty()?captionHeight:captionHeight-paint.ascent();
            width=w+8*density;
            height=(amount.isEmpty()?captionHeight:valueAt+paint.descent())+4*density;
        }
    }

    LiveFeedbackOverlay(FieldPlot plot,LiveFeedback state){
        field=plot;density=plot.density;rise=8*density;
        normal=state.normal;
        segmentStart=state.segmentStart;
        animate=ValueAnimator.areAnimatorsEnabled();
        paint.setTextAlign(Paint.Align.CENTER);
        paint.setTypeface(Typeface.DEFAULT_BOLD);
        for(int i=0;i<bounds.length;i++)bounds[i]=new RectF();
        for(int i=state.recent.size()-1;i>=0&&labels.size()<MAX_VISIBLE*3;i--)
            labels.add(new Line(state.recent.get(i)));
        for(int i=0;i<plot.tracks.length();i++){
            JSONObject track=at(plot.tracks,i);
            String kind=track.optString("kind");
            if(!"player".equals(kind)&&!"enemy".equals(kind))continue;
            JSONObject pose=FieldPlot.atFrame(track,plot.frame);
            if(pose==null)continue;
            PointF dot=new PointF((float)pose.optDouble("x",0),(float)pose.optDouble("y",0));
            dots.add(dot);
            if("player".equals(kind))hero=dot;
        }
    }

    private boolean free(float w,float h){return free(w,h,13*density);}
    private boolean free(float w,float h,float radius){
        float margin=3*density;
        if(next.left<margin||next.right>w-margin||next.top<23*density||next.bottom>h-margin)return false;
        for(int i=0;i<shown;i++)if(RectF.intersects(bounds[i],next))return false;
        for(int i=0;i<dots.size();i++){
            PointF p=dots.get(i);
            float x=field.centerX+p.x*field.scale,y=field.centerY-p.y*field.scale;
            if(next.intersects(x-radius,y-radius,x+radius,y+radius))return false;
        }
        return true;
    }
    // Reserve the entire rise, not just this paint's fraction of the path.
    private boolean place(Line label,float x,float y,float w,float h){
        float width=label.width,height=label.height+rise,pad=3*density;
        if(width>w-2*pad)return false;
        for(int row=0;row<3;row++)for(int side=0;side<3;side++){
            float center=x+(side==0?0:side==1?1:-1)*(width*.5f+17*density);
            float left=Math.max(pad,Math.min(w-pad-width,center-width*.5f));
            float gap=17*density+row*(height+2*density);
            for(int flip=0;flip<2;flip++){
                float top=flip==0?y-gap-height:y+gap;
                next.set(left,top,left+width,top+height);
                if(free(w,h))return true;
            }
            if(side!=0&&row==0){
                float top=y-height*.5f;
                next.set(left,top,left+width,top+height);
                if(free(w,h))return true;
            }
        }
        return false;
    }
    // Damage, the ruler and actor markers have priority on the small plot.
    // Test both sides of the player but never push the cue onto another body.
    private void drawNormal(Canvas canvas,float w,float h){
        if(normal==null||hero==null)return;
        int age=field.frame-normal.frame;
        if(age<0||age>=LiveNormalCue.LIFE)return;
        float x=field.centerX+hero.x*field.scale,y=field.centerY-hero.y*field.scale;
        if(!(x>=0&&x<=w&&y>=0&&y<=h))return;
        float d=density;
        paint.setTextSize(12*d);
        float tag=Math.max(25*d,paint.measureText(normal.tag)+10*d);
        float width=tag+paint.measureText(normal.text)+14*d;
        float height=paint.descent()-paint.ascent()+7*d;
        if(width>w-10*d)return;
        float centered=Math.max(5*d,Math.min(w-width-5*d,x-width*.5f));
        for(int i=0;i<4;i++){
            float left=i<2?centered:i==2?x+33*d:x-33*d-width;
            float top=i==0?y+24*d:i==1?y-24*d-height:y-height*.5f;
            next.set(left-2*d,top-2*d,left+width+2*d,top+height+2*d);
            if(!free(w,h,21*d))continue;
            cueBounds.set(left,top,left+width,top+height);
            int alpha=Math.round(opacity*Math.min(1,(LiveNormalCue.LIFE-age)/12f));
            float r=5*d,baseline=top+3.5f*d-paint.ascent();
            paint.setColor(0xff0b2229);
            paint.setAlpha(alpha);
            canvas.drawRoundRect(cueBounds,r,r,paint);
            paint.setColor(normal.color);
            paint.setAlpha(alpha);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(d);
            canvas.drawRoundRect(cueBounds,r,r,paint);
            paint.setStyle(Paint.Style.FILL);
            canvas.drawRoundRect(left,top,left+tag,top+height,r,r,paint);
            canvas.drawText(normal.text,left+(width+tag)*.5f,baseline,paint);
            paint.setColor(0xff0b2229);
            paint.setAlpha(alpha);
            canvas.drawText(normal.tag,left+tag*.5f,baseline,paint);
            return;
        }
    }
    @Override public void draw(Canvas canvas) {
        shown=0;
        cueBounds.setEmpty();
        float w=field.getWidth(),h=field.getHeight();
        if((labels.isEmpty()&&normal==null)||w<80*density||h<64*density||field.scale<=0)return;
        long now=SystemClock.uptimeMillis();
        if(started<0)started=now;
        float left=animate?Math.max(0,1-(now-started)/(float)RISE_MS):0;
        boolean moving=false;
        for(int i=0;i<labels.size()&&shown<MAX_VISIBLE;i++){
            Line label=labels.get(i);
            LiveFeedback.Cue c=label.cue;
            int age=field.frame-c.frame;
            if(age<0||age>=LiveFeedback.LIFE)continue;
            float x=field.centerX+c.at.x*field.scale,y=field.centerY-c.at.y*field.scale;
            if(x<0||x>w||y<0||y>h||!place(label,x,y,w,h))continue;
            bounds[shown++].set(next);
            float a=Math.min(1,(LiveFeedback.LIFE-age)/14f);
            float t=c.frame>=segmentStart?left:0;
            if(t>0)moving=true;
            float center=next.centerX(),top=next.top+rise*t*t;
            // A short leader keeps side-by-side damage values attributable
            // when several summoned enemies occupy the same small region.
            float dx=Math.max(next.left,Math.min(next.right,x))-x;
            float dy=Math.max(top,Math.min(top+label.height,y))-y;
            float distance=(float)Math.hypot(dx,dy);
            if(distance>15*density){
                float offset=11*density/distance;
                paint.setColor(label.color);
                paint.setAlpha(Math.round(opacity*a*.45f));
                paint.setStrokeWidth(density);
                canvas.drawLine(x+dx*offset,y+dy*offset,x+dx,y+dy,paint);
            }
            paint.setColor(0xff0b2229);
            paint.setAlpha(Math.round(opacity*a*.86f));
            canvas.drawRoundRect(next.left,top,next.right,top+label.height,5*density,5*density,paint);
            int alpha=Math.round(opacity*a);
            if(!label.caption.isEmpty()){
                paint.setColor(c.reaction.isEmpty()?label.color:Ui.GOLD);
                paint.setAlpha(alpha);
                paint.setTextSize(11*density);
                canvas.drawText(label.caption,center,top+label.captionAt+2*density,paint);
            }
            if(!label.amount.isEmpty()){
                paint.setColor(label.color);
                paint.setAlpha(alpha);
                paint.setTextSize(label.valueSize);
                canvas.drawText(label.amount,center,top+label.valueAt+2*density,paint);
            }
        }
        drawNormal(canvas,w,h);
        if(moving&&field.isShown()&&field.getForeground()==this)field.postInvalidateOnAnimation();
    }
    @Override public void setAlpha(int alpha){opacity=alpha;invalidateSelf();}
    @Override public void setColorFilter(ColorFilter filter){paint.setColorFilter(filter);invalidateSelf();}
    @Override public int getOpacity(){return PixelFormat.TRANSLUCENT;}
}
