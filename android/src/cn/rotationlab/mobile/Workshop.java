package cn.rotationlab.mobile;

import android.widget.LinearLayout;

final class Workshop extends Panel {
    final Inventory inventory;
    final Optimization optimization;
    final Blueprint blueprint;
    final BatchComparison comparisons;
    Workshop(Lab lab){super(lab);inventory=new Inventory(lab);optimization=new Optimization(lab);blueprint=new Blueprint(lab);comparisons=new BatchComparison(lab);}
    static final class Tool {
        final Choice entry;
        final Runnable start;
        Tool(String title,String hint,String group,String aliases,Runnable start){
            entry=new Choice(title,title,hint,aliases,group);
            this.start=start;
        }
    }
    // Search and the visible rows share one command per tool. Rebuild the catalog
    // when the workspace opens so account names and the current plan are fresh.
    java.util.Map<String,Tool> catalogOfTools(){
        Accounts accounts=new Accounts(lab);
        java.util.Map<String,Tool> result=new java.util.LinkedHashMap<>();
        for(Tool tool:new Tool[]{
            new Tool("练度与背包",host.files.account(),"角色","uid 切换档案 管理 账号",accounts::show),
            new Tool("我的角色","从当前档案选人入队","角色","换人 已装备 添加",()->new QuickRoster(lab).show(-1)),
            new Tool("角色同步","导入练度或扫描结果","角色","good kamera 识别 背包 uid",()->accounts.open(Accounts.AUTO,-1)),
            new Tool("练度库","查看保存的角色副本","角色","人物 存档",()->lab.team.profiles(-1)),
            new Tool("背包与试配","试用背包里的武器和圣遗物","角色","替换 扫描 练度 配装",inventory::show),
            new Tool("方案库","保存、切换或恢复本地方案","方案","新建 草稿 副本",lab.library::show),
            new Tool("导入排轴","打开桌面或手机上的方案","方案","json 文件 读取",lab.library::importPlan),
            new Tool("导出排轴","保留蓝图与扩展字段","方案","json 文件 保存",lab.library::exportPlan),
            new Tool("随包练习","从现成示例开始","方案","案例 示例 教程 教学",lab.library::examples),
            new Tool("逐步试演","停在下一击，试走位或退回上个停点","试排","单步 交互 手动",()->new LiveTrial(lab).show()),
            new Tool("分析当前排轴","DPS 对照、组合试排、按键容错与走位复核","试排","伤害 秒伤 损失 dps 容错 分歧 掉招 衔接 接招 偏移 组合 稳定 走位 回位 规避",()->new RotationAdvice(lab).show()),
            new Tool("多套排轴对照","使用相同种子比较草稿、存档和预设","试排","方案 比较 对比 伤害 dps",comparisons::show),
            new Tool("优化圣遗物","选择可调整的副词条和优化目标","试排","重塑 词条 配装 优化器",optimization::show),
            new Tool("试排等待空档","调整等待，比较秒伤和出手时机","试排","间隔 比较 dps",this::tryGap),
            new Tool("参数反演","从观测值拟合参数，验证并导出报告","试排","实测 拟合",()->new Inversion(lab).show()),
            new Tool("分享与回放","匿名回看并还原交互输入","方案","复盘 录像 同帧",()->new Replay(lab).show()),
            new Tool("备份方案与练度","换机时批量导出或合并副本","方案","还原 迁移 存档",()->new LibraryArchive(lab).show()),
            new Tool("蓝图导入","导入或切换角色、敌人、行动与规则","进阶","模组 节点 反应 战斗",this::blueprints),
            new Tool("排轴脚本","使用自定义引擎动作语法","进阶","编辑 gcsim",lab.rotation::script),
            new Tool("模拟配置","检查实际引擎输入","进阶","gcsim 配置",lab.rotation::config),
            new Tool("完整方案","查看当前排轴和挂载的蓝图","进阶","json 原文",()->details("完整方案",J.pretty(plan()))),
            new Tool("外观与排法","切换主题与动作排法","帮助","界面 主题 配色 分组 列表 头像 经典 布局",lab.appearance::show),
            new Tool("安卓触控指南","入门、功能检索与能力对照","帮助","教程 手册 使用",()->new Guide(lab).show()),
            new Tool("开源许可与数据说明","项目、引擎和图标来源","帮助","关于 版权 协议",this::licenses)
        }){
            if(result.put(tool.entry.key,tool)!=null)throw new IllegalStateException("重复的工具名 "+tool.entry.key);
        }
        return result;
    }
    void findTool(java.util.Map<String,Tool> tools){
        java.util.List<Choice> choices=new java.util.ArrayList<>();
        for(Tool tool:tools.values())choices.add(tool.entry);
        pick("工具",choices,"",key->tools.get(key).start.run(),true);
    }
    void show(LinearLayout page){
        java.util.Map<String,Tool> tools=catalogOfTools();
        LinearLayout lookup=line(),search=line();
        search.setBackground(bg(lab.themed()?MINT:PAPER,lab.themed()?9:18,0));pad(search,12,2);
        search.setMinimumHeight(dp(48));
        search.addView(new NavigationIcon(host,NavigationIcon.SEARCH,HINT),size(dp(22),dp(22)));
        gap(search,7);
        flex(search,label("搜索工具",14,HINT,false));
        search.setContentDescription("搜索工具");
        clickable(search,()->findTool(tools));
        flex(lookup,search);
        if(!lab.themed())lookup.addView(soft("安卓触控指南",tools.get("安卓触控指南").start));
        add(page,lookup,space(10));
        if(lab.themed()){new ToolShelf(lab).show(page,tools);return;}
        page.addView(button("外观与排法",tools.get("外观与排法").start));gap(page,8);
        LinearLayout roster=card(page);
        Tool account=tools.get("练度与背包");
        add(roster,item(account.entry.label,account.entry.desc,"切换与管理",account.start),
                rowButtons(primary("我的角色",tools.get("我的角色").start),button("角色同步",tools.get("角色同步").start)),
                space(4),rowButtons(soft("练度库",tools.get("练度库").start),soft("背包与试配",tools.get("背包与试配").start)));
        String[] fast={"方案库","导入排轴","导出排轴","随包练习"};
        int[] icons={NavigationIcon.FILES,NavigationIcon.IMPORT,NavigationIcon.EXPORT,NavigationIcon.PRACTICE};
        android.content.res.Configuration screen=host.getResources().getConfiguration();
        int columns=screen.screenWidthDp>=345*Math.max(1,screen.fontScale)?4:2;
        LinearLayout row=null;
        for(int i=0;i<fast.length;i++){
            if(i%columns==0){
                if(i>0)gap(page,6);
                row=line();row.setBaselineAligned(false);
                page.addView(row);
            }else gap(row,6);
            Tool tool=tools.get(fast[i]);
            LinearLayout button=columns==4?col():line();
            button.setGravity(android.view.Gravity.CENTER);
            button.setBackground(bg(PAPER,13,0));pad(button,2,9);
            button.setMinimumHeight(dp(52));
            button.addView(new NavigationIcon(host,icons[i],PRIMARY),size(dp(23),dp(23)));
            gap(button,5);
            android.widget.TextView text=label(tool.entry.label,13,INK,true);
            text.setGravity(android.view.Gravity.CENTER);
            button.addView(text,size(-2,-2));
            button.setContentDescription(tool.entry.label);
            button.setTooltipText(tool.entry.desc);
            clickable(button,tool.start);
            flex(row,button);
        }
        gap(page,12);
        sectionOf(page,tools,"试排与优化","逐步试演","分析当前排轴","多套排轴对照","优化圣遗物","试排等待空档","参数反演");
        sectionOf(page,tools,"分享与备份","分享与回放","备份方案与练度");
        sectionOf(page,tools,"进阶","蓝图导入","排轴脚本","模拟配置","完整方案");
        LinearLayout about=card(page);
        add(about,title("原神排轴 · 安卓触控版"),note("0.12.0-dev.14 · 触控测试版\n使用与桌面相同的引擎和离线数据。所有存档均在应用私有目录，卸载前请手动导出。"),
                button("开源许可与数据说明",tools.get("开源许可与数据说明").start));
    }
    private void sectionOf(LinearLayout page,java.util.Map<String,Tool> tools,String section,String... names){
        LinearLayout panel=card(page);
        panel.addView(label(section,13,PRIMARY,true));
        boolean first=true;
        for(String name:names){
            Tool tool=tools.get(name);
            if(!first)divider(panel);
            panel.addView(item(tool.entry.label,tool.entry.desc,"",tool.start));
            first=false;
        }
    }
    void licenses(){
        Sheet s=new Sheet("开源许可与数据说明");
        String[] names={"项目许可","gcsim 引擎","引擎 MIT 声明","背包数据","Go 与引擎依赖","图标来源与使用"};
        String[] files={"app","engine","mit","inventory","go","icons"};
        for(int i=0;i<names.length;i++){
            int index=i;
            s.option(names[i],"",()->host.bundled("licenses/"+files[index]+".txt",text->details(names[index],text)));
        }
        s.show();
    }
    void blueprints(){blueprint.show();}
    void tryGap(){optimization.gaps();}
}
