package cn.rotationlab.mobile;

import android.app.AlertDialog;
import android.text.InputType;
import android.util.JsonReader;
import android.util.JsonToken;

import org.json.JSONObject;

import java.io.IOException;
import java.io.StringReader;
import java.util.List;
import java.util.regex.Pattern;

import static cn.rotationlab.mobile.J.*;

/** A UID is an offline file namespace. Drafts themselves remain ordinary, portable plans. */
final class Accounts extends Panel {
    static final int AUTO=0, PROFILE=1, INVENTORY=2, ARCHIVE=3, BACKUP=4;
    private static final Pattern GAME_ID=Pattern.compile("[0-9]{9,10}");
    static boolean valid(String value){return value!=null&&GAME_ID.matcher(value).matches();}
    static String accountName(String uid){return uid.isEmpty()?"独立离线档":"UID "+uid;}
    Accounts(Lab lab){super(lab);}

    void show(){
        Sheet menu=new Sheet("练度与背包");
        menu.option(host.files.account(),"切换或新建 UID · 各档草稿和资料分开保存",()->choose(null));
        menu.option("我的角色","从已存练度和背包选配装，点角色入队",()->new QuickRoster(lab).show(-1));
        menu.option("角色同步","离线导入桌面练度、角色 JSON 或背包扫描文件",()->open(AUTO,-1));
        menu.option("练度库","已存 "+lab.team.profileCopies.list().length()+" 份 · 查看、导出与恢复",()->lab.team.profiles(-1));
        menu.option("背包与试配","扫描结果、装备与材料",()->{
            Inventory bag=lab.tools.inventory;
            bag.sample=false;bag.show();
        });
        menu.body.addView(note("只读取你主动选择的文件。不会登录游戏或联网。"));
        menu.show();
    }

    void choose(Incoming input){
        Sheet menu=new Sheet(input==null?"切换档案":"选择导入目标");
        menu.body.addView(note("当前是"+host.files.account()+"。每个档案分别保留草稿、方案副本、练度和背包。"));
        menu.option("新建或输入 UID","9 或 10 位游戏 UID",()->{
            Form form=new Form("游戏 UID",obj("uid",""));
            form.hint("仅作为本机档案编号。无需登录或填写密码。");
            form.text("uid","游戏 UID",32,false).setInputType(InputType.TYPE_CLASS_NUMBER);
            form.save("下一步",value->{
                String id=value.optString("uid").trim();
                if(!valid(id))throw new IllegalArgumentException("请输入完整的 9 位或 10 位数字 UID。");
                requestScope(id,input);
            });
        });
        List<String> ids=host.files.known();
        ids.add("");
        for(String id:ids){
            boolean current=id.equals(host.files.uid);
            String info=id.isEmpty()?"旧版本未绑定 UID 的资料":"本机档案";
            menu.option(accountName(id),(current?"当前 · ":"")+info,()->requestScope(id,input));
        }
        menu.show();
    }

    void requestScope(String id,Incoming input){
        if(input!=null)input.check(id);
        if(id.equals(host.files.uid)){
            if(input!=null)preview(input);
            else show();
            return;
        }
        String message="会先保存"+host.files.account()+"的排轴，再打开"+accountName(id)+"自己的草稿、方案副本、练度和背包。切回后可继续原来的排轴。撤销记录和练习背包不会跨档保留。";
        if(input!=null)message+="\n\n只会打开文件预览。确认导入后才写入目标档案。";
        confirm("切换到"+accountName(id)+"？",message,"保存并切换",()->switchTo(id,input));
    }

    private void switchTo(String id,Incoming input){
        AlertDialog waiting=new AlertDialog.Builder(host).setMessage("正在保存并切换档案…").setCancelable(false).show();
        lab.save(()->host.files.select(id,()->{
            waiting.dismiss();
            if(host.isFinishing()||host.isDestroyed())return;
            // A target slot in the old draft cannot be reused in a different account.
            host.nextImport=input==null?null:input.forAccount(id);
            host.recreate();
        },reason->{waiting.dismiss();alert("未切换档案",reason);}),waiting::dismiss);
    }

    void open(int kind,int target){
        host.openFile(raw->read(raw,kind,target));
    }

    void read(String raw,int kind,int target){
        AlertDialog waiting=new AlertDialog.Builder(host).setMessage("正在核对文件归属…").setCancelable(false).show();
        host.files.task(()->{
            try{
                Incoming input=new Incoming(raw,kind,target);
                host.runOnUiThread(()->{
                    waiting.dismiss();
                    if(!host.isDestroyed()&&!host.isFinishing())run(()->accept(input));
                });
            }catch(RuntimeException e){
                host.runOnUiThread(()->{waiting.dismiss();alert("文件未导入",msg(e));});
            }
        });
    }
    void accept(Incoming input){
        if(!input.uid.isEmpty()){
            if(input.uid.equals(host.files.uid))preview(input);
            else requestScope(input.uid,input);
            return;
        }
        Sheet menu=new Sheet("文件未标注 UID");
        menu.body.addView(note("请指定归属。下一步会预览内容。"));
        menu.option("导入到"+host.files.account(),"当前档案",()->preview(input));
        menu.option("选择其他档案","切换或新建 UID",()->choose(input));
        menu.show();
    }
    void preview(Incoming input){
        input.check(host.files.uid);
        String raw=input.raw;
        if(input.kind==PROFILE)new RosterImport(lab).preview(parseObject(raw),input.target);
        else if(input.kind==ARCHIVE)new LibraryArchive(lab).preview(parseObject(raw));
        else{
            Inventory bag=lab.tools.inventory;
            if(input.kind==BACKUP)bag.ready(()->bag.restoreBackup(parseObject(raw)));
            else bag.ready(()->bag.previewScan(raw,false,obj()));
        }
    }

    /** Retained in process memory for a single Activity recreation, never saved in a Bundle. */
    static final class Incoming{
        final String raw,uid;
        final int kind,target;
        Incoming(String raw,int requested,int target){
            Header info=inspect(raw);
            this.raw=raw;
            this.uid=info.uid;
            this.target=target;
            if(requested==AUTO){
                if(LibraryArchive.FORMAT.equals(info.format))kind=ARCHIVE;
                else if(Inventory.FORMAT.equals(info.format))kind=BACKUP;
                else kind=info.profile?PROFILE:INVENTORY;
            }else if(requested==INVENTORY&&Inventory.FORMAT.equals(info.format))kind=BACKUP;
            else kind=requested;
        }
        private Incoming(String raw,int kind,int target,String uid){
            this.raw=raw;this.kind=kind;this.target=target;this.uid=uid;
        }
        void check(String actual){checkTarget(uid,actual);}
        Incoming forAccount(String actual){check(actual);return new Incoming(raw,kind,-1,actual);}
    }
    static void checkTarget(String declared,String actual){
        if(!declared.isEmpty()&&!declared.equals(actual))
            throw new IllegalArgumentException("文件属于 UID "+declared+"，当前是"+accountName(actual)+"。请切换后再导入。");
    }

    static final class Header{
        String uid="",format="";
        boolean profile;
    }
    static String declared(String raw){return inspect(raw).uid;}

    /**
     * Check repeated keys before JSON object parsing can discard them. Route scans without
     * constructing a second large inventory on the UI thread.
     */
    static Header inspect(String raw){
        Header info=new Header();
        int p=raw.startsWith("\uFEFF")?1:0;
        while(p<raw.length()&&Character.isWhitespace(raw.charAt(p)))p++;
        if(raw.startsWith("key,count,state,date",p))return info;
        try(JsonReader reader=new JsonReader(new StringReader(p==0?raw:raw.substring(p)))){
            readUid(reader,info,0);
            if(reader.peek()!=JsonToken.END_DOCUMENT)throw new IOException();
            return info;
        }catch(IOException|IllegalStateException e){
            throw new IllegalArgumentException("请选取完整的角色、背包、资料备份 JSON 或材料清单 CSV。");
        }
    }
    private static void readUid(JsonReader input,Header info,int depth)throws IOException{
        if(depth>100)throw new IllegalArgumentException("文件层级过深，无法核对 UID。");
        if(input.peek()==JsonToken.BEGIN_OBJECT){
            input.beginObject();
            while(input.hasNext()){
                String key=input.nextName();
                if(depth==0){
                    if("format".equals(key)&&input.peek()==JsonToken.STRING){
                        info.format=input.nextString();
                        continue;
                    }
                    if("pieces".equals(key)||"member".equals(key)||"c".equals(key)||"profiles".equals(key)||
                            "characters".equals(key)&&input.peek()==JsonToken.BEGIN_OBJECT)info.profile=true;
                }
                if(key.equalsIgnoreCase("uid")||key.equalsIgnoreCase("gameUid")||key.equalsIgnoreCase("game_uid")){
                    JsonToken type=input.peek();
                    if(type!=JsonToken.STRING&&type!=JsonToken.NUMBER)
                        throw new IllegalArgumentException("文件中的 UID 应为完整的 9 位或 10 位数字。");
                    String value=input.nextString();
                    if(!valid(value))throw new IllegalArgumentException("文件中的 UID 应为完整的 9 位或 10 位数字。");
                    if(!info.uid.isEmpty()&&!info.uid.equals(value))throw new IllegalArgumentException("文件中有多个不同的 UID。请按游戏 UID 分开导入。");
                    info.uid=value;
                }else readUid(input,info,depth+1);
            }
            input.endObject();
        }else if(input.peek()==JsonToken.BEGIN_ARRAY){
            input.beginArray();
            while(input.hasNext())readUid(input,info,depth+1);
            input.endArray();
        }else input.skipValue();
    }

    static JSONObject tagged(JSONObject wrapper,String uid){
        if(valid(uid))put(wrapper,"uid",uid);
        return wrapper;
    }
}
