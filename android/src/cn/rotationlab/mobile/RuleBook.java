package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/** Rule packages are compiled or verified by Go. A binding never trusts imported bytecode. */
final class RuleBook extends Panel {
    final boolean element;
    final String key,title;
    final List<Choice> modes=choices("native","沿用原生","compare","只读对照","local","应用本机规则");
    RuleBook(Lab lab,boolean element){
        super(lab);this.element=element;
        key=element?"elementRules":"rules";title=element?"元素规则":"伤害规则";
    }
    JSONObject current(){return o(plan(),key);}
    String summary(){
        JSONObject source=o(o(current(),"package"),"source");
        return source.has("name")?source.optString("name")+" · "+chosen(modes,current().optString("mode","native")):"未挂载，沿用原生";
    }
    void show(){
        Sheet s=new Sheet(title);
        s.body.addView(note(summary()));
        if(current().has("package")){
            s.option("调整工作模式","原生、只读对照或实际应用，选择是否保留追踪记录",()->binding(o(current(),"package")));
            s.option("查看规则定义","只读查看名称、版本和公式",()->new NodeBrowser(lab,title+"定义",o(o(current(),"package"),"source")).show());
            s.option("导出源定义","保留原始定义与修订信息",()->host.export(title+"-定义.json",pretty(o(o(current(),"package"),"source"))));
            if(element&&!"native".equals(current().optString("mode")))
                s.option("与原生对照","以固定种子各跑一遍，查看附着、命中和累计伤害的首处分歧",this::compare);
            if(!element)s.option("用一次命中预览","复用规则记录或随包样例检查单击",()->preview(o(o(current(),"package"),"source")));
            s.option("导出规则包","保存源定义、编译结果和校验信息",()->host.export(title+".json",pretty(o(current(),"package"))));
            s.option("移除当前绑定","恢复原生结算",()->confirm("移除"+title+"？","只改当前排轴，随时可以撤销。","移除",()->{
                JSONObject p=cloneObj(plan());p.remove(key);lab.checked(p,null);
            }));
        }
        s.option("导入定义或规则包","本机验证完整规则包，或从定义生成执行数据",()->host.openFile(this::load));
        s.option(element?"使用辉光样例":"使用普通直伤样例","先看定义、再选择是否应用",()->host.bundled(element?"examples/lumen.element-set.json":"examples/direct.rule.json",this::load));
        s.option("查看引擎支持项","规则字段、运算和上下文",()->request(obj("op",element?"element-catalog":"catalog"),v->new NodeBrowser(lab,title+"目录",v).show()));
        s.show();
    }
    void load(String raw){
        JSONObject value=parseObject(raw);
        JSONObject source=value.has("source")?o(value,"source"):value;
        String format=element?"genshin-rotation/element-set":"genshin-rotation/rules";
        if(!format.equals(source.optString("format")))throw new IllegalArgumentException("这份文件不是"+title+"定义。");
        if(value.has("source")&&(value.has("code")||value.has("hash"))){
            if(!value.has("code")||value.optString("hash").isEmpty())
                throw new IllegalArgumentException("规则包不完整，请重新从桌面导出。");
            binding(value);
        }else request(element?obj("op","element-pack","set",source):obj("op","compile","source",source),this::binding);
    }
    void request(JSONObject op,Consumer<JSONObject> done){
        lab.request(obj("cmd","rules","request",op),"核对"+title+"…",v->{
            if(v instanceof JSONObject)done.accept((JSONObject)v);
            else details(title,pretty(v));
        });
    }
    void binding(JSONObject pkg){
        JSONObject source=o(pkg,"source");
        JSONObject draft=obj("mode","compare","trace",true,"package",pkg);
        if(!element)put(draft,"steps",arr("direct.damage"));
        boolean mounted=pkg==current().optJSONObject("package");
        if(mounted)overlay(draft,current());
        Form f=new Form(title+" · 应用模式",draft);
        f.hint(source.optString("name")+" · 修订 "+source.optInt("revision"));
        if(!mounted&&current().has("package"))f.hint("确认后将替换当前规则包，可撤销。");
        f.body.addView(soft("查看规则定义",()->new NodeBrowser(lab,title+"定义",source).show()));
        f.select("mode","模式",modes);f.check("trace","记录计算过程",true);
        f.hint("只读对照保留原生结果。应用本机规则会实际改变模拟，未覆盖的类别仍使用原生结算。");
        f.save("校验并绑定",v->{
            JSONObject p=cloneObj(plan());put(p,key,v);
            boolean off="native".equals(v.optString("mode"));
            if(off&&mounted){lab.checked(p,null);return;}
            JSONObject checked=cloneObj(v);
            if(off)put(checked,"mode","compare");
            JSONObject verify=element?obj("op","element-verify","elements",checked):obj("op","verify","binding",checked);
            lab.request(obj("cmd","rules","request",verify),"验证规则绑定…",done->lab.checked(p,()->toast("已绑定"+title)));
        });
    }
    void compare(){
        lab.request(obj("cmd","element-compare","plan",plan()),"以同一种子模拟两次…",value->{
            JSONObject result=(JSONObject)value;
            Sheet s=new Sheet("元素规则对照");
            s.body.addView(note("固定种子 "+result.optString("fixedSeed")+" · 原生 → 本机规则"));
            JSONObject before=o(result,"native"),after=o(result,"local");
            String[] labels={"全队秒伤","总伤害","命中数","时长（秒）"},keys={"dps","total","hits","seconds"};
            for(int i=0;i<keys.length;i++)pair(s.body,labels[i],num(before.optDouble(keys[i]))+" → "+num(after.optDouble(keys[i])));
            String[] kinds={"hit","aura","damage"},names={"逐击","附着","累计伤害"};
            for(int i=0;i<kinds.length;i++){
                String key=kinds[i],label=names[i];
                JSONObject diff=o(result,key);
                if(diff.has("index"))s.body.addView(item(label+"首处分歧","hit".equals(key)?"第 "+(diff.optInt("index")+1)+" 击":"F"+diff.optInt("index"),"查看",()->details(label,pretty(diff))));
                else pair(s.body,label,"一致");
            }
            s.submit("导出对照",()->host.export("元素对照.json",pretty(result)));s.show();
        });
    }
    void preview(JSONObject source){
        Sheet s=new Sheet("选择一击");
        JSONArray rows=a(lab.report,"ruleHits");
        if(rows.length()>0)s.option("上次模拟的规则记录",rows.length()+" 条可用",()->{
            List<Choice> options=new ArrayList<>();
            for(int i=0;i<rows.length();i++){
                JSONObject h=at(rows,i);
                options.add(new Choice(""+i,"F"+h.optInt("frame")+" · "+h.optString("label"),h.optString("character")+" · "+num(h.optDouble("native"))));
            }
            pick("选择单击",options,"",k->evaluate(source,at(rows,Integer.parseInt(k))));
        });
        s.option("随包命中记录","凝霜 · 普通直伤",()->host.bundled("examples/direct-hit.json",raw->evaluate(source,parseObject(raw))));
        s.option("读取命中记录","选择带冻结输入的 JSON 文件",()->host.openFile(raw->evaluate(source,parseObject(raw))));
        s.show();
    }
    void evaluate(JSONObject source,JSONObject frozen){
        request(obj("op","preview","source",source,"frozen",frozen),v->{
            Sheet s=new Sheet("单击预览");
            s.body.addView(title(frozen.optString("label","命中")));
            if(frozen.has("native"))pair(s.body,"原生伤害",num(frozen.optDouble("native")));
            pair(s.body,"预览伤害",num(v.optDouble("value")));
            pair(s.body,"暴击",v.optBoolean("crit")?"是":"否");
            s.body.addView(button("查看各节点数值",()->new NodeBrowser(lab,"公式节点值",o(v,"values")).show()));
            s.show();
        });
    }
}
