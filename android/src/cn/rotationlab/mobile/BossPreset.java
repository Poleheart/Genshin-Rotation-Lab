package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** Native encounter presets. Only change editable copies of saved plans. */
final class BossPreset {
    private BossPreset(){}

    static boolean duck(JSONObject m){return m.optInt("id",-1)==9;}
    static boolean anchor(JSONObject m){return m.optInt("id",-1)==16;}
    static boolean world(JSONObject m){return "W9".equals(m.optString("difficulty"));}
    static int count(JSONObject p){return duck(o(p,"monster"))?6:p.optInt("targets",1);}
    static String name(int index){return index==0?"本体":"冲鸭机关 "+index;}
    static String difficulty(JSONObject catalog,JSONObject m){
        return (world(m)?"大世界":catalog.optString("family"))+" · "+m.optString("difficulty")+" · "+catalog.optString("phase");
    }
    static String rule(JSONObject preset,JSONObject m){
        if(duck(m)){
            String hits=world(m)?"雷伤也能积累干扰，撞击扣本体生命上限的 "+num(m.optDouble("back"))+"%。":
                    "感电和月感电可加快击破，按本轮承伤的 "+num(m.optDouble("back"))+"% 返伤，单只最多扣本体生命上限的 5%。";
            return "1 个本体 + 5 只冲鸭机关。每只独立承伤，干扰达到 "+num(m.optDouble("gate"))+" 或生命耗尽时撞击本体。"+
                    hits+"五只均撞回后瘫痪 "+num(m.optDouble("window"))+" 秒。";
        }
        if(anchor(m))return "饮用时用星烁干扰，其余时间用雷伤削减豪胆。满 "+num(m.optDouble("gate"))+
                " 后进入奋勇。"+(world(m)?"本体提高抗性，仍可受伤。大世界不生成蓝盾。":
                "幽境急袭时蓝盾承伤，豪胆耗尽或破盾时结算反噬，最多扣本体生命上限的 15%。");
        return preset.optString("mechanic");
    }
    static String hp(JSONObject m){
        JSONArray a=a(m,"targetHP");
        if(!duck(m)||a.length()!=6)return "生命上限 "+rounded(m.optDouble("hp"));
        String body="本体 "+rounded(m.optDouble("hp"));
        for(int i=2;i<6;i++)if(a.optInt(i)!=a.optInt(1))return body+" · 5 只冲鸭机关分别设置";
        return body+" · 冲鸭机关 "+rounded(a.optDouble(1))+" × 5";
    }
    private static int child(int hp,boolean world){return Math.max(1,(int)Math.round(hp*(world?.26:.25)));}
    private static void move(JSONObject m,String key,int old,int updated){
        if(m.optDouble(key)==old)put(m,key,updated);
    }

    // Keep these conversions in step with bossConfig() in core/monsters.js.
    static void prepare(JSONObject p){
        JSONObject m=o(p,"monster");
        if(anchor(m)&&m.optDouble("gate")==16&&m.optDouble("period")==12&&m.optDouble("window")==40&&
                m.optDouble("weak")==20&&m.optDouble("back")==55)
            overlay(m,obj("gate",600,"period",40,"window",20,"weak",0,"back",60));
        if(!duck(m))return;
        put(p,"targets",6);
        boolean world=world(m);
        int hp=m.optInt("hp"),newChild=child(hp,world);
        JSONArray amounts=a(m,"targetHP");
        if(amounts.length()==6){
            // If the body changed, keep hand-edited children. This also covers
            // older imports whose targetHP[0] still contains the previous HP.
            if(hp!=amounts.optInt(0)){
                int oldChild=child(amounts.optInt(0),world);
                set(amounts,0,hp);
                for(int i=1;i<6;i++)if(amounts.optInt(i)==oldChild)set(amounts,i,newChild);
            }
            return;
        }
        put(m,"targetHP",arr(hp,newChild,newChild,newChild,newChild,newChild));
        if(m.optDouble("gate")>=1000){
            put(m,"gate",world?10:20);
            move(m,"armor",0,world?70:200);move(m,"weak",30,60);move(m,"back",65,world?5:20);
            move(m,"start",0,world?10:0);move(m,"period",18,world?45:60);move(m,"window",10,15);
        }
    }
    static JSONObject monster(JSONObject p){
        JSONObject copy=obj("monster",cloneObj(o(p,"monster")));
        prepare(copy);
        return o(copy,"monster");
    }
    static JSONObject spot(JSONObject p,int index){
        JSONObject body=at(a(o(p,"interactive"),"placement"),0);
        double angle=(index-3)*Math.PI/5,d=Math.max(1.8,body.optDouble("radius",p.optDouble("radius"))+.65);
        return obj("x",body.optDouble("x",0)+Math.sin(angle)*d,
                "y",body.optDouble("y",p.optDouble("distance"))+Math.cos(angle)*d,"radius",.45);
    }
}
