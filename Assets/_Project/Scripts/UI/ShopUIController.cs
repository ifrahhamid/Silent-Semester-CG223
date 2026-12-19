using System.Collections.Generic;
using SilentSemester.Combat;
using SilentSemester.Player;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Persistence;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SilentSemester.UI
{
    /// <summary>
    /// Live in-game Upgrade Shop UI powered by UpgradeData and WeaponData ScriptableObjects.
    /// Open with [B] anywhere or [E] near an Upgrade Station. Pauses gameplay, unlocks cursor,
    /// deducts coins, applies stat upgrades live, and persists purchases in PlayerPrefs.
    /// </summary>
    public class ShopUIController : MonoBehaviour
    {
        [Header("Shop Panel References")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Text shopCoinsText;
        [SerializeField] private Transform upgradeRowsContainer;
        [SerializeField] private Button closeButton;

        private readonly List<ShopRowBinding> _rows = new List<ShopRowBinding>();
        private FirstPersonWeapon _playerWeapon;
        private Health _playerHealth;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        private struct ShopRowBinding
        {
            public UpgradeData Upgrade;
            public WeaponData Weapon;
            public Text Label;
            public Button BuyButton;
            public Text ButtonLabel;
        }

        private void Awake()
        {
            if (shopPanel != null) shopPanel.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(CloseShop);
        }

        private void OnEnable()
        {
            UpgradeStationTrigger.OnShopToggleRequested += ToggleShop;
        }

        private void OnDisable()
        {
            UpgradeStationTrigger.OnShopToggleRequested -= ToggleShop;
            if (_isOpen) Time.timeScale = 1f;
        }

        private void Start()
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _playerWeapon = p.GetComponent<FirstPersonWeapon>();
                _playerHealth = p.GetComponent<Health>();
            }
            BuildRows();
        }

        private void Update()
        {
            if (_playerHealth != null && _playerHealth.IsDead)
                return;

            if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
            {
                ToggleShop();
            }
            else if (_isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseShop();
            }
        }

        public void ToggleShop()
        {
            if (_isOpen) CloseShop();
            else OpenShop();
        }

        public void OpenShop()
        {
            if (shopPanel == null) return;
            _isOpen = true;
            shopPanel.SetActive(true);
            Time.timeScale = 0f;
            FirstPersonController.UnlockCursor();
            RefreshUI();
        }

        public void CloseShop()
        {
            if (shopPanel == null) return;
            _isOpen = false;
            shopPanel.SetActive(false);
            Time.timeScale = 1f;
            FirstPersonController.LockCursor();
        }

        private void BuildRows()
        {
            if (upgradeRowsContainer == null) return;

            // Clear any existing children
            for (int i = upgradeRowsContainer.childCount - 1; i >= 0; i--)
                Destroy(upgradeRowsContainer.GetChild(i).gameObject);
            _rows.Clear();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite white = null;
            var anyImg = shopPanel != null ? shopPanel.GetComponent<Image>() : null;
            if (anyImg != null) white = anyImg.sprite;

            float y = -10f;
            if (EconomyManager.Instance != null && EconomyManager.Instance.Upgrades != null)
            {
                foreach (var upg in EconomyManager.Instance.Upgrades)
                {
                    if (upg == null) continue;
                    CreateRow(upg, null, font, white, y);
                    y -= 62f;
                }
            }

            if (_playerWeapon != null && _playerWeapon.Weapons != null)
            {
                foreach (var w in _playerWeapon.Weapons)
                {
                    if (w == null || w.unlockedByDefault) continue;
                    CreateRow(null, w, font, white, y);
                    y -= 62f;
                }
            }

            RefreshUI();
        }

        private void CreateRow(UpgradeData upg, WeaponData wpn, Font font, Sprite sprite, float yOffset)
        {
            var rowGo = new GameObject(upg != null ? "Row_" + upg.upgradeId : "Row_Wpn_" + wpn.weaponId);
            rowGo.transform.SetParent(upgradeRowsContainer, false);
            var rowImg = rowGo.AddComponent<Image>();
            rowImg.sprite = sprite;
            rowImg.color = new Color(0.12f, 0.16f, 0.25f, 0.95f);
            var rt = rowImg.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yOffset);
            rt.sizeDelta = new Vector2(-20f, 52f);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(rowGo.transform, false);
            var lbl = lblGo.AddComponent<Text>();
            lbl.font = font; lbl.fontSize = 19; lbl.fontStyle = FontStyle.Bold;
            lbl.color = new Color(0.95f, 0.91f, 0.85f, 1f);
            lbl.alignment = TextAnchor.MiddleLeft;
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            lbl.rectTransform.offsetMin = new Vector2(16f, 0f);
            lbl.rectTransform.offsetMax = Vector2.zero;

            var btnGo = new GameObject("BuyButton");
            btnGo.transform.SetParent(rowGo.transform, false);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.sprite = sprite;
            btnImg.color = new Color(0.165f, 0.659f, 0.608f, 1f);
            btnImg.rectTransform.anchorMin = new Vector2(0.70f, 0.14f);
            btnImg.rectTransform.anchorMax = new Vector2(0.98f, 0.86f);
            btnImg.rectTransform.offsetMin = Vector2.zero;
            btnImg.rectTransform.offsetMax = Vector2.zero;
            var btn = btnGo.AddComponent<Button>();

            var btGo = new GameObject("BtnText");
            btGo.transform.SetParent(btnGo.transform, false);
            var bt = btGo.AddComponent<Text>();
            bt.font = font; bt.fontSize = 18; bt.fontStyle = FontStyle.Bold;
            bt.color = new Color(0.08f, 0.11f, 0.17f, 1f);
            bt.alignment = TextAnchor.MiddleCenter;
            bt.rectTransform.anchorMin = Vector2.zero;
            bt.rectTransform.anchorMax = Vector2.one;
            bt.rectTransform.offsetMin = Vector2.zero;
            bt.rectTransform.offsetMax = Vector2.zero;

            if (upg != null)
            {
                UpgradeData captured = upg;
                btn.onClick.AddListener(() =>
                {
                    if (EconomyManager.Instance != null && EconomyManager.Instance.TryPurchaseUpgrade(captured))
                        RefreshUI();
                });
            }
            else if (wpn != null)
            {
                WeaponData capturedW = wpn;
                btn.onClick.AddListener(() =>
                {
                    if (EconomyManager.Instance != null && EconomyManager.Instance.TryBuyWeaponUnlock(capturedW))
                        RefreshUI();
                });
            }

            _rows.Add(new ShopRowBinding { Upgrade = upg, Weapon = wpn, Label = lbl, BuyButton = btn, ButtonLabel = bt });
        }

        public void RefreshUI()
        {
            int coins = EconomyManager.Instance != null ? EconomyManager.Instance.Coins : SaveManager.Coins;
            if (shopCoinsText != null)
                shopCoinsText.text = $"COINS: {coins}   |   KILLS: {SaveManager.TotalKills}";

            foreach (var r in _rows)
            {
                if (r.Upgrade != null)
                {
                    int lvl = SaveManager.GetUpgradeLevel(r.Upgrade.upgradeId);
                    int cost = r.Upgrade.GetCostForNextLevel(lvl);
                    r.Label.text = $"{r.Upgrade.displayName}  (Lv {lvl}/{r.Upgrade.maxLevel})";
                    if (cost < 0)
                    {
                        r.ButtonLabel.text = "MAXED";
                        r.BuyButton.interactable = false;
                    }
                    else
                    {
                        r.ButtonLabel.text = $"BUY  {cost}c";
                        r.BuyButton.interactable = coins >= cost;
                    }
                }
                else if (r.Weapon != null)
                {
                    int curLevel = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                        ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                        : SaveManager.SelectedLevelNumber;
                    bool tierLocked = curLevel < r.Weapon.minUnlockLevel;
                    bool unlocked = SaveManager.IsWeaponUnlocked(r.Weapon.weaponId, r.Weapon.unlockedByDefault);
                    r.Label.text = $"Weapon: {r.Weapon.displayName}";
                    if (tierLocked)
                    {
                        r.ButtonLabel.text = $"LVL {r.Weapon.minUnlockLevel}+";
                        r.BuyButton.interactable = false;
                    }
                    else if (unlocked)
                    {
                        r.ButtonLabel.text = "UNLOCKED";
                        r.BuyButton.interactable = false;
                    }
                    else
                    {
                        r.ButtonLabel.text = $"UNLOCK  {r.Weapon.unlockCost}c";
                        r.BuyButton.interactable = coins >= r.Weapon.unlockCost;
                    }
                }
            }
        }
    }
}
