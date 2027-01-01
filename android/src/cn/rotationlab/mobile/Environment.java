package cn.rotationlab.mobile;

import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Imported enemy programs stay intact. Mode, placement and combat settings belong to the plan. */
final class Environment extends Panel {
    static final String[] MODES={"legacy","fixed","auto"};
    static final String[] LABELS={"原模型","固定轴","自主"};
    static final String[] HELP={"保留原有阶段和手动交互，不额外出招。",
            "按预设的首帧与周期发动攻击，适合对齐同一时刻的闪避。",
            "根据距离和状态接近、转身和选招，适合演练走位。"};
    Environment(Lab lab){super(lab);}
    boolean monster(){return plan().optJSONObject("monster")!=null;}
    boolean blueprint(){return plan().optJSONObject("enemyBlueprint")!=null;}
    boolean scene(){return program().optJSONObject("scene")!=null;}
    JSONObject program(){return o(o(plan(),"enemyBlueprint"),"program");}
    JSONObject behavior(){return o(plan(),"enemyBehavior");}
    JSONObject preset(){return at(a(catalog(),"monsters"),o(plan(),"monster").optInt("id",-1));}
    int mode(){String k=behavior().optString("mode","legacy");return "auto".equals(k)?2:"fixed".equals(k)?1:0;}
    void show(LinearLayout page){
        if(lab.themed()){new EnemyOverview(this).show(page);return;}
        LinearLayout box=card(page);
        lab.addListFocus(section(box,"战斗目标","更换敌人",this::choose));
        box.addView(title(lab.target()));
        box.addView(note("等级 "+plan().optInt("enemy")+"  ·  "+BossPreset.count(plan())+" 个目标  ·  默认抗性 "+plan().optString("res")+"%"));
        if(monster()){
            JSONObject m=BossPreset.monster(plan());
            box.addView(note(BossPreset.difficulty(preset(),m)));
            box.addView(note(BossPreset.rule(preset(),m)));
            box.addView(item("机制与生命",BossPreset.hp(m),"调整",this::mechanics));
            if(hasEncounter(m.optInt("id")))
                box.addView(button("切换为独立多目标遭遇",()->encounter(m.optInt("id"))));
        }else if(blueprint()){
            box.addView(note(scene()?"每个成员独立结算生命、护盾和位置。":"使用当前方案内置的敌人蓝图。"));
            box.addView(item("阶段与行动蓝图",a(program(),"events").length()+" 项事件","查看",this::blueprintMenu));
        }else box.addView(rowButtons(button("布置木桩",this::layout),button("元素附着",this::auras)));
        LinearLayout b=card(page);
        section(b,"敌人行为","判定设置",this::behaviorForm);
        LinearLayout modes=line();
        for(int i=0;i<3;i++){
            int index=i;
            if(i>0)gap(modes,5);
            flex(modes,tab(LABELS[i],mode()==i,()->mode(index)));
        }
        b.addView(modes);
        b.addView(note(HELP[mode()]));
        if(mode()>0){
            double damage=behavior().optDouble("damage",2200);
            b.addView(item("敌方攻击基数",damage==0?"只检查命中、走位和规避":"按实际护盾、减伤与扣血结算",damage==0?"仅判定":num(damage),this::behaviorForm));
        }
        b.addView(item("招式与行动方案",behavior().has("graph")?o(o(behavior(),"graph"),"program").optString("name"):"查看敌人出招、范围和时刻","查看",this::profiles));
        b.addView(note("行为参数用于排轴演练，时间、速度和数值含估算。原有环境受击单独设置。"));
        LinearLayout env=card(page);
        add(env,title("环境参数"),item("目标与抗性","等级、距离、半径、冻结、牵引","调整",this::targets),
                item("环境受击","独立于敌人出招",plan().optInt("hurt")==0?"已关闭":plan().optString("hurt"),this::environmentHurt),
                item("敌人蓝图","导入、导出或使用演练守卫","管理",this::blueprintMenu));
        if(lab.track())env.addView(item("交互排轴","移动、冲刺、朝向与锁定","编辑",lab.rotation.track::show));
    }
    boolean hasEncounter(int id){return java.util.Arrays.asList(37,38,39,47,54,77,83).contains(id);}
    void themedDock(LinearLayout stage){
        lab.appearance.footer(stage,"重置",this::resetEnemy,"开始模拟",lab::simulate);
    }
    private static JSONObject trainingDummy(){
        return obj("enemy",100,"res",10,"targets",1,"freeze",0,"overrides",obj(),"radius",2,"distance",2.4);
    }
    private void resetEnemy(){
        confirm("重置敌人设置？","恢复为 1 个 100 级训练木桩，清除敌人机制、行为、独立摆位与元素附着。队伍、排轴和环境伤害保留。重置后可撤销。","重置",()->{
            JSONObject next=cloneObj(plan());
            clearTarget(next);
            next.remove("enemyBehavior");
            if(next.has("pullWeight"))put(next,"pullWeight",0);
            overlay(next,trainingDummy());
            if(next.optInt("hurtEnemy")>1)put(next,"hurtEnemy",0);
            if(next.toString().equals(plan().toString())){toast("已是默认木桩设置");return;}
            lab.checked(next,()->lab.announceEdit("敌人已重置，可撤销"));
        });
    }
    void choose(){
        List<Choice> options=new ArrayList<>();
        options.add(new Choice("-1","训练木桩","自定等级、抗性、位置与元素附着"));
        options.add(new Choice("-2","独立遭遇","每个目标单独计算生命与机制"));
        JSONArray monsters=a(catalog(),"monsters");
        for(int i=0;i<monsters.length();i++){
            JSONObject m=at(monsters,i);
            String family=m.optString("family")+(i<29&&o(m,"modes").has("W9")?" / 大世界":"");
            options.add(new Choice(""+i,m.optString("name"),family+" · "+m.optString("phase")+
                    (i==9?" · 1 个本体 + 5 只冲鸭机关":""),m.optString("mechanic")));
        }
        pick("更换敌人",options,monster()?o(plan(),"monster").optString("id"):"",key->{
            int id=Integer.parseInt(key);
            if(id==-2){chooseScene();return;}
            if(id<0){switchEnemy(trainingDummy(),"训练木桩");return;}
            JSONObject m=at(monsters,id);
            Sheet s=new Sheet(m.optString("name"));
            s.body.addView(note(m.optString("mechanic")));
            for(String difficulty:keys(o(m,"modes"))){
                JSONObject preset=o(o(m,"modes"),difficulty),enemy=BossPreset.monster(preset);
                String mode=difficulty+("W9".equals(difficulty)&&id<29?" · 大世界":"");
                String subtitle=BossPreset.hp(enemy);
                if(id==9||id==16)subtitle+="\n"+BossPreset.rule(m,enemy);
                s.option(mode+" · 等级 "+preset.optInt("enemy"),subtitle,
                        ()->switchEnemy(preset,m.optString("name")));
            }
            s.show();
        });
    }
    static void clearTarget(JSONObject p){
        for(String key:new String[]{"enemyBlueprint","monster","dummyLayout","dummyAuras","petrifyImmune"})p.remove(key);
        o(p,"enemyBehavior").remove("graph");
        o(p,"interactive").remove("placement");
    }
    void switchEnemy(JSONObject fields,String name){
        JSONObject p=cloneObj(plan());
        clearTarget(p);
        overlay(p,cloneObj(fields));
        BossPreset.prepare(p);
        if(p.optInt("hurtEnemy")>p.optInt("targets"))put(p,"hurtEnemy",0);
        Runnable apply=()->lab.checked(p,null);
        if(blueprint()||behavior().has("graph")||plan().has("dummyLayout")||plan().has("dummyAuras")||o(plan(),"interactive").has("placement"))
            confirm("更换为"+name+"？","当前目标的蓝图、摆位、木桩附着与行动方案将解除。可撤销恢复。","更换",apply);
        else apply.run();
    }
    void chooseScene(){
        lab.request(obj("cmd","scene"),"读取独立遭遇…",value->{
            JSONArray all=(JSONArray)value;
            List<Choice> options=new ArrayList<>();
            for(int i=0;i<all.length();i++){
                JSONObject entry=at(all,i);
                options.add(new Choice(entry.optString("id"),entry.optString("name"),"独立目标"));
            }
            pick("独立多目标遭遇",options,"",k->encounter(Integer.parseInt(k)));
        });
    }
    void encounter(int id){
        lab.request(obj("cmd","scene","id",id,"plan",plan()),"生成遭遇…",value->{
            JSONObject result=(JSONObject)value,program=o(result,"program");
            Sheet s=new Sheet(program.optString("name"));
            for(String note:strings(a(result,"notes")))s.body.addView(note(note));
            JSONArray units=a(o(program,"scene"),"units");
            for(int i=0;i<units.length();i++){
                JSONObject u=at(units,i);
                pair(s.body,u.optString("name"),"生命 "+rounded(u.optDouble("hp")));
            }
            s.submit("应用遭遇",()->{
                JSONObject env=cloneObj(o(result,"environment"));
                put(env,"enemyBlueprint",obj("program",program,"rehearsal",obj()));
                switchEnemy(env,program.optString("name"));
            });
            s.show();
        });
    }
    void mode(int index){
        if(mode()==index)return;
        JSONObject p=cloneObj(plan()),b=o(p,"enemyBehavior");
        put(b,"mode",MODES[index]);put(p,"enemyBehavior",b);
        lab.checked(p,null);
    }
    void behaviorForm(){
        JSONObject values=obj("mode","legacy","damage",2200,"dashStart",3,"dashFrames",20,"burstFrames",-1);
        overlay(values,behavior());
        Form f=new Form("敌人行为与判定",values);
        f.select("mode","模式",choices("legacy","沿用原模型","fixed","固定行动轴","auto","自主行为"));
        EditText damage=f.number("damage","敌方攻击基数",0,999999,false);
        f.body.addView(rowButtons(button("仅判定",()->damage.setText("0")),button("还原 2200",()->damage.setText("2200"))));
        f.hint("设为 0 只记录敌方招式几何判定。旧模型的阶段伤害与环境受击仍独立生效。");
        f.integer("dashStart","闪避起效帧",0,60);
        f.integer("dashFrames","闪避持续帧",0,120);
        f.integer("burstFrames","爆发无敌帧",-1,600);
        f.hint("爆发无敌帧填 -1 时跟随原模型。");
        f.checked("应用判定",b->{JSONObject p=cloneObj(plan());put(p,"enemyBehavior",b);return p;});
    }
    static final List<Choice> SHAPES=choices("fan","扇形","box","矩形","circle","圆形","site","锁定落点",
            "shot","直线弹道","sweep","扫射","charge","突进","ring","圆环");
    static String effects(JSONObject m){
        List<String> fields=new java.util.ArrayList<>();
        if(m.optBoolean("confirmFirst"))fields.add("首段命中才追击");
        if(m.optBoolean("reaim")&&m.optInt("hits")>1)fields.add("每段重瞄");
        if(m.optBoolean("continuousCharge"))fields.add("连续突进");
        if(m.optBoolean("haltOnHit"))fields.add("自主行为命中后停止后续判定");
        if(m.optDouble("debtPct",0)>0)fields.add("生命之契 "+num(m.optDouble("debtPct"))+"%");
        if(m.optInt("bleedFrames")>0)fields.add("每 "+m.optInt("bleedFrames")+" 帧流失");
        if(m.optDouble("debtMulti",0)>0)fields.add("有契时 ×"+num(m.optDouble("debtMulti")));
        if(a(m,"partPowers").length()>0)fields.add(PartPowers.summary(m));
        return fields.isEmpty()?"":"\n"+String.join(" · ",fields);
    }
    static final List<Choice> RESULTS=choices("any","正常收招","hit","至少一次命中","evade","规避且未命中",
            "miss","全部落空","cancel","被打断","lost","实际扣血","absorbed","护盾吸收");
    static JSONObject findMove(JSONArray moves,String id){
        if(!id.isEmpty())for(int i=0;i<moves.length();i++)if(id.equals(at(moves,i).optString("node")))return at(moves,i);
        return null;
    }
    static String branch(JSONArray moves,JSONObject move){
        String after=move.optString("after");
        if(after.isEmpty())return "";
        JSONObject parent=findMove(moves,after);
        int window=move.optInt("followWindow");
        return "接「"+(parent==null?"缺失前置":parent.optString("name"))+"」 · "+chosen(RESULTS,move.optString("followOn","any"))+
                (window==0?" · 至下次出招":" · "+window+" 帧内");
    }
    void profiles(){
        lab.request(obj("cmd","enemy-behavior","plan",plan()),"读取候选招式…",value->{
            JSONObject result=(JSONObject)value;
            Sheet s=new Sheet("招式与行动方案");
            JSONArray profiles=a(result,"profiles");
            for(int j=0;j<profiles.length();j++){
                JSONObject profile=at(profiles,j);
                s.body.addView(title(profile.optString("name")));
                s.body.addView(note("移动 "+profile.optDouble("speed",0)+" 米/秒 · 感知半径 "+profile.optDouble("sight",0)+" 米"+
                        (profile.optDouble("tauntRange",0)>0?" · 诱敌 "+num(profile.optDouble("tauntRange"))+" 米":"")));
                JSONArray moves=a(profile,"moves");
                for(int i=0;i<moves.length();i++){
                    JSONObject m=at(moves,i);
                    String subtitle=lab.element(m.optString("element"))+" · 固定轴首次 F"+m.optInt("first")+" · 前摇 "+m.optInt("windup")+" 帧 · 有效 "+m.optInt("active")+" 帧";
                    if(m.optBoolean("retarget"))subtitle+=" · 锁定前可换目标";
                    subtitle+=effects(m);
                    if(!m.optString("after").isEmpty())subtitle+="\n"+branch(moves,m);
                    int group=j,move=i;
                    s.option(m.optString("name"),subtitle,()->movePreview(result,group,move));
                }
            }
            if(profiles.length()==0)s.body.addView(note("此配置没有可用的额外招式。"));
            s.submit("敌人蓝图与导入",this::blueprintMenu);
            s.show();
        });
    }
    void movePreview(JSONObject response,int group,int move){
        JSONArray moves=a(at(a(response,"profiles"),group),"moves");
        JSONObject m=at(moves,move);
        Sheet s=new Sheet(m.optString("name"));
        int hits=m.optInt("hits");
        add(s.body,title(chosen(SHAPES,m.optString("shape"))+" · "+lab.element(m.optString("element"))+" · "+hits+" 段"),
                note("时间以本招起手为零点，每秒 60 帧。每段实际命中时间随敌人与队员的位置变化。"));
        pair(s.body,"最后锁定 / 前摇",m.optInt("lock")+" / "+m.optInt("windup")+" 帧");
        pair(s.body,"每段有效时长",m.optInt("active")+" 帧");
        if(hits>1)pair(s.body,"段间隔",m.optInt("gap")+" 帧");
        pair(s.body,"收招 / 冷却",m.optInt("recovery")+" / "+m.optInt("cooldown")+" 帧");
        pair(s.body,"选招距离",num(m.optDouble("min",0))+" 至 "+num(m.optDouble("max"))+" 米");
        pair(s.body,"攻击距离或半径",num(m.optDouble("reach"))+" 米");
        if(m.optDouble("width",0)>0)pair(s.body,"宽度",num(m.optDouble("width"))+" 米");
        if(m.optDouble("angle",0)>0)pair(s.body,"角度",num(m.optDouble("angle"))+"°");
        if(!str(m,"after","").isEmpty())s.body.addView(note(branch(moves,m)));
        int window=m.optInt("contactFrames");
        if(window>0){
            s.body.addView(title("按实际命中次数计倍率"));
            s.body.addView(note("规避和落空不计次数。两次命中间隔达到 "+window+" 帧时重新计数。末档之后沿用末档倍率。"));
            JSONArray rows=a(m,"partPowers");
            int last=rows.length()==0?0:at(rows,rows.length()-1).optInt("part");
            for(int i=1;i<=Math.min(hits,last);i++){
                JSONObject row=PartPowers.find(m,i);
                pair(s.body,"第 "+i+" 次命中",PartPowers.factor((row==null?m:row).optDouble("power",0)));
            }
        }
        s.body.addView(title(window>0?"各段判定时刻":"各段基础倍率"));
        for(int i=1;i<=hits;i++){
            JSONObject row=PartPowers.find(m,i);
            int at=m.optInt("windup")+(i-1)*m.optInt("gap");
            if(window>0)pair(s.body,"第 "+i+" 段","+"+at+" 帧");
            else pair(s.body,"第 "+i+" 段 · +"+at+" 帧",PartPowers.factor((row==null?m:row).optDouble("power",0))+(row==null?" · 默认":" · 指定"));
        }
        String conditions=effects(m).trim();
        if(!conditions.isEmpty())s.body.addView(note(conditions));
        if(m.optBoolean("confirmFirst")&&hits>1)s.body.addView(note("首段规避或落空时不再追击。护盾吸收也算命中。"));
        s.body.addView(soft("查看原始参数",()->details(m.optString("name"),pretty(m))));
        s.show();
    }
    void targets(){
        Form f=new Form("目标与抗性",plan());
        f.integer("enemy","敌人等级",1,200);
        if(!monster()&&!scene())f.integer("targets","目标数量",1,5);
        f.number("radius","半径 · 米",.1,10,false);
        f.number("distance","与玩家距离 · 米",0,20,false);
        f.number("pullWeight","牵引重量",0,10000,true,true);
        f.integer("freeze","冻结抗性 %",0,100);
        f.check("petrifyImmune","石化免疫",blueprint()||monster()&&o(plan(),"monster").optInt("id")<29);
        f.group("抗性");
        f.number("res","默认抗性 %",-200,500,false);
        f.hint("留空沿用默认抗性。附着、技能和阶段会在战斗中另行结算。");
        List<String> keys=keys(o(catalog(),"elements"));
        for(String k:keys){
            put(f.data,"res_"+k,o(plan(),"overrides").opt(k));
            f.number("res_"+k,lab.element(k)+"抗性 %",-200,500,false,true);
        }
        f.checked("应用目标设置",v->{
            JSONObject overrides=cloneObj(o(v,"overrides"));
            for(String k:keys)put(overrides,k,v.remove("res_"+k));
            put(v,"overrides",overrides);
            alignTargets(v);
            return v;
        });
    }
    void alignTargets(JSONObject v){
        int count=v.optInt("targets");
        if(v.optInt("hurtEnemy")>count)put(v,"hurtEnemy",0);
        if(count!=plan().optInt("targets")&&v.has("dummyLayout")){
            JSONArray layout=a(v,"dummyLayout");
            while(layout.length()>count)layout.remove(layout.length()-1);
            while(layout.length()<count)layout.put(defaultSpot(v,layout.length()));
        }
    }
    JSONObject defaultSpot(JSONObject plan,int index){
        if(index>0&&BossPreset.duck(o(plan,"monster")))return BossPreset.spot(plan,index);
        double r=plan.optDouble("radius");
        double x=index==0?0:Math.ceil(index/2d)*(index%2==1?1:-1)*r*2.01;
        return obj("x",x,"y",plan.optDouble("distance"),"radius",r);
    }
    void layout(){
        if((monster()||scene())&&!lab.track()){alert("摆位","此目标需要先启用交互排轴。");return;}
        boolean tracked=lab.track()&&!plan().has("dummyLayout");
        JSONArray spots=tracked?a(o(plan(),"interactive"),"placement"):a(plan(),"dummyLayout");
        JSONArray sceneUnits=a(o(program(),"scene"),"units");
        boolean duck=BossPreset.duck(o(plan(),"monster"));
        int count=BossPreset.count(plan());
        Form f=new Form("布置 "+count+" 个目标",obj());
        f.hint("玩家从 (0, 0) 出发，正前方为正 Y，右侧为正 X。独立坐标优先于默认距离。");
        for(int i=0;i<count;i++){
            JSONObject spot=defaultSpot(plan(),i);
            for(JSONObject from:new JSONObject[]{at(sceneUnits,i),at(spots,i)})for(String k:new String[]{"x","y","radius"})
                if(from.has(k))put(spot,k,from.opt(k));
            f.group(duck?"槽 "+(i+1)+" · "+BossPreset.name(i):"目标 "+(i+1));
            for(String key:new String[]{"x","y","radius"})put(f.data,key+i,spot.opt(key));
            f.number("x"+i,"横坐标 X",-200,200,false);
            f.number("y"+i,"纵坐标 Y",-200,200,false);
            f.number("radius"+i,"半径",.1,10,false);
        }
        flex(f.sheet.footer,soft("默认位置",()->{
            f.sheet.close();edit(p->{p.remove("dummyLayout");o(p,"interactive").remove("placement");});
        }));
        f.checked("应用摆位",v->{
            JSONObject p=cloneObj(plan());
            BossPreset.prepare(p);
            JSONArray list=arr();
            for(int i=0;i<p.optInt("targets");i++){
                JSONObject next=cloneObj(at(spots,i));
                for(String k:new String[]{"x","y","radius"})put(next,k,v.opt(k+i));
                list.put(next);
            }
            if(tracked)put(o(p,"interactive"),"placement",list);else put(p,"dummyLayout",list);
            return p;
        });
    }
    void auras(){
        Form f=new Form("木桩元素附着",obj());
        JSONArray initial=a(plan(),"dummyAuras");
        for(int i=0;i<plan().optInt("targets");i++){
            JSONObject current=at(initial,i);
            put(f.data,"element"+i,current.optString("element",""));
            put(f.data,"units"+i,current.optDouble("units",1));
            put(f.data,"fixed"+i,current.optBoolean("fixed"));
            f.group("木桩 "+(i+1));
            f.select("element"+i,"附着",choices("","无","hydro","水","pyro","火","cryo","冰","electro","雷","dendro","草"));
            f.number("units"+i,"元素量 U",.1,4,false);
            f.check("fixed"+i,"常驻附着",false);
        }
        f.save("应用附着",v->edit(p->{
            JSONArray list=a(p,"dummyAuras");
            for(int i=0;i<p.optInt("targets");i++){
                JSONObject row=at(list,i);
                for(String k:new String[]{"element","units","fixed"})put(row,k,v.opt(k+i));
                set(list,i,row);
            }
            put(p,"dummyAuras",list);
        }));
    }
    void environmentHurt(){
        JSONObject p=obj("hurtEnemy",0,"hurtPoise",0,"hurtElement","physical");
        overlay(p,plan());
        Form f=new Form("周期环境受击",p);
        BossPreset.prepare(f.data);
        f.hint("和敌方行动独立。要只看敌人的招式，请将这里的伤害设为 0。");
        f.integer("hurt","每次伤害",0,999999);
        f.number("hurtEvery","间隔 · 秒",.5,60,false);
        f.number("hurtPoise","削韧",0,9999,false);
        f.integer("hurtEnemy","来源槽 · 0 环境",0,BossPreset.count(p));
        f.select("hurtElement","伤害元素",choices(o(catalog(),"elements")));
        f.save("保存环境",lab::apply);
    }
    void mechanics(){
        JSONObject m=BossPreset.monster(plan());
        boolean duck=BossPreset.duck(m),anchor=BossPreset.anchor(m);
        Form f=new Form(preset().optString("name"),m);
        if(duck||anchor)f.group(BossPreset.difficulty(preset(),m));
        f.hint(BossPreset.rule(preset(),m));
        if(duck)f.hint("调整本体生命时，沿用默认值的机关会按 "+(BossPreset.world(m)?26:25)+"% 同步。单独设置的生命值保留。");
        f.integer("hp",duck?"槽 1 · 本体生命值":"目标生命值",1,999999999);
        JSONArray hp=a(m,"targetHP");
        for(int i=1;i<hp.length();i++){
            put(f.data,"hp"+i,hp.opt(i));
            f.integer("hp"+i,duck?"槽 "+(i+1)+" · "+BossPreset.name(i)+" 生命值":"目标 "+(i+1)+" 生命值",1,999999999);
        }
        if(duck)f.group("歼灭与冲撞");
        f.number("gate",duck?"每只机关干扰阈值":anchor?"豪胆上限":"机制阈值",.1,99999999,false);
        f.number("armor","强化抗性 %",-100,500,false);
        f.number("weak","虚弱减抗 %",0,200,false);
        if(!anchor||!BossPreset.world(m))
            f.number("back",duck?(BossPreset.world(m)?"单只撞击 · 本体生命 %":"单只撞击 · 机关承伤 %"):"反噬比例 %",0,500,false);
        f.number("start",duck?"首次歼灭 · 秒":anchor?"首次饮用 · 秒":"初次启动 · 秒",0,180,false);
        f.number("period",duck?"歼灭持续 · 秒":anchor?"豪胆自然耗尽 · 秒":"机制周期 · 秒",.1,600,false);
        f.number("window",duck?"瘫痪持续 · 秒":anchor?"饮用间隔 · 秒":"持续窗口 · 秒",.1,300,false);
        f.number("hurt","机制受击基数",0,999999,false);
        f.text("manual","手动交互时刻 · 逗号分隔秒数",390,false);
        f.checked("应用机制",value->{
            JSONArray amounts=a(value,"targetHP");
            if(!duck&&amounts.length()>0)set(amounts,0,value.opt("hp"));
            for(int i=1;i<amounts.length();i++)set(amounts,i,value.remove("hp"+i));
            JSONObject p=cloneObj(plan());put(p,"monster",value);BossPreset.prepare(p);return p;
        });
    }
    static String summary(JSONObject document){
        JSONObject program=o(document,"program");
        return program.optString("name")+" · "+a(program,"events").length()+" 项事件 · "+
                a(program,"behaviors").length()+" 组行动"+(document.has("revision")?" · 修订 "+document.optInt("revision"):"");
    }
    void blueprintMenu(){
        Sheet s=new Sheet("敌人蓝图和行动方案");
        s.option("导入敌人 JSON","完整阶段图或独立行动方案",()->host.openFile(this::importEnemy));
        if(blueprint())s.option("查看当前敌人",summary(o(plan(),"enemyBlueprint")),
                ()->new NodeBrowser(lab,"当前敌人",o(plan(),"enemyBlueprint")).show());
        if(behavior().has("graph"))s.option("查看独立行动方案",summary(o(behavior(),"graph")),
                ()->new NodeBrowser(lab,"独立行动方案",o(behavior(),"graph")).show());
        s.option("练习 · 演练守卫","完整敌人，包含距离选招和命中计数",()->host.bundled("examples/behavior-guard.enemy.json",this::importEnemy));
        s.option("练习 · 近战与落雷","只替换行动，保留现有敌人阶段",()->host.bundled("examples/behavior-overlay.enemy.json",this::importEnemy));
        s.option("练习 · 规避后的追击","按上一招的命中、规避或落空选择连招",()->host.bundled("examples/behavior-chain.enemy.json",this::importEnemy));
        if(blueprint())s.option("导出当前敌人","包含当前阶段和使用中的配置",()->host.export("当前敌人.enemy.json",pretty(o(plan(),"enemyBlueprint"))));
        if(behavior().has("graph")){
            s.option("导出独立行动方案","保留公开参数和节点",()->host.export("当前行动.enemy.json",pretty(o(behavior(),"graph"))));
            s.option("解除独立行动","恢复原敌人的行为",()->confirm("解除独立行动？","将恢复原敌人的行为。可撤销。","解除",()->{
                JSONObject next=cloneObj(plan());
                o(next,"enemyBehavior").remove("graph");
                lab.checked(next,null);
            }));
        }
        s.show();
    }
    static boolean sameSingleTarget(JSONObject current,JSONObject program){
        JSONObject old=o(o(current,"enemyBlueprint"),"program");
        return !program.optBoolean("overlay")&&current.optInt("targets")==1&&old.optJSONObject("scene")==null&&
                program.optJSONObject("scene")==null&&!old.optString("id").isEmpty()&&old.optString("id").equals(program.optString("id"));
    }
    static JSONObject mounted(JSONObject current,JSONObject document){
        JSONObject program=o(document,"program");
        if(document.has("format")&&!"genshin-rotation/enemy".equals(document.optString("format"))||
                document.has("version")&&(!(document.opt("version") instanceof Number)||document.optDouble("version")!=1)||
                !(program.opt("version") instanceof Number)||program.optDouble("version")!=1||
                program.optString("id").isEmpty()||program.optString("name").isEmpty())
            throw new IllegalArgumentException("请选择包含执行数据的敌人蓝图。");
        JSONObject p=cloneObj(current);
        if(!program.optBoolean("overlay")){
            JSONArray spots=localSpots(p,program);
            clearTarget(p);
            if(spots!=null)put(o(p,"interactive"),"placement",spots);
            put(p,"targets",Math.max(1,a(o(program,"scene"),"units").length()));
            if(p.optInt("hurtEnemy")>p.optInt("targets"))put(p,"hurtEnemy",0);
            put(p,"enemyBlueprint",cloneObj(document));
        }
        JSONObject b=o(p,"enemyBehavior");
        if(program.optBoolean("overlay"))put(b,"graph",cloneObj(document));
        if(!"auto".equals(b.optString("mode"))&&!"fixed".equals(b.optString("mode")))put(b,"mode","auto");
        put(p,"enemyBehavior",b);
        return p;
    }
    private static JSONArray localSpots(JSONObject p,JSONObject program){
        return sameSingleTarget(p,program)?o(p,"interactive").optJSONArray("placement"):null;
    }
    void importEnemy(String source){
        JSONObject document=parseObject(source),program=o(document,"program");
        boolean overlay=program.optBoolean("overlay");
        JSONObject p=mounted(plan(),document);
        String change=overlay?"保留当前敌方阶段，替换独立行动。":localSpots(plan(),program)!=null?
                "替换现有敌人和行动，保留同一目标的交互位置。":"替换现有敌人、行动和坐标设置。";
        confirm(overlay?"应用独立行动方案？":"更换敌人蓝图？",summary(document)+"\n"+change+
                (mode()==0?"\n将启用自主行为。":""),"校验并应用",()->lab.checked(p,null));
    }
}
