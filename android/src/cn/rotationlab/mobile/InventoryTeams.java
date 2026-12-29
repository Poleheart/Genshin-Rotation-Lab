package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.function.Consumer;

import static cn.rotationlab.mobile.J.*;

/** Independent party snapshots, a single pool of physical items and one candidate budget. */
final class InventoryTeams extends Panel {
    private static final String[] GROUPS={"now","upgrade","need","risk"};
    private static final String[] GROUP_NAMES={"当前可用","可培养","材料不足","门槛未达"};
    private final Inventory inventory;
    private final List<Lineup> teams=new ArrayList<>();
    private final Map<String,JSONObject> byId=new HashMap<>(), equipped=new HashMap<>(), profiles=new HashMap<>();
    private JSONObject stock,options;
    private Sheet editor;
    private boolean demo,sample;
    private String original;

    private static final class Lineup {
        final JSONObject plan;
        final Map<Integer,JSONObject> roles=new HashMap<>();
        JSONObject limit=obj();
        Lineup(JSONObject source){plan=cloneObj(source);}
        JSONArray members(){return a(plan,"team");}
        JSONObject actor(int who){return at(members(),who);}
        String title(){return plan.optString("title");}
        int end(){return (int)Math.floor(plan.optDouble("duration")*60);}
    }
    InventoryTeams(Lab lab,Inventory inventory){super(lab);this.inventory=inventory;}
    void show(){
        Sheet s=new Sheet("联合试配与材料账本");
        if(inventory.items().length()>0)
            s.option("从当前排轴试配","添加本机副本，最多四队共用同一背包",
                    ()->open(inventory.state(),arr(plan()),false));
        s.option("材料账本",inventory.sample?"练习背包 · 编辑、预留、估算缺口":"本机背包 · 编辑、预留、估算缺口",
                ()->new Materials(lab,inventory,inventory.state(),false).show());
        s.option("随包双队练习","凯亚和班尼特共用两把单手剑，直接比较两种分配",this::example);
        s.option("随包材料练习","核算已有、预留、预计和合成费用",()->load("kaeya-budget.csv",
                state->new Materials(lab,inventory,state,true).show()));
        s.body.addView(note("随包练习独立运行，不更改任何背包。"));
        s.show();
    }
    private void load(String file,Consumer<JSONObject> next){
        host.bundled("examples/"+file,raw->lab.request(obj("cmd","inventory","op","preview",
                "files",arr(obj("text",raw)),"state",obj("items",arr()),"time","2026-12-12"),
                "打开独立样例…",value->{
                    JSONObject state=o((JSONObject)value,"state");
                    if(a(state,"items").length()==0)throw new IllegalArgumentException("未能读取随包练习。");
                    next.accept(state);
                }));
    }
    private void example(){
        load("paired-swords.GOOD.json",state->
            host.bundled("examples/paired-kaeya.json",first->
                host.bundled("examples/paired-bennett.json",second->
                        open(state,arr(parseObject(first),parseObject(second)),true))));
    }
    void open(JSONObject source,JSONArray plans,boolean demo){
        this.demo=demo;sample=inventory.sample;
        stock=source;
        original=plan().toString();
        teams.clear();byId.clear();equipped.clear();profiles.clear();
        JSONArray entries=a(stock,"items");
        for(int i=0;i<entries.length();i++){
            JSONObject x=at(entries,i);
            byId.put(x.optString("id"),x);
            if(x.optBoolean("missing")||x.optBoolean("omit")||!x.optBoolean("usable",true))continue;
            if("characters".equals(x.optString("kind")))profiles.put(x.optString("key"),x);
            if(Inventory.gear(x)&&!str(x,"location","").isEmpty()){
                int slot="weapons".equals(x.optString("kind"))?5:x.optInt("slot");
                equipped.put(x.optString("location")+"|"+slot,x);
            }
        }
        long seed=plan().optLong("fixedSeed",74581);
        options=obj("seed",demo?3919:seed>0?seed:74581,"samples",1,"budget",12,
                "borrow",demo?"team":"none","stable",demo,"goal","dps","upgrades","none");
        for(int i=0;i<plans.length();i++){
            Lineup team=new Lineup(at(plans,i));
            auto(team);teams.add(team);
        }
        editor=new Sheet(demo?"双队练习":"联合试配");
        refresh();editor.show();
        if(demo)search();
    }
    private JSONObject worn(Lineup team,int who,int slot) {
        return equipped.get(Inventory.owner(team.actor(who).optString("id"))+"|"+slot);
    }
    private JSONObject current(Lineup team,int who){
        JSONArray slots=arr();
        for(int i=0;i<6;i++)if(worn(team,who,i)!=null)slots.put(i);
        boolean use=profiles.containsKey(team.actor(who).optString("id"));
        return obj("character",use,"slots",slots);
    }
    private void auto(Lineup team){
        for(int i=0;i<team.members().length();i++){
            JSONObject scanned=current(team,i);
            if(scanned.optBoolean("character")||a(scanned,"slots").length()>0)team.roles.put(i,scanned);
        }
    }
    private static List<Choice> goals(){
        return choices("dps","合计秒伤","total","合计伤害","window","指定区间伤害","wait","缩短等待");
    }
    private static List<Choice> sharing(){
        return choices("none","本人或空闲","team","试配成员互借","all","允许向队外借用");
    }
    private static List<Choice> upgrades(){
        return choices("none","现有练度","steps","下一步培养","custom","自选培养目标");
    }
    private String summary(JSONObject role){
        if(role==null)return "固定装备和练度";
        List<String> names=new ArrayList<>();
        if(role.optBoolean("character"))names.add("扫描练度");
        JSONArray slots=a(role,"slots");
        for(int i=0;i<slots.length();i++)names.add(inventory.slot(slots.optInt(i)));
        if(role.has("upgrade"))names.add("培养目标");
        return String.join(" · ",names);
    }
    private void refresh(){
        LinearLayout body=editor.body;
        body.removeAllViews();editor.footer.removeAllViews();
        if(demo)add(body,warn("仅用随包武器试配。可更改队伍门槛后重新搜索。"));
        else add(body,note((sample?"练习背包":"本机背包")+" · 默认选中扫描到的练度和已穿戴部位。点选队员可调整。仅检查所选部位的实物占用。"));
        add(body,item("搜索与借用",chosen(goals(),options.optString("goal"))+" · "+chosen(sharing(),options.optString("borrow"))+
                "\n"+chosen(upgrades(),options.optString("upgrades"))+" · 每组 "+options.optInt("samples")+" 次",
                "最多 "+options.optInt("budget")+" 组",this::settings));
        int count=0;
        for(int i=0;i<teams.size();i++){
            int index=i;
            Lineup team=teams.get(i);
            divider(body);
            section(body,"队 "+(i+1)+" · "+team.title(),"门槛",()->limit(team));
            if(team.limit.length()>0){
                JSONObject l=team.limit;
                add(body,note("最低秒伤 "+num(l.optDouble("minDps",0))+(l.has("from")?" · F"+l.optInt("from")+"–F"+
                        l.optInt("to",l.optInt("from"))+" 最低 "+num(l.optDouble("minDamage",0)):"")));
            }
            count+=team.roles.size();
            for(int k=0;k<team.members().length();k++){
                int who=k;
                JSONObject role=team.roles.get(k);
                add(body,actorLabel(item(lab.name(team.actor(k)),summary(role),role==null?"选用":"调整",()->role(team,who)),team.actor(k)));
            }
            if(!demo&&teams.size()>1)add(body,soft("移除队 "+(index+1),()->{teams.remove(index);refresh();}));
        }
        if(!demo&&teams.size()<4)add(body,button("添加另一支队伍",this::more));
        if(!demo)add(body,note("每个队员只能出现一次。未参与试配的队员保留原装备。"));
        flex(editor.footer,primary("开始试配 · "+teams.size()+" 队 "+count+" 人",this::search));
    }
    private void more(){
        Sheet s=new Sheet("添加队伍");
        s.option("从文件选择","仅在本次搜索使用",()->host.openFile(raw->addPlan(parseObject(raw))));
        JSONArray copies=a(lab.state,"plans");
        for(int i=copies.length()-1;i>=0;i--){
            JSONObject info=at(copies,i);
            s.option(info.optString("title"),info.optString("time"),()->addPlan(o(info,"plan")));
        }
        if(copies.length()==0)add(s.body,note("也可以先从方案菜单另存队伍，再从这里选择。"));
        s.show();
    }
    private void addPlan(JSONObject candidate){
        lab.request(obj("cmd","check","plan",candidate),"核对排轴…",value->{
            Lineup entry=new Lineup(candidate);
            Set<String> owners=new HashSet<>();
            for(Lineup t:teams)for(int k=0;k<t.members().length();k++)owners.add(Inventory.owner(t.actor(k).optString("id")));
            for(int k=0;k<entry.members().length();k++)if(!owners.add(Inventory.owner(entry.actor(k).optString("id"))))
                throw new IllegalArgumentException(lab.name(entry.actor(k))+" 已在另一支队伍中，请选择其他方案。");
            auto(entry);teams.add(entry);refresh();
        });
    }
    private void settings(){
        Form f=new Form("搜索与借用",options);
        f.select("goal","比较目标",goals());
        f.select("borrow","装备来源",sharing());
        f.check("allowUnknown","允许归属待确认的装备",false);
        f.check("stable","等待时间不增加，爆发次数不降低",false);
        f.integer("budget","最多尝试",1,512);
        f.integer("samples","每组样本",1,100);
        f.number("seed","随机种子",1,4294967295L,true);
        f.group("多人共用材料");
        f.select("upgrades","培养方式",upgrades());
        f.number("moraLimit","摩拉上限",0,Integer.MAX_VALUE,true,true);
        f.check("craft","允许低阶材料合成",false);
        f.hint("选择自选培养后，再点队员填写目标。试算不消耗库存。");
        f.save("保存设置",next->{options=next;refresh();});
    }
    private void limit(Lineup team){
        JSONObject initial=obj("who","-1","clock","contact","target",0);
        overlay(initial,team.limit);
        Form f=new Form(team.title()+" · 门槛",initial);
        f.number("minDps","最低秒伤",0,1e12,false,true);
        f.group("指定区间");
        f.hint("只填起点表示单帧。比较区间伤害时，每队都需指定起点。");
        f.number("from","区间起点",0,team.end(),true,true);
        f.number("to","区间终点",0,team.end(),true,true);
        f.number("minDamage","最低伤害",0,1e15,false,true);
        List<Choice> members=choices("-1","全队");
        for(int i=0;i<team.members().length();i++)members.add(new Choice(""+i,lab.name(team.actor(i)),"").colored(lab.name(team.actor(i)),lab.actorElement(team.actor(i))));
        f.select("who","伤害来源",members);
        f.integer("target","目标 · 0 为全部",0,Inversion.targetSlots(team.plan));
        f.select("clock","时间",choices("contact","命中帧","settled","结算帧"));
        add(f.body,soft("清除本队限制",()->{team.limit=obj();f.sheet.close();refresh();}));
        f.save("保存门槛",data->{
            if(!data.has("from")&&(data.has("to")||data.optDouble("minDamage",0)>0))throw new IllegalArgumentException("请填写区间起点。");
            if(data.has("to")&&data.optInt("to")<data.optInt("from"))throw new IllegalArgumentException("区间终点不能早于起点。");
            put(data,"who",data.optInt("who"));team.limit=data;refresh();
        });
    }

    private void role(Lineup team,int who){
        JSONObject selected=team.roles.get(who);
        JSONObject data=cloneObj(selected==null?current(team,who):selected);
        JSONObject profile=profiles.get(team.actor(who).optString("id"));
        JSONArray slots=a(data,"slots");
        for(int k=0;k<slots.length();k++)put(data,"s"+slots.optInt(k),true);
        Form f=new Form(lab.name(team.actor(who))+" · 试配范围",data);
        actorLabel(f.sheet.heading,team.actor(who));
        if(profile!=null)f.check("character","使用扫描练度 · 等级 "+profile.optInt("level")+" · "+profile.optInt("cons")+" 命",false);
        else f.hint("未扫描到这位队员的练度，保留排轴中的角色等级和天赋。");
        for(int i=0;i<6;i++){
            JSONObject item=worn(team,who,i);
            f.check("s"+i,inventory.slot(i)+(item==null?"":" · "+item.optString("name")),false);
        }
        f.hint("勾选部位从库存选取。其他部位保留排轴原值。");
        boolean custom="custom".equals(options.optString("upgrades"));
        if(custom){
            f.group("自选培养目标");
            f.hint("只填本次要提升的项目。角色与武器目标等级须为 20、40、50、60、70、80 或 90。");
            JSONObject upgrade=o(data,"upgrade");
            for(String key:new String[]{"level","ascend","weaponLevel","weaponAscend"})
                if(upgrade.has(key))put(f.data,key,upgrade.opt(key));
            for(int i=0;i<3;i++)if(a(upgrade,"talents").optInt(i)>0)put(f.data,"t"+i,a(upgrade,"talents").opt(i));
            if(profile!=null){
                f.number("level","角色等级",1,90,true,true);
                f.number("ascend","突破阶数",1,6,true,true);
                for(int i=0;i<3;i++)f.number("t"+i,Team.TALENTS[i]+"等级",1,10,true,true);
            }
            f.number("weaponLevel","武器等级",1,90,true,true);
            f.number("weaponAscend","武器突破阶数",1,6,true,true);
        }
        f.group("配装与循环门槛");
        List<Choice> sets=choices("","不限套装");
        sets.addAll(choices(o(catalog(),"sets")));
        f.select("set","套装",sets);
        f.select("pieces","所需件数",choices("1","1 件 · 头冠","2","2 件","4","4 件"));
        if(!data.has("pieces")){put(f.data,"pieces","2");f.refresh();}
        f.number("er","最低充能 %",0,1000,false,true);
        f.number("crit","最低暴击 %",0,1000,false,true);
        if(!team.plan.optBoolean("ignore")){
            f.number("energy","最低能量",0,500,false,true);
            f.number("frame","检测起点",0,team.end(),true,true);
            f.number("energyEvery","能量检测间隔",0,team.end(),true,true);
            f.number("bursts","最少爆发次数",0,200,true,true);
            f.number("cycle","每轮至少爆发一次 · 帧数",0,team.end(),true,true);
        }else f.hint("本队排轴忽略了爆发能量，循环门槛不可用。");
        if(selected!=null)add(f.body,danger("保持固定配装",()->{team.roles.remove(who);f.sheet.close();refresh();}));
        f.save("确认试配范围",v->{
            JSONArray chosen=arr();
            for(int i=0;i<6;i++){if(v.optBoolean("s"+i))chosen.put(i);v.remove("s"+i);}
            if(chosen.length()==0&&!v.optBoolean("character"))throw new IllegalArgumentException("请选择至少一个部位或扫描练度。");
            put(v,"slots",chosen);
            if(v.optString("set").isEmpty()){v.remove("set");v.remove("pieces");}
            else put(v,"pieces",v.optInt("pieces",2));
            JSONObject up=obj();
            if(custom){
                for(String key:new String[]{"level","ascend","weaponLevel","weaponAscend"})if(v.has(key))put(up,key,v.remove(key));
                JSONArray talents=arr();int max=0;
                for(int i=0;i<3;i++){int amount=v.optInt("t"+i);max=Math.max(max,amount);talents.put(amount);v.remove("t"+i);}
                if(max>0)put(up,"talents",talents);
                if((max>0||up.has("level")||up.has("ascend"))&&!v.optBoolean("character"))
                    throw new IllegalArgumentException("角色培养请先勾选扫描练度。");
                if((up.has("weaponLevel")||up.has("weaponAscend"))&&!strings(chosen).contains("5"))
                    throw new IllegalArgumentException("武器培养请先勾选武器。");
                if(up.length()==0)v.remove("upgrade");else put(v,"upgrade",up);
            }
            team.roles.put(who,v);refresh();
        });
    }
    private void checkSource(){
        if(!demo&&(sample!=inventory.sample||stock!=inventory.state()))
            throw new IllegalArgumentException("库存已更改，请重新打开联合试配。");
    }
    private JSONObject request(){
        checkSource();
        JSONObject opts=cloneObj(options);
        JSONArray plans=arr(),roles=arr(),names=arr(),limits=arr(),targets=arr();
        for(int i=0;i<teams.size();i++){
            Lineup team=teams.get(i);
            plans.put(team.plan);names.put(team.title());
            if(team.limit.length()>0){
                JSONObject limit=cloneObj(team.limit);put(limit,"team",i);limits.put(limit);
            }
            if("window".equals(opts.optString("goal"))&&!team.limit.has("from"))
                throw new IllegalArgumentException("请先在队 "+(i+1)+" 门槛中填写区间起点。");
            if(team.plan.optBoolean("ignore")&&(opts.optBoolean("stable")||"wait".equals(opts.optString("goal"))))
                throw new IllegalArgumentException("队 "+(i+1)+" 已忽略爆发能量，请关闭稳定要求或更换目标。");
            for(int j=0;j<team.members().length();j++){
                if(!team.roles.containsKey(j))continue;
                JSONObject role=cloneObj(team.roles.get(j));
                JSONObject target=role.optJSONObject("upgrade");role.remove("upgrade");
                if(target!=null){put(target,"role",i+"."+j);targets.put(target);}
                put(role,"team",i);put(role,"who",j);
                roles.put(role);
            }
        }
        if(roles.length()==0)throw new IllegalArgumentException("请点选至少一位试配队员。");
        if("custom".equals(opts.optString("upgrades"))){
            if(targets.length()==0)throw new IllegalArgumentException("请点队员填写培养目标。");
            put(opts,"targets",targets);
        }
        put(opts,"teamNames",names);put(opts,"roles",roles);
        if(limits.length()>0)put(opts,"limits",limits);
        return obj("cmd","inventory","op","trial","state",stock,"plans",plans,"options",opts);
    }
    private void search(){
        JSONObject q=request();
        lab.request(q,"正在核对跨队占用并试算…",value->candidates(q,(JSONObject)value));
    }
    private String combined(JSONObject outcome){
        String key=options.optString("goal");
        return chosen(goals(),key)+" "+num(outcome.optDouble(key))+("wait".equals(key)?" 秒":"");
    }
    private String perTeam(JSONObject outcome){
        List<String> labels=new ArrayList<>();
        JSONArray rows=a(outcome,"teams");
        String key=options.optString("goal");
        for(int i=0;i<rows.length();i++)labels.add("队 "+(i+1)+" · "+num(at(rows,i).optDouble(key)));
        return String.join("    ",labels);
    }
    private void candidates(JSONObject q,JSONObject result){
        Sheet s=new Sheet(demo?"双队练习结果":"联合试配结果");
        LinearLayout body=s.body;
        JSONObject stats=o(result,"stats"),base=o(result,"base");
        add(body,title("基准"+combined(base)),note(perTeam(base)),
                note("已测 "+stats.optInt("assessed")+" 组 · 排除装备占用冲突 "+stats.optInt("conflicts")+" 次"));
        if(!stats.optBoolean("complete"))add(body,warn("本次未遍历全部组合。结果仅限已测候选。"));
        if(demo)add(body,note("原排轴都使用了西风剑，背包里只有一把。候选会给每队分配不同的剑。点选候选核对归属和换装顺序。"));
        else add(body,note("基准使用各队原有配装。候选会检查所选部位的背包占用。"));
        boolean any=false;
        for(int j=0;j<GROUPS.length;j++){
            JSONArray rows=a(o(result,"groups"),GROUPS[j]);
            if(rows.length()==0)continue;
            add(body,title(GROUP_NAMES[j]));
            any=true;
            for(int i=0;i<rows.length();i++){
                JSONObject row=at(rows,i),out=o(row,"outcome");
                String label=combined(out);
                String desc=perTeam(out)+"\n换装 "+a(row,"order").length()+" 步 · 培养 "+a(row,"requests").length()+" 人";
                add(body,item(label,desc,"复核",()->verify(q,row,s)));
            }
        }
        if(!any)add(body,warn("没有找到可用组合。请核对装备占用、选定部位和借用范围。"));
        if(stats.optInt("errors")>0)add(body,warn(stats.optInt("errors")+" 个候选计算失败，请核对等级和培养目标。"));
        add(body,soft("查看搜索统计",()->details("搜索统计",pretty(stats))));
        flex(s.footer,button("调整条件",s::close));
        s.show();
    }

    private String itemName(String id){
        JSONObject item=byId.get(id);
        return item==null?"空位":inventory.itemName(item);
    }
    private void verify(JSONObject q,JSONObject candidate,Sheet list){
        checkSource();
        JSONObject check=obj("cmd","inventory","op","verify","candidate",candidate,
                "plans",q.opt("plans"),"options",q.opt("options"),"state",stock);
        lab.request(check,"按原种子复算全部队伍…",value->report((JSONObject)value,list));
    }
    private String participant(String ref){
        String[] positions=ref.split("\\.");
        if(positions.length!=2)return ref;
        int index=Integer.parseInt(positions[0]);
        return "队 "+(index+1)+" · "+lab.name(teams.get(index).actor(Integer.parseInt(positions[1])));
    }
    private void report(JSONObject result,Sheet list){
        Sheet s=new Sheet("联合复核");
        LinearLayout body=s.body;
        JSONObject row=o(result,"row"),out=o(row,"outcome"),base=o(result,"base");
        JSONArray plans=a(result,"plans"),swaps=a(row,"swaps"),order=a(row,"order"),losses=a(out,"losses");
        boolean canUse=result.optBoolean("applicable")&&plans.length()==teams.size();
        add(body,title(combined(out)),note("原"+combined(base)+" · 每组 "+options.optInt("samples")+" 次 · 种子 "+options.optLong("seed")));
        if(!canUse)add(body,warn("材料不足或门槛未达，只可查看。"));
        if(order.length()==0)add(body,note("现有装备归属符合本候选，无需换装。"));
        else{
            add(body,title("换装顺序"));
            for(int i=0;i<order.length();i++){
                JSONObject step=at(order,i);
                String sender=inventory.person(str(step,"from",null));
                String target=inventory.person(step.optString("owner"));
                String move=sender+" → "+target;
                if(!step.isNull("displaced"))move+="\n换下 "+itemName(step.optString("displaced"));
                add(body,item((i+1)+" · "+itemName(step.optString("id")),move,"",null));
                if(!step.optString("review").isEmpty())add(body,warn("需核实来源或原装备者的替换武器。"));
            }
        }
        for(int i=0;i<teams.size();i++){
            int index=i;
            Lineup team=teams.get(i);
            JSONObject before=at(a(base,"teams"),i),after=at(a(out,"teams"),i);
            divider(body);
            add(body,title("队 "+(i+1)+" · "+team.title()));
            pair(body,"秒伤",num(before.optDouble("dps"))+" → "+num(after.optDouble("dps")));
            pair(body,"累计伤害",num(before.optDouble("total"))+" → "+num(after.optDouble("total")));
            pair(body,"能量等待",num(before.optDouble("wait"))+" → "+num(after.optDouble("wait"))+" 秒");
            if(o(after,"range").optBoolean("active"))pair(body,"区间伤害",num(before.optDouble("window"))+" → "+num(after.optDouble("window")));
            if(!after.isNull("first"))pair(body,"首个差异","F"+after.optInt("first"));
            for(int j=0;j<swaps.length();j++){
                JSONObject swap=at(swaps,j);
                if(swap.optInt("team")!=i)continue;
                if(canUse)Inventory.tagSwap(at(plans,i),swap,byId.get(swap.optString("id")));
                actorLabel(pair(body,lab.name(team.actor(swap.optInt("who"))),itemName(swap.optString("id"))),team.actor(swap.optInt("who")));
            }
            add(body,soft("查看队员循环",()->actors(team,a(after,"actors"))));
            if(canUse){
                JSONObject plan=at(plans,i);
                add(body,rowButtons(button("导出队 "+(i+1),()->host.export(team.title()+".json",pretty(plan))),
                        button("使用队 "+(i+1),()->apply(plan,index,list,s))));
            }
        }
        if(losses.length()>0){
            List<Choice> labels=choices("dps","秒伤","window","区间伤害","wait","等待","crit","暴击","er","充能",
                    "cycle","每轮爆发","bursts","爆发次数","energy","元素能量");
            add(body,title("未达到的条件"));
            for(int i=0;i<losses.length();i++){
                JSONObject miss=at(losses,i);
                String target=miss.has("role")?participant(miss.optString("role")):"队 "+(miss.optInt("team")+1);
                String frame=miss.has("frame")?" · F"+miss.optInt("frame"):"";
                add(body,warn(target+" · "+chosen(labels,miss.optString("kind"))+frame+"\n实测 "+num(miss.optDouble("value"))+
                        " · 门槛 "+num(miss.optDouble("need"))));
            }
        }
        JSONArray purchases=a(row,"requests");
        if(purchases.length()>0){
            List<Choice> steps=choices("skill","战技","burst","爆发","auto","普攻","level","等级","ascension","突破",
                    "weaponLevel","武器等级","weaponAscension","武器突破");
            add(body,title("培养变化"));
            for(int i=0;i<purchases.length();i++){
                JSONObject upgrade=at(purchases,i);
                add(body,note(participant(upgrade.optString("role"))));
                JSONArray changes=a(upgrade,"steps");
                for(int j=0;j<changes.length();j++){
                    JSONObject step=at(changes,j);
                    pair(body,chosen(steps,step.optString("kind")),step.optString("from")+" → "+step.optString("to"));
                }
            }
            add(body,button("查看材料核算",()->new Materials(lab,inventory,stock,demo).payment(o(row,"payment"))));
        }
        add(body,note("导出、另存和使用排轴均不会更改装备归属或扣除材料。"),
                soft("复核依据",()->details("复核依据",pretty(result))));
        if(canUse)flex(s.footer,primary("全部另存为方案副本",()->saveCopies(plans,s)));
        s.show();
    }
    private void actors(Lineup team,JSONArray rows){
        Sheet s=new Sheet("循环与属性");
        for(int i=0;i<rows.length();i++){
            JSONObject actor=at(rows,i);
            add(s.body,actorLabel(title(lab.name(team.actor(i))),team.actor(i)));
            pair(s.body,"充能 / 暴击",num(actor.optDouble("er"))+"% / "+num(actor.optDouble("crit"))+"%");
            pair(s.body,"爆发次数",""+actor.optInt("bursts"));
            pair(s.body,"能量等待",num(actor.optDouble("wait"))+" 秒");
            pair(s.body,"最低检测能量",num(actor.optDouble("energy"))+" · F"+actor.optInt("energyFrame"));
            pair(s.body,"检测次数",""+actor.optInt("energyChecks"));
        }
        s.show();
    }
    private void apply(JSONObject plan,int index,Sheet list,Sheet detail){
        checkSource();
        if(!original.equals(plan().toString()))throw new IllegalArgumentException("草稿已变更，请重新试配。");
        confirm("使用队 "+(index+1)+" 的排轴？","按复核时的装备、样本数和随机种子替换当前草稿。可以撤销，背包不变。",
                "使用排轴",()->lab.checked(cloneObj(plan),()->{
                    detail.close();list.close();editor.close();lab.openPage(0);toast("已使用排轴，背包未变。");
                }));
    }
    private void saveCopies(JSONArray plans,Sheet detail){
        checkSource();
        confirm("另存 "+plans.length()+" 个副本？","新副本会带上本次装备、样本数和种子。原有方案和背包不变。",
                "全部另存",()->{
            JSONArray copies=a(lab.state,"plans");
            int count=copies.length();
            String time=new SimpleDateFormat("yyyy-MM-dd HH:mm",Locale.ROOT).format(new Date());
            for(int i=0;i<plans.length();i++){
                JSONObject plan=cloneObj(at(plans,i));
                String title="试配 "+(i+1)+" · "+plan.optString("title");
                if(title.length()>60)title=title.substring(0,Character.isHighSurrogate(title.charAt(59))?59:60);
                put(plan,"title",title);
                copies.put(obj("title",title,"plan",plan,"time",time));
            }
            if(lab.state.toString().getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT){
                while(copies.length()>count)copies.remove(copies.length()-1);
                throw new IllegalArgumentException("本机方案容量不足，请分别导出。");
            }
            lab.save(()->{detail.close();toast("已另存 "+plans.length()+" 个排轴副本");});
        });
    }
}
