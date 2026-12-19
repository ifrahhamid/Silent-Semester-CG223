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
        private static AudioClip _reloadStartClip;
        private static AudioClip _reloadFinishClip;
        private static AudioClip _dryFireClip;
        private static AudioClip _headshotClip;
        private static AudioClip _batHitClip;
        private static AudioClip _coinClip;
        private static AudioClip _medkitClip;
        private static AudioClip _fuseClip;
        private static AudioClip _playerHurtClip;
        private static AudioClip _playerDeathClip;
        private static AudioClip _stepTileClip;
        private static AudioClip _stepCarpetClip;
        private static AudioClip _stepWoodClip;
        private static AudioClip _zombieStepClip;
        private static AudioClip _doorCreakClip;
        private static AudioClip _bossSlamClip;
        private static AudioClip _runnerHeavyHitClip;
        private static AudioClip _toxicSporeBurstClip;
        private static AudioClip _distantBangClip;
        private static AudioClip _electricalBuzzClip;
        private static AudioClip _distantFootstepsClip;

        public static AudioClip GetReloadStart() => _reloadStartClip ?? (_reloadStartClip = BuildMetallicClick("SFX_ReloadStart", 0.14f, 520f, 340f));
        public static AudioClip GetReloadFinish() => _reloadFinishClip ?? (_reloadFinishClip = BuildMetallicClick("SFX_ReloadFinish", 0.16f, 680f, 940f));
        public static AudioClip GetDryFireClick() => _dryFireClip ?? (_dryFireClip = BuildMetallicClick("SFX_DryFire", 0.06f, 1100f, 820f));
        public static AudioClip GetHeadshotPop() => _headshotClip ?? (_headshotClip = BuildHeadshotPop("SFX_HeadshotPop", 0.14f));
        public static AudioClip GetBatImpact() => _batHitClip ?? (_batHitClip = BuildThump("SFX_BatHit", 0.18f, 145f, 0.85f));
        public static AudioClip GetCoinPickup() => _coinClip ?? (_coinClip = BuildTonePair("SFX_Coin", 0.16f, 980f, 1480f, 0.45f));
        public static AudioClip GetMedkitPickup() => _medkitClip ?? (_medkitClip = BuildTonePair("SFX_Medkit", 0.24f, 440f, 660f, 0.48f));
        public static AudioClip GetFusePickup() => _fuseClip ?? (_fuseClip = BuildTonePair("SFX_Fuse", 0.28f, 320f, 760f, 0.55f));
        public static AudioClip GetPlayerHurt() => _playerHurtClip ?? (_playerHurtClip = BuildPlayerHurt("SFX_PlayerHurt", 0.24f));
        public static AudioClip GetPlayerDeath() => _playerDeathClip ?? (_playerDeathClip = BuildPlayerHurt("SFX_PlayerDeath", 0.65f));
        public static AudioClip GetDoorCreak() => _doorCreakClip ?? (_doorCreakClip = BuildDoorCreak("SFX_DoorCreak", 0.34f));
        public static AudioClip GetBossSlam() => _bossSlamClip ?? (_bossSlamClip = BuildThump("SFX_BossSlam", 0.55f, 68f, 0.98f));
        public static AudioClip GetRunnerHeavyHit() => _runnerHeavyHitClip ?? (_runnerHeavyHitClip = BuildThump("SFX_RunnerHeavyHit", 0.34f, 88f, 0.96f));
        public static AudioClip GetToxicSporeBurst() => _toxicSporeBurstClip ?? (_toxicSporeBurstClip = BuildToxicBurst("SFX_ToxicSporeBurst", 0.72f));
        public static AudioClip GetDistantDoorBang() => _distantBangClip ?? (_distantBangClip = BuildDistantDoorBang("SFX_DistantDoorBang", 0.95f));
        public static AudioClip GetElectricalBuzz() => _electricalBuzzClip ?? (_electricalBuzzClip = BuildElectricalBuzz("SFX_ElectricalBuzz", 0.85f));
        public static AudioClip GetDistantFootsteps() => _distantFootstepsClip ?? (_distantFootstepsClip = BuildDistantFootsteps("SFX_DistantSteps", 1.15f));
        public static AudioClip GetZombieFootstep() => _zombieStepClip ?? (_zombieStepClip = BuildFootstep("SFX_ZombieStep", 0.11f, 0.12f, 95f, 0.32f));

        public static AudioClip GetFootstep(string surfaceHint)
        {
            if (!string.IsNullOrEmpty(surfaceHint))
            {
                if (surfaceHint.Contains("Carpet"))
                    return _stepCarpetClip ?? (_stepCarpetClip = BuildFootstep("SFX_StepCarpet", 0.09f, 0.08f, 85f, 0.28f));
                if (surfaceHint.Contains("Wood") || surfaceHint.Contains("Stage"))
                    return _stepWoodClip ?? (_stepWoodClip = BuildFootstep("SFX_StepWood", 0.10f, 0.18f, 155f, 0.40f));
            }
            return _stepTileClip ?? (_stepTileClip = BuildFootstep("SFX_StepTile", 0.085f, 0.26f, 210f, 0.38f));
        }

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

        private static AudioClip BuildMetallicClick(string name, float duration, float f0, float f1)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = t / duration;
                float f = Mathf.Lerp(f0, f1, norm);
                float env = Mathf.Exp(-t * 26f);
                float clack = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.45f;
                data[i] = Mathf.Clamp(clack * env * 0.7f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildHeadshotPop(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(777);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 28f);
                float crunch = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                float ping = Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 195f * t) * 0.55f;
                data[i] = Mathf.Clamp((crunch + ping) * env * 0.85f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildThump(string name, float duration, float bassHz, float gain)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * (6.5f / Mathf.Max(0.12f, duration)));
                float boom = Mathf.Sin(2f * Mathf.PI * bassHz * t * Mathf.Exp(-t * 4.5f));
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.16f);
                data[i] = Mathf.Clamp((boom * 0.78f + lp * 0.42f) * env * gain, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildTonePair(string name, float duration, float hzA, float hzB, float gain)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = t / duration;
                float f = norm < 0.45f ? hzA : hzB;
                float env = Mathf.Sin(norm * Mathf.PI) * Mathf.Exp(-t * 4f);
                data[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * f * t) * env * gain, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildPlayerHurt(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = t / duration;
                float f = Mathf.Lerp(155f, 88f, norm);
                phase += 2f * Mathf.PI * f / sr;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.2f);
                float env = Mathf.Clamp01(norm / 0.1f) * Mathf.Pow(1f - norm, 1.4f);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.55f + lp * 0.45f) * env * 0.85f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildFootstep(string name, float duration, float crispness, float bassHz, float gain)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 32f);
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), crispness);
                float thud = Mathf.Sin(2f * Mathf.PI * bassHz * t * Mathf.Exp(-t * 16f));
                data[i] = Mathf.Clamp((lp * 0.72f + thud * 0.45f) * env * gain, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildDoorCreak(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(419);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = t / duration;
                float f = Mathf.Lerp(210f, 340f, Mathf.Sin(norm * Mathf.PI)) + Mathf.Sin(t * 42f) * 18f;
                phase += 2f * Mathf.PI * f / sr;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.14f);
                float env = Mathf.Sin(norm * Mathf.PI);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.25f + lp * 0.35f) * env * 0.42f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildToxicBurst(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(7331);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float norm = t / duration;
                // Wet sub-bass rupture + pressurized acidic spore hiss
                float pop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 44f, norm) * t) * Mathf.Exp(-t * 14f);
                float f = Mathf.Lerp(540f, 190f, norm) + Mathf.Sin(t * 68f) * 32f;
                phase += 2f * Mathf.PI * f / sr;
                float rawNoise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, rawNoise, 0.28f);
                float hissEnv = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 3.8f);
                float sample = pop * 0.65f + (lp * 0.55f + Mathf.Sin(phase) * 0.18f) * hissEnv;
                data[i] = Mathf.Clamp(sample * 0.92f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildDistantDoorBang(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(8812);
            float[] hits = { 0.04f, 0.34f, 0.60f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float s = 0f;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.14f);
                for (int h = 0; h < hits.Length; h++)
                {
                    float dt = t - hits[h];
                    if (dt < 0f || dt > 0.25f) continue;
                    float env = Mathf.Exp(-dt * 18f);
                    float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(92f, 46f, dt * 4f) * dt);
                    s += (thud * 0.72f + lp * 0.35f) * env * (h == 2 ? 0.55f : 0.88f);
                }
                data[i] = Mathf.Clamp(s * 0.75f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildElectricalBuzz(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(6060);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float fade = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                float hum = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.25f;
                float crackle = (rng.NextDouble() > 0.985) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.85f : 0f;
                data[i] = Mathf.Clamp((hum + crackle) * fade * 0.36f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildDistantFootsteps(string name, float duration)
        {
            const int sr = 22050;
            int n = Mathf.CeilToInt(sr * duration);
            float[] data = new float[n];
            var rng = new System.Random(3141);
            float[] steps = { 0.05f, 0.42f, 0.80f };
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float s = 0f;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.16f);
                for (int k = 0; k < steps.Length; k++)
                {
                    float dt = t - steps[k];
                    if (dt < 0f || dt > 0.14f) continue;
                    float env = Mathf.Exp(-dt * 28f);
                    float thud = Mathf.Sin(2f * Mathf.PI * 115f * dt * Mathf.Exp(-dt * 12f));
                    s += (thud * 0.55f + lp * 0.48f) * env * (0.65f - k * 0.12f);
                }
                data[i] = Mathf.Clamp(s * 0.65f, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
