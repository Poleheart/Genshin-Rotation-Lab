package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;
import java.util.function.IntConsumer;
import static cn.rotationlab.mobile.J.*;

/** The recent list stays small. Searches keep original positions so repeated names remain distinct. */
final class LocalCopies extends Panel {
    static final int RECENT=8;
    final boolean profile;
    final String key,nameKey,label;
    JSONObject removed;
    int removedAt;
    LocalCopies(Lab lab,boolean profiles){
        super(lab);profile=profiles;
        key=profile?"profiles":"plans";nameKey=profile?"label":"title";label=profile?"练度":"方案";
    }
    JSONArray list(){return a(lab.state,key);}
    String title(JSONObject entry){return str(entry,nameKey,"未命名"+label);}
    String description(JSONObject entry){
        if(profile){
            JSONObject m=o(entry,"member");
            return lab.name(m)+" · 等级 "+m.optInt("level")+" · "+lab.weapon(m)+"\n"+lab.team.sets(m);
        }
        JSONObject p=o(entry,"plan");
        List<String> names=new ArrayList<>();
        for(int i=0;i<a(p,"team").length();i++)names.add(lab.name(at(a(p,"team"),i)));
        return String.join("、",names)+"\n"+p.optInt("duration")+" 秒 · "+lab.target(p)+" · "+entry.optString("time");
    }
    void indexMember(StringBuilder out,JSONObject member){
        out.append(' ').append(member.optString("id")).append(' ').append(lab.name(member))
                .append(' ').append(lab.person(member).optString("alias"))
                .append(' ').append(lab.weapon(member)).append(' ').append(member.optString("weapon"))
                .append(' ').append(lab.element(lab.actorElement(member)));
        JSONArray pieces=a(member,"pieces");
        for(int i=0;i<pieces.length();i++){
            JSONObject piece=at(pieces,i);
            out.append(' ').append(lab.setName(member,piece.optString("set"))).append(' ').append(lab.stat(piece.optString("main")));
        }
    }
    List<Choice> index(){
        List<Choice> rows=new ArrayList<>();
        JSONArray entries=list();
        for(int i=entries.length()-1;i>=0;i--){
            JSONObject item=at(entries,i);
            StringBuilder tokens=new StringBuilder();
            if(profile)indexMember(tokens,o(item,"member"));
            else{
                JSONArray team=a(o(item,"plan"),"team");
                for(int j=0;j<team.length();j++)indexMember(tokens,at(team,j));
            }
            Choice row=new Choice(""+i,title(item),description(item),tokens.toString());
            if(profile)row.colored(lab.name(o(item,"member")),lab.actorElement(o(item,"member")));
            rows.add(row);
        }
        return rows;
    }
    void browse(Sheet sheet,IntConsumer open,Runnable back){
        JSONArray entries=list();
        if(removed!=null)sheet.option("恢复上次删除的"+label,"「"+title(removed)+"」 · 仅本次运行可恢复",()->{
            restore();lab.save(()->{toast("已恢复"+label+"副本");back.run();});
        });
        if(entries.length()==0){
            sheet.body.addView(note(profile?"在队伍中点「更多」，可以将当前角色和配装存为副本。":"还没有副本。可以先把当前方案另存，再改一件装备对照。"));
            return;
        }
        sheet.option("搜索"+label+"副本 · "+entries.length()+" 份","按名称、角色、武器和套装检索",()->{
            pick("本机"+label,index(),"",id->open.accept(Integer.parseInt(id)),true);
        });
        if(entries.length()>RECENT)sheet.body.addView(note("最近 "+RECENT+" 份 · 完整列表请点搜索"));
        for(int i=entries.length()-1;i>=Math.max(0,entries.length()-RECENT);i--){
            int position=i;
            JSONObject entry=at(entries,i);
            sheet.option(title(entry),description(entry),()->open.accept(position));
            if(profile){
                JSONObject member=o(entry,"member");
                QuickRoster.tintLast(sheet,lab.name(member),lab.actorElement(member));
            }
        }
    }
    void removeOption(Sheet menu,int index,JSONObject entry){
        menu.option("删除副本","保留当前草稿与队伍",()->confirm("删除这份"+label+"副本？",
                "「"+title(entry)+"」\n本次运行可从库中恢复最近删除的一份"+label+"。"+
                (removed==null?"":"上一次删除的「"+title(removed)+"」将无法再恢复。"),"删除",()->{
            remove(index,entry);
            lab.save(()->toast("已删除，可从库中恢复"));
        }));
    }
    void remove(int index,JSONObject entry){
        JSONArray entries=list();
        if(entries.optJSONObject(index)!=entry)throw new IllegalArgumentException("列表已经更新，请重新选择要删除的副本。");
        entries.remove(index);removed=entry;removedAt=index;
    }
    void restore(){
        if(removed==null)throw new IllegalArgumentException("没有可恢复的副本。");
        JSONArray old=list(),next=arr();
        int where=Math.min(old.length(),removedAt);
        for(int i=0;i<=old.length();i++){
            if(i==where)next.put(removed);
            if(i<old.length())next.put(at(old,i));
        }
        put(lab.state,key,next);
        if(lab.state.toString().getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT){
            put(lab.state,key,old);
            throw new IllegalArgumentException("恢复后将超过 16 MiB。请先备份资料，再精简当前草稿。");
        }
        removed=null;
    }
}
