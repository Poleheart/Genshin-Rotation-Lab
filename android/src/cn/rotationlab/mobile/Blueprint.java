package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;
import static cn.rotationlab.mobile.ActorPackage.*;

/** A package is either inspected/exported intact or checked and installed as a whole. */
final class Blueprint extends Panel {
    Blueprint(Lab lab){super(lab);}

    void show(){
        Sheet s=new Sheet("蓝图导入");
        s.body.addView(note("手机使用桌面导出的蓝图。可查看、替换和导出原件。需要修改时，请在桌面完成后重新导入。"));
        s.option("导入角色包","桌面角色包或旧安卓角色快照",()->host.openFile(this::importActor));
        s.option("敌人蓝图与独立行动","查看当前内容、导入或切换行动方案",lab.enemy::blueprintMenu);
        RuleBook damage=new RuleBook(lab,false),elements=new RuleBook(lab,true);
        s.option("伤害规则",damage.summary(),damage::show);
        s.option("元素规则",elements.summary(),elements::show);
        s.option("导入完整排轴","同时载入队伍、配装、动作和蓝图",lab.library::importPlan);
        for(int i=0;i<members().length();i++){
            int who=i;
            JSONObject member=actor(i);
            if(member.has("avatar"))s.option(name(i)+" · 角色蓝图",actorSummary(o(member,"avatar")),()->avatar(who));
            if(member.has("equipment"))s.option(name(i)+" · 装备定义","随排轴或练度保存，点开查看",
                    ()->inspect(name(who)+" · 装备定义",o(member,"equipment")));
        }
        Elements.team(s.body,lab,members());
        JSONArray archived=a(plan(),ARCHIVE);
        if(archived.length()>0)s.option("未启用的角色源包",archived.length()+" 份 · 随方案保存，不参与模拟",this::archives);
        JSONArray bindings=a(plan(),"blueprints");
        if(bindings.length()>0)s.option("已绑定蓝图",bindings.length()+" 项 · 随完整排轴保存",
                ()->inspect("已绑定蓝图",obj("blueprints",bindings)));
        s.option("检查执行清单","查看本次使用的规则与蓝图",()->lab.request(obj("cmd","manifest","plan",plan()),
                "正在检查已绑定的蓝图…",v->{
            if(v instanceof JSONObject)inspect("本次执行清单",(JSONObject)v);
            else details("本次执行清单",pretty(v));
        }));
        s.option("蓝图与事件追踪","按样本和帧段查看触发过程",()->new TraceBrowser(lab).setup());
        s.option("导出完整排轴","保留当前蓝图、动作与扩展字段",lab.library::exportPlan);
        s.show();
    }
    private void inspect(String title,JSONObject value){
        new NodeBrowser(lab,title,value).show();
    }
    private String actorSummary(JSONObject a){
        String moves=a.optString("base").isEmpty()?o(a,"moves").length()+" 项动作":"沿用原型动作";
        return lab.element(a.optString("el"))+" · "+o(catalog(),"types").optString(a.optString("type"))+
                " · 修订 "+a.optInt("revision")+" · "+moves;
    }
    void archives(){
        Sheet s=new Sheet("未启用的角色源包");
        JSONArray files=a(plan(),ARCHIVE);
        for(int i=0;i<files.length();i++){
            JSONObject file=at(files,i),actor=o(file,"actor");
            int index=i;
            s.option(actor.optString("name","角色源包"),"修订 "+actor.optInt("revision")+" · 导出或配对执行快照",
                    ()->sourceOnly(new ActorPackage(file),-1,index));
            Elements.tone(s.body.getChildAt(s.body.getChildCount()-1),actor.optString("name"),actor.optString("el"));
        }
        s.show();
    }
    private void sourceOnly(ActorPackage file,int target,int archived){
        Sheet s=summary(file.document,true);
        s.body.addView(warn("这个角色包只有源图，缺少执行快照，无法直接模拟。请从桌面重新导出，或选用同版本排轴中的角色快照。"));
        s.option("从桌面排轴配对","只读取同编号、同修订且源图标识一致的角色。其他队员和动作不会导入。",
                ()->host.openFile(raw->install(file.pairedWith(parseObject(raw)),target)));
        for(int i=0;i<members().length();i++){
            if(file.actor.optString("id").equals(actor(i).optString("id"))){
                s.option("使用当前队员的执行快照","核对角色版本和源图标识",()->install(file.pairedWith(plan()),target));
                break;
            }
        }
        if(archived<0){
            s.submit("仅随方案保存",()->{
                JSONObject next=cloneObj(plan());
                if(next.has(ARCHIVE)&&next.optJSONArray(ARCHIVE)==null)throw new IllegalArgumentException("当前排轴使用了同名扩展，请先导出原件。");
                JSONArray files=a(next,ARCHIVE);
                for(int i=0;i<files.length();i++)if(at(files,i).toString().equals(file.document.toString())){
                    toast("这份源包已在当前方案中。");return;
                }
                files.put(cloneObj(file.document));
                put(next,ARCHIVE,files);
                lab.checked(next,()->toast("已保留原件，未更改当前角色。"));
            });
        }else s.submit("从存档移除",()->confirm("移除这份源包？","只从当前方案中移除，已启用的角色不受影响。可撤销。","移除",()->{
            JSONObject next=cloneObj(plan());
            JSONArray files=a(next,ARCHIVE);
            files.remove(archived);
            if(files.length()==0)next.remove(ARCHIVE);
            lab.checked(next,null);
        }));
        s.show();
    }
    void avatar(int index){
        JSONObject doc=ActorPackage.export(actor(index));
        Sheet s=summary(doc,false);
        s.option("导入并替换角色包","先查看文件内容，再确认替换",
                ()->host.openFile(raw->importActor(raw,index)));
        s.show();
    }
    private Sheet summary(JSONObject doc,boolean incoming){
        JSONObject a=o(doc,"actor");
        Sheet s=new Sheet(incoming?"导入角色包":"角色蓝图");
        s.body.addView(title(a.optString("name")));
        Elements.tone(s.body,a.optString("name"),str(a,"el",a.optString("element")));
        s.body.addView(note(actorSummary(a)));
        boolean desktop=DESKTOP.equals(doc.optString("format"));
        pair(s.body,"文件类型",desktop?"桌面角色包":"安卓角色快照");
        pair(s.body,"编号",a.optString("id"));
        if(doc.has("sources"))pair(s.body,"源图",o(doc,"sources").length()+" 项");
        else s.body.addView(note("此文件仅含执行快照。需要修改时，请在桌面使用对应的源文件。"));
        s.option("查看角色定义","只读查看动作、天赋与已绑定参数",()->inspect("角色定义",doc));
        s.body.addView(soft(desktop?"导出角色包":"导出安卓角色快照",()->host.export(
                desktop?"角色蓝图.actor.json":"角色快照.mobile-actor.json",pretty(doc))));
        return s;
    }
    void importActor(String raw){importActor(raw,-1);}
    private void importActor(String raw,int target){
        ActorPackage file=new ActorPackage(parseObject(raw));
        if(file.executable==null)sourceOnly(file,target,-1);
        else install(file,target);
    }
    private void install(ActorPackage file,int target){
        JSONObject a=file.executable;
        lab.request(obj("cmd","avatarMember","avatar",a),"核对角色包…",value->{
            int same=-1;
            for(int i=0;i<members().length();i++)if(a.optString("id").equals(actor(i).optString("id")))same=i;
            if(target>=0&&same>=0&&same!=target)
                throw new IllegalArgumentException("该角色已在其他位置。请在对应队员下替换角色包。");
            int index=target>=0?target:same;
            JSONObject previous=index<0?null:actor(index);
            JSONObject member=file.member(previous,(JSONObject)value);
            Sheet s=summary(file.document,true);
            if(file.executableKey.isEmpty())
                s.body.addView(note("角色和源图标识已核对。将使用配对排轴中的技能和公开参数，不会重新编译源图。"));
            if(same>=0){
                boolean newWeapon=!a.optString("type").equals(o(previous,"avatar").optString("type"));
                s.body.addView(note("将替换队中「"+name(same)+"」的角色蓝图，保留位置和练度。"+
                        (newWeapon?"武器类型已变，将换用"+lab.weapon(member)+"。":"沿用当前武器。")));
            }else if(index>=0)s.body.addView(note("将替换队中「"+name(index)+"」及其配装，保留这个位置的动作。"));
            else if(members().length()>=4)s.body.addView(note("队伍已满，下一步选择要替换的队员。"));
            else s.body.addView(note("将在当前队伍末尾加入此角色。"));
            Elements.team(s.body.getChildAt(s.body.getChildCount()-1),lab,members());
            s.submit(same>=0?"校验并替换蓝图":(index>=0||members().length()>=4?"继续替换":"校验并加入队伍"),
                    ()->lab.team.install(index,member));
            s.show();
        });
    }
}
