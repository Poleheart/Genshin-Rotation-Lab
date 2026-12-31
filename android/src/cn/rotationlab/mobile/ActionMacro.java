package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import static cn.rotationlab.mobile.J.*;

/** Finite file export. The phone uses the exact same compiler as the desktop. */
final class ActionMacro extends Panel {
    private final JSONObject source;
    private final Sheet screen;
    private final JSONArray selected;
    private JSONObject options, tape, preview, trial;
    private String title="排轴练习";
    private boolean cached;

    ActionMacro(Lab lab,JSONArray selected){
        super(lab);
        this.selected=selected;
        source=cloneObj(plan());
        screen=new Sheet("导出按键宏");
        options=obj("scope",selected.length()==0?"all":"selected","selection",selected,"cycle",0,"speed",100,
                "tap",45,"charge",350,"hold",500,"aim",1000,"pre",0,"adjust",obj(),"nudge",obj(),"pacing","original","lanceDash",0,"firstAfterQ",0,"firstNormal",0,"secondSkill",0,"secondOther",0,"thirdNext",0,"skillGap",0,"burstGap",0,"swapGap",0);
    }
    void open(){
        if(source.optBoolean("custom")){alert("请使用动作编辑器","脚本无法逐行还原为动作按键。");return;}
        if(a(source,"steps").length()==0){toast("请先添加动作。");return;}
        JSONObject q=obj("cmd","macro-source","plan",source);
        JSONObject why=o(lab.report,"why");
        cached=!lab.stale()&&why.has("actions");
        if(cached){
            JSONArray switches=arr(),inputs=a(lab.report,"inputs");
            for(int i=0;i<inputs.length();i++)if("swap".equals(at(inputs,i).optString("status")))switches.put(at(inputs,i));
            JSONArray actions=arr();
            for(int i=0;i<a(why,"actions").length();i++){
                JSONObject entry=cloneObj(at(a(why,"actions"),i));
                String action=entry.optString("key");
                if("burst".equals(action)&&entry.optInt("start")>0){
                    for(int d=0;d<=1;d++){
                        JSONArray frame=row(a(lab.report,"frames"),entry.optInt("start")-d);
                        JSONArray meter=row(frame.optJSONArray(7),entry.optInt("actor"));
                        if(meter.length()>=4)put(entry,d==1?"powerBefore":"powerOnPress",arr(null,null,meter.opt(2),meter.opt(3)));
                    }
                }
                if(("skill".equals(action)||"burst".equals(action)||"attack".equals(action))&&!entry.isNull("start"))
                    put(entry,"motion",row(a(lab.report,"frames"),entry.optInt("start")).optString(1));
                actions.put(entry);
            }
            JSONArray events=a(why,"contacts"),marks=arr();
            for(int i=0;i<events.length();i++){
                JSONObject c=at(events,i);
                if(c.optInt("request")>0&&"damage".equals(c.optString("kind")))
                    marks.put(obj("request",c.optInt("request"),"actor",c.optInt("actor"),"kind","damage","frame",c.optInt("frame")));
            }
            put(q,"report",obj("initial",row(a(lab.report,"frames"),0).optInt(0),
                    "why",obj("contacts",marks,"actions",actions,"end",why.optInt("end"),"aligned",why.optBoolean("aligned")),"inputs",switches));
        }
        lab.request(q,cached?"读取本次实际施放…":"在副本上试算一次…",result->{
            tape=(JSONObject)result;
            refresh(options,title);
        });
    }
    private void refresh(JSONObject next,String nextTitle){
        lab.request(obj("cmd","macro","tape",tape,"options",next),"核对按键和延时…",response->{
            options=next;preview=(JSONObject)response;title=nextTitle;trial=null;
            render();
        });
    }
    private String pacingName(){
        switch(options.optString("pacing")){
            case "short":return "轻留量";
            case "relaxed":return "宽留量";
            case "measured":return "女皇 · 04 实测起手";
            default:return "按原时序";
        }
    }
    private boolean hasRoyal(){
        JSONArray rows=a(tape,"rows");
        for(int i=0;i<rows.length();i++){
            JSONObject s=at(rows,i);
            if(s.has("lance")||s.has("stage"))return true;
        }
        return false;
    }
    private String scope(){
        switch(options.optString("scope")){
            case "open":return "起手区";
            case "loop":return "循环区";
            case "end":return "收尾区";
            case "selected":return "已选 "+selected.length()+" 步";
            default:return "全部动作";
        }
    }
    private String shortName(JSONObject s){
        return "第 "+(s.optInt("index")+1)+" 步"+(s.optInt("cycle")>1?" · 第 "+s.optInt("cycle")+" 轮":"")+
                "　"+lab.name(at(a(source,"team"),s.optInt("actor")))+" · "+s.optString("label");
    }
    private static String times(JSONObject s){
        return "F"+s.optInt("frame")+"　"+s.optString("key")+"　"+s.optInt("down")+" – "+s.optInt("up")+" ms";
    }
    private void render(){
        LinearLayout box=screen.body;
        box.removeAllViews();
        JSONArray rows=a(preview,"strokes"),errors=a(preview,"errors"),warnings=a(preview,"warnings");
        int active=preview.optInt("initial");
        add(box,title(rows.length()+" 次按键　"+num(preview.optDouble("total")/1000)+" 秒"),
            note((cached?"当前回放":"单次试算")+"　·　起始前台 "+(active+1)+" "+lab.name(at(a(source,"team"),active))),
            item(scope()+"　·　"+options.optInt("speed")+"%　·　"+pacingName(),
                "补帧 "+preview.optInt("padded")+" 处　当帧充满 "+preview.optInt("edgeCount")+" 次"+
                (preview.optInt("beyond")>0?"　超时 "+preview.optInt("beyond")+" 键":""),"调整",this::setup),
            item("键位映射","战技、普攻、切人和鼠标键","调整",this::bindings));
        if(rows.length()>0){
            if(errors.length()==0)box.addView(rowButtons(soft("查看全部",this::sequence),button("无预输入试按",this::probe)));
            else box.addView(soft("查看全部",this::sequence));
            for(int i=0;i<rows.length();i++){
                JSONObject stroke=at(rows,i);
                if(!"verdict2".equals(stroke.optString("timingTrial")))continue;
                box.addView(item("第 "+(stroke.optInt("index")+1)+" 步 · 裁灭二段","第三枪之后，比较 23 与 31 帧命中","对照试算",()->compare(stroke,31)));
                break;
            }
            if(trial!=null)box.addView(item(trialText(),"只在按下帧尝试一次，未发送真实按键","查看",this::result));
            for(int i=0;i<Math.min(rows.length(),trial==null?3:2);i++){
                JSONObject s=at(rows,i);
                box.addView(item(shortName(s),times(s),"›",()->step(s)));
            }
        }
        for(int i=0;i<errors.length();i++)box.addView(warn(errors.optString(i)));
        if(warnings.length()>0)box.addView(item("有 "+warnings.length()+" 条提示",warnings.optString(0),"核对",()->review(null)));
        if(errors.length()==0){
            add(box,note("在电脑上用雷蛇 Synapse 4 的「宏 → 导入」打开 XML。CSV 仅供查阅。请核对目标软件的使用规则。"),
                rowButtons(button("时序表 CSV",()->review("timing")),primary("保存 XML",()->review("synapse4"))));
        }
        if(!screen.dialog.isShowing())screen.show();else screen.resize(false);
    }
    private void setup(){
        JSONObject initial=cloneObj(options);
        put(initial,"name",title);
        Form f=new Form("范围与时序",initial);
        f.text("name","宏名称",60,false);
        List<Choice> scopes=new ArrayList<>();
        scopes.add(new Choice("all","全部动作","按实际施放顺序"));
        if(selected.length()>0)scopes.add(new Choice("selected","所选 "+selected.length()+" 步","含关联的切人键"));
        scopes.add(new Choice("open","起手区",""));
        scopes.add(new Choice("loop","循环区",""));
        scopes.add(new Choice("end","收尾区",""));
        f.select("scope","动作范围",scopes);
        int cycles=tape.optInt("cycles",1);
        if(cycles>1)f.integer("cycle","指定轮次，0 全部",0,cycles);
        f.check("keepLead","保留轴首到首次按键的等待",false);
        android.widget.EditText pre=f.number("pre","开始前等待 ms",0,60000,true);
        android.widget.EditText tap=f.number("tap","点按 ms",1,2000,true);
        f.integer("speed","速度 %",25,200);
        List<Choice> modes=new ArrayList<>(java.util.Arrays.asList(
            new Choice("original","按原时序","不自动补帧，按实际施放时间"),
            new Choice("short","轻留量","切人后至少 15 帧，能量刚满的 Q 多留 1 帧"),
            new Choice("relaxed","宽留量","切人后至少 20 帧，技能后留 4 帧，女皇第三枪接闪避至少 24 帧")));
        if(tape.optBoolean("measured04"))modes.add(new Choice("measured","女皇 · 04 实测起手",
                "Q 后第三枪接闪避 24 帧，首次裁灭距 Q 至少 378 帧。三段接普攻至少 44、47、108 帧。后续循环待复核。"));
        boolean[] measured={"measured".equals(options.optString("pacing"))};
        f.select("pacing","衔接方案",modes,k->{
            boolean next="measured".equals(k);
            if(next==measured[0])return;
            if((next?"0":"300").equals(pre.getText().toString()))pre.setText(next?"300":"0");
            if((next?"45":"55").equals(tap.getText().toString()))tap.setText(next?"55":"45");
            measured[0]=next;
        });
        if(hasRoyal()){
            f.group("女皇最短间隔 · 帧");
            f.hint("只补不足的帧数。0 跟随方案。额外衔接和单键偏移最后计入。");
            f.integer("lanceDash","第三枪接闪避",0,240);
            f.integer("firstAfterQ","Q 接首次裁灭",0,840);
            f.integer("firstNormal","一段接普攻",0,240);
            f.integer("secondSkill","二段接三段",0,240);
            f.integer("secondOther","二段接其他",0,240);
            f.integer("thirdNext","三段后接招",0,240);
        }
        f.group("额外衔接帧");
        f.hint("可先尝试 3 帧，约 50 毫秒。每次匹配的间隔都会增加。");
        f.integer("skillGap","战技 E 后",0,120);
        f.integer("burstGap","爆发 Q 后",0,120);
        f.integer("swapGap","切人后",0,120);
        f.group("按住时长 · 毫秒");
        f.integer("hold","长按战技",1,30000);
        f.integer("charge","重击",1,30000);
        f.integer("aim","蓄力瞄准",1,30000);
        f.save("刷新预览",v->{
            String name=v.optString("name").trim();
            if(name.isEmpty())throw new IllegalArgumentException("请填写宏名称");
            v.remove("name");
            refresh(v,name);
        });
    }
    private void bindings(){
        JSONArray keys=a(preview,"codebook"),labels=a(preview,"bindings");
        List<Choice> all=new ArrayList<>();
        for(int i=0;i<keys.length();i++){
            JSONObject k=at(keys,i);
            all.add(new Choice(k.optString("id"),k.optString("label"),""));
        }
        JSONObject active=obj();
        for(int i=0;i<labels.length();i++){
            JSONObject b=at(labels,i);
            put(active,b.optString("id"),b.optString("button"));
        }
        Form f=new Form("键位映射",active);
        for(int i=0;i<labels.length();i++){
            JSONObject b=at(labels,i);
            f.select(b.optString("id"),b.optString("label"),all);
        }
        f.body.addView(soft("恢复默认键位",()->{f.sheet.close();JSONObject v=cloneObj(options);v.remove("bind");refresh(v,title);}));
        f.save("核对键位",values->{JSONObject v=cloneObj(options);put(v,"bind",values);refresh(v,title);});
    }
    private void probe(){
        lab.request(obj("cmd","macro-probe","plan",source,"tape",tape,"options",options),"按宏时序试按…",reply->{
            trial=(JSONObject)reply;render();result();
        });
    }
    private String trialText(){
        return "出手 "+trial.optInt("passed")+" · 丢失 "+trial.optInt("lost")+" · 变化 "+trial.optInt("changed")+
                (trial.optInt("risks")>0?" · 偏早 "+trial.optInt("risks"):"");
    }
    private boolean suspect(){
        return trial!=null&&(trial.optInt("lost")+trial.optInt("changed")+trial.optInt("prefixFailed")+trial.optInt("risks")>0);
    }
    private void result(){
        JSONArray rows=a(trial,"rows");
        Sheet s=new Sheet("无预输入试按");
        add(s.body,title(trialText()),note("每次只尝试一帧。仅核对模拟接招，不替代实机测试。长按和瞄准按原技能参数计算。"));
        if(trial.optInt("differentHits")>0)s.body.addView(note("另有 "+trial.optInt("differentHits")+" 次出手的关联命中次数不同，详见逐键结果。"));
        if(trial.optInt("prefix")>0)s.body.addView(note("已还原选区前 "+trial.optInt("prefix")+" 键，"+trial.optInt("prefixFailed")+" 次不符。"));
        if(trial.optBoolean("ignored"))s.body.addView(warn("试按不带入走位和朝向。"));
        if(trial.optBoolean("unseeded"))s.body.addView(note("未指定种子，试按使用 "+trial.optInt("seed")+"。"));
        for(int i=0;i<rows.length();i++){
            JSONObject r=at(rows,i);
            if(!"已出手".equals(r.optString("state"))||!r.optString("risk").isEmpty()){
                JSONObject key=at(a(preview,"strokes"),i);
                s.option("首处异常 · "+shortName(key),"F"+r.optInt("at")+"  "+r.optString("why")+" "+r.optString("risk"),()->step(key));
                break;
            }
        }
        s.option("逐键结果","选择一行校准该次衔接",()->new ResultTable(lab,"无预输入试按",rows.length(),i->{
            JSONObject r=at(rows,i);
            String group="已出手".equals(r.optString("state"))&&!r.optString("risk").isEmpty()?"偏早":r.optString("state");
            return new Choice(""+i,"F"+r.optInt("at")+"  "+r.optString("label")+" · "+group,
                    "第 "+(r.optInt("index")+1)+" 步  "+r.optString("why")+" "+r.optString("risk")+
                    (r.optInt("expectedHits")+r.optInt("hits")==0?"":"　关联命中 "+r.optInt("expectedHits")+" → "+r.optInt("hits")),
                    r.optString("key"),group);
        },i->step(at(a(preview,"strokes"),i))).groups("未出手","有变化","偏早","已出手").show());
        s.show();
    }
    private void sequence(){
        JSONArray rows=a(preview,"strokes");
        new ResultTable(lab,"按键与延时",rows.length(),i->{
            JSONObject s=at(rows,i);
            return new Choice(""+i,shortName(s),times(s)+"　"+s.optString("gesture")+" "+s.optString("risk"));
        },i->step(at(rows,i))).show();
    }
    private void calibrate(Form f,JSONObject stroke){
        String trial=stroke.optString("timingTrial");
        if(!"verdict2".equals(trial)&&!"repeated".equals(trial))return;
        f.hint("第三枪接二段，从图标变化到显示伤害约 31–32 帧。按已生成的完整按键预览对照，不改打断时间。");
        if("repeated".equals(trial)){
            f.hint("这一步会重复执行，请把本次二段拆成只用一次的独立步骤。");
            return;
        }
        f.body.addView(soft("对照试算",()->compare(stroke,31)));
    }
    private void compare(JSONObject stroke,int value){
        JSONObject q=obj("cmd","macro-compare","plan",source,"action",stroke,"candidate",value,"options",options);
        lab.request(q,"同一种子复算两份排轴…",result->comparison(stroke,(JSONObject)result));
    }
    private String frame(JSONObject side,String key){
        return side.isNull(key)?"—":"F"+side.optInt(key);
    }
    private String impact(JSONObject side){
        return side.isNull("hit")?"未命中":frame(side,"hit")+"（+"+side.optInt("delay")+"）";
    }
    private void comparison(JSONObject stroke,JSONObject q){
        int index=stroke.optInt("index"),value=q.optInt("candidate");
        JSONObject l=o(q,"before"),r=o(q,"after");
        Sheet s=new Sheet("第 "+(index+1)+" 步 · 裁灭二段");
        LinearLayout body=s.body;
        add(body,title("默认 23 帧 → 候选 "+value+" 帧"),
            note("当前参数 "+q.optInt("current")+" 帧 · 单次样本 · 种子 "+q.optString("seed")+(q.optBoolean("seeded")?"":"（仅此次试算）")));
        pair(body,"动作开始",frame(l,"start")+" → "+frame(r,"start"));
        pair(body,"首次伤害",impact(l)+" → "+impact(r));
        pair(body,"下一招",frame(l,"next")+" → "+frame(r,"next"));
        pair(body,"完整按键",l.optInt("strokes")+" → "+r.optInt("strokes"));
        pair(body,"伤害记录",l.optInt("hits")+" → "+r.optInt("hits"));
        pair(body,"队伍总伤",num(l.optDouble("damage"))+" → "+num(r.optDouble("damage")));
        pair(body,"样本 DPS",num(l.optDouble("dps"))+" → "+num(r.optDouble("dps")));
        body.addView(note(q.optInt("changed")==0?"所有按键的键位、按下和松开时间相同。":
            q.optInt("changed")+" 处不同，首处为第 "+q.optInt("firstDiff")+" 次按键。"));
        if(l.optInt("errors")+r.optInt("errors")>0)body.addView(warn("存在按键冲突，导出前请检查。"));
        if(!r.isNull("hit")&&!r.isNull("next")&&r.optInt("hit")>=r.optInt("next"))
            body.addView(warn("候选首击不早于下一招。请核实这段能否脱手命中。"));
        s.option("调整候选帧","试算不会改动原稿",()->{
            Form input=new Form("调整候选帧",obj("candidate",value));
            input.integer("candidate","命中帧",1,600);
            input.hint("23 恢复默认。只调整本步二段，不能由伤害数字推断最早接招。");
            input.save("重新试算",values->compare(stroke,values.optInt("candidate")));
        });
        if(q.optBoolean("canSave")){
            s.submit("另存校准副本 JSON",()->{
                if(!source.toString().equals(plan().toString())||q.optInt("index")!=index)
                    throw new IllegalStateException("原排轴已变化，请重新打开。");
                JSONObject copy=cloneObj(source);
                put(at(a(copy,"steps"),index),"params",q.optString("params"));
                host.export("命中校准-第"+(index+1)+"步-"+value+"帧.json",pretty(copy));
            });
        }else body.addView(note(q.optString("issue")));
        s.show();
    }
    private void step(JSONObject s){
        String index=String.valueOf(s.optInt("index"));
        boolean fixed=s.optBoolean("auto")||s.optBoolean("after");
        JSONObject current=o(options,"adjust");
        String id=String.valueOf(s.optInt("ordinal"));
        Form f=new Form(shortName(s),obj("ms",current.optInt(index,0),"shift",s.optInt("fine")));
        f.hint("原请求 F"+s.optInt("request")+" → 施放 F"+s.optInt("frame")+" · 试按 F"+s.optInt("tryAt"));
        if(!s.optString("risk").isEmpty())f.body.addView(warn(s.optString("risk")));
        if(!s.optString("timing").isEmpty())f.hint(s.optString("timing"));
        JSONObject marks=o(s,"contacts");
        JSONArray frames=a(marks,"frames");
        if(frames.length()>0)f.hint("模拟出手后 "+frames.optInt(0)+" 帧首次关联伤害"+
                (marks.optInt("count")>1?"，末次 "+frames.optInt(frames.length()-1)+" 帧":"")+"。按键余量另计。");
        JSONArray keys=a(preview,"strokes");
        for(int j=0;j<keys.length();j++)if(at(keys,j).optInt("ordinal")==s.optInt("ordinal")){
            JSONObject next=j+1<keys.length()?at(keys,j+1):null;
            if(next!=null)f.hint("到下一招　模拟 "+(next.optInt("frame")-s.optInt("frame"))+
                    " 帧，导出 "+(next.optInt("tryAt")-s.optInt("tryAt"))+" 帧");
            calibrate(f,s);
            break;
        }
        f.integer("shift","本键偏移帧",-120,600);
        f.hint("正数推迟，负数提前，后续整体跟随，0 还原。");
        f.hint(times(s));
        f.hint(s.optString("gesture")+"　按住 "+(s.optInt("up")-s.optInt("down"))+" ms");
        if(!s.optString("note").isEmpty())f.body.addView(warn(s.optString("note")));
        if(fixed){
            f.hint("自动切人和追加冲刺使用通用点按时长。");
        }else{
            f.integer("ms","本步按住 ms",0,600000);
            f.hint("0 使用动作默认时长。同一步的每次重复一起调整。");
        }
        f.save("重新计算",values->{
            JSONObject v=cloneObj(options);
            if(!fixed)put(o(v,"adjust"),index,values.optInt("ms"));
            put(o(v,"nudge"),id,values.optInt("shift"));
            refresh(v,title);
        });
    }
    private void review(String format){
        JSONArray warnings=a(preview,"warnings");
        if(warnings.length()==0&&!suspect()){if(format!=null)save(format);return;}
        Sheet s=new Sheet("导出前核对");
        if(suspect())s.body.addView(warn("请核对试按结果和实机余量。"+trialText()));
        s.body.addView(note("需手动完成 "+preview.optInt("manual")+" 次，未执行 "+preview.optInt("absent")+" 次。"));
        for(int i=0;i<Math.min(warnings.length(),100);i++)s.body.addView(warn(warnings.optString(i)));
        if(warnings.length()>100)s.body.addView(soft("查看所有 "+warnings.length()+" 条提示",()->
            new ResultTable(lab,"全部提示",warnings.length(),i->new Choice(""+i,warnings.optString(i),""),i->details("提示",warnings.optString(i))).show()));
        if(format!=null)s.submit("已核对，选择保存位置",()->save(format));
        s.show();
    }
    private void save(String format){
        if(!plan().toString().equals(source.toString())){alert("排轴已改变","请重新打开导出窗口。");return;}
        JSONObject save=obj("format",format,"name",title,"id",UUID.randomUUID().toString(),"confirm",true);
        lab.request(obj("cmd","macro","tape",tape,"options",options,"save",save),"生成按键文件…",response->{
            JSONObject answer=(JSONObject)response;
            if(!a(answer,"strokes").toString().equals(a(preview,"strokes").toString())||answer.optString("file").isEmpty())
                throw new IllegalStateException("预览数据已变化，请重新核对。");
            host.export(title+("synapse4".equals(format)?".xml":".csv"),answer.optString("file"));
        });
    }
}
