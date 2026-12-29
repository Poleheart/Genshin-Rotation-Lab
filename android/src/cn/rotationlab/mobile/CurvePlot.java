package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.DashPathEffect;
import android.graphics.Path;
import android.view.MotionEvent;
import android.view.View;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.Arrays;
import java.util.List;
import java.util.function.IntConsumer;
import static cn.rotationlab.mobile.J.*;

/** Expand the same five encodings as native/CurveData.cs. No interpolation of missing hits. */
final class CurvePlot extends View {
    static final class Series {
        final String label,unit;
        final double[] points;
        final int color;
        final Path path=new Path();
        int pattern;
        double lo,hi;
        DashPathEffect dash;
        String legend(){
            switch(pattern){
                case 1:return "短虚线  ";
                case 2:return "点线  ";
                case 3:return "点划线  ";
                default:return "";
            }
        }
        Series(String label,String unit,int color,double[] points){
            this.label=label;this.unit=unit;this.color=color;this.points=points;
        }
    }
    static double[] expand(JSONObject entry,int end){
        double[] values=new double[end+1];
        JSONArray data=a(entry,"data");
        if(data.length()==0)return values;
        String kind=entry.optString("kind");
        if("flat".equals(kind)){Arrays.fill(values,data.optDouble(0,0));return values;}
        if("bucket".equals(kind)){
            int span=Math.max(1,entry.optInt("span"));
            for(int i=0;i<values.length;i++)values[i]=data.optDouble(Math.min(i/span,data.length()-1),0);
            return values;
        }
        int stride="ramp".equals(kind)?3:2;
        for(int i=0;i+stride<=data.length();i+=stride){
            int start=clamp(data.optInt(i),0,end);
            double value=data.optDouble(i+1,0);
            if("pulse".equals(kind)){values[start]=value;continue;}
            int next=i+stride<data.length()?clamp(data.optInt(i+stride),start,end+1):end+1;
            double slope=stride==3?data.optDouble(i+2,0):0;
            if(slope==0)Arrays.fill(values,start,next,value);
            else for(int f=start;f<next;f++)values[f]=value+(f-start)*slope;
        }
        return values;
    }
    final List<Series> lines;
    final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
    final IntConsumer cursor;
    final float d;
    final int end;
    int frame,pin=-1;
    double min,max;
    boolean separate;
    CurvePlot(MainActivity host,List<Series> values,int frame,int end,IntConsumer cursor,boolean separate){
        super(host);this.lines=values;this.cursor=cursor;this.frame=frame;this.end=end;this.separate=separate;
        d=getResources().getDisplayMetrics().density;
        min=0;max=0;
        for(Series line:lines)for(double value:line.points){max=Math.max(max,value);min=Math.min(min,value);}
        if(max<=min)max=min+1;
        for(int i=0;i<lines.size();i++){
            Series line=lines.get(i);
            line.lo=min;line.hi=max;
            if(separate){
                line.lo=0;line.hi=0;
                for(double v:line.points){line.hi=Math.max(line.hi,v);line.lo=Math.min(line.lo,v);}
                if(line.hi<=line.lo)line.hi=line.lo+1;
            }
            line.pattern=0;
            for(int j=0;j<i;j++)if(lines.get(j).color==line.color)line.pattern++;
            switch(line.pattern){
                case 1:line.dash=new DashPathEffect(new float[]{7*d,4*d},0);break;
                case 2:line.dash=new DashPathEffect(new float[]{2*d,4*d},0);break;
                case 3:line.dash=new DashPathEffect(new float[]{9*d,4*d,2*d,4*d},0);break;
                default:line.dash=null;
            }
        }
        setContentDescription("数据曲线。点按定位，或使用底部帧控件。");
    }
    private float x(int f){return 10*d+Math.max(1,getWidth()-20*d)*f/Math.max(1,end);}
    private float y(double value,double low,double high){return (float)(getHeight()-23*d-(getHeight()-49*d)*(value-low)/(high-low));}
    @Override protected void onSizeChanged(int w,int h,int oldW,int oldH){
        for(Series line:lines){
            Path path=line.path;
            path.reset();
            float previous=0;
            for(int f=0;f<line.points.length;f++){
                float next=y(line.points[f],line.lo,line.hi);
                if(f==0)path.moveTo(x(0),next);
                else if(next!=previous){path.lineTo(x(f),previous);path.lineTo(x(f),next);}
                previous=next;
            }
            path.lineTo(x(end),previous);
        }
    }
    @Override protected void onDraw(Canvas c){
        super.onDraw(c);
        p.setStyle(Paint.Style.STROKE);
        p.setStrokeWidth(d);
        p.setColor(Ui.BORDER);
        for(int i=0;i<5;i++){float y=y(i,0,4);c.drawLine(x(0),y,x(end),y,p);}
        p.setTextSize(11*d);p.setColor(Ui.HINT);p.setStyle(Paint.Style.FILL);
        p.setTextAlign(Paint.Align.LEFT);c.drawText("0 秒",x(0),getHeight()-3*d,p);
        c.drawText(separate?"各曲线独立刻度":compact(min)+" ～ "+compact(max),x(0),15*d,p);
        p.setTextAlign(Paint.Align.RIGHT);c.drawText(seconds(end),x(end),getHeight()-3*d,p);
        c.drawText("F"+frame,x(end),15*d,p);
        if(pin>=0){p.setColor(Ui.WARNING);p.setStrokeWidth(d*2);c.drawLine(x(pin),24*d,x(pin),getHeight()-21*d,p);}
        for(Series line:lines){
            p.setStyle(Paint.Style.STROKE);p.setColor(line.color);p.setStrokeWidth(1.75f*d);
            p.setPathEffect(line.dash);c.drawPath(line.path,p);p.setPathEffect(null);
            p.setStyle(Paint.Style.FILL);c.drawCircle(x(frame),y(line.points[frame],line.lo,line.hi),4*d,p);
        }
        p.setStrokeWidth(d);p.setColor(Ui.DARK);c.drawLine(x(frame),24*d,x(frame),getHeight()-20*d,p);
    }
    @Override public boolean onTouchEvent(MotionEvent e){
        if(e.getAction()==MotionEvent.ACTION_DOWN)getParent().requestDisallowInterceptTouchEvent(true);
        if(e.getAction()==MotionEvent.ACTION_DOWN||e.getAction()==MotionEvent.ACTION_MOVE)
            cursor.accept(clamp(Math.round((e.getX()-10*d)*end/Math.max(1,getWidth()-20*d)),0,end));
        if(e.getAction()==MotionEvent.ACTION_UP)performClick();
        return true;
    }
    @Override public boolean performClick(){super.performClick();return true;}
}
