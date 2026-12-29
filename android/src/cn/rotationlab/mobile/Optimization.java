package cn.rotationlab.mobile;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;
import static cn.rotationlab.mobile.J.*;

/** Desktop legal-roll search and whole-plan rehearsal. */
final class Optimization extends Panel {
    Optimization(Lab lab){super(lab);}
    long seed(){return plan().optLong("fixedSeed",74581);}
    int end(){return (int)Math.floor(plan().optDouble("duration")*60);}
    void show(){
        pick("优化哪位队员",lab.memberChoices(),"",key->slots(Integer.parseInt(key)));
    }
    void slots(int who){
        JSONObject c=actor(who);
        List<Choice> options=new ArrayList<>();
        for(int i=0;i<5;i++){
            JSONObject piece=at(a(c,"pieces"),i);
            options.add(new Choice(""+i,str(a(catalog(),"parts"),i)+" · "+lab.setName(c,piece.optString("set")),
                    lab.stat(piece.optString("main"))+" "+piece.optString("value")));
        }
        pick(name(who)+" · 选择主部位",options,"",slot->configure(who,Integer.parseInt(slot)));
    }
    List<Choice> objectives(){
        List<Choice> list=choices("dps","全队秒伤","total","累计伤害","actor","个人秒伤","frame","固定帧累计伤害",
                "energy","固定帧元素能量","sum","区间逐击合计","peak","区间最高一击","count","区间击数");
        if(lab.enemy.mode()>0)for(int i=0;i<FrameBrowser.ACTION_METRICS.length;i++)list.add(new Choice("enemy"+i,"敌人 · "+FrameBrowser.ACTION_METRICS[i],"按指定终点帧和目标编号比较"));
        return list;
    }
    static JSONObject goal(String type,int actor,int from,int to,String filter){
        JSONObject g=obj("mode","max","value",0,"weight",1);
        if(type.matches("enemy[0-9]+")){
            overlay(g,obj("kind","frame","frame",to,"path",arr(7,0,19,Integer.parseInt(type.substring(5)))));
        }else if("sum".equals(type)||"count".equals(type)||"peak".equals(type)){
            overlay(g,obj("kind","hit","op",type,"who",actor,"target",0,"from",from,"to",to,
                    "filter",filter,"index",6,"clock","contact"));
        }else if("frame".equals(type)||"energy".equals(type)){
            overlay(g,obj("kind","frame","frame",to,"path","energy".equals(type)?arr(6,actor,2):arr(5)));
        }else{
            JSONArray path="actor".equals(type)?arr("character_dps",actor,"mean"):
                    arr("total".equals(type)?"total_damage":"dps","mean");
            overlay(g,obj("kind","stat","path",path));
        }
        return g;
    }
    void configure(int who,int slot){
        JSONObject piece=at(a(actor(who),"pieces"),slot);
        long seed=seed()<=2147483647?seed():74581;
        JSONObject draft=obj("budget",12,"samples",2,"verify",5,"seed",seed,"type","dps","from",0,"to",end(),"mode","max","value",0);
        Form f=new Form(name(who)+" · "+str(a(catalog(),"parts"),slot),draft);
        actorLabel(f.sheet.heading,actor(who));
        f.hint("按真实强化档位搜索副词条。原排轴可用假设数值，锁定的词条必须能由合法档位组成。");
        f.select("type","目标",objectives());
        f.select("mode","方向",choices("max","最大化","min","最小化","target","接近目标值","ge","不低于","le","不高于"));
        f.number("value","目标值",-1e15,1e15,false);
        f.integer("from","区间起点",0,end());f.integer("to","终点 / 固定帧",0,end());
        if(lab.enemy.mode()>0){
            put(f.data,"target",1);
            f.integer("target","敌人指标 · 目标编号",1,BossPreset.count(plan()));
        }
        f.text("filter","逐击来源或反应关键词 · 可留空",80,false);
        f.group("副词条范围");
        List<Choice> keys=choices("","保持词条类型","*","任意合法词条");
        for(String key:strings(a(catalog(),"subKeys")))keys.add(new Choice(key,lab.stat(key),""));
        for(int i=0;i<4;i++){
            JSONArray pair=row(a(piece,"subs"),i);
            String name=str(pair,0).isEmpty()?"空位":lab.stat(str(pair,0))+" "+str(pair,1);
            put(f.data,"use"+i,true);
            if(str(pair,0).isEmpty())put(f.data,"key"+i,"*");
            f.check("use"+i,"调整第 "+(i+1)+" 条 · "+name,false);
            f.select("key"+i,"词条类型",keys);
            f.number("min"+i,"下限 · 默认 0",0,99999,false,true);
            f.number("max"+i,"上限 · 不限留空",0,99999,false,true);
        }
        f.group("同时调整其他部位");
        f.hint("附加部位保持现有词条类型，放开全部已存在副词条的数值。");
        for(int i=0;i<5;i++)if(i!=slot)f.check("add"+i,str(a(catalog(),"parts"),i),false);
        f.group("搜索与独立复核");
        f.integer("budget","搜索预算",1,5000);f.integer("samples","每组初筛样本",1,1000);
        f.integer("verify","每组复核样本",1,1000);f.integer("seed","搜索种子",1,Integer.MAX_VALUE);
        f.check("advanced","下一步编辑多目标和完整搜索设置",false);
        f.save("预检范围",d->{
            if(d.optInt("verify")<d.optInt("samples"))throw new IllegalArgumentException("复核次数不能小于初筛次数。");
            JSONObject target=goal(d.optString("type"),who,d.optInt("from"),d.optInt("to"),d.optString("filter"));
            if(d.optString("type").startsWith("enemy"))set(a(target,"path"),1,d.optInt("target",1)-1);
            put(target,"mode",d.optString("mode"));put(target,"value",d.opt("value"));
            String desc=chosen(objectives(),d.optString("type"));put(target,"label",desc);
            JSONArray pieces=arr();
            for(int k=0;k<5;k++)if(k==slot||d.optBoolean("add"+k)){
                JSONArray vars=arr();
                for(int i=0;i<4;i++){
                    if(k==slot&&!d.optBoolean("use"+i))continue;
                    JSONArray pair=row(a(at(a(actor(who),"pieces"),k),"subs"),i);
                    if(k!=slot&&str(pair,0).isEmpty())continue;
                    vars.put(obj("row",i,"key",k==slot?d.optString("key"+i):"",
                            "min",k==slot?d.optDouble("min"+i,0):0,"max",k==slot?d.optDouble("max"+i,99999):99999));
                }
                if(vars.length()==0)throw new IllegalArgumentException("请至少开放一条副词条。");
                JSONObject setting=obj("who",who,"slot",k,"vars",vars);
                lab.ranks.pin(catalog(),actor(who),at(a(actor(who),"pieces"),k),setting);
                pieces.put(setting);
            }
            JSONObject settings=obj("goals",arr(target),"pieces",pieces,"budget",d.optInt("budget"),
                    "samples",d.optInt("samples"),"verify",d.optInt("verify"),"seed",d.optInt("seed"));
            if(d.optBoolean("advanced"))raw("搜索设置",settings,this::bounds);else bounds(settings);
        });
    }
    void bounds(JSONObject settings){
        JSONObject plan=cloneObj(plan());
        lab.request(obj("cmd","bounds","plan",plan,"settings",settings),"检查主词条与强化档位…",value->{
            JSONArray spaces=(JSONArray)value;
            Sheet s=new Sheet("搜索范围");
            for(int i=0;i<spaces.length();i++){
                JSONObject x=at(spaces,i);
                s.body.addView(title(x.optString("title")));
                pair(s.body,"星级与强化",x.optInt("star")+" 星 +"+x.optInt("level"));
                pair(s.body,"初始词条 / 强化总条数",x.optInt("initial")+" / "+x.optInt("total"));
                pair(s.body,"合法组合",x.optString("size"));
                if(!str(x,"note","").isEmpty())s.body.addView(warn(x.optString("note")));
            }
            s.body.addView(note("最多搜索 "+settings.optInt("budget")+" 组。每组 "+settings.optInt("samples")+" 次，入围后复核 "+settings.optInt("verify")+" 次。"));
            s.body.addView(soft("查看各档位范围",()->details("强化范围",pretty(spaces))));
            s.submit("开始搜索",()->lab.request(obj("cmd","optimize","plan",plan,"settings",settings),
                    "正在比较候选…",result->results(plan,settings,(JSONObject)result)));
            s.show();
        });
    }
    void results(JSONObject plan,JSONObject settings,JSONObject result){
        Sheet s=new Sheet("圣遗物优化结果");
        JSONArray base=a(result,"base"),list=a(result,"finalists"),goals=a(settings,"goals");
        String label=at(goals,0).optString("label","目标值");
        pair(s.body,"基准 · "+label,num(base.optDouble(0)));
        pair(s.body,"覆盖",result.optInt("count")+" / "+result.optString("size"));
        pair(s.body,"复核种子",result.optString("evaluationSeed"));
        if(!result.optBoolean("exhaustive"))s.body.addView(note("仅列出已评估组合中的入围项，不能据此判断所有组合的最优值。"));
        for(int i=0;i<list.length();i++){
            JSONObject candidate=at(list,i);
            double score=a(candidate,"vals").optDouble(0);
            s.option((i+1)+" · "+label+" "+num(score),lab.review.delta(base.optDouble(0),score)+"  ·  调整 "+candidate.optInt("cost")+" 条",
                    ()->candidate(plan,result,goals,candidate));
        }
        s.submit("导出搜索记录",()->host.export("圣遗物优化.json",pretty(obj("settings",settings,"result",result))));
        s.show();
    }
    void candidate(JSONObject plan,JSONObject result,JSONArray goals,JSONObject candidate){
        Sheet s=new Sheet("候选配装");
        JSONObject copy=cloneObj(plan);
        JSONArray patch=a(candidate,"patch");
        for(int i=0;i<goals.length();i++)pair(s.body,at(goals,i).optString("label","目标 "+(i+1)),num(a(candidate,"vals").optDouble(i)));
        for(int j=0;j<patch.length();j++){
            JSONObject m=at(patch,j),actor=at(a(copy,"team"),m.optInt("who")),piece=at(a(actor,"pieces"),m.optInt("slot"));
            s.body.addView(actorLabel(title(lab.name(actor)+" · "+str(a(catalog(),"parts"),m.optInt("slot"))),actor));
            for(int i=0;i<4;i++){
                JSONArray before=row(a(piece,"subs"),i),after=row(a(m,"subs"),i);
                if(!before.toString().equals(after.toString()))pair(s.body,lab.stat(str(before,0))+" "+str(before,1),lab.stat(str(after,0))+" "+str(after,1));
            }
            put(piece,"subs",a(m,"subs"));
        }
        s.body.addView(soft("查看强化依据和目标值",()->details("候选依据",pretty(candidate))));
        if(candidate.optDouble("loss",0)>0)s.body.addView(warn("此组合还未满足全部硬性门槛。"));
        else s.submit("应用并用复核种子模拟",()->{
            put(copy,"fixedSeed",result.opt("evaluationSeed"));put(copy,"iterations",result.opt("verify"));
            lab.checked(copy,lab::simulate);
        });
        s.show();
    }
    void gaps(){
        if(plan().optBoolean("custom")){alert("试排等待空档","请先切回普通排轴。");return;}
        Sheet s=new Sheet("试排等待空档");
        int found=0;
        for(int i=0;i<steps().length();i++)if("wait".equals(at(steps(),i).optString("key"))){
            int index=i;found++;
            s.option("第 "+(i+1)+" 步 · "+Lab.ZONES[Rotation.zone(at(steps(),i))],"等待 "+at(steps(),i).optInt("times")+" 帧",()->rehearse(index));
        }
        if(found==0)s.body.addView(note("当前没有等待步骤。请在排轴页点「＋」加入等待。"));
        s.show();
    }
    void rehearse(int index){
        JSONObject pause=at(steps(),index);
        int who=index>0?at(steps(),index-1).optInt("who"):pause.optInt("who");
        Form f=new Form("改写第 "+(index+1)+" 步",obj("who",""+who,"key","attack","n",3,"samples",1,"seed",seed()));
        f.hint("以 "+pause.optInt("times")+" 帧等待为基准，把整段等待替换成不同次数的动作。用相同种子完整模拟，动作可能改变后续时序。");
        f.select("who","换成谁的动作",lab.memberChoices());
        f.select("key","试排动作",choices("attack","普攻","charge","重击","skill","战技","burst","爆发","dash","冲刺","jump","跳跃"));
        f.integer("n","次数上限 · 从 1 起",1,9);
        f.integer("samples","每组样本数",1,1000);
        f.number("seed","对比种子",1,4294967295L,true);
        f.save("对照整条排轴",d->{
            JSONObject p=cloneObj(plan());
            put(p,"iterations",d.optInt("samples"));put(p,"fixedSeed",d.optLong("seed"));
            compare(index,d,p,arr());
        });
    }
    static JSONObject substitute(JSONObject p,int index,JSONObject options,int n){
        JSONObject copy=cloneObj(p);
        if(n>0){
            JSONObject step=at(a(copy,"steps"),index);
            overlay(step,obj("who",options.optInt("who"),"key",options.optString("key"),"times",n,"params",""));
        }
        return copy;
    }
    void compare(int index,JSONObject options,JSONObject p,JSONArray data){
        int n=data.length(),end=options.optInt("n");
        if(n>end){rehearsals(index,options,p,data);return;}
        JSONObject candidate=substitute(p,index,options,n);
        lab.request(obj("cmd","run","plan",candidate,"series",false,"spatial",false),
                "比较整条排轴 · "+(n+1)+"/"+(end+1),result->{
            JSONObject v=(JSONObject)result;
            data.put(obj("dps",v.opt("dps"),"total",v.opt("total"),"hits",a(v,"hits").length(),
                    "bars",a(v,"bars"),"energy",a(v,"energy"),"warnings",a(v,"warnings")));
            compare(index,options,p,data);
        });
    }
    void rehearsals(int index,JSONObject options,JSONObject p,JSONArray data){
        Sheet s=new Sheet("试排对照");
        int who=options.optInt("who");String key=options.optString("key");
        s.body.addView(note("每组 "+p.optInt("iterations")+" 次 · 种子 "+p.optString("fixedSeed")+"。逐击与动作时序取详情样本。"));
        double before=at(data,0).optDouble("dps");
        pair(s.body,"等待 · 基准秒伤",num(before));
        for(int i=1;i<data.length();i++){
            int n=i;
            JSONObject result=at(data,i);
            String label=name(who)+" · "+lab.actionName(actor(who),key)+" × "+i;
            double dps=result.optDouble("dps");
            s.option(label+"   "+num(dps)+" / 秒",lab.review.delta(before,dps)+" · "+result.optInt("hits")+" 击",
                    ()->rehearsal(label,substitute(p,index,options,n),result,at(data,0)));
            QuickRoster.tintLast(s,name(who),lab.actorElement(actor(who)));
        }
        s.submit("导出对照",()->host.export("空档试排.json",pretty(obj("plan",p,"index",index,"options",options,"results",data))));
        s.show();
    }
    void rehearsal(String label,JSONObject candidate,JSONObject result,JSONObject reference){
        Sheet s=new Sheet(label);
        teamLabel(s.heading,candidate);
        pair(s.body,"总伤害",num(result.optDouble("total")));
        pair(s.body,"秒伤变化",lab.review.delta(reference.optDouble("dps"),result.optDouble("dps")));
        for(int i=0;i<members().length();i++){
            JSONArray a=row(a(reference,"energy"),i),b=row(a(result,"energy"),i);
            actorLabel(pair(s.body,name(i)+" · 能量等待",num(a.optDouble(3))+" → "+num(b.optDouble(3))+" 秒"),actor(i));
        }
        if(a(result,"warnings").length()>0)s.body.addView(warn(String.join("、",strings(a(result,"warnings")))));
        s.body.addView(button("对比两条动作时序",()->{
            StringBuilder text=new StringBuilder();
            for(JSONObject v:new JSONObject[]{reference,result}){
                text.append(v==reference?"基准\n":"\n试排\n");
                JSONArray bars=a(v,"bars");
                for(int i=0;i<bars.length();i++){
                    JSONArray b=row(bars,i);
                    text.append("F").append(str(b,0)).append("–").append(str(b,1)).append("  ").append(name(b.optInt(2))).append(" · ").append(str(b,3)).append('\n');
                }
            }
            details("动作时序",text.toString());
        }));
        s.submit("使用这组动作和种子模拟",()->lab.checked(candidate,lab::simulate));s.show();
    }
}
