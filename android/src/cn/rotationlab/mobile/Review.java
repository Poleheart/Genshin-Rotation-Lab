package cn.rotationlab.mobile;

import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** Batch means and the detailed run are labelled separately, sharing a single frame cursor. */
final class Review extends Panel {
    int tab,frame;
    boolean expanded;
    private int priorTab,priorY;
    final FrameBrowser browser;
    final CombatStatus combat;
    Review(Lab lab){super(lab);browser=new FrameBrowser(lab,this);combat=new CombatStatus(lab,this);}
    JSONObject result(){return lab.report;}
    JSONArray frames(){return a(result(),"frames");}
    JSONArray hits(){return a(result(),"hits");}
    String who(int index){
        JSONArray people=a(lab.snapshot,"team");
        return index<0||index>=people.length()?"系统":lab.name(at(people,index));
    }
    String element(int index){
        JSONArray team=a(lab.snapshot,"team");
        return index>=0&&index<team.length()?lab.actorElement(at(team,index)):"";
    }
    int ink(int index){return Elements.ink(element(index));}
    int[] palette(){
        int[] colors=new int[a(lab.snapshot,"team").length()];
        for(int i=0;i<colors.length;i++)colors[i]=ink(i);
        return colors;
    }
    TextView tag(int index){
        int color=ink(index);
        return badge(who(index),color,0x14000000|(color&0xffffff));
    }
    CharSequence colored(String text,int index){
        return index<0?text:Elements.tint(text,who(index),element(index));
    }
    void color(android.view.View row,int index){
        if(index>=0)Elements.tone(row,who(index),element(index));
    }
    void last(LinearLayout body,int index){color(body.getChildAt(body.getChildCount()-1),index);}
    void reset(){tab=0;frame=0;expanded=false;browser.reset();combat.reset();}
    void stop(){browser.stop();}
    boolean focus(){return result()!=null&&(expanded||landscape()&&tab>0);}
    private boolean plot(){return tab>=1&&tab<=3;}
    void toggleFull(){
        if(result()==null)return;
        boolean resume=browser.playing;
        int y=lab.scroll.getScrollY();
        if(!expanded){priorTab=tab;priorY=y;}
        expanded=!expanded;
        int go=expanded&&plot()?0:!expanded&&plot()&&priorTab==tab?priorY:y;
        lab.positions[3]=go;
        lab.render(false);
        if(resume&&tab>0&&frame<browser.end())browser.toggle();
    }
    TextView expandButton(){
        TextView control=button(expanded?"退出全屏":"全屏",this::toggleFull);
        sizeText(control,13);pad(control,4,4);
        control.setSelected(expanded);
        return control;
    }
    boolean back(){
        if(expanded){toggleFull();return true;}
        if(tab==0)return false;
        if(tab==2&&browser.ruler.mode!=FieldRuler.OFF){browser.ruler.clear();browser.ruler.refresh();return true;}
        tab=0;lab.openPage(3);return true;
    }
    void dock(LinearLayout parent){
        if(result()==null)return;
        if(tab>0)browser.dock(parent);
        else if(lab.themed()&&!expanded)
            lab.appearance.footer(parent,"返回排轴",()->lab.go(1),"再次模拟",lab::simulate);
    }
    void toolbar(){
        LinearLayout tools=line(),categories=line();
        pad(tools,3,1);tools.setBackgroundColor(lab.themed()?BG:PAPER);
        String[] labels={"概览","逐帧","战场","曲线","日志"};
        for(int i=0;i<labels.length;i++){
            int index=i;
            TextView choice=tab(labels[i],index==tab,()->browser.jump(index,frame));
            pad(choice,1,5);sizeText(choice,13);
            if(lab.themed()){
                choice.setTextColor(index==tab?PRIMARY:HINT);
                Appearance.Mark mark=new Appearance.Mark(PRIMARY,dp(2),false);
                mark.bottom=true;
                choice.setBackground(index==tab?mark:null);
            }
            categories.addView(choice,new LinearLayout.LayoutParams(dp(48),-2,1));
        }
        android.widget.HorizontalScrollView scroller=strip(categories);
        scroller.setFillViewport(true);
        int active=tab;
        scroller.post(()->scroller.scrollTo(Math.max(0,categories.getChildAt(active).getRight()-scroller.getWidth()),0));
        flex(tools,scroller);
        tools.addView(expandButton());
        lab.stage.addView(tools,lab.stage.indexOfChild(lab.scroll));
    }
    void show(LinearLayout page){
        browser.clear();
        if(result()==null){
            LinearLayout empty=card(page);
            add(empty,title("运行一次，看清每一击"),note("当前方案 · "+plan().optString("title")+"\n"+lab.library.summary(plan())),
                    space(10),primary("运行模拟",lab::simulate),space(6),button("调整模拟设置",lab.rotation::settings));
            return;
        }
        if(lab.fromComparison)add(page,item("对照复盘 · "+lab.snapshot.optString("title"),
                "按本轮参数复核。当前草稿保持不变。","回到对照",lab.tools.comparisons::show),space(8));
        else if(lab.stale())add(page,warn("草稿已修改。下方仍是上次模拟「"+lab.snapshot.optString("title")+"」的结果。"),space(8));
        if(expanded)pad(page,2,2);
        if(!expanded||tab==0)toolbar();
        if(focus()){
            android.widget.ScrollView shown=lab.scroll;
            int position=lab.positions[3];
            shown.post(()->{if(lab.scroll==shown)shown.scrollTo(0,position);});
        }
        if(tab==0)overview(page);else browser.show(page);
    }
    private void classicOverview(LinearLayout page){
        JSONObject r=result();
        int n=r.optInt("iterations");
        LinearLayout hero=card(page);
        hero.setBackground(bg(DARK,19,0));
        add(hero,label(n>1?"全队平均秒伤  ·  "+n+" 次":"全队秒伤  ·  单次",14,0xffb5dcd5,false),
                label(rounded(r.optDouble("dps")),34,PAPER,true),
                label("累计伤害 "+rounded(r.optDouble("total"))+"  /  "+num(r.optDouble("seconds"))+" 秒",15,GOLD,true));
        gap(hero,10);
        hero.addView(label("种子 "+str(lab.snapshot,"fixedSeed",str(o(r,"trace"),"batchSeed","随机"))+"  ·  详情样本 "+hits().length()+" 击",13,0xffb5dcd5,false));
        if(n>1)page.addView(note("秒伤、总伤害与贡献取全批均值。下方逐击、战场和曲线使用同一次样本。"));
        if(a(r,"warnings").length()>0)add(page,warn(String.join("、",strings(a(r,"warnings")))),space(8));
        new BossReport(this).show(page);
        combat.overview(page);
        LinearLayout contribution=card(page);
        section(contribution,"队员贡献","伤害来源",this::sources);
        JSONArray teams=a(r,"teams");
        for(int i=0;i<teams.length();i++){
            int index=i;
            double rate=r.optDouble("dps")>0?teams.optDouble(i)/r.optDouble("dps"):0;
            LinearLayout row=line();
            row.addView(tag(i));
            gap(row,9);
            flex(row,label(rounded(teams.optDouble(i))+" / 秒",14,ink(i),true));
            row.addView(label(num(100*rate)+"%",14,ink(i),false));
            row.addView(label("  ›",20,HINT,false));
            row.setContentDescription("查看贡献，"+who(i)+"，每秒 "+rounded(teams.optDouble(i))+"，占比 "+num(100*rate)+"%");
            row.setMinimumHeight(dp(48));
            pad(row,0,6);
            clickable(row,()->teamDetails(index));
            contribution.addView(row);
            LinearLayout bar=line();
            bar.setBackground(bg(BG,4,0));
            if(rate>0){
                android.view.View fill=new android.view.View(host);
                fill.setBackground(bg(ink(i),4,0));
                bar.addView(fill,new LinearLayout.LayoutParams(0,dp(6),(float)rate));
                if(rate<1)bar.addView(space(0),new LinearLayout.LayoutParams(0,dp(6),1f-(float)rate));
            }
            contribution.addView(bar,size(-1,dp(6)));
            gap(contribution,6);
        }
    }
    void overview(LinearLayout page){
        JSONObject r=result();
        if(lab.themed())new ReviewOverview(this).show(page);
        else classicOverview(page);
        JSONArray decisions=a(r,"enemyDecisions");
        if(decisions.length()>0){
            LinearLayout box=card(page);
            section(box,"敌人选招","查看候选",this::decisions);
            box.addView(note(EnemyChoices.overview(decisions)));
        }
        if(r.has("enemySummary")){
            JSONObject enemy=o(r,"enemySummary");
            LinearLayout box=card(page);
            section(box,"敌人行动","查看时间轴",this::enemyActions);
            pair(box,"起手 / 命中 / 规避",enemy.optInt("attacks")+" / "+enemy.optInt("contacts")+" / "+enemy.optInt("evaded"));
            pair(box,"落空 / 中断",enemy.optInt("misses")+" / "+enemy.optInt("cancelled"));
            pair(box,"护盾吸收 / 生命损失",num(enemy.optDouble("absorbed",0))+" / "+num(enemy.optDouble("lost",0)));
            JSONArray actions=a(r,"enemyActions");
            int count=0,first=-1,react=-1,focused=0,firstFocus=-1,firstDebt=-1,ticks=0;
            double drained=0;
            for(int i=0;i<actions.length();i++){
                JSONObject e=at(actions,i);
                if(!str(o(e,"contact"),"name","").isEmpty()){count++;if(react<0)react=i;}
                if(first<0&&e.optDouble("lost",0)>0)first=i;
                if(firstDebt<0&&debt(e))firstDebt=i;
                if(bleed(e)){ticks++;drained+=e.optDouble("lost",0);}
                if(!str(e,"focus","").isEmpty()){focused++;if(firstFocus<0)firstFocus=i;}
            }
            if(firstDebt>=0){
                JSONObject event=at(actions,firstDebt);
                box.addView(item("生命之契 · 首次 F"+event.optInt("frame"),who(event.optInt("actor",-1))+
                        " · "+debtText(event)+"\n持续流失 "+ticks+" 次，共 "+num(drained)+" 点，已计入生命损失",
                        "查看",()->enemyActions("生命之契")));
                last(box,event.optInt("actor",-1));
            }
            if(firstFocus>=0){
                JSONObject target=at(actions,firstFocus);
                box.addView(item("诱敌记录 · "+focused+" 条","首次 F"+target.optInt("frame")+" · 瞄准 "+target.optString("focus")+
                        "，范围仍可能波及前台","查看",()->enemyActions(true)));
            }
            if(count>0){
                int index=react;JSONObject record=at(actions,index);
                box.addView(item("受击反应 "+count+" 次","首次 F"+record.optInt("frame")+" · "+reaction(record),"详情",()->enemyAction(record)));
            }
            if(first>=0){
                JSONObject record=at(actions,first);
                box.addView(item("首次生命损失 · F"+record.optInt("frame"),record.optString("name")+" · "+num(record.optDouble("lost")),"详情",()->enemyAction(record)));
            }
        }
        if(r.has("encounter")){
            JSONObject e=o(r,"encounter");
            LinearLayout box=card(page);
            section(box,"多目标遭遇","查看各成员",()->details("遭遇成员",pretty(a(e,"members"))));
            pair(box,"主目标秒伤",rounded(e.optDouble("primaryDPS")));
            pair(box,"全场秒伤",rounded(e.optDouble("fieldDPS")));
            pair(box,"护盾吸收",rounded(e.optDouble("absorbed")));
        }
        LinearLayout hits=card(page);
        section(hits,"逐击伤害","查找全部",this::searchHits);
        for(int i=0;i<Math.min(8,hits().length());i++){
            int index=i;
            JSONArray h=row(hits(),i);
            int actor=h.optInt(1,-1);
            String value=rounded(BossReadout.display(h))+(h.optBoolean(5)?" *":"");
            LinearLayout line=item("F"+h.optInt(0)+" · "+str(h,2),who(actor)+" · "+str(h,3)+" · "+str(h,4)+BossReadout.impact(h),
                    value,()->hit(index));
            color(line,actor);
            Elements.amount(line,value,element(actor));
            hits.addView(line);
        }
        if(hits().length()==0)hits.addView(note("样本中没有造成伤害的命中。请核对动作、距离和目标状态。"));
        new TraceBrowser(lab).results(page);
        comparison(page);
        page.addView(button("分享此次方案的回放",()->new Replay(lab).export(lab.snapshot,frame)));
        gap(page,6);
        add(page,rowButtons(button("导出结果",()->host.export(lab.snapshot.optString("title")+".result.json",r.toString())),
                button("导出逐击",this::exportHits)));
    }
    void teamDetails(int index) {
        int iterations=Math.max(1,result().optInt("iterations"));
        double damage=a(result(),"teams").optDouble(index,0),total=result().optDouble("dps",0);
        JSONArray energy=row(a(result(),"energy"),index);
        Sheet s=new Sheet(who(index)+" · 战斗详情");
        color(s.heading,index);
        LinearLayout numbers=line();
        flex(numbers,label(rounded(damage)+" / 秒",24,ink(index),true));
        numbers.addView(label("占比 "+num(total>0?damage*100/total:0)+"%",14,ink(index),true));
        s.body.addView(numbers);
        if(iterations>1)s.body.addView(note("秒伤、来源与上场数据取 "+iterations+" 次平均值。逐击记录来自单次样本。"));
        add(s.body,space(8),rowButtons(button("伤害来源",()->sources(index)),
                primary("逐击记录",()->searchHits(index,s::close))),space(12));
        divider(s.body);
        pair(s.body,"上场时间",num(energy.optDouble(1,0))+" 秒");
        pair(s.body,"结束能量",num(energy.optDouble(2,0)));
        divider(s.body);
        String[] reasons={"能量不足","战技冷却","爆发冷却","切人冷却","冲刺冷却","体力不足","动作间隔"};
        LinearLayout waits=col(),none=col();
        for(int k=0;k<reasons.length;k++){
            double seconds=energy.optDouble(k+3,0);
            pair(seconds>0?waits:none,reasons[k],num(seconds)+" 秒");
        }
        LinearLayout waiting=line();
        flex(waiting,label(waits.getChildCount()==0?"等待时间 · 无等待":"等待时间",14,PRIMARY,true));
        none.setVisibility(android.view.View.GONE);
        if(none.getChildCount()>0){
            TextView all=soft("查看全部",null);
            clickable(all,()->{
                boolean expand=none.getVisibility()!=android.view.View.VISIBLE;
                none.setVisibility(expand?android.view.View.VISIBLE:android.view.View.GONE);
                all.setText(expand?"收起零值":"查看全部");
            });
            waiting.addView(all);
        }else waiting.setMinimumHeight(dp(42));
        add(s.body,waiting,waits,none);
        s.show();
    }
    void sources(){sources(-1);}
    void sources(int owner){
        JSONArray list=a(result(),"sources");
        boolean batch=result().optInt("iterations")>1;
        String heading=(owner>=0?who(owner)+" · ":"")+"伤害来源";
        ResultTable table=new ResultTable(lab,heading,list.length(),i->{
            JSONArray r=row(list,i);int member=r.optInt(0,-1);
            return new Choice(""+i,who(member)+" · "+str(r,1),
                    num(r.optDouble(2))+" / 秒   ·   "+(batch?"平均 ":"")+num(r.optDouble(3))+" 次").colored(who(member),element(member));
        },(index,leave)->{
            JSONArray r=row(list,index);int member=r.optInt(0,-1);
            Sheet sheet=new Sheet(str(r,1));
            add(sheet.body,label(who(member),16,ink(member),true),
                    label(num(r.optDouble(2))+" / 秒",24,ink(member),true),note((batch?"平均命中次数 ":"命中次数 ")+num(r.optDouble(3))));
            if(batch)sheet.body.addView(note("本批 "+result().optInt("iterations")+" 次模拟的平均值"));
            sheet.show();
        }).amount(i->num(row(list,i).optDouble(2)));
        if(owner>=0)table.include(i->row(list,i).optInt(0,-1)==owner);
        table.show();
    }
    void searchHits(){searchHits(-1,()->{});}
    void searchHits(int owner,Runnable leaveActor){
        stop();
        JSONArray list=hits();
        String heading=(owner>=0?who(owner)+" · ":"")+"逐击伤害";
        ResultTable table=new ResultTable(lab,heading,list.length(),i->{
            JSONArray h=row(list,i);int actor=h.optInt(1,-1);
            return new Choice(""+i,"F"+h.optInt(0)+" · "+str(h,2)+"  "+rounded(BossReadout.display(h)),
                    who(actor)+" · "+str(h,3)+" · "+str(h,4)+" · 目标 "+str(h,6)+BossReadout.impact(h)+(h.optBoolean(5)?" · 暴击":""))
                    .colored(who(actor),element(actor));
        },(i,leave)->hit(i,()->{leave.run();leaveActor.run();})).amount(i->rounded(BossReadout.display(row(list,i))));
        // The attacker index belongs to the simulated team. A repeated name,
        // an off-field attack or a different damage element cannot reassign it.
        if(owner>=0)table.include(i->row(list,i).optInt(1,-1)==owner);
        table.show();
    }
    void hit(int i){hit(i,()->{});}
    private void hit(int i,Runnable leave){
        JSONArray h=row(hits(),i);
        int prior=frame,at=h.optInt(0);
        browser.stop();frame=at;
        Sheet s=new Sheet("F"+at+" · "+str(h,2));
        int actor=h.optInt(1,-1);
        TextView info=note(who(actor)+" · "+str(h,3)+" · "+str(h,4));
        color(info,actor);
        add(s.body,label(num(BossReadout.display(h)),27,ink(actor),true),info);
        if(!BossReadout.label(h).isEmpty()){
            pair(s.body,"结算类型",BossReadout.label(h));
            pair(s.body,"计入总伤",num(h.optDouble(7)));
        }
        s.body.addView(fixed(str(h,8)));
        boolean[] navigating={false};
        s.dialog.setOnDismissListener(d->{if(!navigating[0]&&frame==at)frame=prior;});
        java.util.function.IntConsumer jump=page->{
            navigating[0]=true;
            leave.run();
            browser.jump(page,at);
        };
        s.submit("定位逐帧",()->jump.accept(1));
        s.submit("二维战场",()->jump.accept(2));
        s.show();
    }
    static String reaction(JSONObject e){
        JSONObject c=o(e,"contact");String name=str(c,"name","");
        if(c.optDouble("amplify",0)>0)name+=" × "+num(c.optDouble("amplify"));
        if(c.optDouble("extra",0)>0)name+=" · 剧变 "+num(c.optDouble("extra"));
        if(c.optInt("frozen")>0)name+=" · 冻结 "+c.optInt("frozen")+" 帧";
        if(c.optInt("cooldown")>0)name+=(name.isEmpty()?"":" · ")+"附着冷却 "+c.optInt("cooldown")+" 帧";
        return name;
    }
    static boolean bleed(JSONObject e){return "生命流失".equals(e.optString("state"));}
    static boolean debt(JSONObject e){
        return bleed(e)||e.optDouble("debtBefore",0)>0||e.optDouble("debtAfter",0)>0||e.optDouble("debtMultiplier",0)>0;
    }
    static String debtText(JSONObject e){
        return num(e.optDouble("debtBefore",0))+" → "+num(e.optDouble("debtAfter",0));
    }
    static String receipt(JSONObject e){
        String text=e.optString("name")+" · "+e.optString("state");
        if(!str(e,"focus","").isEmpty())text+=" · 目标 "+e.optString("focus");
        String effect=reaction(e);
        if(!effect.isEmpty())text+=" · "+effect;
        if(!bleed(e)&&e.opt("hitPower") instanceof Number)
            text+=" · 第 "+e.optInt("part")+" 段 "+PartPowers.factor(e.optDouble("hitPower"));
        if(debt(e))text+=" · 生命之契 "+debtText(e);
        if(e.optDouble("debtMultiplier",0)>0)text+=" · 有契时 ×"+num(e.optDouble("debtMultiplier"));
        if(e.optDouble("absorbed",0)>0)text+=" · 吸收 "+num(e.optDouble("absorbed"));
        if(e.optDouble("lost",0)>0)text+=" · 扣血 "+num(e.optDouble("lost"));
        return text;
    }
    void contact(LinearLayout body,JSONObject e){
        if(!str(e,"focus","").isEmpty())pair(body,"瞄准目标",e.optString("focus"));
        if(!bleed(e)&&e.opt("hitPower") instanceof Number)
            pair(body,"第 "+e.optInt("part")+" 段基础倍率",PartPowers.factor(e.optDouble("hitPower")));
        if(debt(e))pair(body,"生命之契",debtText(e));
        if(e.optDouble("debtMultiplier",0)>0)pair(body,"有契时倍率","× "+num(e.optDouble("debtMultiplier")));
        if(bleed(e))body.addView(note("流失跟随原受击者，换人后仍会继续。上面的扣血已计入总生命损失，不增加接触次数，也不重复结算附着和护盾。"));
        JSONObject c=o(e,"contact");
        if(c.length()==0)return;
        if(!str(c,"name","").isEmpty())body.addView(title("受击 · "+c.optString("name")));
        if(c.optDouble("amplify",0)>0)pair(body,"增幅倍率","× "+num(c.optDouble("amplify")));
        if(c.optDouble("units",0)>0)pair(body,"入射 / 附着后",num(c.optDouble("units"))+" / "+num(c.optDouble("applied",0))+" U");
        if(!str(c,"prior","").isEmpty())pair(body,"原有"+lab.element(c.optString("prior"))+"附着",
                num(c.optDouble("before",0))+" → "+num(c.optDouble("after",0))+" U");
        if(c.optInt("cooldown")>0)pair(body,"同招附着冷却","剩余 "+c.optInt("cooldown")+" 帧");
        if(c.optInt("frozen")>0)pair(body,"冻结限制行动",c.optInt("frozen")+" 帧");
        if(c.optDouble("extra",0)>0){
            pair(body,"剧变伤害",num(c.optDouble("extra")));
            pair(body,"其中吸收 / 扣血",num(c.optDouble("extraShield",0))+" / "+num(c.optDouble("extraLost",0)));
            body.addView(note("剧变部分已计入上面的吸收和扣血合计。"));
        }
    }
    EnemyChoices choices(){
        return new EnemyChoices(lab,a(result(),"enemyDecisions"),lab.snapshot,"定位逐帧",
                f->browser.jump(1,f),o(result(),"spatial").has("tracks")?f->browser.jump(2,f):null);
    }
    void decisions(){browser.stop();choices().show();}
    void enemyActions(){enemyActions(false);}
    void enemyActions(boolean onlyFocus){enemyActions(onlyFocus?"诱敌记录":"敌人行动");}
    void enemyActions(String title){
        browser.stop();
        JSONArray actions=a(result(),"enemyActions");
        ResultTable table=new ResultTable(lab,title,actions.length(),i->{
            JSONObject e=at(actions,i);
            String category=bleed(e)?"流失":!str(o(e,"contact"),"name","").isEmpty()?"反应":e.optBoolean("field")?"区域":
                    e.optDouble("lost",0)>0||e.optDouble("absorbed",0)>0?"受击":"时序";
            int actor=e.optInt("actor",-1);
            String target=debt(e)?(bleed(e)?"流失者 ":"受击者 ")+who(actor)+" · ":"";
            Choice choice=new Choice(""+i,"F"+e.optInt("frame")+" · "+receipt(e),
                    target+e.optString("enemy")+" "+e.optString("why"),lab.element(e.optString("element")),category);
            return target.isEmpty()?choice:choice.colored(who(actor),element(actor));
        },index->enemyAction(at(actions,index)));
        if("诱敌记录".equals(title))table.include(i->!str(at(actions,i),"focus","").isEmpty());
        if("生命之契".equals(title))table.include(i->debt(at(actions,i)));
        table.groups("时序","受击","反应","流失","区域").show();
    }
    void enemyAction(JSONObject e){
        int f=e.optInt("frame");
        Sheet s=new Sheet("F"+f+" · "+e.optString("state"));
        s.body.addView(title(e.optString("enemy")+" · "+e.optString("name")));
        if(!e.optString("why").isEmpty())s.body.addView(note(e.optString("why")));
        if(bleed(e)){
            pair(s.body,"流失者",who(e.optInt("actor",-1)));last(s.body,e.optInt("actor",-1));
            int active=row(frames(),f).optInt(0,-1);
            if(active>=0){pair(s.body,"当帧前台",combat.active(row(frames(),f)));last(s.body,active);}
            pair(s.body,"此次流失",num(e.optDouble("lost",0)));
        }else{
            pair(s.body,"起手 / 判定段","F"+e.optInt("start")+" / 第 "+e.optInt("part")+" 段");
            pair(s.body,"前台队员",who(e.optInt("actor",-1)));last(s.body,e.optInt("actor",-1));
            pair(s.body,"伤害元素",lab.element(e.optString("element")));
            pair(s.body,"来源位置",FrameBrowser.positionOf(e));
            pair(s.body,"瞄准位置","("+num(e.optDouble("aimX",0))+", "+num(e.optDouble("aimY",0))+")");
            pair(s.body,"吸收 / 扣血",num(e.optDouble("absorbed",0))+" / "+num(e.optDouble("lost",0)));
        }
        contact(s.body,e);
        if(lab.track()&&!lab.stale())s.option("参考 F"+f+" 调整输入","改请求时间或绑定偏移，确认后再模拟",()->new FrameAdjust(lab,f).choose());
        s.submit("定位逐帧",()->browser.jump(1,f));s.submit("查看战场",()->browser.jump(2,f));s.show();
    }
    void comparison(LinearLayout page){
        LinearLayout box=card(page);
        section(box,"排轴对照","设为基准",()->{
            lab.baseline=obj("plan",lab.snapshot,"dps",result().optDouble("dps"),"total",result().optDouble("total"),
                    "teams",a(result(),"teams"),"hits",hits().length());
            redraw();
        });
        box.addView(soft("多套排轴对照",lab.tools.comparisons::show));
        if(lab.baseline==null){
            box.addView(note("将此次结果设为基准，再调整动作或装备重新模拟。基准保留到退出应用。"));return;
        }
        JSONObject before=lab.baseline,p=o(before,"plan");
        box.addView(note("基准 · "+p.optString("title")+" · "+p.optString("duration")+" 秒"));
        if(p.isNull("fixedSeed")||!p.optString("fixedSeed").equals(lab.snapshot.optString("fixedSeed"))||
                p.optInt("iterations")!=lab.snapshot.optInt("iterations"))
            box.addView(warn("种子或样本数未对齐，差值含随机波动。"));
        pair(box,"秒伤变化",delta(before.optDouble("dps"),result().optDouble("dps")));
        pair(box,"总伤害变化",delta(before.optDouble("total"),result().optDouble("total")));
        pair(box,"样本击数变化",delta(before.optInt("hits"),hits().length()));
        box.addView(soft("打开基准方案",()->lab.library.present(p)));
    }
    String delta(double before,double after){
        double change=after-before;
        return (change>0?"+":"")+num(change)+(before==0?"":"  ("+num(100*change/before)+"%)");
    }
    String csv(String value){
        String s=value.trim();
        String v=!s.isEmpty()&&"=+@-".indexOf(s.charAt(0))>=0?"'"+value:value;
        return "\""+v.replace("\"","\"\"")+"\"";
    }
    void exportHits(){
        boolean extra=false;
        for(int i=0;i<hits().length();i++)if(row(hits(),i).optJSONObject(9)!=null){extra=true;break;}
        StringBuilder out=new StringBuilder("\uFEFF帧,角色,来源,元素,反应,暴击,目标,伤害");
        if(extra)out.append(",结算类型,显示值,槽位,轮数");
        out.append("\r\n");
        for(int i=0;i<hits().length();i++){
            JSONArray h=row(hits(),i);
            out.append(h.optInt(0)).append(',').append(csv(who(h.optInt(1)))).append(',').append(csv(str(h,2))).append(',')
                    .append(csv(str(h,3))).append(',').append(csv(str(h,4))).append(',').append(h.optBoolean(5)?"是":"否")
                    .append(',').append(h.optInt(6)).append(',').append(str(h,7));
            if(extra){
                JSONObject meta=at(h,9);
                out.append(',').append(csv(BossReadout.label(h))).append(',').append(str(meta,"display",str(h,7)))
                        .append(',').append(str(meta,"slot","")).append(',').append(str(meta,"wave",""));
            }
            out.append("\r\n");
        }
        host.export(lab.snapshot.optString("title")+"-逐击.csv",out.toString());
    }
}
