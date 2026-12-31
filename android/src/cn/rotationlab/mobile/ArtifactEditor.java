package cn.rotationlab.mobile;

import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.widget.CheckBox;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;
import static cn.rotationlab.mobile.J.*;

/** One draft sheet. Editing never changes the inventory item or another team. */
final class ArtifactEditor extends Panel {
    private final Team team;
    private final int who,slot;
    private final JSONObject member;
    final ArtifactChange change;
    final Sheet sheet;
    private final LinearLayout ranks,stepper;
    private final TextView set,main,shown,issue,summary;
    private final EditText custom;
    private final CheckBox recover;
    private final String[] keys=new String[4];
    private final TextView[] labels=new TextView[4];
    private final EditText[] rolls=new EditText[4];
    private final List<Choice> mains=new ArrayList<>(),options=choices("","空词条");
    private String art="";

    ArtifactEditor(Team team,int who,int slot){
        super(team.lab);
        this.team=team;
        this.who=who;
        this.slot=slot;
        member=actor(who);
        change=new ArtifactChange(lab.ranks,catalog(),member,J.at(a(member,"pieces"),slot));
        JSONObject original=change.original;
        sheet=new Sheet(name(who)+" · "+str(a(catalog(),"parts"),slot));
        QuickRoster.tint(sheet.heading,name(who),lab.actorElement(member));
        for(String key:strings(row(a(catalog(),"mains"),slot)))mains.add(new Choice(key,lab.stat(key),""));
        for(String key:strings(a(catalog(),"subKeys")))options.add(new Choice(key,lab.stat(key),""));

        set=soft("",()->pick("套装",team.availableSets(member,slot),change.set,this::changeSet));
        set.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        summary=label("",13,HINT,false);
        String from=lab.ranks.caption(original,change.star);
        summary.setText("原有  "+(from.isEmpty()?"":from+"   ")+team.statValue(change.main,original.optString("value")));
        pad(summary,3,4);
        ranks=line();
        stepper=line();
        add(sheet.body,set,summary,ranks);
        gap(sheet.body,4);
        add(sheet.body,stepper);
        gap(sheet.body,6);
        main=button("",()->pick("主词条",mains,change.main,this::changeMain));
        shown=label("",18,PRIMARY,true);
        shown.setGravity(Gravity.CENTER);
        custom=number("手填主词条",original.optString("value","0"));
        LinearLayout head=line();
        head.addView(main,new LinearLayout.LayoutParams(0,WRAP_CONTENT,1.5f));
        gap(head,6);
        flex(head,shown);
        flex(head,custom);
        add(sheet.body,head);
        section(sheet.body,"副词条","",null);
        for(int i=0;i<4;i++){
            final int index=i;
            JSONArray pair=row(a(original,"subs"),i);
            keys[i]=str(pair,0);
            labels[i]=soft("",()->pick("第 "+(index+1)+" 条副词条",options,keys[index],key->{
                keys[index]=key;
                updateRoll(index);
                preview();
            }));
            rolls[i]=number("第 "+(i+1)+" 条副词条数值",pair.optString(1,"0"));
            updateRoll(i);
            LinearLayout row=line();
            row.addView(labels[i],new LinearLayout.LayoutParams(0,WRAP_CONTENT,1.5f));
            gap(row,6);flex(row,rolls[i]);
            pad(row,0,2);
            sheet.body.addView(row);
            onText(rolls[i],v->preview());
        }
        recover=new CheckBox(host);
        recover.setText("按强化档位还原数值");recover.setTextColor(INK);
        sizeText(recover,14);recover.setMinHeight(dp(48));
        recover.setChecked(!original.optBoolean("literalStats",false));
        LinearLayout check=line();
        flex(check,recover);check.addView(soft("查看结算值",this::inspect));
        sheet.body.addView(check);
        issue=note("");
        sheet.body.addView(issue);
        onText(custom,v->preview());
        sheet.pending("应用圣遗物",this::save);
        paint();
    }

    private EditText number(String name,String initial){
        EditText output=input(initial,false);
        output.setContentDescription(name);
        output.setGravity(Gravity.CENTER);
        output.setInputType(InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL);
        return output;
    }
    private static double read(EditText field){
        String value=field.getText().toString().trim();
        try{
            double n=Double.parseDouble(value);
            if(Double.isFinite(n)&&n>=0&&n<=99999)return n;
        }catch(NumberFormatException ignored){}
        throw new IllegalArgumentException(field.getContentDescription()+"应在 0 至 99999 之间。");
    }
    private void updateRoll(int i){
        boolean used=!keys[i].isEmpty();
        labels[i].setText((used?lab.stat(keys[i]):"选择副词条")+"  ›");
        labels[i].setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        rolls[i].setEnabled(used);
        rolls[i].setAlpha(used?1f:.45f);
    }
    void changeSet(String name){
        boolean adjusted=change.changeSet(name);
        paint();
        if(adjusted)toast("当前套装不含原星级，已暂选 "+change.summary()+"。请确认后应用。");
    }
    void changeMain(String key){
        change.main=key;
        paint();
    }
    private void choose(int star){
        change.choose(star);
        paint();
    }
    private void at(int next){
        change.at(next);
        paint();
    }
    private void levels(){
        List<Choice> all=new ArrayList<>();
        for(int k=change.max();k>=0;k--)
            all.add(new Choice(""+k,"+"+k,team.statValue(change.main,num(lab.ranks.mainValue(change.star,k,change.main)))));
        pick("强化等级",all,""+change.level,n->at(Integer.parseInt(n)));
    }
    private void manual(){
        if(!change.automatic)return;
        String value=Double.toString(change.value());
        if(value.endsWith(".0"))value=value.substring(0,value.length()-2);
        change.manual();custom.setText(value);paint();
    }
    private TextView action(String title,Runnable fn,boolean enabled,String description){
        TextView t=button(title,fn);
        t.setEnabled(enabled);t.setAlpha(enabled?1f:.44f);
        t.setContentDescription(description);
        return t;
    }
    private void paint(){
        set.setText(lab.setName(member,change.set)+"  ›");
        String token=change.set+"#"+change.star;
        if(!token.equals(art)){
            art=token;
            Art.beside(this,set,change.set.isEmpty()?"":"r/"+change.set+"/"+slot,38,false,change.star);
        }
        ranks.removeAllViews();
        boolean auto=change.automatic;
        for(int n=1;n<=5;n++)if(change.supports(n)){
            final int star=n;
            TextView t=tab(n+"★",auto&&n==change.star,()->choose(star));
            pad(t,2,7);t.setContentDescription(n+" 星");
            flex(ranks,t);
        }
        TextView free=tab("手填",!auto,this::manual);
        pad(free,2,7);flex(ranks,free);
        stepper.removeAllViews();
        if(auto){
            int level=change.level,cap=change.max();
            add(stepper,action("−",()->at(level-1),level>0,"降低一级"));
            gap(stepper,4);
            flex(stepper,button("+"+level+" / "+cap+"  ▾",this::levels));
            gap(stepper,4);
            add(stepper,action("＋",()->at(level+1),level<cap,"强化一级"));
            gap(stepper,4);
            add(stepper,action("满级",()->at(cap),level<cap,"满级"));
        }else add(stepper,note("可按面板直接填数值，百分比填 46.6。选择星级即可按强化等级计算。"));
        main.setText(lab.stat(change.main)+(mains.size()>1?"  ›":""));
        main.setEnabled(mains.size()>1);
        custom.setVisibility(auto?View.GONE:View.VISIBLE);
        shown.setVisibility(auto?View.VISIBLE:View.GONE);
        if(auto)shown.setText(num(change.value())+(lab.stat(change.main).trim().endsWith("%")?"%":""));
        preview();
    }
    JSONObject draft(){
        JSONObject part=cloneObj(change.original);
        JSONArray values=arr();
        for(int i=0;i<4;i++)values.put(arr(keys[i],keys[i].isEmpty()?0:read(rolls[i])));
        put(part,"subs",values);
        if(recover.isChecked())part.remove("literalStats");else put(part,"literalStats",true);
        change.finish(part,change.automatic?0:read(custom));
        return part;
    }
    private void inspect(){
        try{
            JSONObject part=draft(),q=obj("cmd","artifact-stats","piece",part);
            JSONObject mod=o(member,"equipment").optJSONObject(change.set);
            if(mod!=null)put(q,"mod",obj("minStar",mod.optInt("minStar"),"star",mod.optInt("star")));
            lab.request(q,"正在核对强化档位…",reply->{
                if(sheet.dialog.isShowing())details("录入值 → 模拟值",((JSONObject)reply).optString("summary"));
            });
        }catch(IllegalArgumentException e){alert("请检查填写内容",e.getMessage());}
    }
    private void preview(){
        String message;
        try{
            JSONObject copy=draft();
            message=change.automatic?lab.ranks.subIssue(copy,change.star,change.level):"";
            issue.setTextColor(message.isEmpty()?HINT:WARNING);
            if(!message.isEmpty())message+=" 仍可用于假设配装，优化时需满足强化规则。";
            else message=change.automatic?"主词条随星级与强化等级变化，副词条保持原值。":"手填仅用于当前方案，背包原件保持不变。";
        }catch(IllegalArgumentException e){
            message=e.getMessage();issue.setTextColor(WARNING);
        }
        issue.setText(message);
    }
    private void save(){
        JSONObject next=cloneObj(member);
        set(a(next,"pieces"),slot,draft());
        lab.checked(team.withMember(who,next),sheet::close);
    }
    void show(){sheet.show();}
}
