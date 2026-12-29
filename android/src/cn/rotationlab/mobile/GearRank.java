package cn.rotationlab.mobile;

import android.content.res.AssetManager;
import android.graphics.drawable.GradientDrawable;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.IOException;
import java.io.InputStream;
import java.util.HashSet;
import java.util.Set;

import static cn.rotationlab.mobile.J.*;

/** Shares the offline rarity and main-stat table between gear icons, editing and optimization. */
final class GearRank {
    private final AssetManager assets;
    private JSONObject values;
    GearRank(AssetManager assets){this.assets=assets;}
    GearRank(JSONObject values){this.assets=null;this.values=values;}

    private JSONObject levels(){
        if(values==null){
            try(InputStream in=assets.open("artifact-values.json")){
                values=parseObject(readUtf8(in,128*1024));
            }catch(IOException|IllegalArgumentException e){values=obj();}
        }
        return values;
    }

    static GradientDrawable background(int star,float radius){
        int[] colors;
        switch(star){
            case 5: colors=new int[]{0xff815639,0xffc28450,0xffefa65c};break;
            case 4: colors=new int[]{0xff5a4978,0xff8673b1,0xffad8dd5};break;
            case 3: colors=new int[]{0xff405c80,0xff5485ad,0xff70b2d5};break;
            case 2: colors=new int[]{0xff416861,0xff57927b,0xff7ab892};break;
            case 1: colors=new int[]{0xff66686e,0xff8c8c90,0xffaaacae};break;
            default:colors=new int[]{0xff7d898e,0xffa2adb0,0xffb5c0c0};
        }
        GradientDrawable d=new GradientDrawable(GradientDrawable.Orientation.TL_BR,colors);
        d.setCornerRadius(radius);
        return d;
    }
    static int explicit(JSONObject row){
        for(String field:new String[]{"star","rarity"}){
            double n=row.optDouble(field,0);
            if(n>=1&&n<=5&&n==(int)n)return (int)n;
        }
        return 0;
    }
    static int weapon(JSONObject catalog,JSONObject actor){
        String key=actor.optString("weapon");
        JSONObject custom=o(actor,"equipment").optJSONObject(key);
        return explicit(custom!=null?custom:o(o(catalog,"weapons"),key));
    }
    static int inventory(Lab lab,JSONObject item){
        int star=explicit(item);
        if(star>0)return star;
        String key=item.optString("key");
        switch(item.optString("kind")){
            case "weapons":return explicit(o(o(lab.catalog,"weapons"),key));
            case "characters":return a(lab.people.get(key),"info").optInt(0);
            case "artifacts":return lab.ranks.piece(lab.catalog,null,item);
            default:return 0;
        }
    }

    /** Bit n indicates an allowed n-star piece. A set preview uses its highest available tier. */
    static int support(JSONObject catalog,JSONObject actor,String key){
        JSONObject custom=o(actor,"equipment").optJSONObject(key);
        int bits=0;
        if(custom!=null){
            int max=explicit(custom),min=custom.optInt("minStar",max);
            for(int i=1;i<=5;i++)if(i>=min&&i<=max)bits|=1<<i;
        }else{
            JSONArray allowed=a(o(catalog,"setStars"),key);
            for(int i=0;i<allowed.length();i++){
                int n=allowed.optInt(i);
                if(n>=1&&n<=5)bits|=1<<n;
            }
        }
        return bits;
    }
    static int highest(int bits){
        return bits==0?0:31-Integer.numberOfLeadingZeros(bits);
    }
    static String range(int bits){
        if(bits==0)return "";
        int min=Integer.numberOfTrailingZeros(bits),max=highest(bits);
        return (min==max?Integer.toString(max):min+"–"+max)+" 星";
    }

    static int allowed(JSONObject catalog,JSONObject actor,String set){
        int bits=support(catalog,actor,set);
        return bits==0?0x3e:bits;  // Scattered pieces may be of any rarity.
    }
    int maximum(int star){return o(levels(),""+star).optInt("max",-1);}
    private JSONArray mainRow(int star,String main){
        JSONObject stats=o(o(levels(),""+star),"main");
        return a(stats,!stats.has(main)&&main.endsWith("%")?"elemental":main);
    }
    double mainValue(int star,int level,String main){
        double raw=mainRow(star,main).optDouble(level,Double.NaN);
        // GOOD imports use the displayed EM. Preserve imported decimals when unedited.
        return Double.isFinite(raw)&&"em".equals(main)?Math.round(raw):raw;
    }
    static int recordedLevel(JSONObject piece){
        double n=piece.optDouble("level",-1);
        return n>=0&&n<=20&&n==(int)n?(int)n:-1;
    }
    int levelFor(int star,String main,double value,int recorded){
        if(star<1||star>5||!Double.isFinite(value)||value<=0||main.isEmpty())return -1;
        JSONArray row=mainRow(star,main);
        for(int j=0;j<row.length();j++){
            if(recorded>=0&&j!=recorded)continue;
            double n=row.optDouble(j);
            if(equal(value,n)||("em".equals(main)&&equal(value,Math.round(n))))return j;
        }
        return -1;
    }
    int levelFor(JSONObject piece,int star){
        return levelFor(star,piece.optString("main"),piece.optDouble("value"),recordedLevel(piece));
    }
    String caption(JSONObject piece,int star){
        if(star<=0)return "";
        int level=levelFor(piece,star);
        return star+" 星"+(level>=0?" +"+level:"");
    }
    void pin(JSONObject catalog,JSONObject actor,JSONObject piece,JSONObject setting){
        int star=piece(catalog,actor,piece),level=levelFor(piece,star);
        if(level<0)return;
        put(setting,"star",star);
        put(setting,"level",level);
    }
    /** Report the first conflict only. Hypothetical pieces are still usable for simulation. */
    String subIssue(JSONObject p,int star,int level){
        JSONObject tier=o(levels(),""+star);
        if(star<1||level<0||level>maximum(star))return "";
        JSONArray subs=a(p,"subs"),start=a(tier,"start");
        Set<String> used=new HashSet<>();
        for(int i=0;i<subs.length();i++){
            JSONArray sub=row(subs,i);
            String key=sub.optString(0);
            if(key.isEmpty())continue;
            String where="第 "+(i+1)+" 条";
            if(key.equals(p.optString("main")))return where+"与主词条相同。";
            if(!used.add(key))return where+"与前面的副词条重复。";
            JSONArray rolls=a(o(tier,"rolls"),key);
            int n=1;
            while(n<=level/4+1&&!makes(rolls,n,0,0,sub.optDouble(1),flat(key)))n++;
            if(n>level/4+1)return where+"的数值无法由 "+star+" 星 +"+level+" 强化得到。";
        }
        if(fits(p,tier,level))return "";
        if(start.length()>0){
            int low=Math.min(4,start.optInt(0)+level/4);
            int high=Math.min(4,start.optInt(start.length()-1)+level/4);
            if(used.size()<low||used.size()>high)
                return star+" 星 +"+level+" 应有 "+low+(high==low?"":" 或 "+high)+" 条副词条。";
        }
        return "副词条合计与当前等级的强化次数不符。";
    }
    private static boolean flat(String key){
        return "hp".equals(key)||"atk".equals(key)||"def".equals(key)||"em".equals(key);
    }

    /** Old plans retained set, stats and values only. Cross-check the possible main-value rows
     * against enhancement rolls if multiple rarities share that displayed number. */
    int piece(JSONObject catalog,JSONObject actor,JSONObject piece){
        String set=piece.optString("set",piece.optString("key"));
        int bits=allowed(catalog,actor,set);
        int known=explicit(piece);
        if(known!=0&&(bits&(1<<known))!=0)return known;
        String main=piece.optString("main");
        double value=piece.optDouble("value",0);
        if(value<=0||!Double.isFinite(value)||main.isEmpty())return 0;
        int level=recordedLevel(piece),possible=0;
        int[] atLevel={-1,-1,-1,-1,-1,-1};
        for(int i=1;i<=5;i++){
            if((bits&(1<<i))==0)continue;
            atLevel[i]=levelFor(i,main,value,level);
            if(atLevel[i]>=0)possible|=1<<i;
        }
        if(Integer.bitCount(possible)<=1)return highest(possible);
        int matched=0;
        for(int i=1;i<=5;i++)if(atLevel[i]>=0&&fits(piece,o(levels(),""+i),atLevel[i]))matched|=1<<i;
        return Integer.bitCount(matched)==1?highest(matched):0;
    }
    private static boolean equal(double a,double b){return Math.abs(a-b)<1e-6;}
    private static boolean fits(JSONObject p,JSONObject tier,int level){
        JSONArray subs=a(p,"subs"),start=a(tier,"start");
        Set<String> names=new HashSet<>();
        int counts=1;
        for(int i=0;i<subs.length();i++){
            JSONArray sub=row(subs,i);
            String key=sub.optString(0);
            if(key.isEmpty())continue;
            if(key.equals(p.optString("main"))||!names.add(key)||names.size()>4)return false;
            JSONArray rolls=a(o(tier,"rolls"),key);
            boolean flat=flat(key);
            int viable=0;
            for(int n=1;n<=1+level/4;n++)
                if(makes(rolls,n,0,0,sub.optDouble(1),flat))viable|=counts<<n;
            if(viable==0)return false;
            counts=viable;
        }
        for(int i=0;i<start.length();i++){
            int total=start.optInt(i)+level/4;
            if(names.size()==Math.min(total,4)&&(counts&(1<<total))!=0)return true;
        }
        return false;
    }
    private static boolean makes(JSONArray rolls,int left,int first,int cents,double goal,boolean flat){
        if(left==0)return equal(goal,cents/100.0)||equal(goal,flat?Math.round(cents/100.0):Math.round(cents/10.0)/10.0);
        for(int i=first;i<rolls.length();i++)
            if(makes(rolls,left-1,i,cents+rolls.optInt(i),goal,flat))return true;
        return false;
    }
}
