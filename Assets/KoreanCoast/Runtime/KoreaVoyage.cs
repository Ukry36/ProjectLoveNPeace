using UnityEngine;
using UnityEngine.SceneManagement;

namespace KoreanCoast
{
    public enum VoyageSeason { Spring, Summer, Autumn, Winter }

    [ExecuteAlways, DefaultExecutionOrder(100)]
    public sealed class KoreaVoyage : MonoBehaviour
    {
        [SerializeField] private VoyageSeason season;
        [SerializeField] private bool raining;
        [SerializeField] private bool automaticRain = true;
        [SerializeField, Range(0, 100)] private float rainHumidityThreshold = 80;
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
        private FishingOperation operation;
        private VoyageInterface interfaceView;
        public static Rect HudRect => VoyageInterface.HudRect;
        private float previousHealth = 100;
        private static readonly string[] SeasonNames = { "봄", "여름", "가을", "겨울" };
        public bool IsGameOver => player != null && player.IsSunk;
        public VoyageSeason Season => season;
        public bool IsRaining => raining;
        public bool AutomaticRain => automaticRain;
        public float? CurrentHumidity { get; private set; }
        private Color originalAmbient;
        private float originalAmbientIntensity;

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

        private void OnEnable()
        {
            foreach (var node in GetComponentsInChildren<Transform>(true))
                if (node.name == "Port Markers")
                    foreach (var marker in node.GetComponentsInChildren<Renderer>(true)) marker.enabled = false;
            ApplyEnvironment();
        }
        private void Start()
        {
            if (!Application.isPlaying || player == null) return;
            operation = GetComponent<FishingOperation>();
            if (operation == null) operation = gameObject.AddComponent<FishingOperation>();
            player.Operation = operation;
            operation.Initialize(this, player, sailingArea);
            originalAmbient = RenderSettings.ambientLight; originalAmbientIntensity = RenderSettings.ambientIntensity;
            UpdateAutomaticRain();
        }
        private void OnValidate() { appliedSeason = (VoyageSeason)(-1); }
        public void SetSeason(VoyageSeason next) { season = next; ApplyEnvironment(); }
        public void SetRain(bool enabled) { automaticRain = false; ApplyRain(enabled); }
        public void SetAutomaticRain(bool enabled) { automaticRain = enabled; if(enabled) UpdateAutomaticRain(); }
        private void ApplyRain(bool enabled) { if(raining==enabled)return; raining=enabled;ApplyEnvironment(); }
        private void UpdateAutomaticRain()
        {
            if(operation==null || player==null)return;
            ApplyHumidity(operation.TryHumidityAt(player.transform.position,out float humidity)?humidity:(float?)null);
        }
        public void ApplyHumidity(float? humidity)
        {
            CurrentHumidity=humidity.HasValue&&!float.IsNaN(humidity.Value)&&humidity.Value>=0&&humidity.Value<=100?humidity:null;
            if(automaticRain&&CurrentHumidity.HasValue)ApplyRain(CurrentHumidity.Value>=rainHumidityThreshold);
        }

        private void Update()
        {
            if (season != appliedSeason || raining != appliedRain) ApplyEnvironment();
            if (!Application.isPlaying || player == null) return;
            UpdateAutomaticRain();
            ApplyDayNight();
            if (player.Health < previousHealth) hitTime = Time.unscaledTime;
            previousHealth = player.Health;
            if (!IsGameOver && (operation == null || (!operation.Finished && !operation.MenuOpen)))
            {
                if (rain != null) rain.transform.position = player.transform.position + Vector3.up * 70;
                if (sailingArea != null && sailingArea.IsDangerous(player.transform.position)) TriggerNorthernHit();
            }
        }
        private void ApplyDayNight()
        {
            if (operation == null) return;
            float hour = operation.HourOfDay;
            // Smooth dawn/dusk, with one minute of day and one minute of night at 120s/day.
            float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.08f, .08f, Mathf.Sin((hour - 6) / 24 * Mathf.PI * 2)));
            Color tint = Color.Lerp(new Color(.2f, .28f, .46f), Color.white, day);
            properties ??= new MaterialPropertyBlock(); properties.SetColor("_DayTint", tint);
            if (landRenderers != null) foreach (var renderer in landRenderers) if (renderer != null) renderer.SetPropertyBlock(properties);
            if (sunlight != null) { sunlight.intensity = Mathf.Lerp(.13f, raining ? .75f : 1.25f, day); sunlight.color = Color.Lerp(new Color(.45f, .6f, 1), new Color(1, .94f, .82f), day); }
            RenderSettings.ambientLight = Color.Lerp(new Color(.08f, .12f, .22f), originalAmbient, day);
            RenderSettings.ambientIntensity = Mathf.Lerp(.25f, originalAmbientIntensity, day);
            if (voyageCamera != null) voyageCamera.backgroundColor = Color.Lerp(new Color(.025f, .055f, .12f), raining ? new Color(.12f, .23f, .3f) : new Color(.16f, .4f, .51f), day);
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
                properties.SetColor("_DayTint", Color.white);
                if (landRenderers != null)
                    foreach (var renderer in landRenderers)
                        if (renderer != null) renderer.SetPropertyBlock(properties);
            }
            if (sunlight != null) sunlight.intensity = raining ? 0.75f : 1.25f;
            if (voyageCamera != null) voyageCamera.backgroundColor = raining
                ? new Color(0.12f, 0.23f, 0.3f) : new Color(0.16f, 0.4f, 0.51f);
            if (rain != null && Application.isPlaying)
            {
                if (raining && !rain.isPlaying) rain.Play();
                if (!raining) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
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
            if (Application.isPlaying && operation != null) { RenderSettings.ambientLight = originalAmbient; RenderSettings.ambientIntensity = originalAmbientIntensity; }
            if (interfaceView != null) interfaceView.Dispose();
            if (hudFont != null)
            {
                if (Application.isPlaying) Destroy(hudFont);
                else DestroyImmediate(hudFont);
            }
        }
    }
}
