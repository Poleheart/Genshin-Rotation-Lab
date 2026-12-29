package cn.rotationlab.mobile;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.os.SystemClock;
import android.text.TextPaint;
import android.text.TextUtils;
import android.view.HapticFeedbackConstants;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Set;
import java.util.TreeSet;

import static cn.rotationlab.mobile.J.*;
import static cn.rotationlab.mobile.Ui.*;

/** A local drag within the rotation page. The original rows keep the touch stream.
 * All drop hints and other zones are previews until the last finger lifts. */
final class ActionDrag extends View implements View.OnAttachStateChangeListener {
    /** Positions count unselected rows preceding the insertion in the destination zone.
     * This makes both downward moves and non-contiguous selection unambiguous. */
    static final class Selection {
        final JSONArray source;
        final TreeSet<Integer> rows;
        final int[] counts=new int[3];
        final int home;
        final int initial;
        final boolean contiguous;
        boolean timed;
        Selection(JSONArray source,Set<Integer> indices) {
            this.source=source;
            rows=new TreeSet<>(indices);
            if(rows.isEmpty()||rows.first()<0||rows.last()>=source.length())
                throw new IllegalArgumentException("请重新选择要移动的动作。");
            home=Rotation.zone(at(source,rows.first()));
            contiguous=rows.last()-rows.first()+1==rows.size();
            int position=0,last=0;
            for(int i=0;i<source.length();i++){
                JSONObject s=at(source,i);
                int z=Rotation.zone(s);
                if(z<last||z>2)throw new IllegalArgumentException("动作需要按起手、循环、收尾排列。");
                last=z;
                if(rows.contains(i)){
                    if(s.optInt("at")>0||s.has("press")||s.has("release"))timed=true;
                }else{
                    if(z==home&&i<rows.first())position++;
                    counts[z]++;
                }
            }
            initial=position;
        }
        boolean same(int zone,int before) {
            return contiguous&&zone==home&&before==initial&&Rotation.zone(at(source,rows.last()))==home;
        }
        JSONObject rearrange(JSONObject plan,int zone,int before){
            if(a(plan,"steps")!=source||zone<0||zone>2||before<0||before>counts[zone])
                throw new IllegalArgumentException("插入位置已变化，请重新选择。");
            // A no-op must not create explicit IDs or consume a history entry.
            if(same(zone,before))return null;
            JSONObject copy=cloneObj(plan);
            Rotation.ensureIds(copy);
            JSONArray all=a(copy,"steps"),block=arr();
            for(int index:rows){
                JSONObject step=at(all,index);
                if(Rotation.zone(step)!=zone)put(step,"zone",zone);
                block.put(step);
            }
            for(int index:rows.descendingSet())all.remove(index);
            Rotation.insert(copy,Rotation.endOf(all,zone-1)+before,block);
            return copy;
        }
    }

    private static final class Item {
        final int index;
        final LinearLayout row;
        Item(int index,LinearLayout row){this.index=index;this.row=row;}
    }
    private static final class ListArea {
        final LinearLayout box;
        final List<Item> items=new ArrayList<>();
        int scrollY;
        ListArea(LinearLayout box){this.box=box;}
    }
    private final Rotation owner;
    private final LinearLayout root,nav;
    private final TextView selectionStatus,activeTab;
    private final boolean ordinary;
    private JSONObject bound;
    private final ScrollView scroll;
    private final int home,slop;
    private final ListArea[] areas=new ListArea[3];
    private final boolean originalSplit,originalWindowSplit;
    private final int[] origin=new int[2];
    private final RectF rect=new RectF();
    private final TextPaint ink=new TextPaint(Paint.ANTI_ALIAS_FLAG);
    private final Paint shape=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Typeface medium=Typeface.create("sans-serif-medium",Typeface.NORMAL);
    private final float density;
    private View held;
    private android.widget.ImageView dragIcon;
    private final android.graphics.Path circleMask=new android.graphics.Path();
    private int heldIndex, heldEnd;
    private boolean multiColumn,verticalMarker;
    private float markerX, markerTop, markerBottom;
    private final android.graphics.Rect bounds=new android.graphics.Rect();
    private Selection selection;
    private int pointer,initialY,visible,target,before,bar,hover,edge;
    private float startX,startY,x,y,markY;
    private long since,previous;
    private boolean lifted,travelled,restored;
    private String caption;
    private final Runnable hold=()->{if(held!=null&&!lifted)lift();};
    private final Runnable tick=this::edgeScroll;
    private int dp(int value){return owner.dp(value);}

    ActionDrag(Rotation owner,LinearLayout nav,LinearLayout box,TextView selectionStatus,TextView activeTab){
        super(owner.host);
        this.owner=owner;
        this.nav=nav;
        this.selectionStatus=selectionStatus;
        this.activeTab=activeTab;
        bound=owner.plan();
        ordinary=!owner.batch&&owner.insertion<0&&!bound.optBoolean("custom");
        root=owner.lab.stage;
        scroll=owner.lab.scroll;
        home=owner.zone;
        density=getResources().getDisplayMetrics().density;
        slop=ViewConfiguration.get(getContext()).getScaledTouchSlop();
        areas[home]=new ListArea(box);
        // A second finger on another row or on the dock must cancel this drag,
        // not activate that control. Restore the root's setting on page exit.
        originalSplit=root.isMotionEventSplittingEnabled();
        originalWindowSplit=owner.lab.root.isMotionEventSplittingEnabled();
        // In rail mode another finger may land outside the editor's own parent.
        if(owner.lab.root!=root)owner.lab.root.setMotionEventSplittingEnabled(false);
        root.setMotionEventSplittingEnabled(false);
        scroll.setMotionEventSplittingEnabled(false);
        owner.lab.content.setMotionEventSplittingEnabled(false);
        box.setMotionEventSplittingEnabled(false);
        scroll.addOnAttachStateChangeListener(this);
        setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
    }
    private void bounds(LinearLayout box,View item) {
        bounds.set(0,0,item.getWidth(),item.getHeight());
        box.offsetDescendantRectToMyCoords(item,bounds);
    }
    int firstVisible(){
        ListArea area=areas[home];
        for(int i=0;i<area.items.size();i++){
            bounds(area.box,area.items.get(i).row);
            if(bounds.bottom+area.box.getTop()>scroll.getScrollY()+dp(5))return i;
        }
        return -1;
    }
    void bindChip(int index,LinearLayout cell){
        multiColumn=true;
        areas[home].items.add(new Item(index,cell));
        cell.setMotionEventSplittingEnabled(false);
        cell.setOnTouchListener((target,event)->touch(target,index,index,true,event));
    }
    void groupGrip(LinearLayout row,int first,int end){
        row.setMotionEventSplittingEnabled(false);
        row.addView(new Grip(first,end),size(dp(48),dp(48)));
    }
    void bind(int index,LinearLayout row){
        areas[home].items.add(new Item(index,row));
        addGrip(index,row);
    }
    private void addGrip(int index,LinearLayout row){
        row.setMotionEventSplittingEnabled(false);
        row.addView(new Grip(index),size(dp(48),dp(48)));
    }
    private static String context(JSONObject plan){
        JSONObject other=obj();
        for(java.util.Iterator<String> keys=plan.keys();keys.hasNext();){
            String key=keys.next();
            if(!"steps".equals(key))put(other,key,plan.opt(key));
        }
        return other.toString();
    }
    // Keep the live dock, scroll and drag handles when only this zone's rows
    // changed. All commands still go through Lab.replace and its history/save path.
    boolean updateRows(JSONObject previous){
        if(multiColumn||!ordinary||!current()||held!=null||owner.batch||owner.insertion>=0||
                previous!=bound||!context(previous).equals(context(owner.plan())))return false;
        ListArea area=areas[home];
        JSONArray before=a(previous,"steps"),after=owner.steps();
        int start=Rotation.endOf(after,home-1),end=Rotation.endOf(after,home);
        int count=end-start;
        if(count<=0||area.items.isEmpty()||area.items.get(0).index!=start||
                area.items.size()!=Rotation.endOf(before,home)-start||
                before.length()-area.items.size()!=after.length()-count)return false;
        // Other sections can have the same combined length after a cross-zone move.
        for(int i=0;i<start;i++)if(Rotation.zone(at(before,i))!=Rotation.zone(at(after,i)))return false;
        for(int k=1;k<=after.length()-end;k++)
            if(Rotation.zone(at(before,before.length()-k))!=Rotation.zone(at(after,after.length()-k)))return false;

        while(area.items.size()>count){
            Item last=area.items.remove(area.items.size()-1);
            // The divider immediately before the removed row belongs to it.
            area.box.removeViews(area.box.indexOfChild(last.row)-1,2);
        }
        for(int n=0;n<count;n++){
            int i=start+n;
            JSONObject step=at(after,i);
            if(n>=area.items.size()){
                LinearLayout row=owner.stepView(i,step);
                owner.divider(area.box);
                bind(i,row);
                area.box.addView(row);
            }else if(!at(before,i).toString().equals(step.toString())){
                LinearLayout row=owner.stepView(i,step);
                addGrip(i,row);
                Item old=area.items.set(n,new Item(i,row));
                int at=area.box.indexOfChild(old.row);
                area.box.removeViewAt(at);
                area.box.addView(row,at);
            }
        }
        bound=owner.plan();
        String title=Lab.ZONES[home]+" "+count;
        if(!title.contentEquals(activeTab.getText()))activeTab.setText(title);
        return true;
    }
    boolean refreshSelection(){
        if(!current()||!owner.batch||held!=null)return false;
        if(selectionStatus!=null)selectionStatus.setText(owner.selectionText());
        for(Item item:areas[home].items){
            boolean active=owner.selected.contains(item.index);
            LinearLayout row=item.row;
            if(!active&&!row.isSelected())continue;
            if(row.isSelected()!=active)owner.markSelection(row,(TextView)row.getChildAt(0),active);
            ((Grip)row.getChildAt(row.getChildCount()-1)).describe();
        }
        return true;
    }
    Set<Integer> indices(int index){
        return owner.batch&&owner.selected.contains(index)?new TreeSet<>(owner.selected):Collections.singleton(index);
    }
    @Override public void onViewAttachedToWindow(View v){}
    @Override public void onViewDetachedFromWindow(View v){dispose();}
    void dispose(){
        if(restored)return;
        restored=true;
        abort();
        scroll.removeOnAttachStateChangeListener(this);
        root.setMotionEventSplittingEnabled(originalSplit);
        if(owner.lab.root!=root)owner.lab.root.setMotionEventSplittingEnabled(originalWindowSplit);
        if(owner.drag==this)owner.drag=null;
    }
    /** The handle is also a keyboard / screen-reader shortcut to the position form. */
    final class Grip extends View {
        final int index,last;
        Grip(int index){this(index,index);}
        Grip(int index,int last){
            super(owner.host);
            this.index=index;this.last=last;
            describe();
            owner.clickable(this,()->owner.move(block(index,last)));
        }
        void describe(){
            if(last>index){setContentDescription("拖动第 "+(index+1)+" 至 "+(last+1)+" 步，轻点选择整段位置");return;}
            int n=owner.batch&&owner.selected.contains(index)?owner.selected.size():1;
            setContentDescription("拖动第 "+(index+1)+" 步"+(n>1?"，与已选的 "+n+" 步一起移动":"")+"，轻点选择位置");
        }
        @Override protected void onDraw(Canvas c){
            float cx=getWidth()*.5f,cy=getHeight()*.5f;
            shape.setColor(isPressed()?MINT:BG);
            if(!owner.lab.themed()||isPressed())c.drawRoundRect(cx-dp(15),cy-dp(17),cx+dp(15),cy+dp(17),dp(9),dp(9),shape);
            dots(c,cx,cy,isPressed()?PRIMARY:HINT);
        }
        @Override public boolean onTouchEvent(MotionEvent event){return touch(this,index,last,false,event);}
        @Override public void onWindowFocusChanged(boolean focus){
            super.onWindowFocusChanged(focus);
            if(!focus&&held==this)abort();
        }
    }
    private void dots(Canvas c,float cx,float cy,int color){
        shape.setColor(color);
        for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j+=2)
            c.drawCircle(cx+j*3.7f*density,cy+i*7*density,1.7f*density,shape);
    }
    private boolean current(){
        return !restored&&owner.drag==this&&owner.lab.page==1&&owner.lab.scroll==scroll&&
                owner.zone==home&&scroll.getParent()==root;
    }
    private Set<Integer> block(int first,int last){
        if(first==last)return indices(first);
        TreeSet<Integer> range=new TreeSet<>();
        for(int i=first;i<=last;i++)range.add(i);
        return range;
    }
    private boolean touch(View handle,int first,int last,boolean chip,MotionEvent e){
        int action=e.getActionMasked();
        if(action==MotionEvent.ACTION_DOWN){
            if(held!=null||!current()||e.getPointerCount()!=1||scroll.getHeight()<=0){abort();return false;}
            held=handle;heldIndex=first;heldEnd=last;verticalMarker=false;
            pointer=e.getPointerId(0);
            root.getLocationOnScreen(origin);
            startX=x=e.getRawX()-origin[0];
            startY=y=e.getRawY()-origin[1];
            initialY=scroll.getScrollY();
            visible=target=home;
            hover=bar=before=-1;
            travelled=false;
            handle.setPressed(true);
            handle.invalidate();
            if(!chip)handle.getParent().requestDisallowInterceptTouchEvent(true);
            handle.postDelayed(hold,chip?285:190);
            return true;
        }
        if(held!=handle)return true;
        if(action==MotionEvent.ACTION_CANCEL||action==MotionEvent.ACTION_OUTSIDE||
                e.getPointerCount()!=1||pointer!=e.getPointerId(0)||!current()){
            abort();return true;
        }
        if(action!=MotionEvent.ACTION_MOVE&&action!=MotionEvent.ACTION_UP)return true;
        x=e.getRawX()-origin[0];
        y=e.getRawY()-origin[1];
        if(Math.hypot(x-startX,y-startY)>slop)travelled=true;
        if(!lifted&&travelled&&chip&&Math.abs(y-startY)>Math.abs(x-startX)){abort();return true;}
        if(!lifted&&travelled)lift();
        if(held==null)return true;
        if(lifted)locate();
        if(action==MotionEvent.ACTION_UP){
            boolean click=!lifted&&!travelled;
            Selection taken=selection;
            int dest=target,pos=before;
            boolean drop=lifted&&travelled&&pos>=0&&(!returned()||bar>=0)&&!taken.same(dest,pos);
            finish(!drop);
            if(click)handle.performClick();
            else if(drop)owner.run(()->owner.place(taken,dest,pos));
        }
        return true;
    }
    private boolean returned(){
        return visible==home&&Math.abs(y-startY)<=slop&&(!multiColumn||Math.abs(x-startX)<=slop)&&Math.abs(scroll.getScrollY()-initialY)<=slop;
    }
    private void lift(){
        if(!current()){abort();return;}
        if(held==null||held.getParent()==null){abort();return;}
        held.getParent().requestDisallowInterceptTouchEvent(true);
        try{selection=new Selection(owner.steps(),block(heldIndex,heldEnd));}
        catch(IllegalArgumentException e){abort();owner.toast(e.getMessage());return;}
        JSONObject step=at(selection.source,heldIndex);
        int person=step.optInt("who");
        caption=selection.rows.size()>1?"一起移动 "+selection.rows.size()+" 步":
                owner.name(person)+" · "+owner.lab.shortAction(step.optString("key"));
        if(owner.useBoard()&&scroll.getHeight()>=dp(185)){
            // Reuse the already visible portrait, even when lifting a single text chip in a group.
            int diameter=dp(60);
            dragIcon=owner.board.portrait(person,owner.lab.appearance.layout==Appearance.GRID?52:34,false);
            int spec=MeasureSpec.makeMeasureSpec(diameter,MeasureSpec.EXACTLY);
            dragIcon.measure(spec,spec);dragIcon.layout(0,0,diameter,diameter);
            circleMask.rewind();
            circleMask.addCircle(diameter*.5f,diameter*.5f,diameter*.5f,android.graphics.Path.Direction.CW);
        }
        lifted=true;
        for(Item item:areas[home].items)if(selection.rows.contains(item.index))item.row.setAlpha(.33f);
        held.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS);
        root.getOverlay().add(this);
        measure(MeasureSpec.makeMeasureSpec(root.getWidth(),MeasureSpec.EXACTLY),
                MeasureSpec.makeMeasureSpec(root.getHeight(),MeasureSpec.EXACTLY));
        layout(0,0,root.getWidth(),root.getHeight());
        locate();
    }
    boolean abort(){
        if(held==null)return false;
        finish(true);return true;
    }
    private void finish(boolean restore){
        View grip=held;
        held=null;dragIcon=null;
        grip.removeCallbacks(hold);
        grip.setPressed(false);
        grip.invalidate();
        if(grip.getParent()!=null)grip.getParent().requestDisallowInterceptTouchEvent(false);
        schedule(0);
        if(lifted){
            lifted=false;
            root.getOverlay().remove(this);
            for(Item item:areas[home].items)if(selection.rows.contains(item.index))item.row.setAlpha(1);
            if(restore)scroll.scrollTo(0,initialY);
        }
        for(int i=0;i<3;i++)if(i!=home)areas[i]=null;
        selection=null;
    }

    /** Keep the dropped block in view after the ordinary undoable page rebuild. */
    void reveal(int first,int count){
        scroll.post(()->{
            if(!current()||first<0||first>=areas[home].items.size())return;
            ListArea area=areas[home];
            bounds(area.box,area.items.get(first).row);
            int y=area.box.getTop()+bounds.top;
            int last=Math.min(first+count,area.items.size())-1;
            bounds(area.box,area.items.get(last).row);
            int end=area.box.getTop()+bounds.bottom;
            int h=scroll.getHeight(),top=scroll.getScrollY();
            if(y<top||end>top+h)scroll.scrollTo(0,Math.max(0,y-Math.max(dp(6),(h-end+y)/2)));
        });
    }
    // The source ScrollView stays attached throughout the gesture. Visiting a
    // different zone draws a temporary copy in the viewport without switching
    // pages, sending ACTION_CANCEL to the original handle, or changing the plan.
    private void visit(int zone,boolean fromBelow){
        visible=zone;
        if(areas[zone]!=null)return;
        LinearLayout box=owner.col();
        box.setBackgroundColor(PAPER);
        owner.pad(box,12,8);
        ListArea area=new ListArea(box);
        areas[zone]=area;
        JSONArray steps=selection.source;
        for(int i=0;i<steps.length();i++){
            JSONObject step=at(steps,i);
            if(Rotation.zone(step)!=zone)continue;
            if(!area.items.isEmpty())owner.divider(box);
            LinearLayout row=owner.stepView(i,step);
            area.items.add(new Item(i,row));
            box.addView(row);
        }
        box.measure(MeasureSpec.makeMeasureSpec(areas[home].box.getWidth(),MeasureSpec.EXACTLY),
                MeasureSpec.makeMeasureSpec(0,MeasureSpec.UNSPECIFIED));
        box.layout(0,0,box.getMeasuredWidth(),box.getMeasuredHeight());
        if(fromBelow)area.scrollY=Math.max(0,box.getHeight()-scroll.getHeight());
    }
    private int top(){
        if(visible==home)return scroll.getTop()+areas[home].box.getTop()-scroll.getScrollY();
        return scroll.getTop()-areas[visible].scrollY;
    }
    private void zoneRect(int z){
        int left=scroll.getLeft()+dp(8),right=scroll.getRight()-dp(8);
        int top=scroll.getBottom()+dp(3);
        float width=(right-left-dp(10))/3f;
        float x=left+(width+dp(5))*z;
        rect.set(x,top,x+width,Math.min(top+dp(62),getHeight()-root.getPaddingBottom()-dp(2)));
    }
    // Zone buttons in the original navigation row stay usable while visible.
    private void tabRect(int z){
        View child=nav.getChildAt(z*2);
        int top=nav.getTop();
        int left=nav.getLeft();
        rect.set(left+child.getLeft(),top+child.getTop(),left+child.getRight(),top+child.getBottom());
    }
    private int chip(){
        if(y>=scroll.getBottom()){
            for(int z=0;z<3;z++){
                zoneRect(z);
                if(rect.contains(x,y))return z;
            }
        }else if(visible==home&&nav.getParent()==root&&y>=nav.getTop()&&y<nav.getBottom()){
            for(int z=0;z<3;z++){
                tabRect(z);
                if(rect.contains(x,y))return z;
            }
        }
        return -1;
    }
    private boolean below;
    private void locate(){
        int previousBar=bar;
        before=-1;
        bar=chip();
        if(bar>=0){
            schedule(0);
            target=hover=bar;
            below=y>=scroll.getBottom();
            before=selection.counts[target];
            if(bar!=previousBar)held.performHapticFeedback(HapticFeedbackConstants.CLOCK_TICK);
        }else if(x>=scroll.getLeft()&&x<scroll.getRight()&&y>=scroll.getTop()&&y<scroll.getBottom()){
            if(hover>=0){
                visit(hover,below);
                hover=-1;
            }
            target=visible;
            insertion();
        }else{
            hover=-1;
            schedule(0);
        }
        invalidate();
    }
    private void insertion(){
        ListArea area=areas[visible];
        int top=top(),height=scroll.getHeight();
        int edgeSize=Math.min(dp(46),height/4);
        int local=(int)y-scroll.getTop();
        if(visible==home&&(y<top-dp(4)||y>top+area.box.getHeight()+dp(4))){
            before=-1;schedule(0);return;
        }
        verticalMarker=false;
        if(visible==home&&multiColumn&&!area.items.isEmpty()){
            tileSlot(area,top);
            schedule(!travelled?0:local<edgeSize?-1:local>height-edgeSize?1:0);
            return;
        }
        int slot=0;
        markY=top+area.box.getPaddingTop();
        for(Item item:area.items){
            View row=item.row;
            int rowTop=top+row.getTop();
            if(y<rowTop+row.getHeight()*.5f){markY=rowTop;break;}
            if(!selection.rows.contains(item.index))slot++;
            markY=top+row.getBottom();
        }
        before=slot;
        if(area.items.isEmpty())markY=scroll.getTop()+height*.5f;
        markY=Math.max(scroll.getTop()+dp(3),Math.min(scroll.getBottom()-dp(3),markY));
        schedule(!travelled?0:local<edgeSize?-1:local>height-edgeSize?1:0);
    }
    private void tileSlot(ListArea area,int top){
        // At a line wrap choose the nearest visual line before comparing the X coordinates.
        float px=x-scroll.getLeft()-area.box.getLeft(),py=y-top;
        float bestY=Float.MAX_VALUE,bestX=Float.MAX_VALUE;
        int ahead=0;
        for(Item item:area.items){
            bounds(area.box,item.row);
            float dy=Math.max(0,Math.max(bounds.top-py,py-bounds.bottom));
            float dx=Math.abs(px-bounds.exactCenterX());
            boolean leaving=selection.rows.contains(item.index);
            if(dy<bestY||dy==bestY&&dx<bestX){
                boolean right=py>bounds.bottom || py>=bounds.top&&px>=bounds.exactCenterX();
                before=ahead+(right&&!leaving?1:0);
                markerX=scroll.getLeft()+area.box.getLeft()+(right?bounds.right:bounds.left);
                markerTop=Math.max(scroll.getTop()+dp(3),top+bounds.top+dp(3));
                markerBottom=Math.min(scroll.getBottom()-dp(3),top+bounds.bottom-dp(3));
                markY=markerTop;
                bestY=dy;bestX=dx;
            }
            if(!leaving)ahead++;
        }
        verticalMarker=true;
    }
    private void schedule(int direction){
        if(edge==direction)return;
        scroll.removeCallbacks(tick);
        edge=direction;
        if(edge!=0){
            since=previous=SystemClock.uptimeMillis();
            scroll.postDelayed(tick,85);
        }
    }
    private void edgeScroll(){
        if(!lifted||edge==0)return;
        if(!current()){abort();return;}
        long now=SystemClock.uptimeMillis();
        long elapsed=Math.max(1,Math.min(36,now-previous));
        previous=now;
        float distance=edge<0?y-scroll.getTop():scroll.getBottom()-y;
        float edgeSize=Math.max(1,Math.min(dp(46),scroll.getHeight()/4));
        float pressure=Math.min(1,Math.max(0,1-distance/edgeSize));
        float speed=110+pressure*pressure*(620+Math.min(1200,Math.max(0,now-since-550)));
        int delta=Math.max(1,Math.round(speed*density*elapsed/1000f))*edge;
        ListArea area=areas[visible];
        int old=top();
        // Keep the first and last insertion slots inside the viewport. The
        // source's settings and unrelated controls cannot drift under a finger.
        if(visible==home){
            int pos=scroll.getScrollY();
            int low=Math.min(pos,area.box.getTop()),high=Math.max(pos,area.box.getBottom()-scroll.getHeight());
            scroll.scrollTo(0,clamp(pos+delta,low,high));
        }else{
            area.scrollY=clamp(area.scrollY+delta,0,Math.max(0,area.box.getHeight()-scroll.getHeight()));
        }
        if(top()==old){edge=0;return;}
        int direction=edge;
        insertion();
        invalidate();
        // A clock-based interval also prevents two animation callbacks in the
        // same frame from advancing by a forced pixel without elapsed time.
        if(edge==direction)scroll.postDelayed(tick,16);
    }

    private void text(Canvas c,String value,float cx,float cy,float width,int sp,int color,boolean bold){
        ink.setTypeface(bold?medium:Typeface.DEFAULT);
        ink.setTextSize(Math.min(getResources().getDisplayMetrics().scaledDensity,density*1.5f)*sp);
        ink.setTextAlign(Paint.Align.CENTER);
        ink.setColor(color);
        CharSequence shown=TextUtils.ellipsize(value,ink,Math.max(0,width),TextUtils.TruncateAt.END);
        c.drawText(shown.toString(),cx,cy-(ink.ascent()+ink.descent())*.5f,ink);
    }
    @Override protected void onDraw(Canvas c){
        if(!lifted||selection==null)return;
        int left=scroll.getLeft(),right=scroll.getRight(),width=right-left;
        float cx=(left+right)/2f;
        int top=scroll.getTop(),bottom=scroll.getBottom(),end=getHeight()-root.getPaddingBottom();
        if(visible!=home){
            c.save();
            c.clipRect(left,top,right,bottom);
            c.drawColor(BG);
            c.translate(left+areas[home].box.getLeft(),top());
            areas[visible].box.draw(c);
            c.restore();
            if(areas[visible].items.isEmpty())
                text(c,Lab.ZONES[visible]+"区为空 · 松手放入",cx,(top+bottom)/2f-dp(22),width-dp(20),14,HINT,true);
        }
        int headingEnd=nav.getParent()==root?nav.getTop():top;
        c.drawRect(left,root.getPaddingTop(),right,headingEnd,paint(DARK));
        c.drawRect(left,bottom,right,end,paint(PAPER));
        c.drawRect(left,bottom,right,bottom+dp(1),paint(BORDER));
        boolean unchanged=bar<0&&returned()||before>=0&&selection.same(target,before);
        String hint=before<0?"松开取消":unchanged?"位置不变":
                Lab.ZONES[target]+" · "+(bar>=0&&before>0?"放在区尾":"第 "+(before+1)+" 位");
        float headerY=(root.getPaddingTop()+headingEnd)*.5f;
        String status="移动 "+selection.rows.size()+" 步  →  "+hint;
        text(c,status,cx,headerY,width-dp(12),15,before<0?GOLD:PAPER,true);
        for(int z=0;z<3;z++){
            zoneRect(z);
            boolean over=bar==z;
            boolean focus=visible==z;
            c.drawRoundRect(rect,dp(12),dp(12),paint(over?PRIMARY:focus?MINT:BG));
            String label=Lab.ZONES[z]+" "+(selection.counts[z]+(z==home?selection.rows.size():0));
            if(over)label=Lab.ZONES[z]+" ✓";
            text(c,label,rect.centerX(),rect.centerY(),rect.width()-dp(4),14,over?PAPER:focus?PRIMARY:INK,true);
        }
        if(end-rect.bottom>=dp(26)){
            text(c,"拖到分区松手放末尾，滑回列表选位置",cx,rect.bottom+dp(14),width-dp(10),12,HINT,false);
        }
        if(end-rect.bottom>=dp(52)){
            text(c,selection.timed?"保留请求帧，走位与瞄准随动作移动":"拖到列表边缘滚动 · 移到标题栏取消",
                    cx,rect.bottom+dp(40),width-dp(10),12,HINT,false);
        }
        if(bar>=0&&!below){
            tabRect(bar);
            c.save();c.clipRect(left,top,right,bottom);
            c.drawRoundRect(rect,dp(12),dp(12),paint(PRIMARY));
            text(c,Lab.ZONES[bar]+" ✓",rect.centerX(),rect.centerY(),rect.width(),13,PAPER,true);
            c.restore();
        }
        if(before>=0&&bar<0&&verticalMarker){
            int color=unchanged?HINT:PRIMARY;
            c.drawRoundRect(markerX-dp(2),markerTop,markerX+dp(2),markerBottom,dp(2),dp(2),paint(color));
            c.drawCircle(markerX,markerTop,dp(4),paint(color));c.drawCircle(markerX,markerBottom,dp(4),paint(color));
        }else if(before>=0&&bar<0){
            int l=left+dp(16),r=right-dp(16);
            int color=unchanged?HINT:PRIMARY;
            c.drawRoundRect(l,markY-dp(2),r,markY+dp(2),dp(2),dp(2),paint(color));
            c.drawCircle(l,markY,dp(4),paint(color));
            c.drawCircle(r,markY,dp(4),paint(color));
        }
        // Keep the floating chip away from the finger and insertion rule.
        if(bottom-top>=dp(44)){
            boolean portrait=dragIcon!=null;
            float h=dp(portrait?68:38),w=Math.min(width-dp(16),dp(portrait?212:196));
            float px=Math.max(left+dp(8),Math.min(right-dp(8)-w,x-w+dp(20)));
            float py=y-h-dp(20);
            if(before>=0&&bar<0)py=Math.min(py,markY-h-dp(6));
            if(py<top+dp(3))py=Math.max(y+dp(18),bar<0&&before>=0?(verticalMarker?markerBottom:markY)+dp(6):0);
            py=Math.max(top+dp(3),Math.min(bottom-h-dp(3),py));
            c.drawRoundRect(px,py+dp(3),px+w,py+h+dp(3),dp(12),dp(12),paint(0x33000000));
            c.drawRoundRect(px,py,px+w,py+h,dp(12),dp(12),paint(before<0?WARNING:PRIMARY));
            if(portrait){
                c.save();
                c.translate(px+dp(4),py+(h-dragIcon.getHeight())*.5f);
                c.clipPath(circleMask);
                dragIcon.draw(c);
                c.restore();
                text(c,caption,px+(w+dp(60))*.5f,py+h*.5f,w-dp(78),14,PAPER,true);
            }else{
                dots(c,px+dp(17),py+h*.5f,PAPER);
                text(c,caption,px+(w+dp(22))*.5f,py+h*.5f,w-dp(40),13,PAPER,true);
            }
        }
    }
    private Paint paint(int color){shape.setColor(color);return shape;}
}
