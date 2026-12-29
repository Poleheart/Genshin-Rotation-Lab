package cn.rotationlab.mobile;

import android.widget.LinearLayout;

import org.json.JSONArray;
import org.json.JSONObject;

import java.math.BigDecimal;
import java.math.MathContext;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.function.Consumer;

import static cn.rotationlab.mobile.J.*;

/** Training, reference measurement and holdout validation stay separate from the open plan. */
final class Inversion extends Panel {
    private final Sheet editor;
    private JSONObject training, settings, validation;
    private JSONArray catalog;

    Inversion(Lab lab) {
        super(lab);
        editor=new Sheet("参数反演");
    }

    void show() {
        start(plan());
    }
    void openExperiment(JSONObject data) {
        load(o(data,"plan"),o(data,"settings"),data.optJSONObject("validation"));
    }
    private void start(JSONObject value) {
        long seed=value.optLong("fixedSeed",74581);
        load(value,obj("variables",arr(),"goals",arr(),"seed",seed>0?seed:74581,"budget",15,"samples",3),null);
    }
    private void load(JSONObject plan, JSONObject options, JSONObject check) {
        JSONObject query=obj("cmd","fit-catalog","plan",plan);
        if(check!=null)put(query,"validation",obj("plan",o(check,"plan")));
        lab.request(query,"正在检查可调参数…",value->{
            JSONObject result=(JSONObject)value;
            if(result.optBoolean("same"))throw new IllegalArgumentException("验证需要不同的排轴，请调整动作、顺序或次数。");
            if(options.optJSONArray("variables")==null || options.optJSONArray("goals")==null ||
                    check!=null && check.optJSONArray("goals")==null)
                throw new IllegalArgumentException("实验缺少参数或观测记录。");
            training=cloneObj(plan);
            settings=cloneObj(options);
            validation=check==null?null:cloneObj(check);
            if(validation!=null){
                if(!validation.has("samples"))put(validation,"samples",settings.optInt("samples"));
                if(!validation.has("seed"))put(validation,"seed",(settings.optLong("seed")+2147483647L)%4294967295L+1);
            }
            catalog=a(result,"parameters");
            refresh();
            if(!editor.dialog.isShowing())editor.show();
            editor.scroll.scrollTo(0,0);
        });
    }
    private void example() {
        host.bundled("examples/train.json",p->
            host.bundled("examples/verify.json",v->
                host.bundled("examples/measurements.json",m->{
                    if(!editor.dialog.isShowing())return;
                    JSONObject data=parseObject(m), other=o(data,"validation");
                    put(other,"plan",parseObject(v));
                    put(data,"plan",parseObject(p));
                    openExperiment(data);
                })));
    }
    private void source(String title,Consumer<JSONObject> select) {
        Sheet s=new Sheet(title);
        s.option("当前草稿",plan().optString("title"),()->select.accept(plan()));
        s.option("从文件读取","只在本次实验中使用",()->host.openFile(raw->select.accept(parseObject(raw))));
        JSONArray copies=a(lab.state,"plans");
        for(int i=copies.length()-1;i>=0;i--){
            JSONObject info=at(copies,i);
            s.option(info.optString("title"),info.optString("time"),()->select.accept(o(info,"plan")));
        }
        s.show();
    }
    private void files(){
        Sheet s=new Sheet("实验方案");
        s.option("更换拟合排轴","清空本次实验的参数和观测",()->source("选择拟合排轴",this::start));
        s.option("保存实验","导出排轴、参数范围和两组观测",()->{
            JSONObject study=obj("plan",training,"settings",settings);
            if(validation!=null)put(study,"validation",validation);
            host.export("参数反演实验.json",pretty(study));
        });
        s.option("读取实验","打开完整实验文件",()->host.openFile(raw->openExperiment(parseObject(raw))));
        s.option("使用随包示例","用凝霜的累计伤害推算技能倍率",this::example);
        s.show();
    }

    private static String display(double n){
        if(!Double.isFinite(n))return "—";
        if(n==0)return "0";
        if(Math.abs(n)<.0001 || Math.abs(n)>=1e10)return String.format(Locale.ROOT,"%.3g",n);
        return BigDecimal.valueOf(n).round(new MathContext(8)).stripTrailingZeros().toPlainString();
    }
    private static String unit(JSONObject entry){return "percent".equals(entry.optString("unit"))?"%":"";}
    private static String parameter(JSONObject entry){
        return entry.optString("name","已失效的参数")+(unit(entry).isEmpty()?"":"（%）");
    }
    private static JSONObject byId(JSONArray rows,String id){
        for(int i=0;i<rows.length();i++)if(id.equals(at(rows,i).optString("id")))return at(rows,i);
        return obj();
    }
    private boolean missing() {
        JSONArray selected=a(settings,"variables");
        for(int i=0;i<selected.length();i++){
            JSONObject p=byId(catalog,at(selected,i).optString("id"));
            if(!p.has("id")||!p.optBoolean("compatible",true))return true;
        }
        return false;
    }
    private void refresh(){
        LinearLayout p=editor.body;
        p.removeAllViews();
        editor.footer.removeAllViews();
        section(p,training.optString("title","拟合排轴"),"实验方案",this::files);
        if(catalog.length()==0){
            add(p,note("这条排轴没有正在生效的公开数值参数。可选择自定义角色、武器或套装的排轴，也可以先试用随包示例。"),
                    space(8),primary("使用随包示例",this::example),space(6),
                    button("选择拟合排轴",()->source("选择拟合排轴",this::start)));
            return;
        }
        add(p,item("搜索设置","每组 "+settings.optInt("samples")+" 次 · 种子 "+settings.optLong("seed"),
                "最多 "+settings.optInt("budget")+" 组",()->batch(settings)));
        divider(p);
        JSONArray variables=a(settings,"variables");
        section(p,"待推算的参数","添加参数",this::addAxis);
        if(variables.length()==0)add(p,note("选择想要推算的数值，再填写上下限和步长。"));
        for(int i=0;i<variables.length();i++){
            int index=i;
            JSONObject axis=at(variables,i), meta=byId(catalog,axis.optString("id"));
            String hint=meta.optString("group")+"\n"+axis.optString("min")+" 至 "+axis.optString("max")+" · 步长 "+axis.optString("step");
            add(p,item(parameter(meta),hint,
                    meta.optBoolean("compatible",true)?"编辑":"版本不同",()->axis(meta,index)));
        }
        if(missing())add(p,warn("部分参数已失效或未在验证排轴中启用，请移除或改用相同版本。"));
        observations(p,training,settings);
        divider(p);
        section(p,"独立验证",validation==null?"载入另一条轴":"更换排轴",()->source("选择验证排轴",plan->
            load(training,settings,obj("plan",plan,"samples",settings.optInt("samples"),
                    "seed",settings.optLong("seed")%4294967295L+1,"goals",arr()))));
        if(validation==null)add(p,note("可用另一个动作顺序检验拟合结果。验证数据只用于检验。"));
        else {
            add(p,item(o(validation,"plan").optString("title"),"每组 "+validation.optInt("samples")+
                    " 次 · 种子 "+validation.optLong("seed"),"设置",()->batch(validation)));
            observations(p,o(validation,"plan"),validation);
            add(p,soft("移除验证排轴",()->load(training,settings,null)));
        }
        flex(editor.footer,primary("开始反演",this::fit));
    }

    private void batch(JSONObject group){
        Form form=new Form(group==settings?"搜索设置":"验证设置",group);
        if(group==settings)form.integer("budget","最多尝试组数",1,5000);
        form.integer("samples","每组样本",1,1000);
        form.number("seed","随机种子",1,4294967295L,true);
        form.hint("先用较少样本试算。增大样本数会增加耗时和内存占用。");
        form.save("确认设置",data->{overlay(group,data);refresh();});
    }
    private void addAxis(){
        JSONArray selected=a(settings,"variables");
        if(selected.length()>=32)throw new IllegalArgumentException("最多选择 32 个参数。");
        List<Choice> choices=new ArrayList<>();
        for(int i=0;i<catalog.length();i++){
            JSONObject entry=at(catalog,i);
            if(!entry.optBoolean("compatible",true)||byId(selected,entry.optString("id")).has("id"))continue;
            choices.add(new Choice(entry.optString("id"),entry.optString("name")+"  "+
                    entry.optString("value")+unit(entry),entry.optString("group")));
        }
        if(choices.isEmpty()){toast("已没有可添加的兼容参数。");return;}
        pick("选择公开参数",choices,"",id->axis(byId(catalog,id),selected.length()));
    }
    private void remove(Form form,String label,JSONArray group,int index){
        if(index>=group.length())return;
        add(form.body,danger(label,()->{group.remove(index);form.sheet.close();refresh();}));
    }
    private void axis(JSONObject meta,int index){
        JSONArray axes=a(settings,"variables");
        if(!meta.has("id")){
            confirm("移除失效的参数？","这项参数在当前排轴中已不存在。","移除",()->{axes.remove(index);refresh();});
            return;
        }
        double value=meta.optDouble("value"), lo=meta.optDouble("min"), hi=meta.optDouble("max");
        boolean integral=meta.optBoolean("integer");
        double delta=Math.max(1,Math.ceil(Math.abs(value)*.5));
        JSONObject initial=index<axes.length()?at(axes,index):obj("id",meta.optString("id"),
                "min",Math.max(lo,value-delta),"max",Math.min(hi,value+delta),"step",integral?1:delta/10);
        Form f=new Form(parameter(meta),initial);
        f.hint(meta.optString("group")+"\n当前 "+display(value)+unit(meta)+" · 可用 "+display(lo)+" 至 "+display(hi));
        f.number("min","下限",lo,hi,integral);
        f.number("max","上限",lo,hi,integral);
        f.number("step","步长",0,Double.MAX_VALUE,integral).setHint("正数");
        remove(f,"移除参数",axes,index);
        f.save("保存范围",data->{
            if(data.optDouble("min")>data.optDouble("max")||data.optDouble("step")<=0)
                throw new IllegalArgumentException("下限不能超过上限，步长须大于零。");
            set(axes,index,data);refresh();
        });
    }

    private void observations(LinearLayout p,JSONObject plan,JSONObject group){
        JSONArray goals=a(group,"goals");
        section(p,group==settings?"拟合观测":"验证观测","添加观测",()->addGoal(plan,group));
        if(goals.length()==0)add(p,note("选择要对齐的伤害、能量或逐击指标并填入实测值。"));
        for(int i=0;i<goals.length();i++){
            int index=i;
            JSONObject g=at(goals,i);
            add(p,item(g.optString("label","观测 "+(index+1)),describe(g)+"\n误差尺度 "+g.optString("scale","1")+
                    " · 权重 "+g.optString("weight","1"),display(g.optDouble("value")),()->reading(g,goals,index)));
        }
        if(goals.length()>0)add(p,button("用参考排轴取值",()->source("选择相同动作的参考排轴",ref->measure(plan,group,ref))));
    }
    private static String describe(JSONObject g){
        if("frame".equals(g.optString("kind")))return "F"+g.optInt("frame")+" · "+seconds(g.optInt("frame"));
        if("hit".equals(g.optString("kind")))return "F"+g.optInt("from")+"–"+g.optInt("to")+
                ("settled".equals(g.optString("clock"))?" 结算":" 命中")+
                (g.optInt("target")>0?" · 敌人 "+g.optInt("target"):"")+" "+g.optString("filter");
        return "整段统计";
    }
    private void reading(JSONObject initial,JSONArray goals,int index){
        JSONObject draft=obj("label","观测 "+(index+1),"weight",1,"scale",1);
        overlay(draft,initial);
        Form form=new Form(index<goals.length()?"修改观测":"填写观测",draft);
        form.hint(describe(initial));
        form.text("label","观测名称",200,false);
        form.number("value","实测值",-1e20,1e20,false);
        form.number("scale","误差尺度",0,1e20,false);
        form.number("weight","权重",0,1e20,false);
        form.hint("偏差除以误差尺度后按权重计分。偏差绝对值不超过尺度时记为达标。");
        form.check("optional","缺失时按零计入",false);
        remove(form,"移除观测",goals,index);
        form.save("保存观测",g->{
            if(g.optDouble("scale")<=0||g.optDouble("weight")<=0)
                throw new IllegalArgumentException("误差尺度和权重须大于零。");
            if(g.optString("label").trim().isEmpty())throw new IllegalArgumentException("请填写观测名称。");
            set(goals,index,g);refresh();
        });
    }
    // Holdout rotations can use different enemies and a different duration from the open draft.
    List<Choice> metrics(JSONObject plan){
        List<Choice> options=new Optimization(lab).objectives();
        options.removeIf(option->option.key.startsWith("enemy"));
        options.addAll(choices("avg","区间平均每击伤害","crit","区间暴击次数","first","区间首击帧","last","区间末击帧",
                "frames","浏览逐帧指标","stats","浏览全部统计指标"));
        if(!"legacy".equals(o(plan,"enemyBehavior").optString("mode","legacy")))
            for(int i=0;i<FrameBrowser.ACTION_METRICS.length;i++)
                options.add(new Choice("enemy"+i,"敌人 · "+FrameBrowser.ACTION_METRICS[i],"选择观测帧与目标编号"));
        return options;
    }
    static int targetSlots(JSONObject plan){
        int targets=plan.optInt("targets",1),reinforcements=0;
        JSONObject program=o(o(plan,"enemyBlueprint"),"program");
        if(program.has("scene"))return targets;
        JSONArray events=a(program,"events");
        for(int i=0;i<events.length();i++){
            JSONArray actions=a(at(events,i),"actions");
            for(int j=0;j<actions.length();j++){
                String op=at(actions,j).optString("op");
                if("spawn".equals(op))return targets*5;
                if("reinforce".equals(op))reinforcements++;
            }
        }
        return targets*(reinforcements+1);
    }
    private void addGoal(JSONObject plan,JSONObject group){
        JSONArray goals=a(group,"goals");
        if(goals.length()>=128)throw new IllegalArgumentException("一条排轴最多可记 128 项观测。");
        List<Choice> options=metrics(plan);
        pick("选择观测指标",options,"",type->{
            String label=chosen(options,type);
            if("frames".equals(type)||"stats".equals(type)){fields(plan,group,type);return;}
            boolean enemy=type.startsWith("enemy");
            boolean frame=enemy||"frame".equals(type)||"energy".equals(type);
            boolean hit=!frame&&!"dps".equals(type)&&!"total".equals(type)&&!"actor".equals(type);
            boolean actor=hit||"actor".equals(type)||"energy".equals(type);
            if(!actor&&!frame){
                JSONObject g=Optimization.goal(type,0,0,0,"");
                overlay(g,obj("label",label,"mode","target","scale",1));
                reading(g,goals,goals.length());return;
            }
            int end=(int)Math.floor(plan.optDouble("duration")*60);
            List<Choice> members=hit?choices("-1","全队"):new ArrayList<>();
            JSONArray team=a(plan,"team");
            for(int i=0;i<team.length();i++)members.add(new Choice(""+i,lab.name(at(team,i)),"").colored(lab.name(at(team,i)),lab.actorElement(at(team,i))));
            Form form=new Form(label,obj("who",hit?"-1":"0","from",0,"to",end,"target",enemy?1:0,"clock","contact"));
            if(actor)form.select("who","队员",members);
            if(enemy)form.integer("target","敌人编号",1,targetSlots(plan));
            if(hit){
                form.integer("target","敌人编号 · 0 为全部",0,targetSlots(plan));
                form.integer("from","区间起点",0,end);
                form.select("clock","计时依据",choices("contact","命中帧","settled","结算帧"));
                form.text("filter","伤害来源或反应关键词 · 可留空",80,false);
            }
            if(hit||frame)form.integer("to",hit?"区间终点":"观测帧",0,end);
            form.save("下一步",data->{
                if(hit&&data.optInt("from")>data.optInt("to"))throw new IllegalArgumentException("起点不能晚于终点。");
                JSONObject g=Optimization.goal(hit?"sum":type,data.optInt("who"),data.optInt("from"),
                        data.optInt("to"),data.optString("filter").trim());
                if(hit)overlay(g,obj("op",type,"target",data.optInt("target"),"clock",data.optString("clock")));
                String prefix=actor?chosen(members,data.optString("who"))+" · ":"";
                if(enemy){
                    set(a(g,"path"),1,data.optInt("target")-1);
                    prefix="目标 "+data.optInt("target")+" · ";
                }
                overlay(g,obj("label",prefix+label,"mode","target","scale",1));
                reading(g,goals,goals.length());
            });
        });
    }
    private void fields(JSONObject plan,JSONObject group,String key){
        boolean frame="frames".equals(key);
        int end=(int)Math.floor(plan.optDouble("duration")*60);
        Consumer<Integer> open=time->lab.request(obj("cmd","fields","plan",plan,"frame",time,
                "seed",group.optLong("seed"),"samples",group.optInt("samples")),"正在读取可用指标…",value->{
            JSONObject data=(JSONObject)value;
            JSONArray paths=a(data,key),labels=a(data,frame?"frameNames":"aliases");
            List<Choice> options=new ArrayList<>();
            for(int i=0;i<paths.length();i++){
                String path=str(paths,i),name=str(labels,i);
                options.add(new Choice(""+i,name.isEmpty()?path:name,name.isEmpty()?"":path));
            }
            pick(frame?"F"+time+" 逐帧指标":"统计指标",options,"",id->{
                int i=Integer.parseInt(id);
                JSONObject g=obj("label",chosen(options,id),"path",row(paths,i),"kind",frame?"frame":"stat",
                        "value",0,"scale",1,"weight",1,"mode","target");
                if(frame)put(g,"frame",time);
                JSONArray goals=a(group,"goals");reading(g,goals,goals.length());
            });
        });
        if(!frame){open.accept(end);return;}
        Form f=new Form("浏览逐帧指标",obj("frame",end));
        f.integer("frame","观测帧",0,end);
        f.save("读取指标",data->open.accept(data.optInt("frame")));
    }
    private void measure(JSONObject plan,JSONObject group,JSONObject reference){
        JSONArray goals=a(group,"goals");
        JSONObject query=obj("cmd","fit-measure","plan",plan,"reference",reference,
                "settings",obj("seed",group.optLong("seed"),"samples",group.optInt("samples"),"goals",goals));
        lab.request(query,"正在按参考排轴取值…",value->{
            JSONArray values=a((JSONObject)value,"values");
            if(values.length()!=goals.length())throw new IllegalArgumentException("观测数据不完整。");
            Sheet s=new Sheet("替换观测值");
            add(s.body,note("参考排轴 · "+reference.optString("title")+"\n将把下列模拟结果作为目标值。"));
            for(int i=0;i<goals.length();i++){
                JSONObject g=at(goals,i);
                pair(s.body,g.optString("label"),display(g.optDouble("value"))+" → "+display(values.optDouble(i)));
            }
            s.submit("使用这组数值",()->{
                for(int i=0;i<goals.length();i++)put(at(goals,i),"value",values.opt(i));
                refresh();
            });
            s.show();
        });
    }

    private void fit(){
        if(a(settings,"variables").length()==0)throw new IllegalArgumentException("请先选择待推算的参数。");
        if(missing())throw new IllegalArgumentException("请移除失效参数或更换验证排轴。");
        if(a(settings,"goals").length()==0)throw new IllegalArgumentException("请先填写拟合观测。");
        if(validation!=null&&a(validation,"goals").length()==0)
            throw new IllegalArgumentException("请填写验证观测或移除验证排轴。");
        JSONObject q=obj("cmd","fit","plan",training,"settings",settings);
        if(validation!=null)put(q,"validation",validation);
        lab.request(q,"正在拟合公开参数…",value->results((JSONObject)value));
    }

    private void comparison(LinearLayout p,JSONObject batch,String title){
        JSONObject base=o(batch,"base"),fit=o(batch,"fit");
        add(p,space(10),label(title,17,INK,true),
                note(batch.optString("title")+" · "+batch.optInt("samples")+" 次 · 种子 "+batch.optLong("seed")));
        if(base.has("error"))add(p,warn("基准未计分 · "+base.optString("error")));
        if(fit.has("error")){add(p,warn(fit.optString("error")));return;}
        JSONArray rows=a(fit,"rows");
        pair(p,"加权误差",display(base.optDouble("loss"))+" → "+display(fit.optDouble("loss")));
        pair(p,"达标观测",fit.optInt("within")+" / "+rows.length());
        for(int i=0;i<rows.length();i++){
            JSONObject row=at(rows,i);
            String text="实测 "+display(row.optDouble("expected"))+" · 偏差 "+display(row.optDouble("error"))+
                    "\n原值 "+display(at(a(base,"rows"),i).optDouble("actual"))+" → "+display(row.optDouble("actual"));
            add(p,item(row.optString("label"),text,row.optBoolean("within")?"达标":"超出尺度",null));
        }
    }
    private void results(JSONObject data){
        Sheet s=new Sheet("反演结果");
        JSONObject report=o(data,"report");
        JSONArray variables=a(report,"variables");
        add(s.body,note((report.optBoolean("exhaustive")?"穷举":"抽样搜索")+" · 已测 "+report.optInt("count")+
                " / "+report.optString("size")+" 组 · 有效 "+report.optInt("valid")+" 组"));
        for(int i=0;i<variables.length();i++){
            JSONObject v=at(variables,i);
            String text=v.optString("group")+"\n原值 "+v.optString("value")+unit(v);
            if(v.optDouble("tiedMin")!=v.optDouble("tiedMax"))
                text+=" · 并列范围 "+v.optString("tiedMin")+" 至 "+v.optString("tiedMax");
            add(s.body,item(v.optString("name"),text,v.optString("best")+unit(v),null));
        }
        for(String message:strings(a(report,"warnings")))add(s.body,warn(message));
        comparison(s.body,o(report,"training"),"拟合复算");
        if(validation!=null)comparison(s.body,o(report,"validation"),"独立验证");
        add(s.body,space(12),button("查看候选",()->leaders(report)),
                note("反演结果仅用于对照。需要修改蓝图时，请在桌面调整后重新导入。"));
        s.submit("导出报告",()->host.export("参数反演报告.json",pretty(report)));
        s.show();
    }
    private void leaders(JSONObject report){
        Sheet s=new Sheet("误差较小的候选");
        JSONArray rows=a(report,"leaders"),variables=a(report,"variables");
        for(int i=0;i<rows.length();i++){
            JSONObject row=at(rows,i);
            add(s.body,title((i+1)+"  ·  加权误差 "+display(row.optDouble("loss"))));
            for(int k=0;k<variables.length();k++){
                JSONObject v=at(variables,k);
                pair(s.body,v.optString("place")+" · "+v.optString("name"),str(a(row,"values"),k)+unit(v));
            }
            divider(s.body);
        }
        JSONArray failures=a(report,"failures");
        if(failures.length()>0)add(s.body,title("未计分的候选"));
        for(int i=0;i<failures.length();i++)add(s.body,warn(at(failures,i).optString("message")));
        s.show();
    }
}
