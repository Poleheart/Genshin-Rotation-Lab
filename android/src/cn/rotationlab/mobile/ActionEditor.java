package cn.rotationlab.mobile;

import android.text.InputType;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.widget.EditText;
import android.widget.CheckBox;
import android.graphics.Typeface;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;
import java.util.Collections;
import java.util.List;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** A temporary selection, committed as one edit. Changing pages cannot paint over a new draft. */
final class ActionEditor extends Panel {
    private final Rotation r;
    private final ActionBoard board;
    private final int index,home;
    private final JSONObject original,initial;
    private final boolean adding;
    private final Sheet sheet;
    private int selected,destination,slot;
    private String key;
    private final EditText times,position,params;
    private final LinearLayout people=col(),keys=col(),zones=line();
    private final TextView actionTitle,unit,showParams,addParam;
    private final CheckBox dash,late;
    private final LinearLayout chargeOptions=line();
    private static final String[] CODES={"skill","burst","attack","charge","dash","jump","wait","low_plunge"};
    private static final String[] TITLES={"战技","爆发","普攻","重击","冲刺","跳跃","等待","下落"};

    ActionEditor(Rotation owner,int index){
        super(owner.lab);r=owner;board=r.board;this.index=index;
        adding=index<0;original=plan();initial=adding?obj():at(steps(),index);
        home=destination=r.zone;
        selected=clamp(initial.optInt("who",r.selectedMember),0,members().length()-1);
        key=initial.optString("key","skill");
        if(adding&&!allowed(selected,key))key=firstKey();
        sheet=new Sheet(adding?"添加动作":"编辑第 "+(index+1)+" 步");
        times=number("输入次数",initial.optInt("times",Rotation.length(key)?30:1));
        slot=adding?r.count(home)+1:index-Rotation.endOf(steps(),home-1)+1;
        position=number("区内序号",slot);
        unit=label("次数",14,INK,true);
        actionTitle=label("",13,HINT,false);
        params=input(initial.optString("params"),false);
        params.setContentDescription("动作参数");
        addParam=lab.team.parameterButton(params,this::paramChoices);
        dash=chargeOption("重击后冲刺","dashAfter");
        late=chargeOption("延后冲刺","lateDash");
        flex(chargeOptions,dash);flex(chargeOptions,late);
        params.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(399)});
        showParams=soft("动作参数",()->{
            params.setVisibility(params.getVisibility()==View.VISIBLE?View.GONE:View.VISIBLE);
            refreshParams();
            if(params.getVisibility()==View.VISIBLE){
                sheet.scroll.post(()->sheet.scroll.smoothScrollTo(0,sheet.body.getHeight()));
                if(paramChoices().length()==0)params.requestFocus();
            }
        });
        params.setVisibility(params.length()>0?View.VISIBLE:View.GONE);
    }
    private CheckBox chargeOption(String name,String flag){
        CheckBox check=new CheckBox(host);check.setText(name);
        check.setTextColor(INK);sizeText(check,14);check.setMinHeight(dp(48));
        check.setChecked(initial.optBoolean(flag));return check;
    }
    private boolean neferCharge(){return "nefer".equals(actor(selected).optString("id"))&&"charge".equals(key);}
    private JSONArray paramChoices(){return a(o(lab.person(actor(selected)),"params"),key);}
    private void refreshParams(){
        boolean open=params.getVisibility()==View.VISIBLE;
        addParam.setVisibility(open&&paramChoices().length()>0?View.VISIBLE:View.GONE);
        showParams.setText(open?"收起参数":"动作参数");
        chargeOptions.setVisibility(neferCharge()?View.VISIBLE:View.GONE);
    }
    private boolean allowed(int who,String action){
        JSONObject keys=o(lab.person(actor(who)),"actions");
        return keys.length()>0?keys.has(action):o(catalog(),"actions").has(action);
    }
    private String firstKey(){
        for(String s:CODES)if(allowed(selected,s))return s;
        List<Choice> result=r.actions(selected);
        return result.isEmpty()?"":result.get(0).key;
    }
    private boolean narrow(){
        android.content.res.Configuration screen=host.getResources().getConfiguration();
        return screen.screenWidthDp<365||screen.fontScale>1.16f;
    }
    private void refreshActors(){
        people.removeAllViews();
        LinearLayout row=line();row.setBaselineAligned(false);people.addView(row);
        for(int i=0;i<members().length();i++){
            final int who=i;boolean active=i==selected;
            LinearLayout cell=col();cell.setGravity(Gravity.CENTER);
            int ink=Elements.ink(lab.actorElement(actor(i)));
            pad(cell,1,6);
            cell.addView(board.portrait(i,36,false),size(dp(36),dp(36)));
            gap(cell,4);
            TextView tag=board.text(name(i),narrow()?12:13,ink,true);cell.addView(tag);
            cell.setBackground(bg(active?ActionBoard.wash(ink):BG,9,active?ink:BORDER));
            cell.setSelected(active);
            cell.setContentDescription("选择队员 "+name(i));
            clickable(cell,()->{
                if(who==selected)return;
                selected=who;
                if(!allowed(selected,key))changeKey(firstKey());
                else{
                    params.setText(selected==initial.optInt("who",-1)&&key.equals(initial.optString("key"))?initial.optString("params"):"");
                    refreshActions();
                }
                refreshActors();
            });
            if(i>0)gap(row,5);flex(row,cell);
        }
    }
    private void changeKey(String k){
        if(!k.equals(key)){
            if(k.equals(initial.optString("key"))&&selected==initial.optInt("who",-1)){
                times.setText(""+initial.optInt("times",1));
                params.setText(initial.optString("params"));
            }else{
                if(Rotation.length(k)||Rotation.length(key))times.setText(Rotation.length(k)?"30":"1");
                params.setText("");
            }
            key=k;
        }
        refreshActions();
    }
    private void refreshActions(){
        keys.removeAllViews();refreshParams();
        int n=0;
        LinearLayout row=null;
        int cols=host.getResources().getConfiguration().fontScale>1.26f?3:4;
        for(int j=0;j<CODES.length;j++){
            String code=CODES[j];
            if(!allowed(selected,code))continue;
            if(n%cols==0){
                if(n>0)gap(keys,5);
                row=line();row.setBaselineAligned(false);keys.addView(row);
            }else gap(row,5);
            LinearLayout cell=line();cell.setGravity(Gravity.CENTER);cell.setMinimumHeight(dp(49));
            int side=narrow()?19:24;
            cell.addView(board.skill(selected,code,side),size(dp(side),dp(side)));gap(cell,narrow()?3:5);
            cell.addView(board.text(TITLES[j],narrow()?12:14,INK,true));
            boolean on=key.equals(code);
            cell.setSelected(on);cell.setBackground(bg(on?MINT:BG,9,on?PRIMARY:BORDER));
            cell.setContentDescription("选择动作 "+ActionBoard.general(lab,code));
            clickable(cell,()->changeKey(code));flex(row,cell);n++;
        }
        if(row!=null)while(n%cols!=0){gap(row,5);flex(row,space(1));n++;}
        actionTitle.setText(lab.actionName(actor(selected),key));
        unit.setText(Rotation.length(key)?"帧数":"次数");times.setContentDescription("输入"+unit.getText());
    }
    private void refreshZones(){
        zones.removeAllViews();
        for(int i=0;i<3;i++){
            int next=i;boolean on=i==destination;
            TextView item=action(Lab.ZONES[i],on?PAPER:INK,on?PRIMARY:BG,()->{
                if(next==destination)return;
                destination=next;
                slot=!adding&&destination==home?index-Rotation.endOf(steps(),home-1)+1:maxSlot();
                position.setText(""+slot);refreshZones();
            });
            item.setContentDescription("分区 "+Lab.ZONES[i]);item.setSelected(on);
            item.setBackground(bg(on?PRIMARY:BG,9,on?PRIMARY:BORDER));pad(item,0,3);
            if(i>0)gap(zones,5);flex(zones,item);
        }
    }
    private int maxSlot(){return r.count(destination)+(adding||destination!=home?1:0);}
    private EditText number(String label,int value){
        EditText field=input(Integer.toString(value),false);
        field.setGravity(Gravity.CENTER);field.setBackground(null);pad(field,1,1);
        field.setInputType(InputType.TYPE_CLASS_NUMBER);field.setTypeface(Typeface.DEFAULT_BOLD);
        field.setSelectAllOnFocus(true);field.setContentDescription(label);return field;
    }
    private int limit(EditText field){
        return field==times?(Rotation.length(key)?36000:50):maxSlot();
    }
    private int read(EditText field){
        try{
            int v=Integer.parseInt(field.getText().toString());
            if(v>=1&&v<=limit(field))return v;
        }catch(NumberFormatException ignored){}
        throw new IllegalArgumentException((field==times?unit.getText():"本区序号")+"应为 1 至 "+limit(field));
    }
    private LinearLayout stepper(TextView title,EditText field){
        LinearLayout line=line();flex(line,title);
        LinearLayout control=line();control.setBackground(bg(BG,10,BORDER));
        for(int dir:new int[]{-1,1}){
            TextView button=soft(dir>0?"＋":"−",()->{
                int value;
                try{value=Integer.parseInt(field.getText().toString());}catch(NumberFormatException ignored){value=1;}
                field.setText(""+clamp(clamp(value,1,limit(field))+dir,1,limit(field)));
            });
            button.setContentDescription((dir>0?"增加":"减少")+(field==times?"数量":"序号"));
            sizeText(button,18);pad(button,0,0);
            control.addView(button,size(dp(48),WRAP_CONTENT));
            if(dir<0)control.addView(field,size(dp(narrow()?68:87),WRAP_CONTENT));
        }
        line.addView(control);return line;
    }
    void show(){
        if(adding&&steps().length()>=300){toast("一条排轴最多 300 步。");return;}
        LinearLayout menu=line();
        flex(menu,label("角色",14,HINT,false));
        if(!adding)menu.addView(soft("更多操作",()->{sheet.close();r.stepMenu(index);}));
        else menu.addView(soft("常用连段",()->{sheet.close();r.techniques();}));
        LinearLayout act=line();
        flex(act,label("动作",14,HINT,false));
        act.addView(soft("全部动作",()->pick("选择动作",r.actions(selected),key,this::changeKey)));
        actionTitle.setMaxLines(2);actionTitle.setEllipsize(TextUtils.TruncateAt.END);
        LinearLayout target=line();
        TextView zoneLabel=label("分区",14,INK,true);
        target.addView(zoneLabel,size(dp(narrow()?57:80),WRAP_CONTENT));flex(target,zones);
        add(sheet.body,menu,people,act,keys,space(6),actionTitle,space(6),
                chargeOptions,stepper(unit,times),space(7),target,space(7),
                stepper(label(adding?"插入到区内":"移到区内",14,INK,true),position));
        LinearLayout extra=line();
        pad(showParams,1,2);
        extra.addView(showParams);
        if(!adding){
            TextView dup=soft("复制到下一步",()->{r.duplicate(Collections.singleton(index));sheet.close();});
            pad(dup,1,2);flex(extra,dup);
            TextView remove=soft("删除这一步",()->{sheet.close();r.delete(Collections.singleton(index));});
            remove.setTextColor(ERROR);pad(remove,1,2);extra.addView(remove);
        }
        add(sheet.body,extra,params,addParam);
        if(!adding&&lab.track())sheet.body.addView(note("修改位置会保留请求帧与走位绑定。可通过更多操作编辑。"));
        refreshActors();refreshActions();refreshZones();
        TextView cancel=button("取消",sheet::close);
        sheet.footer.addView(cancel,size(dp(narrow()?84:113),WRAP_CONTENT));
        sheet.pending(adding?"添加到排轴":"保存修改",this::save);
        sheet.show();
    }
    void save(){
        if(plan()!=original)throw new IllegalArgumentException("排轴已变更，请重新选择。");
        if(!allowed(selected,key)&&!(selected==initial.optInt("who",-1)&&key.equals(initial.optString("key"))))
            throw new IllegalArgumentException("请选择当前角色可用的动作。");
        int amount=read(times),location=read(position)-1;
        String raw=params.getText().toString();
        boolean reordered=adding||home!=destination||location!=index-Rotation.endOf(steps(),home-1);
        boolean sameAction=!adding&&initial.optInt("who")==selected&&key.equals(initial.optString("key"));
        boolean sameDash=!neferCharge()||(initial.optBoolean("dashAfter")==dash.isChecked()&&initial.optBoolean("lateDash")==late.isChecked());
        if(!reordered&&sameAction&&amount==initial.optInt("times",1)&&raw.equals(initial.optString("params"))&&sameDash){
            sheet.close();return;
        }
        JSONObject copy=cloneObj(original);
        if(reordered)Rotation.ensureIds(copy);
        JSONArray list=a(copy,"steps");
        JSONObject step=adding?obj():at(list,index);
        if(adding&&copy.has("interactive"))put(step,"sid",Rotation.uid());
        if(!adding)list.remove(index);
        if(!sameAction){
            step.remove("dashAfter");step.remove("lateDash");
        }
        put(step,"who",selected);put(step,"key",key);put(step,"times",amount);
        if(adding||home!=destination)put(step,"zone",destination);
        if(adding||initial.has("params")||!raw.isEmpty())put(step,"params",raw);
        if(neferCharge()){
            if(dash.isChecked()||step.has("dashAfter"))put(step,"dashAfter",dash.isChecked());
            if(late.isChecked()||step.has("lateDash"))put(step,"lateDash",late.isChecked());
        }
        Rotation.insert(copy,Rotation.endOf(list,destination-1)+location,arr(step));
        Runnable commit=()->{
            if(plan()!=original||!sheet.dialog.isShowing())return;
            sheet.close();r.selectedMember=selected;
            if(r.zone!=destination)r.zoneOffsets[r.zone]=lab.scroll.getScrollY();
            r.zone=destination;
            lab.apply(copy);
            if(r.drag!=null)r.drag.reveal(location,1);
        };
        if(lab.track()||!params.getText().toString().trim().isEmpty()||!adding&&initial.has("params")&&!initial.optString("params").isEmpty()){
            lab.request(obj("cmd","check","plan",copy),"正在检查动作参数…",ignored->commit.run(),
                    why->alert("请检查动作参数",why));
        }else commit.run();
    }
}
