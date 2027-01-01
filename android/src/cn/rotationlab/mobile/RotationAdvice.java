package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.TreeMap;
import static cn.rotationlab.mobile.J.*;

/** A bounded comparison against the exact plan that was on screen when this sheet opened. */
final class RotationAdvice extends Panel {
    private final JSONObject source;
    private final JSONArray actions;
    private final Sheet sheet;
    private int damageStep,timingStep;
    private boolean timing,paired;
    private JSONObject damage=obj("samples",2,"budget",4);
    private JSONObject pairs=obj("samples",3,"budget",6,"stable",true);
    private JSONObject scan=obj("radius",2,"shiftMode","both","pacing","auto","repeat",1,"cycle",1);

    RotationAdvice(Lab lab){this(lab,0);}
    RotationAdvice(Lab lab,int selected){
        super(lab);
        source=cloneObj(plan());
        actions=a(source,"steps");
        sheet=new Sheet("分析当前排轴");
        if(selected>0&&adjustable(selected))damageStep=selected;
        if(selected>0&&movable(selected))timingStep=selected;
        if(timingStep==0)for(int i=2;i<=actions.length();i++)if(movable(i)){timingStep=i;break;}
        if(timingStep==0&&actions.length()>0&&movable(1))timingStep=1;
        timing=(selected>0&&movable(selected)&&!"attack".equals(key(selected)))||!hasDamage();
    }
    private JSONObject action(int step){return at(actions,step-1);}
    private String key(int step){return action(step).optString("key");}
    private boolean adjustable(int step){return "attack".equals(key(step))||"wait".equals(key(step));}
    private boolean movable(int step){return !Rotation.length(key(step))&&!key(step).isEmpty();}
    private boolean hasDamage(){
        for(int i=1;i<=actions.length();i++)if(adjustable(i))return true;
        return false;
    }
    private String titleOf(int step){
        if(step==0)return "自动筛选等待与普攻";
        JSONObject s=action(step),actor=at(a(source,"team"),s.optInt("who"));
        return "第 "+step+" 步 · "+lab.name(actor)+" · "+lab.actionName(actor,key(step));
    }
    private String scopeOf(int step){
        if(step==0)return "分别改变一行，循环区每轮一起调整";
        JSONObject s=action(step);
        int zone=s.optInt("zone",1);
        return Lab.ZONES[Math.min(2,Math.max(0,zone))]+"区 · "+s.optInt("times",1)+
                (Rotation.length(key(step))?" 帧":" 次");
    }

    void show(){
        if(!source.optBoolean("custom")&&lab.track()){
            new WalkAdvice(lab,source,sheet).show();
            return;
        }
        if(source.optBoolean("custom")||actions.length()==0){
            sheet.body.addView(note(source.optBoolean("custom")?"自定义脚本没有可逐行对照的动作，请用动作编辑器打开结构化排轴。":
                    "先在排轴页添加动作，再比较伤害和接招。"));
            if(source.optBoolean("custom"))sheet.submit("逐步试演",()->new LiveTrial(lab).show());
            sheet.show();
            return;
        }
        configure();
        sheet.show();
    }
    private void clear(){
        sheet.body.removeAllViews();
        sheet.footer.removeAllViews();
        sheet.scroll.scrollTo(0,0);
    }
    private void configure(){
        clear();
        sheet.heading.setText("分析当前排轴");
        LinearLayout box=sheet.body;
        add(box,rowButtons(tab("DPS 对照",!timing&&!paired,()->{timing=false;paired=false;configure();}),
                tab("组合试排",paired,()->{timing=false;paired=true;configure();}),
                tab("按键容错",timing,()->{timing=true;paired=false;configure();})),space(8));
        long seed=source.isNull("fixedSeed")?74581:source.optLong("fixedSeed");
        add(box,teamLabel(label(source.optString("title","当前排轴")+" · "+source.optInt("duration")+" 秒",15,INK,true),source),
                note("种子 "+seed+" · "+actions.length()+" 步 · "+source.optInt("cycles",1)+" 轮"+
                        (source.optBoolean("ignore")?" · 忽略爆发能量限制":" · 检查爆发能量")));
        if(timing&&timingStep==0||!timing&&!hasDamage()){
            box.addView(note(timing?"没有独立按键可试。等待与回位没有单独按键。":"当前排轴没有普攻或等待，可切到按键容错。"));
            return;
        }
        int step=timing?timingStep:damageStep;
        if(paired){
            int count=0;
            for(int i=1;i<=actions.length();i++)if(adjustable(i))count++;
            if(count<2){
                box.addView(note("至少需要两行等待或普攻。可以先在 DPS 对照中试改一行。"));
                return;
            }
            box.addView(item("自动筛选 "+count+" 行等待与普攻","同一组种子分别复算两处单改和两处一起改。",null,null));
        }else box.addView(item(titleOf(step),scopeOf(step),"选步骤",this::selectStep));
        if(timing){
            int radius=scan.optInt("radius");
            String mode=scan.optString("shiftMode");
            box.addView(item("前后各 "+radius+" 帧 · "+("both".equals(mode)?"单键和整段":mode(mode)),
                    "第 "+scan.optInt("cycle")+" 轮 · 第 "+scan.optInt("repeat")+" 次 · "+pacing(scan.optString("pacing")),
                    "设置",this::settings));
            box.addView(note("逐帧试按，单键保持后续时刻，整段同步移动后续按键。首键负责定位。只检查无预输入回放，不向设备发送按键。"));
        }else if(paired){
            box.addView(item(pairs.optInt("samples")+" 组种子 · 最多 "+pairs.optInt("budget")+" 个候选",
                    (pairs.optBoolean("stable")?"最差组优先":"均值优先")+(pairs.optBoolean("third")?" · 保留第三枪":""),"设置",this::settings));
            box.addView(note("候选上限包含单项。两处一起改可能影响命中和接招，请看组合实测及每组差额。"));
        }else{
            box.addView(item(damage.optInt("samples")+" 组种子 · 最多 "+damage.optInt("budget")+" 个候选",
                    damage.optBoolean("third")?"检查第三枪是否保留":"每组用相同种子比较原轴和候选","设置",this::settings));
            box.addView(note("只复算副本。比较输出、爆发次数和时限截断，击破目标时优先看击破帧。各行变化不可相加。"));
        }
        sheet.pending(timing?"逐帧试按":paired?"开始组合试排":"开始对照",this::runAnalysis);
    }

    private void selectStep(){
        List<Choice> list=new ArrayList<>();
        if(!timing)list.add(new Choice("0",titleOf(0),scopeOf(0)));
        for(int i=1;i<=actions.length();i++){
            if(timing?!movable(i):!adjustable(i))continue;
            list.add(teamChoice(new Choice(""+i,titleOf(i),scopeOf(i)),source));
        }
        pick("选择分析步骤",list,""+(timing?timingStep:damageStep),key->{
            int step=Integer.parseInt(key);
            if(timing){
                timingStep=step;
                put(scan,"cycle",1);put(scan,"repeat",1);
            }else damageStep=step;
            configure();
        });
    }
    private void settings(){
        Form f=new Form(timing?"按键容错设置":paired?"组合试排设置":"DPS 对照设置",timing?scan:paired?pairs:damage);
        if(timing){
            f.integer("radius","前后各试几帧",1,10);
            f.select("shiftMode","偏移方式",choices("both","单键和整段","single","只移单键","tail","移动整段"));
            f.select("pacing","起手时序",choices("auto","自动","original","原时序","short","轻留量","relaxed","宽留量"));
            int repeat=action(timingStep).optInt("times",1),cycles=source.optInt("cycles",1);
            if(repeat>1)f.integer("repeat","本步第几次",1,repeat);
            if(cycles>1&&action(timingStep).optInt("zone",1)==1)f.integer("cycle","指定循环轮次",1,cycles);
            f.hint("自动优先采用可匹配的实测起手，其余沿用原时序。最多逐帧检查 40 个偏移。");
        }else{
            f.integer("samples","复测种子组数",1,3);
            f.integer("budget","候选上限",paired?3:1,12);
            if(paired)f.check("stable","优先比较最差组",true);
            f.check("third","保留女皇第三枪命中",false);
            f.hint("种子越多耗时越长。只有本次原轴命中记录中有女皇第三枪时，才能核对这项要求。");
        }
        f.save("确认设置",next->{if(timing)scan=next;else if(paired)pairs=next;else damage=next;configure();});
    }

    JSONObject settingsForRun(){
        if(paired){
            String goal="组合试排"+(pairs.optBoolean("stable")?"，稳定优先":"")+(pairs.optBoolean("third")?"，保留第三枪":"");
            return obj("goal",goal,"focus","damage","samples",pairs.optInt("samples"),"budget",pairs.optInt("budget"));
        }
        if(!timing){
            JSONObject out=obj("goal",damage.optBoolean("third")?"DPS 对照，保留第三枪":"DPS 对照",
                    "focus","damage","samples",damage.optInt("samples"),"budget",damage.optInt("budget"));
            if(damageStep>0)put(out,"step",damageStep);
            return out;
        }
        JSONArray offsets=arr();
        for(int n=1;n<=scan.optInt("radius");n++)offsets.put(-n).put(n);
        String mode=scan.optString("shiftMode");
        return obj("goal","逐帧容错","focus","timing","step",timingStep,
                "budget",offsets.length()*("both".equals(mode)?2:1),"offsets",offsets,"shiftMode",mode,
                "pacing",scan.optString("pacing"),"repeat",scan.optInt("repeat"),"cycle",scan.optInt("cycle"));
    }
    private void runAnalysis(){
        JSONObject query=obj("cmd","rotation-advice","plan",source,"settings",settingsForRun());
        lab.request(query,"复算当前排轴…",value->{
            if(sheet.dialog.isShowing())result((JSONObject)value);
        });
    }
    private static String signed(double n){return (n>0?"+":"")+num(n);}
    private static String mode(String key){return "single".equals(key)?"单键":"整段";}
    private static String pacing(String key){
        switch(key){
            case "measured":return "实测起手";
            case "original":return "原时序";
            case "short":return "轻留量";
            case "relaxed":return "宽留量";
            default:return "自动时序";
        }
    }

    private void result(JSONObject report){
        JSONObject summary=o(report,"summary"),base=o(summary,"baseline"),compare=o(summary,"comparison");
        JSONArray rows=a(report,"rows"),notes=a(summary,"notes");
        if(!summary.optBoolean("previewOnly")||!summary.optString("focus").equals(timing?"timing":"damage")||
                base.length()==0||summary.optInt("rows",-1)!=rows.length())
            throw new IllegalArgumentException("本次分析没有返回完整结果，请重试。");
        clear();
        LinearLayout box=sheet.body;
        sheet.heading.setText(timing?"按键容错":paired?"组合试排":"DPS 对照");
        add(box,label(summary.optString("advice"),15,INK,true),space(6),
                note(source.optString("title","当前排轴")+" · "+summary.optInt("duration")+" 秒 · "+
                        (compare.length()>0?a(compare,"seeds").length()+" 组种子均值":"种子 "+summary.optLong("seed"))));
        pair(box,"原轴 DPS / 总伤",num(compare.optDouble("baseDps",base.optDouble("dps")))+" / "+
                num(compare.optDouble("baseDamage",base.optDouble("damage"))));
        if(timing)timingRows(box,o(summary,"timing"),rows);
        else{
            if(compare.length()>0)pair(box,"比较依据",compare.optString("ranking")+" · "+rows.length()+" 个候选");
            JSONObject search=o(compare,"search");
            if(paired&&search.length()>0)pair(box,"已复算","单项 "+search.optInt("singles")+" 个 · 组合 "+search.optInt("pairs")+" 个");
            for(int i=0;i<rows.length();i++){
                JSONObject r=at(rows,i);
                divider(box);
                String prefix=r.has("changes")?"组合 · ":"第 "+r.optInt("step")+" 步 · ";
                box.addView(item(prefix+r.optString("action"),
                        r.optString("detail"),r.optString("status"),()->candidate(r,compare,base)));
            }
        }
        if(notes.length()>0){
            gap(box,10);
            box.addView(title("复算说明"));
            for(int i=0;i<notes.length();i++)box.addView(note(notes.optString(i)));
        }
        flex(sheet.footer,button("调整条件",this::configure));
        sheet.pending("同条件复算",this::runAnalysis);
    }

    private void candidate(JSONObject r,JSONObject report,JSONObject base){
        boolean combined=r.has("changes");
        Sheet detail=new Sheet((combined?"两步组合":"第 "+r.optInt("step")+" 步")+" · "+r.optString("status"));
        LinearLayout body=detail.body;
        add(body,title(r.optString("action")),note(r.optString("detail")));
        if(!r.has("dps")){detail.show();return;}
        pair(body,"候选 DPS / 总伤",num(r.optDouble("dps"))+" / "+num(r.optDouble("damage")));
        JSONArray seeds=a(report,"seeds"),deltas=a(r,"deltas");
        pair(body,"提升组数",r.optInt("wins")+" / "+seeds.length()+" · "+report.optString("ranking"));
        for(int i=0;i<deltas.length();i++)pair(body,"种子 "+seeds.optLong(i),signed(deltas.optDouble(i))+" DPS");
        if(combined){
            JSONObject interaction=o(r,"interaction");
            JSONArray controls=a(interaction,"singleDeltas"),steps=a(r,"changes"),extra=a(interaction,"perSeed");
            body.addView(title("两步一起改的影响"));
            for(int i=0;i<controls.length();i++)pair(body,"只改第 "+at(steps,i).optInt("step")+" 步",signed(controls.optDouble(i))+" DPS");
            pair(body,"组合相对原轴",signed(r.optDouble("deltaDps"))+" DPS");
            pair(body,"比两项相加",signed(interaction.optDouble("deltaDps"))+" DPS");
            for(int i=0;i<extra.length();i++)pair(body,"种子 "+seeds.optLong(i)+" 额外差额",signed(extra.optDouble(i))+" DPS");
        }
        JSONObject first=o(r,"firstChange"),sample=o(r,"sample");
        if(first.length()>0){
            String step=first.isNull("step")?"":"第 "+first.optInt("step")+" 步 · ";
            pair(body,"首组首次变化",step+(first.isNull("before")?"无":"F"+first.optInt("before"))+
                    " → "+(first.isNull("after")?"无":"F"+first.optInt("after")));
        }
        pair(body,"首组命中数",base.optInt("hits")+" → "+sample.optInt("hits"));
        pair(body,"首组时限截断",base.optInt("truncated")+" → "+sample.optInt("truncated"));
        JSONObject sources=o(r,"sources");
        JSONArray top=a(sources,"top");
        if(top.length()>0){
            body.addView(title("主要来源变化"));
            for(int i=0;i<top.length();i++){
                JSONObject s=at(top,i);
                body.addView(item(s.optInt("slot")+" 号位 · "+s.optString("name"),
                        "平均命中 "+num(s.optDouble("beforeHits"))+" → "+num(s.optDouble("afterHits")),
                        signed(s.optDouble("deltaDps"))+" DPS",null));
            }
            if(sources.optInt("changed")>top.length())pair(body,"其余来源",signed(sources.optDouble("otherDps"))+" DPS");
        }
        JSONArray late=a(o(r,"cutoff"),"late");
        for(int i=0;i<late.length();i++){
            JSONObject h=at(late,i);
            body.addView(warn(h.optString("name")+" F"+h.optInt("before")+" → F"+h.optInt("after")+
                    "，超时 "+h.optInt("over")+" 帧。延长观察的伤害不计分。"));
        }
        if(!r.optBoolean("eligible"))body.addView(warn("这项改动未通过全部提升条件。请检查损失与波动。"));
        body.addView(note("另存副本"+(combined?"同时修改这两行":"只改本行")+"，保留当前排轴。沿用原方案的种子和模拟次数，单次结果可能不同于以上均值。"));
        detail.pending(combined?"另存组合副本":"另存候选副本",()->{
            JSONObject copy=candidateCopy(source,r);
            host.export(copy.optString("title","排轴")+(combined?"-组合试排":"-第"+r.optInt("step")+"步对照")+".json",pretty(copy));
        });
        detail.show();
    }
    static JSONObject candidateCopy(JSONObject source,JSONObject row){
        boolean combo=row.has("changes");
        JSONArray changes=combo?a(row,"changes"):arr(o(row,"change"));
        String error="候选与原方案的步骤不一致，请重新复算。";
        if(row.isNull("dps")||changes.length()!=(combo?2:1)||row.has("change")==combo||
                at(changes,0).optInt("step")!=row.optInt("step")||
                (combo&&at(changes,0).optInt("step")==at(changes,1).optInt("step")))
            throw new IllegalArgumentException(error);
        JSONObject copy=cloneObj(source);
        for(int i=0;i<changes.length();i++){
            JSONObject change=at(changes,i);
            int step=change.optInt("step"),to=change.optInt("to");
            String key=change.optString("key");
            JSONObject s=at(a(copy,"steps"),step-1);
            if(!key.equals(s.optString("key"))||change.optInt("from")!=s.optInt("times")||
                    change.optInt("slot")!=s.optInt("who")+1||to==s.optInt("times")||
                    to<1||to>("attack".equals(key)?50:"wait".equals(key)?36000:0))
                throw new IllegalArgumentException(error);
            put(s,"times",to);
        }
        return copy;
    }

    // Only adjacent, actually tested passes are joined. An untested frame, warning or
    // scheduling conflict breaks the interval, even if both neighbouring frames passed.
    static String passRanges(JSONArray rows,boolean baselineSafe){
        TreeMap<Integer,Boolean> points=new TreeMap<>();
        points.put(0,baselineSafe);
        for(int i=0;i<rows.length();i++){
            JSONObject r=at(rows,i);
            points.put(r.optInt("shift"),"通过".equals(r.optString("status")));
        }
        List<String> spans=new ArrayList<>();
        Integer start=null;
        int end=0;
        for(int n:points.keySet()){
            if(!points.get(n))continue;
            if(start!=null&&n>end+1){spans.add(span(start,end));start=null;}
            if(start==null)start=n;
            end=n;
        }
        if(start!=null)spans.add(span(start,end));
        return spans.isEmpty()?"没有无风险通过点":String.join("、",spans)+" 帧";
    }
    private static String span(int from,int to){
        return signed(from)+(to==from?"":" 至 "+signed(to));
    }
    private static JSONObject window(JSONArray windows,JSONObject key){
        for(int i=0;i<windows.length();i++){
            JSONObject value=at(windows,i);
            if(value.optInt("ordinal")==key.optInt("ordinal")&&value.optString("mode").equals(key.optString("mode")))return value;
        }
        return obj();
    }
    private static String ranges(JSONObject window){
        List<String> list=new ArrayList<>();
        JSONArray intervals=a(window,"spans");
        for(int i=0;i<intervals.length();i++){
            JSONObject s=at(intervals,i);
            list.add(span(s.optInt("min"),s.optInt("max")));
        }
        return list.isEmpty()?"未通过":String.join("、",list)+" 帧";
    }
    private static String edge(JSONObject edge){
        return signed(edge.optInt("shift"))+" 帧 · "+edge.optString("status","未测");
    }
    private void timingEvidence(LinearLayout body,JSONObject w){
        if(w.length()==0)return;
        JSONObject c=o(w,"contiguous"),base=o(w,"base"),prior=o(base,"previous"),current=o(base,"current");
        if(c.length()>0){
            int first=o(c,"earliest").optInt("frame"),last=o(c,"latest").optInt("frame");
            pair(body,"含原帧的连续区间",first==last?"仅 F"+first:"F"+first+" 至 F"+last);
            pair(body,"提前一帧",edge(o(c,"left")));
            pair(body,"再晚一帧",edge(o(c,"right")));
        }else body.addView(warn("原帧有风险，保留已试的通过点，不推断原帧附近的连续区间。"));
        if(prior.length()>0)pair(body,"前招末次命中",prior.isNull("lastHit")?"未观察到":"F"+prior.optInt("lastHit"));
        if(current.length()>0)pair(body,"本键按下 / 出手","F"+current.optInt("press")+" / "+(current.isNull("start")?"未出手":"F"+current.optInt("start")));
        if(!base.isNull("afterLastHit")){
            int gap=base.optInt("afterLastHit");
            pair(body,"相对前招末次命中",gap<0?"提前 "+(-gap)+" 帧":gap==0?"同帧":"晚 "+gap+" 帧");
        }
    }
    private void timingRows(LinearLayout box,JSONObject info,JSONArray rows){
        pair(box,"试按时序",pacing(info.optString("pacing"))+" · "+info.optInt("inputs")+" 键");
        pair(box,"原轴掉招 / 命中变化 / 风险",info.optInt("lost")+" / "+info.optInt("hitChanges")+" / "+info.optInt("risks"));
        LinkedHashMap<String,JSONArray> groups=new LinkedHashMap<>();
        for(int i=0;i<rows.length();i++){
            JSONObject r=at(rows,i);
            if(!"timing".equals(r.optString("kind"))){
                box.addView(item("第 "+r.optInt("step")+" 步 · F"+r.optInt("frame")+" · "+r.optString("action"),
                        r.optString("detail"),r.optString("status"),null));
                continue;
            }
            String k=r.optInt("ordinal")+"-"+r.optString("mode");
            groups.computeIfAbsent(k,ignored->arr()).put(r);
        }
        if(groups.isEmpty())return;
        boolean safe=info.optInt("risks")==0&&info.optInt("lost")==0&&info.optInt("changed")==0&&info.optInt("hitChanges")==0;
        pair(box,"分歧 / 冲突 / 风险",info.optInt("diverged")+" / "+info.optInt("conflicts")+" / "+info.optInt("warnings"));
        add(box,title("通过的偏移"),note("0 为原按键时刻。只合并连续通过的帧，未试、冲突和风险帧分开。点开查看首次分歧。"));
        for(JSONArray group:groups.values()){
            JSONObject first=at(group,0);
            JSONObject w=window(a(info,"windows"),first);
            String title=mode(first.optString("mode"))+" · "+(w.length()==0?passRanges(group,safe):ranges(w));
            String desc="第 "+first.optInt("step")+" 步 · F"+first.optInt("frame")+" · "+first.optString("action");
            box.addView(item(title,desc,"逐帧",()->{
                Sheet detail=new Sheet(mode(first.optString("mode"))+" · 逐帧试按");
                add(detail.body,label(desc,15,INK,true),note("原间隔 "+first.optInt("gap")+" 帧 · 第 "+
                        first.optInt("cycle")+" 轮 · 第 "+first.optInt("repeat")+" 次"));
                timingEvidence(detail.body,w);
                TreeMap<Integer,JSONObject> order=new TreeMap<>();
                for(int i=0;i<group.length();i++)order.put(at(group,i).optInt("shift"),at(group,i));
                for(JSONObject r:order.values()){
                    divider(detail.body);
                    detail.body.addView(item(signed(r.optInt("shift"))+" 帧 · "+r.optString("status"),
                            r.optString("detail"),null,null));
                }
                detail.show();
            }));
        }
    }
}
