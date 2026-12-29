package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.TreeMap;
import static cn.rotationlab.mobile.J.*;

/** A normal-attack input, its execution and its contacts are separate engine facts. */
final class LiveNormal {
    private LiveNormal(){}

    static JSONObject read(JSONArray member){
        JSONObject buttons=member.optJSONObject(17);
        return buttons==null?null:buttons.optJSONObject("normal");
    }
    static JSONObject member(JSONArray party,int slot){
        return read(row(party,slot));
    }
    static String action(String key){
        switch(key){
            case "dash":return "冲刺";
            case "jump":return "跳跃";
            case "walk":return "走位";
            case "swap":return "切人";
            case "skill":return "元素战技";
            case "burst":return "元素爆发";
            case "charge":return "重击";
            case "aim":return "瞄准";
            case "plunge":return "下落攻击";
            case "attack":return "下一次普攻";
            case "fallen":return "倒下";
            case "timeout":return "超时";
            case "stance":return "形态切换";
            case "complete":return "自然收招";
            default:return "其他动作";
        }
    }
    static int hitsAtEnd(JSONObject cast){
        // A hit and a replacement can occur in the same frame. Prefer the
        // simulation's ordering, including a recorded zero before an arrow lands.
        int hits=cast.optInt("hits");
        if(!cast.has("end")||hits<=0)return 0;
        if(cast.has("firstHitFrame")||!cast.isNull("hitsAtEnd"))return clamp(cast.optInt("hitsAtEnd"),0,hits);
        // Compatibility with the first normal-history schema.
        if(cast.has("hitFrame")&&cast.optInt("hitFrame")<=cast.optInt("endFrame",-1))return hits;
        return 0;
    }
    static String phase(JSONObject cast){
        String end=cast.optString("end");
        switch(end){
            case "":return "已出手";
            case "attack":return "已接普攻";
            case "complete":return "自然收招";
            case "fallen":return "倒下中断";
            default:return hitsAtEnd(cast)>0?action(end)+"收招":"被"+action(end)+"打断";
        }
    }
    private static boolean replaced(JSONObject cast){
        if(cast==null)return false;
        String end=cast.optString("end");
        return !end.isEmpty()&&!"complete".equals(end)&&!"attack".equals(end);
    }
    static boolean interrupted(JSONObject cast){
        return replaced(cast)&&("fallen".equals(cast.optString("end"))||hitsAtEnd(cast)==0);
    }
    static boolean matches(JSONObject cast,int mode){
        switch(mode){
            case 1:return interrupted(cast);
            case 2:return cast.has("resetFrame");
            case 3:return cast.has("missFrame")&&cast.optInt("hits")==0;
            default:return true;
        }
    }
    static String stage(JSONObject cast){
        return cast.optInt("index")>0?"普攻第 "+cast.optInt("index")+" 段":"普攻";
    }
    static String contact(JSONObject cast){
        int hits=cast.optInt("hits"),targets=cast.optInt("targets");
        if(hits<=0){
            if(!cast.has("missFrame"))return "暂无命中";
            return cast.optBoolean("noTarget")?"落空 · 暂无目标":"判定落空";
        }
        String text="命中 "+hits+" 次"+(targets>1?" · "+targets+" 个目标":"");
        int before=hitsAtEnd(cast);
        if(cast.has("end")&&hits>before)
            text+=before==0?" · 结束后命中":" · 结束后再中 "+(hits-before)+" 次";
        return text;
    }
    static String reset(JSONObject cast){
        if(cast==null||!cast.has("resetFrame"))return "";
        String by=cast.optString("resetBy");
        return (by.isEmpty()?"":action(by))+"重置连段";
    }
    static String next(JSONObject normal){return next(normal,false);}
    static String next(JSONObject normal,boolean compact){
        if(normal==null)return "";
        int index=normal.optInt("next"),max=normal.optInt("max");
        JSONObject cast=normal.optJSONObject("last");
        String prefix="";
        if(cast!=null){
            if(cast.has("resetFrame"))prefix=reset(cast);
            else if(index==1&&cast.optInt("max")>1&&cast.optInt("index")==cast.optInt("max")){
                if(!cast.has("end"))prefix="已到末段";
                else if(!interrupted(cast))prefix="本轮完成";
            }
            else if(replaced(cast)&&index>1)prefix="连段保留";
        }
        if(index<=0)return cast==null?"":reset(cast);
        if(compact&&prefix.isEmpty())return "下一段 "+index+(max>0?"/"+max:"");
        return (prefix.isEmpty()?"下一次 · ":prefix+" · 下次")+"第 "+index+" 段"+(max>0&&!compact?" / 共 "+max+" 段":"");
    }
    static String ready(JSONObject normal,JSONObject status){
        String reason=str(status,"block","");
        int frames=normal==null?0:normal.optInt("recovery");
        if(frames<=0&&status!=null)frames=status.optInt("frames");
        if(frames>0)return (reason.isEmpty()?"接普攻还需":reason+" · 恢复还需")+" "+frames+" 帧";
        return reason;
    }
    // A swap can end the previous front-liner's swing on the very frame
    // that switches the active slot. Keep that actor attached to the event.
    static int recent(JSONArray party,int front){
        int slot=front,latest=-1;
        for(int i=0;i<party.length();i++){
            JSONObject normal=member(party,i);
            if(normal==null||normal.optJSONObject("last")==null)continue;
            JSONObject cast=normal.optJSONObject("last");
            int f=Math.max(cast.optInt("frame",-1),Math.max(cast.optInt("endFrame",-1),cast.optInt("hitFrame",-1)));
            if(f>latest||f==latest&&i==front){latest=f;slot=i;}
        }
        return slot;
    }
    static String summary(JSONObject normal){
        if(normal==null)return "";
        JSONObject cast=normal.optJSONObject("last");
        if(cast==null)return "普攻 · 尚未出手";
        return stage(cast)+" · "+phase(cast);
    }
    static String prior(JSONObject normal){
        if(normal==null)return "";
        JSONObject prior=normal.optJSONObject("previous"),last=normal.optJSONObject("last");
        if(prior==null||last==null)return "";
        boolean delayed=prior.optInt("hits")>0&&prior.optInt("hitFrame",-1)>=last.optInt("frame");
        if(!delayed&&!replaced(prior)&&!prior.has("resetFrame"))return "";
        String line="上次 F"+prior.optInt("frame")+(replaced(prior)?" "+phase(prior):"");
        return line+" · "+contact(prior)+(prior.has("resetFrame")?" · "+reset(prior):"");
    }
    static String detail(JSONObject cast){
        String header="F"+cast.optInt("frame")+" · "+stage(cast)+"出手";
        if(cast.optInt("max")>0)header+="（共 "+cast.optInt("max")+" 段）";
        String hits=contact(cast);
        if(cast.optInt("hits")>0){
            if(cast.has("firstHitFrame"))hits+="\n首次命中 F"+cast.optInt("firstHitFrame");
            if(cast.has("hitFrame")&&cast.optInt("hitFrame")!=cast.optInt("firstHitFrame",-1))
                hits+=" · 最近 F"+cast.optInt("hitFrame");
        }
        if(cast.has("missFrame"))hits+=(cast.optInt("hits")>0?"\n另有落空":"")+" · F"+cast.optInt("missFrame");
        String end=cast.has("endFrame")?"\nF"+cast.optInt("endFrame")+" · "+phase(cast):"";
        if(cast.has("end")&&cast.optInt("hits")>0)end+=" · 当时命中 "+hitsAtEnd(cast)+" 次";
        if(cast.has("resetFrame"))end+="\nF"+cast.optInt("resetFrame")+" · "+reset(cast);
        return header+"\n"+hits+end;
    }

    static final class Ticket {
        final String id,status,reason;
        final int who,requested,frame;
        Ticket(JSONObject r,boolean newStep){
            id=r.optString(newStep?"sid":"id");
            who=r.optInt("who",-1);
            requested=r.optInt("at");
            frame=r.optInt("frame",requested);
            status=newStep?"appended":r.optString("status");
            reason=str(r,"reason","");
        }
        boolean rejected(){return "expired".equals(status)||"rejected".equals(status)||"noop".equals(status);}
        boolean ended(){return rejected()||"executed".equals(status);}
        String message(boolean finished){
            String outcome;
            switch(status){
                case "executed":outcome="已出手";break;
                case "expired":outcome="输入过期";break;
                case "rejected":outcome="已拒绝";break;
                case "noop":outcome="未执行";break;
                default:
                    if(finished)return "试演结束 · 排队未执行";
                    outcome="已排队";
                    if("appended".equals(status))outcome+=" · 等待前序动作";
            }
            return "F"+frame+" "+outcome+(reason.isEmpty()?"":" · "+reason);
        }
    }
    /** The mobile engine returns only receipts since the previous checkpoint.
     * Preserve outstanding input IDs on the accepted path, independent of hit counts.
     * Rewinding discards future tickets. Actual combo state always comes from row[17]. */
    static final class Inputs {
        private static final class Checkpoint {
            final LinkedHashMap<String,Ticket> pending;
            JSONArray changes;
            Ticket event;
            Checkpoint(Checkpoint previous){
                pending=previous==null?new LinkedHashMap<>():new LinkedHashMap<>(previous.pending);
            }
            void record(Ticket r){
                if(r.ended())pending.remove(r.id);else pending.put(r.id,r);
                event=r;
            }
        }
        private final ArrayList<Checkpoint> path=new ArrayList<>();
        private Checkpoint current(){return path.isEmpty()?null:path.get(path.size()-1);}
        void accept(JSONArray requests,JSONObject reply){
            int n=requests.length();
            while(!path.isEmpty()&&path.size()>=n)path.remove(path.size()-1);
            if(n==0)return;
            Checkpoint point=new Checkpoint(current());
            point.changes=a(reply,"normalChanges");
            JSONArray added=a(o(at(requests,n-1),"append"),"steps");
            String submitted="";
            for(int i=0;i<added.length();i++){
                JSONObject step=at(added,i);
                if(!"attack".equals(step.optString("key")))continue;
                Ticket t=new Ticket(step,true);
                point.record(t);
                submitted=t.id;
            }
            JSONArray receipts=a(reply,"receipts");
            for(int i=0;i<receipts.length();i++){
                JSONObject r=at(receipts,i);
                if("attack".equals(r.optString("key")))point.record(new Ticket(r,false));
            }
            if(!submitted.isEmpty()&&point.pending.containsKey(submitted))point.event=point.pending.get(submitted);
            path.add(point);
        }
        // Resolve updates by the actual start, not by the frame at which an
        // arrow landed. Only build the full list when the sheet is opened.
        ArrayList<JSONObject> history(int slot){
            TreeMap<Integer,JSONObject> byStart=new TreeMap<>(java.util.Collections.reverseOrder());
            for(Checkpoint point:path)for(int i=0;i<point.changes.length();i++){
                JSONObject cast=at(point.changes,i);
                if(cast.optInt("who",-1)==slot&&cast.has("frame"))byStart.put(cast.optInt("frame"),cast);
            }
            return new ArrayList<>(byStart.values());
        }
        int waiting(){return current()==null?0:current().pending.size();}
        Ticket latest(){
            Checkpoint p=current();
            if(p==null)return null;
            if(p.event!=null)return p.event;
            return p.pending.isEmpty()?null:p.pending.values().iterator().next();
        }
    }
}
