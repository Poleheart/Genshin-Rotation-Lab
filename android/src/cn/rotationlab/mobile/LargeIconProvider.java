package cn.rotationlab.mobile;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.appwidget.AppWidgetProviderInfo;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.widget.RemoteViews;

/** Optional, user-placed launcher tile. No plan data, periodic work or background simulation. */
public final class LargeIconProvider extends AppWidgetProvider {
    static Intent launch(Context context){
        return Intent.makeMainActivity(new ComponentName(context,MainActivity.class))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED);
    }
    @Override public void onUpdate(Context context,AppWidgetManager manager,int[] ids){
        ComponentName self=new ComponentName(context,LargeIconProvider.class);
        PendingIntent launch=PendingIntent.getActivity(context,0,launch(context),PendingIntent.FLAG_IMMUTABLE);
        for(int id:ids){
            AppWidgetProviderInfo info=manager.getAppWidgetInfo(id);
            if(info==null||!self.equals(info.provider))continue;
            RemoteViews views=new RemoteViews(context.getPackageName(),info.initialLayout);
            views.setOnClickPendingIntent(android.R.id.icon,launch);
            manager.updateAppWidget(id,views);
        }
    }
}
