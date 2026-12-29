package cn.rotationlab.mobile;

import android.graphics.drawable.ColorDrawable;
import android.text.SpannableStringBuilder;
import android.text.Spanned;
import android.text.style.ForegroundColorSpan;
import android.view.View;
import android.view.ViewGroup;
import android.widget.BaseAdapter;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ListView;
import android.widget.TextView;

import java.util.Arrays;
import java.util.Locale;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.ThreadPoolExecutor;
import java.util.concurrent.TimeUnit;
import java.util.function.IntConsumer;
import java.util.function.IntFunction;
import java.util.function.IntPredicate;

import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;

/** Recycle visible rows. Never materialise a copy of every report string when opening a table. */
final class ResultTable extends Panel {
    private static final ThreadPoolExecutor SEARCH = new ThreadPoolExecutor(0,1,5,TimeUnit.SECONDS,
            new LinkedBlockingQueue<>(),r->{
                Thread t=new Thread(r,"rotation-records");
                t.setDaemon(true);
                return t;
            });
    private final String title;
    private final int count;
    private final IntFunction<Choice> make;
    // A detail sheet may keep this exact table, including its filter and scroll,
    // until the user explicitly jumps to another page.
    interface OpenRecord { void open(int record,Runnable leaveTable); }
    private final OpenRecord choose;
    private IntFunction<String> amount;
    private IntPredicate include;
    private String[] groups={};
    private String group="";
    private int[] visible;
    private volatile int version;
    private Runnable pending;
    private Sheet sheet;
    private ListView rows;
    private EditText search;
    private final BaseAdapter adapter=new BaseAdapter(){
        @Override public int getCount(){return visible==null?count:visible.length;}
        @Override public Choice getItem(int i){return make.apply(original(i));}
        @Override public long getItemId(int i){return original(i);}
        @Override public boolean hasStableIds(){return true;}
        @Override public View getView(int i,View recycled,ViewGroup parent){
            Cell row=recycled instanceof Cell?(Cell)recycled:new Cell();
            Choice entry=getItem(i);
            String value=amount==null?"":amount.apply(original(i));
            row.heading.setText(style(entry,entry.label,value,true));
            row.hint.setText(style(entry,entry.desc,value,false));
            row.hint.setVisibility(entry.desc.isEmpty()?View.GONE:View.VISIBLE);
            return row;
        }
    };
    private final class Cell extends LinearLayout {
        final TextView heading=label("",15,INK,true),hint=label("",13,HINT,false);
        Cell(){
            super(lab.host);
            setOrientation(VERTICAL);
            setGravity(android.view.Gravity.CENTER_VERTICAL);
            setMinimumHeight(dp(54));
            pad(this,3,7);
            addView(heading);addView(hint);
        }
    }

    ResultTable(Lab lab,String title,int count,IntFunction<Choice> make,IntConsumer choose){
        this(lab,title,count,make,(record,leave)->{leave.run();choose.accept(record);});
    }
    ResultTable(Lab lab,String title,int count,IntFunction<Choice> make,OpenRecord choose){
        super(lab);
        this.title=title;this.count=count;this.make=make;this.choose=choose;
    }
    ResultTable groups(String... labels){groups=labels;return this;}
    ResultTable amount(IntFunction<String> value){amount=value;return this;}
    ResultTable include(IntPredicate predicate){include=predicate;return this;}
    private int original(int i){return visible==null?i:visible[i];}

    // Only the damage field receives the actor colour. Attack element, reaction and target keep their own text.
    private CharSequence style(Choice c,String text,String amount,boolean heading){
        CharSequence value=Elements.tint(text,c.actorName,c.actorElement);
        if(amount.isEmpty())return value;
        int at=heading&&text.endsWith("  "+amount)?text.length()-amount.length():
                !heading&&text.startsWith(amount+" / 秒")?0:-1;
        if(at<0)return value;
        SpannableStringBuilder result=new SpannableStringBuilder(value);
        result.setSpan(new ForegroundColorSpan(Elements.ink(c.actorElement)),at,at+amount.length(),
                Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        return result;
    }

    void show(){
        if(count==0){alert(title,"暂时没有记录。");return;}
        sheet=new Sheet(title);
        search=input("",false);
        search.setHint("输入帧号、角色或关键词");
        search.setContentDescription(title.startsWith("搜索")?title:"搜索"+title);
        sheet.outer.addView(search,2,size(MATCH_PARENT,WRAP_CONTENT));
        if(groups.length>0){
            LinearLayout bar=line();
            for(int i=-1;i<groups.length;i++){
                String label=i<0?"":groups[i];
                TextView option=tab(i<0?"全部":label,i<0,()->{
                    group=label;
                    for(int k=0;k<bar.getChildCount();k++){
                        TextView chip=(TextView)bar.getChildAt(k);
                        boolean selected=(k==0?"":groups[k-1]).equals(group);
                        chip.setSelected(selected);
                        chip.setTextColor(selected?PAPER:HINT);
                        chip.setBackground(bg(selected?DARK:PAPER,13,0));
                    }
                    filter(false);
                });
                bar.addView(option);
            }
            sheet.outer.addView(strip(bar),3,size(MATCH_PARENT,WRAP_CONTENT));
        }
        rows=new ListView(host);
        rows.setDivider(new ColorDrawable(BORDER));
        rows.setDividerHeight(1);
        if(include!=null)visible=new int[0];
        rows.setAdapter(adapter);
        rows.setOnItemClickListener((parent,cell,position,id)->{
            int record=original(position);
            run(()->choose.open(record,sheet::close));
        });
        int index=sheet.outer.indexOfChild(sheet.scroll);
        sheet.outer.removeView(sheet.scroll);
        int h=Math.min(dp(Math.min(8,count)*74),(int)(host.getResources().getDisplayMetrics().heightPixels*.64));
        sheet.outer.addView(rows,index,new LinearLayout.LayoutParams(MATCH_PARENT,h,1));
        sheet.dialog.setOnDismissListener(d->{
            version++;
            if(pending!=null)lab.scheduler.removeCallbacks(pending);
        });
        onText(search,v->filter(true));
        sheet.show();
        if(include!=null)filter(false);
    }
    private void filter(boolean typing){
        final int ticket=++version;
        if(pending!=null)lab.scheduler.removeCallbacks(pending);
        String query=search.getText().toString().trim().toLowerCase(Locale.ROOT);
        final String category=group;
        if(category.isEmpty()&&query.isEmpty()&&include==null){publish(ticket,null);return;}
        final String[] tokens=query.isEmpty()?new String[0]:query.split("\\s+");
        if(count<=64){publish(ticket,find(ticket,category,tokens));return;}
        sheet.heading.setText(title+" · 搜索中");
        pending=()->SEARCH.execute(()->{
            int[] result=find(ticket,category,tokens);
            if(ticket==version)lab.scheduler.post(()->publish(ticket,result));
        });
        lab.scheduler.postDelayed(pending,typing?120:0);
    }
    private int[] find(int ticket,String category,String[] tokens){
        int[] matches=new int[count];
        int n=0;
        next:for(int i=0;i<count;i++){
            if(ticket!=version)return null;
            if(include!=null&&!include.test(i))continue;
            if(!category.isEmpty()||tokens.length!=0){
                Choice c=make.apply(i);
                if(!category.isEmpty()&&!c.group.equals(category))continue;
                for(String token:tokens)if(!matches(c.search,token))continue next;
            }
            matches[n++]=i;
        }
        return Arrays.copyOf(matches,n);
    }
    static boolean matches(String line,String token){
        if(token.length()<2||token.charAt(0)!='f')return line.contains(token);
        for(int i=1;i<token.length();i++)if(!Character.isDigit(token.charAt(i)))return line.contains(token);
        for(int p=line.indexOf(token);p>=0;p=line.indexOf(token,p+1)){
            int end=p+token.length();
            if(end==line.length()||!Character.isDigit(line.charAt(end)))return true;
        }
        return false;
    }
    private void publish(int ticket,int[] result){
        if(ticket!=version||!sheet.dialog.isShowing())return;
        visible=result;
        adapter.notifyDataSetChanged();
        rows.setSelection(0);
        sheet.heading.setText(adapter.getCount()==0?"没有找到匹配项":title+" · "+adapter.getCount());
    }
}
