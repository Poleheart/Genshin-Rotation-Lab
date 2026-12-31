package cn.rotationlab.mobile;

import android.os.SystemClock;
import android.widget.SeekBar;
import android.widget.TextView;
import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import java.util.HashMap;
import java.util.Map;
import java.util.TreeSet;
import static cn.rotationlab.mobile.J.*;

/** Read-only anonymous replays use no editable plan until a separate verified resume succeeds. */
final class Replay extends Panel {
    Replay(Lab lab){super(lab);}
    void show(){
        Sheet s=new Sheet("分享与回放");
        s.option("打开回放文件","先只读查看，再决定是否验证可重演输入",()->host.openFile(raw->watch(parseObject(raw))));
        s.option("导出当前排轴的回放","以当前设置重算一个样本",()->export(plan(),lab.stale()?0:lab.review.frame));
        if(lab.snapshot!=null&&lab.stale())s.option("导出上次模拟方案的回放","使用之前的方案快照重新模拟",()->export(lab.snapshot,lab.review.frame));
        s.body.addView(note("回放文件用于看战场与逐击。若需保存全部角色装备、蓝图和脚本，请导出完整排轴。"));
        s.show();
    }
    void export(JSONObject source,int frame){
        Sheet s=new Sheet("导出回放");
        s.body.addView(title(source.optString("title","当前排轴")));
        s.body.addView(note("位置 F"+frame+" · 重新模拟一个样本。"+(source.isNull("fixedSeed")?"当前无固定种子，结果可能与上次不同。":"种子 "+source.optString("fixedSeed"))));
        s.option("仅回看","去掉角色名、自定义标签和排轴输入，保留二维战场与逐击",()->generate(source,frame,false));
        if(source.has("interactive")&&o(source,"interactive").optBoolean("enabled",true)&&!source.optBoolean("custom"))
            s.option("包含可重演输入","一并导出角色、配装数值和动作。引擎复算一致后才可保存，私有节点可能不支持。",()->generate(source,frame,true));
        s.option("导出完整排轴","保留标题和所有自定义资料，仅交给可信对象",()->host.export(source.optString("title","方案")+".json",pretty(source)));
        s.show();
    }
    void generate(JSONObject source,int frame,boolean editable){
        lab.request(obj("cmd","replay","op","export","plan",source,"frame",frame,"editable",editable),
                editable?"正在验证脱敏后的逐帧重演…":"正在生成本地回放…",value->{
            JSONObject archive=(JSONObject)value;
            String text=archive.toString();
            if(text.getBytes(java.nio.charset.StandardCharsets.UTF_8).length>PrivateFiles.LIMIT)
                throw new IllegalArgumentException("回放超过手机端的 16 MiB 读取限制。请缩短排轴再导出。");
            host.export(editable?"可重演.replay.json":"仅回看.replay.json",text);
        });
    }
    void watch(JSONObject archive){
        lab.request(obj("cmd","replay","op","watch","archive",archive),"检查回放格式和帧范围…",value->
                new Viewer(archive,(JSONObject)value).show());
    }
    void resume(JSONObject archive){
        lab.request(obj("cmd","replay","op","resume","archive",archive),"正在逐帧验证重演…",value->{
            JSONObject result=(JSONObject)value,p=o(result,"plan");
            Sheet s=new Sheet("重演一致");
            s.body.addView(note(lab.library.summary(p)));
            int f=result.optInt("frame");
            s.body.addView(note("打开经过复算核对的输入会替换当前草稿，可撤销。回放锚点 F"+f+"。"));
            s.submit("打开并定位到 F"+f,()->lab.request(obj("cmd","run","plan",p,"series",lab.state.optBoolean("series",true),
                    "spatial",true),"还原战场…",v->{
                lab.apply(p);lab.acceptResult(cloneObj(p),(JSONObject)v);lab.review.browser.jump(2,f);
            }));
            s.show();
        });
    }
    final class Viewer {
        final JSONObject archive,clip,scene;
        final JSONArray hits,frames,enemyActions;
        final Map<Integer,List<Integer>> incoming=new HashMap<>(),outgoing=new HashMap<>();
        final TreeSet<Integer> contacts=new TreeSet<>();
        final int end;
        final boolean editable;
        final Sheet sheet=new Sheet("回放 · 仅查看");
        final TextView play=primary("播放",this::toggle),current=label("",15,INK,true),detail=note("");
        final TextView phase=label("",14,ACCENT,true);
        final SeekBar slider=new SeekBar(host);
        final FieldPlot plot;
        int frame,origin;
        long started;
        boolean playing;
        final Runnable tick=new Runnable(){
            @Override public void run(){
                if(!playing||!sheet.dialog.isShowing()||!host.hasWindowFocus()&&!sheet.dialog.getWindow().getDecorView().hasWindowFocus()){stop();return;}
                seek(origin+(int)((SystemClock.uptimeMillis()-started)*.060));
                if(frame>=end)stop();else lab.scheduler.postDelayed(this,24);
            }
        };
        Viewer(JSONObject archive,JSONObject response){
            this.archive=archive;clip=o(response,"clip");scene=o(clip,"spatial");
            hits=a(clip,"hits");frames=a(clip,"frames");enemyActions=a(clip,"enemyActions");
            editable=response.optBoolean("editable");end=scene.optInt("end");frame=response.optInt("frame");
            for(int i=0;i<hits.length();i++){
                int f=row(hits,i).optInt(0);
                contacts.add(f);outgoing.computeIfAbsent(f,k->new ArrayList<>()).add(i);
            }
            for(int i=0;i<enemyActions.length();i++){
                int f=at(enemyActions,i).optInt("frame");
                contacts.add(f);incoming.computeIfAbsent(f,k->new ArrayList<>()).add(i);
            }
            plot=new FieldPlot(host,scene,frame);
        }
        void show(){
            sheet.dialog.setOnDismissListener(d->stop());
            sheet.addPlot(plot,landscape()?145:234);
            sheet.body.addView(current);slider.setMax(end);slider.setMinimumHeight(dp(48));
            slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
                public void onStartTrackingTouch(SeekBar s){stop();}
                public void onStopTrackingTouch(SeekBar s){}
                public void onProgressChanged(SeekBar s,int f,boolean user){if(user)seek(f);}
            });
            sheet.body.addView(slider,size(-1,dp(48)));
            add(sheet.body,rowButtons(button("上一项",()->move(false)),play,button("下一项",()->move(true))),
                    rowButtons(soft("−1 帧",()->select(frame-1)),soft("定位",this::locate),soft("+1 帧",()->select(frame+1))),detail);
            if(BossReadout.special(row(row(row(frames,frame),8),0))){
                phase.setMinimumHeight(dp(48));
                clickable(phase,this::mechanics);
                sheet.body.addView(phase);
            }
            if(enemyActions.length()>0)sheet.body.addView(button("敌方判定与受击反应 · "+enemyActions.length()+" 项",this::enemies));
            JSONArray decisions=a(clip,"enemyDecisions");
            if(decisions.length()>0)sheet.body.addView(button("敌人选招 · "+decisions.length()+" 项",()->{
                stop();
                new EnemyChoices(lab,decisions,null,"定位回放",this::select,null).show();
            }));
            if(scene.has("cut"))sheet.body.addView(warn("战场数据截断于 F"+scene.optInt("cut")));
            sheet.body.addView(note("匿名记录仅包含战场和逐击等可回看信息。关闭此处不更改当前排轴。"));
            if(editable)sheet.submit("验证可重演输入",()->{stop();resume(archive);});
            seek(frame);sheet.show();
        }
        void mechanics(){
            stop();
            BossReport.mechanics(Replay.this,frame,row(row(frames,frame),8),null);
        }
        void enemies(){
            stop();
            new ResultTable(lab,"回放中的敌人行动",enemyActions.length(),i->{
                JSONObject event=at(enemyActions,i);
                String group=Review.bleed(event)?"流失":o(event,"contact").has("name")?"反应":event.optBoolean("field")?"区域":"行动";
                return new Choice(""+i,"F"+event.optInt("frame")+" · "+Review.receipt(event),
                        Review.bleed(event)?"流失者 · 队员 "+(event.optInt("actor")+1):
                                "目标 "+event.optInt("slot")+" · "+lab.element(event.optString("element")),"",group);
            },index->{
                JSONObject event=at(enemyActions,index);
                Sheet s=new Sheet("F"+event.optInt("frame")+" · "+event.optString("state"));
                s.body.addView(title(event.optString("name")));
                if(Review.debt(event)&&event.optInt("actor",-1)>=0)
                    pair(s.body,Review.bleed(event)?"流失者":"受击者","队员 "+(event.optInt("actor")+1));
                pair(s.body,"吸收 / 扣血",num(event.optDouble("absorbed",0))+" / "+num(event.optDouble("lost",0)));
                lab.review.contact(s.body,event);
                s.submit("定位回放",()->select(event.optInt("frame")));s.show();
            }).groups("行动","反应","流失","区域").show();
        }
        void locate(){
            stop();
            Form f=new Form("回放定位",obj("frame",frame));f.integer("frame","帧号",0,end);
            f.save("定位",v->seek(v.optInt("frame")));
        }
        void toggle(){
            if(playing){stop();return;}
            if(frame>=end)seek(0);
            origin=frame;started=SystemClock.uptimeMillis();playing=true;play.setText("暂停");lab.scheduler.post(tick);
        }
        void stop(){playing=false;lab.scheduler.removeCallbacks(tick);play.setText("播放");}
        void select(int value){stop();seek(value);}
        void move(boolean next){
            Integer value=next?contacts.higher(frame):contacts.lower(frame);
            if(value==null){stop();toast("没有更多命中或行动");return;}
            select(value);
        }
        void seek(int value){
            frame=clamp(value,0,end);
            JSONArray data=row(frames,frame);
            plot.frame=frame;plot.targets=row(data,8);plot.invalidate();slider.setProgress(frame);
            current.setText("F"+frame+" / "+end+"   ·   队员 "+(data.optInt(0)+1)+"   ·   "+str(data,1));
            if(phase.getParent()!=null)phase.setText(BossReadout.summary(row(row(data,8),0)));
            List<String> lines=new ArrayList<>();
            if(incoming.containsKey(frame))for(int i:incoming.get(frame))lines.add(Review.receipt(at(enemyActions,i)));
            if(outgoing.containsKey(frame))for(int i:outgoing.get(frame)){
                JSONArray h=row(hits,i);
                if(h.optInt(0)==frame)lines.add(str(h,2)+" · "+str(h,3)+" · "+str(h,4)+"   "+num(BossReadout.display(h))+BossReadout.impact(h));
            }
            detail.setText(lines.isEmpty()?"本帧无命中 · 全程 "+hits.length()+" 击":String.join("\n",lines));
        }
    }
}
