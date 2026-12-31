package cn.rotationlab.mobile;

import android.app.Activity;
import android.content.Intent;
import android.content.res.Configuration;
import android.net.Uri;
import android.os.Bundle;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.widget.LinearLayout;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.function.Consumer;

import static cn.rotationlab.mobile.J.*;

/** All visible UI uses native Android controls. File grants last for one operation. */
public class MainActivity extends Activity {
    private static final int OPEN_DOCUMENT = 41, CREATE_DOCUMENT = 42;
    private Consumer<String> imported;
    Accounts.Incoming nextImport;
    // The framework holds this box for the new Activity's lifetime. Release the file on take.
    private static final class Continuation {
        Accounts.Incoming pending;
        Continuation(Accounts.Incoming pending){this.pending=pending;}
    }
    @Override public Object onRetainNonConfigurationInstance(){
        Accounts.Incoming pending=nextImport;
        nextImport=null;
        return pending==null?null:new Continuation(pending);
    }
    void restoreImport(){
        Object last=getLastNonConfigurationInstance();
        if(!(last instanceof Continuation))return;
        Continuation box=(Continuation)last;
        nextImport=box.pending;
        box.pending=null;
    }
    void resumeImport(){
        Accounts.Incoming pending=nextImport;
        nextImport=null;
        if(pending!=null)lab.run(()->new Accounts(lab).preview(pending));
    }
    interface DocumentWriter { void write(OutputStream out) throws IOException; }
    private DocumentWriter exportData;
    Lab lab;
    PrivateFiles files;
    final java.util.Set<Ui.Sheet> openSheets=new java.util.LinkedHashSet<>();
    private float textScale;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        Appearance.loadPalette(this);
        // Android releases the previous Activity's retained object before the asynchronous
        // engine and account files are ready. Take it now and consume it only in Lab.start().
        restoreImport();
        textScale=getResources().getConfiguration().fontScale;
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(Ui.BG);
        setContentView(root);
        // Allow for Android 15's edge-to-edge default, display cutouts and the IME.
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LAYOUT_STABLE |
                View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION |
                View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        root.setOnApplyWindowInsetsListener((v, insets) -> {
            int left=insets.getSystemWindowInsetLeft(), top=insets.getSystemWindowInsetTop();
            int right=insets.getSystemWindowInsetRight(), bottom=insets.getSystemWindowInsetBottom();
            if (android.os.Build.VERSION.SDK_INT>=28 && insets.getDisplayCutout()!=null) {
                left=Math.max(left,insets.getDisplayCutout().getSafeInsetLeft());
                right=Math.max(right,insets.getDisplayCutout().getSafeInsetRight());
                top=Math.max(top,insets.getDisplayCutout().getSafeInsetTop());
                bottom=Math.max(bottom,insets.getDisplayCutout().getSafeInsetBottom());
            }
            v.setPadding(left,top,right,bottom);
            return insets;
        });
        root.requestApplyInsets();
        files = new PrivateFiles(this, message -> { if (lab!=null) lab.alert("本机存档",message); });
        lab = new Lab(this,root);
        lab.open();
    }
    @Override public void onConfigurationChanged(Configuration config) {
        super.onConfigurationChanged(config);
        boolean resizeText=Float.compare(textScale,config.fontScale)!=0;
        textScale=config.fontScale;
        if (lab!=null) { lab.root.requestApplyInsets(); lab.render(true); }
        for(Ui.Sheet sheet:new java.util.ArrayList<>(openSheets))sheet.resize(resizeText);
    }
    @Override public void onBackPressed() {
        if (lab==null || !lab.back()) super.onBackPressed();
    }
    @Override protected void onPause() {
        if(lab!=null) lab.pause();
        super.onPause();
    }
    @Override protected void onDestroy() {
        if(lab!=null)lab.close();
        if(files!=null)files.close();
        super.onDestroy();
    }

    void openFile(Consumer<String> apply) {
        Intent choose=new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("*/*").addCategory(Intent.CATEGORY_OPENABLE);
        imported=apply;
        try { startActivityForResult(choose,OPEN_DOCUMENT); }
        catch(RuntimeException e){imported=null;lab.alert("无法选择文件","请启用系统文件选择器。");}
    }
    void export(String suggested,String text) {
        createFile(suggested,out->out.write(encodeUtf8(text)));
    }
    void exportDamaged(PrivateFiles.Store store,String name) {
        lab.confirm("导出待修复的"+name+"？","这是上次无法读取的原始文件，可能包含个人资料。请保存到自己的本机目录，勿直接当作备份合并。","选择位置",
                ()->createFile(name+"原件-待修复.json",store::copyDamaged));
    }
    private void createFile(String suggested,DocumentWriter writer) {
        String mime=suggested.endsWith(".json")?"application/json":suggested.endsWith(".csv")?"text/csv":suggested.endsWith(".xml")?"application/xml":"text/plain";
        Intent save=new Intent(Intent.ACTION_CREATE_DOCUMENT).setType(mime).addCategory(Intent.CATEGORY_OPENABLE)
                .putExtra(Intent.EXTRA_TITLE,suggested.replaceAll("[\\\\/:*?\"<>|\\p{Cntrl}]","_"));
        exportData=writer;
        try { startActivityForResult(save,CREATE_DOCUMENT); }
        catch(RuntimeException e){exportData=null;lab.alert("无法导出","请启用系统文件选择器。");}
    }
    void bundled(String path,Consumer<String> apply) {
        files.task(()->{
            try(InputStream stream=getAssets().open(path)){
                String raw=readUtf8(stream,PrivateFiles.LIMIT);
                runOnUiThread(()->lab.run(()->apply.accept(raw)));
            }catch(Exception e){runOnUiThread(()->lab.alert("无法读取随包资料",msg(e)));}
        });
    }
    @Override protected void onActivityResult(int request,int result,Intent data) {
        super.onActivityResult(request,result,data);
        if(request!=OPEN_DOCUMENT && request!=CREATE_DOCUMENT)return;
        final Consumer<String> receive=imported;
        final DocumentWriter write=exportData;
        imported=null;
        exportData=null;
        Uri uri = data==null ? null : data.getData();
        if(result!=RESULT_OK || uri==null)return;
        if(!"content".equals(uri.getScheme())) {lab.alert("文件不可用","请通过系统文件选择器操作。");return;}
        if(request==OPEN_DOCUMENT && receive!=null){
            files.task(()->{
                try(InputStream stream=getContentResolver().openInputStream(uri)){
                    String raw=readUtf8(stream,PrivateFiles.LIMIT);
                    runOnUiThread(()->lab.run(()->receive.accept(raw)));
                }catch(Exception e){runOnUiThread(()->lab.alert("导入失败",msg(e)));}
            });
        } else if (request==CREATE_DOCUMENT && write!=null) {
            files.task(()->{
                try {
                    try(OutputStream out=getContentResolver().openOutputStream(uri,"wt")){
                        if(out==null)throw new IOException("没有取得写入权限。");
                        write.write(out);
                    }
                    runOnUiThread(()->lab.toast("已导出"));
                }catch(Exception e){runOnUiThread(()->lab.alert("导出失败",msg(e)));}
            });
        } else lab.alert("操作已中断","应用曾在后台重新启动。原草稿仍在，请重新选择文件。");
    }
}
