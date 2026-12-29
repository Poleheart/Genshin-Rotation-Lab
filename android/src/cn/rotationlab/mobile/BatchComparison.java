package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** One engine request at a time. A table keeps small summaries, never all the frame arrays. */
final class BatchComparison extends Panel {
    Batch latest;
    BatchComparison(Lab lab){super(lab);}
    static final class Entry {
        final String source,title;
        final JSONObject document;
        JSONObject summary;
        String error;
        Entry(String source,String title,JSONObject plan){this.source=source;this.title=title;this.document=plan;}
        Entry withSettings(long seed,int count){
            JSONObject p=cloneObj(document);
            put(p,"iterations",count);put(p,"fixedSeed",seed);
            return new Entry(source,title,p);
        }
        void complete(JSONObject result){
            if(!Double.isFinite(result.optDouble("dps"))||!Double.isFinite(result.optDouble("total"))||
                    result.optInt("iterations")!=document.optInt("iterations"))
                throw new IllegalArgumentException("没有收到本次样本的完整结果。");
            summary=obj("dps",result.opt("dps"),"total",result.opt("total"),"seconds",result.opt("seconds"),
                    "teams",a(result,"teams"),"hits",a(result,"hits").length(),"enemy",o(result,"enemySummary"),
                    "warnings",a(result,"warnings"));
        }
        double dps(){return summary.optDouble("dps");}
        double total(){return summary.optDouble("total");}
        String settings(){return document.optInt("duration")+" 秒 · "+document.optInt("cycles")+" 轮";}
        String conditions(){
            JSONObject d=obj();
            for(String key:new String[]{"duration","enemy","monster","enemyBlueprint","enemyBehavior","targets","radius","distance",
                    "res","overrides","dummyAuras","dummyLayout","hurt","hurtEnemy","hurtEvery","hurtPoise","hurtElement","rules",
                    "freeze","hitlag","particles","ignore","simulateDisplacement","delay","pullWeight"})
                if(document.has(key))put(d,key,document.opt(key));
            if(o(document,"interactive").has("placement"))put(d,"placement",o(document,"interactive").opt("placement"));
            return d.toString();
        }
    }
    static final class Batch {
        final long seed;
        final int count;
        final List<Entry> selected=new ArrayList<>();
        int completed,base;
        Batch(List<Entry> choices,long seed,int count){
            if(choices.size()<2)throw new IllegalArgumentException("请添加至少一个对照方案。");
            this.seed=seed;this.count=count;
            for(Entry entry:choices)selected.add(entry.withSettings(seed,count));
        }
        Entry primary(){return selected.get(base);}
        boolean pending(){return completed<selected.size();}
        String progress(){return completed+" / "+selected.size()+" 份 · 每份 "+count+" 次 · 种子 "+seed;}
        boolean different(){
            String baseline=primary().conditions();
            for(Entry e:selected)if(!baseline.equals(e.conditions()))return true;
            return false;
        }
    }
    void show(){
        if(latest==null)setup();else results(latest);
    }
    String team(Entry item){
        List<String> names=new ArrayList<>();
        JSONArray list=a(item.document,"team");
        for(int i=0;i<list.length();i++)names.add(lab.name(at(list,i)));
        return String.join("、",names);
    }
    String info(Entry item){
        return team(item)+"\n"+item.settings()+" · "+lab.target(item.document);
    }
    List<Entry> pool(){
        List<Entry> rows=new ArrayList<>();
        if(lab.baseline!=null){
            JSONObject p=o(lab.baseline,"plan");
            rows.add(new Entry("复盘基准",p.optString("title"),p));
        }
        if(lab.snapshot!=null&&lab.stale())rows.add(new Entry("上次模拟",lab.snapshot.optString("title"),lab.snapshot));
        JSONArray saved=a(lab.state,"plans");
        for(int i=saved.length()-1;i>=0;i--){
            JSONObject s=at(saved,i);
            rows.add(new Entry("本机副本",s.optString("title"),o(s,"plan")));
        }
        JSONArray presets=a(catalog(),"presets");
        for(int i=0;i<presets.length();i++){
            JSONObject p=at(presets,i);
            rows.add(new Entry("队伍预设",p.optString("title"),p));
        }
        return rows;
    }
    void setup(){
        Form f=new Form("多套排轴对照",obj("seed",plan().optLong("fixedSeed",74581L),"count",plan().optInt("iterations",1)));
        f.hint("每套使用同一种子和模拟次数，按顺序运行。当前草稿作为起始基准，保留各自的队伍、时长、敌人与输入。");
        f.number("seed","固定种子",1,4294967295L,true);
        f.integer("count","每套模拟次数",1,1000);
        List<Entry> source=pool(),chosen=new ArrayList<>();
        chosen.add(new Entry("当前草稿",plan().optString("title"),plan()));
        if(!source.isEmpty()&&"复盘基准".equals(source.get(0).source)&&
                !source.get(0).document.toString().equals(plan().toString()))chosen.add(source.get(0));
        LinearLayout selected=col();
        f.body.addView(selected);
        choose(selected,chosen,source);
        f.save("开始对照",v->{
            latest=new Batch(chosen,v.optLong("seed"),v.optInt("count"));
            runNext(latest);
        });
    }
    void choose(LinearLayout panel,List<Entry> selection,List<Entry> source){
        panel.removeAllViews();
        add(panel,title("参与对照 · "+selection.size()+" 份"),button("＋ 添加对照方案",()->{
            List<Choice> values=new ArrayList<>();
            for(int i=0;i<source.size();i++){
                Entry e=source.get(i);
                if(!selection.contains(e))values.add(new Choice(""+i,e.title,
                        e.source+" · "+info(e),"",e.source));
            }
            pick("添加对照方案",values,"",id->{
                selection.add(source.get(Integer.parseInt(id)));choose(panel,selection,source);
            });
        }));
        if(selection.size()==1)panel.addView(note("试试另一套预设，或先在方案库保存要比较的配装。"));
        for(int i=0;i<selection.size();i++){
            Entry e=selection.get(i);
            if(i==0)add(panel,title("基准 · "+e.title),note(info(e)));
            else panel.addView(item(e.title,e.source+" · "+info(e),"移除",()->{
                selection.remove(e);choose(panel,selection,source);
            }));
            Elements.team(panel.getChildAt(panel.getChildCount()-1),lab,a(e.document,"team"));
        }
    }
    void runNext(Batch batch){
        if(!batch.pending()){results(batch);return;}
        Entry e=batch.selected.get(batch.completed);
        String message="对照 "+(batch.completed+1)+" / "+batch.selected.size()+" · "+e.title;
        lab.request(obj("cmd","run","plan",e.document,"series",false,"spatial",false),message,value->{
            try{e.complete((JSONObject)value);}catch(RuntimeException ex){e.error=msg(ex);}
            batch.completed++;runNext(batch);
        },reason->{e.error=reason;batch.completed++;runNext(batch);});
    }
    String change(Batch b,Entry e){
        if(e==b.primary())return "基准";
        if(b.primary().summary==null)return "基准未成功";
        return "秒伤 "+lab.review.delta(b.primary().dps(),e.dps());
    }
    void results(Batch batch){
        Sheet s=new Sheet("多套对照结果");
        s.body.addView(note(batch.progress()));
        if(batch.pending())s.option("继续未完成的对照","保留前面完成的结果",()->runNext(batch));
        if(batch.different())s.body.addView(warn("时长、敌人或环境设置存在差异。比较之前请核对条件。"));
        s.body.addView(note("均值按每套方案的模拟次数统计。击数、护盾与受击取详情样本。点一项可设为基准或重算复盘。"));
        Entry base=batch.primary();
        for(int i=0;i<batch.completed;i++){
            Entry e=batch.selected.get(i);
            if(e.summary==null){
                s.body.addView(warn(e.title+" · 未完成\n"+e.error));continue;
            }
            String value=(e==base?"基准 · ":"")+e.title;
            String line=e.source+" · "+e.settings()+" · "+lab.target(e.document)+"\n总伤 "+rounded(e.total())+
                    " · "+e.summary.optInt("hits")+" 击"+(e==base?"":"\n"+change(batch,e));
            int index=i;
            s.body.addView(item(value,line,rounded(e.dps())+" / 秒",()->details(s,batch,index)));
        }
        s.option("导出对照表","当前已完成项、固定种子与差值 · CSV",()->host.export("排轴对照.csv",csv(batch)));
        s.option("新建对照","开始下一组后替换本次结果，草稿保持不变",this::setup);
        s.show();
    }
    void details(Sheet list,Batch batch,int index){
        Entry e=batch.selected.get(index),base=batch.primary();
        JSONObject summary=e.summary;
        Sheet s=new Sheet(e.title);
        add(s.body,note(e.source+" · "+info(e)),title(num(e.dps())+" / 秒"));
        Elements.team(s.body.getChildAt(0),lab,a(e.document,"team"));
        if(e!=base&&base.summary!=null){
            pair(s.body,"秒伤差",lab.review.delta(base.dps(),e.dps()));
            pair(s.body,"总伤差",lab.review.delta(base.total(),e.total()));
            pair(s.body,"详情样本击数差",lab.review.delta(base.summary.optInt("hits"),summary.optInt("hits")));
        }
        JSONArray members=a(e.document,"team"),values=a(summary,"teams");
        for(int i=0;i<values.length();i++){
            JSONObject actor=at(members,i);
            String value=num(values.optDouble(i))+" / 秒";
            pair(s.body,lab.name(actor),value);
            android.view.View row=s.body.getChildAt(s.body.getChildCount()-1);
            Elements.tone(row,lab.name(actor),lab.actorElement(actor));
            Elements.amount(row,value,lab.actorElement(actor));
        }
        JSONObject foe=o(summary,"enemy");
        if(foe.length()>0)pair(s.body,"吸收 / 扣血",num(foe.optDouble("absorbed",0))+" / "+num(foe.optDouble("lost",0)));
        if(a(summary,"warnings").length()>0)s.body.addView(warn(String.join("、",strings(a(summary,"warnings")))));
        if(index!=batch.base)s.option("设为本次基准","仅更新对照表中的差值",()->{batch.base=index;list.close();results(batch);});
        s.option("重算并查看详情","复盘逐帧、命中和战场，保留当前草稿",()->{
            list.close();
            lab.request(obj("cmd","run","plan",e.document,"series",lab.state.optBoolean("series",true),
                    "spatial",lab.state.optBoolean("spatial",true)),"复核对照结果…",value->{
                JSONObject report=(JSONObject)value;
                if(!matches(e.dps(),report.optDouble("dps"))||!matches(e.total(),report.optDouble("total"))||
                        report.optInt("iterations")!=batch.count||a(report,"hits").length()!=summary.optInt("hits")||a(report,"frames").length()==0)
                    throw new IllegalArgumentException("重新模拟未得到一致结果，请重新对照。");
                lab.acceptResult(e.document,report,true);
            });
        });
        s.option("打开为草稿","采用本轮种子和模拟次数，确认后再替换",()->{list.close();lab.library.present(e.document);});
        s.show();
    }
    static boolean matches(double value,double actual){return Math.abs(value-actual)<=Math.max(1,Math.abs(value))*1e-9;}
    String csv(Batch b){
        StringBuilder out=new StringBuilder("\uFEFF方案,来源,基准,队伍,敌人,种子,次数,模拟时长秒,循环轮数,平均秒伤,秒伤差,平均总伤害,总伤害差,样本击数,样本护盾吸收,样本扣血,说明\r\n");
        Entry base=b.primary();
        for(int i=0;i<b.completed;i++){
            Entry e=b.selected.get(i);
            out.append(lab.review.csv(e.title)).append(',').append(lab.review.csv(e.source)).append(',').append(e==base?"是":"否").append(',')
                    .append(lab.review.csv(team(e))).append(',').append(lab.review.csv(lab.target(e.document))).append(',')
                    .append(b.seed).append(',').append(b.count).append(',').append(e.document.optInt("duration")).append(',')
                    .append(e.document.optInt("cycles")).append(',');
            if(e.summary==null)out.append(",,,,,,,").append(lab.review.csv(e.error));
            else{
                JSONObject foe=o(e.summary,"enemy");
                out.append(e.dps()).append(',').append(base.summary==null?"":Double.toString(e.dps()-base.dps())).append(',')
                        .append(e.total()).append(',').append(base.summary==null?"":Double.toString(e.total()-base.total())).append(',')
                        .append(e.summary.optInt("hits")).append(',').append(foe.optDouble("absorbed",0)).append(',')
                        .append(foe.optDouble("lost",0)).append(',').append(lab.review.csv(String.join("、",strings(a(e.summary,"warnings")))));
            }
            out.append("\r\n");
        }
        return out.toString();
    }
}
