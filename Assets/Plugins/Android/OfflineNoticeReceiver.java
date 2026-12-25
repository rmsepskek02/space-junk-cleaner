package com.spacejunkcleaner.notice;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

public final class OfflineNoticeReceiver extends BroadcastReceiver {
    @Override
    public void onReceive(Context context, Intent intent) {
        OfflineNotice.post(context, intent.getStringExtra("title"), intent.getStringExtra("text"));
    }
}
