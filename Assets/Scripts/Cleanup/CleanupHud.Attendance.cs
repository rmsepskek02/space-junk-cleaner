using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>임무 창의 출석 탭(12-26). 1~4일을 윗줄, 5~7일을 아랫줄(7일은 두 칸)에 놓고 오늘 칸이나 아래 버튼을 눌러 받는다.</summary>
    internal sealed partial class CleanupHud
    {
        private const float AttendanceCardHeight = 112f;

        private RectTransform attendanceList;
        private TextMeshProUGUI attendanceTitle;
        private TextMeshProUGUI attendanceReset;
        private Button attendanceClaim;
        private TextMeshProUGUI attendanceClaimLabel;
        private readonly (Button Button, TextMeshProUGUI Label)[] attendanceCards =
            new (Button, TextMeshProUGUI)[CleanupDaily.AttendanceRewards.Length];

        /// <summary>오늘 출석 보상 받기.</summary>
        public event System.Action AttendanceClaimed;

        private void BuildAttendancePage(RectTransform viewport)
        {
            RectTransform list = MakeRect("Attendance list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            attendanceList = list;

            attendanceTitle = AddLabel(list, "", 18, Color.white, TextAlignmentOptions.Left, 1f, -34f, -8f, bold: true);
            attendanceTitle.rectTransform.offsetMin = new Vector2(20f, -34f);
            attendanceReset = AddLabel(list, "", 13, Muted, TextAlignmentOptions.Right, 1f, -32f, -10f);
            attendanceReset.rectTransform.offsetMax = new Vector2(-20f, -10f);

            for (int i = 0; i < attendanceCards.Length; i++)
            {
                bool lower = i >= 4;
                int column = lower ? i - 4 : i;
                int span = i == attendanceCards.Length - 1 ? 2 : 1;
                float top = -44f - (lower ? AttendanceCardHeight + 6f : 0f);
                (Button button, _) = AddButton(list, "Attendance day " + (i + 1), Rail, ClaimAttendanceButton);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(column / 4f, 1f);
                rect.anchorMax = new Vector2((column + span) / 4f, 1f);
                rect.offsetMin = new Vector2(column == 0 ? 16f : 3f, top - AttendanceCardHeight);
                rect.offsetMax = new Vector2(column + span == 4 ? -16f : -3f, top);
                TextMeshProUGUI label = AddLabel(rect, "", 16, Muted, TextAlignmentOptions.Center, 0.5f, -50f, 50f, bold: true);
                label.rectTransform.offsetMin = new Vector2(4f, -50f);
                label.rectTransform.offsetMax = new Vector2(-4f, 50f);
                label.lineSpacing = 12f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 10;
                label.fontSizeMax = 16;
                attendanceCards[i] = (button, label);
            }

            float bottom = -44f - 2f * AttendanceCardHeight - 6f;
            (attendanceClaim, _) = AddButton(list, "Claim attendance", Mint, ClaimAttendanceButton);
            StretchRow((RectTransform)attendanceClaim.transform, 1f, bottom - 66f, bottom - 14f, 16f);
            attendanceClaimLabel = AddLabel(attendanceClaim.transform, "", 18, Ink, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            TextMeshProUGUI note = AddLabel(list, "하루 한 번, 매일 오전 9시에 새 보상이 열려요.\n하루 빠져도 다음 칸부터 이어서 받아요.",
                13, Muted, TextAlignmentOptions.Center, 1f, bottom - 122f, bottom - 78f);
            note.textWrappingMode = TextWrappingModes.Normal;
            list.sizeDelta = new Vector2(0f, -bottom + 130f);
            list.gameObject.SetActive(false);
        }

        private void ClaimAttendanceButton()
        {
            CleanupRun run = lastRun;
            if (run == null || !run.Daily.AttendanceReady)
                return;
            // 받은 뒤에는 화면이 다시 그려지므로 자리와 글을 먼저 정한다.
            int slot = run.Daily.AttendanceClaimed;
            string text = "+" + CleanupDaily.Text(run, CleanupDaily.AttendanceRewards[slot]).Replace("\n", "  +");
            AttendanceClaimed?.Invoke();
            // 칸 글자와 겹치지 않게 제목 줄 가운데 빈 곳에 띄운다(S22 확인).
            Vector3 at = attendanceClaim.transform.position;
            at.y = attendanceTitle.transform.position.y;
            ShowMissionFloat(at, text, Gold);
        }

        private void RefreshAttendance(CleanupRun run, long now)
        {
            CleanupDaily daily = run.Daily;
            int claimed = daily.AttendanceClaimed;
            bool ready = daily.AttendanceReady;
            attendanceTitle.text = $"출석 {claimed} / {attendanceCards.Length}일";
            attendanceReset.text = "다음 날까지 " + Remaining(CleanupDaily.SecondsToNextDay(now));
            for (int i = 0; i < attendanceCards.Length; i++)
            {
                bool done = i < claimed;
                bool today = ready && i == claimed;
                (Button button, TextMeshProUGUI label) = attendanceCards[i];
                button.interactable = today;
                ((Image)button.targetGraphic).color = today ? Gold : done ? new Color(0.2f, 0.42f, 0.4f) : Rail;
                label.color = today ? Ink : done ? Mint : Muted;
                label.text = $"{i + 1}일\n{(done ? "받음" : CleanupDaily.Text(run, CleanupDaily.AttendanceRewards[i]))}";
            }
            SetExtra(attendanceClaim, attendanceClaimLabel, ready ? $"{claimed + 1}일 보상 받기" : "오늘 보상을 받았어요", ready);
        }
    }
}
