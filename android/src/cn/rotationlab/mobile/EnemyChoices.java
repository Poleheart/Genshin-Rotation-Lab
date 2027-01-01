package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.function.IntConsumer;

import static cn.rotationlab.mobile.J.*;

/** Read exactly the decisions emitted by the simulator. Never reconstruct
 * candidates from the currently selected team, scene or enemy blueprint. */
final class EnemyChoices extends Panel {
    private final JSONArray rows;
    private final String[] people;
    private final IntConsumer seek,field;
    private final String jump;

    EnemyChoices(Lab lab,JSONArray rows,JSONObject source,String jump,IntConsumer seek,IntConsumer field) {
        super(lab);
        this.rows=rows;
        this.seek=seek;
        this.field=field;
        this.jump=jump;
        // Resolve actors now, while the snapshot is current. Table search can run in the background.
        JSONArray team=source==null?arr():a(source,"team");
        people=new String[team.length()];
        for(int i=0;i<people.length;i++)people[i]=lab.name(at(team,i));
    }

    // The compact driver returns changes only since the last accepted checkpoint.
    // Rewinding to a checkpoint replaces its final delta instead of appending twice.
    static final class History {
        private final ArrayList<JSONArray> parts=new ArrayList<>();
        void accept(int depth,JSONObject reply) {
            if(depth>parts.size())throw new IllegalStateException("选招停点缺失，请重新开始试演。");
            while(parts.size()>depth)parts.remove(parts.size()-1);
            parts.add(a(reply,"enemyDecisions"));
        }
        JSONArray rows(){
            JSONArray all=arr();
            for(JSONArray part:parts)for(int i=0;i<part.length();i++)all.put(at(part,i));
            return all;
        }
        JSONArray latest(){
            for(int i=parts.size()-1;i>=0;i--)if(parts.get(i).length()>0)return parts.get(i);
            return arr();
        }
    }

    static String overview(JSONArray rows){
        int starts=0,waits=0,movement=0,poise=0;
        for(int i=0;i<rows.length();i++){
            switch(group(at(rows,i))){
                case "起手": starts++;break;
                case "走位": movement++;break;
                case "等待": waits++;break;
                case "韧性": poise++;break;
            }
        }
        return "起手 "+starts+" 次   走位 "+movement+" 次   等待 "+waits+" 次"+
                (poise>0?"   韧性 "+poise+" 条":"")+
                (starts+waits+movement+poise<rows.length()?" · 已达记录上限":"");
    }

    private static String group(JSONObject d){
        if(d.optInt("slot")==0)return "";
        switch(d.optString("state")){
            case "起手":return "起手";
            case "韧性":return "韧性";
            case "接近":case "拉开距离":case "转身":case "回到场中":case "返回出生点":return "走位";
            default:return "等待";
        }
    }

    private static String heading(JSONObject d){
        String move=str(d,"name","");
        return "F"+d.optInt("frame")+" · "+str(d,"state","观察")+(move.isEmpty()?"":" · "+move);
    }

    private String focus(JSONObject d){
        int who=d.optInt("actor",-1);
        String lure=str(d,"focus","");
        if(!lure.isEmpty())return "诱敌物".equals(lure)?lure:"诱敌物 "+lure;
        if(who<0)return "前台未知";
        return "前台 "+member(who+1);
    }

    private String member(int slot){
        return slot>0&&slot<=people.length?people[slot-1]:"队员 "+slot;
    }

    private static String tracking(JSONObject t){
        return t.optString("status")+" · "+t.optString("reason")+" · 自 F"+t.optInt("since")+
                ("确认中".equals(t.optString("status"))?"，F"+t.optInt("ready")+" 确认":"")+
                (t.optInt("leader")>0?" · 跟随 "+t.optInt("leader")+" 号索敌":"");
    }
    private static String draw(JSONObject d){
        JSONObject s=o(d,"selection");
        String title="第 "+s.optInt("ordinal")+" 招"+("起手".equals(d.optString("state"))?"":"预选")+" · ";
        if(s.optInt("total")==0)return title+"暂无可用招式";
        if(s.optBoolean("fallback"))return title+"启用兜底";
        return title+(s.optInt("draw")==0?"同级仅一招可用":"同级权重合计 "+s.optInt("total")+"，抽中 "+s.optInt("draw")+" 号");
    }
    private static String poise(JSONObject p){
        return "韧性 "+num(p.optDouble("before"))+" → "+num(p.optDouble("after"))+" / "+num(p.optDouble("limit"));
    }
    private String evidence(JSONObject d){
        JSONObject p=d.optJSONObject("poise"),t=d.optJSONObject("targeting");
        if(p!=null)return d.optString("why")+" · "+poise(p);
        if(d.has("selection"))return draw(d);
        return d.optString("why")+(t==null?"":" · "+tracking(t));
    }

    private void mechanics(LinearLayout body,JSONObject d){
        JSONObject t=d.optJSONObject("targeting"),p=d.optJSONObject("poise");
        if(t!=null){
            pair(body,"索敌",tracking(t));
            pair(body,"保持距离",num(t.optDouble("near"))+"–"+distance(t,"far"));
            pair(body,"移动 / 脱战余量",distance(t,"moveMargin")+" / "+distance(t,"sightMargin"));
            JSONObject cast=t.optJSONObject("cast");
            if(cast!=null){
                int slot=cast.optInt("aimSlot");
                pair(body,cast.optBoolean("locked")?"本招已锁定":"本招瞄准",slot>0?member(slot):"诱敌物");
                pair(body,"最后转向 / 判定开始","F"+cast.optInt("lockAt")+" / F"+cast.optInt("strikeAt"));
            }
        }
        if(d.has("selection"))body.addView(label(draw(d),14,PRIMARY,true));
        if(p==null)return;
        body.addView(label(poise(p),15,PRIMARY,true));
        if(p.optInt("source")>0){
            pair(body,"削韧来源",member(p.optInt("source")));
            pair(body,"招式削韧 / 实际扣除",num(p.optDouble("input"))+" / "+
                    num(p.optDouble("before")-p.optDouble("after")));
        }else body.addView(note("韧性已回满，其他控制效果仍可生效。"));
        if(p.has("armorEnd"))body.addView(note("霸体保护至 F"+(p.optInt("armorEnd")-1)+"，F"+
                p.optInt("armorEnd")+" 起可削韧。生命伤害独立结算。"));
        if(p.has("regen"))body.addView(note((p.has("regenAt")?"从 F"+(p.optInt("regenAt")+1)+" 起，":"")+
                "每秒恢复 "+num(p.optDouble("regen"))+" 点韧性。再次削韧会重新计时。"));
        if(p.has("brokenUntil"))body.addView(note("硬直至 F"+(p.optInt("brokenUntil")-1)+"，F"+
                p.optInt("brokenUntil")+" 恢复全部韧性。"));
        if(p.has("cooldownEnd"))body.addView(note("本招冷却保留至 F"+p.optInt("cooldownEnd")+"。"));
    }

    private static String subject(JSONObject d){
        String name=str(d,"enemy","");
        return "目标 "+d.optInt("slot")+(name.isEmpty()||name.equals("目标 "+d.optInt("slot"))?"":" · "+name);
    }
    private static String distance(JSONObject d,String key){return num(d.optDouble(key,0))+" 米";}
    private static String previous(JSONObject d){
        if(d.optString("previous").isEmpty())return "";
        return d.optString("previous")+" · "+d.optString("result")+" · F"+d.optInt("ended")+" 结束";
    }

    private static String conditions(JSONObject move){
        ArrayList<String> terms=new ArrayList<>();
        JSONObject strategy=move.optJSONObject("strategy"),order=move.optJSONObject("command");
        if(strategy!=null){
            terms.add(strategy.optBoolean("fallback")?"仅作兜底":"同级权重 "+strategy.optInt("weight"));
            if(strategy.optBoolean("avoidRepeat"))terms.add("禁止连用");
            if(strategy.optBoolean("filtered"))terms.add("有策略条件");
            if(strategy.optBoolean("inPool"))terms.add("已入选");
        }
        if(order!=null){
            int sent=order.optInt("sent",-1),delay=order.optInt("delay"),span=order.optInt("window");
            terms.add("指挥招式 "+order.optInt("leader")+" 号「"+order.optString("name")+"」"+
                    (sent<0?"延迟 "+delay+" 帧，窗口 "+span+" 帧":
                    "F"+sent+" 起手，响应窗口 F"+(sent+delay)+"–F"+(sent+delay+span-1))+" · "+order.optString("state"));
        }
        if(move.optInt("stage")>0)terms.add("阶段 "+move.optInt("stage"));
        switch(str(move,"gate","")){
            case "shield":terms.add("有盾");break;
            case "clear":terms.add("无盾");break;
            case "mechanism":terms.add("机制中");break;
            case "normal":terms.add("非机制期");break;
            case "weak":terms.add("虚弱期");break;
        }
        if(move.optDouble("hpBelow",0)>0)terms.add("生命低于 "+num(move.optDouble("hpBelow"))+"%");
        if(!move.optString("after").isEmpty()){
            terms.add("接「"+move.optString("after")+"」"+move.optString("outcome"));
            if(move.optInt("window")>0)terms.add("衔接窗口 "+move.optInt("window")+" 帧");
        }
        if(move.optInt("focusFrames")>0)
            terms.add("目标保持 "+move.optInt("held")+" / "+move.optInt("focusFrames")+" 帧");
        if(move.optInt("restFrames")>0)terms.add("收招后间隔 "+move.optInt("restFrames")+" 帧");
        if(move.optInt("streakLimit")>0)
            terms.add("连续 "+move.optInt("streak")+" / "+move.optInt("streakLimit")+" 次，记忆 "+move.optInt("streakFrames")+" 帧");
        return android.text.TextUtils.join("  ·  ",terms);
    }

    private Choice choice(int i){
        JSONObject d=at(rows,i);
        String reason=d.optString("why");
        if(d.optInt("slot")==0)return new Choice(""+i,heading(d),reason);
        StringBuilder search=new StringBuilder(previous(d)).append(' ').append(reason);
        if(d.has("poise")&&o(d,"poise").optInt("source")>0)search.append(' ').append(member(o(d,"poise").optInt("source")));
        JSONArray moves=a(d,"moves");
        for(int j=0;j<moves.length();j++){
            JSONObject m=at(moves,j);
            search.append(' ').append(m.optString("name")).append(' ').append(m.optString("node"))
                    .append(' ').append(m.optString("why")).append(' ').append(conditions(m));
        }
        String description=subject(d)+" · "+focus(d)+" · "+distance(d,"distance")+"\n"+evidence(d);
        return new Choice(""+i,heading(d),description,search.toString(),group(d));
    }

    void show(){
        new ResultTable(lab,"敌人选招",rows.length(),this::choice,
                (index,leave)->detail(at(rows,index),leave)).groups("起手","走位","等待","韧性").show();
    }

    // Rows are sorted by frame, including multiple members choosing on the same frame.
    private int last(int frame){
        int lo=0,hi=rows.length();
        while(lo<hi){
            int mid=(lo+hi)>>>1;
            if(at(rows,mid).optInt("frame")<=frame)lo=mid+1;else hi=mid;
        }
        return lo-1;
    }

    String summary(int frame){
        int i=last(frame);
        if(i<0)return "还没有选招记录";
        JSONObject d=at(rows,i);
        if(d.optInt("slot")==0)return d.optString("why");
        int first=i;
        while(first>0&&at(rows,first-1).optInt("frame")==d.optInt("frame"))first--;
        if(first<i)return "F"+d.optInt("frame")+" · 同帧 "+(i-first+1)+" 条选招\n"+
                subject(at(rows,first))+" · "+evidence(at(rows,first))+"\n"+subject(d)+" · "+evidence(d);
        return "最近选招   "+heading(d)+"\n"+subject(d)+" · "+focus(d)+" · "+distance(d,"distance")+"\n"+evidence(d);
    }
    void recent(int frame){
        int i=last(frame);
        if(i<0){show();return;}
        JSONObject row=at(rows,i);
        int first=i;
        while(first>0&&at(rows,first-1).optInt("frame")==row.optInt("frame"))first--;
        if(first==i){detail(row,null);return;}
        Sheet list=new Sheet("F"+row.optInt("frame")+" · 同帧选招");
        for(int j=first;j<=i;j++){
            JSONObject d=at(rows,j);
            list.option(subject(d),heading(d)+" · "+evidence(d),()->detail(d,null));
        }
        list.show();
    }

    private void detail(JSONObject d,Runnable leave){
        int frame=d.optInt("frame");
        Sheet sheet=new Sheet(heading(d));
        LinearLayout body=sheet.body;
        if(d.optInt("slot")==0){body.addView(note(d.optString("why")));sheet.show();return;}
        body.addView(title(subject(d)));
        body.addView(label(d.optString("why"),15,PRIMARY,true));
        pair(body,"瞄准对象",focus(d)+" · "+distance(d,"distance"));
        mechanics(body,d);
        if(d.optInt("focusKey")>0)pair(body,"诱敌实例","#"+d.optInt("focusKey"));
        if(d.optInt("born")>0)pair(body,"本次登场","F"+d.optInt("born"));
        if(d.optInt("ready")>frame)pair(body,"登场准备","至 F"+d.optInt("ready"));
        if(!previous(d).isEmpty())pair(body,"上一招",previous(d));
        pair(body,"警戒距离",distance(d,"sight"));
        String leash=d.optDouble("leash",0)>0?" / "+distance(d,"leash"):"";
        pair(body,leash.isEmpty()?"距出生点":"距出生点 / 活动半径",distance(d,"homeOffset")+leash);
        pair(body,"目标距出生点",distance(d,"homeDistance"));
        JSONArray moves=a(d,"moves");
        if(moves.length()>0){
            gap(body,8);
            body.addView(title("候选招式 · "+moves.length()));
            body.addView(note("按 F"+frame+" 的检查顺序排列，距离和冷却均取自当时。"));
        }
        int ticket=1;
        for(int i=0;i<moves.length();i++){
            JSONObject m=at(moves,i);
            divider(body);
            boolean selected=!d.optString("node").isEmpty()&&d.optString("node").equals(m.optString("node"));
            TextView move=label((i+1)+"   "+m.optString("name")+" · "+m.optString("why"),15,selected?PRIMARY:INK,true);
            String node=str(m,"node","");
            if(!node.isEmpty())move.setOnLongClickListener(v->{details("招式编号",node);return true;});
            body.addView(move);
            if(m.optBoolean("skipped"))body.addView(note("未继续检查后续条件"));
            int ready=m.optInt("ready");
            body.addView(note("优先级 "+m.optInt("priority")+"    "+(m.optBoolean("home")?"从出生点算 ":"")+"起手 "+
                    num(m.optDouble("min",0))+"–"+distance(m,"max")+"\n"+
                    (ready>frame?"冷却剩 "+(ready-frame)+" 帧，F"+ready+" 可用":"冷却就绪")));
            String condition=conditions(m);
            if(!condition.isEmpty())body.addView(note(condition));
            JSONObject strategy=o(m,"strategy"),history=strategy.optJSONObject("history");
            if(strategy.optBoolean("inPool")&&o(d,"selection").optInt("draw")>0){
                int end=ticket+strategy.optInt("weight")-1;
                body.addView(label("同级抽取范围 "+ticket+(end==ticket?"":"–"+end)+" 号",14,selected?PRIMARY:INK,false));
                ticket=end+1;
            }
            if(history!=null){
                String time=history.optInt("age",-1)<0?"本阶段未使用":"距本招结束 "+history.optInt("age")+
                        " 帧，连续 "+history.optInt("consecutive")+" 次";
                body.addView(note(time+" · 目标保持 "+history.optInt("held")+" 帧"+
                        (history.optInt("lastAge",-1)<0?"":" · 前招"+history.optString("result")+"，已结束 "+history.optInt("lastAge")+" 帧")));
            }
            JSONObject command=o(m,"command");
            int sent=command.optInt("sent",-1);
            if(sent>=0){
                int open=sent+command.optInt("delay"),end=open+command.optInt("window")-1;
                if("本次已响应".equals(command.optString("state")))body.addView(note("此成员本次已响应，等待下一次指挥。"));
                else if(frame<open)body.addView(note("距窗口开启还有 "+(open-frame)+" 帧。"));
                else if(ready>end)body.addView(note("冷却结束时将超过响应窗口 "+(ready-end)+" 帧。"));
                if(seek!=null)body.addView(soft("查看指挥 F"+sent,()->{
                    sheet.close();if(leave!=null)leave.run();seek.accept(sent);
                }));
            }
            if(m.optBoolean("used")){
                int end=m.optInt("lastEnd");
                String previousUse="上次 F"+m.optInt("lastStart")+" 起手，F"+end+" 结束";
                if(end+m.optInt("restFrames")>frame)previousUse+="  ·  间隔至 F"+(end+m.optInt("restFrames"));
                if(m.optInt("streak")>0)previousUse+="  ·  连续记忆至 F"+(end+m.optInt("streakFrames"));
                body.addView(note(previousUse));
            }
        }
        if(leave==null)sheet.submit("全部选招",this::show);
        if(seek!=null)sheet.submit(jump,()->{if(leave!=null)leave.run();seek.accept(frame);});
        if(field!=null)sheet.submit("查看战场",()->{if(leave!=null)leave.run();field.accept(frame);});
        sheet.show();
    }
}
