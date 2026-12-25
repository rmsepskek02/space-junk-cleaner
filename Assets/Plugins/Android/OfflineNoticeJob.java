package com.spacejunkcleaner.notice;

import android.app.job.JobParameters;
import android.app.job.JobService;
import android.util.Log;

public final class OfflineNoticeJob extends JobService {
    @Override
    public boolean onStartJob(JobParameters params) {
        try {
            OfflineNotice.run(this, params.getExtras());
        } catch (RuntimeException error) {
            Log.w(OfflineNotice.TAG, "Notice failed", error);
        }
        return false;
    }

    @Override
    public boolean onStopJob(JobParameters params) {
        return false;
    }
}
