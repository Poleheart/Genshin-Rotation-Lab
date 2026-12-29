package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.Typeface;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

import static cn.rotationlab.mobile.J.*;

/** The overview reads the simulated snapshot. Only the hit log represents an individual run. */
final class ReviewOverview extends Panel {
    private final Review review;
    private final JSONObject result;
    private final JSONArray teams;
    private final int theme;
    private final boolean narrow,batch;
    private final double seconds;

    ReviewOverview(Review review){
        super(review.lab);
        this.review=review;
        result=review.result();
        teams=a(result,"teams");
        seconds=result.optDouble("seconds");
        batch=result.optInt("iterations")>1;
        theme=lab.appearance.theme;
        narrow=host.getResources().getConfiguration().screenWidthDp<360;
    }

    void show(LinearLayout page){
        summary(page);
        if(batch)page.addView(note("秒伤、总伤害和队员贡献为 "+result.optInt("iterations")+" 次平均值。命中、逐秒伤害、逐击、战场和曲线来自同一次样本。"));
        if(a(result,"warnings").length()>0)add(page,warn(String.join("、",strings(a(result,"warnings")))),space(8));
        new BossReport(review).show(page);
        review.combat.overview(page);
        divider(page);
        members(page);
        divider(page);
        chart(page);
        String seed=str(lab.snapshot,"fixedSeed",str(o(result,"trace"),"batchSeed","随机"));
        add(page,note(num(seconds)+" 秒  ·  "+(batch?result.optInt("iterations")+" 次模拟":"单次模拟")+"  ·  种子 "+seed),space(8));
        details(page);
    }

    private static String value(double number){
        return Double.isFinite(number)?rounded(number):"—";
    }

    // Fit the full number inside its column, including separators and large accessibility fonts.
    private TextView field(String text,int sp,int color,boolean bold,boolean end){
        TextView v=label(text,sp,color,bold);
        v.setIncludeFontPadding(false);
        v.setMaxLines(1);
        v.setGravity((end?Gravity.END:Gravity.START)|Gravity.CENTER_VERTICAL);
        if(bold)v.setTypeface(Typeface.DEFAULT_BOLD);
        v.setAutoSizeTextTypeUniformWithConfiguration(dp(9),Math.max(dp(10),Math.round(v.getTextSize())),1,TypedValue.COMPLEX_UNIT_PX);
        return v;
    }
    private void column(LinearLayout parent,View item,float weight){
        parent.addView(item,new LinearLayout.LayoutParams(0,-2,weight));
    }
    private LinearLayout metric(String heading,String text){
        LinearLayout row=line();
        row.addView(label(heading,narrow?12:14,HINT,false));
        gap(row,4);
        flex(row,field(text,narrow?16:18,INK,true,true));
        return row;
    }
    private void summary(LinearLayout page){
        LinearLayout hero=line(),left=col(),right=col();
        pad(hero,3,8);
        add(left,field("平均每秒伤害",narrow?14:15,HINT,false,false),space(5),
                field(value(result.optDouble("dps")),narrow?32:39,PRIMARY,true,false));
        add(right,metric("总伤害",value(result.optDouble("total"))),space(15),
                metric(batch?"样本命中":"命中",result.optJSONArray("hits")==null?"—":review.hits().length()+" 次"));
        column(hero,left,narrow?.90f:1);
        gap(hero,8);
        flex(hero,right);
        page.addView(hero);
    }

    private LinearLayout heading(LinearLayout page,String text){
        LinearLayout row=line();
        row.addView(new View(host){
            final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
            @Override protected void onDraw(Canvas c){
                c.scale(getWidth()/16f,getHeight()/16f);
                p.setColor(ACCENT);p.setStrokeWidth(1.4f);p.setStyle(Paint.Style.STROKE);
                if(theme==0){
                    c.drawRoundRect(3,3,13,13,1,1,p);
                    p.setStyle(Paint.Style.FILL);c.drawRect(6,6,10,10,p);
                }else if(theme==1){
                    c.drawArc(2,1,14,13,180,180,false,p);
                    c.drawLine(2,7,2,14,p);c.drawLine(2,14,14,14,p);
                    c.drawLine(14,7,14,14,p);c.drawLine(8,7,8,14,p);
                }else{
                    c.drawLine(10,2,10,14,p);p.setStrokeWidth(2);c.drawLine(5,1,5,15,p);
                }
            }
        },size(dp(16),dp(16)));
        gap(row,8);
        TextView title=title(text);
        sizeText(title,narrow?16:17);title.setTypeface(Typeface.DEFAULT_BOLD);
        flex(row,title);
        row.setMinimumHeight(dp(44));
        row.setPadding(dp(1),dp(6),dp(5),0);
        page.addView(row);
        return row;
    }

    private void members(LinearLayout page){
        LinearLayout header=heading(page,"角色伤害");
        column(header,field("总伤害",14,HINT,false,true),.70f);
        column(header,field("占比",14,HINT,false,true),.73f);
        // Sort only the displayed indices. Repeated names and elements must still open the original actor.
        List<Integer> order=new ArrayList<>();
        for(int i=0;i<teams.length();i++)order.add(i);
        order.sort((i,j)->Double.compare(teams.optDouble(j,-1),teams.optDouble(i,-1)));
        for(int index:order)member(page,index);
        if(order.isEmpty())page.addView(note("本次结果没有队员伤害数据。"));
        gap(page,5);
    }
    private void member(LinearLayout page,int index){
        double dps=teams.optDouble(index),total=result.optDouble("dps");
        double rate=total>0?dps/total:Double.NaN;
        String share=Double.isFinite(rate)?num(100*rate)+"%":"—";
        String amount=value(seconds>0?dps*seconds:Double.NaN);
        String name=review.who(index);
        int color=review.ink(index);
        LinearLayout row=line(),data=col(),numbers=line(),bar=line();
        pad(row,5,6);
        int side=dp(narrow?36:42);
        row.addView(portrait(index,name,color),size(side,side));
        gap(row,narrow?9:14);
        int sp=narrow?14:16;
        column(numbers,field(name,sp,INK,true,false),1.05f);
        column(numbers,field(amount,sp,INK,false,true),.95f);
        column(numbers,field(share,sp,INK,true,true),1.03f);
        add(data,numbers,space(9));
        bar.setBackground(bg(MINT,1,0));
        if(rate>0){
            View fill=new View(host);
            fill.setBackground(bg(color,1,0));
            bar.setWeightSum(1);
            bar.addView(fill,new LinearLayout.LayoutParams(0,-1,(float)Math.min(1,rate)));
        }
        data.addView(bar,size(-1,dp(5)));
        flex(row,data);
        row.setContentDescription("查看贡献，"+name+"，总伤害 "+amount+"，每秒 "+value(dps)+"，占比 "+share);
        clickable(row,()->review.teamDetails(index));
        page.addView(row);
    }

    private ImageView portrait(int index,String name,int ink){
        ImageView image=new ImageView(host){
            final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
            final Path mask=new Path();
            @Override protected void onSizeChanged(int w,int h,int oldW,int oldH){
                super.onSizeChanged(w,h,oldW,oldH);
                float r=theme==2?dp(2):w*.5f,base=theme==1?0:r;
                mask.rewind();
                mask.addRoundRect(0,0,w,h,new float[]{r,r,r,r,base,base,base,base},Path.Direction.CW);
            }
            @Override protected void onDraw(Canvas canvas){
                int save=canvas.save();
                canvas.clipPath(mask);
                canvas.drawColor(PAPER);
                canvas.drawColor(0x23000000|(ink&0xffffff));
                if(getDrawable()!=null)super.onDraw(canvas);
                else if(!name.isEmpty()){
                    p.setColor(ink);p.setTextAlign(Paint.Align.CENTER);p.setTextSize(getHeight()*.46f);
                    canvas.drawText(name,0,name.offsetByCodePoints(0,1),getWidth()/2f,(getHeight()-p.ascent()-p.descent())/2,p);
                }
                canvas.restoreToCount(save);
            }
        };
        image.setScaleType(ImageView.ScaleType.FIT_CENTER);
        image.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        JSONObject actor=at(a(lab.snapshot,"team"),index);
        if(!actor.has("avatar")&&!actor.optString("id").isEmpty())Art.portrait(image,actor.optString("id"));
        return image;
    }

    /** Exact seconds use [start, end), with the simulation's final frame in the last interval. */
    static double[] bySecond(double seconds,JSONArray hits){
        if(!(seconds>0&&seconds<=600)||hits.length()==0)return new double[0];
        double[] bins=new double[(int)Math.ceil(seconds)];
        for(int i=0;i<hits.length();i++){
            JSONArray hit=row(hits,i);
            int frame=hit.optInt(0,-1);
            double damage=hit.optDouble(7);
            if(frame<0||frame>Math.ceil(seconds*60)||!Double.isFinite(damage))return new double[0];
            bins[Math.min(frame/60,bins.length-1)]+=damage;
        }
        return bins;
    }

    private void chart(LinearLayout page){
        LinearLayout header=heading(page,"逐秒伤害");
        double[] bins=bySecond(seconds,review.hits());
        if(bins.length==0){
            page.addView(note(review.hits().length()==0&&result.optJSONArray("hits")!=null?
                    "这次样本没有命中。":"缺少有效的时长或逐击记录，无法显示逐秒伤害。"));
            return;
        }
        int peak=0;
        for(int i=1;i<bins.length;i++)if(bins[i]>bins[peak])peak=i;
        String caption=(batch?"样本峰值 ":"峰值 ")+value(bins[peak]);
        flex(header,field(caption,14,HINT,false,true));
        View plot=new DamagePlot(bins,peak);
        plot.setContentDescription("逐秒伤害，"+caption+"，第 "+(peak+1)+" 秒。查看每秒伤害并定位逐帧");
        clickable(plot,()->new ResultTable(lab,"逐秒伤害 · 详情样本",bins.length,i->
                new Choice(""+i,i+"–"+num(Math.min(seconds,i+1))+" 秒  ·  "+value(bins[i]),"定位逐帧  F"+(i*60)),
                i->review.browser.jump(1,i*60)).show());
        int normal=dp(landscape()?138:narrow?154:176);
        page.addView(plot,size(-1,normal));
        // Keep the time axis above the fixed actions when there is room for a readable plot.
        // In shorter windows use the normal height and let the overview scroll.
        lab.scroll.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            int remaining=b-t-plot.getTop();
            int height=remaining<dp(124)?normal:Math.min(remaining,normal);
            if(plot.getLayoutParams().height!=height){
                plot.getLayoutParams().height=height;
                plot.post(plot::requestLayout);
            }
        });
    }

    private final class DamagePlot extends View {
        private final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path path=new Path();
        private final int peak;
        private final double[] bins;
        DamagePlot(double[] bins,int peak){
            super(ReviewOverview.this.host);
            this.bins=bins;this.peak=peak;
        }
        @Override protected void onDraw(Canvas canvas){
            float left=dp(7),width=getWidth()-left*2,top=dp(13),bottom=getHeight()-dp(32);
            if(width<=0||bottom<=top)return;
            p.setColor(BORDER);p.setStrokeWidth(dp(1));
            for(int i=0;i<3;i++){
                float y=top+(bottom-top)*i/2;
                canvas.drawLine(left,y,left+width,y,p);
            }
            float cell=width/bins.length,half=Math.min(dp(14),cell*.33f);
            double max=bins[peak];
            path.rewind();
            float high=bottom;
            for(int i=0;i<bins.length;i++){
                float x=left+cell*(i+.5f);
                float y=bottom-(max>0?(float)(Math.max(0,bins[i])/max)*(bottom-top):0);
                if(i==peak)high=y;
                if(theme==0){
                    if(i==0)path.moveTo(x,y);else path.lineTo(x,y);
                }else if(y<bottom){
                    p.setColor(PRIMARY);
                    if(i!=peak)p.setAlpha(157);
                    float radius=theme==1?Math.min(half,dp(1)):0;
                    canvas.drawRoundRect(x-half,y,x+half,bottom,radius,radius,p);
                }
            }
            if(theme==0){
                p.setStyle(Paint.Style.STROKE);p.setColor(PRIMARY);p.setStrokeWidth(dp(2));
                p.setStrokeJoin(Paint.Join.ROUND);canvas.drawPath(path,p);
                p.setStyle(Paint.Style.FILL);p.setColor(ACCENT);
                canvas.drawCircle(left+cell*(peak+.5f),high,dp(4),p);
            }
            p.setColor(HINT);
            p.setTextSize(Math.min(dp(17),TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP,13,getResources().getDisplayMetrics())));
            int ticks=Math.min(bins.length,width>=p.measureText("000s")*7?4:2);
            for(int i=0;i<=ticks;i++){
                int bin=Math.round(bins.length*i/(float)ticks);
                p.setTextAlign(i==0?Paint.Align.LEFT:i==ticks?Paint.Align.RIGHT:Paint.Align.CENTER);
                canvas.drawText((i==ticks?num(seconds):Integer.toString(bin))+"s",left+cell*bin,bottom+dp(23),p);
            }
        }
    }

    // Keep individual DPS and the existing source drill-down together, distinct from totals above.
    private void details(LinearLayout page){
        LinearLayout box=card(page);
        section(box,"队员贡献","伤害来源",review::sources);
        JSONArray energy=a(result,"energy");
        for(int i=0;i<teams.length();i++){
            int index=i;
            LinearLayout row=line();
            row.setMinimumHeight(dp(48));
            row.addView(review.tag(i));
            gap(row,6);
            double time=row(energy,i).optDouble(1);
            if(Double.isFinite(time))flex(row,field("上场 "+num(time)+" 秒",12,HINT,false,false));
            flex(row,field(value(teams.optDouble(i))+" / 秒",14,review.ink(i),true,true));
            row.addView(label(" ›",18,HINT,false));
            clickable(row,()->review.teamDetails(index));
            box.addView(row);
        }
    }
}
