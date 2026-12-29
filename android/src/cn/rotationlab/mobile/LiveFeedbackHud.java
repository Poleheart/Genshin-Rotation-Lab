package cn.rotationlab.mobile;

import android.content.res.ColorStateList;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** Read the accepted frame. Looking up a cooldown never queues a trial input. */
final class LiveFeedbackHud extends Ui {
    private final Lab lab;
    private final JSONArray team,rows;
    private final JSONObject ready;
    private final boolean ignore;
    private final int front,frame;

    LiveFeedbackHud(Lab lab,JSONObject source,JSONObject last) {
        super(lab.host);
        this.lab=lab;
        team=a(source,"team");
        JSONArray data=a(last,"row");
        rows=row(data,6);
        front=data.optInt(0);
        frame=last.optInt("frame");
        ready=o(last,"ready");
        ignore=source.optBoolean("ignore");
    }
    static String time(int frames){
        long tenths=((long)Math.max(0,frames)+5)/6;
        return tenths/10+"."+tenths%10+" 秒";
    }
    static String lock(JSONObject availability){
        String block=str(availability,"block","");
        int frames=availability==null?0:availability.optInt("frames");
        if(frames<=0)return block;
        return block.isEmpty()?time(frames)+"后可用":block+" "+time(frames);
    }
    static final class Unit {
        final int count,capacity,next,cooldown;
        final double value,limit,cost;
        final boolean ignore,fallen;
        final String skill,resource,skillBlock,burstBlock;
        Unit(JSONArray actor, boolean ignoreEnergy){
            JSONObject details=at(actor,17);
            count=Math.max(0,details.optInt("charges",actor.optInt(6)));
            capacity=Math.max(0,details.optInt("maxCharges"));
            next=Math.max(0,details.optInt("nextCharge",actor.optInt(4)));
            cooldown=Math.max(0,details.optInt("burstCD",actor.optInt(5)));
            ignore=details.optBoolean("ignoreEnergy",ignoreEnergy);
            fallen=at(actor,15).optInt("无法战斗")==1;
            String label=str(details,"skillName",""),unit=str(details,"resource","");
            skill=label.isEmpty()?"战技":label;
            resource=unit.isEmpty()?"能量":unit;
            value=details.optDouble("value",actor.optDouble(2,0));
            limit=details.optDouble("limit",actor.optDouble(3,0));
            cost=details.optDouble("burstCost",limit);
            String e=str(details,"skillBlock",""),q=str(details,"burstBlock","");
            if(actor.optJSONObject(17)==null){
                if(count==0&&next>0)e="战技冷却中";
                if(cooldown>0)q="爆发冷却中";
                else if(!ignore&&value<cost)q="元素能量不足";
            }
            if(actor.length()==0)e=q="无队员数据";
            if(fallen)e=q="无法战斗";
            skillBlock=e;burstBlock=q;
        }
        String stock(){return capacity>0?count+" / "+capacity+" 次":"剩 "+count+" 次";}
        String amount(){return resource+" "+num(value)+(limit>0?" / "+num(limit):"");}
        int progress(){return limit>0?(int)Math.round(Math.min(1,Math.max(0,value/limit))*1000):0;}
        String gate(){
            if(ignore)return "能量".equals(resource)?"忽略能量":"免资源限制";
            return cost==limit?"":cost==0?"无需"+resource:"需 "+num(cost);
        }
        String status(boolean isSkill,boolean active,JSONObject ready){
            if(fallen)return "无法战斗";
            int frames=isSkill?next:cooldown;
            String block=isSkill?skillBlock:burstBlock;
            String delay=frames>0?time(frames):"";
            boolean cooling="战技冷却中".equals(block)||"爆发冷却中".equals(block);
            String wait=delay.isEmpty()?"":isSkill&&count>0&&!cooling?
                    delay+"后恢复 1 次":"冷却 "+delay;
            if(cooling&&!wait.isEmpty()){
                return wait+(!isSkill&&!ignore&&value<cost?" · "+resource+"不足":"");
            }
            if(block.isEmpty())block=lock(ready);
            if(block.isEmpty())block=!active?"需先切换":isSkill?"可用":"就绪";
            return block+(wait.isEmpty()?"":" · "+wait);
        }
    }

    private Unit unit(int slot){return new Unit(row(rows,slot),ignore);}
    private JSONObject ready(int slot,String key){
        return ready.optJSONObject(slot==front?key:"swap"+slot);
    }
    private void meter(LinearLayout panel,Unit u,int tint) {
        if(u.limit<=0)return;
        ProgressBar bar=new ProgressBar(host,null,android.R.attr.progressBarStyleHorizontal);
        bar.setIndeterminate(false);
        bar.setProgressBackgroundTintList(ColorStateList.valueOf(BORDER));
        bar.setProgressTintList(ColorStateList.valueOf(u.fallen?HINT:tint));
        bar.setMax(1000);
        bar.setProgress(u.progress());
        bar.setContentDescription("元素爆发 · "+u.amount());
        panel.addView(bar,size(-1,dp(9)));
    }
    private void showUnit(LinearLayout box,int slot,boolean detailed){
        JSONObject actor=at(team,slot);
        Unit u=unit(slot);
        int tint=Elements.ink(lab.actorElement(actor));
        box.setBackground(bg(PAPER,9,slot==front?BORDER:0));
        pad(box,10,7);
        if(detailed){
            String who=(slot+1)+"号  "+lab.name(actor)+(front==slot?" · 前台":"");
            box.addView(label(who,15,u.fallen?ERROR:tint,true));
            if(slot!=front&&!u.fallen){
                String swap=lock(ready(slot,"swap"));
                if(!swap.isEmpty())box.addView(label("切换受限 · "+swap,13,WARNING,false));
            }
        }
        String skill=u.status(true,slot==front,ready(slot,"skill"));
        String burst=u.status(false,slot==front,ready(slot,"burst"));
        String gate=u.gate();
        add(box,label(u.skill+"  "+u.stock()+"  ·  "+skill,13,u.fallen?ERROR:INK,true),
                label("爆发  "+u.amount()+(gate.isEmpty()?"":" · "+gate)+"  ·  "+burst,13,u.fallen?ERROR:INK,false));
        meter(box,u,tint);
        if(detailed){
            String attacks=LiveNormalHud.personal(LiveNormal.member(rows,slot));
            if(!attacks.isEmpty())box.addView(label(attacks,13,INK,false));
        }
        if(detailed&&(u.next>0||u.cooldown>0)){
            String e=u.next>0?u.skill+"恢复还需 "+u.next+" 帧":"";
            String q=u.cooldown>0?"爆发冷却还需 "+u.cooldown+" 帧":"";
            box.addView(label(e+(e.isEmpty()||q.isEmpty()?"":" · ")+q,12,HINT,false));
        }
    }
    LinearLayout active(){
        LinearLayout box=col();
        showUnit(box,front,false);
        return box;
    }
    void party(){
        Sheet state=new Sheet("全队状态 · F"+frame);
        for(int i=0;i<team.length();i++){
            LinearLayout box=col();
            showUnit(box,i,true);
            add(state.body,box,space(6));
        }
        state.show();
    }
}
