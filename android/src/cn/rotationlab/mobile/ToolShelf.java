package cn.rotationlab.mobile;

import android.content.res.Configuration;
import android.view.View;
import android.widget.LinearLayout;
import java.util.Map;

import static cn.rotationlab.mobile.Glyph.*;

/** Compact shortcuts, using the same commands as the searchable catalog. */
final class ToolShelf extends Panel {
    ToolShelf(Lab lab){super(lab);}

    void show(LinearLayout page,Map<String,Workshop.Tool> tools){
        section(page,tools,"角色与方案",new String[]{"练度与背包","方案库","背包与试配","优化圣遗物"},
                new int[]{STACK,-NavigationIcon.FILES,LINK,STAR});
        section(page,tools,"排轴与试演",new String[]{"导入排轴","导出排轴","逐步试演","分析当前排轴","多套排轴对照","蓝图导入","排轴脚本"},
                new int[]{-NavigationIcon.IMPORT,-NavigationIcon.EXPORT,PLAY,TARGET,GROUP,BOOK,CODE});
        section(page,tools,"数据与设置",new String[]{"外观与排法","模拟配置","分享与回放","备份方案与练度","安卓触控指南","开源许可与数据说明"},
                new int[]{LOOK,SETTINGS,LINK,STACK,BOOK,LIST});
        section(page,tools,"练度管理",new String[]{"我的角色","角色同步","练度库","随包练习"},
                new int[]{PERSON,LINK,AVATAR,-NavigationIcon.PRACTICE});
        section(page,tools,"进阶",new String[]{"试排等待空档","参数反演","完整方案"},new int[]{CLOCK,TARGET,CODE});
    }

    private void section(LinearLayout page,Map<String,Workshop.Tool> tools,String heading,String[] names,int[] icons){
        Configuration conf=host.getResources().getConfiguration();
        float width=(conf.screenWidthDp-(lab.stage==lab.root?0:73))/Math.max(1f,conf.fontScale);
        int columns=width<330?1:width>=745?4:2;
        gap(page,12);
        LinearLayout head=line();
        pad(head,2,5);
        View mark=new View(host);
        mark.setBackground(bg(ACCENT,2,0));
        head.addView(mark,size(dp(3),dp(14)));gap(head,8);
        head.addView(label(heading,16,INK,true));page.addView(head);
        for(int i=0;i<names.length;i+=columns){
            LinearLayout row=line();row.setBaselineAligned(false);
            page.addView(row);
            for(int j=0;j<columns;j++){
                if(j>0)gap(row,14);
                LinearLayout holder=col();
                flex(row,holder);
                int k=i+j;
                if(k>=names.length)continue;
                Workshop.Tool tool=tools.get(names[k]);
                LinearLayout tile=line();pad(tile,3,7);tile.setMinimumHeight(dp(54));
                View icon=icons[k]<0?new NavigationIcon(host,-icons[k],PRIMARY):new Glyph(host,icons[k],PRIMARY);
                tile.addView(icon,size(dp(21),dp(21)));gap(tile,8);
                flex(tile,label(tool.entry.label,14,INK,false));
                tile.setContentDescription(tool.entry.label);
                tile.setTooltipText(tool.entry.desc);
                clickable(tile,tool.start);
                holder.addView(tile);
                if(i+columns<names.length)divider(holder);
            }
        }
        gap(page,8);
    }
}
