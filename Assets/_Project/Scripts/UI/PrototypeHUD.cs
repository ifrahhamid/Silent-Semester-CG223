using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// Controls the prototype HUD: Player Health bar, Campus Noise Meter,
    /// and the Game Over panel with Restart functionality.
    /// Uses C# events from Health and NoiseSystem so UI only updates when values change.
    /// </summary>
    public class PrototypeHUD : MonoBehaviour
    {
        [Header("Gameplay References")]
        [SerializeField] private Health playerHealth;
        [SerializeField] private NoiseSystem noiseSystem;
        [SerializeField] private SirenSystem sirenSystem;
        [SerializeField] private FirstPersonWeapon fpsWeapon;

        [Header("Crosshair (First-Person)")]
        [SerializeField] private RectTransform crosshairRect;

        [Header("Weapon & Decoy UI")]
        [SerializeField] private Text weaponNameText;
        [SerializeField] private Text weaponNoiseText;
        [SerializeField] private Text decoyStatusText;

        [Header("Siren & Quiet Zone UI")]
        [SerializeField] private GameObject sirenAlertBanner;
        [SerializeField] private Text quietZoneText;

        [Header("Progression, Coins, Objective & Victory UI")]
        [SerializeField] private Text coinsKillsText;
        [SerializeField] private Text levelHeaderText;
        [SerializeField] private Text objectiveDetailText;
        [SerializeField] private Text toastText;
        [SerializeField] private Text stationPromptText;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Text victoryTitleText;
        [SerializeField] private Text victorySummaryText;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button replayLevelButton;

        private float _toastHideTime;

        [Header("Health UI")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Text healthValueText;

        [Header("Noise UI")]
        [SerializeField] private Image noiseFillImage;
        [SerializeField] private Text noiseValueText;

        [Header("Game Over UI")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Button restartButton;

        // Silent Semester GDD palette colors
        private static readonly Color TealHero = new Color(0.165f, 0.659f, 0.608f, 1f);
        private static readonly Color AlarmOrange = new Color(0.910f, 0.482f, 0.208f, 1f);
        private static readonly Color SirenRed = new Color(0.851f, 0.231f, 0.231f, 1f);

        private void Awake()
        {
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }

            if (sirenAlertBanner != null)
            {
                sirenAlertBanner.SetActive(false);
            }

            if (quietZoneText != null)
            {
                quietZoneText.gameObject.SetActive(false);
            }

            if (toastText != null) toastText.gameObject.SetActive(false);
            if (stationPromptText != null) stationPromptText.gameObject.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);

            if (nextLevelButton != null)
                nextLevelButton.onClick.AddListener(() => LevelManager.Instance?.LoadNextLevel());
            if (replayLevelButton != null)
                replayLevelButton.onClick.AddListener(RestartScene);

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(RestartScene);
            }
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

            if (sirenSystem != null)
            {
                sirenSystem.OnSirenStateChanged += UpdateSirenBanner;
            }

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

            if (sirenSystem != null)
            {
                sirenSystem.OnSirenStateChanged -= UpdateSirenBanner;
            }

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
            }

            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.OnObjectiveUpdated -= UpdateObjectiveUI;
                LevelManager.Instance.OnLevelCompleted -= ShowVictory;
            }
        }

        private void Start()
        {
            // Sync initial UI state right after Awake initializes Health and Noise.
            if (playerHealth != null)
            {
                UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }

            if (noiseSystem == null)
            {
                noiseSystem = NoiseSystem.Instance;
                if (noiseSystem != null)
                {
                    noiseSystem.OnNoiseChanged -= UpdateNoiseUI;
                    noiseSystem.OnNoiseChanged += UpdateNoiseUI;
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
                EconomyManager.Instance.OnCoinsChanged -= HandleEconomyChanged;
                EconomyManager.Instance.OnKillsChanged -= HandleEconomyChanged;
                EconomyManager.Instance.OnToastMessage -= ShowToast;
                EconomyManager.Instance.OnCoinsChanged += HandleEconomyChanged;
                EconomyManager.Instance.OnKillsChanged += HandleEconomyChanged;
                EconomyManager.Instance.OnToastMessage += ShowToast;
                RefreshEconomyText();
            }

            if (LevelManager.Instance != null)
            {
                LevelManager.Instance.OnObjectiveUpdated -= UpdateObjectiveUI;
                LevelManager.Instance.OnLevelCompleted -= ShowVictory;
                LevelManager.Instance.OnObjectiveUpdated += UpdateObjectiveUI;
                LevelManager.Instance.OnLevelCompleted += ShowVictory;
            }
        }

        private void Update()
        {
            if (crosshairRect != null)
            {
                crosshairRect.localScale = Vector3.Lerp(crosshairRect.localScale, Vector3.one, Time.deltaTime * 14f);
            }

            if (toastText != null && toastText.gameObject.activeSelf && Time.unscaledTime >= _toastHideTime)
            {
                toastText.gameObject.SetActive(false);
            }

            if (decoyStatusText != null && fpsWeapon != null)
            {
                float cd = fpsWeapon.DecoyCooldownRemaining;
                decoyStatusText.text = cd <= 0.05f
                    ? "[G] DECOY: READY"
                    : $"[G] DECOY: {Mathf.CeilToInt(cd)}s";
            }

            // Allow quick restart with R key once the player has died.
            if (gameOverPanel != null && gameOverPanel.activeSelf && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartScene();
            }
        }

        private void UpdateWeaponUI(WeaponData weapon, int slotNumber)
        {
            if (weapon == null)
                return;

            if (weaponNameText != null)
            {
                weaponNameText.text = $"[{slotNumber}] {weapon.displayName.ToUpperInvariant()}";
            }

            if (weaponNoiseText != null)
            {
                weaponNoiseText.text = weapon.noisePerShot <= 0f
                    ? "SILENT MELEE  (0 NOISE)"
                    : $"+{weapon.noisePerShot:0.#} NOISE / SHOT   |   {weapon.damage:0} DMG";
                weaponNoiseText.color = weapon.noisePerShot <= 0f ? TealHero : AlarmOrange;
            }
        }

        private void PulseCrosshair()
        {
            if (crosshairRect != null)
            {
                crosshairRect.localScale = Vector3.one * 1.45f;
            }
        }

        private void UpdateHealthUI(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = ratio;
                if (ratio <= 0.25f)
                    healthFillImage.color = SirenRed;
                else if (ratio <= 0.5f)
                    healthFillImage.color = AlarmOrange;
                else
                    healthFillImage.color = TealHero;
            }

            if (healthValueText != null)
            {
                healthValueText.text = $"HEALTH  {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        private void UpdateNoiseUI(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            if (noiseFillImage != null)
            {
                noiseFillImage.fillAmount = ratio;
                noiseFillImage.color = ratio >= 0.7f ? SirenRed : AlarmOrange;
            }

            if (noiseValueText != null)
            {
                noiseValueText.text = $"NOISE  {Mathf.RoundToInt(ratio * 100f)}%";
            }
        }

        private void UpdateSirenBanner(bool active)
        {
            if (sirenAlertBanner != null)
            {
                sirenAlertBanner.SetActive(active);
            }
        }

        private void UpdateQuietZoneUI(bool inQuietZone)
        {
            if (quietZoneText != null)
            {
                quietZoneText.gameObject.SetActive(inQuietZone);
            }
        }

        private void HandleEconomyChanged(int _) => RefreshEconomyText();

        private void RefreshEconomyText()
        {
            if (coinsKillsText != null && EconomyManager.Instance != null)
            {
                coinsKillsText.text = $"COINS: {EconomyManager.Instance.Coins}   |   KILLS: {EconomyManager.Instance.TotalKills}";
            }
        }

        private void UpdateObjectiveUI(string header, string detail)
        {
            if (levelHeaderText != null) levelHeaderText.text = header;
            if (objectiveDetailText != null) objectiveDetailText.text = detail;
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
            if (stationPromptText != null)
                stationPromptText.gameObject.SetActive(nearStation);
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

            if (crosshairRect != null)
            {
                crosshairRect.gameObject.SetActive(false);
            }

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }
        }

        /// <summary>
        /// Reloads the active prototype corridor scene for a fresh test run.
        /// </summary>
        public void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
