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
        private static AudioClip _zombieAttackClip;
        private static AudioClip _zombieHitClip;
        private static AudioClip _zombieGroanClip;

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

        public static AudioClip GetZombieAttackGrowl()
        {
            return _zombieAttackClip ?? (_zombieAttackClip = BuildZombieAttackGrowl("SFX_ZombieAttack", 0.44f));
        }

        public static AudioClip GetZombieHitImpact()
        {
            return _zombieHitClip ?? (_zombieHitClip = BuildZombieHitImpact("SFX_ZombieHit", 0.22f));
        }

        public static AudioClip GetZombieAmbientGroan()
        {
            return _zombieGroanClip ?? (_zombieGroanClip = BuildZombieGroan("SFX_ZombieGroan", 0.78f));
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
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float norm = t / duration;
                // Muffled distant campus emergency horn (warm low-mid two-tone horror klaxon, never piercing!)
                float freq = norm < 0.5f ? Mathf.Lerp(260f, 340f, norm * 2f) : Mathf.Lerp(340f, 220f, (norm - 0.5f) * 2f);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float horn = Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 1.5f) * 0.18f;
                float env = Mathf.Sin(norm * Mathf.PI);
                lp = Mathf.Lerp(lp, horn * env * 0.36f, 0.25f);
                data[i] = Mathf.Clamp(lp, -1f, 1f);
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
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float norm = t / duration;
                // Eerie muffled ghostly wail (filtered breathy formant, no shrill high sine beep!)
                float freq = Mathf.Lerp(310f, 440f, Mathf.Sin(norm * Mathf.PI));
                phase += 2f * Mathf.PI * freq / sampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = Mathf.Lerp(lp1, white, 0.18f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.05f);
                float breath = (lp1 - lp2) * 1.1f;
                float env = Mathf.Sin(norm * Mathf.PI);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.32f + breath) * env * 0.42f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildZombieAttackGrowl(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(137);

            // Organic breathy horror hiss + low guttural chest thump (no metallic FM buzz!)
            float lp1 = 0f, lp2 = 0f, hpPrev = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float norm = t / duration;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Band-pass filtered raspy breath (sounds like a gritty animalistic snarl/hiss)
                lp1 = Mathf.Lerp(lp1, white, 0.22f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.06f);
                float breathyHiss = lp1 - lp2;

                // Subtle deep chest rumble dropping smoothly from 92Hz -> 58Hz
                float freq = Mathf.Lerp(92f, 58f, norm);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float rumble = Mathf.Sin(phase) * 0.45f + Mathf.Sin(phase * 2f) * 0.15f;

                // Crisp attack swell fading naturally out
                float attackEnv = Mathf.Clamp01(norm / 0.12f);
                float decayEnv = Mathf.Pow(1f - norm, 1.35f);
                float env = attackEnv * decayEnv;

                float sample = (breathyHiss * 1.45f + rumble * 0.38f) * env * 0.72f;
                // Gentle smoothing to eliminate any harsh aliasing clicks
                hpPrev = Mathf.Lerp(hpPrev, sample, 0.45f);
                data[i] = Mathf.Clamp(hpPrev, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildZombieHitImpact(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(211);

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 18f);
                float thump = Mathf.Sin(2f * Mathf.PI * 105f * t * Mathf.Exp(-t * 10f));
                float slash = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 28f);
                data[i] = Mathf.Clamp((thump * 0.72f + slash * 0.55f) * env * 0.92f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildZombieGroan(string name, float duration)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(307);
            float phase = 0f;
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float norm = t / duration;
                // Soft low hollow breath + faint distant moan (eerie, subtle, never weird/buzzy)
                float freq = Mathf.Lerp(88f, 64f, norm);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float hum = Mathf.Sin(phase) * 0.35f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = Mathf.Lerp(lp1, white, 0.11f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.03f);
                float breath = (lp1 - lp2) * 1.25f;
                float env = Mathf.Sin(norm * Mathf.PI);
                data[i] = Mathf.Clamp((hum + breath) * env * 0.34f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
