using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SilentSemester.Systems.Persistence;
using UnityEngine;
using UnityEngine.Networking;

namespace SilentSemester.Systems.Online
{
    [Serializable]
    public class LeaderboardEntry
    {
        public string playerName;
        public int score;
        public int kills;
        public int levelsCleared;
        public string timestamp;
    }

    [Serializable]
    public class LeaderboardListWrapper
    {
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    }

    /// <summary>
    /// Task 9 — Online Survival Leaderboard via UnityWebRequest (CG223 Rubric Section 5.3)
    /// with seamless Offline Fallback.
    /// - Supports Firebase Realtime Database REST endpoint (e.g. https://your-db.firebaseio.com/leaderboard.json)
    ///   or any JSON REST API with zero external SDK dependencies.
    /// - Always persists personal bests locally in PlayerPrefs.
    /// - When offline or unreachable, gracefully displays local records with a clear status message.
    /// </summary>
    public class OnlineLeaderboardService : MonoBehaviour
    {
        public static OnlineLeaderboardService Instance { get; private set; }

        [Header("REST / Firebase Endpoint (Optional)")]
        [Tooltip("Paste a Firebase Realtime Database REST URL (ending in /leaderboard.json) or leave blank to use Offline Mode cleanly.")]
        [SerializeField] private string restEndpointUrl = "";

        [SerializeField] private int timeoutSeconds = 4;

        public bool LastFetchWasOnline { get; private set; }
        public string LastStatusMessage { get; private set; } = "Checking connection...";
        public List<LeaderboardEntry> CachedEntries { get; private set; } = new List<LeaderboardEntry>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (GetComponents<MonoBehaviour>().Length <= 1) Destroy(gameObject);
                else Destroy(this);
                return;
            }
            Instance = this;
            if (GetComponents<MonoBehaviour>().Length <= 1)
                DontDestroyOnLoad(gameObject);
            LoadLocalEntries();
        }

        /// <summary>
        /// Saves a run score locally immediately, then attempts to POST it to the online REST endpoint if available.
        /// </summary>
        public void SubmitScore(string playerName, int score, int kills, int levelsCleared, Action<bool, string> onDone = null)
        {
            var entry = new LeaderboardEntry
            {
                playerName = string.IsNullOrWhiteSpace(playerName) ? SaveManager.PlayerName : playerName.Trim(),
                score = Mathf.Max(0, score),
                kills = Mathf.Max(0, kills),
                levelsCleared = Mathf.Clamp(levelsCleared, 0, 10),
                timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd")
            };

            AddAndSaveLocalEntry(entry);
            StartCoroutine(SubmitRoutine(entry, onDone));
        }

        /// <summary>
        /// Fetches Top 10 scores from the REST API; falls back cleanly to local PlayerPrefs records if offline.
        /// </summary>
        public void FetchTopScores(Action<List<LeaderboardEntry>, bool, string> onComplete)
        {
            StartCoroutine(FetchRoutine(onComplete));
        }

        private IEnumerator SubmitRoutine(LeaderboardEntry entry, Action<bool, string> onDone)
        {
            if (string.IsNullOrWhiteSpace(restEndpointUrl) || Application.internetReachability == NetworkReachability.NotReachable)
            {
                LastFetchWasOnline = false;
                LastStatusMessage = "OFFLINE MODE — Score saved locally on this device.";
                onDone?.Invoke(false, LastStatusMessage);
                yield break;
            }

            string json = JsonUtility.ToJson(entry);
            using (var req = new UnityWebRequest(restEndpointUrl, UnityWebRequest.kHttpVerbPOST))
            {
                byte[] body = Encoding.UTF8.GetBytes(json);
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = timeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    LastFetchWasOnline = true;
                    LastStatusMessage = "ONLINE — Score synced to Global Campus Leaderboard.";
                    onDone?.Invoke(true, LastStatusMessage);
                }
                else
                {
                    LastFetchWasOnline = false;
                    LastStatusMessage = "OFFLINE MODE — Server unreachable; score saved locally.";
                    onDone?.Invoke(false, LastStatusMessage);
                }
            }
        }

        private IEnumerator FetchRoutine(Action<List<LeaderboardEntry>, bool, string> onComplete)
        {
            LoadLocalEntries();

            if (string.IsNullOrWhiteSpace(restEndpointUrl) || Application.internetReachability == NetworkReachability.NotReachable)
            {
                LastFetchWasOnline = false;
                LastStatusMessage = "OFFLINE MODE — Showing local campus records (connect to sync).";
                onComplete?.Invoke(CachedEntries, false, LastStatusMessage);
                yield break;
            }

            using (var req = UnityWebRequest.Get(restEndpointUrl))
            {
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(req.downloadHandler.text))
                {
                    var parsed = TryParseEntries(req.downloadHandler.text);
                    if (parsed.Count > 0)
                    {
                        CachedEntries = SortAndTrimTop10(parsed);
                        LastFetchWasOnline = true;
                        LastStatusMessage = "ONLINE — Global Campus Top 10 Live";
                        onComplete?.Invoke(CachedEntries, true, LastStatusMessage);
                        yield break;
                    }
                }

                LastFetchWasOnline = false;
                LastStatusMessage = "OFFLINE MODE — Service unavailable; showing local campus records.";
                onComplete?.Invoke(CachedEntries, false, LastStatusMessage);
            }
        }

        private void LoadLocalEntries()
        {
            string raw = SaveManager.LocalLeaderboardJson;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    var wrapper = JsonUtility.FromJson<LeaderboardListWrapper>(raw);
                    if (wrapper != null && wrapper.entries != null && wrapper.entries.Count > 0)
                    {
                        CachedEntries = SortAndTrimTop10(wrapper.entries);
                        return;
                    }
                }
                catch { /* safely fall back to defaults */ }
            }

            // Seed default campus benchmark records so the board is never blank on first launch
            CachedEntries = new List<LeaderboardEntry>
            {
                new LeaderboardEntry { playerName = "Proctor_Slayer", score = 1850, kills = 84, levelsCleared = 10, timestamp = "Campus Record" },
                new LeaderboardEntry { playerName = "Library_Ghost",  score = 1240, kills = 52, levelsCleared = 6,  timestamp = "Campus Record" },
                new LeaderboardEntry { playerName = "Hostel_Runner",  score = 680,  kills = 26, levelsCleared = 3,  timestamp = "Campus Record" }
            };
        }

        private void AddAndSaveLocalEntry(LeaderboardEntry entry)
        {
            LoadLocalEntries();
            CachedEntries.Add(entry);
            CachedEntries = SortAndTrimTop10(CachedEntries);
            var wrapper = new LeaderboardListWrapper { entries = CachedEntries };
            SaveManager.LocalLeaderboardJson = JsonUtility.ToJson(wrapper);
        }

        private static List<LeaderboardEntry> SortAndTrimTop10(List<LeaderboardEntry> list)
        {
            list.Sort((a, b) => b.score.CompareTo(a.score));
            if (list.Count > 10) list.RemoveRange(10, list.Count - 10);
            return list;
        }

        private static List<LeaderboardEntry> TryParseEntries(string json)
        {
            var results = new List<LeaderboardEntry>();
            if (string.IsNullOrWhiteSpace(json)) return results;

            // 1. Standard wrapper format: { "entries": [ ... ] }
            try
            {
                var direct = JsonUtility.FromJson<LeaderboardListWrapper>(json);
                if (direct != null && direct.entries != null && direct.entries.Count > 0)
                    return direct.entries;
            }
            catch { /* try Firebase keyed-object format below */ }

            // 2. Firebase Realtime Database POST format: { "-Nkey1": { "playerName": ..., "score": ... }, ... }
            try
            {
                int i = 0;
                int len = json.Length;
                int depth = 0;
                int objStart = -1;
                while (i < len)
                {
                    char ch = json[i];
                    if (ch == '{')
                    {
                        depth++;
                        if (depth == 2) objStart = i;
                    }
                    else if (ch == '}')
                    {
                        if (depth == 2 && objStart >= 0)
                        {
                            string slice = json.Substring(objStart, i - objStart + 1);
                            var entry = JsonUtility.FromJson<LeaderboardEntry>(slice);
                            if (entry != null && !string.IsNullOrEmpty(entry.playerName))
                                results.Add(entry);
                            objStart = -1;
                        }
                        depth--;
                    }
                    i++;
                }
            }
            catch { /* safely fall back to offline records */ }

            return results;
        }
    }
}
