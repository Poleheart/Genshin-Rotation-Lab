package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.view.MotionEvent;
import android.view.ScaleGestureDetector;
import android.view.View;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/** Renders the engine's sampled poses and collider geometry. Never estimates a hit. */
final class FieldPlot extends View {
    static final int ALLY=0xff8effdf,FOE=0xffff9c82,FIELD=0xffbcadff,OTHER=0xffffd38c;
    // The recording is immutable. Index once without assuming time order:
    // a single frame can contain many overlapping strikes.
    static final class Strikes {
        final java.util.Map<Integer,List<JSONObject>> byFrame=new java.util.HashMap<>();
        Strikes(JSONArray attacks){
            for(int i=0;i<attacks.length();i++){
                JSONObject hit=J.at(attacks,i);
                byFrame.computeIfAbsent(hit.optInt("f"),f->new ArrayList<>()).add(hit);
            }
        }
        List<JSONObject> at(int f){return byFrame.getOrDefault(f,java.util.Collections.emptyList());}
    }
    final JSONArray tracks;
    final Strikes strikes;
    private final JSONObject[] poses;
    private final List<Group> groups=new ArrayList<>();
    private int groupCount;
    private static final class Group {
        final ArrayList<JSONObject> objects=new ArrayList<>();
        float x,y,badgeX,badgeY;
    }
    final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
    final float density;
    final ScaleGestureDetector pinch;
    int frame;
    float centerX,centerY,scale,touchX,touchY;
    static final class Camera {
        float zoom=1,offsetX,offsetY;
        boolean follow;
    }
    final Camera camera;
    double midX,midY,spread;
    boolean moved;
    Consumer<JSONObject> picked;
    Consumer<List<JSONObject>> groupPicked;
    FieldRuler ruler;
    FieldPlot(MainActivity host,JSONObject scene,int f) {this(host,scene,f,new Camera());}
    FieldPlot(MainActivity host,JSONObject scene,int f,Camera camera) {
        this(host,scene,f,camera,new Strikes(a(scene,"attacks")));
    }
    FieldPlot(MainActivity host,JSONObject scene,int f,Camera camera,Strikes strikes){
        super(host);frame=f;this.camera=camera;this.strikes=strikes;
        tracks=a(scene,"tracks");
        poses=new JSONObject[tracks.length()];
        density=getResources().getDisplayMetrics().density;
        bounds();
        pinch=new ScaleGestureDetector(host,new ScaleGestureDetector.SimpleOnScaleGestureListener(){
            float lastX,lastY;
            @Override public boolean onScaleBegin(ScaleGestureDetector detector){
                lastX=detector.getFocusX();lastY=detector.getFocusY();
                return true;
            }
            @Override public boolean onScale(ScaleGestureDetector detector){
                float x=detector.getFocusX(),y=detector.getFocusY();
                zoomAt(detector.getScaleFactor(),lastX,lastY,x,y);
                lastX=x;lastY=y;moved=true;return true;
            }
        });
        setContentDescription("二维战场，向上为正 Y。绿色为队员，橙色为敌人。可在下方查看对象数值。");
    }
    void scaleBy(float multiplier){camera.zoom=Math.max(.15f,Math.min(10f,camera.zoom*multiplier));invalidate();}
    void zoomAt(float multiplier,float fromX,float fromY,float toX,float toY){
        float old=camera.zoom;
        scaleBy(multiplier);
        float ratio=camera.zoom/old;
        camera.offsetX=toX-getWidth()/2f-(fromX-getWidth()/2f-camera.offsetX)*ratio;
        camera.offsetY=toY-getHeight()/2f-(fromY-getHeight()/2f-camera.offsetY)*ratio;
    }
    void recenter(){
        camera.zoom=1;camera.offsetX=camera.offsetY=0;camera.follow=false;
        bounds();
    }
    private void bounds(){
        double minX=-4,maxX=4,minY=-3,maxY=5;
        for(int i=0;i<tracks.length();i++){
            JSONObject track=at(tracks,i);
            if(!"enemy".equals(track.optString("kind"))&&!"player".equals(track.optString("kind")))continue;
            JSONArray path=a(track,"steps");
            for(int j=0;j<path.length();j++){
                JSONObject step=at(path,j);
                double x=step.optDouble("x",0),y=step.optDouble("y",0),r=step.optDouble("r",0);
                minX=Math.min(minX,x-r);maxX=Math.max(maxX,x+r);minY=Math.min(minY,y-r);maxY=Math.max(maxY,y+r);
            }
        }
        midX=(minX+maxX)/2;midY=(minY+maxY)/2;
        spread=Math.max(maxX-minX,maxY-minY)+3;
        invalidate();
    }
    static JSONObject atFrame(JSONObject track,int frame){
        if(frame<track.optInt("start")||frame>track.optInt("end"))return null;
        JSONArray steps=a(track,"steps");
        int lo=0,hi=steps.length();
        while(lo<hi){
            int m=(lo+hi)>>>1;
            if(at(steps,m).optInt("f")<=frame)lo=m+1;else hi=m;
        }
        return lo==0?null:at(steps,lo-1);
    }
    float px(JSONObject p){return centerX+(float)p.optDouble("x",0)*scale;}
    float py(JSONObject p){return centerY-(float)p.optDouble("y",0)*scale;}
    private void outline(int color,float width){
        ink.setColor(color);ink.setStrokeWidth(width*density);ink.setStyle(Paint.Style.STROKE);
    }
    private void fill(int color){ink.setColor(color);ink.setStyle(Paint.Style.FILL);}
    private void area(Canvas c,JSONObject shape,int color,double defaultInner,int alpha){
        if(shape==null)return;
        String kind=shape.optString("kind");
        float x=px(shape),y=py(shape),r=(float)shape.optDouble("r",0)*scale;
        float dx=(float)shape.optDouble("dx",0),dy=(float)shape.optDouble("dy",0);
        float bearing=(float)Math.toDegrees(Math.atan2(dx,dy));
        float inner=(float)Math.max(0,Math.min(r,shape.optDouble("inner",defaultInner)*scale));
        Path ring=null;
        if("circle".equals(kind)&&inner>0){
            ring=new Path();ring.setFillType(Path.FillType.EVEN_ODD);
            ring.addCircle(0,0,r,Path.Direction.CW);ring.addCircle(0,0,inner,Path.Direction.CCW);
        }
        c.save();c.translate(x,y);c.rotate(bearing);
        for(int pass=0;pass<2;pass++){
            if(pass==0)fill((color&0xffffff)|(alpha<<24));else outline(color,1.3f);
            if(ring!=null)c.drawPath(ring,ink);else if("circle".equals(kind))c.drawCircle(0,0,r,ink);
            if("fan".equals(kind)){
                float sweep=(float)shape.optDouble("angle",0);
                c.drawArc(-r,-r,r,r,-90-sweep/2,sweep,true,ink);
            }
            if("box".equals(kind)){
                float half=(float)shape.optDouble("width",0)*scale/2,length=(float)shape.optDouble("length",0)*scale;
                c.drawRect(-half,-length,half,0,ink);
            }
        }
        c.restore();
    }
    private void target(Canvas c,JSONObject step){
        JSONObject intent=step.optJSONObject("intent");
        if(intent==null||str(intent,"focus","").isEmpty()||!intent.has("strike"))return;
        // Lock-on positions are recorded by the engine, including the origin and expired lures.
        // A remaining field is never used as a moving aim point.
        float x=px(intent),y=py(intent),r=8*density;
        outline(0xa8ffdf90,1.1f);
        c.drawLine(px(step),py(step),x,y,ink);
        outline(OTHER,1.4f);
        c.drawCircle(x,y,r,ink);
        c.drawLine(x-r*1.6f,y,x-r*.65f,y,ink);c.drawLine(x+r*.65f,y,x+r*1.6f,y,ink);
        c.drawLine(x,y-r*1.6f,x,y-r*.65f,ink);c.drawLine(x,y+r*.65f,x,y+r*1.6f,ink);
    }
    int color(String kind){
        switch(kind){
            case "player":return ALLY;
            case "enemy":case "danger":return FOE;
            case "field":case "orbit":return FIELD;
            default:return OTHER;
        }
    }
    static String kindName(JSONObject t){
        switch(t.optString("kind")){
            case "player":return "前台角色";
            case "enemy":return "敌人 "+t.optString("id").replaceFirst("^t","");
            case "field":return "领域";
            case "orbit":return "环绕攻击";
            case "summon":return "召唤物";
            case "construct":return "岩造物";
            case "core":return "草原核";
            case "pickup":return "拾取物";
            case "danger":return "敌方范围";
            default:return "场上物件";
        }
    }
    JSONArray targets;
    static String markerName(JSONArray targets,JSONObject track){
        if("player".equals(track.optString("kind")))return "我";
        if(targets!=null){
            JSONArray t=BossReadout.find(targets,track);
            if(BossReadout.duck(t)){
                int slot=at(t,18).optInt("slot");
                if(slot==1)return "本";
                if(slot>=2&&slot<=6)return "鸭"+(slot-1);
            }
        }
        return track.optString("id").replaceFirst("^t","");
    }
    private void marker(Canvas c,JSONObject track,JSONObject step){
        String kind=track.optString("kind");
        int color=color(kind);
        float x=px(step),y=py(step),radius=(float)step.optDouble("r",0)*scale;
        if(radius>0){outline((color&0xffffff)|0x99000000,1);c.drawCircle(x,y,radius,ink);}
        boolean actor="player".equals(kind)||"enemy".equals(kind);
        float marker=density*(actor?10:4);
        fill(0xff102e34);c.drawCircle(x,y,marker,ink);
        outline(color,1.8f);c.drawCircle(x,y,marker,ink);
        float dx=(float)step.optDouble("dx",0),dy=(float)step.optDouble("dy",0);
        if(actor&&(dx!=0||dy!=0)){
            c.save();c.translate(x,y);c.rotate((float)Math.toDegrees(Math.atan2(dx,dy)));
            Path triangle=new Path();triangle.moveTo(0,-marker-9*density);
            triangle.lineTo(4*density,-marker-2*density);triangle.lineTo(-4*density,-marker-2*density);triangle.close();
            fill(color);c.drawPath(triangle,ink);c.restore();
        }
        if(actor){
            String text=markerName(targets,track);
            fill(color);ink.setTextAlign(Paint.Align.CENTER);ink.setTextSize(density*(text.length()>1?9:11));
            c.drawText(text,x,y+4*density,ink);
        }
    }
    // Group only the touch targets. Never shift a pose, a collider or an attack.
    private void addToGroup(JSONObject track,JSONObject pose){
        float x=px(pose),y=py(pose);
        for(int i=0;i<groupCount;i++){
            Group g=groups.get(i);
            float dx=g.x-x,dy=g.y-y;
            if(dx*dx+dy*dy<=144*density*density){g.objects.add(track);return;}
        }
        if(groupCount==groups.size())groups.add(new Group());
        Group g=groups.get(groupCount++);
        g.objects.clear();g.objects.add(track);
        g.x=x;g.y=y;
    }
    private void badges(Canvas c){
        for(int i=0;i<groupCount;i++){
            Group g=groups.get(i);
            if(g.objects.size()<2)continue;
            String count="+"+(g.objects.size()-1);
            ink.setTextSize(11*density);ink.setTextAlign(Paint.Align.CENTER);
            float w=ink.measureText(count)*.5f+4*density,h=8*density;
            float x=g.x+12*density+w;
            if(x+w>getWidth())x=g.x-12*density-w;
            float y=g.y<36*density?g.y+12*density:g.y-12*density;
            g.badgeX=x;g.badgeY=y;
            fill(0xffe1f6f3);c.drawRoundRect(x-w,y-h,x+w,y+h,h,h,ink);
            fill(0xff103c40);c.drawText(count,x,y+4*density,ink);
        }
    }
    void choose(Ui ui,List<JSONObject> group,java.util.function.Function<JSONObject,String> label){
        List<Ui.Choice> choices=new ArrayList<>();
        int f=frame;
        for(int i=0;i<group.size();i++){
            JSONObject t=group.get(i),pose=atFrame(t,f);
            if(pose==null)continue;
            String detail=FrameBrowser.positionOf(pose)+" · F"+t.optInt("start")+"–"+t.optInt("end");
            choices.add(new Ui.Choice(""+i,(i+1)+" · "+label.apply(t),detail));
        }
        ui.pick("重叠对象 · F"+f,choices,"",key->picked.accept(group.get(Integer.parseInt(key))));
    }
    @Override protected void onDraw(Canvas c){
        scale=(float)(Math.min(getWidth(),getHeight())*camera.zoom/spread);
        int zones=0;
        for(int i=0;i<tracks.length();i++){
            JSONObject point=atFrame(at(tracks,i),frame);
            poses[i]=point;
            if(point!=null&&point.optJSONObject("area")!=null)zones++;
        }
        // Stacked summon ranges used to wash out the grid and the active hit.
        int zoneAlpha=Math.min(32,60/Math.max(1,zones));
        double posX=midX,posY=midY;
        if(camera.follow){
            for(int i=0;i<tracks.length();i++){
                JSONObject track=at(tracks,i);
                if(!"player".equals(track.optString("kind")))continue;
                JSONObject point=poses[i];
                if(point!=null){posX=point.optDouble("x",0);posY=point.optDouble("y",0);}
                break;
            }
        }
        centerX=getWidth()/2f-(float)posX*scale+camera.offsetX;
        centerY=getHeight()/2f+(float)posY*scale+camera.offsetY;
        c.drawColor(0xff122d34);
        float grid=scale;
        int meters=1;
        while(grid<density*18&&meters<65536){meters*=2;grid*=2;}
        outline(0xff25434a,.75f);
        if(grid>0){
            for(float x=centerX%grid;x<getWidth();x+=grid)c.drawLine(x,0,x,getHeight(),ink);
            for(float y=centerY%grid;y<getHeight();y+=grid)c.drawLine(0,y,getWidth(),y,ink);
        }
        outline(0xff58777a,1);
        c.drawLine(centerX,0,centerX,getHeight(),ink);
        c.drawLine(0,centerY,getWidth(),centerY,ink);
        for(int i=0;i<tracks.length();i++){
            JSONObject track=at(tracks,i),step=poses[i];
            if(step==null)continue;
            int tint=color(track.optString("kind"));
            JSONObject intent=step.optJSONObject("intent");
            area(c,step.optJSONObject("area"),tint,intent==null?0:intent.optDouble("inner",0),zoneAlpha);
            if("player".equals(track.optString("kind"))||"enemy".equals(track.optString("kind"))){
                outline((tint&0xffffff)|0x99000000,1.8f);
                JSONObject last=step;
                for(int j=frame-3;j>=Math.max(0,frame-90);j-=3){
                    JSONObject before=atFrame(track,j);
                    if(before==null)break;
                    c.drawLine(px(last),py(last),px(before),py(before),ink);
                    last=before;
                }
            }
        }
        List<JSONObject> strikesNow=strikes.at(frame);
        int hitAlpha=Math.min(44,96/Math.max(1,strikesNow.size()));
        for(JSONObject attack:strikesNow)
            area(c,attack.optJSONObject("shape"),attack.optBoolean("hostile")?FOE:ALLY,attack.optDouble("inner",0),hitAlpha);
        groupCount=0;
        for(int i=0;i<tracks.length();i++){
            JSONObject t=at(tracks,i),step=poses[i];
            if(step==null)continue;
            if(groupPicked!=null)addToGroup(t,step);
            if("enemy".equals(t.optString("kind")))target(c,step);
        }
        if(ruler!=null)ruler.draw(c,this);
        for(int i=tracks.length()-1;i>=0;i--){
            JSONObject track=at(tracks,i),step=poses[i];
            if(step!=null)marker(c,track,step);
        }
        badges(c);
        fill(0xffd6eaef);ink.setTextAlign(Paint.Align.LEFT);ink.setTextSize(density*11);
        c.drawText("F"+frame+"    ↑ Y    → X",10*density,18*density,ink);
        ink.setTextAlign(Paint.Align.RIGHT);c.drawText("每格 "+meters+" 米",getWidth()-10*density,18*density,ink);
    }
    @Override public boolean onTouchEvent(MotionEvent e){
        pinch.onTouchEvent(e);
        switch(e.getActionMasked()){
            case MotionEvent.ACTION_DOWN:
                getParent().requestDisallowInterceptTouchEvent(true);
                moved=false;touchX=e.getX();touchY=e.getY();break;
            case MotionEvent.ACTION_MOVE:
                if(!pinch.isInProgress()&&e.getPointerCount()==1){
                    float dx=e.getX()-touchX,dy=e.getY()-touchY;
                    if(moved||Math.hypot(dx,dy)>density*4){
                        moved=true;camera.offsetX+=dx;camera.offsetY+=dy;touchX=e.getX();touchY=e.getY();invalidate();
                    }
                }
                break;
            case MotionEvent.ACTION_POINTER_DOWN:
                moved=true;break;
            case MotionEvent.ACTION_POINTER_UP:
                moved=true;
                int next=e.getActionIndex()==0?1:0;
                if(next<e.getPointerCount()){touchX=e.getX(next);touchY=e.getY(next);}
                break;
            case MotionEvent.ACTION_CANCEL:
                moved=false;getParent().requestDisallowInterceptTouchEvent(false);break;
            case MotionEvent.ACTION_UP:
                getParent().requestDisallowInterceptTouchEvent(false);
                if(!moved){performClick();select(e.getX(),e.getY());}break;
        }
        return true;
    }
    @Override public boolean performClick(){super.performClick();return true;}
    void select(float x,float y){
        if(picked==null&&ruler==null)return;
        JSONObject nearest=null;
        double distance=30*density;
        for(int i=0;i<tracks.length();i++){
            JSONObject t=at(tracks,i),p=atFrame(t,frame);
            if(p==null)continue;
            double d=Math.hypot(x-px(p),y-py(p));
            if(d<distance){distance=d;nearest=t;}
        }
        if(ruler!=null&&ruler.mode!=FieldRuler.OFF){ruler.tap(this,x,y,nearest);return;}
        if(groupPicked!=null){
            for(int i=0;i<groupCount;i++){
                Group g=groups.get(i);
                if(g.objects.size()<2)continue;
                boolean badge=Math.hypot(x-g.badgeX,y-g.badgeY)<14*density;
                if(badge||g.objects.contains(nearest)){
                    groupPicked.accept(new ArrayList<>(g.objects));return;
                }
            }
        }
        if(nearest!=null&&picked!=null)picked.accept(nearest);
    }
}
