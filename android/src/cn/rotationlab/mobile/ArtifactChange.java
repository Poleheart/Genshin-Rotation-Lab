package cn.rotationlab.mobile;

import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** One editor draft. Only finish() can modify the caller's copy of the piece. */
final class ArtifactChange {
    final GearRank ranks;
    final JSONObject original;
    private final JSONObject catalog,actor;
    private final String oldMain;
    private final double oldValue;
    String set,main;
    int star,level;
    boolean automatic,selected;

    ArtifactChange(GearRank ranks,JSONObject catalog,JSONObject actor,JSONObject piece){
        this.ranks=ranks;
        this.catalog=catalog;
        this.actor=actor;
        original=piece;
        set=piece.optString("set");
        main=oldMain=piece.optString("main");
        oldValue=piece.optDouble("value",0);
        star=ranks.piece(catalog,actor,piece);
        level=ranks.levelFor(piece,star);
        automatic=level>=0;
    }
    int supported(){return GearRank.allowed(catalog,actor,set);}
    boolean supports(int n){return n>=1&&n<=5&&(supported()&(1<<n))!=0&&ranks.maximum(n)>=0;}
    int max(){return ranks.maximum(star);}
    boolean changeSet(String next){
        if(set.equals(next))return false;
        set=next;
        if(star<=0||supports(star))return false;
        // Switching to an incompatible set never gives an unknown custom value a grade.
        if(automatic&&supports(GearRank.highest(supported()))){
            choose(GearRank.highest(supported()));
            return true;
        }
        star=0;
        level=-1;
        return false;
    }
    void choose(int n){
        if(!supports(n))throw new IllegalArgumentException("该套装不支持此星级。");
        int cap=ranks.maximum(n);
        if(level<0){
            // For old saves first try to keep the actual displayed value (e.g. ATK 232).
            level=ranks.levelFor(n,main,oldValue,-1);
            int recorded=GearRank.recordedLevel(original);
            if(level<0)level=recorded>=0?Math.min(cap,recorded):cap;
        }else level=level==max()?cap:Math.min(cap,level);
        star=n;
        automatic=true;
        selected=true;
    }
    void at(int next){
        if(!supports(star)||next<0||next>max())throw new IllegalArgumentException("强化等级超出当前星级上限。");
        level=next;
        automatic=true;
        selected=true;
    }
    void manual(){automatic=false;}
    double value(){
        if(!automatic||!supports(star)||level<0)throw new IllegalArgumentException("请先选择星级和强化等级。");
        // If a MONA export gave the raw EM instead of its rounded display, keep that precision.
        if(main.equals(oldMain)&&ranks.levelFor(star,main,oldValue,level)==level)return oldValue;
        double result=ranks.mainValue(star,level,main);
        if(!Double.isFinite(result))throw new IllegalArgumentException("找不到该主词条的数值，可改为手填。");
        return result;
    }
    String summary(){
        return automatic?star+" 星 +"+level:"手填数值";
    }
    void finish(JSONObject out,double custom){
        put(out,"main",main);
        put(out,"set",set);
        put(out,"value",automatic?value():custom);
        boolean changed=!main.equals(oldMain)||out.optDouble("value",0)!=oldValue;
        if(automatic&&(selected||changed||!set.equals(original.optString("set")))){
            put(out,"star",star);put(out,"level",level);
            // Keep either legacy spelling honest when a user explicitly changes their tier.
            if(out.has("rarity"))put(out,"rarity",star);
        }else{
            int recorded=GearRank.explicit(out);
            if(changed||(recorded>0&&(supported()&(1<<recorded))==0))clear(out);
        }
    }
    static void clear(JSONObject part){
        part.remove("star");part.remove("rarity");part.remove("level");
    }
}
