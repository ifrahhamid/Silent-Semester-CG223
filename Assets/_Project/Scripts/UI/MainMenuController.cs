using System.Collections.Generic;
using SilentSemester.Core;
using SilentSemester.Systems;
using SilentSemester.Systems.Online;
using SilentSemester.Systems.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// Controls the Silent Semester Main Menu built over the haunted university signpost artwork:
    /// - 1st arrow bar: LEVELS (10-Level Select grid with Stars & Lock status)
    /// - 2nd arrow bar: LEADERBOARD (Task 9 Online/Offline Leaderboard)
    /// - 3rd arrow bar (gear): SETTINGS (Horror tabbed SettingsUIController)
    /// - 4th / last arrow bar: PLAY (Launches current/selected level immediately)
    /// - Bottom-left pills: CREDITS (required by CG223 Rubric) & QUIT
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("All 10 LevelData ScriptableObjects")]
        [SerializeField] private LevelData[] allLevels;

        [Header("Signpost Arrow Buttons")]
        [SerializeField] private Button levelsArrowButton;
        [SerializeField] private Button leaderboardArrowButton;
        [SerializeField] private Button settingsArrowButton;
        [SerializeField] private Button playArrowButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;

        [Header("Overlays")]
        [SerializeField] private GameObject levelSelectPanel;
        [SerializeField] private Transform levelGridContainer;
        [SerializeField] private Button levelSelectCloseBtn;
        [SerializeField] private Button unlockAllDemoBtn;

        [SerializeField] private GameObject leaderboardPanel;
        [SerializeField] private Text leaderboardStatusText;
        [SerializeField] private Text leaderboardRowsText;
        [SerializeField] private Button leaderboardRefreshBtn;
        [SerializeField] private Button leaderboardCloseBtn;

        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private Button creditsCloseBtn;

        private SettingsUIController _settingsUI;
        private Sprite _whiteSprite;
        private Font _font;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _whiteSprite = levelSelectPanel != null ? levelSelectPanel.GetComponent<Image>()?.sprite : null;

            if (levelsArrowButton != null) levelsArrowButton.onClick.AddListener(OpenLevelSelect);
            if (leaderboardArrowButton != null) leaderboardArrowButton.onClick.AddListener(OpenLeaderboard);
            if (settingsArrowButton != null) settingsArrowButton.onClick.AddListener(OpenSettings);
            if (playArrowButton != null) playArrowButton.onClick.AddListener(PlayCurrentLevel);
            if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
            if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

            if (levelSelectCloseBtn != null) levelSelectCloseBtn.onClick.AddListener(() => SetPanel(levelSelectPanel, false));
            if (unlockAllDemoBtn != null) unlockAllDemoBtn.onClick.AddListener(UnlockAllLevelsForDemo);
            if (leaderboardCloseBtn != null) leaderboardCloseBtn.onClick.AddListener(() => SetPanel(leaderboardPanel, false));
            if (leaderboardRefreshBtn != null) leaderboardRefreshBtn.onClick.AddListener(RefreshLeaderboard);
            if (creditsCloseBtn != null) creditsCloseBtn.onClick.AddListener(() => SetPanel(creditsPanel, false));

            SetPanel(levelSelectPanel, false);
            SetPanel(leaderboardPanel, false);
            SetPanel(creditsPanel, false);
        }

        private void Start()
        {
            // Ensure persistent AudioManager and OnlineLeaderboardService exist
            if (AudioManager.Instance == null) new GameObject("AudioManager").AddComponent<AudioManager>();
            if (OnlineLeaderboardService.Instance == null) new GameObject("OnlineLeaderboardService").AddComponent<OnlineLeaderboardService>();

            _settingsUI = GetComponent<SettingsUIController>();
            if (_settingsUI == null) _settingsUI = gameObject.AddComponent<SettingsUIController>();
            _settingsUI.BuildUI(transform, _whiteSprite, _font);
        }

        public void PlayCurrentLevel()
        {
            int targetNum = Mathf.Clamp(SaveManager.SelectedLevelNumber, 1, Mathf.Max(1, allLevels != null ? allLevels.Length : 1));
            LoadLevelByNumber(targetNum);
        }

        public void LoadLevelByNumber(int levelNum)
        {
            if (allLevels == null || allLevels.Length == 0)
            {
                SceneManager.LoadScene("Level_01_HostelCorridor");
                return;
            }

            int idx = Mathf.Clamp(levelNum - 1, 0, allLevels.Length - 1);
            LevelData data = allLevels[idx];
            SaveManager.SelectedLevelNumber = data.levelNumber;
            SceneManager.LoadScene(data.sceneName);
        }

        public void OpenLevelSelect()
        {
            RebuildLevelGrid();
            SetPanel(levelSelectPanel, true);
        }

        private void UnlockAllLevelsForDemo()
        {
            SaveManager.HighestUnlockedLevel = 10;
            RebuildLevelGrid();
        }

        private void RebuildLevelGrid()
        {
            if (levelGridContainer == null || allLevels == null) return;
            for (int i = levelGridContainer.childCount - 1; i >= 0; i--)
                Destroy(levelGridContainer.GetChild(i).gameObject);

            int highest = SaveManager.HighestUnlockedLevel;

            for (int i = 0; i < allLevels.Length; i++)
            {
                LevelData lvl = allLevels[i];
                if (lvl == null) continue;
                bool unlocked = lvl.levelNumber <= highest;
                int stars = SaveManager.GetLevelStars(lvl.levelNumber);

                int col = i % 2;
                int row = i / 2;

                var cardGo = new GameObject($"LevelCard_{lvl.levelNumber}");
                cardGo.layer = LayerMask.NameToLayer("UI");
                cardGo.transform.SetParent(levelGridContainer, false);
                var img = cardGo.AddComponent<Image>();
                img.sprite = _whiteSprite;
                img.color = unlocked ? new Color(0.11f, 0.16f, 0.24f, 0.96f) : new Color(0.08f, 0.09f, 0.12f, 0.78f);

                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(col * 440f + 16f, -row * 86f - 10f);
                rt.sizeDelta = new Vector2(420f, 74f);

                var btn = cardGo.AddComponent<Button>();
                btn.interactable = unlocked;
                int capturedNum = lvl.levelNumber;
                btn.onClick.AddListener(() => LoadLevelByNumber(capturedNum));

                string starStr = stars > 0 ? new string('*', stars) : "---";
                string status = unlocked ? $"STARS [{starStr}]" : "LOCKED";

                var tGo = new GameObject("Text");
                tGo.transform.SetParent(cardGo.transform, false);
                var t = tGo.AddComponent<Text>();
                t.font = _font;
                t.fontSize = 18;
                t.fontStyle = FontStyle.Bold;
                t.color = unlocked ? new Color(0.95f, 0.93f, 0.88f) : new Color(0.45f, 0.48f, 0.52f);
                t.alignment = TextAnchor.MiddleLeft;
                t.text = $"LEVEL {lvl.levelNumber:00} — {lvl.levelTitle.ToUpperInvariant()}\n{status}   |   +{lvl.clearCoinReward} COINS";
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(18f, 4f); t.rectTransform.offsetMax = new Vector2(-12f, -4f);
            }
        }

        public void OpenLeaderboard()
        {
            SetPanel(leaderboardPanel, true);
            RefreshLeaderboard();
        }

        public void RefreshLeaderboard()
        {
            if (leaderboardStatusText != null) leaderboardStatusText.text = "Fetching campus survival records...";
            if (OnlineLeaderboardService.Instance == null) return;

            OnlineLeaderboardService.Instance.FetchTopScores((entries, isOnline, statusMsg) =>
            {
                if (leaderboardStatusText != null)
                {
                    leaderboardStatusText.text = statusMsg;
                    leaderboardStatusText.color = isOnline ? new Color(0.18f, 0.78f, 0.55f) : new Color(0.92f, 0.60f, 0.22f);
                }

                if (leaderboardRowsText != null)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine("RANK    SURVIVOR                 SCORE      KILLS    LEVELS");
                    sb.AppendLine("---------------------------------------------------------------");
                    for (int i = 0; i < entries.Count; i++)
                    {
                        var e = entries[i];
                        string pName = (e.playerName ?? "Student").PadRight(22).Substring(0, 22);
                        sb.AppendLine($" #{i + 1,-5} {pName}   {e.score,-9}  {e.kills,-7}  {e.levelsCleared}/10");
                    }
                    leaderboardRowsText.text = sb.ToString();
                }
            });
        }

        public void OpenSettings()
        {
            _settingsUI?.Open();
        }

        public void OpenCredits()
        {
            SetPanel(creditsPanel, true);
        }

        public void QuitGame()
        {
            Application.Quit();
        }

        private static void SetPanel(GameObject panel, bool active)
        {
            if (panel != null) panel.SetActive(active);
        }
    }
}
