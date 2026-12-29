package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** One short, frame-bound cue for the actor who is actually on the field. */
final class LiveNormalCue {
    static final int LIFE=90;
    private static final int START=0xff94d7ff, HIT=0xff8effdf, STOP=0xffffa08d, NOTE=0xffffd58a;
    final int actor,frame,color;
    final String tag,text;

    private LiveNormalCue(int who,JSONObject cast,int at,String caption,int tone){
        actor=who;frame=at;color=tone;text=caption;
        int index=cast.optInt("index");
        tag=index>0?"A"+index:"A";
    }
    private static int latest(JSONObject cast){
        if(cast==null||cast.optInt("frame",-1)<0)return -1;
        return Math.max(cast.optInt("frame"),Math.max(Math.max(cast.optInt("endFrame",-1),cast.optInt("resetFrame",-1)),
                Math.max(cast.optInt("hitFrame",-1),cast.optInt("missFrame",-1))));
    }
    private static JSONObject newer(JSONObject current,JSONObject other,int now){
        int at=latest(other);
        if(at<0||at>now)return current;
        if(current==null)return other;
        int before=latest(current);
        if(at==before)return other.optInt("frame")>current.optInt("frame")?other:current;
        return at>before?other:current;
    }
    private static String cause(String end){
        switch(end){
            case "burst":return "爆发";
            case "skill":return "战技";
            case "other":return "动作";
            default:return LiveNormal.action(end);
        }
    }

    static LiveNormalCue read(JSONObject reply,LiveNormalCue prior){
        int now=reply.optInt("frame",-1);
        JSONArray row=a(reply,"row");
        int front=row.optInt(0,-1);
        if(front<0||now<0)return null;
        JSONObject normal=LiveNormal.member(row(row,6),front);
        if(normal==null)return null;

        // A projectile can outlive both its own animation and a newer A.
        // A same-frame fresh input wins over an older projectile.
        JSONObject cast=newer(null,normal.optJSONObject("last"),now);
        cast=newer(cast,normal.optJSONObject("previous"),now);
        JSONArray changes=a(reply,"normalChanges");
        for(int i=changes.length()-1;i>=0;i--){
            JSONObject change=changes.optJSONObject(i);
            if(change!=null&&change.optInt("who",-1)==front)cast=newer(cast,change,now);
        }
        if(cast==null)return null;
        int at=latest(cast);
        // Input receipts belong to the controls. A queued or rejected tap
        // neither replaces nor refreshes the result of the last executed A.
        // An older projectile may be present in normalChanges for one stop only.
        if(prior!=null&&prior.actor==front&&prior.frame>at&&prior.frame<=now&&now-prior.frame<LIFE)return prior;
        if(now-at>=LIFE)return null;
        String end=cast.optString("end");
        int hit=cast.optInt("hitFrame",-1),miss=cast.optInt("missFrame",-1);
        if(cast.optInt("resetFrame",-1)>Math.max(Math.max(hit,miss),cast.optInt("endFrame",-1)))
            return new LiveNormalCue(front,cast,at,"连段重置",NOTE);
        boolean connected=cast.optInt("hits")>0;
        if("fallen".equals(end))return new LiveNormalCue(front,cast,at,"倒下中断",STOP);
        if(!end.isEmpty()&&!"attack".equals(end)&&!"complete".equals(end)){
            if(LiveNormal.hitsAtEnd(cast)>0)return new LiveNormalCue(front,cast,at,"命中后收招",HIT);
            if(connected)return new LiveNormalCue(front,cast,at,"打断后命中",HIT);
            return new LiveNormalCue(front,cast,at,cause(end)+"打断",STOP);
        }
        if(connected)return new LiveNormalCue(front,cast,at,"命中",HIT);
        if(miss>=0)return new LiveNormalCue(front,cast,at,cast.optBoolean("noTarget")?"无目标":"落空",NOTE);
        return new LiveNormalCue(front,cast,at,"complete".equals(end)?"已收招":"出手",START);
    }
}
