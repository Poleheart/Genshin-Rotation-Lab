package cn.rotationlab.mobile;

import android.content.res.AssetManager;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.drawable.BitmapDrawable;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.LayerDrawable;
import android.os.Handler;
import android.os.Looper;
import android.util.LruCache;
import android.view.View;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.lang.ref.WeakReference;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.Map;
import java.util.WeakHashMap;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/** Reference images are read from the installed package only. All names come
 * from the checked index, never directly from an imported plan. */
final class Art {
    private Art() {}
    private static final int maxBytes=(int)Math.min(16L<<20,Runtime.getRuntime().maxMemory()/10);
    private static final LruCache<String,Bitmap> images=new LruCache<String,Bitmap>(maxBytes) {
        @Override protected int sizeOf(String key,Bitmap image){return image.getAllocationByteCount();}
    };
    private static final ExecutorService pool=Executors.newFixedThreadPool(2,run->{
        Thread worker=new Thread(run,"Offline icons");worker.setDaemon(true);return worker;
    });
    private static final Handler ui=new Handler(Looper.getMainLooper());
    // Main-thread only. Rebinding invalidates the previous delivery before an
    // asynchronous read finishes. Pending work cannot retain a closed screen.
    private static final Map<View,Delivery> owners=new WeakHashMap<>();
    private static final Map<String,ArrayList<Delivery>> pending=new HashMap<>();
    private static volatile Map<String,String> index;

    private static synchronized Map<String,String> index(AssetManager assets){
        if(index!=null)return index;
        HashMap<String,String> result=new HashMap<>();
        try(BufferedReader reader=new BufferedReader(new InputStreamReader(
                assets.open("art/catalog.tsv"),StandardCharsets.UTF_8))){
            for(String line;(line=reader.readLine())!=null;){
                int first=line.indexOf('\t'),last=line.lastIndexOf('\t');
                if(first>0&&last>first)result.put(line.substring(0,first),line.substring(first+1,last));
            }
        }catch(IOException ignored){result.clear();}
        index=Collections.unmodifiableMap(result);
        return index;
    }

    private static Bitmap load(AssetManager assets,String key,int pixels){
        String name=index(assets).get(key);
        if(name==null)return null;
        String path="art/"+name+".png";
        BitmapFactory.Options options=new BitmapFactory.Options();
        options.inScaled=false;options.inJustDecodeBounds=true;
        try(InputStream in=assets.open(path)){
            BitmapFactory.decodeStream(in,null,options);
        }catch(IOException e){return null;}
        options.inSampleSize=1;
        while(Math.min(options.outHeight,options.outWidth)/options.inSampleSize>=2*pixels)
            options.inSampleSize*=2;
        options.inJustDecodeBounds=false;
        try(InputStream in=assets.open(path)){
            return BitmapFactory.decodeStream(in,null,options);
        }catch(IOException e){return null;}
    }

    private static final class Delivery extends WeakReference<View>{
        final int size,star;
        final boolean tile,above;
        Delivery(View view,int size,boolean tile,boolean above,int star){
            super(view);this.size=size;this.tile=tile;this.above=above;this.star=star;
        }
        void paint(Bitmap bitmap){
            View view=get();
            if(view==null||owners.get(view)!=this)return;
            if(view instanceof ImageView){
                ImageView image=(ImageView)view;
                // setImageBitmap(null) can leave a non-null BitmapDrawable over the fallback.
                if(bitmap==null){image.setImageDrawable(null);image.invalidate();}
                else {
                    BitmapDrawable icon=new BitmapDrawable(image.getResources(),bitmap);
                    icon.setFilterBitmap(true);
                    image.setImageDrawable(icon);
                }
                return;
            }
            TextView text=(TextView)view;
            if(bitmap==null){
                Drawable space=null;
                if(above){
                    space=new android.graphics.drawable.ColorDrawable(android.graphics.Color.TRANSPARENT);
                    space.setBounds(0,0,size,size);
                }
                text.setCompoundDrawablesRelative(null,space,null,null);
                return;
            }
            Drawable icon=new BitmapDrawable(view.getResources(),bitmap);
            if(tile||star>=0){
                GradientDrawable base;
                if(star>=0)base=GearRank.background(star,size*.21f);
                else{
                    base=new GradientDrawable();
                    base.setColor(Ui.DARK);base.setCornerRadius(size*.27f);
                }
                LayerDrawable layers=new LayerDrawable(new Drawable[]{base,icon});
                int inset=Math.max(1,size/(star>=0?24:12));
                layers.setLayerInset(1,inset,inset,inset,inset);
                icon=layers;
            }
            icon.setBounds(0,0,size,size);
            if(above)text.setCompoundDrawablesRelative(null,icon,null,null);
            else text.setCompoundDrawablesRelative(icon,null,null,null);
        }
    }

    private static void request(View view,String key,int size,boolean tile){
        request(view,key,size,tile,false);
    }
    private static void request(View view,String key,int size,boolean tile,boolean above){
        request(view,key,size,tile,above,-1);
    }
    private static void request(View view,String key,int size,boolean tile,boolean above,int star){
        // Cache only the transparent bitmap. Each view owns the rarity of its actual item.
        Delivery target=new Delivery(view,size,tile,above,star);
        owners.put(view,target);
        if(key==null||key.isEmpty()){target.paint(null);return;}
        int pixels=size<=64?64:size<=128?128:256;
        String id=key+"@"+pixels;
        Bitmap ready=images.get(id);
        target.paint(ready);
        if(ready!=null || index!=null&&!index.containsKey(key))return;
        ArrayList<Delivery> list=pending.get(id);
        if(list!=null){list.add(target);return;}
        list=new ArrayList<>();list.add(target);pending.put(id,list);
        AssetManager assets=view.getContext().getApplicationContext().getAssets();
        pool.execute(()->{
            Bitmap bitmap=load(assets,key,pixels);
            if(bitmap!=null)images.put(id,bitmap);
            ui.post(()->{
                ArrayList<Delivery> results=pending.remove(id);
                if(results!=null)for(Delivery delivery:results)delivery.paint(bitmap);
            });
        });
    }
    static void actionIcon(ImageView image,String key,int pixels){request(image,key,pixels,false);}
    static void portrait(ImageView image,String actorId){portrait(image,actorId,256);}
    static void portrait(ImageView image,String actorId,int pixels){request(image,"p/"+actorId,pixels,false);}
    static void element(ImageView image,String element){request(image,"e/"+element,64,false);}
    static String skill(JSONObject actor,String action){
        if(actor==null||actor.has("avatar"))return "";
        String kind;
        switch(action){
            case "skill":case "hold":kind="skill";break;
            case "burst":kind="burst";break;
            case "attack":case "charge":case "aim":case "plunge":case "high_plunge":case "low_plunge":kind="attack";break;
            default:return "";
        }
        return "t/"+actor.optString("id")+"/"+kind;
    }
    static String gear(JSONObject item){
        if(item==null)return "";
        String key=item.optString("key");
        switch(item.optString("kind")){
            case "characters":return "p/"+key;
            case "weapons":return "w/"+key;
            case "artifacts":return "r/"+key+"/"+item.optInt("slot",-1);
            default:return "";
        }
    }
    static void beside(Ui ui,TextView text,String key,int dp,boolean tile){
        beside(ui,text,key,dp,tile,0);
    }
    static void beside(Ui ui,TextView text,String key,int dp,boolean tile,int star){
        text.setCompoundDrawablePadding(ui.dp(4));
        boolean equipment=key!=null&&(key.startsWith("w/")||key.startsWith("r/"));
        request(text,key,ui.dp(dp),tile,false,equipment?star:-1);
    }
    static void compact(Ui ui,TextView text,String key,int size,boolean tile){
        // Equal-width dock cells keep their whole width for the label. Reserve a
        // centred slot before asynchronous delivery so the buttons don't jump.
        // The dock reuses these buttons across actors. Rebind even a missing
        // skill so a late icon from the previous actor cannot paint over it.
        text.setCompoundDrawablePadding(ui.dp(1));
        request(text,key,ui.dp(size),tile,true);
    }
    static String fallback(String key){
        if(key.startsWith("t/"))return "技";
        if(key.startsWith("w/"))return "武";
        if(key.startsWith("p/"))return "人";
        if(key.startsWith("r/")&&key.length()>3&&key.charAt(key.length()-2)=='/'){
            int slot=key.charAt(key.length()-1)-'0';
            if(slot>=0&&slot<5)return "花羽沙杯冠".substring(slot,slot+1);
        }
        return "圣";
    }
    static LinearLayout prepend(Ui ui,LinearLayout row,String key,int dp){
        return prepend(ui,row,key,dp,0);
    }
    static LinearLayout prepend(Ui ui,LinearLayout row,String key,int dp,int star){
        if(key==null||key.isEmpty())return row;
        boolean skill=key.startsWith("t/");
        CharacterCard.LetterImage icon=new CharacterCard.LetterImage(ui,false);
        icon.letter(fallback(key));
        icon.setScaleType(ImageView.ScaleType.FIT_CENTER);
        icon.setBackground(skill?ui.bg(Ui.DARK,10,0):GearRank.background(star,ui.dp(9)));
        icon.setClipToOutline(true);
        icon.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        if(skill)ui.pad(icon,3,3);
        LinearLayout.LayoutParams slot=Ui.size(ui.dp(dp),ui.dp(dp));
        slot.setMarginEnd(ui.dp(9));
        row.addView(icon,0,slot);
        request(icon,key,ui.dp(dp),false);
        return row;
    }
}
