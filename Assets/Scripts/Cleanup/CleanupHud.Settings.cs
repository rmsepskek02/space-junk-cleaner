using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 설정 창(12-15). 상단 오른쪽 "설정" 버튼(이전 "계정" 자리)으로 연다. 한 창을 스크롤하며
    /// 소리 → 화면·연출 → 계정 → 안내·저장 → 정보 순서로 보여 준다. 값은 <see cref="CleanupSettings"/>(기기)에 남는다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float SettingsRowHeight = 46f;
        private GameObject settingsOverlay;
        private RectTransform settingsList;
        private float settingsY;
        private Slider sfxSlider;
        private Slider musicSlider;
        private TextMeshProUGUI sfxPercent;
        private TextMeshProUGUI musicPercent;
        private (Button Button, Image Image) frame30;
        private (Button Button, Image Image) frame60;
        private (Button Button, TextMeshProUGUI Label) reduceSwitch;
        private (Button Button, TextMeshProUGUI Label) numbersSwitch;
        private (Button Button, TextMeshProUGUI Label) awakeSwitch;
        private (Button Button, TextMeshProUGUI Label) notifySwitch;
        private TextMeshProUGUI settingsAccountStatus;
        private TextMeshProUGUI settingsMessage;
        private Func<bool> replayHints;
        private Func<Task<(bool success, string message)>> resetProgress;
        private GameObject resetOverlay;
        private TextMeshProUGUI resetText;
        private Button resetAccept;
        private TextMeshProUGUI resetAcceptLabel;
        private int resetStep;
        /// <summary>두 번째 확인 버튼이 눌리기까지 남은 시간(초). 0 이하면 멈춤.</summary>
        private float resetWait;
        private bool resetting;

        public bool IsSettingsOpen => settingsOverlay && settingsOverlay.activeSelf;

        /// <summary>설정 창 동작을 잇는다. 말풍선 다시 보기(성공 여부)와 저장 초기화.</summary>
        public void ConfigureSettings(Func<bool> onReplayHints, Func<Task<(bool success, string message)>> onReset)
        {
            replayHints = onReplayHints;
            resetProgress = onReset;
        }

        private void BuildSettingsButton()
        {
            CleanupSettings.Changed += RefreshSettings;
            (Button button, _) = AddButton(safeAreaRoot, "Settings button", Rail, OpenSettings);
            var entry = (RectTransform)button.transform;
            entry.anchorMin = entry.anchorMax = entry.pivot = Vector2.one;
            entry.sizeDelta = new Vector2(54f, 44f);
            entry.anchoredPosition = new Vector2(-14f, -182f);
            Sprite gear = CleanupArt.Cosmetic(CleanupCosmetics.Find("emblem.gear"));
            // The body decal occupies 54 px around (128, 176) on its 256 px canvas.
            const float gearCanvasSize = 132f;
            IconImage(entry, gear, gearCanvasSize, Vector2.up * (gearCanvasSize * 48f / 256f));
        }

        private void BuildSettingsWindow()
        {
            RectTransform dim = Overlay("Settings overlay", 0.6f);
            settingsOverlay = dim.gameObject;
            RectTransform backdrop = AddPanel("Settings backdrop", dim, Color.clear);
            Stretch(backdrop, 0f, 0f);
            backdrop.GetComponent<Image>().raycastTarget = true;
            Button outside = backdrop.gameObject.AddComponent<Button>();
            outside.navigation = new Navigation { mode = Navigation.Mode.None };
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseSettings);

            RectTransform window = AddFrame("Settings window", dim);
            StretchRow(window, 0.5f, -330f, 330f, 20f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "설정", 22, Color.white, TextAlignmentOptions.Left, 1f, -50f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close settings", Rail, CloseSettings);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.sizeDelta = new Vector2(70f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, -14f);
            AddLabel(closeRect, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            settingsMessage = AddLabel(window, "", 14, Mint, TextAlignmentOptions.Left, 1f, -76f, -54f);

            RectTransform viewport = MakeRect("Settings viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 14f);
            viewport.offsetMax = new Vector2(0f, -80f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            settingsList = MakeRect("Settings list", viewport);
            settingsList.anchorMin = new Vector2(0f, 1f);
            settingsList.anchorMax = Vector2.one;
            settingsList.pivot = new Vector2(0.5f, 1f);
            settingsList.anchoredPosition = Vector2.zero;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = settingsList;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;

            CleanupSettings settings = CleanupSettings.Current;
            settingsY = 0f;
            SettingsSection("소리");
            (sfxSlider, sfxPercent) = VolumeRow("효과음", settings.SfxVolume, value => CleanupSettings.Current.SetSfxVolume(value));
            (musicSlider, musicPercent) = VolumeRow("배경음", settings.MusicVolume, value => CleanupSettings.Current.SetMusicVolume(value));

            SettingsSection("화면 · 연출");
            RectTransform frameRow = SettingsRow("프레임");
            frame30 = AddButton(frameRow, "Frame 30", Rail, () => CleanupSettings.Current.SetFrameRate(30));
            PlaceSwitch((RectTransform)frame30.Button.transform, -86f, 70f);
            AddLabel(frame30.Button.transform, "30", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
            frame60 = AddButton(frameRow, "Frame 60", Rail, () => CleanupSettings.Current.SetFrameRate(60));
            PlaceSwitch((RectTransform)frame60.Button.transform, -10f, 70f);
            AddLabel(frame60.Button.transform, "60", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
            reduceSwitch = SwitchRow("연출 줄이기", () => CleanupSettings.Current.SetReduceEffects(!CleanupSettings.Current.ReduceEffects));
            numbersSwitch = SwitchRow("고철 숫자 표시", () => CleanupSettings.Current.SetHideNumbers(!CleanupSettings.Current.HideNumbers));
            awakeSwitch = SwitchRow("화면 꺼짐 방지", () => CleanupSettings.Current.SetKeepAwake(!CleanupSettings.Current.KeepAwake));
            if (CleanupSettings.NotificationsAvailable)
                notifySwitch = SwitchRow("알림", () => CleanupSettings.Current.SetNotifications(!CleanupSettings.Current.Notifications));

            // 계정 구역. 계정 기능이 없는 빌드(에디터 등)에서는 만들지 않는다. 창은 처음 열 때 만들어 계정 유무가 정해져 있다.
            if (account)
            {
                SettingsSection("계정");
                RectTransform statusRow = SettingsRow("", 52f);
                settingsAccountStatus = AddLabel(statusRow, "", 15, Muted, TextAlignmentOptions.Left, 0.5f, -26f, 26f);
                settingsAccountStatus.richText = false;
                settingsAccountStatus.textWrappingMode = TextWrappingModes.Normal;
                ActionRow("계정 관리", Rail, Color.white, ShowAccountFromSettings);
            }

            SettingsSection("안내 · 저장");
            ActionRow("말풍선 안내 다시 보기", Rail, Color.white, ReplayHintsFromSettings);
            ActionRow("저장 초기화", Short, Ink, () => OpenResetConfirm(1));

            SettingsSection("정보");
            SettingsRow($"버전 {Application.version}");
            if (CleanupLinks.TermsUrl.Length > 0)
                ActionRow("이용약관", Rail, Color.white, () => Application.OpenURL(CleanupLinks.TermsUrl));
            if (CleanupLinks.PrivacyUrl.Length > 0)
                ActionRow("개인정보처리방침", Rail, Color.white, () => Application.OpenURL(CleanupLinks.PrivacyUrl));
            if (CleanupLinks.ContactEmail.Length > 0)
                ActionRow($"문의 {CleanupLinks.ContactEmail}", Rail, Color.white,
                    () => Application.OpenURL("mailto:" + CleanupLinks.ContactEmail));
            settingsList.sizeDelta = new Vector2(0f, -settingsY + 10f);

            BuildResetConfirm();
            settingsOverlay.SetActive(false);
        }

        private void SettingsSection(string title)
        {
            settingsY -= 8f;
            TextMeshProUGUI label = AddLabel(settingsList, title, 16, Mint, TextAlignmentOptions.Left, 1f, settingsY - 26f, settingsY - 2f, bold: true);
            label.rectTransform.offsetMin = new Vector2(20f, settingsY - 26f);
            settingsY -= 30f;
        }

        private RectTransform SettingsRow(string title, float height = SettingsRowHeight)
        {
            RectTransform row = MakeRect(title.Length > 0 ? title : "Settings row", settingsList);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = Vector2.one;
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(18f, settingsY - height);
            row.offsetMax = new Vector2(-18f, settingsY);
            if (title.Length > 0)
                AddLabel(row, title, 16, Color.white, TextAlignmentOptions.Left, 0.5f, -14f, 14f);
            settingsY -= height + 4f;
            return row;
        }

        private (Slider, TextMeshProUGUI) VolumeRow(string title, float value, UnityAction<float> onChange)
        {
            RectTransform row = SettingsRow(title);
            TextMeshProUGUI percent = AddLabel(row, "", 15, Muted, TextAlignmentOptions.Right, 0.5f, -14f, 14f);
            RectTransform root = MakeRect(title + " slider", row);
            root.anchorMin = new Vector2(0.32f, 0.5f);
            root.anchorMax = new Vector2(1f, 0.5f);
            root.offsetMin = new Vector2(0f, -10f);
            root.offsetMax = new Vector2(-62f, 10f);
            RectTransform rail = AddPanel("Rail", root, UiArt.BarRail ? Color.white : Rail, UiArt.BarRail);
            Stretch(rail, 0f, 5f);
            RectTransform area = MakeRect("Fill area", root);
            Stretch(area, 0f, 5f);
            RectTransform fill = AddPanel("Fill", area, UiArt.BarFill ? Mint : Mint, UiArt.BarFill);
            Stretch(fill, 0f, 0f);
            RectTransform handleArea = MakeRect("Handle area", root);
            Stretch(handleArea, 10f, 0f);
            RectTransform handle = AddPanel("Handle", handleArea, Color.white, UiArt.Button);
            handle.sizeDelta = new Vector2(20f, 0f);
            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            handle.GetComponent<Image>().raycastTarget = true;
            rail.GetComponent<Image>().raycastTarget = true;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChange);
            return (slider, percent);
        }

        private static void Stretch(RectTransform rect, float horizontal, float vertical)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }

        private (Button, TextMeshProUGUI) SwitchRow(string title, UnityAction onToggle)
        {
            RectTransform row = SettingsRow(title);
            (Button button, _) = AddButton(row, title + " switch", Rail, onToggle);
            PlaceSwitch((RectTransform)button.transform, -10f, 90f);
            TextMeshProUGUI label = AddLabel(button.transform, "", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
            return (button, label);
        }

        private static void PlaceSwitch(RectTransform rect, float right, float width)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(width, 36f);
            rect.anchoredPosition = new Vector2(right, 0f);
        }

        private void ActionRow(string title, Color color, Color text, UnityAction onClick)
        {
            RectTransform row = SettingsRow("", 44f);
            (Button button, _) = AddButton(row, title + " button", color, onClick);
            Stretch((RectTransform)button.transform, 0f, 0f);
            AddLabel(button.transform, title, 17, text, TextAlignmentOptions.Center, 0.5f, -16f, 16f, bold: true);
        }

        public void OpenSettings()
        {
            if (!settingsOverlay)
                BuildSettingsWindow();
            settingsMessage.text = "";
            settingsOverlay.transform.SetAsLastSibling();
            settingsOverlay.SetActive(true);
            RefreshSettings();
        }

        public void CloseSettings()
        {
            if (resetting)
                return;
            if (resetOverlay)
                resetOverlay.SetActive(false);
            if (settingsOverlay)
                settingsOverlay.SetActive(false);
        }

        private void RefreshSettings()
        {
            RefreshAudioToggles();
            if (!IsSettingsOpen)
                return;
            CleanupSettings settings = CleanupSettings.Current;
            sfxSlider.SetValueWithoutNotify(settings.SfxVolume);
            musicSlider.SetValueWithoutNotify(settings.MusicVolume);
            sfxPercent.text = settings.SfxMuted ? "음소거" : $"{Mathf.RoundToInt(settings.SfxVolume * 100f)}%";
            musicPercent.text = settings.MusicMuted ? "음소거" : $"{Mathf.RoundToInt(settings.MusicVolume * 100f)}%";
            frame30.Image.color = settings.FrameRate == 30 ? Mint : Rail;
            frame60.Image.color = settings.FrameRate == 60 ? Mint : Rail;
            frame30.Button.GetComponentInChildren<TextMeshProUGUI>().color = settings.FrameRate == 30 ? Ink : Color.white;
            frame60.Button.GetComponentInChildren<TextMeshProUGUI>().color = settings.FrameRate == 60 ? Ink : Color.white;
            PaintSwitch(reduceSwitch, settings.ReduceEffects);
            PaintSwitch(numbersSwitch, !settings.HideNumbers);
            PaintSwitch(awakeSwitch, settings.KeepAwake);
            if (notifySwitch.Button)
                PaintSwitch(notifySwitch, settings.Notifications);

            if (settingsAccountStatus)
                settingsAccountStatus.text = AccountSummary();
        }

        private void PaintSwitch((Button Button, TextMeshProUGUI Label) entry, bool on)
        {
            entry.Label.text = on ? "켜짐" : "꺼짐";
            entry.Label.color = on ? Ink : Color.white;
            ((Image)entry.Button.targetGraphic).color = on ? Mint : Rail;
        }

        /// <summary>설정 창 계정 줄. 계정 창과 같은 상태 문구를 한 줄로 줄인다.</summary>
        private string AccountSummary()
        {
            bool online = Application.internetReachability != NetworkReachability.NotReachable;
            bool google = usingGoogleSave != null && usingGoogleSave();
            if (!online)
                return "오프라인 · 기기 저장 사용 중";
            if (!google)
                return "게스트 · 기기 저장 사용 중";
            string profile = string.IsNullOrWhiteSpace(account.PlayProfileName) ? "Play Games 계정" :
                account.PlayProfileName.Replace('\r', ' ').Replace('\n', ' ');
            return $"{profile} · {syncStatus ?? "계정 확인 중…"}";
        }

        private void ShowAccountFromSettings()
        {
            if (account)
                ShowAccount();
        }

        private void ReplayHintsFromSettings()
        {
            if (replayHints == null || !replayHints())
            {
                settingsMessage.text = "지금은 할 수 없어요. 잠시 뒤 다시 시도해 주세요.";
                return;
            }
            settingsMessage.text = "";
            CloseSettings();
        }

        private void BuildResetConfirm()
        {
            RectTransform dim = Overlay("Reset confirm overlay", 0.7f);
            resetOverlay = dim.gameObject;
            RectTransform box = AddFrame("Reset confirm", dim);
            StretchRow(box, 0.5f, -120f, 120f, 34f);
            AddLabel(box, "저장 초기화", 22, Short, TextAlignmentOptions.Center, 1f, -54f, -16f, bold: true);
            resetText = AddLabel(box, "", 17, Color.white, TextAlignmentOptions.Center, 1f, -150f, -62f);
            resetText.textWrappingMode = TextWrappingModes.Normal;
            (Button cancel, _) = AddButton(box, "Reset cancel", Rail, CloseResetConfirm);
            PlaceHalf((RectTransform)cancel.transform, 0);
            AddLabel(cancel.transform, "취소", 20, Muted, TextAlignmentOptions.Center, 0.5f, -22f, 22f, bold: true);
            (resetAccept, _) = AddButton(box, "Reset accept", Short, AcceptReset);
            PlaceHalf((RectTransform)resetAccept.transform, 1);
            resetAcceptLabel = AddLabel(resetAccept.transform, "", 20, Ink, TextAlignmentOptions.Center, 0.5f, -22f, 22f, bold: true);
            resetOverlay.SetActive(false);
        }

        /// <summary>확인 창 두 번. 두 번째는 3초 뒤에 누를 수 있다.</summary>
        private void OpenResetConfirm(int step)
        {
            resetStep = step;
            resetOverlay.transform.SetAsLastSibling();
            resetOverlay.SetActive(true);
            resetWait = 0f;
            if (step == 1)
            {
                resetText.text = "모든 진행이 지워져요(클라우드 포함).\n설정과 스토어 구매는 남아요.";
                resetAcceptLabel.text = "다음";
                resetAccept.interactable = true;
            }
            else
            {
                resetText.text = "정말 초기화할까요?\n되돌릴 수 없어요.";
                resetWait = 3f;
                resetAccept.interactable = false;
                TickResetConfirm(0f);
            }
        }

        /// <summary>두 번째 확인 창의 3초 기다림. HUD Tick에서 실제 시간으로 줄인다.</summary>
        private void TickResetConfirm(float unscaledDelta)
        {
            if (resetWait <= 0f || !resetOverlay || !resetOverlay.activeSelf)
                return;
            resetWait -= unscaledDelta;
            if (resetWait > 0f)
            {
                resetAcceptLabel.text = $"초기화 ({Mathf.CeilToInt(resetWait)})";
                return;
            }
            resetWait = 0f;
            resetAcceptLabel.text = "초기화";
            resetAccept.interactable = true;
        }

        private void CloseResetConfirm()
        {
            if (resetting)
                return;
            resetWait = 0f;
            resetOverlay.SetActive(false);
        }

        private async void AcceptReset()
        {
            if (resetStep == 1)
            {
                OpenResetConfirm(2);
                return;
            }
            if (resetting || resetProgress == null)
                return;
            resetting = true;
            resetAccept.interactable = false;
            resetAcceptLabel.text = "초기화 중…";
            (bool success, string message) result;
            try
            {
                result = await resetProgress();
            }
            finally
            {
                resetting = false;
            }
            if (!settingsOverlay)
                return;
            resetOverlay.SetActive(false);
            settingsMessage.text = result.message;
            settingsMessage.color = result.success ? Mint : Short;
            if (result.success)
                CloseSettings();
        }
    }
}
