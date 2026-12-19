using LoveNPeace.Weather;
using UnityEngine;

namespace KoreanCoast
{
    [RequireComponent(typeof(StageWeatherPlayer)), DisallowMultipleComponent]
    public sealed class VoyageWeather : MonoBehaviour
    {
        [SerializeField, Range(0, 100)] private float rainHumidity = 90;
        [SerializeField, Min(0)] private float stormWind = 12;
        [SerializeField, Min(0)] private float stormWaveHeight = 2.5f;
        private const float SpoutRadius = 12;
        private StageWeatherPlayer playback;
        private KoreaVoyage voyage;
        private FishingOperation operation;
        private KoreanCoastBoatPlayer boat;
        private KoreaSailingArea sea;
        private IllegalFishingBoatSpawner fleet;
        private GameObject hazard, funnel;
        private Material funnelMaterial, cloudMaterial;
        private AudioSource stormAudio;
        private float nextCheck, spoutStarts, nextSpout;
        private bool wasInside;

        public WeatherGridSample Local { get; private set; }
        public bool HasSample { get; private set; }
        public bool Storm { get; private set; }
        public string Condition => !HasSample ? "관측 없음" : Storm ? "태풍" : voyage.IsRaining ? "비" : Classify(Local);
        public Bounds MapBounds => sea.SailingBounds;
        public float NorthLimit => Mathf.Min(sea.NorthernDangerZ, MapBounds.max.z);
        public Vector3? SpoutPosition => hazard != null ? hazard.transform.position : (Vector3?)null;

        public void Initialize(KoreaVoyage owner, FishingOperation mission, KoreanCoastBoatPlayer player,
            KoreaSailingArea area, StageWeatherPlayer stage)
        {
            voyage = owner; operation = mission; boat = player; sea = area; playback = stage;
            fleet = owner.GetComponent<IllegalFishingBoatSpawner>();
            stormAudio = gameObject.AddComponent<AudioSource>();
            stormAudio.playOnAwake = false;
            stormAudio.loop = true;
            stormAudio.volume = .4f;
            stormAudio.clip = Resources.Load<AudioClip>("VoyageWeather/20_storm_loop");
        }

        public void StartSeason(VoyageSeason season, float secondsPerDay)
        {
            ClearSpout();
            Storm = HasSample = false;
            nextCheck = nextSpout = 0;
            voyage.SetRain(false);
            stormAudio.Stop();
            int month = MonthForSeason(season);
            if (!playback.TryStartVoyageMonth(month, secondsPerDay))
                Debug.LogWarning($"No weather grid for voyage month {month}.", this);
        }

        public bool TrySample(Vector2 position, out WeatherGridSample sample) =>
            playback.TrySampleWorld(position, out sample);

        public static int MonthForSeason(VoyageSeason season) => season == VoyageSeason.Winter ? 1 : 4 + (int)season * 3;
        public string LocalForecast { get; private set; }
        public string ForecastAt(Vector3 position)
        {
            Vector2 p = new(position.x, position.z);
            string now = playback.TryForecastWorld(p, false, out var a) ? Classify(a) : "관측 없음";
            string next = playback.TryForecastWorld(p, true, out var b) ? Classify(b) : "자료 없음";
            int block = (int)operation.HourOfDay / 6 * 6;
            return $"{block:00}시 {now}  →  {(block + 6) % 24:00}시 {next}";
        }
        public string Classify(WeatherGridSample s)
        {
            if (s.WindSpeed >= stormWind && s.SignificantWaveHeight >= stormWaveHeight) return "태풍";
            if (s.Humidity >= rainHumidity) return "비";
            if (s.Humidity >= 85 && s.WindSpeed < 3) return "안개";
            return "맑음";
        }

        private void Update()
        {
            if (operation == null) return;
            if (operation.Finished || operation.MenuOpen)
            {
                if (stormAudio.isPlaying) stormAudio.Pause();
                return;
            }
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + .4f;
                Vector3 p = boat.transform.position;
                HasSample = TrySample(new Vector2(p.x, p.z), out var observation);
                Local = observation;
                LocalForecast = ForecastAt(p);
                // Use hysteresis so effects stay stable near the edge of a weather system.
                Storm = HasSample && Local.WindSpeed >= stormWind * (Storm ? .85f : 1f)
                    && Local.SignificantWaveHeight >= stormWaveHeight * (Storm ? .85f : 1f);
                bool rain = Storm || (HasSample && Local.Humidity >= rainHumidity - (voyage.IsRaining ? 5 : 0));
                if (rain != voyage.IsRaining) voyage.SetRain(rain);
                if (!Storm) ClearSpout();
                else if (hazard == null && Time.time >= nextSpout && !operation.InSafePort &&
                    !operation.ExternalDanger && !operation.PredatorActive && (fleet == null || fleet.ActiveCount == 0)) TrySpawnSpout();
            }
            if (Storm && !stormAudio.isPlaying && stormAudio.clip != null)
            {
                stormAudio.UnPause();
                if (!stormAudio.isPlaying) stormAudio.Play();
            }
            if (!Storm && stormAudio.isPlaying) stormAudio.Stop();
            if (hazard == null) return;
            if (Time.time >= spoutStarts + 24 || Vector3.Distance(boat.transform.position, hazard.transform.position) > 120)
            {
                ClearSpout();
                return;
            }
            bool active = Time.time >= spoutStarts;
            funnel.SetActive(active);
            if (active) funnel.transform.Rotate(Vector3.up, 110 * Time.deltaTime, Space.World);
            bool inside = active && Vector3.Distance(boat.transform.position, hazard.transform.position) <= SpoutRadius;
            boat.WeatherHandling = inside ? .45f : 1f;
            if (inside && !wasInside) operation.Notify("용오름 진입 · 조타 반응이 느려졌습니다");
            wasInside = inside;
        }

        private void TrySpawnSpout()
        {
            nextSpout = Time.time + 5;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = boat.transform.position + Quaternion.Euler(0, 45 * i, 0) * boat.transform.forward * 30;
                point.y = 0;
                if (!operation.IsPlayableWater(point, SpoutRadius) || operation.IsPortSafe(point, SpoutRadius) ||
                    !TrySample(new Vector2(point.x, point.z), out var local) ||
                    local.SignificantWaveHeight < stormWaveHeight * .85f) continue;
                hazard = new GameObject("용오름 위험 구역");
                hazard.transform.SetParent(transform, true);
                hazard.transform.position = point;
                CreateModel("event_storm_cloud", 22, 13, ref cloudMaterial);
                funnel = CreateModel("event_waterspout", 19, 0, ref funnelMaterial);
                funnel.SetActive(false);
                var ring = FishingOperation.CreateRing("용오름 경계", point, SpoutRadius, operation.WarningRingMaterial, .45f);
                ring.transform.SetParent(hazard.transform, true);
                spoutStarts = Time.time + 3;
                operation.ExternalDanger = true;
                operation.PlayCue("06_illegal_boat_warning");
                operation.Notify("태풍 경보 · 용오름이 형성됩니다. 표시된 원을 우회하세요", 5);
                break;
            }
        }

        private GameObject CreateModel(string name, float size, float elevation, ref Material material)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(hazard.transform, false);
            pivot.transform.localPosition = Vector3.up * elevation;
            var node = Instantiate(Resources.Load<GameObject>("VoyageWeather/" + name), pivot.transform);
            var renderers = node.GetComponentsInChildren<Renderer>();
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.mainTexture = Resources.Load<Texture2D>("VoyageWeather/" + name + "_color");
            }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = material;
                bounds.Encapsulate(renderer.bounds);
            }
            float scale = size / Mathf.Max(.01f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
            Vector3 foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Vector3 pivotToFoot = foot - node.transform.position;
            node.transform.localScale *= scale;
            node.transform.position = pivot.transform.position - pivotToFoot * scale;
            return pivot;
        }

        private void ClearSpout()
        {
            if (hazard != null)
            {
                Destroy(hazard);
                hazard = null;
                if (operation != null) operation.ExternalDanger = false;
                nextSpout = Time.time + 25;
            }
            wasInside = false;
            if (boat != null) boat.WeatherHandling = 1f;
        }

        private void OnDisable()
        {
            ClearSpout();
            if (stormAudio != null) stormAudio.Stop();
        }
        private void OnDestroy()
        {
            if (cloudMaterial != null) Destroy(cloudMaterial);
            if (funnelMaterial != null) Destroy(funnelMaterial);
        }
    }
}
