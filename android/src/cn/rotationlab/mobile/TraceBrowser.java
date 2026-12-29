package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** A single traced sample shares the review cursor with combat events, rules and hit details. */
final class TraceBrowser extends Panel {
    TraceBrowser(Lab lab){super(lab);}
    JSONObject trace(){return o(lab.report,"trace");}
    JSONArray records(){return a(trace(),"entries");}
    void setup(){
        int end=(int)Math.min(36000,Math.floor(plan().optDouble("duration")*60));
        Form f=new Form("蓝图与事件追踪",obj("start",0,"end",Math.min(end,600),"sample",1,"limit",3000,"values",true,"actor","-1"));
        f.hint("单独选择一个详情样本，在指定帧区间记录动作、节点输入、状态写入和命中。不会修改排轴。");
        List<Choice> members=lab.memberChoices();members.add(0,new Choice("-1","全队与系统",""));
        f.select("actor","追踪范围",members);
        f.integer("sample","样本序号",1,plan().optInt("iterations",1));
        f.integer("start","起始帧",0,end);f.integer("end","结束帧",0,end);
        f.integer("limit","最多记录条数",1,200000);
        f.text("port","只追踪指定端口 · 可留空",160,false);f.check("values","记录节点数值",true);
        f.hint("长时段记录较占内存。可以缩短区间或减少条数后再次追踪。");
        f.save("模拟并追踪",v->{
            if(v.optInt("end")<v.optInt("start"))throw new IllegalArgumentException("结束帧不能早于起始帧。");
            if(v.optInt("actor")<0)v.remove("actor");else put(v,"actor",v.optInt("actor"));
            runTrace(v);
        });
    }
    void runTrace(JSONObject options){
        JSONObject p=cloneObj(plan());
        lab.request(obj("cmd","debug","plan",p,"debug",options,
                "spatial",lab.state.optBoolean("spatial",true),"series",lab.state.optBoolean("series",true)),
                "正在记录样本 "+options.optInt("sample")+" 的事件…",v->{
            JSONObject result=(JSONObject)v;
            if(!result.has("trace")||a(result,"frames").length()==0)throw new IllegalArgumentException("未返回有效追踪样本。");
            lab.acceptResult(p,result);summary();
        });
    }
    void summary(){
        JSONObject t=trace(),query=o(t,"query");
        Sheet s=new Sheet("事件追踪");
        pair(s.body,"样本",query.optInt("sample")+" / "+t.optInt("iterations"));
        pair(s.body,"区间","F"+query.optInt("start")+" – F"+query.optInt("end",t.optInt("totalFrames")));
        pair(s.body,"批次种子",t.optString("batchSeed"));
        pair(s.body,"已记录",records().length()+" 条");
        if(t.optInt("dropped")>0)s.body.addView(warn("达到记录上限，另有 "+t.optInt("dropped")+" 条未记录。"));
        if(records().length()>0)s.option("查找事件、节点和命中","按关键词、帧号或分类过滤",()->search(-1,-1));
        if(o(t,"assets").length()>0)s.option("查看激活的节点组","快照版本与执行地址",()->new NodeBrowser(lab,"挂载清单",o(t,"assets")).show());
        s.option("调整追踪条件","重新模拟当前草稿并更换记录",this::setup);
        s.submit("导出追踪 JSON",()->host.export("事件追踪.json",pretty(t)));s.show();
    }
    static String group(JSONObject e){
        switch(e.optString("kind")){
            case "action":return "动作";case "log":return "日志";
            case "attack":case "attackInput":return "攻击";
            case "dealt":case "hit":return "命中";
            case "write":return "状态写入";
            case "rule":return "规则";default:return "节点";
        }
    }
    String caption(JSONObject e){
        String key=e.optString("key");
        int actor=e.optInt("actor",-1);
        if("action".equals(e.optString("kind"))&&actor>=0){
            String label=lab.actionName(at(a(lab.snapshot,"team"),actor),key);if(!label.isEmpty())key=label;
        }
        if("log".equals(e.optString("kind"))&&e.has("log"))key=str(row(a(lab.report,"events"),e.optInt("log")),3);
        return "F"+e.optInt("frame")+" · "+key;
    }
    void search(int event,int frame){
        JSONArray entries=records();
        String label=frame>=0?"F"+frame+" · 追踪":event>=0?"相关事件":"事件追踪";
        ResultTable table=new ResultTable(lab,label,entries.length(),i->{
            JSONObject e=at(entries,i);
            int actor=e.optInt("actor",-1);
            String text=group(e)+" · "+lab.review.who(actor);
            if(e.opt("value") instanceof Number)text+=" · "+num(e.optDouble("value"));
            String terms=e.optString("node")+" "+e.optString("asset")+" "+e.optString("path")+" "+e.optString("cast")+" "+e.optString("key");
            Choice row=new Choice(""+i,caption(e),text,terms,group(e));
            return actor<0?row:row.colored(lab.review.who(actor),lab.review.element(actor));
        },this::entry);
        if(frame>=0||event>=0)table.include(i->{
            JSONObject e=at(entries,i);
            return (event<0||e.optInt("event")==event||e.optInt("parent",-1)==event)&&(frame<0||e.optInt("frame")==frame);
        });
        table.groups("动作","攻击","命中","日志","状态写入","规则","节点").show();
    }
    void entry(int index){
        JSONObject e=at(records(),index);
        Sheet s=new Sheet(caption(e));
        s.body.addView(title(group(e)+" · "+lab.review.who(e.optInt("actor",-1))));
        lab.review.last(s.body,e.optInt("actor",-1));
        if(e.has("before")||e.has("after"))pair(s.body,"变化",e.optString("before","—")+" → "+e.optString("after","—"));
        if(e.has("value")){
            String value=e.optString("value")+" "+e.optString("unit");
            pair(s.body,"数值",value);
            if("命中".equals(group(e)))Elements.amount(s.body.getChildAt(s.body.getChildCount()-1),value,
                    lab.review.element(e.optInt("actor",-1)));
        }
        if(e.has("asset"))pair(s.body,"执行对象",o(o(trace(),"assets"),e.optString("asset")).optString("name",e.optString("asset")));
        if(e.has("node"))pair(s.body,"节点",e.optString("node"));
        if(e.has("path"))s.body.addView(fixed(e.optString("path")));
        if(e.has("note"))s.body.addView(note(e.optString("note")));
        if(e.has("hitIndex"))s.option("关联命中","查看伤害和来源",()->lab.review.hit(e.optInt("hitIndex")));
        if(e.has("log"))s.option("关联战斗日志","定位原始记录",()->lab.review.browser.event(e.optInt("log")));
        if(e.has("parent"))s.option("追溯上游事件","事件 "+e.optInt("parent"),()->search(e.optInt("parent"),-1));
        s.option("当前事件与下游记录","事件 "+e.optInt("event"),()->search(e.optInt("event"),-1));
        s.body.addView(soft("完整记录",()->details("追踪详情",pretty(e))));
        s.submit("定位逐帧",()->lab.review.browser.jump(1,e.optInt("frame")));
        s.submit("定位战场",()->lab.review.browser.jump(2,e.optInt("frame")));
        s.show();
    }
    void results(LinearLayout page){
        JSONObject r=lab.report;
        if(!r.has("trace")&&!r.has("ruleRun")&&!r.has("elementRun"))return;
        LinearLayout box=card(page);
        box.addView(title("规则与事件追踪"));
        if(r.has("trace"))box.addView(item("样本 "+o(trace(),"query").optInt("sample")+" · "+records().length()+" 条记录",
                "查找事件、输入、写入和命中","查看",this::summary));
        if(r.has("ruleRun"))box.addView(item("伤害规则",a(r,"ruleHits").length()+" 击 · "+a(o(r,"ruleRun"),"diagnostics").length()+" 条诊断","查看",()->ruleRecords(false)));
        if(r.has("elementRun"))box.addView(item("元素规则",o(r,"elementRun").optString("name"),"查看",()->ruleRecords(true)));
    }
    int source(JSONObject entry){
        int who=entry.optInt("actor",entry.optInt("who",-1));
        JSONArray members=a(lab.snapshot,"team");
        if(who>=0&&who<members.length())return who;
        String name=str(entry,"character","");
        if(!name.isEmpty())for(int i=0;i<members.length();i++){
            if(name.equals(at(members,i).optString("id"))||name.equals(lab.review.who(i)))return i;
        }
        return -1;
    }
    void ruleRecords(boolean element){
        JSONObject result=o(lab.report,element?"elementRun":"ruleRun");
        JSONArray entries=element?a(result,"records"):a(lab.report,"ruleHits");
        Sheet s=new Sheet(element?"元素规则":"伤害规则");
        pair(s.body,"模式","local".equals(result.optString("mode"))?"本机应用":"只读对照");
        pair(s.body,"本次追踪",entries.length()+" 条");
        if(entries.length()>0)s.option("按帧或名称检索","定位单击和附着记录",()->{
            new ResultTable(lab,"规则记录",entries.length(),i->{
                JSONObject e=at(entries,i);
                String title=element?e.optString("reaction",e.optString("element",e.optString("kind"))):e.optString("label");
                int actor=source(e);
                Choice row=new Choice(""+i,"F"+e.optInt("frame")+" · "+title,e.optString("character",e.optString("kind")));
                return actor<0?row:row.colored(row.desc,lab.review.element(actor));
            },index->{
                JSONObject e=at(entries,index);
                Sheet detail=new Sheet("F"+e.optInt("frame")+" · 规则追踪");
                if(e.has("native"))pair(detail.body,"原生",e.optString("native"));
                if(e.has("value"))pair(detail.body,"实际值",e.optString("value"));
                if(e.has("dealt")){
                    pair(detail.body,"造成伤害",e.optString("dealt"));
                    Elements.amount(detail.body.getChildAt(detail.body.getChildCount()-1),
                            e.optString("dealt"),lab.review.element(source(e)));
                }
                if(!element)detail.body.addView(soft("导出本次命中",()->host.export("冻结命中.json",pretty(e))));
                detail.body.addView(fixed(pretty(e)));
                detail.submit("定位逐帧",()->lab.review.browser.jump(1,e.optInt("frame")));
                detail.show();
            }).show();
        });
        s.body.addView(button("查看版本、覆盖和诊断",()->new NodeBrowser(lab,"规则运行内容",result).show()));
        s.show();
    }
}
