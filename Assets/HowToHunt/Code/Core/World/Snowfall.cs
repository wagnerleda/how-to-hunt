using HowToHunt.Foundation;
using UnityEngine;

namespace HowToHunt.Core
{
    /// <summary>
    /// A snowstorm over an area (owner, 2026-11-29: the Mountains are submerged by a snowstorm): while the camera is in
    /// the area, snow blows around it (one particle system that follows the camera, world space) and the wind howls.
    /// The short sight comes from the area's own fog (StreamedArea fog distance and colour). r_snow scales the flakes
    /// (0 = none). Built once; nothing allocated per frame.
    /// </summary>
    public sealed class Snowfall : MonoBehaviour
    {
        public static readonly FloatCvar Amount = new FloatCvar("r_snow", 1f, "Snowstorm flakes, as a multiple of the default (0 = none). Lower is faster.", CvarFlags.Archive, 0f, 2f);
        public static readonly FloatCvar WindVolume = new FloatCvar("cl_storm_wind", 0.18f, "Volume of the storm's wind (2026-11-29: quieter than the first version; 2026-12-01: quieter again).", CvarFlags.Archive, 0f, 1f);

        // 2026-12-01 (owner: "lower the wind in the mountains"): the level the cvar scales. A gain rather than a new
        // default because config.cfg already holds every archived cvar (cl_storm_wind "0.18" included): a new default
        // would never reach an existing install.
        private const float WindGain = 0.4f;

        /// <summary>
        /// The storm rising (0 calm .. 1 raging), set by a fight (the Yeti's rite, 2026-12-01: "the storm rises"): more
        /// snow, a louder wind. It glides; nothing else touches it.
        /// </summary>
        public static float Surge { get; set; }
        private const float SurgeSnow = 2.2f, SurgeWind = 1.6f, SurgeRate = 0.35f;
        private float _surge;

        [Tooltip("Where it snows (the map, with some headroom).")]
        [SerializeField] private Bounds _area;
        [Tooltip("Flakes per second at r_snow 1.")]
        [SerializeField] private float _rate = 1400f;
        [Tooltip("Sideways push of the wind, m/s (x, z).")]
        [SerializeField] private Vector2 _wind = new Vector2(4.5f, -2f);

        private const float BoxSize = 46f, BoxAbove = 9f, FallSpeed = 3.2f, Lifetime = 5f, FadeRate = 0.8f;
        private ParticleSystem _snow;
        private ParticleSystem.EmissionModule _emission;
        private AudioSource _windSound;
        private float _strength;

        public void Configure(Bounds area, float rate, Vector2 wind)
        {
            _area = area;
            _rate = rate;
            _wind = wind;
        }

        public static void Register(ConsoleSystem console)
        {
            console.Register(Amount);
            console.Register(WindVolume);
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            var go = new GameObject("Snowstorm");
            go.transform.SetParent(transform, false);
            _snow = go.AddComponent<ParticleSystem>();
            _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _snow.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = Lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = 6000;
            main.gravityModifier = 0f;
            _emission = _snow.emission;
            _emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = _snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(BoxSize, 2f, BoxSize);
            ParticleSystem.VelocityOverLifetimeModule vel = _snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(_wind.x * 0.7f, _wind.x * 1.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-FallSpeed * 1.3f, -FallSpeed * 0.7f);
            vel.z = new ParticleSystem.MinMaxCurve(_wind.y * 0.7f, _wind.y * 1.3f);
            ParticleSystem.NoiseModule noise = _snow.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("FX/M_Snow");
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _snow.Play();

            _windSound = gameObject.AddComponent<AudioSource>();
            _windSound.clip = ProceduralSounds.Wind();
            _windSound.loop = true;
            _windSound.spatialBlend = 0f;
            _windSound.volume = 0f;
            _windSound.playOnAwake = false;
        }

        private void LateUpdate()
        {
            if (_snow == null) return;
            Camera cam = Camera.main;
            bool inside = cam != null && _area.Contains(cam.transform.position);
            float dt = Time.unscaledDeltaTime;
            _strength = Mathf.MoveTowards(_strength, inside ? 1f : 0f, dt * FadeRate);
            _surge = Mathf.MoveTowards(_surge, Mathf.Clamp01(Surge), dt * SurgeRate);
            _emission.rateOverTime = _rate * Amount.Value * _strength * (1f + SurgeSnow * _surge);
            if (cam != null && _strength > 0f)
            {
                Vector3 p = cam.transform.position;
                _snow.transform.position = new Vector3(p.x - _wind.x * 1.5f, p.y + BoxAbove, p.z - _wind.y * 1.5f); // upwind
            }
            float v = WindVolume.Value * WindGain * _strength * (1f + SurgeWind * _surge);
            _windSound.pitch = 1f + 0.12f * _surge;
            _windSound.volume = v;
            if (v > 0.001f && !_windSound.isPlaying) _windSound.Play();
            else if (v <= 0.001f && _windSound.isPlaying) _windSound.Stop();
        }
    }
}
