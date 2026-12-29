package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;

import static cn.rotationlab.mobile.J.*;

/** Material edits are staged separately from plans and from the temporary shopping list. */
final class Materials extends Panel {
    private static final String[] TYPES={"owned","reserved","expected"};
    private static final String[] NAMES={"已有","已预留","预计获得"};
    private final Inventory inventory;
    private final boolean demo,practice;
    private final JSONObject original;
    private final Sheet panel;
    private JSONObject balances=obj();
    private JSONObject state,materials,options=obj("craft",false),cost=obj();
    private boolean edited;

    Materials(Lab lab,Inventory inventory,JSONObject source,boolean demo){
        super(lab);
        this.inventory=inventory;
        this.demo=demo;
        this.practice=inventory.sample;
        original=source;
        state=source;
        panel=new Sheet(demo?"材料练习":practice?"练习背包 · 材料账本":"材料账本");
    }
    void show(){
        lab.request(obj("cmd","inventory","op","materials"),"读取材料目录…",value->{
            materials=(JSONObject)value;
            if(demo){
                cost=obj("Mora",650000,"MysticEnhancementOre",60,"PhilosophiesOfBallad",6);
                put(options,"craft",true);
            }
            refresh();
            panel.show();
        });
    }
    private String nameOf(String key){
        JSONArray data=a(materials,key);
        return data.length()>0?str(data,0):key;
    }
    private JSONObject line(String key){return o(balances,key);}
    private void indexMaterials(){
        balances=obj();
        JSONArray items=a(state,"items");
        for(int i=0;i<items.length();i++){
            JSONObject item=at(items,i);
            if(!"materials".equals(item.optString("kind"))||item.optBoolean("missing"))continue;
            String key=item.optString("key");
            JSONObject values=line(key);
            put(values,item.optString("state"),item.opt("count"));put(balances,key,values);
        }
    }
    static String available(JSONObject line){
        if(line.isNull("owned")||(line.has("reserved")&&line.isNull("reserved")))return "待核实";
        return ""+Math.max(0,line.optLong("owned")-line.optLong("reserved",0));
    }
    private String description(JSONObject row){
        return "已有 "+str(row,"owned","未知")+" · 预留 "+str(row,"reserved",row.has("reserved")?"未知":"0")+
                (row.has("expected")?" · 预计 "+str(row,"expected","未知"):"");
    }
    private void refresh(){
        LinearLayout body=panel.body;
        body.removeAllViews();panel.footer.removeAllViews();
        if(demo)add(body,warn("独立材料练习。关闭后丢弃本次清单，不写入个人背包或练习背包。"));
        add(body,note("已有数量扣除预留后可用。预计获得仅供参考。预算只作试算，不会消耗库存。"));
        Set<String> selected=new LinkedHashSet<>(keys(cost));
        indexMaterials();
        selected.addAll(keys(balances));
        section(body,"材料记录","查找或添加",()->find(false));
        if(selected.isEmpty())add(body,note("查找材料，填写已有数量和本次需求。也可从背包导入材料清单。"));
        int n=0;
        for(String key:selected){
            if(++n>12)break;
            JSONObject values=line(key);
            add(body,item(nameOf(key)+(cost.has(key)?" · 需 "+cost.optLong(key):""),description(values),
                    "可用 "+available(values),()->editLine(key)));
            divider(body);
        }
        if(selected.size()>12)add(body,button("查看全部 "+selected.size()+" 种",()->find(true)));
        add(body,item("合成与预算",options.optBoolean("craft")?"允许低阶合成 · 计入摩拉":"只按现有库存",
                options.has("moraLimit")?"上限 "+options.optString("moraLimit"):"无上限",this::settings));
        if(cost.length()>0)add(body,soft("清空本次需求",()->{cost=obj();refresh();}));
        if(edited&&!demo){
            add(body,note("数量更改尚未保存。关闭会放弃更改。本次需求不随库存保存。"));
            flex(panel.footer,button("保存库存",this::save));
            gap(panel.footer,6);
        }
        flex(panel.footer,primary("核算缺口",this::estimate));
    }
    private void find(boolean activeOnly){
        List<Choice> rows=new ArrayList<>();
        for(String key:keys(materials)){
            JSONObject values=line(key);
            if(activeOnly&&values.length()==0&&!cost.has(key))continue;
            rows.add(new Choice(key,nameOf(key)+(cost.has(key)?" · 需 "+cost.optLong(key):""),
                    str(a(materials,key),2)+(values.length()==0?"":" · 可用 "+available(values))));
        }
        pick("查找材料",rows,"",this::editLine);
    }
    private void settings(){
        Form form=new Form("合成与预算",options);
        form.check("craft","允许低阶材料合成",false);
        form.number("moraLimit","摩拉上限 · 不限留空",0,Integer.MAX_VALUE,true,true);
        form.hint("合成会占用低阶材料和摩拉。材料按清单顺序分配。");
        form.save("确认设置",value->{options=value;refresh();});
    }
    private void editLine(String key){
        JSONObject previous=line(key);
        JSONObject draft=cloneObj(previous);
        for(String t:TYPES)if(draft.isNull(t))draft.remove(t);
        if(cost.has(key))put(draft,"need",cost.opt(key));
        Form f=new Form(nameOf(key),draft);
        f.number("need","本次需求",0,Integer.MAX_VALUE,true,true);
        f.hint("清空需求或填 0 可取消这一项。");
        f.group("库存快照");
        for(int i=0;i<TYPES.length;i++)f.number(TYPES[i],NAMES[i],0,Integer.MAX_VALUE,true,true);
        f.hint("已有、预留和预计填总数。清空原有数字表示数量未知。确定没有时请填 0。");
        f.save("加入清单",v->{
            String date=new SimpleDateFormat("yyyy-MM-dd",Locale.ROOT).format(new Date());
            StringBuilder csv=new StringBuilder("key,count,state,date,source\n");
            for(String t:TYPES){
                if(v.has(t)?v.optLong(t)==previous.optLong(t,-1):previous.isNull(t))continue;
                csv.append(key).append(',').append(v.optString(t,"")).append(',').append(t)
                        .append(',').append(date).append(",补录\n");
            }
            Runnable apply=()->{
                if(v.optLong("need")>0)put(cost,key,v.opt("need"));else cost.remove(key);
                refresh();
            };
            if(csv.indexOf("\n")!=csv.length()-1)stage(csv.toString(),date,obj("repeat",true),apply);
            else apply.run();
        });
    }
    private void stage(String csv,String date,JSONObject opts,Runnable done){
        JSONObject q=obj("cmd","inventory","op","preview","files",arr(obj("text",csv)),
                "time",date,"options",opts,"state",state);
        lab.request(q,"检查材料更改…",value->{
            JSONObject response=(JSONObject)value;
            if(response.optInt("reviewCount")>0){
                if(opts.has("decisions"))throw new IllegalArgumentException("存在冲突，请从背包菜单核对库存。");
                JSONObject decisions=obj();
                StringBuilder messages=new StringBuilder();
                JSONArray rows=a(response,"rows");
                for(int i=0;i<rows.length();i++){
                    JSONObject row=at(rows,i);
                    if(!"复核".equals(row.optString("status")))continue;
                    messages.append(o(row,"item").optString("name")).append(" · ").append(row.optString("reason")).append('\n');
                    put(decisions,row.optString("token"),"accept");
                }
                put(opts,"decisions",decisions);
                confirm("以本次输入更新记录？",messages.toString(),"暂存更改",()->stage(csv,date,opts,done));
                return;
            }
            if(!response.has("state"))throw new IllegalArgumentException("材料数量未更新，请检查记录。");
            state=o(response,"state");
            edited=true;
            done.run();
        });
    }
    private void save(){
        if(demo||!edited)return;
        if(inventory.sample!=practice||inventory.state()!=original)
            throw new IllegalArgumentException("背包已更改，请重新打开材料账本。");
        confirm("保存库存更改？",practice?"仅修改本次运行中的练习背包。":"写入本机背包，保留原有角色和装备。本次运行可从背包菜单恢复上次快照。",
                "保存",()->{panel.close();inventory.save(state,practice);});
    }
    private void estimate(){
        if(cost.length()==0){find(false);return;}
        lab.request(obj("cmd","mobile-budget","state",state,"cost",cost,"options",options),
                "核算需求和合成成本…",value->payment((JSONObject)value));
    }
    void payment(JSONObject bill){
        if(materials==null){
            lab.request(obj("cmd","inventory","op","materials"),"读取材料目录…",value->{
                materials=(JSONObject)value;
                payment(bill);
            });
            return;
        }
        Sheet s=new Sheet("材料核算");
        if(bill.optBoolean("ok"))add(s.body,note("可用库存能满足这份清单。"));
        else add(s.body,warn("尚有缺口或数量待核实。未知数量不会当作已有材料。"));
        JSONArray lines=a(bill,"lines");
        for(int i=0;i<lines.length();i++){
            JSONObject entry=at(lines,i);
            String gap=str(entry,"gap","未知");
            String text="需 "+entry.optString("need")+" · 可用 "+str(entry,"available","未知")+" · 预留 "+str(entry,"held","未知");
            if(entry.optInt("made")>0)text+="\n合成 "+entry.optInt("made");
            add(s.body,item(entry.optString("name"),text,"0".equals(gap)?"足够":"缺 "+gap,null));
            divider(s.body);
        }
        JSONArray crafts=a(bill,"crafts");
        if(crafts.length()>0)add(s.body,title("计划合成"));
        for(int i=0;i<crafts.length();i++){
            JSONObject c=at(crafts,i);
            add(s.body,note(nameOf(c.optString("low"))+" × "+c.optInt("count")+" → "+nameOf(c.optString("key"))+
                    " × "+c.optInt("qty")+" · 摩拉 "+c.optInt("mora")));
        }
        JSONArray xp=a(bill,"experience");
        if(xp.length()>0)add(s.body,title("分段经验"));
        for(int i=0;i<xp.length();i++){
            JSONObject x=at(xp,i);
            pair(s.body,("weapon".equals(x.optString("kind"))?"武器":"角色")+" "+x.optInt("from")+" → "+x.optInt("to"),
                    x.optBoolean("unknown")?"待核实":"经验缺口 "+x.optLong("uncovered"));
        }
        add(s.body,note("核算不会扣减任何库存。"));
        flex(s.footer,button("导出明细",()->host.export("材料预算.json",pretty(bill))));
        s.show();
    }
}
