package cn.rotationlab.mobile;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.view.View;

/** Small single-stroke symbols paired with visible Chinese labels. */
final class NavigationIcon extends View {
    static final int SEARCH=5, FILES=6, IMPORT=7, EXPORT=8, PRACTICE=9;
    final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
    final int tab;
    NavigationIcon(Context context,int index,int color){
        super(context);
        tab=index;
        p.setColor(color);
        p.setStrokeWidth(1.8f);
        p.setStrokeCap(Paint.Cap.ROUND);
        p.setStrokeJoin(Paint.Join.ROUND);
        p.setStyle(Paint.Style.STROKE);
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
    }
    @Override protected void onDraw(Canvas c) {
        float scale=Math.min(getWidth(),getHeight())/24f;
        c.translate((getWidth()-24*scale)/2,(getHeight()-24*scale)/2);
        c.scale(scale,scale);
        switch(tab) {
            case 0:
                c.drawCircle(9,8,3.4f,p);
                c.drawArc(2,14,16,24,180,180,false,p);
                c.drawArc(12,5,19,12,-85,175,false,p);
                c.drawArc(12,14,22,24,-85,85,false,p);
                break;
            case 1:
                c.drawLine(3,5,21,5,p);c.drawLine(3,12,21,12,p);c.drawLine(3,19,21,19,p);
                p.setStyle(Paint.Style.FILL);
                c.drawRoundRect(4,2.5f,11,7.5f,1.5f,1.5f,p);
                c.drawRoundRect(10,9.5f,19,14.5f,1.5f,1.5f,p);
                c.drawRoundRect(6,16.5f,14,21.5f,1.5f,1.5f,p);
                p.setStyle(Paint.Style.STROKE);
                break;
            case 2:
                c.drawCircle(12,12,8,p);
                c.drawCircle(12,12,3,p);
                c.drawLine(12,1,12,6,p);c.drawLine(12,18,12,23,p);
                c.drawLine(1,12,6,12,p);c.drawLine(18,12,23,12,p);
                break;
            case 3:
                c.drawLine(4,3,4,20,p);c.drawLine(4,20,21,20,p);
                Path graph=new Path();graph.moveTo(7,15);graph.lineTo(11,10);graph.lineTo(15,13);graph.lineTo(21,5);
                c.drawPath(graph,p);break;
            case SEARCH:
                c.drawCircle(10,10,6.75f,p);c.drawLine(15,15,21,21,p);break;
            case FILES:
                Path folder=new Path();
                folder.moveTo(2,5);folder.lineTo(9,5);folder.lineTo(11,7);
                folder.lineTo(22,7);folder.lineTo(22,19);folder.lineTo(2,19);
                folder.close();c.drawPath(folder,p);c.drawLine(2,10,22,10,p);break;
            case IMPORT:
            case EXPORT:
                c.drawLine(3,16,3,20,p);c.drawLine(3,20,21,20,p);c.drawLine(21,20,21,16,p);
                c.drawLine(12,3,12,15,p);
                int tip=tab==IMPORT?15:3;
                c.drawLine(7,9,12,tip,p);c.drawLine(12,tip,17,9,p);break;
            case PRACTICE:
                c.drawCircle(12,12,9,p);
                Path triangle=new Path();triangle.moveTo(10,8);triangle.lineTo(16,12);
                triangle.lineTo(10,16);triangle.close();c.drawPath(triangle,p);break;
            default:
                for(int i=0;i<4;i++){
                    float x=3+11*(i%2),y=3+11*(i/2);
                    c.drawRoundRect(x,y,x+7,y+7,2,2,p);
                }
        }
    }
}
