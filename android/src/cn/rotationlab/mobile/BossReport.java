package cn.rotationlab.mobile;

import android.widget.LinearLayout;

import org.json.JSONArray;
import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** Batch times are measured in frames. Damage attribution belongs to the sampled replay. */
final class BossReport extends Panel {
    private final Review review;
    BossReport(Review review){super(review.lab);this.review=review;}

    static void mechanics(Panel owner,int frame,JSONArray targets,JSONArray auras){
        Sheet sheet=owner.new Sheet("敌人机制 · F"+frame);
        for(int i=0;i<targets.length();i++){
            JSONArray t=row(targets,i);
            if(!BossReadout.special(t))continue;
            if(i>0)owner.divider(sheet.body);
            sheet.body.addView(owner.note(BossReadout.details(t)));
            String aura=auras==null?str(t,1):str(auras,i);
            if(!aura.isEmpty())owner.pair(sheet.body,"元素附着",aura);
        }
        sheet.show();
    }

    private static String time(JSONObject stats,String key){
        return num(stats.optDouble(key)/60)+" 秒";
    }
    private void finish(LinearLayout box,JSONObject result){
        JSONObject batch=o(result,"enemyBatch"),end=o(result,"enemyDefeat");
        int samples=batch.optInt("samples"),wins=batch.optInt("defeats");
        if(samples>1){
            pair(box,"击破次数",wins+" / "+samples+" · "+num(100d*wins/samples)+"%");
            if(wins>0&&!batch.isNull("median")){
                pair(box,"击破中位时间",time(batch,"median"));
                if(!batch.isNull("mean"))pair(box,"平均击破时间",time(batch,"mean"));
                if(!batch.isNull("fastest")&&!batch.isNull("slowest"))
                    pair(box,"最快 / 最慢",time(batch,"fastest")+" / "+time(batch,"slowest"));
                box.addView(note("用时只统计已击破的样本。"));
            }
        }
        if(end.has("frame")){
            int f=end.optInt("frame");
            if(f>=0&&f<review.frames().length())
                box.addView(item("回放样本击破","F"+f+" · "+seconds(f),"逐帧",()->review.browser.jump(1,f)));
            else pair(box,"回放样本击破","F"+f+" · "+seconds(f));
        }else if(samples>0)pair(box,"回放样本","未击破");
        if(samples>0||end.has("frame"))box.addView(note("秒伤按完整的 "+num(result.optDouble("seconds"))+" 秒计算。"));
    }
    void show(LinearLayout page){
        JSONObject result=review.result();
        if(!result.has("enemyBatch")&&!result.has("enemyDefeat")&&!result.has("duckSample")&&
                (lab.snapshot==null||!lab.snapshot.has("monster")))return;
        JSONArray frames=review.frames(),targets=row(row(frames,frames.length()-1),8);
        JSONObject duck=result.optJSONObject("duckSample");
        if(duck==null&&BossReadout.duck(row(targets,0)))duck=at(row(targets,0),18);

        // Do not add the display column into team damage. HP losses [7]
        // already include apportioned retaliation and exclude device hits.
        double shield=0,feedback=0,direct=0;
        if(duck==null){
            JSONArray hits=review.hits();
            for(int i=0;i<hits.length();i++){
                JSONArray h=row(hits,i);
                JSONObject meta=h.optJSONObject(9);
                if(meta==null){direct+=h.optDouble(7,0);continue;}
                switch(meta.optString("kind")){
                    case "shield":shield+=BossReadout.display(h);direct+=h.optDouble(7,0);break;
                    case "feedback":feedback+=h.optDouble(7,0);break;
                    default:direct+=h.optDouble(7,0);
                }
            }
        }
        if(duck==null&&shield==0&&feedback==0&&!result.has("enemyBatch")&&!result.has("enemyDefeat"))return;
        LinearLayout box=card(page);
        box.addView(title("敌人击破与承伤"));
        finish(box,result);
        if(duck!=null){
            add(box,title("重拳出击鸭 · 回放样本"),note("本体直伤与撞击返伤计入总伤。冲鸭机关的承伤单列。"));
            double body=duck.optDouble("direct",0),back=duck.optDouble("feedback",0);
            pair(box,"本体承伤",num(body+back));
            pair(box,"本体直伤",num(body));
            pair(box,"撞击返伤",num(back));
            pair(box,"机关承伤 · 另计",num(duck.optDouble("childDamage",0)));
            pair(box,"召唤轮数",duck.optInt("waves",duck.optInt("wave"))+" 轮");
            if(targets.length()>1&&BossReadout.duck(row(targets,0)))
                box.addView(soft("查看五只机关明细",()->members(targets)));
        }else if(shield>0||feedback>0){
            box.addView(title("承伤明细 · 回放样本"));
            pair(box,"本体承伤",num(direct+feedback));
            pair(box,"本体直伤",num(direct));
            pair(box,"机制反噬",num(feedback));
            if(shield>0)pair(box,"护盾吸收 · 另计",num(shield));
        }
    }
    private void members(JSONArray targets){
        Sheet sheet=new Sheet("冲鸭机关 · 回放样本");
        sheet.body.addView(note("同一槽位的多轮承伤与返伤累加。返伤已经计入本体承伤。"));
        for(int i=1;i<targets.length();i++){
            JSONArray t=row(targets,i);
            if(!BossReadout.duck(t))continue;
            JSONObject s=at(t,18);
            sheet.body.addView(title("槽 "+s.optInt("slot")+" · "+BossReadout.heading(t)));
            pair(sheet.body,"结束状态",str(t,4));
            pair(sheet.body,"累计承伤",num(s.optDouble("direct",0)));
            pair(sheet.body,"累计返伤",num(s.optDouble("feedback",0)));
        }
        sheet.show();
    }
}
