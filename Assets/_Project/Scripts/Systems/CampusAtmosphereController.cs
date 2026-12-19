using System.Collections.Generic;
using SilentSemester.Enemies;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Spawning;
using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Adds CoD-Zombies-inspired environmental campus horror atmosphere with zero per-frame allocations:
    /// - Flickers ceiling lights inside rooms that just spawned zombies or currently hold roaming zombies.
    /// - Plays occasional muffled 3D distant groans from dark side rooms so the campus feels truly infected.
    /// - Shifts interior lighting into a tense pulsing emergency red tint during Campus Siren events.
    /// </summary>
    public class CampusAtmosphereController : MonoBehaviour
    {
        private struct RoomLightCache
        {
            public RoomSpawnPoint Room;
            public Light RoomLight;
            public float BaseIntensity;
            public Color BaseColor;
            public float FlickerUntil;
            public AudioSource RoomAudio;
        }

        private readonly List<RoomLightCache> _roomCaches = new List<RoomLightCache>(8);
        private readonly List<(Light light, Color baseColor, float baseIntensity)> _hallLights = new List<(Light, Color, float)>(16);

        private bool _sirenEmergencyActive;
        private float _nextDistantGroanTime;
        private float _nextHorrorAmbientTime;
        private Transform _player;

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;

            CacheCampusLights();

            if (ZombieRoomSpawner.Instance != null)
                ZombieRoomSpawner.Instance.OnEnemySpawnedFromRoom += HandleEnemySpawnedFromRoom;
            if (SirenSystem.Instance != null)
                SirenSystem.Instance.OnSirenStateChanged += HandleSirenStateChanged;

            _nextDistantGroanTime = Time.time + Random.Range(4.5f, 8.5f);
            _nextHorrorAmbientTime = Time.time + Random.Range(6.0f, 11.5f);
        }

        private void OnDestroy()
        {
            if (ZombieRoomSpawner.Instance != null)
                ZombieRoomSpawner.Instance.OnEnemySpawnedFromRoom -= HandleEnemySpawnedFromRoom;
            if (SirenSystem.Instance != null)
                SirenSystem.Instance.OnSirenStateChanged -= HandleSirenStateChanged;
        }

        private void CacheCampusLights()
        {
            _roomCaches.Clear();
            _hallLights.Clear();

            var spawner = ZombieRoomSpawner.Instance;
            var rooms = spawner != null ? spawner.Rooms : null;
            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // Bind each RoomSpawnPoint to its nearest ceiling fluorescent light + 3D distant groan AudioSource
            if (rooms != null)
            {
                for (int r = 0; r < rooms.Length; r++)
                {
                    var room = rooms[r];
                    if (room == null) continue;

                    Light nearest = null;
                    float bestD = 4.2f;
                    for (int i = 0; i < allLights.Length; i++)
                    {
                        var l = allLights[i];
                        if (l == null || l.type != LightType.Point) continue;
                        if (l.gameObject.name.Contains("Exit") || l.gameObject.name.Contains("Lamp") || l.gameObject.name.Contains("Siren")) continue;
                        float d = Vector2.Distance(
                            new Vector2(l.transform.position.x, l.transform.position.z),
                            new Vector2(room.transform.position.x, room.transform.position.z));
                        if (d < bestD) { bestD = d; nearest = l; }
                    }

                    var src = room.GetComponent<AudioSource>();
                    if (src == null) src = room.gameObject.AddComponent<AudioSource>();
                    src.spatialBlend = 1.0f;
                    src.rolloffMode = AudioRolloffMode.Linear;
                    src.minDistance = 2.5f;
                    src.maxDistance = 22f;
                    src.playOnAwake = false;

                    _roomCaches.Add(new RoomLightCache
                    {
                        Room = room,
                        RoomLight = nearest,
                        BaseIntensity = nearest != null ? nearest.intensity : 0f,
                        BaseColor = nearest != null ? nearest.color : Color.white,
                        FlickerUntil = 0f,
                        RoomAudio = src
                    });
                }
            }

            // Cache hallway fluorescent lights for subtle emergency red pulse during Campus Siren
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type != LightType.Point) continue;
                if (!l.gameObject.name.Contains("Fluorescent")) continue;
                _hallLights.Add((l, l.color, l.intensity));
            }
        }

        private void HandleEnemySpawnedFromRoom(RoomSpawnPoint room, EnemyController enemy)
        {
            if (room == null) return;
            for (int i = 0; i < _roomCaches.Count; i++)
            {
                if (_roomCaches[i].Room == room)
                {
                    var c = _roomCaches[i];
                    c.FlickerUntil = Time.time + 4.5f;
                    _roomCaches[i] = c;

                    // Subtle distant room groan cue when a zombie stirs inside a dark room
                    if (c.RoomAudio != null && SaveManager.SfxVolume > 0.01f)
                    {
                        c.RoomAudio.pitch = Random.Range(0.76f, 0.94f);
                        c.RoomAudio.PlayOneShot(ProceduralSfx.GetZombieAmbientGroan(), 0.34f * SaveManager.SfxVolume);
                    }
                    break;
                }
            }
        }

        private void HandleSirenStateChanged(bool active)
        {
            _sirenEmergencyActive = active;
            if (!active)
            {
                // Restore normal interior fluorescent color cleanly
                for (int i = 0; i < _hallLights.Count; i++)
                {
                    if (_hallLights[i].light != null)
                    {
                        _hallLights[i].light.color = _hallLights[i].baseColor;
                        _hallLights[i].light.intensity = _hallLights[i].baseIntensity;
                    }
                }
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            float t = Time.time;

            // 1. Emergency red pulsing tint across hall fluorescents during active Campus Siren
            if (_sirenEmergencyActive)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7.5f);
                Color emergencyTint = new Color(1.0f, 0.24f, 0.18f);
                for (int i = 0; i < _hallLights.Count; i++)
                {
                    var entry = _hallLights[i];
                    if (entry.light == null) continue;
                    entry.light.color = Color.Lerp(entry.baseColor, emergencyTint, 0.45f + 0.35f * pulse);
                    entry.light.intensity = entry.baseIntensity * (0.75f + 0.35f * pulse);
                }
            }

            // 2. Flicker ceiling lights in rooms that recently spawned zombies
            for (int i = 0; i < _roomCaches.Count; i++)
            {
                var c = _roomCaches[i];
                if (c.RoomLight == null) continue;
                if (t < c.FlickerUntil)
                {
                    float n = Mathf.PerlinNoise(t * 22f, i * 13.7f);
                    c.RoomLight.intensity = n > 0.32f ? c.BaseIntensity * (0.55f + n * 0.65f) : c.BaseIntensity * 0.12f;
                }
                else if (!_sirenEmergencyActive && Mathf.Abs(c.RoomLight.intensity - c.BaseIntensity) > 0.05f)
                {
                    c.RoomLight.intensity = Mathf.Lerp(c.RoomLight.intensity, c.BaseIntensity, Time.deltaTime * 8f);
                }
            }

            // 3. Occasional eerie distant zombie groan from an unoccupied dark campus room
            if (t >= _nextDistantGroanTime && _roomCaches.Count > 0 && EnemyController.ActiveEnemies.Count > 0)
            {
                _nextDistantGroanTime = t + Random.Range(7.5f, 14.0f);
                int idx = Random.Range(0, _roomCaches.Count);
                var chosen = _roomCaches[idx];
                if (chosen.Room != null && chosen.RoomAudio != null &&
                    (_player == null || !chosen.Room.IsPlayerInsideRoom(_player.position)))
                {
                    float vol = 0.26f * SaveManager.SfxVolume;
                    if (vol > 0.005f)
                    {
                        chosen.RoomAudio.pitch = Random.Range(0.72f, 0.92f);
                        chosen.RoomAudio.PlayOneShot(ProceduralSfx.GetZombieAmbientGroan(), vol);
                    }
                }
            }

            // 4. Occasional abandoned-campus horror ambiance (distant door banging, faint footsteps, electrical buzz)
            if (t >= _nextHorrorAmbientTime && _roomCaches.Count > 0)
            {
                _nextHorrorAmbientTime = t + Random.Range(9.5f, 17.5f);
                float vol = SaveManager.SfxVolume;
                if (vol > 0.01f)
                {
                    var chosen = _roomCaches[Random.Range(0, _roomCaches.Count)];
                    if (chosen.RoomAudio != null && (_player == null || chosen.Room == null || !chosen.Room.IsPlayerInsideRoom(_player.position)))
                    {
                        int roll = Random.Range(0, 3);
                        if (roll == 0)
                        {
                            chosen.RoomAudio.pitch = Random.Range(0.84f, 1.06f);
                            chosen.RoomAudio.PlayOneShot(ProceduralSfx.GetDistantDoorBang(), 0.34f * vol);
                        }
                        else if (roll == 1)
                        {
                            chosen.RoomAudio.pitch = Random.Range(0.88f, 1.12f);
                            chosen.RoomAudio.PlayOneShot(ProceduralSfx.GetDistantFootsteps(), 0.28f * vol);
                        }
                        else
                        {
                            chosen.RoomAudio.pitch = Random.Range(0.92f, 1.08f);
                            chosen.RoomAudio.PlayOneShot(ProceduralSfx.GetElectricalBuzz(), 0.22f * vol);
                        }
                    }
                }
            }
        }
    }
}
