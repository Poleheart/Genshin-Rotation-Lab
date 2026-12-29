package cn.rotationlab.mobile;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.view.View;

/** Small stroke icons on a 24 unit grid. Decorative icons inherit their parent button's label. */
final class Glyph extends View {
    static final int LIST=0, GROUP=1, AVATAR=2, CLOCK=3, UNDO=4, REDO=5, MORE=6,
            DOWN=7, CHECK=8, PLAY=9, PLUS=10, SETTINGS=11, LOOK=12, BOOK=13, LINK=14,
            GRID=15, STAR=16, EDIT=17, TARGET=18, STACK=19, PERSON=20, BACK=21, CODE=22;
    private final int shape;
    private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
    Glyph(Context context,int shape,int color){
        super(context);this.shape=shape;
        pen.setColor(color);
        pen.setStrokeWidth(1.7f);
        pen.setStrokeCap(Paint.Cap.ROUND);
        pen.setStrokeJoin(Paint.Join.ROUND);
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
    }
    void tint(int color){pen.setColor(color);invalidate();}
    private void line(Canvas c,float... v){
        for(int i=2;i<v.length;i+=2)c.drawLine(v[i-2],v[i-1],v[i],v[i+1],pen);
    }
    @Override protected void onDraw(Canvas c){
        float w=getWidth()-getPaddingLeft()-getPaddingRight(),h=getHeight()-getPaddingTop()-getPaddingBottom();
        float u=Math.min(w,h)/24f;
        if(u<=0)return;
        c.translate(getPaddingLeft()+(w-24*u)/2,getPaddingTop()+(h-24*u)/2);c.scale(u,u);
        pen.setStyle(Paint.Style.STROKE);
        switch(shape){
            case LIST:
                for(int n=5;n<=19;n+=7){
                    line(c,4,n,4.45f,n);line(c,9,n,21,n);
                }break;
            case GROUP:
                for(int n=4;n<=14;n+=10){
                    c.drawRoundRect(3,n,8,n+5,1,1,pen);
                    line(c,12,n,21,n);line(c,12,n+5,n==4?18:21,n+5);
                }break;
            case GRID:
            case AVATAR:
                for(int n=0;n<4;n++){
                    int x=7+10*(n%2),y=7+10*(n/2);
                    if(shape==AVATAR)c.drawCircle(x,y,3,pen);
                    else c.drawRoundRect(x-3,y-3,x+3,y+3,1,1,pen);
                }break;
            case CLOCK:c.drawCircle(12,12,9,pen);line(c,12,6,12,12,16,14);break;
            case REDO:
            case UNDO:
                if(shape==REDO)c.scale(-1,1,12,12);
                line(c,8,4,3,9,8,14);line(c,3,9,15,9);
                c.drawArc(9,9,21,21,-90,166,false,pen);break;
            case MORE:
                pen.setStyle(Paint.Style.FILL);
                for(int x=4;x<=20;x+=8)c.drawCircle(x,12,1.95f,pen);break;
            case CHECK:line(c,4,12,10,18,21,6);break;
            case DOWN:line(c,6,9,12,15,18,9);break;
            case PLUS:line(c,12,4,12,20);line(c,4,12,20,12);break;
            case PLAY:
                pen.setStyle(Paint.Style.FILL);
                Path p=new Path();p.moveTo(5,3);p.lineTo(20,12);p.lineTo(5,21);p.close();c.drawPath(p,pen);break;
            case SETTINGS:
                for(int n=5;n<=19;n+=7){
                    int x=n==12?8:16;
                    line(c,3,n,x-2,n);line(c,x+2,n,21,n);c.drawCircle(x,n,2,pen);
                }break;
            case LOOK:
                c.drawArc(3,3,21,21,80,270,false,pen);line(c,21,11,20,15,14,15,14,21);
                for(int n=0;n<3;n++)c.drawCircle(7+n*4,10-(n==1?3:0),.8f,pen);break;
            case BOOK:
                line(c,3,4,8,4,12,6,16,4,21,4,21,18,16,18,12,20,8,18,3,18,3,4);line(c,12,6,12,20);break;
            case LINK:
                line(c,7,12,16,7);line(c,7,13,16,18);
                c.drawCircle(5,12,2.6f,pen);c.drawCircle(18,6,2.6f,pen);c.drawCircle(18,19,2.6f,pen);break;
            case STAR:line(c,12,2,15,9,22,12,15,15,12,22,9,15,2,12,9,9,12,2);break;
            case EDIT:line(c,4,16,16,4,20,8,8,20,3,21,4,16,8,20);break;
            case TARGET:c.drawCircle(12,12,8,pen);c.drawCircle(12,12,3,pen);line(c,12,12,21,3);break;
            case STACK:
                line(c,2,8,12,3,22,8,12,13,2,8);line(c,2,12,12,17,22,12);line(c,2,16,12,21,22,16);break;
            case PERSON:
                c.drawCircle(12,7,4,pen);c.drawArc(4,14,20,26,180,180,false,pen);break;
            case BACK:line(c,10,5,3,12,10,19);line(c,4,12,21,12);break;
            case CODE:line(c,7,6,2,12,7,18);line(c,17,6,22,12,17,18);line(c,10,21,14,3);break;
        }
    }
}
