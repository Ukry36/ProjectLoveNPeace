using UnityEngine;
using LoveNPeace.Weather;

namespace KoreanCoast
{
    public enum VoyageSeason { Spring, Summer, Autumn, Winter }

    [ExecuteAlways, DefaultExecutionOrder(100)]
    public sealed class KoreaVoyage : MonoBehaviour
    {
        [SerializeField] private VoyageSeason season;
        [SerializeField] private bool raining;
        [SerializeField] private Renderer[] landRenderers;
        [SerializeField] private Texture2D[] seasonPalettes;
        [SerializeField] private KoreanCoastBoatPlayer player;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private ParticleSystem rain;
        [SerializeField] private ParticleSystem hitEffect;
        [SerializeField] private Light sunlight;
        [SerializeField] private Camera voyageCamera;
        private MaterialPropertyBlock properties;
        private VoyageSeason appliedSeason = (VoyageSeason)(-1);
        private bool appliedRain;
        private float hitTime;
        private Font hudFont;
        private IllegalFishingBoatSpawner boatSpawner;
        private BoatEquipment equipment;
        private float dayFieldOfView;
        private static readonly int NightShaderId = Shader.PropertyToID("_VoyageNight");
        private FishingOperation operation;
        private VoyageInterface interfaceView;
        public static Rect HudRect => VoyageInterface.HudRect;
        private float previousHealth = 100;
        private static readonly string[] SeasonNames = { "봄", "여름", "가을", "겨울" };
        public bool IsGameOver => player != null && player.IsSunk;
        public VoyageSeason Season => season;
        public bool IsRaining => raining;
        public VoyageWeather Weather { get; private set; }

        public void Initialize(Renderer[] land, Texture2D[] palettes, KoreanCoastBoatPlayer boat,
            KoreaSailingArea area, ParticleSystem rainParticles, ParticleSystem impact, Light light, Camera camera)
        {
            landRenderers = land;
            seasonPalettes = palettes;
            player = boat;
            sailingArea = area;
            rain = rainParticles;
            hitEffect = impact;
            sunlight = light;
            voyageCamera = camera;
            ApplyEnvironment();
        }

        private void OnEnable() => ApplyEnvironment();
        private void Start()
        {
            if (!Application.isPlaying || player == null) return;
            equipment = player.GetComponent<BoatEquipment>();
            if (voyageCamera != null) dayFieldOfView = voyageCamera.fieldOfView;
            operation = GetComponent<FishingOperation>();
            if (operation == null) operation = gameObject.AddComponent<FishingOperation>();
            player.Operation = operation;
            var playback = FindAnyObjectByType<StageWeatherPlayer>();
            if (playback != null)
            {
                Weather = playback.GetComponent<VoyageWeather>();
                if (Weather == null) Weather = playback.gameObject.AddComponent<VoyageWeather>();
                Weather.Initialize(this, operation, player, sailingArea, playback);
                player.ConnectWeather(playback);
            }
            operation.Initialize(this, player, sailingArea);
        }
        private void OnValidate() { appliedSeason = (VoyageSeason)(-1); }
        public void SetSeason(VoyageSeason next) { season = next; ApplyEnvironment(); }
        public void SetRain(bool enabled) { raining = enabled; ApplyEnvironment(); }

        private void Update()
        {
            if (season != appliedSeason || raining != appliedRain) ApplyEnvironment();
            if (!Application.isPlaying || player == null) return;
            if (operation != null) ApplyLighting(operation.NightAmount);
            if (player.Health < previousHealth) hitTime = Time.unscaledTime;
            previousHealth = player.Health;
            if (!IsGameOver && (operation == null || (!operation.Finished && !operation.MenuOpen)))
            {
                if (rain != null) rain.transform.position = player.transform.position + Vector3.up * 70;
                if (sailingArea != null && sailingArea.IsDangerous(player.transform.position)) TriggerNorthernHit();
            }
        }

        private void ApplyEnvironment()
        {
            appliedSeason = season;
            appliedRain = raining;
            int index = Mathf.Clamp((int)season, 0, 3) * 2 + (raining ? 1 : 0);
            if (seasonPalettes != null && seasonPalettes.Length > index && seasonPalettes[index] != null)
            {
                properties ??= new MaterialPropertyBlock();
                properties.SetTexture("_BaseMap", seasonPalettes[index]);
                if (landRenderers != null)
                    foreach (var renderer in landRenderers)
                        if (renderer != null) renderer.SetPropertyBlock(properties);
            }
            ApplyLighting(operation != null ? operation.NightAmount : 0f);
            if (rain != null && Application.isPlaying)
            {
                if (raining && !rain.isPlaying) rain.Play();
                if (!raining) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void ApplyLighting(float night)
        {
            if (sunlight != null)
            {
                sunlight.intensity = (raining ? .75f : 1.25f) * Mathf.Lerp(1f, .25f, night);
                sunlight.color = Color.Lerp(Color.white, new Color(.64f, .76f, 1f), night);
            }
            if (voyageCamera != null)
            {
                Color sea = raining ? new Color(.12f, .23f, .30f) : new Color(.16f, .40f, .51f);
                voyageCamera.backgroundColor = Color.Lerp(sea, sea * new Color(.45f, .53f, .68f), night);
                if (dayFieldOfView > 0f)
                {
                    // Scale the visible span on the water plane; field of view itself is angular.
                    float nightSpan = equipment != null && equipment.Has(BoatGear.Lamp) ? .76f * 1.3f : .76f;
                    float halfSpan = Mathf.Tan(dayFieldOfView * .5f * Mathf.Deg2Rad) * Mathf.Lerp(1f, nightSpan, night);
                    voyageCamera.fieldOfView = 2f * Mathf.Atan(halfSpan) * Mathf.Rad2Deg;
                }
            }
            if (operation != null) Shader.SetGlobalFloat(NightShaderId, night);
        }

        private void OnDisable()
        {
            if (operation != null) ApplyLighting(0f);
        }

        public void TriggerNorthernHit()
        {
            if (!Application.isPlaying || player == null || IsGameOver) return;
            hitTime = Time.unscaledTime;
            if (hitEffect != null)
            {
                hitEffect.transform.position = player.transform.position + Vector3.up * 3;
                hitEffect.Play();
            }
            player.Sink();
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || operation == null) return;
            if (hudFont == null) hudFont = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 16);
            var previousFont = GUI.skin.font;
            GUI.skin.font = hudFont;
            if (interfaceView == null) interfaceView = new VoyageInterface(operation, player, this);
            if (!operation.MenuOpen && !operation.Finished)
            {
                foreach (var enemy in IllegalFishingBoat.Active)
                    if (enemy != null) enemy.DrawIndicator(voyageCamera);
                if (boatSpawner == null) boatSpawner = GetComponent<IllegalFishingBoatSpawner>();
                if (boatSpawner != null) boatSpawner.DrawDirection(voyageCamera);
                operation.DrawWorldLabels(voyageCamera);
            }
            interfaceView.Draw();
            GUI.skin.font = previousFont;
        }
        private void OnDestroy()
        {
            if (interfaceView != null) interfaceView.Dispose();
            if (hudFont != null)
            {
                if (Application.isPlaying) Destroy(hudFont);
                else DestroyImmediate(hudFont);
            }
        }
    }
}
