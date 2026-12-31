package cn.rotationlab.mobile;

import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.Locale;

import static cn.rotationlab.mobile.J.*;

/** One immutable plan snapshot and up to four optional rows of observations. */
final class PanelCalibration extends Panel {
    private final Sheet sheet;
    private final JSONObject source;
    private final LinearLayout tabs,body;
    private final TextView status,notes,save;
    private final JSONArray entries=arr();
    private JSONObject baseline,result;
    private int selected;
    PanelCalibration(Lab lab,int who){
        super(lab);
        source=cloneObj(plan());
        selected=who;
        sheet=new Sheet("核对开局面板");
        tabs=line();body=col();
        status=note("");notes=note("");
        for(int i=0;i<a(source,"team").length();i++)entries.put(obj());
        save=button("另存校准副本",()->{
            if(result!=null&&result.optJSONObject("copy")!=null)
                host.export("面板校准副本.json",pretty(result.optJSONObject("copy")));
        });
        save.setVisibility(View.GONE);
        add(sheet.body,tabs,body,status,notes);
        flex(sheet.footer,save);
        sheet.pending("核对读数",this::measure);
    }
    void open(){
        lab.request(obj("cmd","panel-calibrate","plan",source),"读取开局属性…",data->{
            baseline=(JSONObject)data;
            render(baseline);
            sheet.show();
        });
    }
    private void render(JSONObject data){
        result=data;
        status.setText(data.optString("summary"));
        status.setTextColor(data.optBoolean("accepted")?PRIMARY:data.optInt("measured")==0?HINT:WARNING);
        notes.setText(String.join("\n\n",strings(a(data,"notes"))));
        save.setVisibility(data.optJSONObject("copy")==null?View.GONE:View.VISIBLE);
        choose(selected);
    }
    private void choose(int who){
        selected=who;
        tabs.removeAllViews();body.removeAllViews();
        JSONArray party=a(source,"team");
        for(int i=0;i<party.length();i++){
            final int index=i;
            TextView t=tab(String.valueOf(i+1),i==who,()->choose(index));
            t.setContentDescription("核对第 "+(i+1)+" 位 · "+lab.name(at(party,i)));
            flex(tabs,t);
        }
        JSONObject member=at(party,who);
        TextView title=title(lab.name(member)+"  Lv."+member.optInt("level"));
        actorLabel(title,member);
        add(body,title,note("以相同队伍和增益下的开局面板为准。百分比填数字，未测项留空。"));
        LinearLayout header=line();
        for(String caption:new String[]{"属性","模拟 F0","实测"})flex(header,label(caption,13,HINT,true));
        body.addView(header);
        JSONArray cols=a(baseline,"columns");
        JSONObject values=at(entries,who);
        for(int j=0;j<cols.length();j++){
            JSONObject spec=at(cols,j);
            String key=spec.optString("key"),name=spec.optString("label");
            int digits=spec.optInt("digits");
            LinearLayout line=line();
            flex(line,label(name,13,INK,false));
            TextView value=label("",14,PRIMARY,true);
            value.setTag(key);
            flex(line,value);
            EditText e=input(values.optString(key,""),false);
            e.setHint("选填");e.setGravity(Gravity.CENTER);
            e.setContentDescription("实测"+name);
            e.setInputType(InputType.TYPE_CLASS_NUMBER|(digits==0?0:InputType.TYPE_NUMBER_FLAG_DECIMAL));
            onText(e,text->{
                put(values,key,text.trim());
                if(result==baseline)return;
                result=baseline;
                save.setVisibility(View.GONE);
                status.setText("读数已修改，请重新核对。");status.setTextColor(HINT);notes.setText("");
                refresh();
            });
            flex(line,e);body.addView(line);
        }
        refresh();
    }
    private void refresh(){
        JSONObject row=at(a(result,"rows"),selected),panel=o(row,"after");
        JSONArray cols=a(result,"columns");
        for(int j=0;j<cols.length();j++){
            JSONObject spec=at(cols,j);
            String key=spec.optString("key");
            TextView label=body.findViewWithTag(key);
            label.setText(String.format(Locale.ROOT,"%."+spec.optInt("digits")+"f",panel.optDouble(key)));
            label.setTextColor(strings(a(row,"missed")).contains(key)?WARNING:PRIMARY);
        }
    }
    private void measure(){
        JSONArray observed=arr();
        for(int i=0;i<entries.length();i++){
            JSONObject raw=at(entries,i),one=obj();
            for(String key:keys(raw)){
                String text=raw.optString(key);
                if(text.isEmpty())continue;
                try{
                    double n=Double.parseDouble(text);
                    if(!Double.isFinite(n)||n<0)throw new NumberFormatException();
                    put(one,key,n);
                }catch(NumberFormatException e){
                    throw new IllegalArgumentException("请核对第 "+(i+1)+" 位的"+lab.stat(key)+"。");
                }
            }
            observed.put(one);
        }
        lab.request(obj("cmd","panel-calibrate","plan",source,"observed",observed),
            "逐组核对强化档位…",data->{if(sheet.dialog.isShowing())render((JSONObject)data);});
    }
}
