using System;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Persistence;
using UnityEngine;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// Dark horror tabbed Settings UI matching the reference design:
    /// Tabs: GAMEPLAY | CONTROLS | AUDIO (default) | VISUALS, with live sliders,
    /// pill toggles, arrow selectors, RESET button, and PlayerPrefs persistence.
    /// Reusable in both MainMenu and in-game Pause Menu.
    /// </summary>
    public class SettingsUIController : MonoBehaviour
    {
        public event Action OnClosed;

        private GameObject _rootPanel;
        private int _activeTab = 2; // Default to AUDIO tab (matching reference screenshot)

        private readonly Button[] _tabButtons = new Button[4];
        private readonly Image[] _tabBgs = new Image[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly GameObject[] _tabPages = new GameObject[4];

        // Live controls for Refresh/Reset
        private Slider _masterSlider, _musicSlider, _sfxSlider, _sensSlider, _fovSlider;
        private Text _masterVal, _musicVal, _sfxVal, _sensVal, _fovVal, _qualityVal;
        private Image _subtitlesTrack, _headbobTrack, _fullscreenTrack;
        private RectTransform _subtitlesKnob, _headbobKnob, _fullscreenKnob;

        private Sprite _whiteSprite;
        private Font _font;

        public bool IsOpen => _rootPanel != null && _rootPanel.activeSelf;

        public void BuildUI(Transform canvasParent, Sprite whiteSprite, Font font)
        {
            _whiteSprite = whiteSprite;
            _font = font;

            Color Hex(string h, float a = 1f) { ColorUtility.TryParseHtmlString(h, out var c); c.a = a; return c; }

            // Fullscreen dark atmospheric backdrop
            _rootPanel = MakeImg("Settings_Overlay", canvasParent, Hex("#05070C", 0.90f)).gameObject;
            var rootRt = _rootPanel.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

            // Dark brushed horror center container
            var frame = MakeImg("Settings_Frame", _rootPanel.transform, Hex("#0A0D14", 0.96f));
            frame.rectTransform.sizeDelta = new Vector2(1180f, 760f);

            // Subtle inner dark border
            var accentLine = MakeImg("TopLine", frame.transform, Hex("#FFFFFF", 0.12f));
            accentLine.rectTransform.anchorMin = new Vector2(0.05f, 1f); accentLine.rectTransform.anchorMax = new Vector2(0.95f, 1f);
            accentLine.rectTransform.anchoredPosition = new Vector2(0f, -158f); accentLine.rectTransform.sizeDelta = new Vector2(0f, 1f);

            // Title: SETTINGS
            var title = MakeTxt("Title", frame.transform, "SETTINGS", 52, Hex("#F3F4F6"), TextAnchor.MiddleCenter, FontStyle.Normal);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(1f, 1f); title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -20f); title.rectTransform.sizeDelta = new Vector2(0f, 64f);

            // 4 Tabs: GAMEPLAY | CONTROLS | AUDIO | VISUALS
            string[] tabNames = { "GAMEPLAY", "CONTROLS", "AUDIO", "VISUALS" };
            float[] tabXs = { -360f, -120f, 120f, 360f };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var bg = MakeImg("Tab_" + tabNames[i], frame.transform, Hex("#FFFFFF", 0f));
                bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = bg.rectTransform.pivot = new Vector2(0.5f, 1f);
                bg.rectTransform.anchoredPosition = new Vector2(tabXs[i], -96f);
                bg.rectTransform.sizeDelta = new Vector2(210f, 48f);

                var btn = bg.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => SelectTab(idx));

                var lbl = MakeTxt("Label", bg.transform, tabNames[i], 24, Hex("#9CA3AF"), TextAnchor.MiddleCenter, FontStyle.Normal);
                lbl.rectTransform.anchorMin = Vector2.zero; lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = lbl.rectTransform.offsetMax = Vector2.zero;

                _tabButtons[i] = btn;
                _tabBgs[i] = bg;
                _tabLabels[i] = lbl;

                var page = new GameObject("Page_" + tabNames[i]);
                page.layer = LayerMask.NameToLayer("UI");
                page.transform.SetParent(frame.transform, false);
                var prt = page.AddComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.08f, 0.14f); prt.anchorMax = new Vector2(0.92f, 0.77f);
                prt.offsetMin = prt.offsetMax = Vector2.zero;
                _tabPages[i] = page;
            }

            BuildGameplayTab(_tabPages[0].transform);
            BuildControlsTab(_tabPages[1].transform);
            BuildAudioTab(_tabPages[2].transform);
            BuildVisualsTab(_tabPages[3].transform);

            // Bottom RESET & BACK buttons (matching reference centered RESET)
            var resetBtn = MakeTextButton("Reset_Btn", frame.transform, "RESET", 26, Hex("#D1D5DB"), new Vector2(-110f, 42f), new Vector2(180f, 44f));
            resetBtn.onClick.AddListener(() =>
            {
                SaveManager.ResetSettingsToDefaults();
                ApplyAllSettingsLive();
                SyncControlsFromSaved();
            });

            var backBtn = MakeTextButton("Back_Btn", frame.transform, "BACK", 26, Hex("#F3F4F6"), new Vector2(110f, 42f), new Vector2(180f, 44f));
            backBtn.onClick.AddListener(Close);

            _rootPanel.SetActive(false);
            SelectTab(2); // AUDIO active by default
        }

        public void Open()
        {
            if (_rootPanel == null) return;
            SyncControlsFromSaved();
            _rootPanel.SetActive(true);
            SelectTab(2);
        }

        public void Close()
        {
            if (_rootPanel == null) return;
            _rootPanel.SetActive(false);
            OnClosed?.Invoke();
        }

        public void SelectTab(int index)
        {
            _activeTab = Mathf.Clamp(index, 0, 3);
            for (int i = 0; i < 4; i++)
            {
                bool active = i == _activeTab;
                if (_tabPages[i] != null) _tabPages[i].SetActive(active);
                if (_tabBgs[i] != null) _tabBgs[i].color = active ? new Color(0.90f, 0.91f, 0.92f, 1f) : new Color(1f, 1f, 1f, 0f);
                if (_tabLabels[i] != null) _tabLabels[i].color = active ? new Color(0.10f, 0.12f, 0.16f, 1f) : new Color(0.62f, 0.65f, 0.70f, 1f);
            }
        }

        private void BuildAudioTab(Transform parent)
        {
            AddSectionHeader(parent, "GENERAL", -10f);
            AddSliderRow(parent, "MASTER VOLUME", -64f, 0f, 100f, out _masterSlider, out _masterVal, v =>
            {
                SaveManager.MasterVolume = v / 100f;
                _masterVal.text = Mathf.RoundToInt(v).ToString();
                ApplyAllSettingsLive();
            });
            AddSliderRow(parent, "MUSIC VOLUME", -118f, 0f, 100f, out _musicSlider, out _musicVal, v =>
            {
                SaveManager.MusicVolume = v / 100f;
                _musicVal.text = Mathf.RoundToInt(v).ToString();
                ApplyAllSettingsLive();
            });
            AddSliderRow(parent, "SFX VOLUME", -172f, 0f, 100f, out _sfxSlider, out _sfxVal, v =>
            {
                SaveManager.SfxVolume = v / 100f;
                _sfxVal.text = Mathf.RoundToInt(v).ToString();
                ApplyAllSettingsLive();
            });
            AddToggleRow(parent, "ENABLE SUBTITLES", -226f, out _subtitlesTrack, out _subtitlesKnob, () =>
            {
                SaveManager.SubtitlesEnabled = !SaveManager.SubtitlesEnabled;
                UpdateToggleVisual(_subtitlesTrack, _subtitlesKnob, SaveManager.SubtitlesEnabled);
            });
        }

        private void BuildGameplayTab(Transform parent)
        {
            AddSectionHeader(parent, "CONTROLS & FEEL", -10f);
            AddSliderRow(parent, "MOUSE SENSITIVITY", -64f, 10f, 100f, out _sensSlider, out _sensVal, v =>
            {
                SaveManager.MouseSensitivity = Mathf.Lerp(0.04f, 0.40f, (v - 10f) / 90f);
                _sensVal.text = Mathf.RoundToInt(v).ToString();
                ApplyAllSettingsLive();
            });
            AddToggleRow(parent, "CAMERA HEADBOB", -118f, out _headbobTrack, out _headbobKnob, () =>
            {
                SaveManager.HeadbobEnabled = !SaveManager.HeadbobEnabled;
                UpdateToggleVisual(_headbobTrack, _headbobKnob, SaveManager.HeadbobEnabled);
                ApplyAllSettingsLive();
            });

            AddSectionHeader(parent, "SAVE DATA", -200f);
            var wipeImg = MakeImg("ResetSaveBtn", parent, new Color(0.75f, 0.18f, 0.18f, 0.9f));
            wipeImg.rectTransform.anchorMin = wipeImg.rectTransform.anchorMax = wipeImg.rectTransform.pivot = new Vector2(0f, 1f);
            wipeImg.rectTransform.anchoredPosition = new Vector2(0f, -256f);
            wipeImg.rectTransform.sizeDelta = new Vector2(300f, 44f);
            var wipeBtn = wipeImg.gameObject.AddComponent<Button>();
            var wipeTxt = MakeTxt("Txt", wipeImg.transform, "RESET CAMPAIGN PROGRESS", 17, Color.white, TextAnchor.MiddleCenter);
            wipeTxt.rectTransform.anchorMin = Vector2.zero; wipeTxt.rectTransform.anchorMax = Vector2.one;
            wipeTxt.rectTransform.offsetMin = wipeTxt.rectTransform.offsetMax = Vector2.zero;
            wipeBtn.onClick.AddListener(() =>
            {
                SaveManager.ResetAllProgress();
                wipeTxt.text = "PROGRESS CLEARED!";
            });
        }

        private void BuildControlsTab(Transform parent)
        {
            AddSectionHeader(parent, "KEYBOARD & MOUSE BINDINGS", -10f);
            string[,] binds =
            {
                { "MOVE", "W A S D  /  ARROW KEYS" },
                { "SPRINT", "LEFT SHIFT" },
                { "LOOK / AIM", "MOUSE" },
                { "FIRE / MELEE SWING", "LEFT MOUSE BUTTON" },
                { "SWITCH WEAPON", "KEYS 1 - 4  /  SCROLL WHEEL" },
                { "THROW ALARM-CLOCK DECOY", "G KEY" },
                { "TOGGLE FLASHLIGHT", "F KEY" },
                { "OPEN UPGRADE SHOP", "B KEY  /  E AT STATION" },
                { "PAUSE / MENU", "ESCAPE" }
            };

            float y = -62f;
            for (int i = 0; i < binds.GetLength(0); i++)
            {
                var left = MakeTxt("K_" + i, parent, binds[i, 0], 19, new Color(0.66f, 0.69f, 0.74f), TextAnchor.MiddleLeft, FontStyle.Normal);
                left.rectTransform.anchorMin = left.rectTransform.anchorMax = left.rectTransform.pivot = new Vector2(0f, 1f);
                left.rectTransform.anchoredPosition = new Vector2(0f, y); left.rectTransform.sizeDelta = new Vector2(340f, 32f);

                var right = MakeTxt("V_" + i, parent, binds[i, 1], 19, new Color(0.95f, 0.96f, 0.98f), TextAnchor.MiddleLeft, FontStyle.Bold);
                right.rectTransform.anchorMin = right.rectTransform.anchorMax = right.rectTransform.pivot = new Vector2(0f, 1f);
                right.rectTransform.anchoredPosition = new Vector2(360f, y); right.rectTransform.sizeDelta = new Vector2(420f, 32f);
                y -= 40f;
            }
        }

        private void BuildVisualsTab(Transform parent)
        {
            AddSectionHeader(parent, "DISPLAY & GRAPHICS", -10f);

            // Quality Level selector with <- QUALITY -> arrows (matching reference image!)
            var qLbl = MakeTxt("QLbl", parent, "QUALITY PRESET", 20, new Color(0.66f, 0.69f, 0.74f), TextAnchor.MiddleLeft, FontStyle.Normal);
            qLbl.rectTransform.anchorMin = qLbl.rectTransform.anchorMax = qLbl.rectTransform.pivot = new Vector2(0f, 1f);
            qLbl.rectTransform.anchoredPosition = new Vector2(0f, -64f); qLbl.rectTransform.sizeDelta = new Vector2(280f, 36f);

            var prevBtn = MakeArrowBtn(parent, "<", new Vector2(290f, -64f), () => CycleQuality(-1));
            _qualityVal = MakeTxt("QVal", parent, "HIGH", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            _qualityVal.rectTransform.anchorMin = _qualityVal.rectTransform.anchorMax = _qualityVal.rectTransform.pivot = new Vector2(0f, 1f);
            _qualityVal.rectTransform.anchoredPosition = new Vector2(335f, -64f); _qualityVal.rectTransform.sizeDelta = new Vector2(180f, 36f);
            MakeArrowBtn(parent, ">", new Vector2(525f, -64f), () => CycleQuality(1));

            AddToggleRow(parent, "FULLSCREEN", -122f, out _fullscreenTrack, out _fullscreenKnob, () =>
            {
                Screen.fullScreen = !Screen.fullScreen;
                UpdateToggleVisual(_fullscreenTrack, _fullscreenKnob, Screen.fullScreen);
            });

            AddSliderRow(parent, "FIELD OF VIEW", -178f, 55f, 90f, out _fovSlider, out _fovVal, v =>
            {
                SaveManager.FieldOfView = v;
                _fovVal.text = Mathf.RoundToInt(v).ToString();
                ApplyAllSettingsLive();
            });
        }

        private void CycleQuality(int delta)
        {
            int count = Mathf.Max(1, QualitySettings.names.Length);
            int next = (SaveManager.QualityLevelIndex + delta + count) % count;
            SaveManager.QualityLevelIndex = next;
            QualitySettings.SetQualityLevel(next, true);
            if (_qualityVal != null) _qualityVal.text = QualitySettings.names[next].ToUpperInvariant();
        }

        private void SyncControlsFromSaved()
        {
            if (_masterSlider != null) { _masterSlider.SetValueWithoutNotify(SaveManager.MasterVolume * 100f); _masterVal.text = Mathf.RoundToInt(SaveManager.MasterVolume * 100f).ToString(); }
            if (_musicSlider != null)  { _musicSlider.SetValueWithoutNotify(SaveManager.MusicVolume * 100f);   _musicVal.text = Mathf.RoundToInt(SaveManager.MusicVolume * 100f).ToString(); }
            if (_sfxSlider != null)    { _sfxSlider.SetValueWithoutNotify(SaveManager.SfxVolume * 100f);       _sfxVal.text = Mathf.RoundToInt(SaveManager.SfxVolume * 100f).ToString(); }

            float sensNorm = Mathf.InverseLerp(0.04f, 0.40f, SaveManager.MouseSensitivity);
            float sensUi = Mathf.Lerp(10f, 100f, sensNorm);
            if (_sensSlider != null) { _sensSlider.SetValueWithoutNotify(sensUi); _sensVal.text = Mathf.RoundToInt(sensUi).ToString(); }

            if (_fovSlider != null) { _fovSlider.SetValueWithoutNotify(SaveManager.FieldOfView); _fovVal.text = Mathf.RoundToInt(SaveManager.FieldOfView).ToString(); }

            UpdateToggleVisual(_subtitlesTrack, _subtitlesKnob, SaveManager.SubtitlesEnabled);
            UpdateToggleVisual(_headbobTrack, _headbobKnob, SaveManager.HeadbobEnabled);
            UpdateToggleVisual(_fullscreenTrack, _fullscreenKnob, Screen.fullScreen);

            if (_qualityVal != null && QualitySettings.names.Length > 0)
                _qualityVal.text = QualitySettings.names[SaveManager.QualityLevelIndex].ToUpperInvariant();
        }

        private void ApplyAllSettingsLive()
        {
            AudioListener.volume = SaveManager.MasterVolume;
            AudioManager.Instance?.ApplySavedVolumes();
            var fps = FindFirstObjectByType<FirstPersonController>();
            if (fps != null) fps.ApplySavedSettings();
        }

        private void AddSectionHeader(Transform parent, string text, float y)
        {
            var t = MakeTxt("Sec_" + text, parent, text, 23, new Color(0.92f, 0.93f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0f, 1f);
            t.rectTransform.anchoredPosition = new Vector2(0f, y); t.rectTransform.sizeDelta = new Vector2(400f, 34f);
        }

        private void AddSliderRow(Transform parent, string label, float y, float min, float max, out Slider slider, out Text valText, Action<float> onChanged)
        {
            var lbl = MakeTxt("Lbl_" + label, parent, label, 19, new Color(0.65f, 0.68f, 0.73f), TextAnchor.MiddleLeft, FontStyle.Normal);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, y); lbl.rectTransform.sizeDelta = new Vector2(270f, 34f);

            var sliderGo = new GameObject("Slider_" + label);
            sliderGo.layer = LayerMask.NameToLayer("UI");
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.AddComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(290f, y - 6f); srt.sizeDelta = new Vector2(310f, 22f);

            var bg = MakeImg("Bg", sliderGo.transform, new Color(0.35f, 0.37f, 0.41f, 0.9f));
            bg.rectTransform.anchorMin = new Vector2(0f, 0.32f); bg.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

            var fillArea = new GameObject("FillArea"); fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f); faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = faRt.offsetMax = Vector2.zero;

            var fill = MakeImg("Fill", fillArea.transform, new Color(0.96f, 0.96f, 0.97f, 1f));
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;

            var handleArea = new GameObject("HandleArea"); handleArea.transform.SetParent(sliderGo.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one; haRt.offsetMin = haRt.offsetMax = Vector2.zero;

            var handle = MakeImg("Handle", handleArea.transform, Color.white);
            handle.rectTransform.sizeDelta = new Vector2(14f, 14f);

            slider = sliderGo.AddComponent<Slider>();
            slider.minValue = min; slider.maxValue = max;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;

            valText = MakeTxt("Val_" + label, parent, "100", 19, new Color(0.92f, 0.93f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal);
            valText.rectTransform.anchorMin = valText.rectTransform.anchorMax = valText.rectTransform.pivot = new Vector2(0f, 1f);
            valText.rectTransform.anchoredPosition = new Vector2(618f, y); valText.rectTransform.sizeDelta = new Vector2(80f, 34f);

            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        }

        private void AddToggleRow(Transform parent, string label, float y, out Image track, out RectTransform knob, Action onToggle)
        {
            var lbl = MakeTxt("Lbl_" + label, parent, label, 19, new Color(0.65f, 0.68f, 0.73f), TextAnchor.MiddleLeft, FontStyle.Normal);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, y); lbl.rectTransform.sizeDelta = new Vector2(270f, 34f);

            track = MakeImg("Toggle_" + label, parent, new Color(0.92f, 0.93f, 0.95f, 1f));
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = track.rectTransform.pivot = new Vector2(0f, 1f);
            track.rectTransform.anchoredPosition = new Vector2(290f, y - 4f); track.rectTransform.sizeDelta = new Vector2(54f, 26f);

            var kImg = MakeImg("Knob", track.transform, new Color(0.08f, 0.10f, 0.14f, 1f));
            knob = kImg.rectTransform;
            knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(0f, 0.5f);
            knob.sizeDelta = new Vector2(20f, 20f);

            var btn = track.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onToggle?.Invoke());
        }

        private static void UpdateToggleVisual(Image track, RectTransform knob, bool isOn)
        {
            if (track == null || knob == null) return;
            track.color = isOn ? new Color(0.93f, 0.94f, 0.96f, 1f) : new Color(0.32f, 0.35f, 0.40f, 1f);
            knob.anchoredPosition = new Vector2(isOn ? 30f : 4f, 0f);
        }

        private Button MakeArrowBtn(Transform parent, string symbol, Vector2 pos, Action onClick)
        {
            var img = MakeImg("Arr_" + symbol, parent, new Color(0.22f, 0.25f, 0.30f, 0.9f));
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0f, 1f);
            img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = new Vector2(36f, 36f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var t = MakeTxt("T", img.transform, symbol, 20, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private Button MakeTextButton(string name, Transform parent, string text, int size, Color col, Vector2 bottomPos, Vector2 dims)
        {
            var img = MakeImg(name, parent, new Color(1f, 1f, 1f, 0.06f));
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0.5f, 0f);
            img.rectTransform.anchoredPosition = bottomPos; img.rectTransform.sizeDelta = dims;
            var btn = img.gameObject.AddComponent<Button>();
            var t = MakeTxt("T", img.transform, text, size, col, TextAnchor.MiddleCenter, FontStyle.Normal);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private Image MakeImg(string n, Transform p, Color c)
        {
            var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
            var img = g.AddComponent<Image>(); img.sprite = _whiteSprite; img.color = c; return img;
        }

        private Text MakeTxt(string n, Transform p, string txt, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, FontStyle st = FontStyle.Bold)
        {
            var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
            var t = g.AddComponent<Text>(); t.font = _font; t.text = txt; t.fontSize = size; t.fontStyle = st;
            t.color = c; t.alignment = align; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
