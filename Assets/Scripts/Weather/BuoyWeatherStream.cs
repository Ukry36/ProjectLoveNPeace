using System;
using System.Collections.Generic;
using System.Globalization;

namespace LoveNPeace.Weather
{
    public sealed class BuoyWeatherStream
    {
        public const int HourCount = 7 * 24;

        public int BuoyId { get; }
        public DateTime StartTime => Observations[0].Timestamp;
        public DateTime EndTimeExclusive => StartTime.AddHours(HourCount);
        public IReadOnlyList<BuoyWeatherObservation> Observations { get; }

        internal BuoyWeatherStream(int buoyId, IReadOnlyList<BuoyWeatherObservation> observations)
        {
            BuoyId = buoyId;
            Observations = observations;
        }
    }

    public readonly struct BuoyWeatherObservation
    {
        public DateTime Timestamp { get; }
        public float? WindSpeed { get; }
        public float? WindDirection { get; }
        public float? GustSpeed { get; }
        public float? LocalPressure { get; }
        public float? Humidity { get; }
        public float? AirTemperature { get; }
        public float? WaterTemperature { get; }
        public float? MaximumWaveHeight { get; }
        public float? SignificantWaveHeight { get; }
        public float? AverageWaveHeight { get; }
        public float? WavePeriod { get; }
        public float? WaveDirection { get; }

        internal BuoyWeatherObservation(DateTime timestamp, string[] fields)
        {
            Timestamp = timestamp;
            WindSpeed = ReadMeasurement(fields[2]);
            WindDirection = ReadMeasurement(fields[3]);
            GustSpeed = ReadMeasurement(fields[4]);
            LocalPressure = ReadMeasurement(fields[5]);
            Humidity = ReadMeasurement(fields[6]);
            AirTemperature = ReadMeasurement(fields[7]);
            WaterTemperature = ReadMeasurement(fields[8]);
            MaximumWaveHeight = ReadMeasurement(fields[9]);
            SignificantWaveHeight = ReadMeasurement(fields[10]);
            AverageWaveHeight = ReadMeasurement(fields[11]);
            WavePeriod = ReadMeasurement(fields[12]);
            WaveDirection = ReadMeasurement(fields[13]);
        }

        internal BuoyWeatherObservation(DateTime timestamp, WeatherGridSample sample)
        {
            Timestamp = timestamp;
            WindSpeed = sample.WindSpeed;
            WindDirection = sample.WindDirection;
            GustSpeed = sample.GustSpeed;
            LocalPressure = sample.LocalPressure;
            Humidity = sample.Humidity;
            AirTemperature = sample.AirTemperature;
            WaterTemperature = sample.WaterTemperature;
            MaximumWaveHeight = sample.MaximumWaveHeight;
            SignificantWaveHeight = sample.SignificantWaveHeight;
            AverageWaveHeight = sample.AverageWaveHeight;
            WavePeriod = sample.WavePeriod;
            WaveDirection = sample.WaveDirection;
        }

        private static float? ReadMeasurement(string field)
        {
            return field.Length == 0 ? null : float.Parse(field, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
