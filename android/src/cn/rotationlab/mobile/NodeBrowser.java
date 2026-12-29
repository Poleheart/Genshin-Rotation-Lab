package cn.rotationlab.mobile;

import android.view.KeyEvent;
import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Read-only, paginated inspection of source documents and execution traces. */
final class NodeBrowser extends Panel {
    static final int PAGE=30;
    private final JSONObject document;
    final List<Object> route=new ArrayList<>();
    final Sheet sheet;
    int offset;
    NodeBrowser(Lab lab,String title,JSONObject value){
        super(lab);
        document=value;
        sheet=new Sheet(title);
        colorActor(sheet.heading,document);
        sheet.dialog.setOnKeyListener((d,k,event)->{
            if(sheet.expanded||k!=KeyEvent.KEYCODE_BACK||route.isEmpty())return false;
            if(event.getAction()==KeyEvent.ACTION_UP)up();
            return true;
        });
    }
    private void colorActor(android.view.View view,JSONObject source){
        JSONObject actor=source.optJSONObject("actor");
        if(actor==null)actor=source.optJSONObject("avatar");
        if(actor==null&&source.has("el")&&source.has("name"))actor=source;
        if(actor!=null)Elements.tone(view,actor.optString("name"),str(actor,"el",actor.optString("element")));
    }
    static Object child(Object value,Object key){
        return value instanceof JSONObject?((JSONObject)value).opt((String)key):((JSONArray)value).opt((Integer)key);
    }
    static int count(Object value){
        return value instanceof JSONObject?((JSONObject)value).length():value instanceof JSONArray?((JSONArray)value).length():0;
    }
    static String summary(Object value){
        if(value instanceof JSONObject){
            JSONObject item=(JSONObject)value;
            for(String k:new String[]{"name","label","type","op","event","node","id","shape","kind"})
                if(item.opt(k) instanceof String&&!item.optString(k).isEmpty())return item.optString(k);
            return item.length()+" 个字段";
        }
        if(value instanceof JSONArray)return count(value)+" 项";
        if(value==JSONObject.NULL)return "空值";
        if(value instanceof Boolean)return (Boolean)value?"开启":"关闭";
        String s=String.valueOf(value);
        return s.length()>100?s.substring(0,95)+"…":s;
    }
    static String labelOf(String key){
        switch(key){
            case "name":return "名称";case "id":return "标识";case "node":return "节点编号";case "type":return "类型";
            case "source":return "源图";case "spec":case "program":return "执行定义";case "nodes":return "节点";
            case "links":return "连线";case "groups":return "节点组";case "moves":return "动作";case "programs":return "程序";
            case "start":return "开始";case "after":return "延迟帧";case "when":return "条件";case "do":return "执行";
            case "followOn":return "前招结果";case "followWindow":return "衔接时限";
            case "rules":return "触发规则";case "event":return "事件";case "variables":return "变量";case "timeline":return "时间线";
            case "graph":return "动作图";case "passives":return "天赋";case "traits":return "特性";case "effects":return "效果";
            case "skill":return "元素战技";case "burst":return "元素爆发";case "charge":return "重击";
            case "inputs":case "publicInputs":return "公开参数";case "value":return "数值";case "default":return "默认值";
            case "revision":return "修订";case "launch":return "发射";case "area":return "范围";case "damage":return "伤害";
            case "aura":return "附着";case "element":return "元素";case "mult":return "倍率";case "const":return "常数";
            case "duration":return "时长";case "frames":return "帧数";case "targets":return "目标";case "modifiers":return "修正组";
            case "events":return "阶段事件";case "behaviors":return "行动组";case "actions":return "操作";case "enabled":return "启用";
            default:return key;
        }
    }
    Object current(){Object node=document;for(Object k:route)node=child(node,k);return node;}
    void show(){
        render();
        sheet.show();
    }
    void up(){route.remove(route.size()-1);offset=0;render();}
    void render(){
        LinearLayout box=sheet.body;
        box.removeAllViews();
        Object node=current();
        if(!route.isEmpty()){
            List<String> parts=new ArrayList<>();
            for(Object step:route)parts.add(step instanceof Integer?"第 "+((Integer)step+1)+" 项":labelOf((String)step));
            box.addView(item("返回上一级",String.join(" / ",parts),"",this::up));
        }else box.addView(note("只读查看，点开条目可查看详细内容。"));
        int count=count(node);
        List<String> keys=node instanceof JSONObject?keys((JSONObject)node):null;
        if(count==0)box.addView(note("这里没有内容。"));
        for(int i=offset;i<count&&i<offset+PAGE;i++){
            Object k=keys==null?i:keys.get(i);
            Object value=child(node,k);
            String name=k instanceof Integer?"第 "+(i+1)+" 项":labelOf((String)k);
            if("after".equals(k)&&value instanceof String&&node instanceof JSONObject&&((JSONObject)node).has("shape"))
                name="前置招式";
            boolean group=value instanceof JSONArray||value instanceof JSONObject;
            String label=k instanceof String&&!name.equals(k)?name+" · "+k:name;
            LinearLayout row=item(label,summary(value),group?count(value)+" 项":"",()->{
                if(group){route.add(k);offset=0;render();}else details(label,String.valueOf(value));
            });
            if(value instanceof JSONObject)colorActor(row,(JSONObject)value);
            else if("name".equals(k)&&node instanceof JSONObject)colorActor(row,(JSONObject)node);
            box.addView(row);
        }
        if(count>PAGE){
            LinearLayout row=line();
            if(offset>0)flex(row,button("上一页",()->{offset-=PAGE;render();}));
            flex(row,note((offset+1)+"–"+Math.min(offset+PAGE,count)+" / "+count));
            if(offset+PAGE<count)flex(row,button("下一页",()->{offset+=PAGE;render();}));
            box.addView(row);
        }
        sheet.scroll.scrollTo(0,0);
    }
}
