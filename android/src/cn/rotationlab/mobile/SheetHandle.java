package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.view.HapticFeedbackConstants;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;

/** A sheet can be resized from its top edge or its title. Body gestures stay with their owner. */
final class SheetHandle extends View implements View.OnTouchListener {
    private final Ui.Sheet sheet;
    private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final int slop,threshold;
    private float startX,startY,progress;
    private int finger=-1;
    private boolean expandedAtDown,armed;

    SheetHandle(Ui ui,Ui.Sheet sheet){
        super(ui.host);
        this.sheet=sheet;
        slop=ViewConfiguration.get(getContext()).getScaledTouchSlop();
        threshold=Math.max(2*slop,ui.dp(32));
        // The standard full-screen button exposes the same operation to Switch Access and TalkBack.
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
        setOnTouchListener(this);
    }
    @Override protected void onDraw(Canvas c){
        float dp=getResources().getDisplayMetrics().density;
        float center=getWidth()/2f,half=dp*(18+progress*13),top=getHeight()/2f-dp*2,round=dp*2;
        paint.setColor(armed?Ui.PRIMARY:0xffb3c4c7);
        c.drawRoundRect(center-half,top,center+half,top+round*2,round,round,paint);
    }
    private void reset(){
        finger=-1;progress=0;armed=false;invalidate();
    }
    @Override protected void onDetachedFromWindow(){
        reset();super.onDetachedFromWindow();
    }
    @Override public boolean onTouch(View view,MotionEvent e){
        int action=e.getActionMasked();
        if(action==MotionEvent.ACTION_DOWN){
            reset();
            finger=e.getPointerId(0);
            startX=e.getRawX();startY=e.getRawY();
            expandedAtDown=sheet.expanded;
            return true;
        }
        if(finger<0)return true;
        float dx=Math.abs(e.getRawX()-startX);
        float dy=(e.getRawY()-startY)*(expandedAtDown?1:-1);
        if(action==MotionEvent.ACTION_CANCEL||e.getPointerCount()!=1||e.getPointerId(0)!=finger||
                sheet.expanded!=expandedAtDown||(dx>slop&&dx>Math.abs(dy))){
            reset();return true;
        }
        if(action==MotionEvent.ACTION_MOVE){
            progress=Math.max(0,Math.min(1,dy/threshold));
            boolean next=dy>=threshold;
            if(next&&!armed)performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK);
            armed=next;invalidate();
        }else if(action==MotionEvent.ACTION_UP){
            reset();
            // Pulling on an already lowered sheet must never close a pending edit.
            if(dy>=threshold&&sheet.dialog.isShowing())sheet.toggleFull();
        }
        return true;
    }
}
