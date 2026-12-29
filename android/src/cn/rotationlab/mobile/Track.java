package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.view.MotionEvent;
import android.view.View;
import android.widget.EditText;
import android.widget.LinearLayout;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Inputs are authored as replayable frame requests, never as simulated outcomes. */
final class Track extends Panel {
    Track(Lab lab){super(lab);}
    JSONObject input(){return o(plan(),"interactive");}
    static final String[] SWEEP={"mode","beam","fire","overdrive","waterInterval","width","length","originalOffset","perWave","waterFinish"};
    static final String[] SIGHT={"mark","stream","volley","markRadius","markAngle","volleyRadius","volleyAngle"};
    // Two independent documents can carry the same unknown key. Only move the fields we expose.
    static void transfer(JSONObject dest,JSONObject source,String[] keys){
        for(String k:keys)put(dest,k,source.opt(k));
    }
    static void preserveDefaults(JSONObject result,JSONObject original,JSONObject defaults){
        for(String k:keys(defaults)){
            if(!original.isNull(k))continue;
            Object a=result.opt(k),b=defaults.opt(k);
            boolean same=a instanceof Number&&b instanceof Number?
                    ((Number)a).doubleValue()==((Number)b).doubleValue():b.equals(a);
            if(same)put(result,k,original.opt(k));
        }
    }
    void show(){
        Sheet s=new Sheet("交互输入");
        s.option("逐步试演","停在下一击，试走位或退回上个停点",()->new LiveTrial(lab).show());
        s.option(lab.track()?"交互排轴已开启":"开启交互排轴","设置起始队员、种子和循环间隔",this::setup);
        if(lab.track()){
            s.option("调整输入帧","拖动或逐帧微调动作、走位和转向",()->new FrameAdjust(lab,-1).choose());
            s.body.addView(note("每秒 60 帧。点动作可指定请求帧或绑定走位。未指定请求帧的动作按顺序执行。"));
            s.option("添加移动","点选方向，设置步行或冲刺",()->gesture("moves",-1,null));
            s.option("添加朝向","手动、自动或锁定目标",()->gesture("aims",-1,null));
            s.option("扫动与取景","设置取样方式、射线宽度和锁定",this::sweep);
            s.option("目标位置","独立布置每个目标的位置和半径",lab.enemy::layout);
            for(String key:new String[]{"moves","aims"}){
                JSONArray list=a(input(),key);
                if(list.length()==0)continue;
                s.body.addView(title((key.equals("moves")?"移动":"朝向")+" · "+list.length()+" 条"));
                int n=Math.min(60,list.length());
                for(int i=0;i<n;i++){
                    int index=i;
                    JSONObject g=at(list,i);
                    s.option(when(g),describe(key,g),()->gesture(key,index,null));
                }
                if(n<list.length())s.option("检索全部 "+list.length()+" 条","按帧、绑定和内容搜索",()->{
                    new ResultTable(lab,"交互记录",list.length(),i->new Choice(""+i,when(at(list,i)),
                            describe(key,at(list,i))),i->gesture(key,i,null)).show();
                });
            }
            s.option("校验输入展开结果","查看动作与手势的实际提交结构",()->lab.request(obj("cmd","track","plan",plan()),
                    "正在展开输入…",value->details("交互输入",pretty(value))));
        }
        s.option("打开随包练习","先试双桩走位或分离目标",lab.library::examples);
        s.show();
    }
    String when(JSONObject g){
        String base=!str(g,"bind","").isEmpty()?"绑定 "+g.optString("bind")+" +"+g.optInt("offset")+" 帧":"F"+g.optInt("at");
        return base+" · "+g.optInt("duration")+" 帧";
    }
    String describe(String key,JSONObject g) {
        if(key.equals("moves"))return "stop".equals(g.optString("kind"))?"停止移动":
                ("dash".equals(g.optString("mode"))?"冲刺":"步行")+"  ("+g.optString("x")+", "+g.optString("y")+")";
        return chosen(aimKinds(),g.optString("kind","manual"))+"   "+g.optDouble("angle",0)+"° → 转 "+g.optDouble("turn",0)+"°";
    }
    List<Choice> aimKinds(){return choices("manual","手动朝向","auto","自动朝向","target","目标锁定","relative","相对目标");}
    void setup(){
        JSONObject draft=obj("enabled",lab.track()||plan().isNull("interactive"),"initial",input().optInt("initial"),
                "cycleFrames",input().optInt("cycleFrames"),"seed",plan().optLong("fixedSeed",74581));
        Form f=new Form("交互排轴",draft);
        f.check("enabled","使用交互输入轨道",true);
        f.select("initial","起始队员",lab.memberChoices());
        f.number("seed","固定种子",1,4294967295L,true);
        f.integer("cycleFrames","循环间隔帧",0,36000);
        f.hint("关闭时保留轨道数据。开启后可在每步指定请求帧和输入缓冲，移动与方向可按帧指定，也可绑定动作。");
        f.checked("保存交互设置",v->{
            if(v.optBoolean("enabled")&&plan().optBoolean("custom"))throw new IllegalArgumentException("请先关闭自定义脚本。");
            JSONObject p=cloneObj(plan());
            put(p,"fixedSeed",v.remove("seed"));
            put(v,"version",1);
            put(v,"initial",v.optInt("initial"));
            JSONObject inputs=o(p,"interactive");
            preserveDefaults(v,inputs,obj("initial",0,"cycleFrames",0,"enabled",true));
            overlay(inputs,v);
            put(p,"interactive",inputs);
            return p;
        },()->{if(lab.track())show();});
    }
    void bind(int index){
        Sheet s=new Sheet("绑定第 "+(index+1)+" 步");
        String sid=str(at(steps(),index),"sid","row_"+index);
        s.option("移动","在动作开始后触发",()->gesture("moves",-1,sid));
        s.option("朝向","在动作开始后转向",()->gesture("aims",-1,sid));
        s.show();
    }
    void gesture(String key,int index,String bind){
        boolean moving="moves".equals(key);
        JSONObject original=at(a(input(),key),index);
        boolean bound=bind!=null || !str(original,"bind","").isEmpty();
        JSONObject defaults=moving?obj("duration",0,"kind","move","mode","walk","x",0,"y",1)
                :obj("duration",0,"kind","manual","angle",0,"turn",0,"limit",0,"loss","pause");
        if(bound)put(defaults,"at",0);
        JSONObject initial=cloneObj(original);
        for(String k:keys(defaults))if(initial.isNull(k))put(initial,k,defaults.opt(k));
        if(index<0){
            put(initial,"id",Rotation.uid());
            if(!bound)put(initial,"at",1);
            if(moving)put(initial,"duration",30);
        }
        if(bind!=null)put(initial,"bind",bind);
        Form f=new Form(moving?"移动输入":"朝向输入",initial);
        List<Choice> bindings=choices("","固定帧");
        for(int i=0;i<steps().length();i++){
            JSONObject step=at(steps(),i);
            int who=step.optInt("who");
            bindings.add(new Choice(str(step,"sid","row_"+i),"第 "+(i+1)+" 步 · "+name(who),
                    lab.actionName(actor(who),step.optString("key"))).colored(name(who),lab.actorElement(actor(who))));
        }
        f.select("bind","触发方式",bindings);
        f.number("at","固定开始帧",0,36000,true,true);
        f.number("offset","绑定偏移帧",0,36000,true,true);
        f.integer("duration","持续帧数",0,36000);
        if(moving)f.select("kind","操作",choices("move","移动","stop","停止"));
        else f.select("kind","操作",aimKinds());
        f.hint("点按或拖动圆盘选择方向，向上为正 Y，向右为正 X。也可直接填写数值。");
        EditText[] fields=new EditText[2];
        Pad pad=new Pad(moving?initial.optDouble("x",0):Math.sin(Math.toRadians(initial.optDouble("angle",0))),
                moving?initial.optDouble("y",1):Math.cos(Math.toRadians(initial.optDouble("angle",0))));
        pad.changed=()->{
            if(moving){
                fields[0].setText(num(pad.x));fields[1].setText(num(pad.y));
            }else fields[0].setText(num(Math.toDegrees(Math.atan2(pad.x,pad.y))));
        };
        f.body.addView(pad,size(-1,dp(164)));
        if(moving){
            fields[0]=f.number("x","方向 X",-10000,10000,false);
            fields[1]=f.number("y","方向 Y",-10000,10000,false);
            f.select("mode","移动方式",choices("walk","步行","dash","冲刺"));
            f.number("speed","基础速度 · 米/秒",.01,30,false,true);
            f.hint("速度留空时按移动方式取值，步行每秒 5 米，冲刺每秒 10 米。");
        }else{
            fields[0]=f.number("angle","起始朝向 °",-360000,360000,false);
            f.number("turn","转动角度 °",-36000,36000,false);
            f.number("limit","每帧最大转角 °",0,3600,false);
            f.number("target","锁定目标槽",1,256,true,true);
            f.number("instance","目标实例",0,2147483647,true,true);
            f.select("loss","目标失效",choices("pause","暂停","nearest","最近目标","hold","保持","skip","跳过"));
        }
        if(index>=0)flex(f.sheet.footer,danger("移除",()->{
            f.sheet.close();
            edit(p->a(o(p,"interactive"),key).remove(index));
        }));
        f.checked("保存输入",g->{
            if(str(g,"bind","").isEmpty()){
                g.remove("bind");g.remove("offset");
                if(g.optInt("at")<1)throw new IllegalArgumentException("固定帧从第 1 帧开始。");
            }
            if(!moving&&("target".equals(g.optString("kind"))||"relative".equals(g.optString("kind")))&&!g.has("target"))
                throw new IllegalArgumentException("锁定时请填写目标槽。");
            JSONObject p=cloneObj(plan()),t=o(p,"interactive");
            if(index>=0){
                if(moving&&!"stop".equals(g.optString("kind"))){defaults.remove("x");defaults.remove("y");}
                preserveDefaults(g,original,defaults);
            }
            JSONArray list=a(t,key);
            if(index>=0)set(list,index,g);else list.put(g);
            put(t,key,list);
            return p;
        });
    }
    void sweep(){
        JSONObject s=obj();
        transfer(s,o(input(),"sweep"),SWEEP);
        transfer(s,o(input(),"sight"),SIGHT);
        if(s.isNull("mode"))put(s,"mode","original");
        Form f=new Form("扫动与取景",s);
        f.select("mode","扫动模式",choices("original","原始判定","sample","逐帧取样","swept","扫动覆盖"));
        f.number("beam","水流有效帧",1,60,true,true);
        f.number("fire","火焰有效帧",1,60,true,true);
        f.number("overdrive","过载有效帧",1,60,true,true);
        f.number("waterInterval","同目标间隔帧",1,600,true,true);
        f.number("width","射线宽度 · 米",.1,30,false,true);
        f.number("length","射线长度 · 米",.1,100,false,true);
        f.check("originalOffset","沿用原始偏移",false);
        f.check("perWave","逐段取样",false);
        f.check("waterFinish","自然收招判定",false);
        f.group("取景与锁定");
        f.select("mark","标记取景",choices("","原始判定","sample","逐帧取样","swept","扫动覆盖"));
        f.select("stream","方向流",choices("","原始判定","fixed","固定","dynamic","动态"));
        f.check("volley","击发时锁定",false);
        f.number("markRadius","标记半径",.1,120,false,true);
        f.number("markAngle","标记视角",.1,360,false,true);
        f.number("volleyRadius","多重瞄准半径",.1,120,false,true);
        f.number("volleyAngle","多重瞄准视角",.1,360,false,true);
        f.checked("应用设置",v->{
            JSONObject p=cloneObj(plan()),t=o(p,"interactive"),sweep=o(t,"sweep"),sight=o(t,"sight");
            preserveDefaults(v,sweep,obj("mode","original"));
            transfer(sweep,v,SWEEP);
            transfer(sight,v,SIGHT);
            if(sweep.length()>0||t.has("sweep"))put(t,"sweep",sweep);
            if(sight.length()>0||t.has("sight"))put(t,"sight",sight);
            return p;
        });
    }
    final class Pad extends View {
        final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
        double x,y;
        Runnable changed;
        Pad(double x,double y){super(host);this.x=x;this.y=y;setContentDescription("方向盘，也可在下方输入");}
        @Override protected void onDraw(Canvas c) {
            float cx=getWidth()/2f,cy=getHeight()/2f,r=Math.min(cx,cy)-dp(10);
            ink.setColor(MINT);ink.setStyle(Paint.Style.FILL);c.drawCircle(cx,cy,r,ink);
            ink.setColor(0xff79b7a8);ink.setStrokeWidth(dp(1));
            c.drawLine(cx-r,cy,cx+r,cy,ink);c.drawLine(cx,cy-r,cx,cy+r,ink);
            ink.setColor(PRIMARY);ink.setStrokeWidth(dp(3));
            double length=Math.max(.01,Math.hypot(x,y));
            float u=cx+(float)(r*x/length),v=cy-(float)(r*y/length);
            c.drawLine(cx,cy,u,v,ink);
            c.drawCircle(u,v,dp(8),ink);c.drawCircle(cx,cy,dp(4),ink);
        }
        @Override public boolean onTouchEvent(MotionEvent e) {
            if(e.getAction()==MotionEvent.ACTION_DOWN)getParent().requestDisallowInterceptTouchEvent(true);
            if(e.getAction()==MotionEvent.ACTION_UP){performClick();return true;}
            if(e.getAction()==MotionEvent.ACTION_CANCEL)return true;
            double a=e.getX()-getWidth()/2d,b=getHeight()/2d-e.getY(),r=Math.hypot(a,b);
            if(r>dp(6)){x=a/r;y=b/r;invalidate();changed.run();}
            return true;
        }
        @Override public boolean performClick(){super.performClick();return true;}
    }
}
