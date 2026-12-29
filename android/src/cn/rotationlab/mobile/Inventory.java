package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Date;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.LinkedHashSet;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

/** Private real inventory and in-memory practice inventory never share an import destination. */
final class Inventory extends Panel {
    static final String FORMAT="rotationlab/mobile-inventory";
    static final String[] KINDS={"characters","weapons","artifacts","materials"};
    static final String[] LABELS={"角色","武器","圣遗物","材料"};
    JSONObject personal,practice,previous;
    boolean sample;
    Inventory(Lab lab){super(lab);}
    JSONObject state(){return sample?practice:personal;}
    JSONArray items(){return a(state(),"items");}
    String slot(int slot){return slot==5?"武器":str(a(catalog(),"parts"),slot);}
    static String owner(String key){return key.matches("^(?:aether|lumine|traveler)(anemo|geo|electro|dendro|hydro|pyro|cryo)?$")?"traveler":key;}
    static String kind(String key) {
        int index=Arrays.asList(KINDS).indexOf(key);
        return index<0?key:LABELS[index];
    }
    static boolean gear(JSONObject item){
        String kind=item.optString("kind");
        return "weapons".equals(kind)||"artifacts".equals(kind);
    }
    String person(String id){
        if(id==null)return "归属未知";
        if(id.isEmpty())return "空闲";
        if("traveler".equals(id))return "旅行者";
        return str(lab.people.get(id),"name",id);
    }
    String itemName(JSONObject item){
        String kind=item.optString("kind");
        String name=item.optString("name",item.optString("key","未知"));
        if("artifacts".equals(kind))return name+" · "+slot(item.optInt("slot"))+" +"+item.optInt("level");
        if("materials".equals(kind))return name+" × "+item.optString("count",item.optString("amount"));
        if("characters".equals(kind)&&CharacterGrid.Entry.integer(item,"level",1,100)<0)return name+" · 等级未知";
        return name+" · 等级 "+item.optInt("level");
    }
    static String stockLabel(JSONObject item){
        String state=item.optString("state");
        return "reserved".equals(state)?"已预留":"expected".equals(state)?"预计获得":"已有";
    }
    String info(JSONObject item) {
        List<String> parts=new ArrayList<>();
        if("materials".equals(item.optString("kind")))parts.add(stockLabel(item)+" · "+item.optString("category","材料"));
        if(gear(item))parts.add(person(str(item,"location",null)));
        if(item.has("star"))parts.add(item.optInt("star")+" 星");
        if(item.has("main"))parts.add(lab.stat(item.optString("main"))+" "+item.optString("value"));
        if("characters".equals(item.optString("kind"))){
            int c=CharacterGrid.Entry.integer(item,"cons",0,6);
            parts.add(c<0?"命座未知":c+" 命");
        }else if(item.has("cons"))parts.add(item.optInt("cons")+" 命");
        if(item.has("refine"))parts.add("精炼 "+item.optInt("refine"));
        if(item.optBoolean("lock"))parts.add("已锁定");
        if(item.optBoolean("pinned"))parts.add("禁止拆借");
        if(item.optBoolean("omit"))parts.add("忽略");
        if(item.optBoolean("missing"))parts.add("本次未扫描到");
        if(!str(item,"reserve","").isEmpty())parts.add("预留给 "+item.optString("reserve"));
        return String.join(" · ",parts);
    }
    static void validateState(JSONObject state){
        JSONArray rows=state.optJSONArray("items");
        if(rows==null)throw new IllegalArgumentException("背包缺少物品清单。");
        java.util.Set<String> ids=new java.util.HashSet<>();
        for(int i=0;i<rows.length();i++){
            JSONObject item=at(rows,i);
            String id=str(item,"id","");
            if(!Arrays.asList(KINDS).contains(item.optString("kind"))||id.isEmpty()||!ids.add(id))
                throw new IllegalArgumentException("背包第 "+(i+1)+" 项无效，或编号与其他记录重复。");
        }
    }
    private final List<Runnable> waiting=new ArrayList<>();
    void show(){ready(this::menu);}
    void ready(Runnable action){
        if(personal!=null){action.run();return;}
        waiting.add(action);
        if(waiting.size()!=1)return;
        host.files.inventory.read(Inventory::validateState,data->{
            loaded(data==null?obj("items",arr()):data);
        },reason->{
            loaded(obj("items",arr()));
            alert("旧背包无法读取","已保留原件，本次使用独立背包。可以从本机背包导出待修复的旧文件，或导入先前的备份。\n\n"+reason);
        });
    }
    private void loaded(JSONObject data){
        List<Runnable> callbacks=new ArrayList<>(waiting);
        waiting.clear();
        if(host.isDestroyed()||host.isFinishing())return;
        personal=data;
        for(Runnable callback:callbacks)run(callback);
    }
    void menu(){
        Sheet s=new Sheet(sample?"练习背包":"本机背包");
        if(sample)s.body.addView(warn("练习记录仅在本次运行有效，和个人背包分开。应用配装会更改当前草稿，可撤销。"));
        if(items().length()==0)s.body.addView(note("选择 GOOD、兼容扫描结果或材料清单。先预览再写入本机，不会读取账号、云端和其他文件。"));
        if(!sample&&host.files.inventory.hasDamaged())
            s.option("导出待修复的旧背包","保留原始字节和旧物品清单",()->host.exportDamaged(host.files.inventory,"旧背包"));
        if(!sample){
            Accounts accounts=new Accounts(lab);
            s.option(host.files.account(),"角色同步和练度库共用此背包 · 点此切换",()->accounts.choose(null));
            s.option("我的角色","从已存或已扫描配装直接入队",()->new QuickRoster(lab).show(-1));
            s.option("导入背包文件","预览变化和复核项",()->accounts.open(Accounts.INVENTORY,-1));
        }
        s.option(sample?"回到个人背包":"试用随包背包",sample?"当前练习记录留在内存":"独立样例 · 凯亚与班尼特",()->{
            if(sample){sample=false;menu();}
            else if(practice!=null){sample=true;menu();}
            else host.bundled("examples/swap-one.GOOD.json",raw->preview(raw,true,obj()));
        });
        s.option("联合试配与材料账本","多队共用装备、双队练习、预留与缺口",()->new InventoryTeams(lab,this).show());
        if(sample)s.option("打开配套排轴","凯亚与班尼特 · 可配合扫描记录试穿",()->host.bundled("examples/equipped-plan.json",raw->lab.library.preview(parseObject(raw))));
        if(items().length()>0){
            boolean characters=false,equipment=false;
            for(int i=0;i<items().length();i++){
                JSONObject item=at(items(),i);
                if(item.optBoolean("missing"))continue;
                if("characters".equals(item.optString("kind")))characters=true;
                if(gear(item))equipment=true;
            }
            if(characters)s.option("按扫描配装排轴","选择一名角色，带入练度和实际装备",this::equipped);
            if(characters||equipment)s.option("搜索背包试配","固定种子估算、检查占用和循环",this::trialMenu);
            for(int i=0;i<KINDS.length;i++){
                String key=KINDS[i];int count=0;
                for(int j=0;j<items().length();j++)if(key.equals(at(items(),j).optString("kind")))count++;
                if(count>0)s.option(LABELS[i]+" · "+count,"搜索并查看详情",()->browse(key));
            }
            s.option("导出清单 CSV","本机资料清单，含佩戴人与标记",()->lab.request(obj("cmd","inventory","op","csv","state",state()),
                    "生成清单…",value->host.export("背包清单.csv",((JSONObject)value).optString("text"))));
            String uid=sample?"":host.files.uid;
            s.option("备份当前背包","含导入编号和限制"+(uid.isEmpty()?"":"，明文包含 UID "+uid),()->host.export("背包.inventory.json",
                    Accounts.tagged(obj("format",FORMAT,"version",1,"state",state()),uid).toString()));
        }
        if(!sample&&previous!=null)s.option("恢复上次背包","最近一次写入前的快照，仅本次运行有效",()->confirm(
                "恢复之前的背包？","本次导入或标记更改会撤销。","恢复",()->save(previous,false)));
        s.show();
    }
    void save(JSONObject value,boolean sampleData){save(value,sampleData,null);}
    void save(JSONObject value,boolean sampleData,Set<String> imported){
        if(sampleData){practice=value;sample=true;menu();return;}
        validateState(value);
        host.files.inventory.write(value.toString(),()->{
            if(host.isDestroyed())return;
            previous=personal;personal=value;sample=false;
            toast("本机背包已保存");
            if(imported!=null&&!imported.isEmpty())new QuickRoster(lab).show(-1,imported,CharacterGrid.SCAN);
            else menu();
        });
    }
    static Set<String> importedCharacters(JSONObject value,JSONArray changes){
        Set<String> changed=new LinkedHashSet<>(),result=new LinkedHashSet<>();
        if(changes!=null)for(int i=0;i<changes.length();i++)changed.add(at(changes,i).optString("id"));
        JSONArray items=a(value,"items");
        for(int i=0;i<items.length();i++){
            JSONObject x=at(items,i);
            if((changes==null||changed.contains(x.optString("id")))&&!x.optBoolean("missing")&&"characters".equals(x.optString("kind")))
                result.add(x.optString("key"));
        }
        return result;
    }

    void preview(String raw,boolean demo,JSONObject options){
        if(!demo){
            Accounts.Header info=Accounts.inspect(raw);
            Accounts.checkTarget(info.uid,host.files.uid);
            if(FORMAT.equals(info.format)){restoreBackup(parseObject(raw));return;}
        }
        previewScan(raw,demo,options);
    }
    void restoreBackup(JSONObject backup){
        JSONObject future=o(backup,"state");
        if(!FORMAT.equals(backup.optString("format"))||backup.optInt("version")!=1||future.optJSONArray("items")==null)
            throw new IllegalArgumentException("不是有效的安卓背包备份。");
        validateState(future);
        confirm("恢复背包备份？",host.files.account()+"的 "+a(personal,"items").length()+" 项将替换为备份中的 "+a(future,"items").length()+" 项。建议先备份当前背包。","恢复",
                ()->save(future,false,importedCharacters(future,null)));
    }
    void previewScan(String raw,boolean demo,JSONObject options){
        if(!demo&&!host.files.uid.isEmpty())put(options,"uid",host.files.uid);
        JSONObject before=demo?obj("items",arr()):personal;
        String date=new SimpleDateFormat("yyyy-MM-dd",Locale.ROOT).format(new Date());
        JSONObject q=obj("cmd","inventory","op","preview","files",arr(obj("text",raw)),"state",before,"options",options,"time",date);
        lab.request(q,"正在核对扫描记录…",value->{
            JSONObject preview=(JSONObject)value,counts=o(preview,"counts");
            Sheet s=new Sheet(demo?"样例预检":"导入预检");
            if(!demo)s.body.addView(title("导入到"+host.files.account()));
            for(String key:keys(counts))pair(s.body,key,counts.optString(key));
            int unresolved=preview.optInt("reviewCount");
            if(unresolved>0)s.body.addView(warn(unresolved+" 项需要核对。仅保存已确认的记录，其他项将跳过。"));
            if(preview.has("travelerNotice"))s.body.addView(note(preview.optString("travelerNotice")));
            s.option("查看预检明细","可跳过或复核指定记录",()->previewRows(raw,demo,options,a(preview,"rows")));
            int changes=a(o(preview,"batch"),"changes").length();
            if(preview.has("state")&&changes>0){
                JSONObject future=o(preview,"state");
                Set<String> actors=importedCharacters(future,a(o(preview,"batch"),"changes"));
                if(!demo&&!actors.isEmpty())s.body.addView(note("保存后可直接从 "+actors.size()+" 位新增或更新的角色中选人入队。"));
                s.submit(demo?"打开练习背包":"确认 "+changes+" 项变化",()->save(future,demo,actors));
            }
            else s.body.addView(note("没有可以保存的变化。"));
            s.show();
        });
    }
    void previewRows(String text,boolean demo,JSONObject options,JSONArray rows){
        List<Choice> choices=new ArrayList<>();
        for(int i=0;i<rows.length();i++){
            JSONObject row=at(rows,i),item=o(row,"item");
            String description=row.optString("reason",row.optString("note",info(item)));
            choices.add(new Choice(""+i,row.optString("status")+" · "+itemName(item),description,row.optString("path")).art(Art.gear(item),GearRank.inventory(lab,item)));
        }
        pick("预检明细",choices,"",key->{
            JSONObject row=at(rows,Integer.parseInt(key));
            String token=row.optString("token");
            Sheet s=new Sheet(row.optString("status"));
            Consumer<String> decision=v->{
                JSONObject d=o(options,"decisions");put(d,token,v);put(options,"decisions",d);previewScan(text,demo,options);
            };
            if(!token.isEmpty()){
                s.option("跳过这项","重新预检，无写入",()->decision.accept("skip"));
                if("复核".equals(row.optString("status"))){
                    if(gear(o(row,"item")))s.option("确认新实例","仅用于确属另一件实物时",()->decision.accept("new"));
                    else s.option("确认这条记录","使用所选快照重新预检",()->decision.accept("accept"));
                    for(String candidate:strings(a(row,"candidates"))){
                        JSONObject existing=find(candidate);
                        s.option("关联 "+itemName(existing),info(existing),()->decision.accept("link:"+candidate));
                    }
                }
            }
            s.body.addView(fixed(pretty(row)));
            s.show();
        });
    }
    JSONObject find(String id){
        for(int i=0;i<items().length();i++){
            JSONObject item=at(items(),i);
            if(id.equals(item.optString("id")))return item;
        }
        return obj();
    }
    void browse(String kind) {
        if("characters".equals(kind)){
            new CharacterGrid(lab,-1,CharacterGrid.SCAN,true,index->itemDetails(kind,index)).show();
            return;
        }
        List<Choice> options=new ArrayList<>();
        for(int i=0;i<items().length();i++){
            JSONObject item=at(items(),i);
            if(kind.equals(item.optString("kind")))options.add(new Choice(""+i,itemName(item),info(item),item.optString("key")).art(Art.gear(item),GearRank.inventory(lab,item)));
        }
        pick("查找"+kind(kind),options,"",value->itemDetails(kind,Integer.parseInt(value)));
    }
    void itemDetails(String kind,int index){
            JSONObject item=at(items(),index);
            Sheet s=new Sheet(itemName(item));
            LinearLayout details=Art.prepend(this,item(itemName(item),info(item),"",null),Art.gear(item),54,GearRank.inventory(lab,item));
            if("characters".equals(kind)){
                String actorName=str(item,"name",item.optString("key"));
                String element=str(lab.people.get(item.optString("key")),"el",item.optString("element"));
                QuickRoster.tint(s.heading,actorName,element);
                Elements.tone(details,actorName,element);
            }
            s.body.addView(details);
            if(gear(item)){
                s.option("试配限制","预留、忽略和禁止拆借",()->restrictions(index));
            }
            if("characters".equals(kind)&&!item.optBoolean("missing"))
                s.option("按扫描配装排轴","选择本人的已穿戴装备",()->wear(item));
            if("materials".equals(kind)){
                pair(s.body,"库存性质",stockLabel(item));
                pair(s.body,"数量",item.optString("count")+" "+item.optString("unit",""));
                pair(s.body,"材料分类",item.optString("category"));
                if(item.optBoolean("missing"))s.body.addView(warn("本次未扫描到，暂不计入预算。"));
                else if("reserved".equals(item.optString("state")))s.body.addView(note("计算可用数量时从已有记录中扣除。"));
                else if("expected".equals(item.optString("state")))s.body.addView(note("预计获得的材料不会计入本次预算。"));
                else{
                    int n=item.optInt("count");
                    for(int k=0;k<items().length();k++){
                        JSONObject other=at(items(),k);
                        if(item.optString("key").equals(other.optString("key"))&&!other.optBoolean("missing")&&"reserved".equals(other.optString("state")))n-=other.optInt("count");
                    }
                    pair(s.body,"扣除预留后可用",""+Math.max(0,n));
                }
            }
            if("characters".equals(kind))pair(s.body,"基础天赋等级",String.join(" / ",strings(a(item,"talents"))));
            if("artifacts".equals(kind))for(int k=0;k<a(item,"subs").length();k++){
                JSONArray pair=row(a(item,"subs"),k);
                pair(s.body,lab.stat(str(pair,0)),str(pair,1));
            }
            pair(s.body,"记录来源",str(item,"source","未注明"));
            pair(s.body,"扫描日期",str(item,"date","未注明"));
            pair(s.body,"本机更新",str(item,"updated","未注明"));
            s.body.addView(soft("查看原始记录",()->details(itemName(item),pretty(item))));
            s.show();
    }
    void restrictions(int index){
        Form f=new Form("试配限制",at(items(),index));
        f.check("pinned","禁止拆借",false);
        f.check("omit","试配时忽略",false);
        f.text("reserve","预留给方案名称 · 留空不预留",60,false);
        f.save("保存限制",item->{
            JSONObject next=cloneObj(state());
            set(a(next,"items"),index,item);
            save(next,sample);
        });
    }
    void equipped(){
        new CharacterGrid(lab,-1,CharacterGrid.SCAN,false,index->wear(at(items(),index))).show();
    }
    static JSONObject piece(JSONObject item){
        JSONArray subs=arr();
        for(int i=0;i<4;i++)subs.put(a(item,"subs").optJSONArray(i)==null?arr("",0):row(a(item,"subs"),i));
        JSONObject part=obj("set",item.optString("key"),"main",item.optString("main"),"value",item.opt("value"),"subs",subs);
        tag(part,item);
        return part;
    }
    // Keep only public gear metadata. No link to the originating account or inventory item.
    private static void tag(JSONObject part,JSONObject item){
        int star=GearRank.explicit(item);
        if(star==0)return;
        put(part,"star",star);
        int level=item.optInt("level",-1);
        if(level>=0&&level<=20)put(part,"level",level);
    }
    static void tagSwap(JSONObject plan,JSONObject swap,JSONObject item){
        if(item==null||!"artifacts".equals(item.optString("kind")))return;
        int slot=swap.optInt("slot",-1);
        if(slot<0||slot>4||slot!=item.optInt("slot",-1))return;
        JSONObject part=at(a(at(a(plan,"team"),swap.optInt("who",-1)),"pieces"),slot);
        if(part.optString("set").equals(item.optString("key"))&&
                part.optString("main").equals(item.optString("main"))&&
                part.optDouble("value")==item.optDouble("value"))tag(part,item);
    }
    // The single-swap engine compares the combat-only baseline to the scan with exact object equality.
    static void comparisonPieces(JSONObject person){
        JSONArray parts=a(person,"pieces");
        for(int i=0;i<parts.length();i++){
            JSONObject part=at(parts,i);
            part.remove("star");part.remove("level");
        }
    }
    JSONObject worn(String who,int slot){
        for(int i=0;i<items().length();i++){
            JSONObject x=at(items(),i);
            if(!gear(x)||x.optBoolean("missing")||x.optBoolean("omit")||!x.optBoolean("usable",true))continue;
            int pos="weapons".equals(x.optString("kind"))?5:x.optInt("slot",-1);
            if(pos==slot&&who.equals(x.optString("location")))return x;
        }
        return null;
    }
    JSONObject profile(int who){
        for(int i=0;i<items().length();i++){
            JSONObject x=at(items(),i);
            if(!x.optBoolean("missing")&&"characters".equals(x.optString("kind"))&&actor(who).optString("id").equals(x.optString("key")))return x;
        }
        throw new IllegalArgumentException("没有找到"+name(who)+"的扫描练度。请先核对扫描文件中的角色。");
    }
    void wear(JSONObject profile){wear(profile,-1);}
    void wear(JSONObject profile,int target){wear(profile,target,false);}
    void wear(JSONObject profile,int target,boolean quick){
        String id=profile.optString("key");
        if(!lab.people.containsKey(id))throw new IllegalArgumentException("角色尚未收录，暂时不能直接带入。");
        JSONObject c=cloneObj(o(lab.people.get(id),"default"));
        boolean current=false;
        for(int i=0;i<members().length();i++)if(id.equals(actor(i).optString("id"))){
            c=cloneObj(actor(i));current=true;
        }
        String title=profile.optString("name",lab.name(c));
        Sheet s=new Sheet(title+" · 已装备");
        QuickRoster.tint(s.heading,title,lab.actorElement(c));
        List<String> warnings=scanWarnings(profile);
        if(!warnings.isEmpty())s.body.addView(warn(String.join("\n",warnings)));
        JSONObject scan=cloneObj(profile);
        List<String> unknown=new ArrayList<>();
        if(CharacterGrid.Entry.integer(scan,"level",1,100)<0){
            unknown.add("等级");put(scan,"level",c.opt("level"));
        }
        if(CharacterGrid.Entry.integer(scan,"cap",20,100)<0||scan.optInt("level")>scan.optInt("cap")){
            unknown.add("突破上限");put(scan,"cap",c.opt("cap"));
        }
        if(CharacterGrid.Entry.integer(scan,"cons",0,6)<0){
            unknown.add("命座");put(scan,"cons",c.opt("cons"));
        }
        if(a(scan,"talents").length()!=3){unknown.add("天赋");put(scan,"talents",c.opt("talents"));}
        if(!unknown.isEmpty())s.body.addView(warn(String.join("、",unknown)+"未能确认，暂用"+(current?"当前队伍的设置。":"图鉴默认值。")));
        if(unknown.isEmpty())pair(s.body,"角色练度","Lv."+scan.optInt("level")+" · "+scan.optInt("cons")+" 命");
        JSONObject next=applyGear(scan,c,s);
        s.body.addView(note("未扫描到的圣遗物留空。只更新排轴中的角色快照，背包归属不变。"));
        if(quick&&unknown.isEmpty()&&warnings.isEmpty()){
            new QuickRoster(lab).install(target,next);
            return;
        }
        s.submit("带入队伍",()->{
            if(quick)new QuickRoster(lab).install(target,next);
            else lab.team.install(target,next);
        });
        s.show();
    }
    List<String> scanWarnings(JSONObject profile){
        List<String> warnings=new ArrayList<>();
        if(profile.optBoolean("missing")||profile.optBoolean("omit")||!profile.optBoolean("usable",true))
            throw new IllegalArgumentException("角色扫描记录不可用。请先核对背包里的角色记录。");
        String who=owner(profile.optString("key"));
        int[] count=new int[6];
        for(int i=0;i<items().length();i++){
            JSONObject x=at(items(),i);
            if(!gear(x)||!who.equals(x.optString("location"))||x.optBoolean("missing")||
                    x.optBoolean("omit")||!x.optBoolean("usable",true))continue;
            int pos="weapons".equals(x.optString("kind"))?5:x.optInt("slot",-1);
            if(pos<0||pos>=6)continue;
            if(++count[pos]>1)throw new IllegalArgumentException(slot(pos)+"有多件装备都标为同一角色佩戴。请在背包里核对，标记多余记录为忽略后再试。");
            if(!str(x,"reserve","").isEmpty())warnings.add(slot(pos)+"已预留给「"+x.optString("reserve")+"」，本次仅复制数值。");
            if(pos==5&&(x.optInt("level")<=0||x.optInt("refine")<=0||x.optInt("cap")<x.optInt("level")))
                throw new IllegalArgumentException("武器等级、突破或精炼记录不完整，请先核对扫描文件。");
            if(pos<5&&(x.optDouble("value",0)<=0||str(x,"main","").isEmpty()))
                throw new IllegalArgumentException(slot(pos)+"的主词条不完整，请先核对扫描文件。");
        }
        List<String> missing=new ArrayList<>();
        for(int i=0;i<count.length;i++)if(count[i]==0)missing.add(slot(i));
        if(!missing.isEmpty())warnings.add("未找到可用的"+String.join("、",missing)+"。");
        return warnings;
    }
    JSONObject applyGear(JSONObject profile,JSONObject c,Sheet s){
        String id=profile.optString("key");
        for(String key:new String[]{"level","cap","cons","talents"})put(c,key,profile.opt(key));
        JSONObject weapon=worn(owner(id),5);
        if(weapon!=null){
            put(c,"weapon",weapon.optString("key"));put(c,"wl",weapon.optInt("level"));
            put(c,"wcap",weapon.optInt("cap"));put(c,"refine",weapon.optInt("refine"));
            if(s!=null)pair(s.body,"武器",itemName(weapon));
        }else if(s!=null)s.body.addView(warn("没有可用的已穿戴武器。轴中暂用 "+lab.weapon(c)+"，请在队伍页核对。"));
        for(int i=0;i<5;i++){
            JSONObject artifact=worn(owner(id),i),p;
            if(artifact!=null)p=piece(artifact);
            else{
                p=obj("set","","main",at(a(c,"pieces"),i).optString("main"),"value",0,"subs",arr(arr("",0),arr("",0),arr("",0),arr("",0)));
            }
            set(a(c,"pieces"),i,p);
            if(s!=null)pair(s.body,slot(i),artifact==null?"空位 · 数值 0":itemName(artifact));
        }
        return c;
    }
    void trialMenu(){
        pick("选择试配队员",lab.memberChoices(),"",index->trial(Integer.parseInt(index)));
    }
    void trial(int who){
        Sheet s=new Sheet(name(who)+" · 实物试配");
        actorLabel(s.heading,actor(who));
        s.option("选部位试配","设定部位、借用范围、目标、循环门槛和预算",()->customTrial(who));
        s.option("按扫描配装排轴","先核对扫描中的练度和已穿戴装备",()->wear(profile(who)));
        s.option("只补空位","以扫描配装为基准，仅使用已确认空闲的圣遗物",()->gapTrial(who,false));
        s.option("五个部位逐件比较","以扫描时穿满的五件为基准，每次只替换一件",()->gapTrial(who,true));
        s.show();
    }
    JSONObject baseOptions(int who){
        return obj("seed",plan().optLong("fixedSeed",74581),"samples",Math.min(plan().optInt("iterations",1),5),
                "budget",12,"borrow","none","upgrades","none","goal","dps","stable",false,
                "roles",arr(obj("team",0,"who",who,"slots",arr())),"teamNames",arr(plan().optString("title")));
    }
    void customTrial(int who){
        JSONObject settings=baseOptions(who);
        Form f=new Form(name(who)+" · 搜索库存",settings);
        actorLabel(f.sheet.heading,actor(who));
        f.group("选用背包记录");
        f.check("character","背包中的角色练度",false);
        String owner=owner(actor(who).optString("id"));
        for(int i=0;i<6;i++){
            JSONObject worn=worn(owner,i);
            put(f.data,"slot"+i,worn!=null);
            f.check("slot"+i,slot(i)+(worn==null?"":" · "+worn.optString("name")),false);
        }
        f.hint("未勾选的部位保持当前轴的装备。只有参与试配的部位会核查背包占用。");
        f.select("borrow","借用范围",choices("none","本人或空闲","all","允许向队外借用"));
        f.select("upgrades","升级预算",choices("none","只看现有练度","steps","包含下一步培养","custom","自选培养目标"));
        f.number("moraLimit","摩拉预算上限",0,Integer.MAX_VALUE,true,true);
        f.check("craft","允许低阶材料合成",false);
        f.select("goal","比较目标",choices("dps","全队秒伤","total","总伤害","wait","缩短等待","window","指定帧区间"));
        f.number("from","区间起始帧",0,Math.floor(plan().optDouble("duration")*60),true,true);
        f.number("to","区间结束帧",0,Math.floor(plan().optDouble("duration")*60),true,true);
        f.check("stable","检查循环稳定性",false);
        f.number("er","最低充能 %",0,1000,false,true);
        f.number("crit","最低暴击率 %",0,1000,false,true);
        int end=(int)Math.floor(plan().optDouble("duration")*60);
        f.number("energy","指定帧最低能量",0,500,false,true);
        f.number("frame","能量检测起点",0,end,true,true);
        f.number("energyEvery","重复检测间隔",0,end,true,true);
        f.number("bursts","最少爆发次数",0,200,true,true);
        f.number("cycle","每轮帧数",0,end,true,true);
        f.number("seed","固定种子",1,4294967295L,true);
        f.integer("samples","每组样本数",1,100);
        f.integer("budget","最多测试候选",1,512);
        f.save("开始试配",v->{
            JSONObject role=at(a(v,"roles"),0);
            for(int i=0;i<6;i++){
                if(v.optBoolean("slot"+i))a(role,"slots").put(i);
                v.remove("slot"+i);
            }
            for(String k:new String[]{"character","er","crit","energy","frame","energyEvery","bursts","cycle"})put(role,k,v.remove(k));
            if(v.has("from")||v.has("to")){
                JSONObject limits=obj("team",0);
                put(limits,"from",v.remove("from"));put(limits,"to",v.remove("to"));
                put(v,"limits",arr(limits));
            }
            if("custom".equals(v.optString("upgrades")))targetForm(v,who);else search(v);
        });
    }
    void targetForm(JSONObject opts,int who){
        JSONObject role=at(a(opts,"roles"),0);
        boolean person=role.optBoolean("character"),weapon=strings(a(role,"slots")).contains("5");
        if(!person&&!weapon)throw new IllegalArgumentException("自选培养目标需要勾选角色练度或武器。");
        Form f=new Form("自选培养目标 · "+name(who),obj("role","0."+who));
        actorLabel(f.sheet.heading,actor(who));
        f.hint("只填要培养的项目。基础天赋不含命座加成。预计获得的材料不计入预算。");
        if(person){
            f.number("level","目标角色等级",1,90,true,true);
            f.number("ascend","角色突破阶数",1,6,true,true);
            for(int i=0;i<3;i++)f.number("talent"+i,Team.TALENTS[i]+"等级",1,10,true,true);
        }
        if(weapon){
            f.number("weaponLevel","目标武器等级",1,90,true,true);
            f.number("weaponAscend","武器突破阶数",1,6,true,true);
        }
        f.save("试配并估算材料",v->{
            if(v.length()==1)throw new IllegalArgumentException("至少填写一个培养目标。");
            JSONArray talents=arr();
            for(int i=0;i<3;i++){talents.put(v.optInt("talent"+i,0));v.remove("talent"+i);}
            put(v,"talents",talents);put(opts,"targets",arr(v));search(opts);
        });
    }
    void gapTrial(int who,boolean replace){
        JSONObject opts=baseOptions(who),role=at(a(opts,"roles"),0);
        JSONObject base=cloneObj(plan());
        JSONObject person=applyGear(profile(who),at(a(base,"team"),who),null);
        if(replace)comparisonPieces(person);
        if(replace&&worn(owner(person.optString("id")),5)==null)throw new IllegalArgumentException("请先按扫描记录穿戴武器。");
        JSONArray slots=a(role,"slots"),allowed=arr(),originals=arr();
        String owner=owner(actor(who).optString("id"));
        for(int i=0;i<5;i++){
            JSONObject current=worn(owner,i);
            if(replace){
                if(current==null)throw new IllegalArgumentException("请先按扫描记录穿满五件圣遗物。");
                slots.put(i);originals.put(current.optString("id"));
            }else if(current==null&&at(a(person,"pieces"),i).optDouble("value")==0)slots.put(i);
        }
        for(int i=0;i<items().length();i++){
            JSONObject x=at(items(),i);
            if(!"artifacts".equals(x.optString("kind"))||!x.optBoolean("usable")||x.optBoolean("omit")||x.optBoolean("missing")||
                    x.optBoolean("pinned")||!str(x,"reserve","").isEmpty()||!"".equals(str(x,"location",null)))continue;
            for(int j=0;j<slots.length();j++)if(slots.optInt(j)==x.optInt("slot"))allowed.put(x.optString("id"));
        }
        if(slots.length()==0)throw new IllegalArgumentException("当前扫描记录没有空闲部位。");
        if(allowed.length()==0)throw new IllegalArgumentException("没有适用的空闲实物。");
        put(opts,"gapAllowed",allowed);
        if(replace)put(opts,"swapOriginals",originals);
        put(opts,"budget",Math.min(64,Math.max(12,allowed.length())));
        confirm("确认试配范围","先在副本带入"+name(who)+"的扫描练度和装备，当前排轴保持不变。"+slots.length()+" 个部位，"+allowed.length()+" 件空闲实物。最多测试 "+opts.optInt("budget")+" 组。","开始试配",()->search(opts,base));
    }
    void search(JSONObject options){search(options,cloneObj(plan()));}
    void search(JSONObject options,JSONObject base){
        JSONObject request=obj("cmd","inventory","op","trial","state",state(),"plans",arr(base),"options",options);
        lab.request(request,"正在按库存实物试配…",result->candidates(request,(JSONObject)result));
    }
    void candidates(JSONObject request,JSONObject result){
        JSONObject stats=o(result,"stats");
        Sheet s=new Sheet("试配结果");
        pair(s.body,"基准秒伤",num(o(result,"base").optDouble("dps")));
        pair(s.body,"已试候选",stats.optInt("assessed")+" / "+stats.optInt("budget"));
        s.body.addView(note(stats.optBoolean("complete")?"已完成本次可行组合检查。":"到达本次搜索预算，排序限于已测候选。"));
        String[] groups={"now","upgrade","need","risk"},labels={"当前可用","可培养","材料不足","门槛未达"};
        int n=0;
        for(int j=0;j<groups.length;j++){
            JSONArray rows=a(o(result,"groups"),groups[j]);
            if(rows.length()>0)s.body.addView(title(labels[j]));
            for(int i=0;i<rows.length();i++){
                JSONObject row=at(rows,i);
                double dps=o(row,"outcome").optDouble("dps");n++;
                List<String> slots=new ArrayList<>();
                for(int k=0;k<a(row,"swaps").length();k++){
                    JSONObject swap=at(a(row,"swaps"),k);
                    slots.add(itemName(find(swap.optString("id"))));
                }
                s.option("秒伤 "+num(dps)+"   "+lab.review.delta(o(result,"base").optDouble("dps"),dps),
                        String.join(" / ",slots),()->verify(request,row));
            }
        }
        if(n==0)s.body.addView(warn("没有满足条件的组合。请检查可用部位、借用范围和限制。"));
        s.option("查看本次搜索覆盖","包含冲突、过滤和失败原因",()->details("搜索覆盖",pretty(stats)));
        s.show();
    }
    void verify(JSONObject request,JSONObject candidate){
        put(request,"op","verify");put(request,"candidate",candidate);
        lab.request(request,"同种子复算候选与原方案…",value->{
            JSONObject result=(JSONObject)value,row=o(result,"row"),out=o(row,"outcome");
            Sheet s=new Sheet("候选复核");
            pair(s.body,"基准秒伤",num(o(result,"base").optDouble("dps")));
            pair(s.body,"复核秒伤",num(out.optDouble("dps")));
            for(int i=0;i<a(row,"swaps").length();i++){
                JSONObject item=find(at(a(row,"swaps"),i).optString("id"));
                s.body.addView(note(itemName(item)+"\n"+info(item)));
            }
            if(!result.optBoolean("applicable"))s.body.addView(warn("此候选存在材料或门槛问题，仅可查看。"));
            JSONArray materials=a(o(row,"payment"),"lines");
            if(materials.length()>0){
                s.body.addView(title("材料预算"));
                for(int i=0;i<materials.length();i++){
                    JSONObject m=at(materials,i);
                    pair(s.body,m.optString("name"),"需 "+m.optString("need")+" · 可用 "+str(m,"available","未知")+" · 缺 "+str(m,"gap","待核实"));
                }
            }
            s.body.addView(soft("复算依据与换装顺序",()->details("复算依据",pretty(result))));
            if(result.optBoolean("applicable"))s.submit("应用到排轴",()->{
                JSONObject p=cloneObj(at(a(result,"plans"),0));
                JSONObject options=o(request,"options");
                if(options.has("swapOriginals")){
                    int who=at(a(options,"roles"),0).optInt("who",-1);
                    // Unchanged parts were stripped for the strict comparison above.
                    JSONArray originals=a(options,"swapOriginals");
                    for(int j=0;j<originals.length();j++){
                        JSONObject old=find(originals.optString(j));
                        tagSwap(p,obj("who",who,"slot",old.optInt("slot",-1)),old);
                    }
                }
                JSONArray swaps=a(row,"swaps");
                for(int j=0;j<swaps.length();j++){
                    JSONObject swap=at(swaps,j);
                    tagSwap(p,swap,find(swap.optString("id")));
                }
                lab.checked(p,()->{lab.openPage(0);toast("已更新排轴，背包归属保持不变");});
            });
            s.show();
        });
    }
}
