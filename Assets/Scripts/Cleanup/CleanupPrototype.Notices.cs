using System;

namespace SpaceJunkCleaner
{
    /// <summary>오프라인 보상 알림(12-24). 나갈 때 예약하고 돌아오면 지운다. 권한은 첫 오프라인 보상을 받은 뒤에 묻는다.</summary>
    internal sealed partial class CleanupPrototype
    {
        // 권한 창 때문에 잠깐 멈춘 시간은 자리를 비운 것으로 치지 않는다.
        private const long NoticeDialogMs = 60_000;
        private OfflineFullNotice notice;
        private bool noticeDialog;

        private OfflineFullNotice Notice => notice ??= new OfflineFullNotice(new PlayerPrefsSettingsStore(), NoticeDevice.Current);

        private void NoteNoticePause(bool paused)
        {
            if (paused && run != null && !saveSlots.AccountDeletionBlocksPlay)
                Notice.Leave(DateTime.Now, run.Research.OfflineCapSeconds, CleanupSettings.Current.Notifications);
            else
                Notice.Return(DateTime.Now);
        }

        /// <summary>오프라인 보상을 받았다. 알림 권한을 물은 적이 없으면 한 번 묻는다.</summary>
        private void AskNoticeAfterReward()
        {
            if (CleanupSettings.Current.Notifications && NoticeDevice.Current.NeverAsked)
                AskNotice();
        }

        private void AskNotice()
        {
            noticeDialog = true;
            NoticeDevice.Current.Ask(() =>
            {
                if (this)
                    hud.RefreshNoticeSwitch();
            });
        }

        /// <summary>설정 창 알림 스위치. 권한이 없어 꺼져 보이면 권한을 묻거나 기기 알림 설정을 연다.</summary>
        private void ToggleNotice()
        {
            CleanupSettings settings = CleanupSettings.Current;
            if (settings.Notifications && NoticeDevice.Current.Allowed)
            {
                settings.SetNotifications(false);
                return;
            }
            settings.SetNotifications(true);
            if (NoticeDevice.Current.Allowed)
                return;
            if (NoticeDevice.Current.CanAsk)
                AskNotice();
            else
                NoticeDevice.Current.OpenSettings();
        }

        /// <summary>권한 창에서 돌아온 짧은 멈춤인가. 한 번 읽으면 지운다.</summary>
        private bool TakeNoticeDialog(long pausedMs)
        {
            bool dialog = noticeDialog && pausedMs < NoticeDialogMs;
            noticeDialog = false;
            return dialog;
        }

        /// <summary>개발 빌드 QA. 게임을 나가면 1분 뒤 알림을 띄운다.</summary>
        public void QaNotice() => Notice.TestSoon = CleanupQa.Enabled;
    }
}
