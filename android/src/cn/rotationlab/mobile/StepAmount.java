package cn.rotationlab.mobile;

import android.text.InputType;
import android.view.Gravity;
import android.view.inputmethod.EditorInfo;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** A bounded, temporary edit. A preset commits once; +/- and typing only change the draft. */
final class StepAmount extends Panel {
    private final Rotation rotation;
    private final int index,max;
    private final boolean frames;
    private final JSONObject original,step;
    private final String unit;
    private Sheet sheet;
    private EditText amount;
    private TextView hint;

    StepAmount(Rotation rotation,int index){
        super(rotation.lab);
        this.rotation=rotation;
        this.index=index;
        original=plan();
        step=at(steps(),index);
        frames=Rotation.length(step.optString("key"));
        unit=frames?" 帧":" 次";
        max=frames?36000:50;
    }
    void show(){
        int value=step.optInt("times",1);
        int who=step.optInt("who");
        sheet=new Sheet("第 "+(index+1)+" 步 · "+(frames?"帧数":"次数"));
        TextView subtitle=label(name(who)+" · "+lab.actionName(actor(who),step.optString("key")),15,INK,true);
        actorLabel(subtitle,actor(who));
        add(sheet.body,subtitle,space(8));
        LinearLayout row=line();
        amount=input(""+value,false);
        amount.setInputType(InputType.TYPE_CLASS_NUMBER);
        amount.setSelectAllOnFocus(true);
        amount.setGravity(Gravity.CENTER);
        amount.setTextSize(20);
        amount.setMinHeight(dp(52));
        amount.setContentDescription(frames?"输入帧数":"输入次数");
        amount.setImeOptions(EditorInfo.IME_ACTION_DONE);
        amount.setOnEditorActionListener((v,a,event)->{
            if(a!=EditorInfo.IME_ACTION_DONE)return false;
            run(this::apply);return true;
        });
        row.addView(delta(-1));gap(row,8);flex(row,amount);gap(row,8);row.addView(delta(1));
        hint=note("");
        hint.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);
        add(sheet.body,row,space(6),hint,space(8),note("点选常用值直接应用"),space(4));
        onText(amount,v->update());
        update();
        int[] presets=frames?new int[]{1,6,15,30,60,120}:new int[]{1,2,3,4,5,6};
        int cols=host.getResources().getConfiguration().screenWidthDp>=480?6:3;
        LinearLayout choices=null;
        for(int i=0;i<presets.length;i++){
            int n=presets[i];
            if(i%cols==0){
                if(i>0)gap(sheet.body,5);
                choices=line();
                sheet.body.addView(choices);
            }else gap(choices,5);
            TextView item=tab(n+unit,n==value,()->commit(n));
            pad(item,2,4);flex(choices,item);
        }
        sheet.pending(frames?"应用帧数":"应用次数",this::apply);
        sheet.show();
    }
    private TextView delta(int by){
        TextView change=button(by<0?"− 1":"+ 1",()->{
            int base=value();
            if(base<1||base>max)base=step.optInt("times",1);
            amount.setText(""+clamp(base+by,1,max));
            amount.setSelection(amount.length());
        });
        change.setContentDescription((by<0?"减少 1":"增加 1")+unit);
        return change;
    }
    private int value(){
        try{return Integer.parseInt(amount.getText().toString().trim());}
        catch(NumberFormatException e){return -1;}
    }
    private boolean update(){
        int n=value();
        boolean ok=n>0&&n<=max;
        hint.setTextColor(ok?HINT:ERROR);
        hint.setText((!ok?"请输入 1 至 "+max+unit:frames?n+" 帧 · "+num(n/60.0)+" 秒":
                "连续执行 "+n+" 次")+"　原值 "+step.optInt("times",1)+unit);
        return ok;
    }
    private void apply(){if(update())commit(value());}
    private void commit(int value){
        if(!sheet.dialog.isShowing())return;
        if(plan()!=original||lab.page!=1||step!=at(steps(),index)){
            sheet.close();toast("排轴已更改，请重新选择动作");return;
        }
        if(value==step.optInt("times")){sheet.close();return;}
        JSONObject next=cloneObj(original);
        put(at(a(next,"steps"),index),"times",value);
        int previous=rotation.insertion;
        Runnable save=()->{
            if(!sheet.dialog.isShowing()||plan()!=original||lab.page!=1)return;
            sheet.close();
            lab.apply(next,()->rotation.insertion=previous);
            lab.announceEdit("第 "+(index+1)+" 步 · "+value+unit);
        };
        if(lab.track())lab.request(obj("cmd","check","plan",next),"核对动作和绑定…",ok->save.run());
        else save.run();
    }
}
