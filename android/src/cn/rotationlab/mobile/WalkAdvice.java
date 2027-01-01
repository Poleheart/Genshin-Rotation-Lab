package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** Reuse the same two walk inputs in every paired trial. Never rewrite the open plan. */
final class WalkAdvice extends Panel {
    private final JSONObject source;
    private final Sheet sheet;
    private JSONObject settings=obj("samples",3,"budget",6);

    WalkAdvice(Lab lab,JSONObject source,Sheet sheet){
        super(lab);
        this.source=source;
        this.sheet=sheet;
    }
    void show(){configure();sheet.show();}
    private void clear(){
        sheet.body.removeAllViews();
        sheet.footer.removeAllViews();
        sheet.scroll.scrollTo(0,0);
    }
    private void configure(){
        clear();
        sheet.heading.setText("分析当前排轴");
        add(sheet.body,title("交互排轴 · 走位复核"),
                teamLabel(label(source.optString("title","当前排轴"),15,INK,true),source),
                note("交互排轴含固定帧或绑定输入。逐步试演可以核对出手和走位，复核走位会在空闲时段试插横移和回位。"),
                item(settings.optInt("samples")+" 组种子 · 试算预算 "+settings.optInt("budget"),
                        "首组种子 "+(source.isNull("fixedSeed")?74581:source.optLong("fixedSeed"))+" · 每组重放同一走位","设置",this::edit),
                note("逐组核对同一段攻击、实际位移、回位与掉招。保留已有输入。若原模型没有主动攻击，另用自主行为试算。"));
        flex(sheet.footer,button("逐步试演",()->{sheet.close();new LiveTrial(lab).show();}));
        sheet.pending("复核走位",this::run);
    }
    private void edit(){
        Form f=new Form("走位复核设置",settings);
        f.integer("samples","复测种子组数",1,3);
        f.integer("budget","行为与走位试算预算",3,8);
        f.hint("每个方向都要逐组复算。先试一组可缩短等待时间，单组通过只适用于所选种子。");
        f.save("确认设置",value->{settings=value;configure();});
    }
    private void run(){
        JSONObject options=obj("goal","走位规避","focus","encounter","samples",settings.optInt("samples"),"budget",settings.optInt("budget"));
        lab.request(obj("cmd","rotation-advice","plan",source,"settings",options),"正在逐组核对走位…",value->{
            if(sheet.dialog.isShowing())result((JSONObject)value);
        });
    }
    private static String mode(String key){
        return "auto".equals(key)?"自主行为":"fixed".equals(key)?"固定轴":"原模型";
    }
    private static String delta(double n){return (n>0?"+":"")+num(n);}
    private void result(JSONObject report){
        JSONObject summary=o(report,"summary"),row=null;
        JSONArray rows=a(report,"rows");
        if(!summary.optBoolean("previewOnly")||!"encounter".equals(summary.optString("focus"))||
                rows.length()==0||summary.optInt("rows",-1)!=rows.length())
            throw new IllegalArgumentException("这次走位复核缺少完整结果，请重试。");
        for(int i=0;i<rows.length();i++)if(o(at(rows,i),"survival").has("walk")){row=at(rows,i);break;}
        if(row==null)row=at(rows,0);
        JSONObject survival=o(row,"survival"),walk=o(survival,"walk");
        JSONArray trials=a(walk,"trials");
        clear();
        LinearLayout box=sheet.body;
        sheet.heading.setText("走位复核");
        add(box,label(summary.optString("advice"),15,INK,true),space(6));
        if(trials.length()>0){
            pair(box,mode(walk.optString("mode"))+" · 走位通过",walk.optInt("passed")+"/"+walk.optInt("samples")+" 组");
            pair(box,"避开同一击 / 已回位",walk.optInt("verifiedCount")+" 组 / "+walk.optInt("returnedCount")+" 组");
            for(int i=0;i<trials.length();i++){
                JSONObject t=at(trials,i);
                String frames=t.optBoolean("verified")?"F"+t.optInt("frame")+" 命中 → F"+t.optInt("miss")+" 落空":"未核实同一段";
                String loss=t.isNull("deltaLost")?"":" · 扣血变化 "+delta(t.optDouble("deltaLost"));
                box.addView(item("种子 "+t.optLong("seed")+" · "+frames,trialDescription(t)+loss,t.optBoolean("passed")?"通过":"待查",
                        ()->trialEvidence(walk,t)));
            }
            if(!canSave(walk))box.addView(warn("尚未满足全部另存条件。请查看逐组证据中的代价、缺失记录或场景限制。"));
            else box.addView(note("副本采用"+mode(walk.optString("mode"))+"，固定首组种子 "+walk.optLong("seed")+"，单次模拟。原方案保持不变。"));
        }else if(!walk.optString("text").isEmpty())box.addView(note(walk.optString("text")));
        String evidence=walk.optString("text",survival.optString("text"));
        if(!evidence.isEmpty())box.addView(soft("查看各方向与逐组证据",()->details("逐组证据",evidence)));
        String scene=row.optString("detail");
        if(!scene.isEmpty())box.addView(soft("查看敌人击破与原轴生存记录",()->details("原轴生存记录",scene+"\n\n"+survival.optString("text"))));
        flex(sheet.footer,button("调整条件",this::configure));
        if(canSave(walk))sheet.pending("另存走位副本",()->{
            JSONObject copy=copyOf(source,walk);
            lab.request(obj("cmd","check","plan",copy),"核对走位和原有输入…",ok->{
                if(sheet.dialog.isShowing())host.export(copy.optString("title","排轴")+"-走位复核.json",pretty(copy));
            });
        });
        else sheet.pending("同条件复算",this::run);
    }
    private void trialEvidence(JSONObject w,JSONObject t){
        Sheet detail=new Sheet("逐组证据 · "+t.optLong("seed"));
        LinearLayout box=detail.body;
        box.addView(title(w.optString("name","走位复核")+" · "+(t.optBoolean("passed")?"通过":"待查")));
        if(!t.optString("reason").isEmpty())box.addView(warn(t.optString("reason")));
        if(t.optBoolean("verified")){
            pair(box,"锁定 / 原命中 / 落空","F"+t.optInt("lock")+" / F"+t.optInt("frame")+" / F"+t.optInt("miss"));
            pair(box,"来袭","目标 "+t.optInt("enemySlot")+" · 第 "+t.optInt("part")+" 段");
        }
        if(!t.isNull("travel")&&!t.isNull("backTravel")){
            pair(box,"F"+t.optInt("outAt")+" 横移",num(t.optDouble("travel"))+" 米");
            pair(box,"F"+t.optInt("backAt")+" 反向走",num(t.optDouble("backTravel"))+" 米");
            pair(box,"F"+t.optInt("end")+" 回位偏差",num(t.optDouble("offset"))+" 米");
        }
        if(!t.isNull("deltaLost")){
            pair(box,"扣血变化",delta(t.optDouble("deltaLost")));
            pair(box,"DPS 变化",delta(t.optDouble("deltaDps")));
            pair(box,"掉招 / 推迟 / 少命中",t.optInt("dropped")+" / "+t.optInt("delayed")+" / "+t.optInt("fewerHits"));
            JSONObject change=o(t,"firstChange");
            if(change.length()>0)pair(box,"首处变化",change.optString("reason")+
                    (change.isNull("from")?"":" · F"+change.optInt("from"))+(change.isNull("to")?"":" → F"+change.optInt("to")));
        }
        JSONArray warnings=a(t,"newWarnings");
        for(int i=0;i<warnings.length();i++)box.addView(warn(warnings.optString(i)));
        box.addView(soft("核对全部种子和其他方向",()->details("逐组证据",w.optString("text"))));
        detail.show();
    }
    private static String trialDescription(JSONObject t){
        if(t.optInt("dropped")>0)return "掉招 "+t.optInt("dropped")+" 次";
        if(t.optInt("delayed")>0)return "出手推迟 "+t.optInt("delayed")+" 次";
        if(!t.optBoolean("passed"))return t.optString("reason","检查代价");
        return "回位偏差 "+num(t.optDouble("offset"))+" 米";
    }
    static boolean canSave(JSONObject w){
        int n=w.optInt("samples");
        JSONArray trials=a(w,"trials"),seeds=a(w,"seeds");
        if(!w.optBoolean("eligible")||n<1||n>3||trials.length()!=n||seeds.length()!=n||
                w.optInt("passed")!=n||w.optInt("verifiedCount")!=n||w.optInt("returnedCount")!=n||
                a(w,"moves").length()!=2||w.optLong("seed",-1)!=seeds.optLong(0,-2)||
                !("auto".equals(w.optString("mode"))||"fixed".equals(w.optString("mode"))))return false;
        for(int i=0;i<n;i++){
            JSONObject t=at(trials,i);
            if(!t.optBoolean("passed")||!t.optBoolean("verified")||!t.optBoolean("returned")||t.optBoolean("tradeoff")||
                    t.optLong("seed",-1)!=seeds.optLong(i,-2)||t.optInt("dropped")>0||t.optInt("delayed")>0||
                    !(t.optDouble("travel")>=.1&&t.optDouble("backTravel")>=.1&&t.optDouble("offset")<=.05)||
                    t.isNull("miss")||t.isNull("frame")||t.optInt("miss")<t.optInt("frame")||
                    t.optInt("outAt",-1)!=w.optInt("outAt",-2)||t.optInt("backAt",-1)!=w.optInt("backAt",-2)||
                    t.optInt("miss")>=t.optInt("backAt"))return false;
        }
        return true;
    }
    static JSONObject copyOf(JSONObject source,JSONObject w){
        if(!canSave(w)||source.optJSONObject("interactive")==null||
                (!source.isNull("fixedSeed")&&source.optLong("fixedSeed")!=w.optLong("seed")))
            throw new IllegalArgumentException("走位复核记录与原方案不一致。");
        JSONObject copy=cloneObj(source),track=o(copy,"interactive"),enemy=o(copy,"enemyBehavior");
        JSONArray moves=a(track,"moves");
        for(int i=0;i<2;i++){
            JSONObject move=at(a(w,"moves"),i);
            if(!"move".equals(move.optString("kind"))||!"walk".equals(move.optString("mode"))||
                    move.optInt("at",-1)!=w.optInt(i==0?"outAt":"backAt",-2)||move.optInt("duration")<=0)
                throw new IllegalArgumentException("这次复核缺少完整的横移或回位记录。");
            moves.put(cloneObj(move));
        }
        put(track,"moves",moves);
        put(enemy,"mode",w.optString("mode"));put(copy,"enemyBehavior",enemy);
        put(copy,"fixedSeed",w.optLong("seed"));put(copy,"iterations",1);
        return copy;
    }
}
