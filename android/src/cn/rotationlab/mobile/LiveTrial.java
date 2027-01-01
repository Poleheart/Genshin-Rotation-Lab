package cn.rotationlab.mobile;

import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayDeque;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Immutable trial inputs. Only an explicit apply operation changes the saved rotation. */
final class LiveTrial extends Panel {
    private final ArrayDeque<JSONObject> future = new ArrayDeque<>();
    private JSONArray requests = arr(), events = arr();
    private JSONObject source, last;
    private String original;
    private boolean enemyStops;
    private Sheet sheet;
    private final FieldPlot.Camera camera=new FieldPlot.Camera();
    private final LiveFeedback feedback=new LiveFeedback();
    private final EnemyChoices.History choices=new EnemyChoices.History();
    private final LiveNormal.Inputs normalInputs=new LiveNormal.Inputs();
    private boolean showNumbers=true;

    LiveTrial(Lab lab) { super(lab); }

    void show() {
        original = plan().toString();
        JSONObject start = cloneObj(plan());
        if (start.isNull("fixedSeed")) put(start,"fixedSeed",74581);
        sheet = new Sheet("逐步试演");
        submit(start,arr(),future::clear);
    }

    private TextView receipt(JSONArray hit,boolean detail){
        int dealer=hit.optInt(1,-1);
        JSONObject actor=at(a(source,"team"),dealer);
        String from=actor.length()==0?"机制":lab.name(actor);
        String damage=LiveFeedback.quantity(LiveFeedback.displayed(hit));
        JSONObject meta=at(hit,8);
        int key=hit.optInt(5),slot=meta.optInt("slot",0);
        String target="目标 "+(slot>0?slot:key);
        if(detail&&slot>0&&key!=slot)target+="（实例 "+key+"）";
        String msg=(detail?"":"F"+hit.optInt(0)+"  ")+from+" · "+hit.optString(2)+" · "+target+
                LiveFeedback.hitLabel(hit)+(detail&&hit.optBoolean(4)?" · 暴击":"")+" · "+damage;
        TextView view=label(msg,14,INK,true);
        if(actor.length()>0){
            String element=lab.actorElement(actor);
            view.setText(Elements.tint(view.getText()," · "+damage,element));
            Elements.tone(view,from,element);
        }
        return view;
    }
    private void hitBreakdown(JSONArray hits,int from){
        Sheet detail=new Sheet("命中明细 · F"+row(hits,from).optInt(0));
        double total=0;
        for(int i=from;i<hits.length();i++)total+=row(hits,i).optDouble(6,0);
        add(detail.body,note("同帧 "+(hits.length()-from)+" 击    计入总伤 "+LiveFeedback.quantity(total)));
        for(int i=from;i<hits.length();i++){
            JSONArray hit=row(hits,i);
            divider(detail.body);
            detail.body.addView(receipt(hit,true));
            String kind=at(hit,8).optString("kind");
            String text="计入总伤 "+LiveFeedback.quantity(hit.optDouble(6,0));
            if("duck".equals(kind))text+=" · 小鸭撞回时才结算返伤";
            else if("shield".equals(kind))text+=" · 本次由护盾吸收";
            detail.body.addView(note(text));
        }
        detail.show();
    }
    private int frame() { return last.optInt("frame"); }
    private boolean finished() { return last.optBoolean("end"); }
    private boolean interactive() {
        return source.optJSONObject("interactive") != null && o(source,"interactive").optBoolean("enabled",true);
    }

    private String openingSwitch(int who) {
        if(interactive()||source.optBoolean("custom")||
                (frame()!=0&&(requests.length()!=1||!"cast".equals(last.optString("stop")))))return "";
        JSONArray steps=a(source,"steps"),team=a(source,"team");
        for(int i=0;i<steps.length();i++){
            JSONObject step=at(steps,i);
            String key=step.optString("key");
            if("wait".equals(key)||"returnpos".equals(key))continue;
            int target=step.optInt("who",-1);
            if(!"swap".equals(key)||step.isNull("openingFrom")||target==who||target<0||target>=team.length()||
                    !step.optString("openingFrom").equals(at(team,who).optString("id")))return "";
            return "首步换人 · "+name(who)+" → "+name(target)+"。"+
                    (frame()==0?"换人开始和实际换入可能在不同帧。":"换人已开始，前台尚未切换。");
        }
        return "";
    }

    // A failed or cancelled simulation never replaces the checkpoint on screen.
    private void submit(JSONObject plan, JSONArray proposed, Runnable accepted) {
        JSONObject query = obj("cmd","live","plan",plan,"requests",proposed,"compact",true,"describe",true);
        lab.request(query,"正在试演至所选停点…",value->{
            JSONObject response = (JSONObject)value;
            JSONObject reply = o(response,"last");
            if (reply.optInt("seq",-1) != proposed.length() || !reply.has("row"))
                throw new IllegalArgumentException("试演没有返回完整停点。");
            choices.accept(proposed.length(),reply);
            source = plan;
            last = reply;
            normalInputs.accept(proposed,last);
            feedback.receive(last);
            events = a(response,"events");
            enemyStops = response.optBoolean("supportsEnemy") &&
                    !"legacy".equals(o(source,"enemyBehavior").optString("mode","legacy"));
            requests = proposed;
            accepted.run();
            refresh();
            if (!sheet.dialog.isShowing()) sheet.show();
        });
    }

    private JSONArray prefix(int count) {
        JSONArray next = arr();
        for (int i=0; i<count; i++) next.put(at(requests,i));
        return next;
    }
    private void advance(JSONObject request) {
        if (finished()) { toast("已到试演末尾，可退回上一停点。"); return; }
        submit(source,prefix(requests.length()).put(request),future::clear);
    }
    private void back() {
        if (requests.length()==0) return;
        int index=requests.length()-1;
        JSONObject removed=at(requests,index);
        submit(source,prefix(index),()->future.addFirst(removed));
    }
    private void redo() {
        if (!future.isEmpty()) submit(source,prefix(requests.length()).put(future.getFirst()),future::removeFirst);
    }
    private static String reason(String stop) {
        switch(stop) {
            case "start": return "战斗开始";
            case "hit": return "我方命中";
            case "cast": return "动作执行";
            case "ready": return "动作可用";
            case "event": return "场上事件";
            case "enemy": return "敌人行动";
            case "target": return "目标失效";
            case "rejected": return "输入被拒绝";
            case "expired": return "输入已过期";
            case "end": return "试演结束";
            default: return "到达指定帧";
        }
    }
    private TextView enabled(TextView view,boolean on) {
        view.setEnabled(on);
        if (!on) view.setAlpha(.42f);
        return view;
    }

    // The raw live frame omits the frame-number column of a report sample.
    // A zero health value alone is not proof of defeat in legacy simulations.
    static boolean defeated(JSONArray row,int slot){
        return at(row(row(row,6),slot),15).optInt("无法战斗")==1;
    }
    String unavailable(JSONArray row){
        StringBuilder labels=new StringBuilder();
        int down=0;
        for(int i=0;i<members().length();i++)if(defeated(row,i)){
            if(down++>0)labels.append("、");
            labels.append(name(i));
        }
        if(down==0)return "";
        return "无法战斗 · "+labels+(down==members().length()?"\n当前没有队员可上场":"");
    }

    private void refresh() {
        LinearLayout body=sheet.body, footer=sheet.footer;
        body.removeAllViews();
        footer.removeAllViews();
        sheet.heading.setText("逐步试演 · F"+frame());
        JSONArray row=a(last,"row"), bodies=a(last,"bodies");
        int who=row.optInt(0);
        JSONArray actor=row(row(row,6),who);
        LiveFeedbackHud hud=new LiveFeedbackHud(lab,source,last);
        add(body,label(reason(last.optString("stop"))+"   ·   "+seconds(frame())+"   ·   前台 "+name(who),16,INK,true),
                note(last.optString("state")+"  ·  生命 "+rounded(actor.optDouble(0))+
                        "    体力 "+num(row.optDouble(1))),space(4));
        String opening=openingSwitch(who);
        if(!opening.isEmpty())body.addView(note(opening));
        String down=unavailable(row);
        if(!down.isEmpty())body.addView(warn(down));
        new LiveNormalHud(lab,source).trial(body,last,normalInputs,
                !finished()&&interactive()&&!source.optBoolean("custom")?this::tapNormal:null);
        FieldPlot field=new FieldPlot(host,obj("tracks",bodies,"attacks",a(last,"attacks")),frame(),camera);
        JSONArray targets=row(row,7),boss=row(targets,0);
        field.targets=targets;
        field.picked=this::inspectTrack;
        field.groupPicked=group->field.choose(this,group,t->str(t,"name",FieldPlot.kindName(t)));
        if(showNumbers)field.setForeground(new LiveFeedbackOverlay(field,feedback));
        sheet.addPlot(field,186);
        TextView toggle=soft(showNumbers?"隐藏飘字":"显示飘字",null);
        clickable(toggle,()->{
            showNumbers=!showNumbers;
            toggle.setText(showNumbers?"隐藏飘字":"显示飘字");
            field.setForeground(showNumbers?new LiveFeedbackOverlay(field,feedback):null);
        });
        body.addView(hud.active());
        if(BossReadout.special(boss)){
            TextView state=label(BossReadout.heading(boss)+" · "+compact(boss.optDouble(2))+"   机制 ›\n"+
                    BossReadout.brief(boss),14,INK,true);
            state.setGravity(android.view.Gravity.CENTER_VERTICAL);
            state.setMinHeight(dp(48));
            clickable(state,this::bossDetails);
            body.addView(state);
        }
        body.addView(rowButtons(soft("全队状态",hud::party),toggle));
        JSONArray latest=choices.latest();
        if(latest.length()>0){
            EnemyChoices current=new EnemyChoices(lab,latest,source,"",null,null);
            body.addView(item("本次选招",current.summary(frame()),"详情",
                    ()->new EnemyChoices(lab,choices.rows(),source,"",null,null).recent(frame())));
        }
        for(int i=0;i<bodies.length();i++){
            JSONObject track=at(bodies,i), pose=FieldPlot.atFrame(track,frame());
            if(pose==null)continue;
            String kind=track.optString("kind");
            JSONObject intent=o(pose,"intent"), area=o(pose,"area");
            if(!"enemy".equals(kind)&&!"danger".equals(kind))continue;
            if(intent.length()==0&&area.length()==0)continue;
            String hint=str(intent,"move","")+" "+str(intent,"state","")+focus(intent);
            int strike=intent.optInt("strike",-1);
            if(strike>frame())hint+=" · "+(strike-frame())+" 帧后判定";
            if(area.has("r"))hint+=" · 半径 "+num(area.optDouble("r"))+" 米";
            if(area.optDouble("inner",0)>0)hint+=" · 内圈 "+num(area.optDouble("inner"))+" 米";
            body.addView(item(FieldPlot.kindName(track),hint.trim(),"详情",()->inspectTrack(track)));
        }
        JSONArray hits=a(last,"hits"), enemy=a(last,"enemyActions");
        if(hits.length()>0) {
            JSONArray hit=row(hits,hits.length()-1);
            int first=hits.length()-1;
            while(first>0&&row(hits,first-1).optInt(0)==hit.optInt(0))first--;
            final int offset=first;
            int count=hits.length()-first;
            TextView amount=receipt(hit,false);
            String more=count>1?"   同帧 "+count+" 击  ›":"  ›";
            amount.append(more);
            amount.setMinHeight(dp(48));
            amount.setGravity(android.view.Gravity.CENTER_VERTICAL);
            clickable(amount,()->hitBreakdown(hits,offset));
            body.addView(amount);
        }
        JSONArray heals=a(last,"heals");
        if(heals.length()>0){
            JSONObject h=at(heals,heals.length()-1);
            add(body,label("F"+h.optInt("frame")+"  "+name(h.optInt("actor"))+" · 治疗 +"+
                    LiveFeedback.quantity(h.optDouble("amount",0)),14,PRIMARY,true));
        }
        if(enemy.length()>0) {
            JSONObject e=highlight(enemy);
            add(body,label("F"+e.optInt("frame")+"  "+e.optString("name")+" · "+e.optString("state")+
                    (bleed(e)?" · "+name(e.optInt("actor",-1)):focus(e))+
                    (e.has("why")?" · "+e.optString("why"):"")+
                    reaction(e)+debt(e,true)+
                    (e.optDouble("absorbed",0)>0?" · 吸收 "+num(e.optDouble("absorbed")):"")+
                    (e.optDouble("lost",0)>0?" · 扣血 "+num(e.optDouble("lost")):""),14,ERROR,true));
        }
        body.addView(rowButtons(soft("缩小",()->field.scaleBy(.75f)),soft("居中",field::recenter),
                soft("放大",()->field.scaleBy(1.333f))));
        showFeedback(body);
        gap(body,6);
        if (!finished()) {
            add(body,rowButtons(button("+1 帧",()->advance(obj("frames",1))),
                    button("+30 帧",()->advance(obj("frames",30))),button("更多停点",this::options)));
            gap(body,6);
            if (interactive()) {
                add(body,rowButtons(button("试走位",()->direction(true)),button("试朝向",()->direction(false)),
                        button("试动作",this::actionTrial)));
            } else if (!source.optBoolean("custom")) {
                body.addView(button("用交互副本试走位",this::enable));
            } else body.addView(note("脚本方案支持逐步观察。改为交互排轴后可试走位。"));
        }
        int changes=changeCount(requests);
        if (changes>0) add(body,space(6),primary("将 "+changes+" 条试演输入写回方案",this::apply));
        add(body,rowButtons(enabled(soft("重做",this::redo),!future.isEmpty()),
                enabled(soft("回到开头",()->submit(source,arr(),future::clear)),requests.length()>0),
                soft("查看记录",this::inspect)));
        add(body,note("固定种子 "+source.optLong("fixedSeed")+" · 单次试演 · "+requests.length()+
                " 个停点。关闭后丢弃尚未写回的输入。"));
        flex(footer,enabled(button("退回",this::back),requests.length()>0));
        gap(footer,6);
        flex(footer,enabled(button("下一击",()->advance(obj("until","hit"))),!finished()));
        gap(footer,6);
        flex(footer,enabled(primary(enemyStops?"敌人行动":"下一动作",
                ()->advance(obj("until",enemyStops?"enemy":"cast"))),!finished()));
        Elements.team(body,lab,a(source,"team"));
        sheet.scroll.scrollTo(0,0);
    }

    private void showFeedback(LinearLayout body) {
        JSONArray markers=a(last,"markers"),receipts=a(last,"receipts");
        for(int i=markers.length()-1;i>=0;i--){
            JSONObject m=at(markers,i);
            String kind=m.optString("kind");
            if("blocked".equals(kind)||"interrupted".equals(kind)||"pause".equals(kind)){
                body.addView(warn("F"+m.optInt("frame")+" · "+m.optString("text")));
                break;
            }
            if("resume".equals(kind)||"stop".equals(kind))break;
        }
        if(requests.length()==0)return;
        JSONObject delta=o(at(requests,requests.length()-1),"append");
        JSONObject appended=at(a(delta,"steps"),0);
        for(int i=receipts.length()-1;i>=0;i--){
            JSONObject r=at(receipts,i);
            if(!"rejected".equals(r.optString("status"))||!r.optString("reason").contains("无法战斗"))continue;
            if(!r.optString("id").equals(appended.optString("sid"))){
                int slot=r.optInt("who");
                String action=lab.actionName(actor(slot),r.optString("key"));
                body.addView(warn("F"+r.optInt("frame")+" · "+name(slot)+" · "+action+"\n"+r.optString("reason")));
            }
            break;
        }
        if(a(delta,"steps").length()>0){
            JSONObject step=appended;
            if("attack".equals(step.optString("key")))return;
            for(int i=receipts.length()-1;i>=0;i--){
                JSONObject r=at(receipts,i);
                if(!r.optString("id").equals(step.optString("sid")))continue;
                String status=r.optString("status");
                boolean done="executed".equals(status)||"noop".equals(status);
                String action=lab.actionName(actor(step.optInt("who")),step.optString("key"));
                String text="F"+r.optInt("frame")+" · "+action+" · "+
                        (done?"已执行":str(r,"reason","等待执行"));
                body.addView(done?note(text):warn(text));
                return;
            }
            body.addView(note("本段还未轮到新增动作，可再前进一个停点。"));
        }
    }

    private void options() {
        Form f=new Form("选择停点",obj("until","frames","frames",60,"next","attack"));
        f.select("until","推进至",choices("frames","指定帧数","cast","执行动作","event","场上事件",
                "ready","动作可用","hit","我方命中"));
        f.integer("frames","最多前进帧数",1,36000);
        f.select("next","等待可用动作",choices("attack","普通攻击","skill","元素战技","burst","元素爆发",
                "charge","重击","dash","冲刺","jump","跳跃"));
        f.hint("每秒 60 帧。输入被拒绝、过期或丢失目标时可能提前暂停。");
        f.save("前进",request->{
            if (!"ready".equals(request.optString("until"))) request.remove("next");
            advance(request);
        });
    }

    private void enable() {
        boolean existed=source.optJSONObject("interactive")!=null;
        confirm("开启交互副本",existed ? "重新启用原有交互轨道并回到第 0 帧。写回前不改变原方案。":
                "将现有动作放到交互轨道，从第 0 帧重新试演。写回前不改变原方案。","开启",()->{
            JSONObject next=cloneObj(source);
            JSONObject track=o(next,"interactive");
            put(track,"version",1);
            put(track,"enabled",true);
            if(!existed){
                JSONArray steps=a(next,"steps");
                for(int i=0;i<steps.length();i++) {
                    JSONObject s=at(steps,i);
                    if(!Rotation.length(s.optString("key"))){put(track,"initial",s.optInt("who"));break;}
                }
            }
            put(next,"interactive",track);
            Rotation.ensureIds(next);
            submit(next,arr(),future::clear);
        });
    }

    private void direction(boolean move) {
        int time=Math.min(30,Math.max(1,(int)Math.floor(source.optDouble("duration")*60)-frame()));
        JSONObject values=move?obj("x",1,"y",0,"kind","move","speed",5,"mode","walk"):
                obj("angle",90,"turn",0,"kind","manual");
        put(values,"duration",time);
        Form f=new Form(move?"试走位":"试朝向",values);
        f.hint("从 F"+(frame()+1)+" 开始。点按或拖动方向盘，向上为正 Y、向右为正 X。也可填写数值。");
        Track.Pad pad=lab.rotation.track.new Pad(1,0);
        f.body.addView(pad,size(-1,dp(158)));
        EditText first=move?f.number("x","方向 X",-10000,10000,false):f.number("angle","朝向 °",-360000,360000,false);
        EditText second=move?f.number("y","方向 Y",-10000,10000,false):f.number("turn","转动角度 °",-36000,36000,false);
        pad.changed=()->{
            if(move){first.setText(num(pad.x));second.setText(num(pad.y));}
            else first.setText(num(Math.toDegrees(Math.atan2(pad.x,pad.y))));
        };
        if(move){
            f.select("mode","移动方式",choices("walk","步行","dash","冲刺"));
            f.number("speed","速度 · 米/秒",.01,30,false);
        }
        f.integer("duration","持续帧数",1,36000);
        f.save("试演这段输入",g->{
            if(move && Math.hypot(g.optDouble("x"),g.optDouble("y"))<1e-9)
                throw new IllegalArgumentException("请选择非零方向。");
            put(g,"at",frame()+1);
            put(g,"id",Rotation.uid());
            advance(obj("frames",g.optInt("duration"),"append",obj(move?"moves":"aims",arr(g))));
        });
    }

    private void tapNormal(){
        int steps=a(source,"steps").length();
        for(int i=0;i<requests.length();i++)steps+=a(o(at(requests,i),"append"),"steps").length();
        if(steps>=300)
            throw new IllegalArgumentException("方案已达 300 步，无法再添加动作。");
        JSONObject step=obj("who",a(last,"row").optInt(0),"key","attack","times",1,"params","",
                "zone",2,"sid",Rotation.uid(),"at",frame()+1,"buffer",-1);
        advance(obj("frames",1,"append",obj("steps",arr(step),"before","")));
    }
    private void actionTrial() {
        int who=a(last,"row").optInt(0);
        JSONObject current=withInputs(source,requests);
        JSONArray planned=a(current,"steps");
        if(planned.length()>=300)throw new IllegalArgumentException("方案已达 300 步，无法再添加动作。");
        List<Choice> slots=choices("","追加到收尾");
        for(int i=0;i<planned.length();i++){
            JSONObject step=at(planned,i);
            if(Rotation.zone(step)==1 && current.optInt("cycles")>1)continue;
            int slot=step.optInt("who");
            slots.add(new Choice(step.optString("sid"),"插到第 "+(i+1)+" 步前",
                    name(slot)+" · "+lab.actionName(actor(slot),step.optString("key"))).colored(name(slot),lab.actorElement(actor(slot))));
        }
        Form f=new Form("试动作",obj("who",who,"key","skill","params","","at",frame()+1,"buffer",-1,
                "before","","frames",60,"length",30));
        f.hint("从队列中的指定位置提交一次。已有动作优先执行。若插入点已过，请先退回更早的停点。");
        List<Choice> actions=lab.rotation.actions(who);
        List<Choice> team=lab.memberChoices();
        for(int i=0;i<team.size();i++)if(defeated(a(last,"row"),i)){
            Choice c=team.get(i);
            team.set(i,new Choice(c.key,c.label+" · 无法战斗",c.desc));
        }
        if(defeated(a(last,"row"),who))f.hint("前台当前无法战斗。可以换一名队员试动作，或继续推进查看后续变化。");
        f.select("who","队员",team,v->{
            actions.clear();actions.addAll(lab.rotation.actions(Integer.parseInt(v)));f.refresh();
        });
        f.select("key","动作",actions);
        f.select("before","插入位置",slots);
        f.integer("at","请求帧",frame()+1,36000);
        f.integer("buffer","输入缓冲帧数",-1,36000);
        f.hint("缓冲填 −1 时持续等待。循环超过一次时，可插到起手、收尾或队尾。");
        f.integer("length","等待或回位帧数",1,36000);
        f.text("params","动作参数（选填）",399,false);
        f.integer("frames","本次前进帧数",1,36000);
        f.save("试演这个动作",data->{
            JSONObject step=cloneObj(data);
            String key=step.optString("key"),before=step.optString("before");
            if(!step.optString("params").matches("(?:[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+(?:,[a-zA-Z_][a-zA-Z0-9_%]*=-?[0-9]+)*)?"))
                throw new IllegalArgumentException("参数请用 hold=1 这样的整数格式。");
            if(Rotation.length(key) && !step.optString("params").isEmpty())
                throw new IllegalArgumentException("等待与回位只需填写帧数。");
            put(step,"who",step.optInt("who"));
            put(step,"sid",Rotation.uid());
            put(step,"zone",before.isEmpty()?2:Rotation.zone(at(planned,anchor(planned,before))));
            put(step,"times",Rotation.length(key)?step.optInt("length"):1);
            step.remove("before");step.remove("length");step.remove("frames");
            advance(obj("frames",data.optInt("frames"),"append",obj("steps",arr(step),"before",before)));
        });
    }
    private static int anchor(JSONArray planned,String before) {
        if(before.isEmpty())return planned.length();
        for(int i=0;i<planned.length();i++)if(before.equals(at(planned,i).optString("sid")))return i;
        throw new IllegalArgumentException("找不到试演的动作插入点，请重新开始。");
    }

    static int changeCount(JSONArray history) {
        int count=0;
        for(int i=0;i<history.length();i++){
            JSONObject delta=o(at(history,i),"append");
            count+=a(delta,"moves").length()+a(delta,"aims").length()+a(delta,"steps").length();
        }
        return count;
    }
    static JSONObject withInputs(JSONObject base,JSONArray history) {
        JSONObject next=cloneObj(base);
        Rotation.ensureIds(next);
        JSONObject track=o(next,"interactive");
        for(int i=0;i<history.length();i++){
            JSONObject delta=o(at(history,i),"append");
            JSONArray additions=a(delta,"steps");
            if(additions.length()>0)
                Rotation.insert(next,anchor(a(next,"steps"),delta.optString("before")),additions);
        }
        for(String key:new String[]{"moves","aims"}){
            JSONArray list=a(track,key);
            for(int i=0;i<history.length();i++){
                JSONArray additions=a(o(at(history,i),"append"),key);
                for(int j=0;j<additions.length();j++)list.put(cloneObj(at(additions,j)));
            }
            if(list.length()>0)put(track,key,list);
        }
        put(next,"interactive",track);
        return next;
    }
    private void apply() {
        if (!original.equals(plan().toString())) throw new IllegalArgumentException("方案已改变，请先关闭此次试演。");
        confirm("保留试演输入","将使用交互轨道和固定种子 "+source.optLong("fixedSeed")+
                "，加入 "+changeCount(requests)+" 条新输入。可在主界面撤销。","校验并写回",()->
                lab.checked(withInputs(source,requests),()->{sheet.close();toast("已保留试演输入");}));
    }
    private static String point(JSONObject p,String x,String y) {
        return "("+num(p.optDouble(x,0))+", "+num(p.optDouble(y,0))+") 米";
    }
    private String when(int event) {
        int dt=event-frame();
        return "F"+event+(dt==0?" · 当前帧":" · "+Math.abs(dt)+(dt>0?" 帧后":" 帧前"));
    }
    private void bossDetails(){
        BossReport.mechanics(this,frame(),row(a(last,"row"),7),a(last,"auras"));
    }
    private void inspectTrack(JSONObject track) {
        JSONObject pose=FieldPlot.atFrame(track,frame());
        if(pose==null){toast("当前停点没有这个对象。");return;}
        Sheet s=new Sheet(FieldPlot.kindName(track)+" · F"+frame());
        LinearLayout p=s.body;
        JSONObject intent=o(pose,"intent"),area=o(pose,"area");
        String kind=track.optString("kind");
        JSONArray state=a(last,"row");
        if(!track.optString("name").isEmpty())add(p,title(track.optString("name")));
        pair(p,"当前位置",point(pose,"x","y"));
        FieldGeometry.pose(this,p,pose);
        if("player".equals(kind)){
            int who=state.optInt(0);
            JSONArray values=row(row(state,6),who);
            pair(p,"当前前台",name(who));
            Elements.tone(p.getChildAt(p.getChildCount()-1),name(who),lab.actorElement(actor(who)));
            if(defeated(state,who))pair(p,"状态","无法战斗");
            pair(p,"当前生命",num(values.optDouble(0)));
            pair(p,"元素能量",num(values.optDouble(2)));
            pair(p,"剩余体力",num(state.optDouble(1)));
        }
        if(intent.length()>0){
            divider(p);
            pair(p,"当前行动",intent.optString("move")+" · "+intent.optString("state"));
            if(!str(intent,"focus","").isEmpty())pair(p,"当前瞄准",intent.optString("focus"));
            if(!str(intent,"reason","").isEmpty())pair(p,"选招原因",intent.optString("reason"));
            if(intent.has("part"))pair(p,"段数","第 "+intent.optInt("part")+" 段");
            if(intent.has("start"))pair(p,"起手",when(intent.optInt("start")));
            if(intent.has("lock"))pair(p,"锁定",when(intent.optInt("lock")));
            if(intent.has("strike"))pair(p,"判定开始",when(intent.optInt("strike")));
            if(intent.has("end"))pair(p,"判定结束",when(intent.optInt("end")));
        }
        FieldGeometry.area(this,p,area,intent.optDouble("inner",0));
        JSONArray targets=row(state,7);
        int slot=track.optInt("slot",targets.length()==1?1:0)-1;
        if("enemy".equals(kind)&&slot>=0){
            JSONArray target=BossReadout.find(targets,track),metrics=row(target,19);
            divider(p);
            if(BossReadout.special(target))p.addView(note(BossReadout.details(target)));
            else{
                if(!target.isNull(2))pair(p,"目标生命",num(target.optDouble(2)));
                if(!str(target,4).isEmpty())pair(p,"阶段",str(target,4));
            }
            String aura=str(a(last,"auras"),slot);
            if(!aura.isEmpty())pair(p,"元素附着",aura);
            if(metrics.length()>0){
                add(p,title("敌人行动"),note("生命损失与护盾吸收统计我方受到的伤害，包含持续区域。"));
                for(int k=0;k<Math.min(metrics.length(),FrameBrowser.ACTION_METRICS.length);k++){
                    String unit=k<=2||k==11||k==12?" 米":k>=8&&k<=10?" 帧":"";
                    pair(p,FrameBrowser.ACTION_METRICS[k],k>=3&&k<=6?(metrics.optInt(k)>0?"是":"否"):num(metrics.optDouble(k))+unit);
                }
            }
        }
        add(p,soft("查看原始数据",()->details(FieldPlot.kindName(track),pretty(track))));
        s.show();
    }
    private static String reaction(JSONObject entry){
        JSONObject c=o(entry,"contact");
        if(!c.has("name"))return "";
        return " · "+c.optString("name")+(c.has("amplify")?" × "+num(c.optDouble("amplify")):"");
    }
    // A field's final strike and its expiry can share a frame. Keep the
    // received damage visible in the summary, and both events in the log.
    static JSONObject highlight(JSONArray actions){
        JSONObject best=at(actions,actions.length()-1);
        int rank=-1;
        for(int i=actions.length()-1;i>=0;i--){
            JSONObject event=at(actions,i);
            if(event.optInt("frame")!=best.optInt("frame"))break;
            int priority=o(event,"contact").has("name")?4:event.optDouble("damage",0)>0?3:
                    bleed(event)||event.has("debtAfter")?2:event.has("contact")?1:0;
            if(priority>rank){rank=priority;best=event;}
        }
        return best;
    }
    static String focus(JSONObject event){
        String target=str(event,"focus","");
        return target.isEmpty()?"":" · 瞄准 "+target;
    }
    static boolean bleed(JSONObject event){return "生命流失".equals(event.optString("state"));}
    String debt(JSONObject entry,boolean summary){
        String label="";
        if(entry.has("hitPower")&&!bleed(entry)&&!entry.optBoolean("field"))
            label="\n第 "+entry.optInt("part",1)+" 段倍率 ×"+PartPowers.multiplier(entry.optDouble("hitPower"));
        if(entry.has("debtBefore")||entry.has("debtAfter")){
            String target=summary&&!bleed(entry)?name(entry.optInt("actor",-1))+" ":"";
            label+="\n"+target+"生命之契 "+num(entry.optDouble("debtBefore",0))+" → "+num(entry.optDouble("debtAfter",0));
        }
        if(entry.optDouble("debtMultiplier",0)>0)label+=" · 有契时倍率 ×"+num(entry.optDouble("debtMultiplier"));
        return label;
    }
    String received(JSONObject entry){
        if(bleed(entry))return "生命流失 · "+name(entry.optInt("actor",-1))+" · 扣血 "+
                num(entry.optDouble("lost",0))+debt(entry,false)+"\n持续流失不计作新的命中";
        JSONObject c=o(entry,"contact");
        String hint=entry.optString("state")+focus(entry)+(entry.has("why")?" · "+entry.optString("why"):"")+
                reaction(entry)+" · "+name(entry.optInt("actor"))+debt(entry,false)+"\n瞄准 "+point(entry,"aimX","aimY");
        if(entry.optDouble("lost",0)>0||entry.optDouble("absorbed",0)>0)
            hint+="\n扣血 "+num(entry.optDouble("lost",0))+" · 护盾吸收 "+num(entry.optDouble("absorbed",0));
        if(c.optInt("cooldown")>0)hint+="\n同招附着间隔还剩 "+c.optInt("cooldown")+" 帧";
        if(c.optDouble("units",0)>0)hint+="\n入射"+lab.element(entry.optString("element"))+" "+num(c.optDouble("units"))+" U"+
                (c.has("applied")?" · 附着后 "+num(c.optDouble("applied"))+" U":"");
        if(c.has("prior"))hint+="\n原有"+lab.element(c.optString("prior"))+" "+num(c.optDouble("before",0))+
                " → "+num(c.optDouble("after",0))+" U";
        if(c.has("extra"))hint+="\n其中剧变伤害 "+num(c.optDouble("extra"))+
                "，护盾吸收 "+num(c.optDouble("extraShield",0))+"，扣血 "+num(c.optDouble("extraLost",0));
        if(c.optInt("frozen")>0)hint+="\n冻结限制行动 "+c.optInt("frozen")+" 帧";
        return hint;
    }
    private void combatEvents(int start){
        JSONArray hits=a(last,"hits"),enemies=a(last,"enemyActions"),heals=a(last,"heals");
        int total=hits.length()+enemies.length()+heals.length();
        Sheet s=new Sheet("本段记录 · "+total+" 条");
        if(total==0)add(s.body,note("本次推进没有命中、治疗或敌人行动。"));
        int i=0,j=0,k=0;
        int limit=Math.min(start+40,total);
        for(int n=0;n<limit;n++){
            JSONObject entry=at(enemies,j),heal=at(heals,k);
            JSONArray h=row(hits,i);
            int foeFrame=entry.optInt("frame",Integer.MAX_VALUE);
            int healFrame=heal.optInt("frame",Integer.MAX_VALUE);
            boolean ours=i<hits.length()&&h.optInt(0)<=Math.min(foeFrame,healFrame);
            boolean healed=!ours&&k<heals.length()&&healFrame<=foeFrame;
            if(ours)i++;else if(healed)k++;else j++;
            if(n<start)continue;
            if(ours){
                String text="F"+h.optInt(0)+" · "+name(h.optInt(1))+" · "+str(h,2);
                String hint="目标 "+h.optInt(5)+" · "+str(h,3)+LiveFeedback.hitLabel(h)+(h.optBoolean(4)?" · 暴击":"");
                double display=LiveFeedback.displayed(h);
                if(display!=h.optDouble(6,0))hint+="\n计入总伤 "+num(h.optDouble(6,0));
                String amount=LiveFeedback.quantity(display);
                LinearLayout hit=item(text,hint,amount,null);
                Elements.amount(hit,amount,lab.actorElement(at(a(source,"team"),h.optInt(1,-1))));
                s.body.addView(hit);
            }else if(healed){
                String text="F"+healFrame+" · "+name(heal.optInt("actor"));
                add(s.body,item(text,"实际治疗","+"+LiveFeedback.quantity(heal.optDouble("amount",0)),null));
            }else{
                String text="F"+entry.optInt("frame")+" · 敌人 "+entry.optInt("slot")+" · "+entry.optString("name");
                add(s.body,item(text,received(entry),"",null));
            }
            Elements.team(s.body.getChildAt(s.body.getChildCount()-1),lab,a(source,"team"));
            divider(s.body);
        }
        if(start>0)flex(s.footer,button("上一页",()->{s.close();combatEvents(start-40);}));
        if(limit<total)flex(s.footer,button("下一页",()->{s.close();combatEvents(limit);}));
        add(s.body,soft("查看原始记录",()->details("本段记录",pretty(obj("命中",hits,"治疗",heals,"敌人行动",enemies)))));
        s.show();
    }
    private void inspect() {
        Sheet s=new Sheet("当前停点 · F"+frame());
        JSONObject ready=o(last,"ready");
        JSONArray data=a(last,"row");
        boolean down=defeated(data,data.optInt(0));
        LiveFeedbackHud.Unit unit=new LiveFeedbackHud.Unit(row(row(data,6),data.optInt(0)),source.optBoolean("ignore"));
        String names=unavailable(data);
        if(!names.isEmpty()){s.body.addView(warn(names));Elements.team(s.body,lab,a(source,"team"));}
        if(LiveNormal.member(row(data,6),data.optInt(0))!=null||normalInputs.latest()!=null)
            s.option("普攻记录","本次出手、命中、收招与连段变化",()->
                    new LiveNormalHud(lab,source).details(row(data,6),data.optInt(0),frame(),o(ready,"attack"),normalInputs,finished()));
        for(String action:new String[]{"attack","skill","burst","charge","dash","jump"}){
            JSONObject info=o(ready,action);
            if(info.length()==0)continue;
            boolean skill="skill".equals(action);
            String block=skill||"burst".equals(action)?unit.status(skill,true,info):LiveFeedbackHud.lock(info);
            String name=skill&&!"战技".equals(unit.skill)?unit.skill:lab.actionName(actor(data.optInt(0)),action);
            pair(s.body,name,down?"无法战斗":block.isEmpty()?"当前可用":block);
        }
        int heals=a(last,"heals").length();
        s.option(heals>0?"本段命中、治疗与敌人行动":"本段命中与敌人行动","我方 "+a(last,"hits").length()+" 次，敌方 "+a(last,"enemyActions").length()+" 条"+
                (heals>0?"，治疗 "+heals+" 次":""),
                ()->combatEvents(0));
        JSONArray decisions=choices.rows();
        if(decisions.length()>0)s.option("敌人选招 · 至 F"+frame(),EnemyChoices.overview(decisions),
                ()->new EnemyChoices(lab,decisions,source,"",null,null).show());
        s.option("输入回执与标记","本段最近的动作与标记各 150 条",()->{
            StringBuilder lines=new StringBuilder();
            for(int i=0;i<events.length();i++){
                JSONArray e=row(events,i);
                lines.append('F').append(e.optInt(0)).append(" · ").append(e.optString(2))
                        .append(" · ").append(e.optString(3)).append('\n').append(e.optString(4)).append("\n\n");
            }
            details("输入记录",lines.length()==0?"本段没有输入记录。":lines.toString());
        });
        s.option("试演输入","已接受的 "+requests.length()+" 次推进",()->details("试演输入",pretty(requests)));
        s.show();
    }
}
