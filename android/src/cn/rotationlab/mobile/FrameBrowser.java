package cn.rotationlab.mobile;

import android.os.SystemClock;
import android.view.Gravity;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.SeekBar;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import java.util.TreeSet;
import static cn.rotationlab.mobile.J.*;

/** One clock for event inspection, spatial playback, navigation and graphs. */
final class FrameBrowser extends Panel {
    final Review owner;
    final FieldRuler ruler;
    final List<Runnable> painters=new ArrayList<>();
    final List<Integer> curves=new ArrayList<>();
    final TreeSet<Integer> contacts=new TreeSet<>();
    private FieldPlot.Strikes strikes=new FieldPlot.Strikes(new JSONArray());
    private int[] dealers=new int[0];
    final java.util.Map<String,String> enemyNames=new java.util.HashMap<>();
    final java.util.Map<Integer,List<JSONObject>> incoming=new java.util.HashMap<>();
    boolean normalized,playing;
    private FieldPlot.Camera camera=new FieldPlot.Camera();
    private TimelinePlot.Interval interval=new TimelinePlot.Interval();
    int pin=-1,startFrame;
    long started;
    double speed=1;
    SeekBar slider;
    TextView time,play;
    final Runnable tick=new Runnable(){
        @Override public void run(){
            if(!playing||lab.page!=3)return;
            double rate=.06*speed;
            int next=startFrame+(int)((SystemClock.uptimeMillis()-started)*rate);
            if(next!=frame())seek(next);
            if(next>=end()){stop();return;}
            // Wake for the next distinct frame. Drawing may be slower than the
            // requested speed, so schedule from the original wall clock.
            long due=started+(long)Math.ceil((next-startFrame+1)/rate);
            lab.scheduler.postAtTime(this,Math.max(due,SystemClock.uptimeMillis()+1));
        }
    };
    FrameBrowser(Lab lab,Review review){super(lab);owner=review;ruler=new FieldRuler(lab,this);}
    int end(){return Math.max(0,owner.frames().length()-1);}
    int frame(){return owner.frame;}
    JSONObject result(){return owner.result();}
    JSONArray current(){return row(owner.frames(),frame());}
    JSONArray party(){return row(current(),7);}
    JSONArray targets(){return row(current(),8);}
    JSONArray logs(){return a(result(),"events");}
    JSONArray tracks(){return a(o(result(),"spatial"),"tracks");}
    JSONArray attacks(){return a(o(result(),"spatial"),"attacks");}
    JSONArray items(){return a(o(result(),"series"),"items");}
    void clear(){
        stop();
        painters.clear();
        slider=null;time=null;play=null;
    }
    void reset(){
        clear();pin=-1;normalized=false;curves.clear();contacts.clear();ruler.clear();
        camera=new FieldPlot.Camera();interval=new TimelinePlot.Interval();
        dealers=new int[owner.frames().length()];
        java.util.Arrays.fill(dealers,-1);
        JSONArray hits=owner.hits();
        for(int i=0;i<hits.length();i++){
            JSONArray hit=row(hits,i);
            int f=hit.optInt(0),who=hit.optInt(1,-1);
            contacts.add(f);
            if(f>=0&&f<dealers.length&&hit.optDouble(7,0)>0){
                if(who<0||dealers[f]!=-1&&dealers[f]!=who)dealers[f]=-2;
                else dealers[f]=who;
            }
        }
        strikes=new FieldPlot.Strikes(attacks());
        contacts.addAll(strikes.byFrame.keySet());
        enemyNames.clear();incoming.clear();
        JSONArray actions=a(result(),"enemyActions");
        for(int i=0;i<actions.length();i++){
            JSONObject e=at(actions,i);
            contacts.add(e.optInt("frame"));
            incoming.computeIfAbsent(e.optInt("frame"),k->new ArrayList<>()).add(e);
            String name=str(e,"enemy","");
            if(!name.isEmpty()&&e.has("target"))enemyNames.putIfAbsent("t"+e.optInt("target"),name);
        }
    }
    void stop(){
        if(!playing)return;
        playing=false;
        lab.scheduler.removeCallbacks(tick);
        if(play!=null)play.setText("播放");
    }
    void toggle(){
        if(playing){stop();return;}
        if(frame()==end())seek(0);
        startFrame=frame();started=SystemClock.uptimeMillis();playing=true;
        play.setText("暂停");lab.scheduler.post(tick);
    }
    void seek(int value){
        owner.frame=clamp(value,0,end());
        if(slider!=null&&slider.getProgress()!=frame())slider.setProgress(frame());
        if(time!=null){
            String label="F"+frame();
            if(!label.contentEquals(time.getText()))time.setText(label);
        }
        for(Runnable painter:painters)painter.run();
    }
    void select(int value){stop();seek(value);}
    void jump(int page,int value){
        stop();owner.frame=clamp(value,0,end());owner.tab=page;lab.openPage(3);
    }
    void move(boolean forward){
        Integer f=forward?contacts.higher(frame()):contacts.lower(frame());
        if(f==null)toast(forward?"已是最后一个判定":"已是第一个判定");
        else select(f);
    }
    void position(){
        stop();
        Form f=new Form("定位与播放",obj("frame",frame(),"speed",num(speed)));
        f.integer("frame","帧号 · 0 至 "+end(),0,end());
        f.select("speed","播放速度",choices("0.1","0.1 倍","0.25","0.25 倍","0.5","0.5 倍","1","1 倍","2","2 倍"));
        f.save("定位",v->{speed=v.optDouble("speed",1);select(v.optInt("frame"));});
    }
    void dock(LinearLayout parent){
        LinearLayout box=col();
        box.setBackground(bg(PAPER,12,0));pad(box,8,3);
        LinearLayout scrub=line();
        time=soft("F"+frame(),this::position);
        time.setContentDescription("指定帧号与播放速度");
        pad(time,5,5);
        // Keep the scrubber anchored while crossing F9, F99 and F999.
        int digits=String.valueOf(end()).length();
        float widest=0;
        for(int i=0;i<10;i++)widest=Math.max(widest,time.getPaint().measureText(""+i));
        int width=(int)Math.ceil(time.getPaint().measureText("F")+digits*widest)+dp(11);
        time.setMinWidth(Math.max(dp(48),width));
        scrub.addView(time);
        slider=new SeekBar(host);
        slider.setMax(end());slider.setProgress(frame());slider.setMinimumHeight(dp(48));
        slider.setContentDescription("战斗帧");
        slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            @Override public void onProgressChanged(SeekBar seekBar,int progress,boolean fromUser){if(fromUser)select(progress);}
            @Override public void onStartTrackingTouch(SeekBar ignored){stop();}
            @Override public void onStopTrackingTouch(SeekBar ignored){}
        });
        scrub.addView(slider,new LinearLayout.LayoutParams(0,dp(48),1));
        play=primary("播放",this::toggle);
        scrub.addView(play);
        TextView prev=button("前判定",()->move(false)),next=button("后判定",()->move(true));
        TextView minus=soft("−1 帧",()->select(frame()-1)),plus=soft("+1 帧",()->select(frame()+1));
        for(TextView v:new TextView[]{prev,next,minus,plus}){v.setTextSize(13);pad(v,1,5);}
        LinearLayout controls=rowButtons(prev,minus,plus,next);
        if(landscape()){
            LinearLayout combined=line();
            flex(combined,scrub);gap(combined,7);
            if(owner.expanded){
                int cell=dp(48);
                for(TextView c:new TextView[]{prev,next,minus,plus})
                    cell=Math.max(cell,(int)Math.ceil(c.getPaint().measureText(c.getText().toString()))+dp(4));
                combined.addView(controls,size(4*Math.min(cell,dp(62))+dp(18),-2));
            }else flex(combined,controls);
            if(owner.expanded){gap(combined,4);combined.addView(owner.expandButton());}
            box.addView(combined);
        }else{
            if(owner.expanded){gap(scrub,4);scrub.addView(owner.expandButton());}
            add(box,scrub,controls);
        }
        parent.addView(box);
        seek(frame());
    }
    void show(LinearLayout page){
        switch(owner.tab){
            case 1:timeline(page);break;
            case 2:field(page);break;
            case 3:charts(page);break;
            case 4:journal(page);break;
        }
    }
    void paint(TextView value,java.util.function.Supplier<String> supplier){
        Runnable draw=()->{
            String text=supplier.get();
            if(!text.contentEquals(value.getText()))value.setText(text);
        };painters.add(draw);draw.run();
    }
    // The expanded chart takes the measured viewport (after insets and the frame dock),
    // leaving a real 48 dp handle to reach details even when the canvas owns drag gestures.
    void plot(LinearLayout box,View chart,int normalHeight){
        if(!owner.expanded){box.addView(chart,size(-1,dp(normalHeight)));return;}
        pad(box,2,2);
        box.addView(chart,size(-1,dp(normalHeight)));
        android.widget.ScrollView viewport=lab.scroll;
        viewport.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            int h=Math.max(dp(108),b-t-lab.content.getPaddingTop()-box.getPaddingTop()-dp(48));
            if(chart.getLayoutParams().height!=h){
                chart.getLayoutParams().height=h;
                chart.post(chart::requestLayout);
            }
        });
        TextView info=soft("",()->viewport.smoothScrollTo(0,chart.getHeight()+dp(8)));
        info.setSingleLine();
        info.setEllipsize(android.text.TextUtils.TruncateAt.END);
        Runnable update=()->{
            int actor=current().optInt(0,-1);
            String action=chart instanceof TimelinePlot?"缩放与详情 ↓":"详情 ↓";
            info.setText(owner.colored(action+"   ·   F"+frame()+"   "+owner.combat.active(current()),actor));
        };
        painters.add(update);update.run();
        box.addView(info,size(-1,dp(48)));
    }
    void frameSummary(LinearLayout box){
        TextView primary=label("",15,INK,true),secondary=note("");
        Runnable active=()->primary.setText(owner.colored("F"+frame()+" · "+seconds(frame())+"   "+owner.combat.active(current()),current().optInt(0,-1)));
        painters.add(active);active.run();
        Runnable damage=()->{
            int member=frame()<dealers.length?dealers[frame()]:-1;
            String value=(member<0?"":owner.who(member)+" ")+num(current().optDouble(5,0));
            String label=str(current(),1)+"   ·   当帧 "+value+"   ·   累计 "+compact(current().optDouble(6,0));
            secondary.setText(member<0?label:Elements.tint(label,value,owner.element(member)));
        };
        painters.add(damage);damage.run();
        add(box,primary,secondary);
        if(LiveNormal.member(party(),current().optInt(0))!=null){
            LiveNormalHud hud=new LiveNormalHud(lab,lab.snapshot);
            TextView attack=label("",14,PRIMARY,true);
            paint(attack,()->hud.replay(party(),current().optInt(0)));
            attack.setMinimumHeight(dp(48));
            clickable(attack,()->{
                stop();
                hud.details(party(),current().optInt(0),frame(),null,null,false);
            });
            box.addView(attack);
        }
        if(BossReadout.special(row(targets(),0))){
            TextView phase=label("",14,ACCENT,true);
            paint(phase,()->BossReadout.summary(row(targets(),0)));
            phase.setMinimumHeight(dp(48));
            clickable(phase,()->{
                stop();
                BossReport.mechanics(this,frame(),targets(),null);
            });
            box.addView(phase);
        }
        if(!incoming.isEmpty()){
            TextView action=label("",13,INK,true);
            paint(action,()->{
                List<JSONObject> entries=incoming.get(frame());
                if(entries==null)return "本帧没有敌方行动，查看全部  ›";
                JSONObject first=entries.get(0);
                String actor=Review.bleed(first)?owner.who(first.optInt("actor",-1))+" · ":"";
                return actor+Review.receipt(first)+(entries.size()>1?"  等 "+entries.size()+" 项":"")+"  ›";
            });
            action.setLines(2);
            action.setEllipsize(android.text.TextUtils.TruncateAt.END);
            action.setMinimumHeight(dp(48));
            clickable(action,()->{if(incoming.containsKey(frame()))frameEvents();else owner.enemyActions();});
            if(a(result(),"enemyDecisions").length()>0){
                LinearLayout bar=line();
                flex(bar,action);
                gap(bar,5);
                bar.addView(soft("选招",()->{stop();owner.choices().recent(frame());}));
                box.addView(bar);
            }else box.addView(action);
        }else if(a(result(),"enemyDecisions").length()>0)box.addView(soft("选招",owner::decisions));
    }
    void timeline(LinearLayout page){
        LinearLayout box=card(page);
        if(!owner.expanded)frameSummary(box);
        int count=a(lab.snapshot,"team").length();
        String[] names=owner.expanded?new String[count]:null;
        if(names!=null)for(int i=0;i<count;i++)names[i]=owner.who(i);
        TimelinePlot plot=new TimelinePlot(host,a(result(),"bars"),owner.hits(),owner.palette(),names,end(),this::select,interval,frame());
        plot(box,plot,39+count*30);
        if(owner.expanded)frameSummary(box);
        painters.add(()->plot.marker(frame()));
        TextView[] controls={soft("前移",()->plot.pan(-1)),button("缩小",()->plot.zoom(.5)),
                button("放大",()->plot.zoom(2)),soft("后移",()->plot.pan(1)),soft("全程",plot::reset)};
        for(TextView action:controls){
            pad(action,1,5);sizeText(action,13);
            action.setContentDescription(action.getText()+"时间轴");
        }
        box.addView(rowButtons(controls));
        box.addView(note("每行代表一位队员，短线是命中伤害。双指缩放或平移，单指点选帧。放大后可用前移、后移查看相邻时段。"));
        box.addView(rowButtons(button("查动作",this::why),button("查命中",owner::searchHits),button("本帧事件",this::frameEvents)));
        LinearLayout team=card(page);
        section(team,"队员面板","去看曲线",()->jump(3,frame()));
        TextView state=note("");
        paint(state,()->"体力 "+num(current().optDouble(3))+"  ·  切换冷却 "+current().optInt(4)+" 帧  ·  护盾 "+row(current(),9).length()+" 层");
        team.addView(state);
        for(int i=0;i<count;i++){
            int index=i;
            LinearLayout line=line();
            line.addView(owner.tag(i));
            gap(line,8);
            TextView text=label("",13,INK,false);
            flex(line,text);
            line.setMinimumHeight(dp(60));pad(line,0,5);
            paint(text,()->{
                JSONArray member=row(party(),index);
                return (CombatStatus.fallen(member)?"无法战斗 · ":"")+"生命 "+rounded(member.optDouble(0))+"   能量 "+num(member.optDouble(2))+"/"+num(member.optDouble(3))+
                        "\n战技 "+member.optInt(4)+" 帧   爆发 "+member.optInt(5)+" 帧"+
                        (member.optDouble(7,0)>0?"\n生命之契 "+num(member.optDouble(7)):"");
            });
            clickable(line,()->memberPanel(index));
            if(i>0)divider(team);
            team.addView(line);
        }
        if(owner.combat.firstFrame>=0)team.addView(soft("无法战斗与换人",owner.combat::show));
        team.addView(soft("查看护盾与场地状态",()->{
            stop();details("F"+frame()+" · 护盾和场地","护盾\n"+pretty(row(current(),9))+"\n极星与风旋\n"+pretty(row(current(),10))+
                    "\n位移\n"+pretty(row(current(),11)));
        }));
        LinearLayout enemies=card(page);
        section(enemies,"敌人与附着","二维战场",()->jump(2,frame()));
        TextView targets=note("");
        paint(targets,this::targetDescription);
        add(enemies,targets,soft("查看当前目标详情",this::targetDetails));
        choicePanel(enemies);
    }
    void choicePanel(LinearLayout box){
        if(a(result(),"enemyDecisions").length()==0)return;
        EnemyChoices choices=owner.choices();
        TextView last=note("");
        paint(last,()->choices.summary(frame()));
        add(box,last,rowButtons(soft("本次选招",()->{stop();choices.recent(frame());}),
                soft("全部选招",owner::decisions)));
    }
    String targetDescription(){
        List<String> lines=new ArrayList<>();
        for(int i=0;i<targets().length();i++){
            JSONArray row=row(targets(),i);
            if(!BossReadout.visible(row))continue;
            String n=BossReadout.heading(row),phase=BossReadout.brief(row);
            String hp=row.opt(2) instanceof Number?" · 生命 "+compact(row.optDouble(2)):"";
            lines.add(n+hp+" · "+(str(row,1).isEmpty()?"无元素附着":str(row,1))+(phase.isEmpty()?"":" · "+phase));
        }
        return String.join("\n",lines);
    }
    void memberPanel(int index){
        stop();
        Sheet s=new Sheet(owner.who(index)+" · F"+frame());owner.color(s.heading,index);
        JSONArray m=row(party(),index);
        if(CombatStatus.fallen(m))s.body.addView(warn("无法战斗"));
        String[] names={"生命值","生命值上限","元素能量","能量上限","战技冷却帧","爆发冷却帧","战技可用次数","生命之契","攻击力","防御力","元素精通","充能效率 %","暴击率 %","暴击伤害 %"};
        for(int i=0;i<names.length;i++)pair(s.body,names[i],i>=8?String.format(java.util.Locale.ROOT,"%.2f",m.optDouble(i)):num(m.optDouble(i)));
        if(frame()==0)s.body.addView(soft("核对开局面板",()->new PanelCalibration(lab,index).open()));
        JSONObject extras=m.optJSONObject(15);
        if(extras!=null)for(String key:keys(extras))if(!"无法战斗".equals(key))pair(s.body,key,extras.optString(key));
        JSONArray buffs=row(a(result(),"mods"),m.optInt(14,-1));
        if(buffs.length()>0)s.body.addView(title("当前状态"));
        for(int i=0;i<buffs.length();i++){
            JSONArray b=row(buffs,i);
            pair(s.body,str(b,0),b.optInt(1)<0?"常驻":"到期 F"+b.optInt(1));
        }
        s.show();
    }
    // core/measure.cjs actionMetrics, in the order emitted by Enemy.LabFrame.
    static final String[] ACTION_METRICS={"本体横坐标","本体纵坐标","距前台角色","正在瞄准","已锁定待出手","处于判定窗",
            "正在收招","当前段数","距锁定","距判定开始","判定窗剩余时长","瞄准点横坐标","瞄准点纵坐标",
            "起手次数","接触次数","落空次数","规避次数","被中断次数","成员碰撞次数","留场危险区域数",
            "当帧生命损失","当帧护盾吸收","累计生命损失","累计护盾吸收"};
    void targetDetails(){
        stop();
        Sheet s=new Sheet("目标 · F"+frame());
        String[] names={"编号","附着","生命值","阶段计量","阶段","阶段剩余帧","免疫","阶段编号","累计计量","类型","名称","在场","生命上限","横坐标","纵坐标","所属目标","护盾累计吸收","累计扣血"};
        for(int j=0;j<targets().length();j++){
            JSONArray row=row(targets(),j);
            if(BossReadout.special(row)){
                JSONObject data=at(row,18);
                String label=BossReadout.duck(row)?"槽 "+data.optInt("slot")+" · 实例 "+row.optInt(0):"目标 "+row.optInt(0);
                add(s.body,title(label),note(BossReadout.details(row)));
                if(!str(row,1).isEmpty())pair(s.body,"元素附着",str(row,1));
                if(!row.isNull(13)&&BossReadout.visible(row))pair(s.body,"坐标","("+num(row.optDouble(13))+", "+num(row.optDouble(14))+")");
                s.body.addView(soft("查看遭遇数据",()->details(label,pretty(data))));
            }else{
                s.body.addView(title("目标 "+row.optInt(0)));
                for(int i=0;i<names.length;i++)if(!str(row,i).isEmpty())pair(s.body,names[i],str(row,i));
                if(row.optJSONObject(18)!=null)add(s.body,note("遭遇数据"),fixed(pretty(row.optJSONObject(18))));
            }
            JSONArray state=row.optJSONArray(19);
            if(state!=null){
                s.body.addView(title("敌人行动"));
                for(int k=0;k<Math.min(state.length(),ACTION_METRICS.length);k++){
                    String unit=k<=2||k==11||k==12?" 米":k>=8&&k<=10?" 帧":"";
                    pair(s.body,ACTION_METRICS[k],k>=3&&k<=6?(state.optInt(k)>0?"是":"否"):num(state.optDouble(k))+unit);
                }
                s.body.addView(note("生命损失和护盾吸收均从我方统计，含留场区域。"));
            }else if(!row.isNull(19))add(s.body,note("行动数据"),fixed(pretty(row.opt(19))));
        }
        s.show();
    }
    void field(LinearLayout page){
        JSONObject scene=o(result(),"spatial");
        if(!scene.has("tracks")){
            add(page,warn("这次模拟没有记录二维战场，请在设置打开战场后重新模拟。"),space(8),button("模拟设置",lab.rotation::settings));
            return;
        }
        LinearLayout box=card(page);
        if(!landscape()&&!owner.expanded)frameSummary(box);else pad(box,5,4);
        FieldPlot field=new FieldPlot(host,scene,frame(),camera,strikes);
        field.targets=targets();
        field.picked=this::inspect;
        field.groupPicked=group->{stop();field.choose(this,group,this::objectLabel);};
        field.ruler=ruler;
        int available=host.getResources().getConfiguration().screenHeightDp;
        int height=landscape()?clamp(available-158,120,280):260;
        plot(box,field,height);
        if(landscape()||owner.expanded)frameSummary(box);
        painters.add(()->{field.frame=frame();field.targets=targets();field.invalidate();});
        TextView follow=soft(camera.follow?"自由":"跟随",null);
        clickable(follow,()->{
            camera.follow=!camera.follow;camera.offsetX=camera.offsetY=0;
            follow.setText(camera.follow?"自由":"跟随");field.invalidate();
        });
        box.addView(rowButtons(soft("缩小",()->field.scaleBy(.8f)),soft("放大",()->field.scaleBy(1.25f)),follow,
                soft("复位",()->{field.recenter();follow.setText("跟随");})));
        TextView description=note("");
        paint(description,this::fieldStatus);
        add(box,description,rowButtons(button("场上对象",this::objects),button("攻击判定",this::checks)));
        TextView measure=soft("两点测距",ruler::menu);
        if(a(result(),"enemyActions").length()>0)box.addView(rowButtons(measure,soft("定位敌人出招",owner::enemyActions)));
        else box.addView(measure);
        choicePanel(box);
        box.addView(note("绿色为玩家与攻击，橙色为敌人和预警，紫色为领域。拖动画面可平移，双指缩放。点场上对象查看坐标，带 + 数字的标记可展开重叠对象。攻击范围只显示引擎记录的形状。"));
        if(scene.has("cut"))box.addView(warn("空间记录已在 F"+scene.optInt("cut")+" 截断。"));
    }
    String fieldStatus(){
        List<String> lines=new ArrayList<>();
        String distance=ruler.status();
        if(!distance.isEmpty())lines.add(distance);
        JSONArray targets=targets();
        for(int i=1;i<targets.length();i++){
            JSONArray t=row(targets,i);
            if(BossReadout.duck(t)&&BossReadout.visible(t))
                lines.add(BossReadout.heading(t)+" · "+compact(t.optDouble(2))+" · "+BossReadout.brief(t));
        }
        for(int i=0;i<tracks().length();i++){
            JSONObject t=at(tracks(),i),point=FieldPlot.atFrame(t,frame());
            if(point==null)continue;
            if("player".equals(t.optString("kind")))lines.add(
                    (owner.combat.firstFrame>=0?owner.combat.active(current()):"前台")+" "+positionOf(point));
            JSONObject intent=point.optJSONObject("intent");
            if(intent==null)continue;
            String timing=intent.has("strike")?" · F"+intent.optInt("strike")+" 判定":"";
            String name=str(intent,"move","");
            lines.add(FieldPlot.kindName(t)+" · "+(name.isEmpty()?"":name+" ")+intent.optString("state")+timing);
            if(!str(intent,"focus","").isEmpty())lines.add("瞄准 "+intent.optString("focus")+
                    (intent.has("strike")?" · 落点 "+positionOf(intent):""));
            if(!intent.optString("reason").isEmpty())lines.add(intent.optString("reason"));
        }
        for(JSONObject attack:strikes.at(frame()))
            lines.add(attack.optString("name")+" · "+a(attack,"checks").length()+" 项判定");
        return String.join("\n",lines);
    }
    static String positionOf(JSONObject point){return "("+num(point.optDouble("x",0))+", "+num(point.optDouble("y",0))+")";}
    String objectName(JSONObject track){
        String name=str(track,"name","");
        if(!name.isEmpty())return name;
        String kind=track.optString("kind");
        if("player".equals(kind))return owner.combat.active(current());
        if("enemy".equals(kind)&&lab.snapshot!=null){
            JSONArray t=BossReadout.find(targets(),track);
            if(BossReadout.special(t))return BossReadout.heading(t);
            if(lab.snapshot.has("monster"))return lab.target(lab.snapshot);
            String actual=enemyNames.get(track.optString("id"));
            if(actual!=null)return actual;
        }
        return FieldPlot.kindName(track);
    }
    String objectLabel(JSONObject track){
        String kind=FieldPlot.kindName(track),name=objectName(track);
        return name.equals(kind)?kind:kind+" · "+name;
    }
    void objects(){
        stop();
        List<Choice> entries=new ArrayList<>();
        for(int i=0;i<tracks().length();i++){
            JSONObject t=at(tracks(),i),point=FieldPlot.atFrame(t,frame());
            if(point!=null){
                Choice choice=new Choice(""+i,objectLabel(t),positionOf(point));
                int id=current().optInt(0,-1);
                if("player".equals(t.optString("kind"))&&id>=0)choice.colored(owner.who(id),owner.element(id));
                entries.add(choice);
            }
        }
        pick("场上对象",entries,"",k->inspect(at(tracks(),Integer.parseInt(k))));
    }
    void inspect(JSONObject t){
        stop();
        JSONObject point=FieldPlot.atFrame(t,frame());
        if(point==null)return;
        Sheet s=new Sheet(FieldPlot.kindName(t)+" · F"+frame());
        pair(s.body,"名称",objectName(t));
        JSONArray target=BossReadout.find(targets(),t);
        if(BossReadout.special(target)){
            s.body.addView(note(BossReadout.details(target)));
            if(!str(target,1).isEmpty())pair(s.body,"元素附着",str(target,1));
        }
        if("player".equals(t.optString("kind")))owner.last(s.body,current().optInt(0,-1));
        pair(s.body,"坐标",positionOf(point));
        s.option("从这里测距","选择一个对象，查看动态间距",()->ruler.from(t,false));
        FieldGeometry.pose(this,s.body,point);
        JSONObject intent=o(point,"intent");
        if(intent.length()>0){
            pair(s.body,"状态",intent.optString("state"));
            pair(s.body,"招式",intent.optString("move","—"));
            if(!str(intent,"focus","").isEmpty())pair(s.body,"瞄准目标",intent.optString("focus"));
            if(intent.has("strike")){
                pair(s.body,"记录落点",positionOf(intent));
                pair(s.body,"距落点",num(new FieldRuler.Distance(point,intent).centres)+" 米");
            }
            if("enemy".equals(t.optString("kind")))for(int i=0;i<tracks().length();i++){
                JSONObject player=at(tracks(),i);
                if(!"player".equals(player.optString("kind")))continue;
                JSONObject pos=FieldPlot.atFrame(player,frame());
                if(pos!=null)pair(s.body,"距前台",num(new FieldRuler.Distance(point,pos).centres)+" 米");
                break;
            }
            if(!intent.optString("reason").isEmpty())pair(s.body,"选招原因",intent.optString("reason"));
            if(!point.has("area")&&intent.optDouble("inner",0)>0)pair(s.body,"内圈半径",num(intent.optDouble("inner"))+" 米");
            String[] names={"起手","锁定","判定","结束"},keys={"start","lock","strike","end"};
            for(int i=0;i<keys.length;i++)if(intent.has(keys[i])){
                int f=intent.optInt(keys[i]);s.option(names[i]+" · F"+f,"点按定位",()->select(f));
            }
        }
        FieldGeometry.area(this,s.body,point.optJSONObject("area"),intent.optDouble("inner",0));
        s.show();
    }
    void checks(){
        stop();
        JSONArray data=attacks();
        new ResultTable(lab,"攻击判定",data.length(),i->{
            JSONObject attack=at(data,i);
            StringBuilder description=new StringBuilder();
            for(int j=0;j<a(attack,"checks").length();j++){
                JSONObject check=at(a(attack,"checks"),j);
                description.append("目标 ").append(check.optInt("key")).append(" ").append(verdict(check.optString("state"))).append("  ");
            }
            int who=attack.optInt("actor",-1);
            return new Choice(""+i,"F"+attack.optInt("f")+" · "+attack.optString("name"),
                    (who<0?"":owner.who(who)+" · ")+description).colored(owner.who(who),owner.element(who));
        },index->{
            JSONObject attack=at(data,index);
            select(attack.optInt("f"));
            Sheet s=new Sheet(attack.optString("name")+" · F"+frame());
            s.body.addView(note(attack.optString("element")+" · "+owner.who(attack.optInt("actor",-1))));
            owner.last(s.body,attack.optInt("actor",-1));
            for(int j=0;j<a(attack,"checks").length();j++){
                JSONObject check=at(a(attack,"checks"),j);
                int hit=check.optInt("hit")-1;
                s.option("目标 "+check.optInt("key")+" · "+verdict(check.optString("state")),positionOf(check),
                        ()->{if(hit>=0&&hit<owner.hits().length())owner.hit(hit);else details("判定明细",pretty(check));});
            }
            FieldGeometry.area(this,s.body,attack.optJSONObject("shape"),attack.optDouble("inner",0));
            s.show();
        }).show();
    }
    String verdict(String key){
        switch(key){
            case "hit":return "命中";case "aura":return "附着";case "outside":return "范围外";
            case "interval":return "命中间隔";case "duplicate":return "重复";case "blocked":return "阻挡";
            case "limit":return "超出上限";case "dead":return "已击败";case "height":return "高度不足";
            case "invulnerable":return "无敌";case "inactive":return "未出场";case "untargetable":return "不可选中";
            case "picked":return "已选中";case "miss":return "落空";default:return key;
        }
    }
    String caption(JSONObject item){
        String group=item.optString("group");
        String name=item.optString("name");
        int member=item.optInt("who",-1);
        return (member>=0?owner.who(member)+" · ":"")+(member<0&&!name.startsWith(group)?group+" · ":"")+name;
    }
    void chooseCurve(){
        stop();
        JSONArray available=items();
        List<Integer> selected=new ArrayList<>(curves);
        new ResultTable(lab,"选择曲线",available.length(),i->{
            JSONObject item=at(available,i);int actor=item.optInt("who",-1);
            String desc=item.optString("group")+"  "+item.optString("unit")+(selected.contains(i)?"  ·  已选，点按移除":"");
            Choice choice=new Choice(""+i,caption(item),desc,item.optString("hint")+" "+item.optString("id"));
            return actor<0?choice:choice.colored(owner.who(actor),owner.element(actor));
        },index->{
            Integer id=index;
            if(curves.contains(id))curves.remove(id);
            else if(curves.size()>=4){toast("可同时显示四条，请先移除一条");return;}
            else curves.add(id);
            redraw();
        }).show();
    }
    void preset(String what){
        curves.clear();
        for(int i=0;i<items().length()&&curves.size()<4;i++){
            JSONObject item=at(items(),i);
            if(what.equals(item.optString("name"))&&(!"stats".equals(item.optString("area")))){
                curves.add(i);
                if(what.equals("累计伤害"))break;
            }
        }
        if(curves.isEmpty())toast("当前结果没有此项数据");
        redraw();
    }
    void charts(LinearLayout page){
        if(items().length()==0){
            add(page,warn("这次模拟没有记录曲线。请启用完整数据曲线后重算。"),button("模拟设置",lab.rotation::settings));
            return;
        }
        if(curves.isEmpty())for(int i=0;i<items().length();i++){
            if("f:[5]".equals(at(items(),i).optString("id"))){curves.add(i);break;}
        }
        LinearLayout box=card(page);
        if(!owner.expanded)section(box,"数据曲线","＋ 添加",this::chooseCurve);
        List<CurvePlot.Series> lines=new ArrayList<>();
        for(int i=0;i<curves.size();i++){
            JSONObject entry=at(items(),curves.get(i));
            String unit=entry.optString("unit");
            int actor=entry.optInt("who",-1);
            int color=actor<0?TEAM[i]:owner.ink(actor);
            lines.add(new CurvePlot.Series(caption(entry),unit,color,CurvePlot.expand(entry,end())));
        }
        CurvePlot graph=new CurvePlot(host,lines,frame(),end(),this::select,normalized);
        graph.pin=pin;
        plot(box,graph,landscape()?154:188);
        if(owner.expanded)section(box,"数据曲线","＋ 添加",this::chooseCurve);
        painters.add(()->{graph.frame=frame();graph.invalidate();});
        for(int i=0;i<lines.size();i++){
            int idx=i;
            CurvePlot.Series line=lines.get(i);
            LinearLayout row=line();
            TextView value=label("",14,line.color,true);
            value.setMinimumHeight(dp(48));
            paint(value,()->line.legend()+line.label+"   "+num(line.points[frame()])+" "+line.unit+(pin>=0?
                    "\n相较 F"+pin+"   "+owner.delta(line.points[pin],line.points[frame()]):""));
            flex(row,value);
            row.addView(soft("移除",()->{curves.remove(idx);redraw();}));
            box.addView(row);
        }
        box.addView(rowButtons(button(pin<0?"设对照帧":"取消对照",()->{pin=pin<0?frame():-1;redraw();}),
                button(normalized?"统一刻度":"独立刻度",()->{normalized=!normalized;redraw();})));
        LinearLayout shortcuts=line();
        if(owner.combat.firstFrame>=0)shortcuts.addView(soft("无法战斗",()->preset("无法战斗")));
        if(a(result(),"enemyActions").length()>0)for(String name:new String[]{"距判定开始","距前台角色","接触次数","累计生命损失","累计护盾吸收"})shortcuts.addView(soft(name,()->preset(name)));
        for(String name:new String[]{"累计伤害","元素能量","生命值","元素战技冷却","元素爆发冷却","攻击力","当帧伤害","近 1 秒伤害"}){
            shortcuts.addView(soft(name,()->preset(name)));
        }
        box.addView(strip(shortcuts));
        box.addView(note("共 "+items().length()+" 项。可搜索并同时查看四条曲线。全程统计为水平线，区间统计使用全批结果，其他逐帧值来自同一样本。"));
        box.addView(button("导出所选曲线 CSV",()->{
            StringBuilder csv=new StringBuilder("\uFEFF帧,秒");
            for(CurvePlot.Series line:lines)csv.append(',').append(owner.csv(line.label));
            for(int f=0;f<=end();f++){
                csv.append("\r\n").append(f).append(',').append(f/60d);
                for(CurvePlot.Series line:lines)csv.append(',').append(line.points[f]);
            }
            host.export(lab.snapshot.optString("title")+"-曲线.csv",csv.toString());
        }));
    }
    void why(){
        stop();
        JSONArray actions=a(o(result(),"why"),"actions");
        new ResultTable(lab,"动作与等待",actions.length(),i->{
            JSONObject action=at(actions,i);
            int who=action.optInt("actor");
            String actor=owner.who(who);
            String name=lab.actionName(at(a(lab.snapshot,"team"),who),action.optString("key"));
            return new Choice(""+i,actor+" · "+name+"  "+action.optString("label"),
                    "请求 F"+action.optInt("requested")+" · 出手 "+(action.isNull("start")?"未执行":"F"+action.optInt("start"))+
                            " · "+action.optInt("hits")+" 击 · 落空 "+action.optInt("misses")).colored(actor,owner.element(who));
        },id->{
            JSONObject action=at(actions,id);
            int f=action.optInt("start",action.optInt("requested"));
            select(f);
            Sheet s=new Sheet("F"+f+" · "+action.optString("label"));
            pair(s.body,"请求 / 就绪","F"+action.optInt("requested")+" / "+(action.isNull("ready")?"—":"F"+action.optInt("ready")));
            pair(s.body,"命中 / 落空",action.optInt("hits")+" / "+action.optInt("misses"));
            if(action.has("reason"))s.body.addView(note(action.optString("reason")));
            JSONArray waits=a(action,"waits");
            for(int i=0;i<waits.length();i++){
                JSONObject w=at(waits,i);
                s.option(w.optString("reason"),"F"+w.optInt("from")+" 至 F"+w.optInt("to"),()->select(w.optInt("from")));
            }
            int stepIndex=action.optInt("index",-1);
            if(!lab.stale()&&stepIndex>=0&&stepIndex<steps().length())
                s.option("编辑第 "+(stepIndex+1)+" 步","编辑后需要重新模拟",()->lab.rotation.editStep(stepIndex));
            s.submit("定位至逐帧",()->jump(1,f));
            s.show();
        }).show();
    }
    void event(int index){
        stop();
        JSONArray e=row(logs(),index);
        select(e.optInt(0));
        Sheet s=new Sheet("F"+frame()+" · "+str(e,2));
        add(s.body,title(str(e,3)),label(owner.who(e.optInt(1,-1)),13,owner.ink(e.optInt(1,-1)),false),fixed(str(e,4)));
        s.submit("查看这一帧",()->jump(1,e.optInt(0)));
        s.show();
    }
    void frameEvents(){
        stop();
        Sheet s=new Sheet("F"+frame()+" · 战斗事件");
        List<JSONObject> entries=incoming.get(frame());
        if(entries!=null)for(JSONObject entry:entries){
            String actor=Review.bleed(entry)?"流失者 ":"前台 ";
            s.option(Review.receipt(entry),actor+owner.who(entry.optInt("actor",-1))+" · "+entry.optString("enemy"),()->owner.enemyAction(entry));
            owner.last(s.body,entry.optInt("actor",-1));
        }
        if(result().has("trace"))s.option("本帧节点记录","查找追踪过的输入与状态变化",()->new TraceBrowser(lab).search(-1,frame()));
        for(int i=firstEvent(frame());i<logs().length();i++){
            if(row(logs(),i).optInt(0)>frame())break;
            int index=i;
            JSONArray e=row(logs(),i);
            if(e.optInt(0)==frame()&&(entries==null||!"敌人行动".equals(str(e,2)))){
                s.option(str(e,3),str(e,2)+" · "+owner.who(e.optInt(1,-1)),()->event(index));
                owner.last(s.body,e.optInt(1,-1));
            }
        }
        if(s.body.getChildCount()==0)s.body.addView(note("本帧没有额外记录。"));
        s.show();
    }
    int firstEvent(int f){
        int lo=0,hi=logs().length();
        while(lo<hi){
            int mid=(lo+hi)>>>1;
            if(row(logs(),mid).optInt(0)<f)lo=mid+1;else hi=mid;
        }
        return lo;
    }
    void allLogs(){
        stop();
        JSONArray data=logs();
        new ResultTable(lab,"搜索战斗日志",data.length(),i->{
            JSONArray e=row(data,i);int id=e.optInt(1,-1);
            Choice choice=new Choice(""+i,"F"+e.optInt(0)+" · "+str(e,3),str(e,2)+" · "+owner.who(id));
            return id<0?choice:choice.colored(owner.who(id),owner.element(id));
        },this::event).show();
    }
    void rawRecords(String label,JSONArray data){
        stop();
        if(data.length()<=24){details(label,pretty(data));return;}
        new ResultTable(lab,label,data.length(),i->{
            Object record=data.opt(i);
            JSONObject entry=data.optJSONObject(i);
            String frame=entry!=null&&entry.has("frame")?" · F"+entry.optInt("frame"):"";
            return new Choice(""+i,"第 "+(i+1)+" 项"+frame,NodeBrowser.summary(record),String.valueOf(record));
        },i->details(label+" · 第 "+(i+1)+" 项",pretty(data.opt(i)))).show();
    }
    void journal(LinearLayout page){
        LinearLayout box=card(page);
        frameSummary(box);
        box.addView(rowButtons(button("全部日志",this::allLogs),button("动作原因",this::why)));
        if(a(result(),"enemyActions").length()>0)box.addView(soft("查看敌人行动",owner::enemyActions));
        if(a(result(),"enemyDecisions").length()>0)box.addView(soft("查看敌人选招",owner::decisions));
        if(result().has("inputBatch"))box.addView(item("整批交互输入","单次与整批统计分开查看","查看",
                ()->{stop();details("整批输入",pretty(o(result(),"inputBatch")));}));
        for(String key:new String[]{"inputs","markers","ruleHits","elementSteps"}){
            JSONArray data=a(result(),key);
            if(data.length()==0)continue;
            String label="inputs".equals(key)?"单次输入":"markers".equals(key)?"时间标记":"ruleHits".equals(key)?"规则命中":"元素步骤";
            if("inputs".equals(key)){
                box.addView(item(label,data.length()+" 条 · 按动作、队员或原因检索","查看",owner.combat::showInputs));
                box.addView(soft("查看全部原始输入",()->rawRecords(label,data)));
            }else box.addView(item(label,data.length()+" 条","查看",()->rawRecords(label,data)));
        }
        LinearLayout near=card(page);
        section(near,"当前帧与附近记录","仅本帧",this::frameEvents);
        TextView records=note("");
        Runnable closeEvents=()->{
            int lo=firstEvent(frame());
            android.text.SpannableStringBuilder text=new android.text.SpannableStringBuilder();
            for(int i=Math.max(0,lo-3);i<Math.min(logs().length(),lo+8);i++){
                JSONArray e=row(logs(),i);
                int actor=e.optInt(1,-1);
                text.append(e.optInt(0)==frame()?"● ":"   ").append("F").append(""+e.optInt(0)).append(" · ");
                if(actor>=0)text.append(owner.colored(owner.who(actor),actor)).append(" · ");
                text.append(str(e,2)).append(" · ").append(str(e,3)).append("\n");
            }
            records.setText(text);
        };
        painters.add(closeEvents);closeEvents.run();
        near.addView(records);
    }
}
