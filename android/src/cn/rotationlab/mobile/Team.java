package cn.rotationlab.mobile;

import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

final class Team extends Panel {
    static final String[] TALENTS={"普通攻击","元素战技","元素爆发"};
    final LocalCopies profileCopies;
    Team(Lab lab){super(lab);profileCopies=new LocalCopies(lab,true);}
    int activeSlot;
    void reset(){activeSlot=clamp(activeSlot,0,Math.max(0,members().length()-1));}
    void show(LinearLayout page) {
        reset();
        if(lab.themed()){
            new TeamOverview(this).show(page);
            return;
        }
        Accounts accounts=new Accounts(lab);
        android.content.res.Configuration display=host.getResources().getConfiguration();
        int room=display.screenWidthDp-(lab.stage==lab.root?0:73);
        boolean twoPanes=room>=540;
        LinearLayout account=section(page,host.files.account(),"切换档案",()->accounts.choose(null));
        TextView roster=primary("我的角色",()->new QuickRoster(lab).show(-1));
        TextView sync=button("角色同步",()->accounts.open(Accounts.AUTO,-1));
        if(twoPanes&&display.fontScale<=1.22f)add(account,space(6),roster,space(6),sync);
        else page.addView(rowButtons(roster,sync));
        gap(page,5);
        lab.addListFocus(section(page,"上场队伍  "+members().length()+" / 4","队伍预设",lab.library::presets));

        gap(page,5);
        LinearLayout lineup=col(),detail=col();
        if(twoPanes){
            LinearLayout split=line();
            split.setGravity(android.view.Gravity.TOP);
            split.addView(lineup,size(dp(room>=700?224:180),-2));
            gap(split,12);
            flex(split,detail);
            page.addView(split);
        }else add(page,lineup,space(9),detail);
        // Keep all four positions visible. Each is one accessible touch target.
        int columns=twoPanes?2:4;
        LinearLayout row=null;
        for(int i=0;i<4;i++){
            if(i%columns==0){
                if(i>0)gap(lineup,5);
                row=line();
                row.setBaselineAligned(false);
                row.setGravity(android.view.Gravity.TOP);
                lineup.addView(row);
            }else gap(row,4);
            flex(row,slot(i));
        }
        if(members().length()>0)showMember(detail,activeSlot,null);
        detail.addView(button("从练度库选择",()->profiles(-1)));
    }
    void themedDock(LinearLayout stage){
        lab.appearance.footer(stage,"选择角色",()->chooseActor(-1),"开始模拟",lab::simulate);
    }
    private LinearLayout slot(int i){
        LinearLayout tile=col();
        tile.setGravity(android.view.Gravity.CENTER_HORIZONTAL);
        pad(tile,3,4);
        tile.setMinimumWidth(dp(48));
        tile.setMinimumHeight(dp(60));
        if(i>=members().length()){
            // A vacant seat appends a team member. Sparse teams are not valid plans.
            tile.setBackground(bg(PAPER,9,BORDER));
            TextView plus=label("＋",22,PRIMARY,true);
            plus.setGravity(android.view.Gravity.CENTER);
            tile.addView(plus,size(-1,dp(52)));
            TextView hint=label("添加",13,PRIMARY,true);
            hint.setGravity(android.view.Gravity.CENTER);
            tile.addView(hint);
            tile.setContentDescription("＋ 添加角色，空位 "+(i+1));
            clickable(tile,()->chooseActor(-1));
            return tile;
        }
        CharacterGrid.Entry row=new CharacterGrid.Entry(lab,CharacterGrid.TEAM_DATA,i,actor(i));
        CharacterCard portrait=new CharacterCard(this);
        portrait.bind(this,row,false);
        boolean selected=activeSlot==i;
        int ink=Elements.ink(row.element);
        tile.setBackground(bg(selected?PAPER:0,9,selected?ink:0));
        tile.setSelected(selected);
        tile.addView(portrait,size(-1,-2));
        TextView name=label(row.name,12,ink,selected);
        name.setGravity(android.view.Gravity.CENTER);
        name.setSingleLine();
        name.setEllipsize(android.text.TextUtils.TruncateAt.END);
        name.setImportantForAccessibility(android.view.View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        add(tile,space(4),name);
        tile.setContentDescription("查看第 "+(i+1)+" 位，"+row.name+"，"+row.details);
        tile.setTooltipText(row.name+" · "+row.details);
        clickable(tile,()->{
            if(activeSlot==i)return;
            activeSlot=i;
            redraw();
        });
        return tile;
    }
    void memberSheet(int index){
        activeSlot=index;
        Sheet sheet=new Sheet(name(index));
        sheet.heading.setTextColor(Elements.ink(lab.actorElement(actor(index))));
        showMember(sheet.body,index,sheet);
        sheet.show();
    }
    // A member sheet is a snapshot. Close it before opening an editor so an
    // accepted swap or removal can never leave controls bound to the old slot.
    private Runnable next(Sheet sheet,Runnable action){
        if(sheet==null)return action;
        return ()->{sheet.close();action.run();};
    }
    private void showMember(LinearLayout parent,int index,Sheet sheet){
        JSONObject c=actor(index);
        LinearLayout box=parent;
        Runnable change=next(sheet,()->chooseActor(index)),options=next(sheet,()->more(index));
        if(sheet==null){
            box=card(parent);
            LinearLayout head=line();
            pad(box,12,6);
            TextView label=title(name(index));
            label.setTextColor(Elements.ink(lab.actorElement(c)));
            label.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
            flex(head,label);
            add(head,button("换角",change),soft("更多",options));
            box.addView(head);
        }else{
            flex(sheet.footer,button("更多",options));
            gap(sheet.footer,8);
            flex(sheet.footer,primary("换角",change));
        }
        JSONArray talents=a(c,"talents");
        String element=lab.element(lab.actorElement(c));
        String meta=(element.isEmpty()?"":element+"元素 · ")+
                (c.isNull("cons")?"命座未知":c.optInt("cons")+" 命");
        box.addView(item(meta,"天赋   "+talents.optInt(0)+" / "+talents.optInt(1)+" / "+talents.optInt(2),
                "角色设置",next(sheet,()->attributes(index))));
        divider(box);
        box.addView(Art.prepend(this,item(lab.weapon(c),"等级 "+c.optInt("wl")+"　精炼 "+c.optInt("refine"),"武器",next(sheet,()->weapon(index))),"w/"+c.optString("weapon"),42,GearRank.weapon(catalog(),c)));
        divider(box);
        LinearLayout equipment=item(sets(c),mains(c),"圣遗物",next(sheet,()->pieces(index)));
        String icon="r//0";
        int quality=0;
        for(int slot=0;slot<5;slot++){
            JSONObject worn=at(a(c,"pieces"),slot);
            String set=worn.optString("set");
            if(!set.isEmpty()){
                icon="r/"+set+"/"+slot;
                quality=lab.ranks.piece(catalog(),c,worn);
                break;
            }
        }
        box.addView(Art.prepend(this,equipment,icon,42,quality));
        if(c.has("avatar"))box.addView(button("查看或替换角色蓝图",next(sheet,()->lab.tools.blueprint.avatar(index))));
    }
    String sets(JSONObject c){
        Map<String,Integer> count=new LinkedHashMap<>();
        for(int i=0;i<5;i++){
            String key=at(a(c,"pieces"),i).optString("set");
            if(!key.isEmpty())count.put(key,count.getOrDefault(key,0)+1);
        }
        List<String> list=new ArrayList<>();
        for(String key:count.keySet()){
            int n=count.get(key);
            if(n>=2||key.startsWith("prayers")||o(o(c,"equipment"),key).optBoolean("circletOnly"))
                list.add(lab.setName(c,key)+" ×"+n);
        }
        return list.isEmpty()?"未激活套装":String.join(" · ",list);
    }
    String mains(JSONObject c){
        List<String> list=new ArrayList<>();
        for(int i=2;i<5;i++)list.add(lab.stat(at(a(c,"pieces"),i).optString("main")).replace(" %",""));
        return String.join(" / ",list);
    }
    void attributes(int i) {
        JSONObject c=actor(i),p=lab.person(c),initial=cloneObj(c);
        JSONArray talents=a(p,"talents");
        for(int j=0;j<3;j++)put(initial,"t"+j,a(c,"talents").optInt(j));
        Form f=new Form(name(i)+" · 角色",initial);
        QuickRoster.tint(f.sheet.heading,name(i),lab.actorElement(c));
        f.integer("level","角色等级",1,100);
        f.integer("cap","突破上限",20,100);
        f.hint("上限可填 20、40、50、60、70、80、90、95 或 100。");
        f.integer("cons","命之座",0,6);
        if(a(p,"cons").length()>0)f.body.addView(soft("查看命之座名称",()->details("命之座",String.join("\n",strings(a(p,"cons"))))));
        f.group("天赋等级");
        String[] types={"attack","skill","burst"};
        for(int j=0;j<3;j++)f.talent("t"+j,talents.optString(j,TALENTS[j]),Art.skill(c,types[j]));
        f.group("开场状态");
        f.integer("hp","起始生命 %",1,100);
        f.integer("energy","起始能量 · -1 满能量",-1,200);
        EditText params=f.text("params","角色参数",399,false);
        JSONArray actorOptions=arr();
        JSONArray defaults=a(o(p,"params"),"-");
        for(int j=0;j<defaults.length();j++)actorOptions.put(defaults.opt(j));
        String id=c.optString("id");
        String moves=c.has("avatar")?String.valueOf(p.opt("moves")):"";
        if("anastasya".equals(id)||"danica".equals(id)||moves.contains("\"startArg.quick\"")){
            actorOptions.put("快速衔接 · 开启 quick=1");
            actorOptions.put("快速衔接 · 关闭 quick=0");
        }
        if("anastasya".equals(id)||moves.contains("\"startArg.early_verdict\"")){
            actorOptions.put("裁灭提前接普攻 · 试验 early_verdict=1");
            actorOptions.put("裁灭提前接普攻 · 关闭 early_verdict=0");
            f.hint("裁灭提前接普攻与快速衔接可分别开启。复现旧木桩录像时保留原参数。");
        }
        parameters(f,params,()->actorOptions);
        f.checked("应用角色设置",value->{
            caps(value,"level","cap",100);
            JSONArray ts=a(value,"talents");
            for(int j=0;j<3;j++)set(ts,j,value.remove("t"+j));
            return withMember(i,value);
        });
    }
    static void caps(JSONObject data,String level,String cap,int max) {
        int n=data.optInt(cap);
        if(n>max||!java.util.Arrays.asList(20,40,50,60,70,80,90,95,100).contains(n)||data.optInt(level)>n)
            throw new IllegalArgumentException("请核对等级和突破上限。");
    }
    void parameters(Form f,EditText field,java.util.function.Supplier<JSONArray> choices) {
        android.widget.TextView button=parameterButton(field,choices);
        Runnable update=()->button.setVisibility(choices.get().length()==0?android.view.View.GONE:android.view.View.VISIBLE);
        f.body.addView(button);
        f.refreshes.add(update);
        update.run();
    }
    android.widget.TextView parameterButton(EditText field,java.util.function.Supplier<JSONArray> choices) {
        field.setHint("例如 hold=1，多个参数用英文逗号分隔");
        return soft("从可用参数中添加",()->{
            JSONArray options=choices.get();
            List<Choice> list=new ArrayList<>();
            for(int j=0;j<options.length();j++){
                String text=options.optString(j);
                String param=text.substring(text.lastIndexOf(' ')+1);
                list.add(new Choice(param,text,""));
            }
            pick("参数",list,"",v->{
                String key=v.split("=")[0];
                List<String> values=new ArrayList<>();
                for(String part:field.getText().toString().split(","))if(!part.isEmpty()&&!part.startsWith(key+"="))values.add(part);
                values.add(v);
                field.setText(String.join(",",values));
            });
        });
    }
    void weapon(int i) {
        JSONObject c=actor(i);
        String type=lab.person(c).optString("type");
        List<Choice> list=new ArrayList<>();
        JSONObject weapons=o(catalog(),"weapons");
        for(String key:keys(weapons)){
            JSONObject w=o(weapons,key);
            if(type.equals(w.optString("type")))list.add(new Choice(key,w.optString("name"),w.optInt("star")+" 星 · "+o(catalog(),"types").optString(type)).art("w/"+key,GearRank.explicit(w)));
        }
        for(String key:keys(o(c,"equipment"))){
            JSONObject w=o(o(c,"equipment"),key);
            if(w.optString("kind").equals("weapon")&&type.equals(w.optString("type")))list.add(new Choice(key,w.optString("name"),"当前方案自定义武器"));
        }
        Form f=new Form(name(i)+" · 武器",c);
        QuickRoster.tint(f.sheet.heading,name(i),lab.actorElement(c));
        f.select("weapon","武器",list);
        f.integer("wl","等级",1,90);
        f.integer("wcap","突破上限",20,90);
        f.integer("refine","精炼等阶",1,5);
        f.hint("突破上限可填 20、40、50、60、70、80 或 90。");
        f.text("wp","武器参数",399,false);
        f.checked("应用武器",value->{caps(value,"wl","wcap",90);return withMember(i,value);});
    }
    JSONObject withMember(int i,JSONObject value) {
        JSONObject p=cloneObj(plan());
        set(a(p,"team"),i,value);
        return p;
    }
    void saveMember(int i,JSONObject value) {lab.checked(withMember(i,value),null);}
    void pieces(int i) {
        JSONObject actor=actor(i);
        Sheet s=new Sheet(name(i)+" · 圣遗物");
        QuickRoster.tint(s.heading,name(i),lab.actorElement(actor));
        s.body.addView(note(sets(actor)));
        s.body.addView(soft("核对开局面板",()->new PanelCalibration(lab,i).open()));
        for(int k=0;k<5;k++){
            int slot=k;
            JSONObject piece=at(a(actor,"pieces"),k);
            List<String> subs=new ArrayList<>();
            for(int j=0;j<4;j++){
                JSONArray sub=row(a(piece,"subs"),j);
                if(!str(sub,0).isEmpty())subs.add(statValue(str(sub,0),str(sub,1)));
            }
            String title=str(a(catalog(),"parts"),k)+" · "+lab.setName(actor,piece.optString("set"));
            String main=statValue(piece.optString("main"),piece.optString("value"));
            int star=lab.ranks.piece(catalog(),actor,piece);
            String grade=star>0?lab.ranks.caption(piece,star)+" · ":"待定 · ";
            s.option(title,grade+main+"\n"+String.join("  ",subs),"r/"+piece.optString("set")+"/"+slot,star,()->piece(i,slot));
            if(k<4)divider(s.body);
        }
        s.pending("一键换套装",()->pick("前四件套装",availableSets(actor,0,true),"",key->
                changeFour(i,actor,key,s::close)));
        s.show();
    }
    void changeFour(int i,JSONObject source,String setKey,Runnable after){
        JSONObject next=cloneObj(source);
        List<String> changes=new ArrayList<>();
        for(int j=0;j<4;j++){
            JSONObject part=at(a(next,"pieces"),j);
            ArtifactChange change=new ArtifactChange(lab.ranks,catalog(),source,at(a(source,"pieces"),j));
            String from=change.summary();
            int before=change.star;
            boolean adjusted=change.changeSet(setKey);
            change.finish(part,change.original.optDouble("value",0));
            if(adjusted||before!=change.star){
                String name=str(a(catalog(),"parts"),j);
                changes.add(name+"　"+from+" → "+(adjusted?change.summary():"保留手填数值，星级待定")+
                        (adjusted?"\n"+statValue(change.main,change.original.optString("value"))+" → "+part.optString("value"):""));
            }
        }
        Runnable save=()->lab.checked(withMember(i,next),after);
        if(changes.isEmpty())save.run();
        else confirm("换为"+lab.setName(source,setKey),String.join("\n\n",changes)+
                "\n\n仅替换前四件。副词条不会重掷，请复核与新星级是否相符。","确认换装",save);
    }
    String statValue(String key,String value){
        String label=lab.stat(key).trim();
        return label.endsWith("%")?label.substring(0,label.length()-1).trim()+" "+value+"%":label+" "+value;
    }
    void checkGrade(JSONObject actor,JSONObject part,JSONObject original){
        int star=GearRank.explicit(part);
        int support=GearRank.support(catalog(),actor,part.optString("set"));
        if(!part.optString("main").equals(original.optString("main"))||
                part.optDouble("value",0)!=original.optDouble("value",0)||
                (star>0&&support!=0&&(support&(1<<star))==0)){
            part.remove("star");part.remove("rarity");part.remove("level");
        }
    }
    List<Choice> availableSets(JSONObject actor,int slot){return availableSets(actor,slot,false);}
    List<Choice> availableSets(JSONObject actor,int slot,boolean preview){
        List<Choice> list=choices("","散件");
        JSONObject sets=o(catalog(),"sets"),piece=at(a(actor,"pieces"),slot);
        int current=preview?0:lab.ranks.piece(catalog(),actor,piece);
        for(String key:keys(sets))if(slot==4||!key.startsWith("prayers")){
            int support=GearRank.support(catalog(),actor,key);
            String range=GearRank.range(support)+(key.startsWith("prayers")?" · 仅理之冠":"");
            int display=preview?GearRank.highest(support):
                    key.equals(piece.optString("set"))?current:
                    (support&(1<<current))!=0?current:GearRank.highest(support);
            list.add(new Choice(key,sets.optString(key),range).art("r/"+key+"/"+slot,display));
        }
        for(String key:keys(o(actor,"equipment"))){
            JSONObject custom=o(o(actor,"equipment"),key);
            if("set".equals(custom.optString("kind"))&&(slot==4||!custom.optBoolean("circletOnly")))
                list.add(new Choice(key,custom.optString("name"),"当前方案自定义套装"));
        }
        return list;
    }
    void piece(int i,int slot) {
        new ArtifactEditor(this,i,slot).show();
    }
    void more(int i) {
        Sheet s=new Sheet(name(i));
        s.heading.setTextColor(Elements.ink(lab.actorElement(actor(i))));
        s.option("设为当前排轴角色","切到排轴并选中此队员",()->{lab.rotation.selectedMember=i;lab.go(1);});
        s.option("存入练度库","保存角色、武器和五件圣遗物的副本",()->saveProfile(i));
        s.option("从练度库替换","打开本机保存的角色练度",()->profiles(i));
        s.option("导出角色练度","通过系统文件选取保存位置",()->host.export(name(i)+".member.json",pretty(actor(i))));
        if(members().length()>1){
            s.option("调整队伍顺序","同步更新出场位和交互输入",()->pick("交换位置",lab.memberChoices(),""+i,v->swap(i,Integer.parseInt(v))));
            s.option("移出队伍","同时移除其出场步骤及相关绑定",()->remove(i));
        }
        s.show();
    }
    void chooseActor(int index) {
        new CharacterGrid(lab,index,CharacterGrid.CATALOG,false,null).show();
    }
    void install(int index,JSONObject replacement){install(index,replacement,null);}
    private void accept(JSONObject next,int slot,Runnable after){
        // Only move the selection once the engine accepts a draft. A cancelled
        // replacement must leave the previously visible member intact.
        lab.checked(next,()->activeSlot=slot,after);
    }
    void install(int index,JSONObject replacement,Runnable after){
        String id=replacement.optString("id");
        if(id.isEmpty())throw new IllegalArgumentException("缺少角色编号。");
        for(int j=0;j<members().length();j++)if(j!=index&&id.equals(actor(j).optString("id"))){
            int same=j;
            if(index>=0)confirm("该角色已在队中","交换队伍顺序，保留双方装备和原排轴角色。","交换位置",()->swap(index,same));
            else confirm("更新 "+name(same)+" 的练度？","保留其在队伍中的位置和动作。仅更改当前草稿。","更新",
                    ()->accept(withMember(same,cloneObj(replacement)),same,after));
            return;
        }
        if(index<0&&members().length()>=4){
            pick("选择替换位置",lab.memberChoices(),"",key->install(Integer.parseInt(key),replacement,after));return;
        }
        JSONObject p=cloneObj(plan());
        if(index<0){a(p,"team").put(cloneObj(replacement));accept(p,members().length(),after);return;}
        set(a(p,"team"),index,cloneObj(replacement));
        if(actor(index).optString("id").equals(id)){accept(p,index,after);return;}
        String previous=actor(index).optString("id");
        JSONArray bp=a(p,"blueprints");
        for(int j=bp.length()-1;j>=0;j--)if(previous.equals(at(bp,j).optString("who")))bp.remove(j);
        confirm("换为"+lab.name(replacement)+"？","原角色、配装和绑定的角色蓝图会从当前草稿移除。保留这个位置的动作，请核对新角色的动作参数和自定义脚本。","确认换角",()->accept(p,index,after));
    }
    void swap(int first,int second){
        if(first==second)return;
        JSONObject p=cloneObj(plan());
        JSONArray list=a(p,"team");
        Object temp=list.opt(first);set(list,first,list.opt(second));set(list,second,temp);
        for(int i=0;i<a(p,"steps").length();i++){
            JSONObject s=at(a(p,"steps"),i);
            int n=s.optInt("who");
            if(n==first||n==second)put(s,"who",n==first?second:first);
        }
        if(p.has("interactive")){
            JSONObject track=o(p,"interactive");
            int n=track.optInt("initial");
            if(n==first||n==second)put(track,"initial",n==first?second:first);
        }
        accept(p,activeSlot==first?second:activeSlot==second?first:activeSlot,null);
    }
    void remove(int index){
        confirm("移出 "+name(index)+"？","会删除此队员的所有步骤、绑定输入和角色蓝图。自定义脚本需手动调整。","移出",()->{
            JSONObject p=cloneObj(plan());
            String old=actor(index).optString("id");
            a(p,"team").remove(index);
            JSONArray steps=a(p,"steps");
            Rotation.ensureIds(p);
            for(int i=steps.length()-1;i>=0;i--){
                JSONObject s=at(steps,i);
                int who=s.optInt("who");
                if(who==index)Rotation.removeAt(p,i);else if(who>index)put(s,"who",who-1);
            }
            JSONObject input=o(p,"interactive");
            int initial=input.optInt("initial");
            if(initial>=index)put(input,"initial",initial==index?0:initial-1);
            JSONArray bp=a(p,"blueprints");
            for(int j=bp.length()-1;j>=0;j--)if(old.equals(at(bp,j).optString("who")))bp.remove(j);
            accept(p,Math.min(activeSlot>index?activeSlot-1:activeSlot,a(p,"team").length()-1),null);
        });
    }
    void saveProfile(int index) {
        Form f=new Form("保存练度",obj("label",name(index)+" · "+lab.weapon(actor(index))));
        f.hint("保存到"+host.files.account()+"。");
        f.text("label","练度名称",90,false);
        f.save("保存",data->{
            JSONArray entries=profileCopies.list();
            entries.put(obj("label",data.optString("label"),"member",cloneObj(actor(index))));
            if(lab.state.toString().getBytes(java.nio.charset.StandardCharsets.UTF_8).length>PrivateFiles.LIMIT){
                entries.remove(entries.length()-1);
                throw new IllegalArgumentException("本机副本较多，请先导出再清理不需要的副本。");
            }
            lab.save(()->toast("已保存角色练度"));
        });
    }
    void profiles(int index) {
        Sheet s=new Sheet("本机练度库");
        Accounts accounts=new Accounts(lab);
        s.option(host.files.account(),"练度与背包使用同一档案 · 点此切换",()->accounts.choose(null));
        s.option("我的角色","从练度库或扫描配装快速入队",()->new QuickRoster(lab).show(index));
        if(lab.themed())s.option("角色同步","导入桌面练度、角色或背包扫描文件",()->accounts.open(Accounts.AUTO,index));
        s.option("导入角色练度","桌面角色同步文件或单个角色 JSON",()->accounts.open(Accounts.PROFILE,index));
        if(profileCopies.list().length()>0)
            s.option("按角色选练度","查看头像、等级与命座",()->new CharacterGrid(lab,index,CharacterGrid.SAVED,false,null).show());
        profileCopies.browse(s,id->openProfile(id,index),()->profiles(index));
        s.show();
    }
    void openProfile(int id,int index){
        JSONObject entry=at(profileCopies.list(),id),member=o(entry,"member");
        Sheet menu=new Sheet(profileCopies.title(entry));
        menu.body.addView(note(profileCopies.description(entry)));
        QuickRoster.tint(menu.heading,lab.name(member),lab.actorElement(member));
        QuickRoster.tintLast(menu,lab.name(member),lab.actorElement(member));
        if(entry.has("source"))menu.body.addView(note(entry.optString("source")+"  "+entry.optString("time")));
        List<String> warnings=QuickRoster.issues(entry);
        if(!warnings.isEmpty())menu.body.addView(warn(String.join("\n",warnings)));
        menu.option("应用练度","更新本队或选择替换位置",()->{
            if(warnings.isEmpty())install(index,member);else new QuickRoster(lab).saved(id,index);
        });
        menu.option("导出练度副本","只导出这个角色与配装",()->host.export(profileCopies.title(entry)+".member.json",pretty(member)));
        profileCopies.removeOption(menu,id,entry);
        menu.show();
    }
}
