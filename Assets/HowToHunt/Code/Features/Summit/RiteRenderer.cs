using HowToHunt.Core;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Summit
{
    /// <summary>
    /// What everyone sees and hears of the Yeti's rite: the runes on the pyramid and pillars glowing brighter phase after
    /// phase, the Yeti's heart blazing while a trap holds it, blocks of ice forming and falling (their shadows grow under
    /// them), frost spreading then bursting into ice, the jaw traps, the storm rising round the summit, war drums (and
    /// low horns from the second phase), and the roars, howls and cracks of each moment. Pooled; no allocation per frame.
    /// </summary>
    public sealed class RiteRenderer : MonoBehaviour
    {
        public static readonly FloatCvar MusicVolume = new FloatCvar("cl_rite_music", 0.5f, "Volume of the drums and horns during the Yeti's fight (0 = none).", CvarFlags.Archive, 0f, 1f);

        private const float NearArena = 160f, CueRange = 220f, StormFog = 75f;
        private const int Voices = 10, TeethPerTrap = 8, SpikesPerZone = 7, ShardCount = 64, ShardsPerBurst = 8;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color RuneDim = new Color(0.05f, 0.12f, 0.2f), RuneBright = new Color(0.45f, 0.85f, 1f), RuneHot = new Color(0.85f, 0.97f, 1f);
        private static readonly Color IceTint = new Color(0.72f, 0.9f, 1f), ShadowTint = new Color(0.05f, 0.1f, 0.2f, 0f), FrostTint = new Color(0.75f, 0.92f, 1f, 0f);
        private static readonly Color SteelTint = new Color(0.22f, 0.23f, 0.25f), HeartTint = new Color(0.55f, 0.95f, 1f);

        private struct DropView { public Transform Block, Shadow; public Renderer ShadowR; public float Spin; }
        private struct ZoneView { public Transform Ring; public Renderer RingR; public Transform[] Spikes; }
        private struct TrapModel { public Transform Root; public Transform[] Teeth; }
        private struct Shard { public Transform Tf; public Vector3 Velocity; public float Life, MaxLife, Size; }

        private Material _glow, _ghost, _ice, _steel;
        private Mesh _cube, _disc;
        private MaterialPropertyBlock _block;
        private readonly DropView[] _drops = new DropView[RiteHazards.Drops.Length];
        private readonly ZoneView[] _zones = new ZoneView[RiteHazards.Zones.Length];
        private readonly TrapModel[] _traps = new TrapModel[8];
        private readonly Shard[] _shards = new Shard[ShardCount];
        private int _nextShard;
        private Transform _heart;
        private Light _heartLight;
        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private int _nextVoice;
        private AudioSource _drums, _horns, _victory;
        private AudioClip _iceFall, _shatter, _snap, _charge, _howl, _roar, _rumble, _whoosh, _land;
        private Color _shownRune = new Color(-1f, 0f, 0f);
        private float _rune;
        private bool _ownsStorm;

        private void Awake()
        {
            _glow = Resources.Load<Material>("FX/M_Fire");
            _ghost = Resources.Load<Material>("FX/M_Plasma");
            _ice = Resources.Load<Material>("FX/M_Gib");
            _steel = Resources.Load<Material>("FX/M_Smoke");
            _block = new MaterialPropertyBlock();
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _disc = cyl.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cyl);

            for (int i = 0; i < _drops.Length; i++)
            {
                _drops[i].Block = Part("Ice Block", _cube, _ice, IceTint, true);
                _drops[i].Shadow = Part("Ice Shadow", _disc, _ghost, ShadowTint, false);
                _drops[i].ShadowR = _drops[i].Shadow.GetComponent<Renderer>();
                _drops[i].Block.gameObject.SetActive(false);
                _drops[i].Shadow.gameObject.SetActive(false);
            }
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i].Ring = Part("Frost", _disc, _ghost, FrostTint, false);
                _zones[i].RingR = _zones[i].Ring.GetComponent<Renderer>();
                _zones[i].Ring.gameObject.SetActive(false);
                _zones[i].Spikes = new Transform[SpikesPerZone];
                for (int k = 0; k < SpikesPerZone; k++)
                {
                    _zones[i].Spikes[k] = Part("Frost Spike", _cube, _ice, IceTint, true);
                    _zones[i].Spikes[k].gameObject.SetActive(false);
                }
            }
            for (int i = 0; i < _traps.Length; i++) _traps[i] = MakeTrap();
            for (int i = 0; i < ShardCount; i++)
            {
                _shards[i].Tf = Part("Ice Shard", _cube, _ice, IceTint, false);
                _shards[i].Tf.gameObject.SetActive(false);
            }
            _heart = Part("Yeti Heart", ExplosionFx.OrbMesh, _glow, HeartTint, false);
            _heartLight = _heart.gameObject.AddComponent<Light>();
            _heartLight.type = LightType.Point;
            _heartLight.color = HeartTint;
            _heartLight.range = 4.5f;
            _heartLight.shadows = LightShadows.None;
            _heart.gameObject.SetActive(false);

            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Rite Voice");
                go.transform.SetParent(transform, false);
                AudioSource a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Logarithmic;
                a.minDistance = 12f;
                a.maxDistance = 260f;
                a.dopplerLevel = 0f;
                _voices[i] = a;
            }
            _drums = Music("Rite Drums");
            _horns = Music("Rite Horns");
            _victory = Music("Rite Victory");
            _victory.loop = false;

            YetiRite.Cued += OnCue;
            YetiRite.TrapsChanged += OnTrapsChanged;
            RiteHazards.DropFormed += OnDropFormed;
            RiteHazards.DropEnded += OnDropEnded;
            RiteHazards.ZoneErupted += OnZoneErupted;
        }

        private void OnDestroy()
        {
            YetiRite.Cued -= OnCue;
            YetiRite.TrapsChanged -= OnTrapsChanged;
            RiteHazards.DropFormed -= OnDropFormed;
            RiteHazards.DropEnded -= OnDropEnded;
            RiteHazards.ZoneErupted -= OnZoneErupted;
            StormOff();
        }

        // Clips are made on first use (a few tenths of a second each), not at startup.
        private AudioClip Clip(ref AudioClip clip, System.Func<AudioClip> make) => clip != null ? clip : clip = make();

        private AudioSource Music(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = true;
            a.spatialBlend = 0f;
            a.volume = 0f;
            return a;
        }

        private Transform Part(string name, Mesh mesh, Material mat, Color tint, bool shadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            Tint(r, tint);
            return go.transform;
        }

        private void Tint(Renderer r, Color c)
        {
            _block.SetColor(BaseColor, c);
            r.SetPropertyBlock(_block);
        }

        /// <summary>A jaw trap: a steel ring and teeth all round it that stand up when it snaps shut.</summary>
        private TrapModel MakeTrap()
        {
            var root = new GameObject("Jaw Trap").transform;
            root.SetParent(transform, false);
            Transform ring = Part("Ring", _disc, _steel, SteelTint, true);
            ring.SetParent(root, false);
            ring.localScale = new Vector3(1.5f, 0.03f, 1.5f);
            ring.localPosition = new Vector3(0f, 0.03f, 0f);
            Transform plate = Part("Plate", _disc, _steel, new Color(0.4f, 0.32f, 0.22f), true);
            plate.SetParent(root, false);
            plate.localScale = new Vector3(0.5f, 0.04f, 0.5f);
            plate.localPosition = new Vector3(0f, 0.05f, 0f);
            var teeth = new Transform[TeethPerTrap];
            for (int k = 0; k < TeethPerTrap; k++)
            {
                var pivot = new GameObject("Tooth Pivot").transform;
                pivot.SetParent(root, false);
                float a = k * 360f / TeethPerTrap;
                pivot.localRotation = Quaternion.Euler(0f, a, 0f);
                pivot.localPosition = pivot.localRotation * new Vector3(0f, 0.04f, 0.72f);
                Transform tooth = Part("Tooth", _cube, _steel, SteelTint, true);
                tooth.SetParent(pivot, false);
                tooth.localScale = new Vector3(0.12f, 0.32f, 0.04f);
                tooth.localPosition = new Vector3(0f, 0.16f, 0f);
                teeth[k] = pivot;
            }
            root.gameObject.SetActive(false);
            return new TrapModel { Root = root, Teeth = teeth };
        }

        // --- events ----------------------------------------------------------------------------------------

        private void OnTrapsChanged()
        {
            var traps = YetiRite.Traps;
            for (int i = 0; i < _traps.Length; i++)
            {
                bool on = i < traps.Count;
                if (_traps[i].Root.gameObject.activeSelf != on) _traps[i].Root.gameObject.SetActive(on);
                if (!on) continue;
                _traps[i].Root.position = traps[i].Position;
                // Set: the teeth lie open, outward; sprung: they stand up round the Yeti's foot.
                float tilt = traps[i].State == TrapState.Sprung ? -8f : 70f;
                for (int k = 0; k < TeethPerTrap; k++)
                    _traps[i].Teeth[k].localRotation = Quaternion.Euler(0f, k * 360f / TeethPerTrap, 0f) * Quaternion.Euler(tilt, 0f, 0f);
            }
        }

        private void OnDropFormed(int i)
        {
            IceDrop d = RiteHazards.Drops[i];
            _drops[i].Spin = Random.Range(-90f, 90f);
            _drops[i].Block.gameObject.SetActive(true);
            _drops[i].Shadow.gameObject.SetActive(true);
            _drops[i].Block.rotation = Random.rotation;
            if (!Near(d.Target)) return;
            AudioSource a = Voice(d.Target, Clip(ref _iceFall, ProceduralSounds.IceFall), 0.55f, Random.Range(0.9f, 1.1f), play: false);
            float wait = d.FormedAt + d.Delay - Time.time;
            a.PlayDelayed(Mathf.Max(0f, wait - 0.2f));
        }

        private void OnDropEnded(int i, bool shot, Vector3 at)
        {
            _drops[i].Block.gameObject.SetActive(false);
            _drops[i].Shadow.gameObject.SetActive(false);
            Burst(at, shot ? 0.7f : 1f);
            if (Near(at)) Voice(at, Clip(ref _shatter, ProceduralSounds.IceShatter), shot ? 0.7f : 0.9f, shot ? 1.25f : 1f);
        }

        private void OnZoneErupted(int i)
        {
            FrostZone z = RiteHazards.Zones[i];
            float r = RiteHazards.FrostRadius.Value;
            for (int k = 0; k < SpikesPerZone; k++)
            {
                Transform s = _zones[i].Spikes[k];
                float a = (k + Random.value * 0.5f) * Mathf.PI * 2f / SpikesPerZone;
                float d = k == 0 ? 0f : r * Random.Range(0.35f, 0.85f);
                s.position = z.Center + new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                s.rotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f));
                s.localScale = new Vector3(0.35f, 0.01f, 0.35f);
                s.gameObject.SetActive(true);
            }
            if (Near(z.Center)) Voice(z.Center, Clip(ref _shatter, ProceduralSounds.IceShatter), 0.9f, 0.6f);
        }

        private void OnCue(RiteCue cue, Vector3 at, float seconds)
        {
            if (!Near(at)) return;
            switch (cue)
            {
                case RiteCue.Wake: Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.62f); Shake(at, 0.5f, 1.2f); break;
                case RiteCue.Wolves:
                    Voice(at, Clip(ref _howl, ProceduralSounds.Howl), 1f, 0.95f);
                    Voice(at + Vector3.right * 20f, _howl, 0.8f, 1.12f);
                    Voice(at - Vector3.right * 20f, _howl, 0.8f, 0.86f);
                    break;
                case RiteCue.Frost: Voice(at, Clip(ref _iceFall, ProceduralSounds.IceFall), 0.4f, 0.45f); break;
                case RiteCue.RoarCharge: Voice(at, Clip(ref _charge, ProceduralSounds.StormCharge), 1f, 4.5f / Mathf.Max(1f, seconds)); break;
                case RiteCue.RoarBlast:
                    Voice(at, Clip(ref _rumble, ProceduralSounds.Rumble), 1f, 1.3f);
                    Voice(at, Clip(ref _shatter, ProceduralSounds.IceShatter), 1f, 0.45f);
                    Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.5f);
                    PlayerCamera.Shake(1f, 0.9f);
                    break;
                case RiteCue.Guardians:
                    Voice(at, Clip(ref _rumble, ProceduralSounds.Rumble), 1f, 0.8f);
                    Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.58f);
                    Shake(at, 0.6f, 2f);
                    break;
                case RiteCue.GuardiansDown: Voice(at, Clip(ref _whoosh, ProceduralSounds.Whoosh), 1f, 0.5f); break;
                case RiteCue.Trapped:
                    Voice(at, Clip(ref _snap, ProceduralSounds.JawSnap), 1f, 1f);
                    Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 1.25f);
                    break;
                case RiteCue.Freed: Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.85f); break;
                case RiteCue.Victory:
                    Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.45f);
                    _victory.clip = _victory.clip != null ? _victory.clip : ProceduralSounds.RiteVictory();
                    _victory.volume = Mathf.Max(0.2f, MusicVolume.Value);
                    _victory.Play();
                    break;
                case RiteCue.Leap: Voice(at, Clip(ref _whoosh, ProceduralSounds.Whoosh), 0.9f, 0.6f); break;
                case RiteCue.Land:
                    Voice(at, Clip(ref _land, ProceduralSounds.Land), 1f, 0.45f);
                    Burst(at + Vector3.up * 0.2f, 1.4f);
                    Shake(at, 0.45f, 0.4f);
                    break;
                case RiteCue.FinalPhase: Voice(at, Clip(ref _roar, ProceduralSounds.Roar), 1f, 0.52f); break;
            }
        }

        private static bool Near(Vector3 at)
        {
            Camera cam = Camera.main;
            return cam != null && (cam.transform.position - at).sqrMagnitude <= CueRange * CueRange;
        }

        private static void Shake(Vector3 at, float strength, float seconds)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            float k = 1f - Mathf.Clamp01(Vector3.Distance(cam.transform.position, at) / 60f);
            if (k > 0f) PlayerCamera.Shake(strength * k, seconds);
        }

        private AudioSource Voice(Vector3 at, AudioClip clip, float volume, float pitch, bool play = true)
        {
            AudioSource a = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % Voices;
            a.Stop();
            a.transform.position = at;
            a.clip = clip;
            a.volume = volume;
            a.pitch = pitch;
            if (play) a.Play();
            return a;
        }

        private void Burst(Vector3 at, float size)
        {
            for (int k = 0; k < ShardsPerBurst; k++)
            {
                ref Shard s = ref _shards[_nextShard];
                _nextShard = (_nextShard + 1) % ShardCount;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.4f;
                s.Velocity = dir * Random.Range(3f, 7f) * size;
                s.MaxLife = s.Life = Random.Range(0.45f, 0.8f);
                s.Size = Random.Range(0.12f, 0.3f) * size;
                s.Tf.position = at;
                s.Tf.rotation = Random.rotation;
                s.Tf.localScale = Vector3.one * s.Size;
                s.Tf.gameObject.SetActive(true);
            }
        }

        // --- every frame -----------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            RiteArena arena = RiteArena.Current;
            Camera cam = Camera.main;
            bool near = arena != null && cam != null && (cam.transform.position - arena.Center).sqrMagnitude <= NearArena * NearArena;
            bool fight = near && YetiRite.Active;

            // The storm rises over the summit while the fight is on.
            if (fight) { Snowfall.Surge = 1f; RenderDistance.CaseFog = StormFog; _ownsStorm = true; }
            else StormOff();

            if (arena != null) Runes(arena, dt, now);
            Heart(now);
            Drops(now);
            Zones(now);
            Shards(dt);
            MusicStep(fight, dt);
        }

        private void StormOff()
        {
            if (!_ownsStorm) return;
            _ownsStorm = false;
            Snowfall.Surge = 0f;
            RenderDistance.CaseFog = 0f;
        }

        private void Runes(RiteArena arena, float dt, float now)
        {
            float target;
            switch (YetiRite.Phase)
            {
                case RitePhase.Dormant: target = 0.3f; break;
                case RitePhase.Fallen: target = 0.08f; break;
                case RitePhase.Roar: target = 1.1f + 0.9f * Mathf.Clamp01((now - YetiRite.PhaseStartedAt) / 5.5f) * (0.6f + 0.4f * Mathf.Sin(now * 14f)); break;
                case RitePhase.Guardians: target = 1.5f + 0.25f * Mathf.Sin(now * 3f); break;
                default: target = 1f + 0.3f * YetiRite.GatesPassed; break;
            }
            _rune = Mathf.MoveTowards(_rune, target, dt * 2.5f);
            Color c = _rune <= 1f ? Color.Lerp(RuneDim, RuneBright, _rune) : Color.Lerp(RuneBright, RuneHot, Mathf.Clamp01(_rune - 1f));
            if (Mathf.Abs(c.r - _shownRune.r) + Mathf.Abs(c.g - _shownRune.g) + Mathf.Abs(c.b - _shownRune.b) < 0.01f) return;
            _shownRune = c;
            var runes = arena.Runes;
            for (int i = 0; i < runes.Count; i++) if (runes[i] != null) Tint(runes[i], c);
        }

        private void Heart(float now)
        {
            PreyInstance yeti = YetiRite.Exposed ? YetiRite.Yeti : null;
            bool on = yeti != null && yeti.Alive && yeti.Visual != null && yeti.Visual.gameObject.activeSelf;
            if (_heart.gameObject.activeSelf != on) _heart.gameObject.SetActive(on);
            if (!on) return;
            Transform v = yeti.Visual.transform;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 9f);
            _heart.position = v.position + Vector3.up * 2.0f + v.forward * 0.62f;
            _heart.localScale = Vector3.one * (0.42f + 0.14f * pulse);
            _heartLight.intensity = 0.8f + 1.2f * pulse; // a glow on its chest, not a floodlight on its fur
        }

        private void Drops(float now)
        {
            float reach = RiteHazards.RainReach.Value;
            for (int i = 0; i < _drops.Length; i++)
            {
                ref IceDrop d = ref RiteHazards.Drops[i];
                if (!d.Active) continue;
                Vector3 p = RiteHazards.DropPosition(in d, now);
                float k = RiteHazards.DropProgress(in d, now);
                _drops[i].Block.position = p;
                _drops[i].Block.Rotate(0f, _drops[i].Spin * Time.deltaTime, 0f, Space.World);
                // It forms out of the storm (grows) while it hangs up there.
                float formed = Mathf.Clamp01((now - d.FormedAt) / Mathf.Max(0.05f, d.Delay));
                _drops[i].Block.localScale = Vector3.one * (RiteHazards.BlockRadius * 1.5f * (0.3f + 0.7f * formed));
                _drops[i].Shadow.position = d.Target + Vector3.up * 0.04f;
                float r = reach * (0.35f + 0.65f * k);
                _drops[i].Shadow.localScale = new Vector3(r * 2f, 0.01f, r * 2f);
                Tint(_drops[i].ShadowR, new Color(ShadowTint.r, ShadowTint.g, ShadowTint.b, 0.25f + 0.5f * k));
            }
        }

        private void Zones(float now)
        {
            float telegraph = RiteHazards.FrostTelegraph.Value, linger = RiteHazards.FrostLinger.Value, r = RiteHazards.FrostRadius.Value;
            for (int i = 0; i < _zones.Length; i++)
            {
                ref FrostZone z = ref RiteHazards.Zones[i];
                ZoneView v = _zones[i];
                if (!z.Active)
                {
                    if (v.Ring.gameObject.activeSelf)
                    {
                        v.Ring.gameObject.SetActive(false);
                        for (int k = 0; k < SpikesPerZone; k++) v.Spikes[k].gameObject.SetActive(false);
                    }
                    continue;
                }
                if (!v.Ring.gameObject.activeSelf) v.Ring.gameObject.SetActive(true);
                float e = now - z.StartAt;
                float spread = Mathf.Clamp01(e / telegraph);
                v.Ring.position = z.Center + Vector3.up * 0.05f;
                float size = r * (z.Erupted ? 1f : 0.25f + 0.75f * spread);
                v.Ring.localScale = new Vector3(size * 2f, 0.01f, size * 2f);
                float alpha = z.Erupted ? 0.55f * (1f - Mathf.Clamp01((e - telegraph) / Mathf.Max(0.1f, linger))) : 0.2f + 0.35f * spread + 0.1f * Mathf.Sin(now * 18f);
                Tint(v.RingR, new Color(FrostTint.r, FrostTint.g, FrostTint.b, alpha));
                if (!z.Erupted) continue;
                // The spikes shoot up, then sink back as the frost fades.
                float up = Mathf.Clamp01((e - telegraph) / 0.15f) * (1f - Mathf.Clamp01((e - telegraph - linger + 0.6f) / 0.6f));
                for (int k = 0; k < SpikesPerZone; k++)
                {
                    Transform s = v.Spikes[k];
                    float h = (k == 0 ? 1.9f : 1.2f) * up;
                    s.localScale = new Vector3(0.35f, Mathf.Max(0.01f, h), 0.35f);
                    Vector3 p = s.position;
                    p.y = z.Center.y + h * 0.5f;
                    s.position = p;
                }
            }
        }

        private void Shards(float dt)
        {
            for (int i = 0; i < ShardCount; i++)
            {
                ref Shard s = ref _shards[i];
                if (s.Life <= 0f) continue;
                s.Life -= dt;
                if (s.Life <= 0f) { s.Tf.gameObject.SetActive(false); continue; }
                s.Velocity.y -= 14f * dt;
                s.Tf.position += s.Velocity * dt;
                s.Tf.localScale = Vector3.one * (s.Size * (0.3f + 0.7f * s.Life / s.MaxLife));
            }
        }

        /// <summary>Drums while the fight is on (a little faster in the last third); low horns from the second third.</summary>
        private void MusicStep(bool fight, float dt)
        {
            float music = MusicVolume.Value;
            bool hornsOn = fight && (YetiRite.GatesPassed >= 1 || YetiRite.Phase == RitePhase.Guardians);
            Fade(_drums, fight ? music : 0f, dt, ProceduralSounds.RiteDrums);
            Fade(_horns, hornsOn ? music * 0.75f : 0f, dt, ProceduralSounds.RiteHorns);
            _drums.pitch = YetiRite.GatesPassed >= RiteRules.Gates ? 1.07f : 1f;
        }

        private static void Fade(AudioSource a, float target, float dt, System.Func<AudioClip> make)
        {
            a.volume = Mathf.MoveTowards(a.volume, target, dt * 0.5f);
            if (a.volume > 0.001f && !a.isPlaying)
            {
                if (a.clip == null) a.clip = make();
                a.Play();
            }
            else if (a.volume <= 0.001f && a.isPlaying) a.Stop();
        }
    }
}
