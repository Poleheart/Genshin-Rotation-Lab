package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** Render imported per-hit coefficients without changing the enemy definition. */
final class PartPowers {
    private PartPowers(){}
    static String multiplier(double value){
        if(!Double.isFinite(value))return "—";
        return java.math.BigDecimal.valueOf(value).stripTrailingZeros().toPlainString();
    }
    static String factor(double value){
        return Double.isFinite(value)?"× "+multiplier(value):"—";
    }
    static String summary(JSONObject move){
        StringBuilder result=new StringBuilder("基础 "+factor(move.optDouble("power",0)));
        JSONArray rows=a(move,"partPowers");
        boolean contacts=move.optInt("contactFrames")>0;
        for(int i=0;i<Math.min(3,rows.length());i++){
            JSONObject row=at(rows,i);
            result.append(" · 第 ").append(row.optInt("part")).append(contacts?" 次命中 ":" 段 ").append(factor(row.optDouble("power",0)));
        }
        if(rows.length()>3)result.append(" · 另有 ").append(rows.length()-3).append(contacts?" 档":" 段");
        return result.toString();
    }
    static JSONObject find(JSONObject move,int part){
        JSONArray rows=a(move,"partPowers");
        for(int i=0;i<rows.length();i++)if(at(rows,i).optInt("part")==part)return at(rows,i);
        return null;
    }
}
