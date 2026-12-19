using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Generates lightweight procedural AudioClips at runtime so weapons, melee swings,
    /// and the Alarm-Clock Decoy have immediate audio feedback even before external SFX
    /// packs are imported. Any custom AudioClip assigned in WeaponData overrides these.
    /// </summary>
    public static class ProceduralSfx
    {
        private static AudioClip _pistolClip;
        private static AudioClip _smgClip;
        private static AudioClip _rifleClip;
        private static AudioClip _meleeClip;
        private static AudioClip _alarmClip;
        private static AudioClip _sirenClip;
        private static AudioClip _screamClip;

        public static AudioClip GetGunshot(float pitchProfile = 1f)
        {
            if (pitchProfile >= 1.2f)
                return _smgClip ?? (_smgClip = BuildGunshot("SFX_SMG", 0.11f, 220f, 0.7f));
            if (pitchProfile <= 0.85f)
                return _rifleClip ?? (_rifleClip = BuildGunshot("SFX_Rifle", 0.20f, 110f, 0.95f));
            return _pistolClip ?? (_pistolClip = BuildGunshot("SFX_Pistol", 0.15f, 160f, 0.82f));
        }

        public static AudioClip GetMeleeSwing()
        {
            return _meleeClip ?? (_meleeClip = BuildWhoosh("SFX_MeleeBat", 0.18f));
        }

        public static AudioClip GetAlarmRing()
        {
            return _alarmClip ?? (_alarmClip = BuildAlarmRing("SFX_AlarmClock", 0.65f));
        }

        public static AudioClip GetSirenAlarm()
        {
            return _sirenClip ?? (_sirenClip = BuildSirenWail("SFX_CampusSiren", 1.5f));
        }

        public static AudioClip GetZombieScream()
        {
            return _screamClip ?? (_screamClip = BuildScream("SFX_Screamer", 0.9f));
        }

        private static AudioClip BuildGunshot(string name, float duration, float bassHz, float gain)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * (28f / Mathf.Max(0.08f, duration) * 0.15f));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thump = Mathf.Sin(2f * Mathf.PI * bassHz * t * Mathf.Exp(-t * 14f));
                data[i] = Mathf.Clamp((noise * 0.65f + thump * 0.55f) * env * gain, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildWhoosh(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(42);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float norm = t / duration;
                float env = Mathf.Sin(norm * Mathf.PI) * 0.65f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.12f);
                data[i] = Mathf.Clamp(lp * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildAlarmRing(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float pulse = Mathf.Sin(2f * Mathf.PI * 16f * t) > 0f ? 1f : 0.25f;
                float bell = Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.35f;
                float fade = 1f - (t / duration) * 0.3f;
                data[i] = Mathf.Clamp(bell * pulse * fade * 0.55f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildSirenWail(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float sweep = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (t / duration));
                float freq = Mathf.Lerp(420f, 880f, sweep);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin((t / duration) * Mathf.PI);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2f) * 0.2f) * env * 0.45f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildScream(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(99);
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float freq = Mathf.Lerp(620f, 980f, Mathf.Sin((t / duration) * Mathf.PI)) + Mathf.Sin(t * 70f) * 45f;
                phase += 2f * Mathf.PI * freq / sampleRate;
                float rasp = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                float env = Mathf.Sin((t / duration) * Mathf.PI);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.6f + rasp) * env * 0.5f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
