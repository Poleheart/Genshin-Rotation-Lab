package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

import static cn.rotationlab.mobile.J.*;

/** Generated target instances can change keys. A native boss slot stays stable across waves. */
final class BossReadout {
    private BossReadout(){}
    static boolean duck(JSONArray t){return t.optJSONObject(18)!=null&&t.optJSONObject(18).optBoolean("duck");}
    static boolean anchor(JSONArray t){
        JSONObject s=t.optJSONObject(18);
        return s!=null&&s.has("cap")&&s.has("drinkIn");
    }
    static boolean special(JSONArray t){return duck(t)||anchor(t);}
    static boolean visible(JSONArray t){
        if(!duck(t))return true;
        JSONObject s=at(t,18);
        return s.optInt("slot")==1||t.optBoolean(11)||s.optInt("collisionIn")>0;
    }
    static JSONArray find(JSONArray targets,JSONObject track){
        if(!"enemy".equals(track.optString("kind")))return arr();
        int slot=track.optInt("slot",targets.length()==1?1:0);
        JSONArray t=row(targets,slot-1);
        if(duck(t)){
            JSONObject s=at(t,18);
            if(s.optInt("slot")!=slot||track.optInt("instance",t.optInt(0))!=t.optInt(0)||
                    track.optInt("generation",s.optInt("generation"))!=s.optInt("generation"))return arr();
        }
        return t;
    }
    static String brief(JSONArray t){
        String phase=str(t,4);
        if(!special(t))return phase;
        JSONObject s=at(t,18);
        if(anchor(t)){
            if(t.optDouble(2)<=0)return "已击破";
            String value="豪胆 "+num(t.optDouble(3))+" / "+num(s.optDouble("cap"));
            if(s.optDouble("shield",0)>0)return value+" · 蓝盾 "+compact(s.optDouble("shield"));
            if(s.optInt("drinking")>0)return phase+" "+seconds(s.optInt("drinking"))+" · "+value;
            if(s.optInt("stunned")>0)return "雷击麻痹 "+seconds(s.optInt("stunned"))+" · "+value;
            if("倒地硬直".equals(phase))return phase+" "+seconds(t.optInt(5))+" · "+value;
            return t.optInt(7)>0?"奋勇 · "+value:value;
        }
        if(s.optInt("slot")==1){
            int pending=s.optInt("pending");
            return t.optInt(7)==1||pending>0?"在场 "+s.optInt("live")+" / 5"+(pending>0?" · 冲撞中 "+pending:""):phase;
        }
        if(s.optInt("collisionIn")>0)return "冲撞 "+seconds(s.optInt("collisionIn"));
        return t.optBoolean(11)?"干扰 "+num(s.optDouble("charged"))+" / "+num(s.optDouble("needed")):phase;
    }
    static String heading(JSONArray t){
        if(anchor(t))return "浪涛锚定者";
        if(duck(t)){
            // A shared replay deliberately contains no authored names.
            int slot=at(t,18).optInt("slot");
            if(slot==1)return "重拳出击鸭";
            if(slot>=2&&slot<=6)return BossPreset.name(slot-1);
        }
        return str(t,10).isEmpty()?"目标 "+t.optInt(0):str(t,10);
    }
    static String life(JSONArray t){
        return "生命 "+rounded(t.optDouble(2))+(t.optDouble(12,0)>0?" / "+rounded(t.optDouble(12)):"");
    }
    static String summary(JSONArray t){
        return heading(t)+" · "+compact(t.optDouble(2))+"\n"+brief(t)+"  ›";
    }
    static String details(JSONArray t){
        if(!special(t))return "";
        JSONObject s=at(t,18);
        List<String> lines=new ArrayList<>();
        lines.add(heading(t)+" · "+str(t,4));
        lines.add(life(t));
        if(anchor(t)){
            if(t.optDouble(2)>0){
                lines.add("豪胆 "+num(t.optDouble(3))+" / "+num(s.optDouble("cap")));
                if(s.optDouble("shieldMax",0)>0){
                    lines.add("蓝盾 "+rounded(s.optDouble("shield"))+" / "+rounded(s.optDouble("shieldMax")));
                    lines.add("待反噬 "+rounded(t.optDouble(8,0)));
                }
                if(s.optBoolean("interference"))lines.add("星烁干扰");
                if(s.optInt("stunned")>0)lines.add("麻痹剩余 "+seconds(s.optInt("stunned")));
                else if(s.optDouble("stun",0)>0)lines.add("麻痹积累 "+num(s.optDouble("stun"))+" / "+num(s.optDouble("stunMax")));
                if(s.optInt("drinking")>0)lines.add("饮用剩余 "+seconds(s.optInt("drinking")));
                else if(t.optInt(7)>0)lines.add("自然耗尽还需 "+seconds(t.optInt(5)));
                else if(s.optInt("drinkIn",-1)>=0)lines.add("下次饮用 "+seconds(s.optInt("drinkIn")));
            }
        }else if(s.optInt("slot")==1){
            if(s.optInt("wave")>0)lines.add("第 "+s.optInt("wave")+" 轮");
            if(t.optInt(7)==1||s.optInt("pending")>0)lines.add("在场 "+s.optInt("live")+" / 5 · 冲撞中 "+s.optInt("pending"));
            if(t.optInt(5)>0)lines.add((t.optInt(7)==0?"下次歼灭 ":"剩余 ")+seconds(t.optInt(5)));
            lines.add("本体直伤 "+num(s.optDouble("direct",0)));
            lines.add("累计撞击 "+num(s.optDouble("feedback",0)));
            lines.add("机关另计 "+num(s.optDouble("childDamage",0)));
        }else{
            if(s.optInt("wave")>0){
                lines.add("干扰 "+num(s.optDouble("charged"))+" / "+num(s.optDouble("needed")));
                lines.add("本轮承伤 "+num(s.optDouble("recorded",0)));
            }
            if(s.optInt("collisionIn")>0)lines.add(seconds(s.optInt("collisionIn"))+"后撞击");
            lines.add("累计承伤 "+num(s.optDouble("direct",0))+" · 返伤 "+num(s.optDouble("feedback",0)));
        }
        return String.join("\n",lines);
    }

    // In a replay [7] is the credited HP loss. The live stream uses its
    // own tuple (LiveFeedback), where those same columns are shifted by one.
    static double display(JSONArray hit){
        JSONObject meta=hit.optJSONObject(9);
        return meta==null?hit.optDouble(7):meta.optDouble("display",hit.optDouble(7));
    }
    static String label(JSONArray hit){
        JSONObject meta=hit.optJSONObject(9);
        if(meta==null)return "";
        switch(meta.optString("kind")){
            case "duck":
                int i=meta.optInt("slot")-1;
                return (meta.optInt("wave")>0?"第 "+meta.optInt("wave")+" 轮 · ":"")+
                        (i>0?BossPreset.name(i)+" ":"冲鸭机关")+"承伤";
            case "shield":return "护盾吸收";
            case "feedback":return "机制反噬";
            default:return "";
        }
    }
    static String impact(JSONArray hit){
        String type=label(hit);
        if(type.isEmpty())return "";
        return " · "+type+(display(hit)!=hit.optDouble(7)?" · 计入总伤 "+num(hit.optDouble(7)):"");
    }
}
