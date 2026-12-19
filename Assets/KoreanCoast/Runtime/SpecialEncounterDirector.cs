using System;
using System.Collections.Generic;
using UnityEngine;

namespace KoreanCoast
{
    public enum SpecialSpecies { Shark, Kraken, Turtle, Sunfish }
    public enum EncounterWeather { Clear, Rain, Fog, Typhoon }

    // The 1% roll belongs to a new school, not to every frame or every fish.
    [DisallowMultipleComponent]
    public sealed class SpecialEncounterDirector : MonoBehaviour
    {
        private const string DiscoveryKey = "LoveNPeace.SpecialDiscoveries.v1";
        [Serializable] public sealed class Discovery
        {
            public SpecialSpecies species;
            public VoyageSeason season;
            public string sea;
            public float latitude, longitude, temperature, hour;
        }
        [Serializable] private sealed class Journal { public List<Discovery> entries = new List<Discovery>(); }
        private Journal journal = new Journal();
        private FishingOperation operation;
        private KoreanCoastBoatPlayer player;
        private KoreaVoyage voyage;
        private float nextWeather;
        private bool ownsFog, savedFog;
        private FogMode savedFogMode;
        private float savedFogDensity, savedFogStart, savedFogEnd;
        private Color savedFogColor;
        public SpecialEncounter Active { get; private set; }
        public bool SaveDiscoveries { get; set; } = true;
        public EncounterWeather? WeatherOverride { get; set; }
        public EncounterWeather Weather { get; private set; }
        public EncounterWeather Forecast { get; private set; }
        public bool CrisisActive => Active != null && Active.Hostile;
        public int ActiveCount => Active != null ? 1 : 0;
        public int DiscoveryCount => journal.entries.Count;
        public IReadOnlyList<Discovery> Discoveries => journal.entries;
        public float HarpoonRangeMultiplier => Weather == EncounterWeather.Fog ? .65f : 1;
        public string WeatherLabel => Label(Weather);
        public string ForecastLabel => Label(Forecast);
        public static string Name(SpecialSpecies kind) => new[] { "상어", "크라켄", "거북이", "개복치" }[(int)kind];
        public static string Label(EncounterWeather kind) => new[] { "맑음", "비", "안개", "태풍" }[(int)kind];

        public void Initialize(FishingOperation op, KoreanCoastBoatPlayer boat, KoreaVoyage controller)
        {
            operation = op; player = boat; voyage = controller;
            try { journal = JsonUtility.FromJson<Journal>(PlayerPrefs.GetString(DiscoveryKey, "")) ?? new Journal(); }
            catch (ArgumentException) { journal = new Journal(); }
            if (journal.entries == null) journal.entries = new List<Discovery>();
            RefreshWeather();
        }
        public void ResetOperation()
        {
            if (Active != null) { Active.gameObject.SetActive(false); Destroy(Active.gameObject); }
            Active = null; nextWeather = 0;
        }
        private void Update()
        {
            if (operation == null || operation.MenuOpen || operation.Finished) return;
            if (Time.time >= nextWeather) { nextWeather = Time.time + 1; RefreshWeather(); }
        }
        private void LateUpdate()
        {
            bool fog = operation != null && !operation.MenuOpen && !operation.Finished && Weather == EncounterWeather.Fog;
            if (fog && !ownsFog)
            {
                ownsFog = true; savedFog = RenderSettings.fog; savedFogMode = RenderSettings.fogMode;
                savedFogDensity = RenderSettings.fogDensity; savedFogColor = RenderSettings.fogColor;
                savedFogStart = RenderSettings.fogStartDistance; savedFogEnd = RenderSettings.fogEndDistance;
            }
            if (fog)
            {
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(.42f, .53f, .57f);
                RenderSettings.fogStartDistance = 25; RenderSettings.fogEndDistance = 100;
            }
            else RestoreFog();
        }
        private void RestoreFog()
        {
            if (!ownsFog) return; ownsFog = false;
            RenderSettings.fog = savedFog; RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogDensity = savedFogDensity; RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogStartDistance = savedFogStart; RenderSettings.fogEndDistance = savedFogEnd;
        }
        private void OnDisable() { RestoreFog(); }
        public void RefreshWeather()
        {
            if (operation == null || player == null) return;
            Weather = WeatherAt(player.transform.position, operation.AbsoluteHour);
            Forecast = WeatherAt(player.transform.position, (Mathf.Floor(operation.AbsoluteHour / 6) + 1) * 6);
        }
        public EncounterWeather WeatherAt(Vector3 point, float hour)
        {
            if (WeatherOverride.HasValue) return WeatherOverride.Value;
            if (voyage != null && !voyage.AutomaticRain) return voyage.IsRaining ? EncounterWeather.Rain : EncounterWeather.Clear;
            if (operation.TryWeatherAt(point, hour, out var sample))
                return Classify(sample.Humidity, sample.WindSpeed, sample.SignificantWaveHeight);
            return voyage != null && voyage.IsRaining ? EncounterWeather.Rain : EncounterWeather.Clear;
        }
        // Initial gameplay thresholds, separate from meteorological warnings. Tune with playtests.
        public static EncounterWeather Classify(float humidity, float windSpeed, float waveHeight)
        {
            if (windSpeed >= 17 || waveHeight >= 4) return EncounterWeather.Typhoon;
            if (humidity >= 95 && windSpeed <= 4) return EncounterWeather.Fog;
            return humidity >= 80 ? EncounterWeather.Rain : EncounterWeather.Clear;
        }
        public static bool IsSpecialRoll(float roll) => roll >= .99f && roll <= 1;
        public static bool Eligible(SpecialSpecies kind, EncounterWeather weather, bool allowHostile)
            => kind == SpecialSpecies.Turtle ? weather == EncounterWeather.Clear :
               kind == SpecialSpecies.Sunfish ? weather == EncounterWeather.Fog || weather == EncounterWeather.Typhoon : allowHostile;

        private bool CanStartCrisis()
        {
            var fleet = GetComponent<IllegalFishingBoatSpawner>();
            return operation.CanChase && player.CanBeAttacked && !operation.ExternalDanger &&
                (fleet == null || fleet.ActiveCount == 0);
        }
        public bool TryRoll(Vector3 point, float tierRoll, float speciesRoll)
        {
            if (!IsSpecialRoll(tierRoll) || Active != null || operation.MenuOpen || operation.Finished) return false;
            var weather = WeatherAt(point, operation.AbsoluteHour);
            var candidates = new List<SpecialSpecies>();
            bool hostile = CanStartCrisis();
            for (int i = 0; i < 4; i++) if (Eligible((SpecialSpecies)i, weather, hostile)) candidates.Add((SpecialSpecies)i);
            if (candidates.Count == 0) return false;
            return TrySpawn(candidates[Mathf.Min(candidates.Count - 1, Mathf.FloorToInt(Mathf.Clamp01(speciesRoll) * candidates.Count))], point);
        }
        public bool TrySpawn(SpecialSpecies kind, Vector3 point)
        {
            if (operation == null || player == null || Active != null || operation.MenuOpen || operation.Finished ||
                operation.IsPortSafe(point) || !operation.IsPlayableWater(point, 7) ||
                Vector3.Distance(point, player.transform.position) < 18 ||
                Vector3.Distance(point, player.transform.position) > 90 ||
                !Eligible(kind, WeatherAt(point, operation.AbsoluteHour), CanStartCrisis())) return false;
            var node = new GameObject("Special - " + Name(kind));
            node.transform.SetParent(transform, false); node.transform.position = point;
            Active = node.AddComponent<SpecialEncounter>(); Active.Initialize(this, operation, player, kind);
            operation.Notify(Name(kind) + " 조우" + (Active.Hostile ? " · 붉은 공격 예고를 피하거나 작살로 퇴치하세요" : " · 그물로 발견"), 5);
            return true;
        }
        public bool HasDiscovered(SpecialSpecies kind) => journal.entries.Exists(d => d.species == kind);
        public void Register(SpecialEncounter encounter)
        {
            if (HasDiscovered(encounter.Species)) return;
            var geo = operation.Geographic(encounter.transform.position);
            journal.entries.Add(new Discovery { species = encounter.Species, season = operation.Season,
                sea = operation.NearestPortName + " 인근", latitude = geo.x, longitude = geo.y,
                temperature = operation.TemperatureAt(encounter.transform.position, out _), hour = operation.HourOfDay });
            if (SaveDiscoveries) { PlayerPrefs.SetString(DiscoveryKey, JsonUtility.ToJson(journal)); PlayerPrefs.Save(); }
            operation.Notify("첫 발견 기록 · " + Name(encounter.Species), 5);
        }
        public string Capture(Vector3 center, float radius)
        {
            if (Active == null || Active.Hostile || Vector3.Distance(center, Active.transform.position) > radius) return "";
            var encounter = Active; Register(encounter);
            int fine = encounter.Species == SpecialSpecies.Turtle ? Mathf.Min(20, player.Salvage) : 0;
            if (fine > 0) player.TrySpendSalvage(fine);
            string result = " · " + Name(encounter.Species) + " 발견·방류";
            if (encounter.Species == SpecialSpecies.Turtle) result += " · 보호종 포획 벌금 " + fine + "자원";
            Release(encounter); return result;
        }
        public bool TearsNet(Vector3 center, float radius) => Active != null && Active.Hostile &&
            Vector3.Distance(center, Active.transform.position) <= radius + Active.Radius;
        public void Release(SpecialEncounter encounter)
        {
            if (Active == encounter) Active = null;
            if (encounter != null) { encounter.gameObject.SetActive(false); Destroy(encounter.gameObject); }
        }
    }
}
