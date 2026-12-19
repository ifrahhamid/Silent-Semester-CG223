using SilentSemester.Systems.Persistence;
using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Persistent audio manager generating an atmospheric dark campus ambient drone
    /// and applying Master / Music / SFX volumes live from PlayerPrefs Settings.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private AudioSource _musicSource;
        private AudioSource _sfxSource;

        public float EffectiveSfxVolume => SaveManager.MasterVolume * SaveManager.SfxVolume;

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

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.clip = BuildCampusAmbienceDrone();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;

            ApplySavedVolumes();
            _musicSource.Play();
        }

        public void ApplySavedVolumes()
        {
            AudioListener.volume = SaveManager.MasterVolume;
            if (_musicSource != null)
                _musicSource.volume = SaveManager.MusicVolume * 0.45f;
            if (_sfxSource != null)
                _sfxSource.volume = SaveManager.SfxVolume;
        }

        public void PlayUiClick()
        {
            if (_sfxSource != null)
                _sfxSource.PlayOneShot(ProceduralSfx.GetMeleeSwing(), 0.25f * SaveManager.SfxVolume);
        }

        public void PlayPickupSfx(Economy.PickupKind kind)
        {
            if (_sfxSource == null) return;
            AudioClip clip = kind switch
            {
                Economy.PickupKind.Coin => ProceduralSfx.GetCoinPickup(),
                Economy.PickupKind.AmmoBox => ProceduralSfx.GetReloadFinish(),
                Economy.PickupKind.Fuse => ProceduralSfx.GetFusePickup(),
                _ => ProceduralSfx.GetMedkitPickup()
            };
            _sfxSource.PlayOneShot(clip, 0.72f * SaveManager.SfxVolume);
        }

        public void PlayOneShotSfx(AudioClip clip, float volumeScale = 1f)
        {
            if (_sfxSource != null && clip != null)
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale) * SaveManager.SfxVolume);
        }

        private static AudioClip BuildCampusAmbienceDrone()
        {
            const int sampleRate = 22050;
            const float duration = 6.0f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(515);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                // Gentle filtered midnight wind outside campus (clean, atmospheric, zero annoying buzz!)
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = Mathf.Lerp(lp1, white, 0.035f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.012f);
                float wind = (lp1 - lp2) * 1.4f;
                float gust = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * (t / duration));
                data[i] = Mathf.Clamp(wind * gust * 0.28f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("BGM_NightCampusWind", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
