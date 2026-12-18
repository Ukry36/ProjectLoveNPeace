using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LoveNPeace.Weather
{
    [AutoStaticsCleanup]
    public sealed partial class BuoyWeatherDatabase
    {
        private const string ResourcePath = "buoy_weather_2025_14day";
        private const string CsvHeader =
            "Place,Time,Wind Speed(m/s),Wind Direction(deg),Gust Speed(m/s),Local Pressure(hPa)," +
            "Humidity (%),Air Temperature(°C),Water Temperature(°C),Maximum Wave Height(m)," +
            "Significant Wave Height(m),Average Wave Height(m),Wave Period(sec),Wave Direction(deg)";

        private static BuoyWeatherDatabase instance;
        private readonly System.Random random = new System.Random();
        private readonly Dictionary<(int BuoyId, int Year, int Month),
            (List<BuoyWeatherObservation> Rows, List<int> Starts)> months = new();

        public static BuoyWeatherDatabase Instance => instance ??= Load();

        // Only buoy/month combinations with at least one complete seven-day window.
        public IReadOnlyList<(int BuoyId, int Year, int Month)> AvailableStages { get; }

        public BuoyWeatherDatabase(string csv)
        {
            var grouped = ReadObservations(csv);
            var available = new List<(int BuoyId, int Year, int Month)>();

            foreach (var group in grouped)
            {
                var rows = group.Value;
                rows.Sort((left, right) => left.Timestamp.CompareTo(right.Timestamp));
                for (int index = 1; index < rows.Count; index++)
                {
                    if (rows[index].Timestamp == rows[index - 1].Timestamp)
                        throw new FormatException($"Duplicate observation for buoy {group.Key.BuoyId} at {rows[index].Timestamp:yyyy-MM-dd HH:mm}.");
                }

                var starts = new List<int>();
                int startHour = rows[0].Timestamp.Hour;
                for (int index = 0; index <= rows.Count - BuoyWeatherStream.HourCount; index++)
                {
                    DateTime start = rows[index].Timestamp;
                    DateTime last = rows[index + BuoyWeatherStream.HourCount - 1].Timestamp;
                    // Rows are unique, sorted and on the hour, so matching endpoints imply no gaps.
                    if (start.Hour == startHour && last - start == TimeSpan.FromHours(BuoyWeatherStream.HourCount - 1))
                        starts.Add(index);
                }

                if (starts.Count == 0)
                    continue;

                months.Add(group.Key, (rows, starts));
                available.Add(group.Key);
            }

            available.Sort();
            AvailableStages = available.AsReadOnly();
        }

        public bool TryCreateStream(int buoyId, int year, int month, out BuoyWeatherStream stream)
        {
            if (!months.TryGetValue((buoyId, year, month), out var data))
            {
                stream = null;
                return false;
            }

            int start = data.Starts[random.Next(data.Starts.Count)];
            var observations = data.Rows.GetRange(start, BuoyWeatherStream.HourCount).AsReadOnly();
            stream = new BuoyWeatherStream(buoyId, observations);
            return true;
        }

        private static BuoyWeatherDatabase Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
                throw new InvalidOperationException($"Missing weather CSV in Resources/{ResourcePath}.csv.");

            return new BuoyWeatherDatabase(asset.text);
        }

        private static Dictionary<(int BuoyId, int Year, int Month), List<BuoyWeatherObservation>> ReadObservations(string csv)
        {
            using var reader = new StringReader(csv);
            if (reader.ReadLine()?.TrimStart('\uFEFF') != CsvHeader)
                throw new FormatException("Unexpected buoy weather CSV header.");

            var groups = new Dictionary<(int BuoyId, int Year, int Month), List<BuoyWeatherObservation>>();
            int lineNumber = 1;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] fields = line.Split(',');
                if (fields.Length != 14 ||
                    !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out int buoyId) ||
                    !DateTime.TryParseExact(fields[1], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out DateTime timestamp) || timestamp.Minute != 0)
                {
                    throw new FormatException($"Invalid buoy weather CSV row at line {lineNumber}.");
                }

                var key = (buoyId, timestamp.Year, timestamp.Month);
                if (!groups.TryGetValue(key, out var observations))
                {
                    observations = new List<BuoyWeatherObservation>();
                    groups.Add(key, observations);
                }

                try
                {
                    observations.Add(new BuoyWeatherObservation(timestamp, fields));
                }
                catch (FormatException exception)
                {
                    throw new FormatException($"Invalid measurement in buoy weather CSV at line {lineNumber}.", exception);
                }
            }

            return groups;
        }
    }
}
