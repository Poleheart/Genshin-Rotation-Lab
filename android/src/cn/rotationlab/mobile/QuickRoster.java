package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Set;

import static cn.rotationlab.mobile.J.*;

/** Only real account data is eligible for this picker, even while the practice bag is open. */
final class QuickRoster extends Panel {
    QuickRoster(Lab lab){super(lab);}
    void show(int target){show(target,Collections.emptySet(),-1);}
    void show(int target,Set<String> focus,int source){
        Inventory bag=lab.tools.inventory;
        bag.ready(()->{
            CharacterGrid grid=new CharacterGrid(lab,target,CharacterGrid.QUICK,false,null);
            if(grid.rows.isEmpty()){
                Sheet menu=new Sheet("我的角色");
                menu.body.addView(note(host.files.account()+"还没有可选角色。可导入桌面角色档案、练度文件或背包扫描结果。"));
                menu.option("角色同步","选择本机文件，先预览再保存",()->new Accounts(lab).open(Accounts.AUTO,target));
                menu.option("切换档案","查看其他 UID 的练度和背包",()->new Accounts(lab).choose(null));
                menu.option("全部角色","使用图鉴中的默认配装",()->lab.team.chooseActor(target));
                menu.show();
                return;
            }
            if(!focus.isEmpty())grid.prefer(focus,source);
            grid.show();
        });
    }

    /** A set-less off-piece with valid stats is still a real equipped artifact. */
    static List<String> issues(JSONObject entry){
        JSONObject member=o(entry,"member");
        List<String> warnings=new ArrayList<>();
        if(CharacterGrid.Entry.integer(member,"level",1,100)<0||
                CharacterGrid.Entry.integer(member,"cap",20,100)<member.optInt("level")||
                CharacterGrid.Entry.integer(member,"cons",0,6)<0||a(member,"talents").length()!=3)
            warnings.add("角色等级、突破、命座或天赋不完整");
        if(str(member,"weapon","").isEmpty()||member.optInt("wl")<=0||member.optInt("wcap")<member.optInt("wl")||
                member.optInt("refine")<=0)warnings.add("缺少武器或武器练度");
        int count=0;
        for(int i=0;i<5;i++){
            JSONObject piece=at(a(member,"pieces"),i);
            if(piece.optDouble("value",0)>0&&!str(piece,"main","").isEmpty())count++;
        }
        count=Math.min(count,Math.max(0,entry.optInt("count",5)));
        if(count<5)warnings.add("只确认了 "+count+" / 5 件圣遗物");
        for(String note:strings(a(entry,"notes")))if(!note.trim().isEmpty())warnings.add(note);
        return warnings;
    }

    void saved(int index,int target){
        JSONObject entry=at(lab.team.profileCopies.list(),index);
        JSONObject member=o(entry,"member");
        List<String> warnings=issues(entry);
        if(warnings.isEmpty()){install(target,member);return;}
        Sheet menu=new Sheet(lab.name(member)+" · 请核对配装");
        menu.heading.setTextColor(Elements.ink(lab.actorElement(member)));
        menu.body.addView(warn(String.join("\n",warnings)));
        JSONObject draft=cloneObj(member);
        JSONObject fallback=o(lab.person(member),"default");
        if(fallback.length()>0){
            List<String> missing=new ArrayList<>();
            if(CharacterGrid.Entry.integer(member,"level",1,100)<0){put(draft,"level",fallback.opt("level"));missing.add("角色等级");}
            if(CharacterGrid.Entry.integer(member,"cap",20,100)<draft.optInt("level")){
                put(draft,"cap",Math.max(draft.optInt("level"),fallback.optInt("cap")));missing.add("突破");
            }
            if(CharacterGrid.Entry.integer(member,"cons",0,6)<0){put(draft,"cons",fallback.opt("cons"));missing.add("命座");}
            if(a(member,"talents").length()!=3){put(draft,"talents",fallback.opt("talents"));missing.add("天赋");}
            if(str(member,"weapon","").isEmpty()||member.optInt("wl")<=0||member.optInt("wcap")<member.optInt("wl")||
                    member.optInt("refine")<=0){
                for(String key:new String[]{"weapon","wl","wcap","refine","wp"})put(draft,key,fallback.opt(key));
                missing.add("武器");
            }
            if(!missing.isEmpty())menu.body.addView(warn(String.join("、",missing)+"暂用图鉴默认值。"));
            for(int i=0;i<5;i++){
                JSONObject piece=at(a(draft,"pieces"),i);
                if(piece.optDouble("value",0)<=0||str(piece,"main","").isEmpty())
                    set(a(draft,"pieces"),i,obj("set","","main",at(a(fallback,"pieces"),i).optString("main"),
                            "value",0,"subs",arr(arr("",0),arr("",0),arr("",0),arr("",0))));
            }
        }
        menu.body.addView(note("武器 · "+lab.weapon(draft)+"\n未提供的圣遗物留空。只改草稿，可撤销。"));
        menu.submit("确认带入队伍",()->install(target,draft));
        menu.show();
    }

    /** A same-character choice always updates that member, never accidentally swaps slots. */
    void install(int target,JSONObject value){
        JSONObject replacement=cloneObj(value);
        String id=replacement.optString("id");
        for(int i=0;i<members().length();i++)if(id.equals(actor(i).optString("id"))){target=-1;break;}
        lab.team.install(target,replacement,()->{
            lab.openPage(0);
            toast("已带入 "+lab.name(replacement)+" · 可撤销");
        });
    }

    static void tint(android.widget.TextView text,String name,String element){
        text.setText(Elements.tint(text.getText(),name,element));
    }
    static void tintLast(Ui.Sheet sheet,String name,String element){
        if(sheet.body.getChildCount()>0)Elements.tone(sheet.body.getChildAt(sheet.body.getChildCount()-1),name,element);
    }
}
