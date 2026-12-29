package cn.rotationlab.mobile;

import android.text.InputType;
import android.view.Gravity;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.SeekBar;
import android.widget.TextView;
import org.json.JSONArray;
import org.json.JSONObject;
import static cn.rotationlab.mobile.J.*;

/** The time on a gesture is either an absolute frame or a delay from its owner's actual cast. */
final class FrameAdjust extends Panel {
    static final int MAX=36000;
    final int anchor;
    final String[] kinds={"steps","moves","aims"};
    final String[] groups={"动作","移动","朝向"};
    FrameAdjust(Lab lab,int anchor){super(lab);this.anchor=anchor;}
    static JSONArray rows(JSONObject p,String key){
        return "steps".equals(key)?a(p,"steps"):a(o(p,"interactive"),key);
    }
    static boolean relative(String key,JSONObject row){
        return !"steps".equals(key)&&!row.optString("bind").isEmpty();
    }
    static String timeKey(String key,JSONObject row){return relative(key,row)?"offset":"at";}
    static String when(String key,JSONObject row){
        if(relative(key,row))return "起手后 +"+row.optInt("offset");
        return row.optInt("at")==0?"接续":"F"+row.optInt("at");
    }
    String summary(String key,int i){
        JSONObject row=at(rows(plan(),key),i);
        if("steps".equals(key)){
            int who=row.optInt("who");
            return "第 "+(i+1)+" 步 · "+name(who)+" "+lab.actionName(actor(who),row.optString("key"));
        }
        return lab.rotation.track.describe(key,row)+" · "+row.optInt("duration")+" 帧";
    }
    String binding(JSONObject row){
        String id=row.optString("bind");
        for(int i=0;i<steps().length();i++)if(id.equals(at(steps(),i).optString("sid","row_"+i)))return summary("steps",i);
        return id;
    }
    int owner(String key,JSONObject row){
        if("steps".equals(key))return row.optInt("who",-1);
        if(!relative(key,row))return -1;
        String id=row.optString("bind");
        for(int i=0;i<steps().length();i++){
            JSONObject step=at(steps(),i);
            if(id.equals(step.optString("sid","row_"+i)))return step.optInt("who",-1);
        }
        return -1;
    }
    void choose(){
        int moves=steps().length(),aims=moves+rows(plan(),"moves").length();
        int count=aims+rows(plan(),"aims").length();
        if(count==0)throw new IllegalArgumentException("先添加一条动作、移动或朝向。");
        java.util.Map<String,Integer> bound=new java.util.HashMap<>();
        for(int i=0;i<moves;i++)bound.put(at(steps(),i).optString("sid","row_"+i),i);
        int[] starts={0,moves,aims};
        new ResultTable(lab,anchor>=0?"参考 F"+anchor+" 调帧":"调整输入帧",count,index->{
            int n=index<moves?0:index<aims?1:2;
            int i=index-starts[n];
            String key=kinds[n];
            JSONObject row=at(rows(plan(),key),i);
            Integer step=bound.get(row.optString("bind"));
            String desc=relative(key,row)?"绑定 "+(step==null?row.optString("bind"):summary("steps",step)):
                    groups[n]+(n==0?"请求":"开始");
            int member=n==0?row.optInt("who",-1):step==null?-1:at(steps(),step).optInt("who",-1);
            Choice option=new Choice(key+":"+i,when(key,row)+" · "+summary(key,i),desc,"",groups[n]);
            return member<0?option:option.colored(name(member),lab.actorElement(actor(member)));
        },index->{
            int n=index<moves?0:index<aims?1:2;
            edit(kinds[n],index-starts[n]);
        }).groups(groups).show();
    }
    static JSONObject adjusted(JSONObject original,String key,int index,int frame){
        JSONObject draft=cloneObj(original);
        JSONArray list=rows(draft,key);
        if(index<0||index>=list.length())throw new IllegalArgumentException("输入已变更，请重新选择。");
        JSONObject row=at(list,index);
        int min="steps".equals(key)||relative(key,row)?0:1;
        if(frame<min||frame>MAX)throw new IllegalArgumentException("帧数应在 "+min+" 至 "+MAX+" 之间。");
        String field=timeKey(key,row);
        if(row.optInt(field)!=frame)put(row,field,frame);
        return draft;
    }
    void edit(String key,int i){new Editor(key,i).show();}
    final class Editor {
        final Sheet sheet;
        final String key;
        final JSONObject row;
        final int index,original,min,end;
        final boolean relative,action;
        int frame,lo,hi;
        boolean zoomed,sync;
        final SeekBar seek=new SeekBar(host);
        final TextView display=title(""),scale=note(""),zoom=button("放大",this::zoom);
        final EditText digits=input("",false);
        Editor(String key,int i){
            this.key=key;index=i;
            row=at(rows(plan(),key),i);
            relative=relative(key,row);
            action="steps".equals(key);
            min=relative||action?0:1;
            original=frame=Math.max(min,row.optInt(timeKey(key,row)));
            end=Math.min(MAX,Math.max(60,(int)Math.round(plan().optDouble("duration",1)*60)));
            sheet=new Sheet(relative?"调整绑定偏移":action?"调整动作请求帧":"调整固定开始帧");
            LinearLayout box=sheet.body;
            box.addView(label(summary(key,i),15,INK,true));
            if(relative)box.addView(note("绑定 "+binding(row)+"，偏移从实际起手算起。"));
            int who=owner(key,row);
            if(who>=0)Elements.tone(box,name(who),lab.actorElement(actor(who)));
            LinearLayout exact=line();
            digits.setInputType(InputType.TYPE_CLASS_NUMBER);
            digits.setGravity(Gravity.CENTER);
            digits.setContentDescription(relative?"起手后偏移帧数":"输入帧号");
            flex(exact,display);gap(exact,8);exact.addView(digits,size(dp(90),-2));
            seek.setMinimumHeight(dp(48));
            seek.setContentDescription(relative?"拖动调整绑定偏移":"拖动调整帧号");
            add(box,exact,seek,scale,
                    rowButtons(button("−30",()->step(-30)),button("−1",()->step(-1)),
                            button("＋1",()->step(1)),button("＋30",()->step(30))));
            gap(box,5);
            box.addView(rowButtons(soft("还原",()->select(original)),zoom,soft(action?"接续":relative?"无偏移":"首帧",()->select(min))));
            if(anchor>=0&&!relative&&anchor<=MAX&&anchor>=min){
                gap(box,6);
                box.addView(button("对齐复盘 F"+anchor,()->select(anchor)));
            }
            box.addView(note((relative?"相对偏移不会改变绑定动作。":action?"0 表示接续。请求帧与实际起手可能不同。":"固定输入从 F1 开始。")+
                    "每秒 60 帧。拖动可粗调，数字框可直接输入。"));
            if(action&&(row.has("press")||row.has("release")))box.addView(note("按下和松开帧保持原值，可在「编辑动作」调整。"));
            seek.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
                public void onStartTrackingTouch(SeekBar s){}
                public void onStopTrackingTouch(SeekBar s){}
                public void onProgressChanged(SeekBar s,int p,boolean user){if(user&&!sync)select(lo+p);}
            });
            onText(digits,text->{
                if(sync)return;
                int value=entered();
                if(value<0)display.setText("填写 "+min+" 至 "+MAX);
                else update(value,false);
            });
            sheet.pending("应用帧数",this::save);
            select(original);
        }
        void show(){sheet.show();}
        int entered(){
            try{
                int v=Integer.parseInt(digits.getText().toString().trim());
                return v<min||v>MAX?-1:v;
            }catch(NumberFormatException e){return -1;}
        }
        void step(int delta){select(frame+delta);}
        void zoom(){zoomed=!zoomed;hi=0;select(frame);}
        void select(int value){update(Math.max(min,Math.min(MAX,value)),true);}
        void update(int value,boolean writeText){
            sync=true;
            frame=value;
            if(hi<=lo||frame<lo||frame>hi){
                int width=zoomed?120:Math.max(end,Math.max(frame,original));
                lo=zoomed?Math.max(min,Math.min(MAX-width,frame-width/2)):min;
                hi=zoomed?lo+width:Math.min(MAX,width);
                seek.setMax(hi-lo);
                zoom.setText(zoomed?"全段":"放大");
            }
            seek.setProgress(frame-lo);
            String label=relative?"+"+frame+" 帧":frame==0?"接续执行":"F"+frame;
            display.setText(label+(frame==0?"":" · "+seconds(frame)));
            String delta=frame==original?"原位置":frame>original?"后移 "+(frame-original)+" 帧":"前移 "+(original-frame)+" 帧";
            scale.setText(lo+" – "+hi+" 帧 · "+delta+(!relative&&frame>end?" · 已超模拟时长":""));
            if(writeText){digits.setText(String.valueOf(frame));digits.setSelection(digits.length());}
            sync=false;
        }
        void save(){
            int value=entered();
            if(value<0){digits.requestFocus();throw new IllegalArgumentException("请输入 "+min+" 至 "+MAX+" 的整数。");}
            if(value==original){sheet.close();return;}
            JSONObject next=adjusted(plan(),key,index,value);
            lab.request(obj("cmd","check","plan",next),"校验调整后的输入…",ok->{
                lab.apply(next);
                sheet.close();
                if(lab.page!=1)lab.openPage(1);
                toast("输入已调整，可撤销");
            },reason->alert("输入未生效",reason));
        }
    }
}
