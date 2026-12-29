package cn.rotationlab.mobile;

import android.widget.LinearLayout;

import org.json.JSONObject;

import static cn.rotationlab.mobile.J.*;

/** Reported poses and effective areas are independent parts of a spatial record. */
final class FieldGeometry {
    private FieldGeometry(){}
    private static void direction(Ui ui,LinearLayout box,JSONObject point,String title){
        double x=point.optDouble("dx",0),y=point.optDouble("dy",0);
        if(x!=0||y!=0)ui.pair(box,title,num(Math.toDegrees(Math.atan2(x,y)))+"°");
    }
    static void pose(Ui ui,LinearLayout box,JSONObject pose){
        if(pose.optDouble("r",0)>0)ui.pair(box,"自身半径",num(pose.optDouble("r"))+" 米");
        direction(ui,box,pose,"朝向");
    }
    static void area(Ui ui,LinearLayout box,JSONObject shape,double defaultInner){
        if(shape==null||shape.length()==0)return;
        String kind=shape.optString("kind");
        double inner=shape.optDouble("inner",defaultInner);
        String type;
        switch(kind){
            case "circle":type=inner>0?"圆环":"圆形";break;
            case "fan":type="扇形";break;
            case "box":type="矩形";break;
            case "target":type="指定目标";break;
            case "none":type="无空间范围";break;
            default:type="其他形状";
        }
        ui.divider(box);
        ui.pair(box,"判定范围",type);
        if("target".equals(kind)&&shape.has("key"))ui.pair(box,"目标编号",shape.optString("key"));
        if("box".equals(kind)){
            // info.Rectangle.Pos() is the midpoint of the starting edge.
            ui.pair(box,"起始边中点",FrameBrowser.positionOf(shape));
            if(shape.has("width"))ui.pair(box,"宽度",num(shape.optDouble("width"))+" 米");
            if(shape.has("length"))ui.pair(box,"长度",num(shape.optDouble("length"))+" 米");
        }else if("circle".equals(kind)||"fan".equals(kind)){
            ui.pair(box,"判定中心",FrameBrowser.positionOf(shape));
            if(shape.has("r"))ui.pair(box,inner>0?"外圈半径":"范围半径",num(shape.optDouble("r"))+" 米");
            if(inner>0)ui.pair(box,"内圈半径",num(inner)+" 米");
            if(shape.has("angle"))ui.pair(box,"夹角",num(shape.optDouble("angle"))+"°");
        }
        direction(ui,box,shape,"判定方向");
        box.addView(ui.soft("查看范围原始数据",()->ui.details("范围原始数据",pretty(shape))));
    }
}
