package cn.rotationlab.mobile;

import android.app.AlertDialog;

import org.json.JSONArray;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.util.HashSet;
import java.util.LinkedHashSet;
import java.util.Set;

import static cn.rotationlab.mobile.J.*;

/** Append local profile snapshots. The incoming file and any equipped inventory stay untouched. */
final class RosterImport extends Panel {
    final JSONArray additions=arr();
    final Set<String> ids=new LinkedHashSet<>();
    final Set<String> seen=new HashSet<>(),titles=new HashSet<>();
    int duplicates,partial;

    RosterImport(Lab lab){
        super(lab);
        JSONArray saved=lab.team.profileCopies.list();
        for(int i=0;i<saved.length();i++){
            JSONObject entry=at(saved,i);
            seen.add(identity(entry));titles.add(entry.optString("label"));
        }
    }

    private static String identity(JSONObject entry){
        return arr(o(entry,"member"),entry.optInt("count",5),a(entry,"notes")).toString();
    }

    void parseFile(JSONObject file){
        Accounts.checkTarget(Accounts.declared(file.toString()),host.files.uid);
        if(file.optJSONObject("characters")!=null){
            JSONObject characters=o(file,"characters");
            for(String key:keys(characters)){
                JSONObject row=o(characters,key);
                addEntry(key,row,o(row,"c"),"桌面同步");
            }
        }else if(file.optJSONArray("profiles")!=null){
            JSONArray rows=a(file,"profiles");
            for(int i=0;i<rows.length();i++)addEntry(null,at(rows,i),o(at(rows,i),"member"),"导入练度");
        }else if(file.optJSONObject("member")!=null)addEntry(null,file,o(file,"member"),"导入练度");
        else if(file.optJSONObject("c")!=null)addEntry(null,file,o(file,"c"),"桌面同步");
        else addEntry(null,obj(),file,"角色文件");
        if(ids.isEmpty())throw new IllegalArgumentException("文件中没有角色练度。");
    }

    private void addEntry(String expected,JSONObject row,JSONObject actor,String fallback){
        String id=str(actor,"id","").trim();
        if(id.isEmpty()||expected!=null&&!expected.equals(id)||actor.optJSONArray("pieces")==null)
            throw new IllegalArgumentException("角色编号与记录不符或缺少配装。请选择完整的角色练度文件。");
        if(!lab.people.containsKey(id)&&actor.optJSONObject("avatar")==null)
            throw new IllegalArgumentException("暂时无法识别角色 "+id+"。请核对文件或单独导入对应角色蓝图。");
        JSONObject member=cloneObj(actor);
        // Account markers belong to the wrapper, never to a draft or a shared member file.
        for(String key:keys(member))if(key.equalsIgnoreCase("uid")||key.equalsIgnoreCase("gameUid")||
                key.equalsIgnoreCase("game_uid"))member.remove(key);
        String source=str(row,"source",fallback).trim();
        if(source.isEmpty())source=fallback;
        String time=str(row,"time","").trim();
        JSONObject copy=obj("member",member,"source",source,"time",time);
        if(row.has("count"))put(copy,"count",row.optInt("count",0));
        if(row.optJSONArray("notes")!=null)put(copy,"notes",a(row,"notes"));
        ids.add(id);
        if(!seen.add(identity(copy))){duplicates++;return;}
        String label=str(row,"label","").trim();
        if(label.isEmpty())label=lab.name(member)+" · "+source+(time.isEmpty()?"":" · "+time);
        String title=label;
        for(int n=2;!titles.add(title);n++)title=label+" · "+n;
        put(copy,"label",title);
        if(!QuickRoster.issues(copy).isEmpty())partial++;
        additions.put(copy);
    }

    void preview(JSONObject file,int target){
        parseFile(file);
        Sheet s=new Sheet("导入角色练度");
        add(s.body,title("导入到"+host.files.account()),
                note(ids.size()+" 位角色 · 新增 "+additions.length()+" 份 · 跳过 "+duplicates+" 份相同练度"));
        if(additions.length()>0)s.body.addView(note(LibraryArchive.names(additions,"label")));
        if(partial>0)s.body.addView(warn(partial+" 份配装或属性需要核对，入队前会逐项提示。"));
        s.body.addView(note("仅添加练度副本，已有配装和当前排轴保持不变。点角色卡片后可带入队伍。"));
        if(additions.length()==0)s.submit("查看已有角色",()->new QuickRoster(lab).show(target,ids,CharacterGrid.SAVED));
        else s.submit("保存并选人",()->append(target));
        s.show();
    }

    void append(int target){
        JSONArray saved=lab.team.profileCopies.list();
        int before=saved.length();
        for(int i=0;i<additions.length();i++)saved.put(at(additions,i));
        Runnable revert=()->{while(saved.length()>before)saved.remove(saved.length()-1);};
        if(lab.state.toString().getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT){
            revert.run();
            throw new IllegalArgumentException("导入后超过本机 16 MiB 容量，请先导出并精简副本。");
        }
        AlertDialog wait=new AlertDialog.Builder(host).setMessage("正在保存角色练度…").setCancelable(false).show();
        lab.save(()->{
            wait.dismiss();
            toast("已保存 "+additions.length()+" 份练度");
            new QuickRoster(lab).show(target,ids,CharacterGrid.SAVED);
        },()->{wait.dismiss();revert.run();});
    }
}
