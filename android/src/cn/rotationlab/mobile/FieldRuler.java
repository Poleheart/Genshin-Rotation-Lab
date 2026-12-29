package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;

import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/** Measures the two recorded centres. Free points stay in world coordinates while the view moves. */
final class FieldRuler extends Panel {
    static final int OFF=0,SNAP=1,FREE=2;
    static final int GOLD=0xffffde88;
    final FrameBrowser owner;
    final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
    int mode;
    Point start,end;
    FieldRuler(Lab lab,FrameBrowser owner){super(lab);this.owner=owner;}
    static final class Point {
        final JSONObject track,position;
        Point(JSONObject track){this.track=track;position=null;}
        Point(double x,double y){track=null;position=obj("x",x,"y",y);}
        JSONObject at(int frame){return track==null?position:FieldPlot.atFrame(track,frame);}

    }
    String pointName(Point p){return p.track==null?FrameBrowser.positionOf(p.position):owner.objectLabel(p.track);}
    static final class Distance {
        final double dx,dy,centres,edges;
        Distance(JSONObject a,JSONObject b){
            dx=b.optDouble("x",0)-a.optDouble("x",0);
            dy=b.optDouble("y",0)-a.optDouble("y",0);
            centres=Math.hypot(dx,dy);
            edges=a.has("r")&&b.has("r")?centres-a.optDouble("r")-b.optDouble("r"):Double.NaN;
        }
        String label(){
            String gap=!Double.isFinite(edges)?"":Math.abs(edges)<1e-7?" · 外圈相切":
                    edges<0?" · 外圈重叠 "+num(-edges)+" 米":" · 外圈相距 "+num(edges)+" 米";
            return (Double.isFinite(edges)?"中心距 ":"两点相距 ")+num(centres)+" 米"+gap+"\n横向 "+num(dx)+" 米 · 纵向 "+num(dy)+" 米";
        }
    }
    void clear(){start=null;end=null;mode=OFF;}
    void refresh(){owner.select(owner.frame());}
    void arm(int type){
        clear();mode=type;refresh();
        toast(type==FREE?"在场地点选任意两点":"依次点两个对象，靠近时吸附到中心");
    }
    void choose(Point p){
        if(start==null){
            start=p;
            toast("已选起点，再点终点");
        }else{
            if(p.track!=null&&p.track==start.track){toast("请选择另一个对象");return;}
            end=p;mode=OFF;
        }
        refresh();
    }
    void tap(FieldPlot view,float x,float y,JSONObject nearest){
        if(mode==OFF||view.scale<=0)return;
        if(mode==SNAP&&nearest!=null)choose(new Point(nearest));
        else choose(new Point((x-view.centerX)/view.scale,(view.centerY-y)/view.scale));
    }
    void objects(String title,JSONObject excluded,boolean enemies,Consumer<JSONObject> done){
        List<Choice> choices=new ArrayList<>();
        for(int i=0;i<owner.tracks().length();i++){
            JSONObject t=at(owner.tracks(),i),p=FieldPlot.atFrame(t,owner.frame());
            if(t==excluded||p==null||enemies&&!"enemy".equals(t.optString("kind")))continue;
            choices.add(new Choice(""+i,owner.objectLabel(t),FrameBrowser.positionOf(p)));
        }
        if(choices.isEmpty()){alert(title,"本帧没有其他可用对象。");return;}
        if(choices.size()==1){done.accept(at(owner.tracks(),Integer.parseInt(choices.get(0).key)));return;}
        pick(title,choices,"",key->done.accept(at(owner.tracks(),Integer.parseInt(key))));
    }
    void from(JSONObject first,boolean enemies){
        owner.stop();
        objects("选择测距终点",first,enemies,second->{
            start=new Point(first);end=new Point(second);mode=OFF;refresh();
        });
    }
    void menu(){
        owner.stop();
        Sheet s=new Sheet("两点测距");
        String text=status();
        if(!text.isEmpty())s.body.addView(note(text));
        for(int i=0;i<owner.tracks().length();i++){
            JSONObject t=at(owner.tracks(),i);
            if("player".equals(t.optString("kind"))&&FieldPlot.atFrame(t,owner.frame())!=null){
                s.option("前台到敌人","跟随双方位置，随时间轴更新",()->from(t,true));
                break;
            }
        }
        s.option("从列表选两点","可选角色、目标、领域或召唤物",()->objects("选择测距起点",null,false,p->from(p,false)));
        s.option("在场上点两下","靠近对象时自动吸附到中心",()->arm(SNAP));
        s.option("自由测距","两点固定在场地上，不吸附对象",()->arm(FREE));
        if(start!=null||mode!=OFF)s.option("清除测距","恢复点选对象详情",()->{clear();refresh();});
        s.body.addView(note("按该帧的记录坐标与圆形外圈读数。实际命中还取决于形状、方向和判定帧。"));
        s.show();
    }
    String status(){
        if(mode!=OFF)return (mode==FREE?"自由测距":"吸附测距")+(start==null?" · 请选择起点":" · 请选择终点");
        if(start==null||end==null)return "";
        JSONObject a=start.at(owner.frame()),b=end.at(owner.frame());
        String line=pointName(start)+" → "+pointName(end)+"\n";
        return line+(a==null||b==null?"该帧有对象不在场，暂无距离。":new Distance(a,b).label());
    }
    void draw(Canvas c,FieldPlot plot){
        if(start==null)return;
        JSONObject a=start.at(plot.frame);
        if(a==null)return;
        float ax=plot.px(a),ay=plot.py(a),unit=plot.density;
        JSONObject b=end==null?null:end.at(plot.frame);
        if(b==null){
            ink.setColor(GOLD);ink.setStyle(Paint.Style.STROKE);ink.setStrokeWidth(2*unit);
            c.drawCircle(ax,ay,9*unit,ink);
            return;
        }
        float bx=plot.px(b),by=plot.py(b);
        ink.setStyle(Paint.Style.STROKE);
        ink.setColor(0xdb0c2428);ink.setStrokeWidth(4*unit);c.drawLine(ax,ay,bx,by,ink);
        ink.setColor(GOLD);ink.setStrokeWidth(1.8f*unit);c.drawLine(ax,ay,bx,by,ink);
        c.drawCircle(ax,ay,(start.track==null?5:13)*unit,ink);
        c.drawCircle(bx,by,(end.track==null?5:13)*unit,ink);
        float w=plot.getWidth(),h=plot.getHeight();
        ink.setTextSize(12*unit);ink.setTextAlign(Paint.Align.CENTER);
        String caption=num(new Distance(a,b).centres)+" 米";
        float half=ink.measureText(caption)/2+7*unit;
        boolean vertical=Math.abs(ay-by)>Math.abs(ax-bx);
        float cx=(ax+bx)/2,cy=(ay+by)/2;
        if(vertical)cx+=(cx>w/2?-1:1)*(half+18*unit);
        else cy+=cy<60*unit?27*unit:-27*unit;
        cx=Math.max(half+3*unit,Math.min(w-half-3*unit,cx));
        cy=Math.max(36*unit,Math.min(h-14*unit,cy));
        ink.setStyle(Paint.Style.FILL);
        c.drawRoundRect(cx-half,cy-10*unit,cx+half,cy+10*unit,6*unit,6*unit,ink);
        ink.setColor(0xff12323a);c.drawText(caption,cx,cy+4*unit,ink);
    }
}
