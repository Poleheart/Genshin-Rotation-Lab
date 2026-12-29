package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.HashSet;
import java.util.Locale;
import java.util.Set;

import static cn.rotationlab.mobile.J.*;

/** A portable, append-only library. Simulation results and inventory never enter this archive. */
final class LibraryArchive extends Panel {
    static final String FORMAT="rotationlab/mobile-library";
    static final String[] GROUPS={"plans","profiles"};
    LibraryArchive(Lab lab){super(lab);}

    void show(){
        Sheet s=new Sheet("备份方案与练度");
        add(s.body,title(host.files.account()),note("当前草稿 1 份 · 方案副本 "+a(lab.state,"plans").length()+
                " 份 · 角色练度 "+a(lab.state,"profiles").length()+" 份"));
        s.option("导出资料备份","草稿、全部方案副本和练度"+(host.files.uid.isEmpty()?"":"，明文包含 UID "+host.files.uid),this::export);
        s.option("合并资料备份","先看新增数量。只添加副本，不替换当前草稿",()->new Accounts(lab).open(Accounts.ARCHIVE,-1));
        if(host.files.workspace.hasDamaged())
            s.option("导出待修复的旧存档","保留原始字节，含工作草稿和副本",()->host.exportDamaged(host.files.workspace,"旧存档"));
        s.body.addView(note("备份是明文文件，建议存放在自己的本机目录。个人背包请从「背包与试配」单独备份。模拟结果、练习库存和撤销历史不在此文件中。"));
        s.show();
    }
    static JSONObject archive(JSONObject state,JSONObject draft,String time){
        return obj("format",FORMAT,"version",1,"time",time,"draft",draft,
                "plans",a(state,"plans"),"profiles",a(state,"profiles"));
    }
    void export(){
        String stamp=new SimpleDateFormat("yyyy-MM-dd HH-mm",Locale.ROOT).format(new Date());
        String text=Accounts.tagged(archive(lab.state,plan(),stamp),host.files.uid).toString();
        if(text.getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT)
            throw new IllegalArgumentException("备份超过 16 MiB，请先逐份导出较大的方案。");
        host.export("排轴资料 "+stamp+".library.json",text);
    }
    static void validatePlan(JSONObject p){
        JSONArray team=a(p,"team");
        if(team.length()==0||team.length()>4||p.optJSONArray("steps")==null)
            throw new IllegalArgumentException("备份中有不完整的队伍或排轴。");
        for(int i=0;i<team.length();i++)if(str(at(team,i),"id","").isEmpty())
            throw new IllegalArgumentException("备份队伍中的角色缺少编号。");
        JSONArray steps=a(p,"steps");
        for(int i=0;i<steps.length();i++)if(steps.optJSONObject(i)==null)
            throw new IllegalArgumentException("备份中的动作格式不正确。");
    }
    static final class Merge {
        final JSONArray plans=new JSONArray(),profiles=new JSONArray();
        int duplicates,renamed;
        Merge(JSONObject current,JSONObject file){
            if(!FORMAT.equals(file.optString("format"))||file.optInt("version")!=1||
                    file.optJSONArray("plans")==null||file.optJSONArray("profiles")==null||file.optJSONObject("draft")==null)
                throw new IllegalArgumentException("请选择从「备份方案与练度」导出的完整资料。单个排轴请在「导入排轴」中打开。");
            for(String group:GROUPS){
                boolean plan=group.equals("plans");
                String content=plan?"plan":"member",name=plan?"title":"label";
                Set<String> seen=new HashSet<>(),titles=new HashSet<>();
                JSONArray old=a(current,group),incoming=a(file,group);
                for(int i=0;i<old.length();i++){
                    JSONObject entry=at(old,i);
                    seen.add(o(entry,content).toString());
                    titles.add(entry.optString(name));
                }
                // The incoming draft is appended last so it is easy to find at the top.
                for(int i=0;i<incoming.length()+(plan?1:0);i++){
                    JSONObject entry;
                    if(i==incoming.length()){
                        JSONObject draft=o(file,"draft");
                        entry=obj(name,str(draft,"title","未命名")+" · 导入的草稿",content,draft,"time",file.optString("time"));
                    }else entry=at(incoming,i);
                    JSONObject value=o(entry,content);
                    if(plan)validatePlan(value);
                    else if(value.optString("id").isEmpty()||value.optJSONArray("pieces")==null)
                        throw new IllegalArgumentException("备份中有不完整的角色练度。");
                    if(!seen.add(value.toString())){duplicates++;continue;}
                    JSONObject copy=cloneObj(entry);
                    String base=entry.optString(name).trim();
                    if(base.isEmpty())base=plan?"导入的方案":"导入的练度";
                    String title=base;
                    int n=1;
                    while(!titles.add(title))title=base+" · "+(++n);
                    if(!base.equals(title))renamed++;
                    put(copy,name,title);
                    if(plan)put(copy,"fromArchive",true);
                    (plan?plans:profiles).put(copy);
                }
            }
        }
        int count(){return plans.length()+profiles.length();}
        void append(JSONObject state){
            JSONArray saved=a(state,"plans"),actors=a(state,"profiles");
            int p=saved.length(),c=actors.length();
            try{
                for(int i=0;i<plans.length();i++)saved.put(at(plans,i));
                for(int i=0;i<profiles.length();i++)actors.put(at(profiles,i));
                if(state.toString().getBytes(StandardCharsets.UTF_8).length>PrivateFiles.LIMIT)
                    throw new IllegalArgumentException("合并后将超出本机 16 MiB 容量。请先导出并清理不再使用的副本。");
            }catch(RuntimeException e){
                while(saved.length()>p)saved.remove(saved.length()-1);
                while(actors.length()>c)actors.remove(actors.length()-1);
                throw e;
            }
        }
    }
    static String names(JSONArray rows,String key){
        StringBuilder text=new StringBuilder();
        for(int i=rows.length()-1;i>=Math.max(0,rows.length()-6);i--){
            if(text.length()>0)text.append('\n');
            text.append(at(rows,i).optString(key));
        }
        if(rows.length()>6)text.append("\n另有 ").append(rows.length()-6).append(" 份");
        return text.toString();
    }
    void preview(JSONObject file){
        Accounts.checkTarget(Accounts.declared(file.toString()),host.files.uid);
        Merge change=new Merge(lab.state,file);
        Sheet s=new Sheet("合并资料备份");
        s.body.addView(title("导入到"+host.files.account()));
        add(s.body,title("新增 "+change.plans.length()+" 份方案和 "+change.profiles.length()+" 份练度"),
                note("跳过 "+change.duplicates+" 份相同内容 · "+change.renamed+" 份同名资料已加序号"));
        if(change.plans.length()>0)add(s.body,title("方案副本"),note(names(change.plans,"title")));
        if(change.profiles.length()>0)add(s.body,title("角色练度"),note(names(change.profiles,"label")));
        if(change.count()>0){
            s.body.addView(note("原草稿、已有副本和个人背包都会保留。备份里的草稿只作为副本加入，打开时再校验。"));
            s.submit("确认合并",()->{
                change.append(lab.state);
                lab.save(()->{toast("已新增 "+change.count()+" 份资料");lab.library.show();});
            });
        }else s.body.addView(note("内容已在本机，没有需要合并的项目。"));
        s.show();
    }
}
