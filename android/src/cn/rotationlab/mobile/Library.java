package cn.rotationlab.mobile;

import android.widget.LinearLayout;

import org.json.JSONArray;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import static cn.rotationlab.mobile.J.*;

final class Library extends Panel {
    final LocalCopies copies;
    Library(Lab lab){super(lab);copies=new LocalCopies(lab,false);}
    static final String[] TRACKS={
            "双桩走位与定向","桑多涅分离目标","那维莱特逐目标间隔","四台机关逐个击破","漏掉第 4 台",
            "纳西妲长按取景","恰斯卡击发锁定","希格雯逐段转向","蓝图水流扫动","蓝图逐目标记录","蓝图取景名单","那维莱特直射与自然收招",
            "利亚姆走位与闪避","同场开盾对照","战羊与铁爪引导冲撞","蓝图远近选招","闪避后追雷","冰莲诱敌与范围判定","以索忒 · 猎杀与生命之契","倒下后换人接招",
            "重拳出击鸭 · 一击六个目标","五只冲鸭机关 · 撞击与瘫痪","浪涛锚定者 · 蓝盾与反噬","凯亚 · 普攻命中与重置","宵宫 · 冲刺后的箭","荒泷一斗 · 冲刺保留连段","招式记忆与换人",
            "追击、停步与重新索敌","同级权重、记忆与兜底","霸体、破韧与恢复","齐射与交替"
    };
    String summary(JSONObject value) {
        List<String> names=new ArrayList<>();
        for(int i=0;i<a(value,"team").length();i++)names.add(lab.name(at(a(value,"team"),i)));
        return String.join(" · ",names)+"\n"+value.optString("duration")+" 秒   "+a(value,"steps").length()+" 步   "+value.optInt("iterations")+" 次模拟";
    }
    void show() {
        Sheet s=new Sheet("方案库");
        add(s.body,title(plan().optString("title")),teamLabel(note(summary(plan())),plan()),
                note("本机自动保存当前草稿。切换前可另存一份，撤销历史只保留到本次退出。"),space(8),
                rowButtons(primary("另存副本",()->{s.close();saveAs();}),button("重命名",()->{s.close();rename();})),
                space(6),rowButtons(button("导入方案",()->{s.close();importPlan();}),button("导出 JSON",()->{s.close();exportPlan();})),
                space(6),rowButtons(button("队伍预设",()->{s.close();presets();}),button("随包练习",()->{s.close();examples();})),
                space(6),rowButtons(soft("新建空轴",()->{s.close();blank();}),soft("重做",()->{s.close();lab.history(false);})),
                space(8),title("我的副本"));
        copies.browse(s,this::saved,this::show);
        s.show();
    }
    private void saved(int index){
        JSONArray saves=a(lab.state,"plans");
        JSONObject entry=at(saves,index),value=o(entry,"plan");
        Sheet s=new Sheet(entry.optString("title"));
        s.body.addView(teamLabel(note(summary(value)),value));
        s.option("打开副本","当前草稿可以撤销恢复",()->{
            if(entry.optBoolean("fromArchive"))preview(value);else load(value);
        });
        s.option("导出副本","使用系统文件选择器",()->host.export(value.optString("title")+".json",pretty(value)));
        copies.removeOption(s,index,entry);
        s.show();
    }
    void saveAs() {
        Form f=new Form("另存副本",obj("title",plan().optString("title")));
        f.text("title","副本名称",60,false);
        f.save("保存到本机",data->{
            String title=data.optString("title").trim();
            if(title.isEmpty())throw new IllegalArgumentException("请填写副本名称。");
            JSONObject copy=cloneObj(plan());
            put(copy,"title",title);
            JSONArray saves=a(lab.state,"plans");
            String time=new SimpleDateFormat("yyyy-MM-dd HH:mm",Locale.ROOT).format(new Date());
            saves.put(obj("title",title,"plan",copy,"time",time));
            if(lab.state.toString().getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT){
                saves.remove(saves.length()-1);
                throw new IllegalArgumentException("本机副本较多，请先导出后删除不需要的副本。");
            }
            lab.save(()->toast("已保存「"+title+"」"));
        });
    }
    void rename(){
        Form f=new Form("方案名称",obj("title",plan().optString("title")));
        f.text("title","名称",60,false);
        f.save("保存",data->{
            String title=data.optString("title").trim();
            if(title.isEmpty())throw new IllegalArgumentException("请填写名称。");
            edit(d->put(d,"title",title));
        });
    }
    void importPlan(){host.openFile(raw->preview(parseObject(raw)));}
    void preview(JSONObject candidate) {
        if(candidate.optJSONArray("steps")==null||candidate.optJSONArray("team")==null)throw new IllegalArgumentException(
                "请选择桌面版保存的方案文件。背包和敌人蓝图请在对应入口导入。");
        lab.request(obj("cmd","check","plan",candidate),"正在校验导入内容…",ok->present(candidate));
    }
    void present(JSONObject candidate){
        Sheet s=new Sheet("打开方案");
        add(s.body,title(candidate.optString("title")),teamLabel(note(summary(candidate)),candidate));
        if(candidate.optBoolean("custom"))s.body.addView(warn("此方案使用自定义排轴脚本，可在排轴页检查内容。打开时不会自动运行模拟。"));
        s.body.addView(note("打开后可以撤销，导入来源不会被改写。要长期保留当前草稿，请先另存。"));
        s.submit("打开为草稿",()->load(candidate));
        s.show();
    }
    void load(JSONObject next){
        lab.apply(cloneObj(next));
        lab.rotation.selectedMember=0;
        lab.rotation.openPopulatedZone();
        lab.openPage(1);
    }
    void exportPlan(){host.export(plan().optString("title","排轴")+".json",pretty(plan()));}
    void blank(){
        JSONObject blank=cloneObj(at(a(catalog(),"presets"),3));
        put(blank,"title","新建排轴");put(blank,"steps",arr());
        put(blank,"iterations",1);put(blank,"fixedSeed",74581);
        present(blank);
    }
    void presets() {
        List<Choice> values=new ArrayList<>();
        JSONArray presets=a(catalog(),"presets");
        for(int i=0;i<presets.length();i++){
            JSONObject p=at(presets,i);
            values.add(teamChoice(new Choice(""+i,p.optString("title"),summary(p)),p));
        }
        pick("队伍预设",values,"",key->{
            JSONObject p=cloneObj(at(presets,Integer.parseInt(key)));
            Sheet s=new Sheet(p.optString("title"));
            add(s.body,teamLabel(note(summary(p)),p),note("试排用同一固定种子快速看一遍。保留原预设可直接对照桌面的多次均值。"));
            s.option("快速试排","一次模拟 · 种子 74581",()->{put(p,"iterations",1);put(p,"fixedSeed",74581);load(p);});
            s.option("保留原预设",p.optInt("iterations")+" 次模拟",()->load(p));
            s.show();
        });
    }
    void examples() {pick("随包练习",examplesList(),"",this::example);}
    void example(String key){host.bundled("examples/"+key,text->preview(parseObject(text)));}
    List<Choice> examplesList() {
        List<Choice> list=new ArrayList<>();
        list.add(new Choice("triple-plan.json","三木桩","检查逐目标命中和范围"));
        list.add(new Choice("pull-plan.json","聚怪与位移","从战场查看敌人位置变化"));
        list.add(new Choice("turn-plan.json","转身与命中","检查不同方向的攻击"));
        list.add(new Choice("mavuika-exit-plan.json","玛薇卡 · 重击起手后目标离开","目标 F125 移出范围，F137 回旋不再命中"));
        list.add(new Choice("summon-plan.json","召唤物","查看已挂载的自定义角色"));
        list.add(new Choice("realms-plan.json","领域","追踪领域和成员状态"));
        list.add(new Choice("compare-plan.json","战斗规则","查看自定义规则的结算"));
        list.add(new Choice("lumen-plan.json","元素规则 · 辉光","对照原生附着、反应与伤害"));
        list.add(new Choice("equipped-plan.json","凯亚与班尼特","与工具中的样例背包一起试配"));
        list.add(new Choice("train.json","参数反演","带公开参数的训练排轴"));
        list.add(new Choice("verdict-plan.json","第三枪接二段裁灭","第 12 步 · 按键宏与命中对照"));
        for(int i=0;i<TRACKS.length;i++)list.add(new Choice(String.format(Locale.ROOT,"track-%02d.json",i+1),
                "交互 "+(i+1)+" · "+TRACKS[i],"从排轴页查看动作、移动和方向输入"));
        List<Choice> grouped=new ArrayList<>();
        for(Choice c:list){
            String category=c.key.equals("verdict-plan.json")?"交互":c.key.startsWith("track-")?trackGroup(c.key):
                    c.key.equals("equipped-plan.json")?"试配":c.key.matches("(triple|pull|turn|mavuika-exit)-plan[.]json")?"战场":"蓝图";
            String extra=c.key.startsWith("track-")?"动作 朝向 方向 走位 移动":"";
            String hint=c.desc;
            if("敌人".equals(category)){
                extra+=" 闪避 护盾 攻击判定 命中 受击";
                if(c.key.equals("track-19.json"))extra+=" 生命流失 连续突刺 重瞄 追击 每段倍率 分段倍率 冰属性 霜役人";
                if(c.key.equals("track-18.json"))extra+=" 甘雨 冰莲 诱敌物 范围 锁定 重选 目标 利亚姆";
                if(c.key.equals("track-17.json"))extra+=" 连招 衔接 前置 追击 规避 选招";
                hint="模拟后在复盘查看敌人行动和战场";
                if(c.key.equals("track-20.json")){
                    extra+=" 雷电将军 行秋 倒下 无法战斗 切人 换人 前台 受阻 调帧 复盘 输入";
                    hint="检查 F120 未执行的战技，试着提前到 F60";
                }
            }
            if(c.key.equals("track-21.json")){extra+=" 鸭子 机关 群攻 干扰 小鸭";hint="F52 一次战技，分清本体与五只小鸭";}
            if(c.key.equals("track-22.json")){extra+=" 重拳出击鸭 机关 撞回 返伤 瘫痪";hint="F588 击破五只小鸭，F622 撞回后瘫痪";}
            if(c.key.equals("track-23.json")){extra+=" 护盾 豪胆 免疫 喝水 反噬";hint="F841 先削盾，F3132 再反噬";}
            if(c.key.equals("track-24.json")){extra+=" 普攻 段数 冲刺 中断 重置";hint="F31 命中后冲刺收招，F50 从第一段开始";}
            if(c.key.equals("track-25.json")){extra+=" 普攻 弓箭 延迟 飞行 中断 命中 取消";hint="F53 冲刺，F63 第二段的箭才命中";}
            if(c.key.equals("track-26.json")){extra+=" 普攻 段数 冲刺 闪避 保留";hint="F24 冲刺，F43 接第二段";}
            if(c.key.equals("track-27.json")){extra+=" 选招 上限 连招 时间 条件";hint="F84 连用上限，F199 换人后重选目标";}
            if(c.key.equals("track-28.json")){extra+=" 选招 锁定 跟踪 确认 脱战 警戒 换人";hint="F55 换人，F140 脱战，F324 重新确认目标";}
            if(c.key.equals("track-29.json")){extra+=" 选招 过滤 概率 抽签 策略 连用";hint="F0 使用兜底招式，F30 按权重选招";}
            if(c.key.equals("track-30.json")){extra+=" 选招 韧性 削韧 打断 硬直 冷却";hint="F24 霸体保护，F134 破韧，F174 恢复";}
            if(c.key.equals("track-31.json")){extra+=" 选招 协同 指挥 响应 同帧 多目标";hint="F8 两翼齐射，F48 后卫补射";}
            grouped.add(new Choice(c.key,c.label,category+" · "+hint,extra,category));
        }
        return grouped;
    }
    static String trackGroup(String key){
        return key.matches("track-(1[3-9]|2[0-3]|2[7-9]|3[01])[.]json")?"敌人":"交互";
    }
}
