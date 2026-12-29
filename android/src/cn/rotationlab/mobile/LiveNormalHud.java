package cn.rotationlab.mobile;

import android.view.View;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** The trial and the frame browser read the same accepted attack state. */
final class LiveNormalHud extends Ui {
    private final Lab lab;
    private final JSONArray team;
    LiveNormalHud(Lab lab,JSONObject plan){
        super(lab.host);
        this.lab=lab;
        team=a(plan,"team");
    }
    private String name(int who){
        return who>=0&&who<team.length()?lab.name(at(team,who)):"队员";
    }
    private String owner(int who,int front){return who==front?"":name(who)+" · ";}

    private static String contact(JSONObject normal){
        JSONObject cast=normal.optJSONObject("last");
        if(cast==null)return "";
        return "F"+cast.optInt("frame")+" 起手 · "+(normal.has("count")?count(normal)+" · ":"")+LiveNormal.contact(cast);
    }
    private static String count(JSONObject normal){
        return normal.has("count")?"累计出手 "+normal.optInt("count")+" 次":"";
    }
    private static String follow(JSONObject normal,JSONObject ready){
        String next=LiveNormal.next(normal),gate=LiveNormal.ready(normal,ready);
        return next+(gate.isEmpty()?"":(next.isEmpty()?"":" · ")+gate);
    }
    private static String compactFollow(JSONObject normal,JSONObject ready){
        if(normal==null)return "";
        int delay=normal.optInt("recovery");
        String gate=delay>0?"恢复 "+delay+" 帧":LiveNormal.ready(normal,ready);
        return LiveNormal.next(normal,true)+(gate.isEmpty()?"":" · "+gate);
    }
    private String outcome(LiveNormal.Inputs inputs,int front,boolean finished){
        LiveNormal.Ticket ticket=inputs.latest();
        if(ticket==null)return "";
        int pending=inputs.waiting();
        String text=owner(ticket.who,front)+ticket.message(finished);
        if(pending>0&&(ticket.ended()||pending>1))text+=" · "+pending+" 次"+(finished?"未执行":"待执行");
        return text;
    }
    void trial(LinearLayout body,JSONObject reply,LiveNormal.Inputs inputs,Runnable attack){
        JSONArray data=a(reply,"row"),party=row(data,6);
        int front=data.optInt(0),who=LiveNormal.recent(party,front);
        JSONObject normal=LiveNormal.member(party,who),active=LiveNormal.member(party,front);
        LiveNormal.Ticket ticket=inputs.latest();
        if(normal==null&&ticket==null&&attack==null)return;

        LinearLayout box=col(),line=line(),facts=col();
        pad(box,8,5);
        box.setBackground(bg(MINT,10,BORDER));
        facts.setMinimumHeight(dp(48));
        JSONObject cast=normal==null?null:normal.optJSONObject("last");
        boolean showNext=active!=null&&!reply.optBoolean("end");
        String follow=showNext?compactFollow(active,o(o(reply,"ready"),"attack")):"";
        if(normal!=null){
            String lead=cast!=null&&ticket!=null&&!ticket.ended()?"最近 · ":"";
            String headline=lead+owner(who,front)+LiveNormal.summary(normal);
            int tone=LiveNormal.interrupted(cast)?ERROR:PRIMARY;
            facts.addView(label(headline+"  ›",15,tone,true));
            if(cast!=null)facts.addView(label(contact(normal),13,INK,false));
            else if(!follow.isEmpty())facts.addView(label(follow,13,INK,false));
            int segments=cast==null?normal.optInt("max"):cast.optInt("max");
            int step=cast==null||cast.has("resetFrame")||"fallen".equals(cast.optString("end"))?0:cast.optInt("index");
            if(segments>=2&&segments<=8){
                LinearLayout meter=line();
                for(int i=0;i<segments;i++){
                    View part=new View(host);
                    part.setBackground(bg(i<step?PRIMARY:BORDER,2,0));
                    LinearLayout.LayoutParams size=new LinearLayout.LayoutParams(0,dp(3),1);
                    if(i>0)size.setMarginStart(dp(3));
                    meter.addView(part,size);
                }
                add(facts,space(3),meter);
            }
        }else facts.addView(label("普攻 · 单次输入",14,INK,true));
        if(normal!=null||ticket!=null)
            clickable(facts,()->details(party,front,reply.optInt("frame"),o(o(reply,"ready"),"attack"),inputs,reply.optBoolean("end")));
        flex(line,facts);
        if(attack!=null){
            TextView action=primary("A 普攻",attack);
            action.setContentDescription("前台普攻一次，加入动作队尾并前进一帧");
            action.setTooltipText("加入一次普攻，已有动作优先");
            pad(action,6,6);
            gap(line,5);
            line.addView(action);
        }
        box.addView(line);
        boolean justCast=ticket!=null&&ticket.who==who&&"executed".equals(ticket.status)&&
                inputs.waiting()==0&&cast!=null&&ticket.frame==cast.optInt("frame",-1);
        if(justCast)facts.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        if(ticket!=null&&!justCast){
            TextView receipt=label(outcome(inputs,front,reply.optBoolean("end")),13,
                    ticket.rejected()?ERROR:ticket.ended()?PRIMARY:WARNING,true);
            receipt.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
            box.addView(receipt);
        }
        if(cast!=null&&!follow.isEmpty())
            box.addView(label((front==who?"":name(front)+" · ")+follow,13,INK,false));
        String context=history(normal,who,front);
        if(!context.isEmpty())box.addView(label(context,12,HINT,false));
        if(attack!=null&&ticket==null&&normal==null)
            box.addView(label("点按一次加入队尾，前进 1 帧",12,HINT,false));
        add(body,box,space(5));
    }
    private String history(JSONObject normal,int who,int front){
        if(normal==null)return "";
        if(who==front)return LiveNormal.prior(normal);
        JSONObject cast=normal.optJSONObject("last");
        if(cast==null||(!cast.has("resetFrame")&&!LiveNormal.interrupted(cast)))return "";
        return name(who)+" · "+LiveNormal.next(normal);
    }

    // Per-frame playback never uses the live input history or the last UI selection.
    String replay(JSONArray party,int front){
        int who=LiveNormal.recent(party,front);
        JSONObject normal=LiveNormal.member(party,who);
        if(normal==null)return "";
        JSONObject active=LiveNormal.member(party,front);
        String caption=owner(who,front)+LiveNormal.summary(normal)+"  ›";
        String contact=contact(normal);
        if(!contact.isEmpty())caption+="\n"+contact;
        String next=compactFollow(active,null);
        String context=history(normal,who,front);
        return caption+(next.isEmpty()?"":"\n"+(front==who?"":name(front)+" · ")+next)+(context.isEmpty()?"":"\n"+context);
    }
    static String personal(JSONObject normal){
        if(normal==null)return "";
        String contact=contact(normal);
        return LiveNormal.summary(normal)+(contact.isEmpty()?"":"\n"+contact)+"\n"+follow(normal,null);
    }

    private void allSwings(int actor,java.util.List<JSONObject> casts,int mode,int first){
        String[] filters={"全部","打断","重置","落空"};
        java.util.ArrayList<Integer> visible=new java.util.ArrayList<>();
        for(int i=0;i<casts.size();i++)if(LiveNormal.matches(casts.get(i),mode))visible.add(i);
        int end=Math.min(first+12,visible.size());
        Sheet s=new Sheet(name(actor)+" · 全部普攻");
        s.body.addView(tabs(filters,mode,next->{
            if(next!=mode){s.close();allSwings(actor,casts,next,0);}
        }));
        s.body.addView(note(visible.isEmpty()?"暂时没有「"+filters[mode]+"」的普攻":
                "按出手时间倒序  ·  "+(first+1)+"–"+end+" / "+visible.size()));
        for(int index=first;index<end;index++){
            int i=visible.get(index);
            JSONObject cast=casts.get(i);
            divider(s.body);
            TextView entry=label("第 "+(casts.size()-i)+" 次  ·  "+LiveNormal.detail(cast),
                    14,LiveNormal.interrupted(cast)?WARNING:INK,false);
            pad(entry,0,7);
            s.body.addView(entry);
        }
        if(first>0)flex(s.footer,button("较新记录",()->{s.close();allSwings(actor,casts,mode,first-12);}));
        if(end<visible.size())flex(s.footer,button("更早记录",()->{s.close();allSwings(actor,casts,mode,end);}));
        s.show();
    }

    void details(JSONArray party,int front,int frame,JSONObject ready,LiveNormal.Inputs inputs,boolean finished){
        Sheet s=new Sheet("普攻记录 · F"+frame);
        if(inputs!=null&&inputs.latest()!=null){
            LiveNormal.Ticket t=inputs.latest();
            s.body.addView(label("普攻输入 · "+outcome(inputs,front,finished),14,t.rejected()?ERROR:INK,true));
            if(t.requested>0)pair(s.body,"请求帧","F"+t.requested);
        }
        for(int i=0;i<party.length();i++){
            int slot=(front+i)%party.length();
            JSONObject normal=LiveNormal.member(party,slot);
            if(normal==null||slot!=front&&!normal.has("last"))continue;
            String heading=name(slot)+(slot==front?" · 前台":"");
            s.body.addView(title(heading));
            if(normal.has("count"))s.body.addView(label(count(normal),15,PRIMARY,true));
            if(!finished){
                String status=follow(normal,slot==front?ready:null);
                if(!status.isEmpty())s.body.addView(note(status));
            }
            if(inputs!=null&&normal.optInt("count")>2){
                java.util.List<JSONObject> casts=inputs.history(slot);
                if(casts.size()==normal.optInt("count"))
                    s.body.addView(soft("查看全部 "+casts.size()+" 次普攻",()->allSwings(slot,casts,0,0)));
            }
            for(String key:new String[]{"last","previous"}){
                JSONObject cast=normal.optJSONObject(key);
                if(cast==null)continue;
                divider(s.body);
                TextView entry=label(("last".equals(key)?"最近一次":"上一次")+" · "+LiveNormal.detail(cast),
                        14,LiveNormal.interrupted(cast)?WARNING:INK,false);
                pad(entry,0,7);
                s.body.addView(entry);
            }
        }
        s.body.addView(note("出手按实际执行的普攻计数。一段可能多次命中或击中多个目标。远程攻击收招后仍可能命中。"));
        Elements.team(s.body,lab,team);
        s.show();
    }
}
