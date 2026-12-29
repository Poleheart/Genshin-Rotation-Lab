package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.HashSet;
import java.util.Set;
import static cn.rotationlab.mobile.J.*;

/** Separate the desktop authoring form from the exact definition used by a simulator. */
final class ActorPackage {
    static final String ENVELOPE="mobileActorPackage", ARCHIVE="mobileActorSources";
    static final String DESKTOP="genshin-rotation/actor", SNAPSHOT="rotationlab/mobile-actor";
    final JSONObject document,actor,executable;
    final String executableKey;

    ActorPackage(JSONObject doc){this(doc,null);}
    private ActorPackage(JSONObject doc,JSONObject companion){
        document=doc;
        boolean desktop=DESKTOP.equals(doc.optString("format"));
        if(!(desktop||SNAPSHOT.equals(doc.optString("format")))||!versionOne(doc)||doc.optJSONObject("actor")==null)
            throw new IllegalArgumentException("请选择桌面角色包或旧安卓角色快照。");
        actor=o(doc,"actor");
        if(!versionOne(actor)||!actor.optString("id").matches("labactor[0-9a-f]{32}")||actor.optString("name").trim().isEmpty())
            throw new IllegalArgumentException("角色定义缺少可识别的编号、名称或版本。");
        JSONObject sources=o(doc,"sources");
        if(desktop&&(doc.has("sources")||doc.has("bindings"))){
            if(doc.optJSONObject("sources")==null||doc.optJSONArray("bindings")==null)
                throw new IllegalArgumentException("角色包的源图与绑定清单不完整。");
            JSONArray bindings=a(doc,"bindings");
            Set<String> entries=new HashSet<>(keys(sources));
            for(int i=0;i<bindings.length();i++){
                String key=bindings.optString(i);
                if(!entries.remove(key)||sources.optJSONObject(key)==null)
                    throw new IllegalArgumentException("角色包的源图与绑定清单不一致。");
            }
            if(!entries.isEmpty())throw new IllegalArgumentException("角色包存在未列入绑定清单的源图。");
        }
        if(companion!=null){executableKey="";executable=companion;}
        else if(desktop&&doc.has("compiledActor")){
            executableKey="compiledActor";executable=doc.optJSONObject(executableKey);
            if(executable==null)throw new IllegalArgumentException("角色执行快照不可用，请重新从桌面导出。");
        }else if(desktop&&!complete(actor,sources)){
            executableKey="";executable=null;
            return;
        }else {executableKey="actor";executable=actor;}
        if(!versionOne(executable)||!complete(executable,sources))
            throw new IllegalArgumentException("执行快照缺少绑定的技能或天赋，请重新从桌面导出。");
        for(String key:new String[]{"id","name","base","type","el"})
            if(!actor.optString(key).equals(executable.optString(key)))
                throw new IllegalArgumentException("角色执行快照与角色资料不一致。");
        if(!(actor.opt("revision") instanceof Number)||actor.optDouble("revision")!=executable.optDouble("revision"))
            throw new IllegalArgumentException("角色修订号不一致，请选择同一版本。");
        for(String slot:keys(sources)){
            String expected=o(sources,slot).optString("id");
            String actual=o(o(executable,"publicInputs"),slot).optString("id");
            if(actual.isEmpty())actual=o(o(executable,"passives"),slot).optString("id");
            if((companion!=null&&actual.isEmpty())||(!actual.isEmpty()&&!actual.equals(expected)))
                throw new IllegalArgumentException("无法核对「"+slot+"」源图标识，请从桌面重新导出带执行快照的角色包。");
        }
    }
    private static boolean versionOne(JSONObject value){
        return value.opt("version") instanceof Number&&value.optDouble("version")==1;
    }
    private static boolean complete(JSONObject value,JSONObject sources){
        for(String slot:keys(sources)){
            if(o(value,"moves").has(slot)){
                if(o(o(value,"moves"),slot).optJSONObject("graph")==null)return false;
            }else if(o(value,"traits").optJSONObject(slot)==null&&o(value,"passives").optJSONObject(slot)==null&&
                    a(o(value,"traitGroups"),slot).length()==0)return false;
        }
        return true;
    }
    ActorPackage pairedWith(JSONObject plan){
        JSONArray team=a(plan,"team");
        for(int i=0;i<team.length();i++){
            JSONObject member=at(team,i);
            if(actor.optString("id").equals(member.optString("id"))&&member.optJSONObject("avatar")!=null)
                return new ActorPackage(document,o(member,"avatar"));
        }
        throw new IllegalArgumentException("此排轴没有同编号的自定义角色，原方案保持不变。");
    }
    JSONObject member(JSONObject previous,JSONObject defaults){
        String id=actor.optString("id");
        if(executable==null||!id.equals(defaults.optString("id")))
            throw new IllegalArgumentException("角色校验结果和文件编号不一致。");
        boolean same=previous!=null&&id.equals(previous.optString("id"));
        JSONObject member=cloneObj(same?previous:defaults);
        if(same&&!actor.optString("type").equals(o(previous,"avatar").optString("type"))){
            for(String k:new String[]{"weapon","wl","wcap","refine","wp"}){
                if(defaults.has(k))put(member,k,defaults.opt(k));else member.remove(k);
            }
        }
        // Avoid saving a second copy of the (possibly large) executable snapshot.
        JSONObject wrapper=cloneObj(document);
        if(!executableKey.isEmpty())wrapper.remove(executableKey);
        put(member,ENVELOPE,obj("document",wrapper,"field",executableKey));
        put(member,"avatar",cloneObj(executable));
        return member;
    }
    static JSONObject export(JSONObject member){
        JSONObject envelope=o(member,ENVELOPE);
        JSONObject doc=cloneObj(o(envelope,"document"));
        if(!DESKTOP.equals(doc.optString("format"))&&!SNAPSHOT.equals(doc.optString("format")))
            return obj("format",SNAPSHOT,"version",1,"actor",cloneObj(o(member,"avatar")));
        String key=envelope.optString("field");
        if("actor".equals(key)||"compiledActor".equals(key))put(doc,key,cloneObj(o(member,"avatar")));
        return doc;
    }
}
