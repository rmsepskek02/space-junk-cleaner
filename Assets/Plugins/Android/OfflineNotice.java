package com.spacejunkcleaner.notice;

import android.app.AlarmManager;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.job.JobInfo;
import android.app.job.JobScheduler;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;
import android.os.PersistableBundle;
import android.util.Log;
import java.util.Calendar;

/**
 * Schedules and posts the single "offline reward is full" notification.
 * JobScheduler keeps the schedule across reboots and needs no exact alarm permission.
 */
public final class OfflineNotice {
    static final String TAG = "OfflineNotice";
    private static final String CHANNEL = "offline_reward";
    private static final String PREFS = "offline_notice";
    private static final String SHOWN = "shown";
    private static final int ID = 7301;
    private static final long LATE_MS = 15 * 60 * 1000L;

    private OfflineNotice() {}

    public static void schedule(Context context, long atMs, String title, String text, int quietFrom, int quietTo, boolean test) {
        if (test) {
            alarm(context, atMs, title + " (alarm)", text);
            atMs += 5 * 60 * 1000L;
        }
        PersistableBundle extras = new PersistableBundle();
        extras.putString("title", title);
        extras.putString("text", text);
        extras.putInt("quietFrom", quietFrom);
        extras.putInt("quietTo", quietTo);
        extras.putInt("test", test ? 1 : 0);
        job(context, atMs, extras);
    }

    private static void job(Context context, long atMs, PersistableBundle extras) {
        long delay = Math.max(0L, atMs - System.currentTimeMillis());
        JobInfo info = new JobInfo.Builder(ID, new ComponentName(context, OfflineNoticeJob.class))
            .setMinimumLatency(delay)
            .setOverrideDeadline(delay + LATE_MS)
            .setPersisted(true)
            .setExtras(extras)
            .build();
        int result = context.getSystemService(JobScheduler.class).schedule(info);
        if (result != JobScheduler.RESULT_SUCCESS) Log.w(TAG, "Schedule failed");
    }

    // Comparison path for the development build.
    private static void alarm(Context context, long atMs, String title, String text) {
        context.getSystemService(AlarmManager.class)
            .setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, atMs, alarmIntent(context, title, text));
    }

    private static PendingIntent alarmIntent(Context context, String title, String text) {
        Intent intent = new Intent(context, OfflineNoticeReceiver.class).putExtra("title", title).putExtra("text", text);
        return PendingIntent.getBroadcast(context, ID, intent, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
    }

    /** Called when the job runs. A job released late at night is moved to the morning. */
    static void run(Context context, PersistableBundle extras) {
        boolean test = extras.getInt("test") == 1;
        Calendar now = Calendar.getInstance();
        int hour = now.get(Calendar.HOUR_OF_DAY);
        int from = extras.getInt("quietFrom"), to = extras.getInt("quietTo");
        if (!test && (hour >= from || hour < to)) {
            if (hour >= from) now.add(Calendar.DAY_OF_MONTH, 1);
            now.set(Calendar.HOUR_OF_DAY, to);
            now.set(Calendar.MINUTE, 0);
            now.set(Calendar.SECOND, 0);
            job(context, now.getTimeInMillis(), extras);
            return;
        }
        post(context, extras.getString("title"), extras.getString("text"));
        if (!test) prefs(context).edit().putLong(SHOWN, System.currentTimeMillis()).commit();
    }

    static void post(Context context, String title, String text) {
        NotificationManager manager = context.getSystemService(NotificationManager.class);
        Notification.Builder builder;
        if (Build.VERSION.SDK_INT >= 26) {
            NotificationChannel channel = new NotificationChannel(CHANNEL, "오프라인 보상", NotificationManager.IMPORTANCE_DEFAULT);
            channel.setDescription("오프라인 보상이 가득 차면 알려 줘요.");
            manager.createNotificationChannel(channel);
            builder = new Notification.Builder(context, CHANNEL);
        } else {
            builder = new Notification.Builder(context);
        }
        int icon = context.getResources().getIdentifier("notice_small", "drawable", context.getPackageName());
        Intent open = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        manager.notify(ID, builder
            .setSmallIcon(icon != 0 ? icon : context.getApplicationInfo().icon)
            .setContentTitle(title)
            .setContentText(text)
            .setAutoCancel(true)
            .setShowWhen(true)
            .setContentIntent(PendingIntent.getActivity(context, ID, open, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE))
            .build());
        Log.i(TAG, "Posted");
    }

    /** Removes the schedule and the shown notification. */
    public static void cancel(Context context) {
        context.getSystemService(JobScheduler.class).cancel(ID);
        context.getSystemService(AlarmManager.class).cancel(alarmIntent(context, "", ""));
        context.getSystemService(NotificationManager.class).cancel(ID);
    }

    /** Time the notification was last posted (epoch ms), or 0. */
    public static long lastShown(Context context) {
        return prefs(context).getLong(SHOWN, 0L);
    }

    private static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }
}
