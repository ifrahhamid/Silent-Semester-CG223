using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Persistence;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// Sleek Tactical FPS HUD matching the reference screenshot:
    /// - Top-Left: Objective checklist + kill progress ticks + Reach Exit lock state
    /// - Top-Center: Live rotating Compass + Exit distance beacon (EXIT X m)
    /// - Top-Right: Coins & Kills dark pill badges
    /// - Bottom-Left: Segmented Health bar (10 blocks) + STABLE/CRITICAL status + Stamina bar
    /// - Bottom-Center: Segmented Noise EQ bars (20 blocks, SILENT/QUIET/LOUD/ALERT) + keycap hints
    /// - Bottom-Right: 4-slot Weapon tabs [1 PISTOL][2 BAT][3 SMG][4 RIFLE] + Decoy & Torch status
    /// </summary>
    public class PrototypeHUD : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private Health playerHealth;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private NoiseSystem noiseSystem;
        [SerializeField] private SirenSystem sirenSystem;
        [SerializeField] private FirstPersonWeapon fpsWeapon;

        [Header("Health & Stamina (Bottom-Left)")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image[] healthSegments;
        [SerializeField] private Text healthValueText;
        [SerializeField] private Text healthStatusText;
        [SerializeField] private Image staminaFillImage;

        [Header("Noise EQ Meter (Bottom-Center)")]
        [SerializeField] private Image noiseFillImage;
        [SerializeField] private Image[] noiseSegments;
        [SerializeField] private Text noiseValueText;
        [SerializeField] private Text noiseStateText;

        [Header("Compass (Top-Center)")]
        [SerializeField] private Text compassHeadingText;
        [SerializeField] private Text exitDistanceText;

        [Header("Crosshair (Center)")]
        [SerializeField] private RectTransform crosshairRect;

        [Header("Weapon & Decoy Card (Bottom-Right)")]
        [SerializeField] private Image[] weaponTabBgs;
        [SerializeField] private Text[] weaponTabTexts;
        [SerializeField] private Text weaponNameText;
        [SerializeField] private Text weaponNoiseText;
        [SerializeField] private Text decoyStatusText;
        [SerializeField] private Text torchStatusText;

        [Header("Siren & Quiet Zone UI")]
        [SerializeField] private GameObject sirenAlertBanner;
        [SerializeField] private Text quietZoneText;

        [Header("Objective, Coins, Toast & Overlays")]
        [SerializeField] private Text coinsText;
        [SerializeField] private Text killsText;
        [SerializeField] private Text coinsKillsText;
        [SerializeField] private Text levelHeaderText;
        [SerializeField] private Text objectiveDetailText;
        [SerializeField] private Text exitObjectiveText;
        [SerializeField] private Text toastText;
        [SerializeField] private Text stationPromptText;
        [SerializeField] private GameObject controlsOverlay;

        [Header("Victory & Game Over")]
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Text victoryTitleText;
        [SerializeField] private Text victorySummaryText;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button replayLevelButton;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Button restartButton;

        private Transform _playerTransform;
        private Transform _exitTransform;
        private Light _playerFlashlight;
        private float _toastHideTime;

        private static readonly Color EmeraldGood = new Color(0.22f, 0.85f, 0.56f, 1f);
        private static readonly Color TealHero = new Color(0.165f, 0.659f, 0.608f, 1f);
        private static readonly Color AlarmOrange = new Color(0.910f, 0.52f, 0.21f, 1f);
        private static readonly Color SirenRed = new Color(0.86f, 0.24f, 0.24f, 1f);
        private static readonly Color DimSegment = new Color(0.18f, 0.21f, 0.27f, 0.9f);

        private void Awake()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (sirenAlertBanner != null) sirenAlertBanner.SetActive(false);
            if (quietZoneText != null) quietZoneText.gameObject.SetActive(false);
            if (toastText != null) toastText.gameObject.SetActive(false);
            if (stationPromptText != null)
            {
                // Hide the ENTIRE Station_PromptPill parent container (prevents leftover empty dark bar!)
                if (stationPromptText.transform.parent != null && stationPromptText.transform.parent.name == "Station_PromptPill")
                    stationPromptText.transform.parent.gameObject.SetActive(false);
                else
                    stationPromptText.gameObject.SetActive(false);
            }
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (controlsOverlay != null) controlsOverlay.SetActive(false);

            if (restartButton != null) restartButton.onClick.AddListener(RestartScene);
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(() => LevelManager.Instance?.LoadNextLevel());
            if (replayLevelButton != null) replayLevelButton.onClick.AddListener(RestartScene);
        }

        private void OnEnable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += UpdateHealthUI;
                playerHealth.OnDied += ShowGameOver;
            }
            if (noiseSystem != null)
            {
                noiseSystem.OnNoiseChanged += UpdateNoiseUI;
                noiseSystem.OnQuietZoneChanged += UpdateQuietZoneUI;
            }
            if (sirenSystem != null) sirenSystem.OnSirenStateChanged += UpdateSirenBanner;
            if (fpsWeapon != null)
            {
                fpsWeapon.OnShotFired += PulseCrosshair;
                fpsWeapon.OnWeaponChanged += UpdateWeaponUI;
            }
            UpgradeStationTrigger.OnStationProximityChanged += UpdateStationPrompt;
        }

        private void OnDisable()
        {
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= UpdateHealthUI;
                playerHealth.OnDied -= ShowGameOver;
            }
            if (noiseSystem != null)
            {
                noiseSystem.OnNoiseChanged -= UpdateNoiseUI;
                noiseSystem.OnQuietZoneChanged -= UpdateQuietZoneUI;
            }
            if (sirenSystem != null) sirenSystem.OnSirenStateChanged -= UpdateSirenBanner;
            if (fpsWeapon != null)
            {
                fpsWeapon.OnShotFired -= PulseCrosshair;
                fpsWeapon.OnWeaponChanged -= UpdateWeaponUI;
            }
            UpgradeStationTrigger.OnStationProximityChanged -= UpdateStationPrompt;

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.OnCoinsChanged -= HandleEconomyChanged;
                EconomyManager.Instance.OnKillsChanged -= HandleEconomyChanged;
                EconomyManager.Instance.OnToastMessage -= ShowToast;
                EconomyManager.Instance.OnWeaponUnlocked -= HandleWeaponUnlocked;
            }
            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.OnObjectiveUpdated -= UpdateObjectiveUI;
                LevelManager.Instance.OnLevelCompleted -= ShowVictory;
            }
        }

        private void Start()
        {
            if (playerHealth != null)
            {
                _playerTransform = playerHealth.transform;
                if (playerController == null) playerController = playerHealth.GetComponent<FirstPersonController>();
                var fl = playerHealth.transform.Find("CameraPivot/Flashlight");
                if (fl != null) _playerFlashlight = fl.GetComponent<Light>();
                UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }

            var exitZone = FindFirstObjectByType<LevelExitZone>();
            if (exitZone != null) _exitTransform = exitZone.transform;

            if (noiseSystem == null)
            {
                noiseSystem = NoiseSystem.Instance;
                if (noiseSystem != null)
                {
                    noiseSystem.OnNoiseChanged -= UpdateNoiseUI;
                    noiseSystem.OnQuietZoneChanged -= UpdateQuietZoneUI;
                    noiseSystem.OnNoiseChanged += UpdateNoiseUI;
                    noiseSystem.OnQuietZoneChanged += UpdateQuietZoneUI;
                }
            }
            if (noiseSystem != null)
            {
                UpdateNoiseUI(noiseSystem.CurrentNoise, noiseSystem.MaxNoise);
                UpdateQuietZoneUI(noiseSystem.IsInQuietZone);
            }

            if (sirenSystem == null)
            {
                sirenSystem = SirenSystem.Instance;
                if (sirenSystem != null)
                {
                    sirenSystem.OnSirenStateChanged -= UpdateSirenBanner;
                    sirenSystem.OnSirenStateChanged += UpdateSirenBanner;
                }
            }

            if (fpsWeapon != null && fpsWeapon.CurrentWeapon != null)
            {
                UpdateWeaponUI(fpsWeapon.CurrentWeapon, fpsWeapon.CurrentSlotNumber);
            }

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.OnCoinsChanged += HandleEconomyChanged;
                EconomyManager.Instance.OnKillsChanged += HandleEconomyChanged;
                EconomyManager.Instance.OnToastMessage += ShowToast;
                EconomyManager.Instance.OnWeaponUnlocked += HandleWeaponUnlocked;
                RefreshEconomyText();
            }

            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.OnObjectiveUpdated += UpdateObjectiveUI;
                LevelManager.Instance.OnLevelCompleted += ShowVictory;
            }
        }

        private void Update()
        {
            if (crosshairRect != null)
                crosshairRect.localScale = Vector3.Lerp(crosshairRect.localScale, Vector3.one, Time.deltaTime * 14f);

            if (toastText != null && toastText.gameObject.activeSelf && Time.unscaledTime >= _toastHideTime)
                toastText.gameObject.SetActive(false);

            if (staminaFillImage != null && playerController != null)
                staminaFillImage.fillAmount = playerController.NormalizedStamina;

            if (decoyStatusText != null && fpsWeapon != null)
            {
                float cd = fpsWeapon.DecoyCooldownRemaining;
                decoyStatusText.text = cd <= 0.05f ? "[G] DECOY  READY" : $"[G] DECOY  {Mathf.CeilToInt(cd)}s";
            }

            if (torchStatusText != null && _playerFlashlight != null)
                torchStatusText.text = _playerFlashlight.enabled ? "[F] TORCH  ON" : "[F] TORCH  OFF";

            if (controlsOverlay != null && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
                controlsOverlay.SetActive(!controlsOverlay.activeSelf);

            UpdateCompass();

            if (gameOverPanel != null && gameOverPanel.activeSelf && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                RestartScene();
        }

        private void UpdateCompass()
        {
            if (_playerTransform == null) return;

            if (compassHeadingText != null)
            {
                float yaw = Mathf.Repeat(_playerTransform.eulerAngles.y, 360f);
                string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
                int idx = Mathf.RoundToInt(yaw / 45f) % 8;
                string prev = dirs[(idx + 7) % 8];
                string cur = dirs[idx];
                string next = dirs[(idx + 1) % 8];
                compassHeadingText.text = $"{prev}        |        {cur}        |        {next}";
            }

            if (exitDistanceText != null && _exitTransform != null)
            {
                int meters = Mathf.RoundToInt(Vector3.Distance(_playerTransform.position, _exitTransform.position));
                exitDistanceText.text = $"EXIT  {meters} m";
            }
        }

        private void PulseCrosshair()
        {
            if (crosshairRect != null) crosshairRect.localScale = Vector3.one * 1.45f;
        }

        private void UpdateHealthUI(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            Color barCol = ratio <= 0.25f ? SirenRed : (ratio <= 0.55f ? AlarmOrange : EmeraldGood);

            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = ratio;
                healthFillImage.color = barCol;
            }

            if (healthSegments != null && healthSegments.Length > 0)
            {
                int lit = Mathf.CeilToInt(ratio * healthSegments.Length);
                for (int i = 0; i < healthSegments.Length; i++)
                {
                    if (healthSegments[i] != null)
                        healthSegments[i].color = i < lit ? barCol : DimSegment;
                }
            }

            if (healthValueText != null)
                healthValueText.text = $"+ {Mathf.CeilToInt(current)}  / {Mathf.CeilToInt(max)}";

            if (healthStatusText != null)
            {
                healthStatusText.text = ratio <= 0.25f ? "CRITICAL" : (ratio <= 0.55f ? "INJURED" : "STABLE");
                healthStatusText.color = barCol;
            }
        }

        private void UpdateNoiseUI(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            int pct = Mathf.RoundToInt(ratio * 100f);

            if (noiseFillImage != null)
            {
                noiseFillImage.fillAmount = ratio;
                noiseFillImage.color = ratio >= 0.7f ? SirenRed : AlarmOrange;
            }

            if (noiseSegments != null && noiseSegments.Length > 0)
            {
                int lit = Mathf.RoundToInt(ratio * noiseSegments.Length);
                for (int i = 0; i < noiseSegments.Length; i++)
                {
                    if (noiseSegments[i] == null) continue;
                    float segPos = (float)i / noiseSegments.Length;
                    Color segCol = segPos < 0.30f ? TealHero : (segPos < 0.68f ? AlarmOrange : SirenRed);
                    noiseSegments[i].color = i < lit ? segCol : DimSegment;
                }
            }

            if (noiseValueText != null)
                noiseValueText.text = $"{pct}%";

            if (noiseStateText != null)
            {
                if (pct >= 75) { noiseStateText.text = "ALERT"; noiseStateText.color = SirenRed; }
                else if (pct >= 40) { noiseStateText.text = "LOUD"; noiseStateText.color = AlarmOrange; }
                else if (pct >= 10) { noiseStateText.text = "QUIET"; noiseStateText.color = new Color(0.85f, 0.87f, 0.90f); }
                else { noiseStateText.text = "SILENT"; noiseStateText.color = TealHero; }
            }
        }

        private void UpdateWeaponUI(WeaponData weapon, int slotNumber)
        {
            if (weapon == null) return;

            if (weaponNameText != null)
                weaponNameText.text = weapon.displayName.ToUpperInvariant();

            if (weaponNoiseText != null)
            {
                string mode = weapon.weaponKind == WeaponKind.Melee ? "SILENT" : (weapon.fireRate >= 4f ? "AUTO" : "SEMI");
                weaponNoiseText.text = weapon.noisePerShot <= 0f
                    ? $"{weapon.damage:0} DMG   |   0 NOISE   |   {mode}"
                    : $"{weapon.damage:0} DMG   |   +{weapon.noisePerShot:0.#} NOISE / SHOT   |   {mode}";
                weaponNoiseText.color = weapon.noisePerShot <= 0f ? EmeraldGood : AlarmOrange;
            }

            RefreshWeaponTabs(slotNumber - 1);
        }

        private void HandleWeaponUnlocked(string _)
        {
            if (fpsWeapon != null) RefreshWeaponTabs(fpsWeapon.CurrentSlotNumber - 1);
        }

        private void RefreshWeaponTabs(int activeIndex)
        {
            if (weaponTabBgs == null || fpsWeapon == null || fpsWeapon.Weapons == null) return;
            for (int i = 0; i < weaponTabBgs.Length && i < fpsWeapon.Weapons.Length; i++)
            {
                var w = fpsWeapon.Weapons[i];
                bool unlocked = w != null && fpsWeapon.IsWeaponAvailableInCurrentLevel(i);
                bool active = i == activeIndex;
                if (weaponTabBgs[i] != null)
                    weaponTabBgs[i].color = active ? new Color(0.86f, 0.56f, 0.22f, 0.95f)
                                        : (unlocked ? new Color(0.16f, 0.20f, 0.28f, 0.92f) : new Color(0.09f, 0.11f, 0.15f, 0.65f));
                if (weaponTabTexts != null && i < weaponTabTexts.Length && weaponTabTexts[i] != null)
                    weaponTabTexts[i].color = active ? new Color(0.08f, 0.10f, 0.14f, 1f)
                                           : (unlocked ? new Color(0.88f, 0.90f, 0.94f, 1f) : new Color(0.42f, 0.45f, 0.50f, 0.7f));
            }
        }

        private void UpdateSirenBanner(bool active)
        {
            if (sirenAlertBanner != null) sirenAlertBanner.SetActive(active);
        }

        private void UpdateQuietZoneUI(bool inQuietZone)
        {
            if (quietZoneText != null) quietZoneText.gameObject.SetActive(inQuietZone);
        }

        private void HandleEconomyChanged(int _) => RefreshEconomyText();

        private void RefreshEconomyText()
        {
            if (EconomyManager.Instance == null) return;
            if (coinsText != null) coinsText.text = $"{EconomyManager.Instance.Coins}  COINS";
            if (killsText != null) killsText.text = $"{EconomyManager.Instance.TotalKills}  KILLS";
            if (coinsKillsText != null) coinsKillsText.text = $"COINS: {EconomyManager.Instance.Coins}   |   KILLS: {EconomyManager.Instance.TotalKills}";
        }

        private void UpdateObjectiveUI(string header, string detail)
        {
            if (levelHeaderText != null) levelHeaderText.text = header;
            if (objectiveDetailText != null) objectiveDetailText.text = detail;

            if (exitObjectiveText != null && LevelManager.Instance != null)
            {
                bool ready = LevelManager.Instance.IsObjectiveReadyForExit();
                exitObjectiveText.text = ready ? "[OPEN]  Reach the Emergency Exit" : "[LOCKED]  Reach the Emergency Exit";
                exitObjectiveText.color = ready ? EmeraldGood : new Color(0.55f, 0.58f, 0.64f);
            }
        }

        private void ShowToast(string message)
        {
            if (toastText == null) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            _toastHideTime = Time.unscaledTime + 3.2f;
        }

        private void UpdateStationPrompt(bool nearStation)
        {
            if (stationPromptText == null) return;
            GameObject target = stationPromptText.transform.parent != null && stationPromptText.transform.parent.name == "Station_PromptPill"
                ? stationPromptText.transform.parent.gameObject
                : stationPromptText.gameObject;
            target.SetActive(nearStation);
        }

        private void ShowVictory(LevelData level, int stars, int rewardCoins, float clearTime)
        {
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(true);
            if (victoryTitleText != null) victoryTitleText.text = $"LEVEL {level.levelNumber} COMPLETE!";
            if (victorySummaryText != null)
            {
                string starStr = new string('*', stars);
                victorySummaryText.text = $"{level.levelTitle}\nSTARS: {stars} / 3  [{starStr}]   |   TIME: {clearTime:0.0}s   |   +{rewardCoins} COINS";
            }
        }

        private void ShowGameOver()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }

        public void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
