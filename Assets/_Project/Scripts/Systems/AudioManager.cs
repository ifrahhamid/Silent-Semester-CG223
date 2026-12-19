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

        private static AudioClip BuildCampusAmbienceDrone()
        {
            const int sampleRate = 22050;
            const float duration = 4.0f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                // Seamless looping dark low-frequency nighttime campus wind/hum
                float low = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.30f;
                float fifth = Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.16f;
                float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                data[i] = Mathf.Clamp((low + fifth) * swell * 0.4f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("BGM_NightCampusDrone", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
