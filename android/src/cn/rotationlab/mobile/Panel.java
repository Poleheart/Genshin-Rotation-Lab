package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.List;
import java.util.function.Consumer;
import static cn.rotationlab.mobile.J.*;

abstract class Panel extends Ui {
    final Lab lab;
    Panel(Lab lab){super(lab.host);this.lab=lab;}
    JSONObject plan(){return lab.plan;}
    JSONObject catalog(){return lab.catalog;}
    JSONArray members(){return lab.members();}
    JSONObject actor(int i){return at(members(),i);}
    String name(int i){return lab.member(i);}
    <T extends android.view.View> T actorLabel(T view,JSONObject actor){
        Elements.tone(view,lab.name(actor),lab.actorElement(actor));
        return view;
    }
    <T extends android.view.View> T teamLabel(T view,JSONObject source){
        JSONArray team=a(source,"team");
        for(int i=0;i<team.length();i++)actorLabel(view,at(team,i));
        return view;
    }
    Choice teamChoice(Choice choice,JSONObject source){
        JSONArray team=a(source,"team");
        for(int i=0;i<team.length();i++){
            JSONObject actor=at(team,i);
            choice.colored(lab.name(actor),lab.actorElement(actor));
        }
        return choice;
    }
    JSONArray steps(){return lab.steps();}
    void redraw(){lab.render(true);}
    void edit(Consumer<JSONObject> action){lab.change(action);}
    void raw(String title,JSONObject value,Consumer<JSONObject> save){
        String text=pretty(value);
        if(text.length()>500000)throw new IllegalArgumentException("内容过大，请导出文件后分段编辑。");
        Form f=new Form(title,obj("json",text));
        f.hint("修改后先做完整校验。关闭面板会放弃本次输入。");
        f.text("json","JSON",1000000,true).setTypeface(android.graphics.Typeface.MONOSPACE);
        f.save("校验并应用",data->save.accept(parseObject(data.optString("json"))));
    }
}
