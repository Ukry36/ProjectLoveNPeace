using System;
using UnityEngine;

namespace LoveNPeace.Weather
{
    [DisallowMultipleComponent]
    public sealed class StageWeatherPlayer : MonoBehaviour
    {
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private double startingLatitude = 37.4554;
        [SerializeField] private double startingLongitude = 131.1144;
        [SerializeField] private int startingYear = 2025;
        [SerializeField, Range(1, 12)] private int startingMonth = 1;
        [SerializeField, Min(0.01f)] private float secondsPerObservationHour = 1f;
        [Tooltip("Position corresponding to the stage latitude and longitude when playback starts.")]
        [SerializeField] private Transform stageAnchor;
        [SerializeField, Min(1f)] private float metresPerMapUnit = 500f;

        private int observationIndex;
        private Vector2 stageOrigin;
        private double latitudePerUnit, longitudePerUnit;
        private double elapsedSeconds;
        private WeatherGridPlayback playback;

        public StageWeatherStream ActiveStream { get; private set; }
        public bool IsPlaying { get; private set; }
        public BuoyWeatherObservation? CurrentObservation { get; private set; }
        public DateTimeOffset? CurrentWeatherTime => playback == null ? null :
            playback.StartTime.AddHours(IsPlaying ? observationIndex + HourBlend : StageWeatherStream.HourCount);

        private double Interval => Mathf.Max(0.01f, secondsPerObservationHour);
        private float HourBlend => (float)Math.Min(elapsedSeconds / Interval, 1d);

        public event Action<BuoyWeatherObservation> ObservationChanged;
        public event Action<StageWeatherStream> StageCompleted;

        private void Start()
        {
            if (playOnStart && ActiveStream == null &&
                !TryStartStage(startingLatitude, startingLongitude, startingYear, startingMonth))
                Debug.LogWarning($"No seven-day weather stream at ({startingLatitude}, {startingLongitude}) in {startingYear:D4}-{startingMonth:D2}.", this);
        }

        /// <summary>Starts a stage at a WGS84 latitude and longitude in degrees.</summary>
        public bool TryStartStage(double latitude, double longitude, int year, int month)
            => StartPlayback(latitude, longitude, year, month, false);

        public bool TryStartVoyageMonth(int month, float secondsPerDay)
        {
            if (!StartPlayback(startingLatitude, startingLongitude, startingYear, month, true)) return false;
            secondsPerObservationHour = secondsPerDay / 24f;
            return true;
        }

        private bool StartPlayback(double latitude, double longitude, int year, int month, bool koreaVoyage)
        {
            if (!WeatherGridDatabase.Instance.TryCreatePlayback(latitude, longitude, year, month, out var next))
                return false;

            var stream = next.Stream;
            var first = stream.Observations[0];
            var origin = stageAnchor != null ? stageAnchor.position : transform.position;
            stageOrigin = new Vector2(origin.x, origin.z);
            latitudePerUnit = metresPerMapUnit / 111320d;
            longitudePerUnit = latitudePerUnit / Math.Cos(latitude * Math.PI / 180d);
            if (koreaVoyage)
            {
                // Korea.fbx is centred at 38 N, 128 E with kilometre map units (+X east, +Z north).
                latitudePerUnit = 1d / 111.32d;
                longitudePerUnit = latitudePerUnit / Math.Cos(38d * Math.PI / 180d);
                stageOrigin = new Vector2((float)((longitude - 128d) / longitudePerUnit),
                    (float)((latitude - 38d) / latitudePerUnit));
            }
            playback = next;
            ActiveStream = stream;
            observationIndex = 0;
            elapsedSeconds = 0;
            IsPlaying = true;
            CurrentObservation = first;
            ObservationChanged?.Invoke(first);
            return true;
        }

        /// <summary>Samples the stage weather at a WGS84 latitude and longitude in degrees.</summary>
        public bool TrySample(double latitude, double longitude, out WeatherGridSample sample)
        {
            sample = default;
            return playback != null && playback.TrySample(latitude, longitude, observationIndex, HourBlend, out sample);
        }

        /// <summary>Samples a map position where X points east and Z points north.</summary>
        public bool TrySampleWorld(Vector2 worldXZ, out WeatherGridSample sample)
        {
            sample = default;
            if (ActiveStream == null) return false;
            Vector2 offset = worldXZ - stageOrigin;
            return TrySample(ActiveStream.Latitude + offset.y * latitudePerUnit,
                ActiveStream.Longitude + offset.x * longitudePerUnit, out sample);
        }

        public bool TryForecastWorld(Vector2 position, bool next, out WeatherGridSample sample)
        {
            sample = default;
            int hour = observationIndex / 6 * 6 + (next ? 6 : 0);
            if (playback == null || hour >= StageWeatherStream.HourCount) return false;
            Vector2 offset = position - stageOrigin;
            return playback.TrySample(ActiveStream.Latitude + offset.y * latitudePerUnit,
                ActiveStream.Longitude + offset.x * longitudePerUnit, hour, 0, out sample);
        }

        private void Update()
        {
            if (!IsPlaying)
                return;

            playback.PrefetchNextChunk(observationIndex);
            var stream = ActiveStream;
            double interval = Interval;
            elapsedSeconds += Time.deltaTime;
            while (stream == ActiveStream && elapsedSeconds >= interval)
            {
                elapsedSeconds -= interval;
                if (observationIndex == stream.Observations.Count - 1)
                {
                    IsPlaying = false;
                    StageCompleted?.Invoke(stream);
                    return;
                }

                observationIndex++;
                var observation = stream.Observations[observationIndex];
                CurrentObservation = observation;
                ObservationChanged?.Invoke(observation);
            }
        }
    }
}
