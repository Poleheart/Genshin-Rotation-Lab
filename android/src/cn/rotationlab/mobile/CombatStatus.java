package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Status transitions are read from the sample. Zero HP alone is not a combat state. */
final class CombatStatus extends Panel {
    final Review owner;
    final List<Choice> changes=new ArrayList<>();
    int firstFrame=-1,firstMember=-1;
    CombatStatus(Lab lab,Review owner){super(lab);this.owner=owner;}

    static boolean fallen(JSONArray member){
        JSONObject state=member==null?null:member.optJSONObject(15);
        Object value=state==null?null:state.opt("无法战斗");
        return value instanceof Number&&((Number)value).doubleValue()==1;
    }
    static int count(JSONArray members){
        int n=0;
        for(int i=0;i<members.length();i++)if(fallen(members.optJSONArray(i)))n++;
        return n;
    }
    String active(JSONArray frame){
        int index=frame.optInt(0,-1);
        JSONArray members=row(frame,7);
        if(members.length()>0&&count(members)==members.length())return "无人可上场";
        if(index<0)return "暂无前台";
        return owner.who(index)+(fallen(members.optJSONArray(index))?" · 无法战斗":"");
    }
    void reset(){
        firstFrame=firstMember=-1;
        changes.clear();
        JSONArray frames=owner.frames();
        boolean[] last=new boolean[a(lab.snapshot,"team").length()];
        int previous=-1;
        for(int f=0;f<frames.length();f++){
            JSONArray frame=frames.optJSONArray(f);
            if(frame==null)continue;
            JSONArray members=frame.optJSONArray(7);
            if(members==null||members.length()!=last.length)continue;
            int front=frame.optInt(0,-1);
            for(int actor=0;actor<last.length;actor++){
                boolean now=fallen(members.optJSONArray(actor));
                if(last[actor]==now)continue;
                last[actor]=now;
                if(now&&firstFrame<0){firstFrame=f;firstMember=actor;}
                String kind=now?"无法战斗":"恢复";
                String title=owner.who(actor)+(now?" · 无法战斗":" · 恢复战斗");
                addChange(f,kind,title,"当帧前台 · "+active(frame));
            }
            if(firstFrame>=0&&front>=0&&front!=previous&&previous>=0&&!fallen(members.optJSONArray(front)))
                addChange(f,"换人","换人 · "+owner.who(previous)+" → "+owner.who(front),"点按定位到换人后的这一帧");
            previous=front;
        }
    }
    void addChange(int frame,String group,String title,String text){
        Choice row=new Choice(""+frame,"F"+frame+" · "+title,text,"",group);
        JSONArray team=a(lab.snapshot,"team");
        for(int i=0;i<team.length();i++)if(title.contains(owner.who(i)))row.colored(owner.who(i),owner.element(i));
        changes.add(row);
        owner.browser.contacts.add(frame);
    }
    void overview(LinearLayout page){
        if(firstFrame<0)return;
        LinearLayout body=card(page);
        section(body,"无法战斗与换人","查看全部",this::show);
        body.addView(item("首次无法战斗 · F"+firstFrame,owner.who(firstMember)+" · 点此查看当帧队伍状态",
                "定位",()->owner.browser.jump(1,firstFrame)));
        owner.last(body,firstMember);
        body.addView(note("本页使用详情样本。排轴保留原有顺序，无法上场的队员不会由其他人代打。"));
        if(inputs().length()>0)body.addView(button("检查输入和换人记录",this::showInputs));
    }
    void show(){
        owner.stop();
        pick("无法战斗与换人",changes,"",key->owner.browser.jump(1,Integer.parseInt(key)),true);
    }
    JSONArray inputs(){return a(owner.result(),"inputs");}
    String status(JSONObject entry){
        switch(entry.optString("status")){
            case "requested":return "请求";
            case "queued":return "进入动作队列";
            case "waiting":return "等待";
            case "expired":return "缓冲过期";
            case "noop":return "无需重复";
            case "swap":return "自动换人";
            case "rejected":return "未执行";
            case "executed":return "已执行";
            default:return str(entry,"status","输入");
        }
    }
    String action(JSONObject e){
        int actor=e.optInt("who",-1);
        String key=e.optString("key");
        String label=lab.actionName(at(a(lab.snapshot,"team"),actor),key);
        return owner.who(actor)+" · "+(label.isEmpty()?key:label);
    }
    void showInputs(){
        owner.stop();
        JSONArray records=inputs();
        new ResultTable(lab,"单次输入",records.length(),i->{
            JSONObject e=at(records,i);
            String state=e.optString("status");
            String group=("rejected".equals(state)||"expired".equals(state))?"受阻":
                    ("swap".equals(state)||"swap".equals(e.optString("key")))?"换人":
                    "waiting".equals(state)?"等待":"executed".equals(state)?"执行":"请求";
            String reason=str(e,"reason","");
            int actor=e.optInt("who",-1);
            return new Choice(""+i,"F"+e.optInt("frame")+" · "+action(e),
                    status(e)+(reason.isEmpty()?"":" · "+reason),e.optString("id")+" "+e.optString("key"),group)
                    .colored(owner.who(actor),owner.element(actor));
        },i->detail(at(records,i))).groups("受阻","换人","等待","执行","请求").show();
    }
    // A repeated action or a synthetic dash may have a suffix. Only edit the exact source id.
    int sourceIndex(JSONObject entry){
        if(lab.fromComparison||!lab.track()||lab.stale())return -1;
        JSONArray actions=a(lab.snapshot,"steps");
        String id=entry.optString("id");
        for(int i=0;i<actions.length();i++){
            JSONObject action=at(actions,i);
            if(id.equals(str(action,"sid","row_"+i))&&action.optInt("who",-1)==entry.optInt("who",-2))return i;
        }
        return -1;
    }
    int frontChange(JSONObject entry){
        String state=entry.optString("status");
        if(!"swap".equals(state)&&!("executed".equals(state)&&"swap".equals(entry.optString("key"))))return -1;
        int start=entry.optInt("frame",-1);
        if(start<0)return -1;
        JSONArray frames=owner.frames();
        int before=row(frames,start-1).optInt(0,-1);
        for(int f=start;f<frames.length();f++){
            int front=row(frames,f).optInt(0,-1);
            if(front>=0&&front!=before)return front==entry.optInt("who",-1)?f:-1;
        }
        return -1;
    }
    void detail(JSONObject e){
        int f=e.optInt("frame");
        Sheet s=new Sheet("F"+f+" · "+status(e));
        s.body.addView(title(action(e)));owner.last(s.body,e.optInt("who",-1));
        if(!str(e,"reason","").isEmpty())s.body.addView(warn(e.optString("reason")));
        pair(s.body,"请求帧",e.optInt("at")==0?"接续":"F"+e.optInt("at"));
        pair(s.body,"当帧前台",active(row(owner.frames(),f)));owner.last(s.body,row(owner.frames(),f).optInt(0,-1));
        pair(s.body,"动作编号",e.optString("id","—"));
        int changed=frontChange(e);
        if(changed>=0)s.option("F"+changed+" · "+owner.who(e.optInt("who"))+"进入前台",
                "换人指令与实际换人可能相隔多帧，点此查看切换后的状态",
                ()->owner.browser.jump(1,changed));
        if(changed>=0)owner.last(s.body,e.optInt("who",-1));
        int index=sourceIndex(e);
        if(index>=0)s.option("调整第 "+(index+1)+" 步请求帧","应用后请重新模拟，确认调整效果",
                ()->new FrameAdjust(lab,f).edit("steps",index));
        s.body.addView(soft("查看原始记录",()->details("单次输入",pretty(e))));
        s.submit("定位逐帧",()->owner.browser.jump(1,f));
        s.show();
    }
}
