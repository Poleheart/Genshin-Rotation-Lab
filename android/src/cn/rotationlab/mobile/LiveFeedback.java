package cn.rotationlab.mobile;

import android.graphics.PointF;
import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import static cn.rotationlab.mobile.J.*;

/** Extract only recent, settled contacts. A screen value never changes the HP ledger. */
final class LiveFeedback {
    static final int LIFE=48, CAPACITY=96;
    enum Kind { DAMAGE, SHIELD, DUCK, FEEDBACK, HEAL, HURT, DRAIN, ABSORB, EVADE }
    static final class Cue {
        final int frame, actor, target, slot, wave;
        final PointF at;
        final Kind kind;
        final String element, reaction;
        final boolean crit;
        double amount;
        int parts=1;

        Cue(int frame, PointF point, Kind type, int actor, int target, int slot, int wave,
            String element, String reaction, boolean crit, double amount) {
            this.frame=frame; this.at=point; this.kind=type; this.actor=actor;
            this.target=target; this.slot=slot; this.wave=wave; this.element=element;
            this.reaction=reaction; this.crit=crit; this.amount=amount;
        }
        boolean same(Cue c) {
            return frame==c.frame && kind==c.kind && actor==c.actor && target==c.target &&
                    slot==c.slot && wave==c.wave && at.equals(c.at) && crit==c.crit &&
                    reaction.equals(c.reaction) && element.equals(c.element);
        }
        String quantity() {
            if(kind==Kind.EVADE)return "规避";
            if(amount<=0)return "";
            String sign=kind==Kind.HEAL?"+":kind==Kind.HURT||kind==Kind.DRAIN?"−":"";
            return sign+(amount<1?LiveFeedback.quantity(amount):rounded(amount));
        }
        String caption() {
            String who=actor<0?"":(actor+1)+"号",title="";
            switch(kind) {
                case SHIELD: title="削盾"; break;
                case DUCK: title=slot>=2?"小鸭 "+(slot-1):"小鸭"; break;
                case FEEDBACK: title=wave>0?"撞击返伤":"反噬"; break;
                case HEAL: title=who+"治疗"; break;
                case HURT: title=who+"受击"; break;
                case DRAIN: title=who+"流失"; break;
                case ABSORB: title=who+"吸收"; break;
                default: break;
            }
            return (title+" "+reaction+(crit?" 暴击":"")+(parts>1?" "+parts+"段合计":"")).trim();
        }
    }

    private int lastFrame=-1,lastSeq=-1;
    int segmentStart;
    LiveNormalCue normal;
    private PointF player;
    final List<Cue> recent=new ArrayList<>(CAPACITY);

    static String reaction(JSONObject data,String key) {
        String value=str(data,key,"");
        return "—".equals(value)||"无".equals(value)||"none".equals(value)?"":value;
    }
    static double displayed(JSONArray hit) {
        return at(hit,8).optDouble("display",hit.optDouble(6,0));
    }
    static String quantity(double value) {
        return value>0&&value<.01?"<0.01":num(value);
    }
    static String hitLabel(JSONArray hit) {
        JSONObject meta=at(hit,8);
        String kind="";
        switch(meta.optString("kind")) {
            case "shield": kind="削盾"; break;
            case "duck": kind=meta.optInt("slot")>=2?"小鸭 "+(meta.optInt("slot")-1):"小鸭"; break;
            case "feedback": kind=meta.optInt("wave")>0?"撞击返伤":"反噬"; break;
            default: break;
        }
        String rx=reaction(meta,"reaction");
        return (kind.isEmpty()?"":" · "+kind)+(rx.isEmpty()?"":" · "+rx);
    }
    private static PointF point(JSONObject pose) {
        if(pose==null||pose.isNull("x")&&pose.isNull("y"))return null;
        float x=(float)pose.optDouble("x",0),y=(float)pose.optDouble("y",0);
        return Float.isFinite(x)&&Float.isFinite(y)?new PointF(x,y):null;
    }
    private static PointF front(JSONArray trail,int f,PointF fallback) {
        int lo=0,hi=trail.length();
        while(lo<hi){
            int mid=(lo+hi)>>>1;
            if(at(trail,mid).optInt("f")<=f)lo=mid+1;else hi=mid;
        }
        PointF p=lo==0?null:point(trail.optJSONObject(lo-1));
        return p!=null?p:fallback;
    }
    private void add(Cue cue) {
        if(cue.at==null||!Double.isFinite(cue.amount)||cue.amount<0||
                cue.amount==0&&cue.kind!=Kind.EVADE&&cue.reaction.isEmpty())return;
        int index=recent.size();
        while(index>0&&recent.get(index-1).frame>cue.frame)index--;
        for(int n=index-1;n>=0&&recent.get(n).frame==cue.frame;n--){
            Cue old=recent.get(n);
            if(old.same(cue)){
                old.amount+=cue.amount;old.parts++;
                return;
            }
        }
        if(recent.size()==CAPACITY){
            if(index==0)return;
            recent.remove(0);
            index--;
        }
        recent.add(index,cue);
    }

    void receive(JSONObject data) {
        int now=data.optInt("frame"),seq=data.optInt("seq");
        if(seq==lastSeq&&now==lastFrame)return;
        // The checkpoint only contains the most recent segment. A rewind
        // must never show what happened in a discarded future.
        if(seq<=lastSeq||now<lastFrame){recent.clear();player=null;normal=null;lastFrame=-1;}
        normal=LiveNormalCue.read(data,normal);
        int from=Math.max(now-LIFE+1,lastFrame+1);
        segmentStart=from;
        lastFrame=now;lastSeq=seq;
        recent.removeIf(c->c.frame<now-LIFE+1);
        JSONArray bodies=a(data,"bodies"),trail=a(data,"trail"),hits=a(data,"hits");
        PointF current=null;
        Map<Integer,PointF> enemies=new HashMap<>();
        for(int i=0;i<bodies.length();i++){
            JSONObject b=at(bodies,i);
            PointF at=point(FieldPlot.atFrame(b,now));
            if(at==null)continue;
            if("player".equals(b.optString("kind")))current=at;
            if(!"enemy".equals(b.optString("kind")))continue;
            int id=b.optInt("instance",0);
            if(id==0){
                String key=b.optString("id");
                if(key.startsWith("t"))try{ id=Integer.parseInt(key.substring(1)); }
                catch(NumberFormatException ignored){ continue; }
            }
            if(id>0)enemies.put(id,at);
        }
        // Older drivers report the spatial verdict separately. Its ordinal
        // is unique in the session, but a new enemy may reuse a retired slot.
        Map<Integer,JSONObject> checks=null;
        for(int i=hits.length()-1;i>=0;i--){
            JSONArray h=row(hits,i);
            int f=h.optInt(0),target=h.optInt(5);
            if(f<from)break;
            if(f>now||target<=0)continue;
            JSONObject meta=at(h,8);
            Kind kind;
            switch(meta.optString("kind")){
                case "duck": kind=Kind.DUCK; break;
                case "shield": kind=Kind.SHIELD; break;
                case "feedback": kind=Kind.FEEDBACK; break;
                default: kind=Kind.DAMAGE;
            }
            PointF pos=point(meta);
            if(pos==null&&h.optInt(7)>0){
                if(checks==null)checks=checks(a(data,"attacks"),from,now);
                JSONObject check=checks.get(h.optInt(7));
                if(check!=null&&check.optInt("key")==target)pos=point(check);
            }
            if(pos==null)pos=enemies.get(target);
            add(new Cue(f,pos,kind,h.optInt(1,-1),target,meta.optInt("slot"),meta.optInt("wave"),
                    str(h,3),reaction(meta,"reaction"),h.optBoolean(4),displayed(h)));
        }
        JSONArray heals=a(data,"heals");
        for(int i=heals.length()-1;i>=0;i--){
            JSONObject h=at(heals,i);
            int f=h.optInt("frame");
            if(f<from)break;
            if(f>now||h.optDouble("amount",0)<=0)continue;
            PointF pos=point(h);
            if(pos==null)pos=front(trail,f,f==now||player==null?current:player);
            add(new Cue(f,pos,Kind.HEAL,h.optInt("actor",-1),0,0,0,"","",false,h.optDouble("amount")));
        }
        JSONArray actions=a(data,"enemyActions");
        for(int i=actions.length()-1;i>=0;i--){
            JSONObject h=at(actions,i);
            int f=h.optInt("frame");
            if(f<from)break;
            if(f>now)continue;
            double lost=h.optDouble("lost",0),absorbed=h.optDouble("absorbed",0);
            String state=h.optString("state");
            if(lost<=0&&absorbed<=0&&!"规避".equals(state))continue;
            int actor=h.optInt("actor",-1);
            PointF pos=front(trail,f,f==now||player==null?current:player);
            String rx=reaction(h.optJSONObject("contact"),"name"),ele=h.optString("element");
            if(absorbed>0)add(new Cue(f,pos,Kind.ABSORB,actor,0,0,0,ele,lost>0?"":rx,false,absorbed));
            if(lost>0)add(new Cue(f,pos,"生命流失".equals(state)?Kind.DRAIN:Kind.HURT,actor,0,0,0,ele,rx,false,lost));
            if("规避".equals(state))add(new Cue(f,pos,Kind.EVADE,actor,0,0,0,ele,"",false,0));
        }
        if(current!=null)player=current;
    }

    private static Map<Integer,JSONObject> checks(JSONArray shots,int from,int now){
        Map<Integer,JSONObject> points=new HashMap<>();
        for(int i=shots.length()-1;i>=0&&points.size()<CAPACITY*2;i--){
            JSONObject s=at(shots,i);
            int f=s.optInt("f");
            if(f<from||f>now)continue;
            JSONArray list=a(s,"checks");
            for(int j=0;j<list.length()&&points.size()<CAPACITY*2;j++){
                JSONObject c=at(list,j);
                if(c.optInt("hit")>0&&"hit".equals(c.optString("state")))points.put(c.optInt("hit"),c);
            }
        }
        return points;
    }
}
