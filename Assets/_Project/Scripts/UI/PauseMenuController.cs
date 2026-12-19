using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// In-game Pause Menu toggled with [ESC].
    /// Integrates seamlessly with SettingsUIController, ShopUIController, and MainMenu navigation.
    /// </summary>
    public class PauseMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;

        private SettingsUIController _settingsUI;
        private ShopUIController _shopUI;
        private Health _playerHealth;
        private bool _isPaused;

        public bool IsPaused => _isPaused;

        private void Awake()
        {
            if (pausePanel != null) pausePanel.SetActive(false);

            _settingsUI = GetComponent<SettingsUIController>();
            _shopUI = GetComponent<ShopUIController>();

            if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettingsFromPause);
            if (shopButton != null) shopButton.onClick.AddListener(OpenShopFromPause);
            if (restartButton != null) restartButton.onClick.AddListener(RestartLevel);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _playerHealth = p.GetComponent<Health>();

            if (_settingsUI == null) _settingsUI = GetComponent<SettingsUIController>();
            if (_settingsUI != null)
            {
                var white = pausePanel != null ? pausePanel.GetComponent<Image>()?.sprite : null;
                _settingsUI.BuildUI(transform, white, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                _settingsUI.OnClosed += HandleSettingsClosed;
            }
        }

        private void OnDestroy()
        {
            if (_settingsUI != null) _settingsUI.OnClosed -= HandleSettingsClosed;
        }

        private void Update()
        {
            if (_playerHealth != null && _playerHealth.IsDead) return;
            if (LevelManager.Instance != null && LevelManager.Instance.IsLevelComplete) return;
            if (_shopUI != null && _shopUI.IsOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_settingsUI != null && _settingsUI.IsOpen)
                {
                    _settingsUI.Close();
                }
                else if (_isPaused)
                {
                    Resume();
                }
                else
                {
                    Pause();
                }
            }
        }

        public void Pause()
        {
            _isPaused = true;
            if (pausePanel != null) pausePanel.SetActive(true);
            Time.timeScale = 0f;
            FirstPersonController.UnlockCursor();
        }

        public void Resume()
        {
            _isPaused = false;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (_settingsUI != null && _settingsUI.IsOpen) _settingsUI.Close();
            Time.timeScale = 1f;
            FirstPersonController.LockCursor();
        }

        private void OpenSettingsFromPause()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            _settingsUI?.Open();
        }

        private void HandleSettingsClosed()
        {
            if (_isPaused && pausePanel != null)
                pausePanel.SetActive(true);
        }

        private void OpenShopFromPause()
        {
            _isPaused = false;
            if (pausePanel != null) pausePanel.SetActive(false);
            _shopUI?.OpenShop();
        }

        private void RestartLevel()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            FirstPersonController.UnlockCursor();
            SceneManager.LoadScene("MainMenu");
        }
    }
}
