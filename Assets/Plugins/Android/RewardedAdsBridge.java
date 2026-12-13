package com.spacejunkcleaner.rewardedads;

import android.app.Activity;
import com.google.android.gms.ads.AdError;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.FullScreenContentCallback;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.gms.ads.rewarded.RewardedAd;
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback;

public final class RewardedAdsBridge {
    private static final String TEST_UNIT = "ca-app-pub-3940256099942544/5224354917";
    private static final int LOADING = 0;
    private static final int SHOWING = 1;
    private static final int EARNED = 2;
    private static final int NOT_EARNED = -1;

    private static volatile Request active;
    private static boolean initialized;

    private RewardedAdsBridge() {}

    public static void start(Activity activity, int id) {
        Request request = new Request(id);
        active = request;
        activity.runOnUiThread(() -> {
            if (active != request) return;
            if (initialized) {
                load(activity, request);
            } else {
                MobileAds.initialize(activity.getApplicationContext(), status ->
                    activity.runOnUiThread(() -> {
                        initialized = true;
                        load(activity, request);
                    })
                );
            }
        });
    }

    public static int status(int id) {
        Request request = active;
        return request != null && request.id == id ? request.status : NOT_EARNED;
    }

    public static void cancel(int id) {
        Request request = active;
        if (request != null && request.id == id) active = null;
    }

    private static void load(Activity activity, Request request) {
        if (active != request) return;
        RewardedAd.load(activity, TEST_UNIT, new AdRequest.Builder().build(), new RewardedAdLoadCallback() {
            @Override public void onAdFailedToLoad(LoadAdError error) {
                request.status = NOT_EARNED;
            }

            @Override public void onAdLoaded(RewardedAd ad) {
                if (active != request || activity.isFinishing() || activity.isDestroyed()) {
                    request.status = NOT_EARNED;
                    return;
                }
                ad.setFullScreenContentCallback(new FullScreenContentCallback() {
                    @Override public void onAdFailedToShowFullScreenContent(AdError error) {
                        request.status = NOT_EARNED;
                    }

                    @Override public void onAdDismissedFullScreenContent() {
                        request.status = request.earned ? EARNED : NOT_EARNED;
                    }
                });
                request.status = SHOWING;
                ad.show(activity, reward -> request.earned = true);
            }
        });
    }

    private static final class Request {
        final int id;
        volatile int status = LOADING;
        boolean earned;

        Request(int id) {
            this.id = id;
        }
    }
}
