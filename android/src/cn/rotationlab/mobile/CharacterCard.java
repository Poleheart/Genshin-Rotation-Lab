package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import static android.view.ViewGroup.LayoutParams.MATCH_PARENT;
import static android.view.ViewGroup.LayoutParams.WRAP_CONTENT;

/** A square portrait and its level strip. Team, inventory and catalog use the same treatment. */
final class CharacterCard extends LinearLayout {
    private static final int PARCHMENT=0xffeee7d9;
    private static final int[] GREY={0xff4c6478,0xff7d97a6,0xff93afb6};
    private static final int[] RED={0xff944448,0xffcc595e,0xffee7773};
    final LetterImage portrait,element;
    final TextView level,cons,source;
    final FrameLayout square;

    CharacterCard(Ui ui){
        super(ui.host);
        setOrientation(VERTICAL);
        setBackground(ui.bg(PARCHMENT,5,0));
        setClipToOutline(true);
        setElevation(ui.dp(2));
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
        square=new FrameLayout(ui.host){
            final Path silhouette=new Path();
            @Override protected void onMeasure(int width,int height){
                super.onMeasure(width,MeasureSpec.makeMeasureSpec(MeasureSpec.getSize(width),MeasureSpec.EXACTLY));
            }
            @Override protected void onSizeChanged(int w,int h,int oldW,int oldH){
                super.onSizeChanged(w,h,oldW,oldH);
                float corner=w*.22f;
                silhouette.rewind();
                silhouette.addRoundRect(0,0,w,h,new float[]{0,0,0,0,corner,corner,0,0},Path.Direction.CW);
            }
            @Override public void draw(Canvas canvas){
                int save=canvas.save();
                canvas.clipPath(silhouette);
                super.draw(canvas);
                canvas.restoreToCount(save);
            }
        };
        addView(square,Ui.size(MATCH_PARENT,WRAP_CONTENT));
        portrait=new LetterImage(ui,false);
        square.addView(portrait,new FrameLayout.LayoutParams(MATCH_PARENT,MATCH_PARENT));
        element=new LetterImage(ui,true);
        FrameLayout.LayoutParams icon=new FrameLayout.LayoutParams(ui.dp(21),ui.dp(21),Gravity.TOP|Gravity.START);
        icon.setMargins(ui.dp(3),ui.dp(3),0,0);
        square.addView(element,icon);
        cons=ui.label("",13,Ui.PAPER,true);
        cons.setGravity(Gravity.CENTER);
        cons.setIncludeFontPadding(false);
        cons.setMinWidth(ui.dp(18));cons.setMinHeight(ui.dp(20));
        GradientDrawable dark=ui.bg(0xbc271c16,0,0);
        float radius=ui.dp(5);
        dark.setCornerRadii(new float[]{0,0,0,0,0,0,radius,radius});
        cons.setBackground(dark);
        square.addView(cons,new FrameLayout.LayoutParams(WRAP_CONTENT,WRAP_CONTENT,Gravity.TOP|Gravity.END));
        source=ui.label("",10,Ui.PAPER,true);
        source.setIncludeFontPadding(false);
        ui.pad(source,4,2);
        square.addView(source,new FrameLayout.LayoutParams(WRAP_CONTENT,WRAP_CONTENT,Gravity.BOTTOM|Gravity.START));
        level=ui.label("",13,0xff3d4456,true);
        level.setGravity(Gravity.CENTER);
        level.setMinHeight(ui.dp(21));
        level.setIncludeFontPadding(false);
        ui.pad(level,0,2);
        addView(level,Ui.size(MATCH_PARENT,WRAP_CONTENT));
    }

    void bind(Ui ui,CharacterGrid.Entry row,boolean showSource){
        square.setBackground("aloy".equals(row.id)||row.star<4?
                new GradientDrawable(GradientDrawable.Orientation.TL_BR,"aloy".equals(row.id)?RED:GREY):
                GearRank.background(row.star,0));
        String tag=showSource?row.tag():"";
        source.setText(tag);
        source.setVisibility(tag.isEmpty()?View.GONE:View.VISIBLE);
        source.setBackground(ui.bg(row.current()?0xe0006459:0xd3373847,4,0));
        level.setText(row.grade());
        cons.setText(row.cons<0?"":Integer.toString(row.cons));
        cons.setVisibility(row.cons<0?View.GONE:View.VISIBLE);
        portrait.letter(row.name);
        element.letter(row.elementName);
        Art.portrait(portrait,row.id);
        Art.element(element,row.element);
    }

    /** Only draw fallback glyphs while the loader has no drawable, never behind transparent art. */
    static final class LetterImage extends ImageView {
        private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        private final boolean emblem;
        private String glyph="";
        LetterImage(Ui ui,boolean emblem){
            super(ui.host);this.emblem=emblem;
            setScaleType(emblem?ScaleType.FIT_CENTER:ScaleType.CENTER_CROP);
            paint.setTextAlign(Paint.Align.CENTER);
            paint.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
        }
        void letter(String text){
            glyph=text.isEmpty()?"":text.substring(0,text.offsetByCodePoints(0,1));
            setImageDrawable(null);
            invalidate();
        }
        @Override protected void onDraw(Canvas canvas){
            if(getDrawable()!=null){super.onDraw(canvas);return;}
            if(glyph.isEmpty())return;
            float size=Math.min(getWidth(),getHeight()),x=getWidth()/2f,y=getHeight()/2f;
            if(emblem){paint.setColor(0xbb26384a);canvas.drawCircle(x,y,size/2,paint);}
            paint.setTextSize(size*(emblem?.62f:.43f));
            paint.setColor(0xfffdf9ee);
            canvas.drawText(glyph,x,y-(paint.ascent()+paint.descent())/2,paint);
        }
    }
}
