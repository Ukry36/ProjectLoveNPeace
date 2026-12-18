using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LoveNPeace.Weather
{
    [AutoStaticsCleanup]
    internal sealed partial class WeatherGridDatabase
    {
        private const string ResourceFolder = "WeatherGrid/";
        private const int HoursPerChunk = 24;
        private static WeatherGridDatabase instance;
        private static readonly string[] FieldNames =
        {
            "windEastward", "windNorthward", "gustSpeed", "localPressure", "humidity",
            "airTemperature", "waterTemperature", "maximumWaveHeight", "significantWaveHeight",
            "averageWaveHeight", "wavePeriod", "waveDirectionSin", "waveDirectionCos"
        };

        private readonly WeatherGridMap map;
        private readonly Dictionary<(int Year, int Month), Month> months = new();
        private readonly System.Random random = new();
        private Month cachedMonth;
        private byte[] cachedArchive;

        internal static WeatherGridDatabase Instance => instance ??= new WeatherGridDatabase();

        private WeatherGridDatabase()
        {
            Manifest data = JsonUtility.FromJson<Manifest>(ReadResource("manifest", asset => asset.text));
            if (data == null || data.format != "buoy-weather-grid-v1" || data.fields.Length != FieldNames.Length)
                throw new InvalidDataException("Unsupported weather grid manifest.");

            var scales = new float[FieldNames.Length];
            for (int i = 0; i < scales.Length; i++)
            {
                if (data.fields[i].name != FieldNames[i] || !(data.fields[i].scale > 0))
                    throw new InvalidDataException($"Unexpected field {i} in the weather grid manifest.");
                scales[i] = data.fields[i].scale;
            }

            var mask = data.seaMask;
            byte[] sea = Inflate(ReadResource(ResourceName(mask.file), asset => asset.bytes),
                0, null, checked(mask.width * mask.height));
            map = new WeatherGridMap(data.grid, mask, sea, scales);
            foreach (var month in data.months)
            {
                month.StartTime = DateTimeOffset.ParseExact(month.startKst, "yyyy-MM-dd'T'HH:mm:sszzz",
                    CultureInfo.InvariantCulture);
                if (month.hours < StageWeatherStream.HourCount || month.hours % HoursPerChunk != 0 ||
                    month.chunks.Length != month.hours / HoursPerChunk)
                    throw new InvalidDataException($"Invalid weather grid calendar for {month.month}.");

                int byteOffset = 0;
                for (int i = 0; i < month.chunks.Length; i++)
                {
                    var chunk = month.chunks[i];
                    if (chunk.firstHour != i * HoursPerChunk || chunk.hours != HoursPerChunk ||
                        chunk.offset != byteOffset || chunk.bytes <= 0 || chunk.rawBytes <= 0)
                        throw new InvalidDataException($"Invalid weather grid chunk {i} for {month.month}.");
                    byteOffset = checked(byteOffset + chunk.bytes);
                }
                if (byteOffset != month.bytes)
                    throw new InvalidDataException($"Invalid weather grid archive size for {month.month}.");
                months.Add((month.StartTime.Year, month.StartTime.Month), month);
            }
        }

        internal bool TryCreatePlayback(double latitude, double longitude, int year, int month, out WeatherGridPlayback playback)
        {
            playback = null;
            if (!months.TryGetValue((year, month), out var data) || !map.Contains(latitude, longitude))
                return false;

            if (cachedMonth != data)
            {
                byte[] archive = ReadResource(ResourceName(data.file), asset => asset.bytes);
                if (archive.Length != data.bytes)
                    throw new InvalidDataException($"Invalid weather grid archive size for {data.month}.");
                cachedArchive = archive;
                cachedMonth = data;
            }

            int startCount = (data.hours - StageWeatherStream.HourCount) / HoursPerChunk + 1;
            int startHour = random.Next(startCount) * HoursPerChunk;
            playback = new WeatherGridPlayback(map, data, cachedArchive, startHour, latitude, longitude);
            return true;
        }

        private static string ResourceName(string file)
        {
            return Path.GetFileNameWithoutExtension(file);
        }

        private static T ReadResource<T>(string name, Func<TextAsset, T> read)
        {
            var asset = Resources.Load<TextAsset>(ResourceFolder + name);
            if (asset == null)
                throw new FileNotFoundException($"Missing weather grid resource {ResourceFolder}{name}.");
            try
            {
                return read(asset);
            }
            finally
            {
                Resources.UnloadAsset(asset);
            }
        }

        internal static byte[] Inflate(byte[] archive, int offset, int? length, int size)
        {
            using var source = new MemoryStream(archive, offset, length ?? archive.Length, writable: false);
            using var gzip = new GZipStream(source, CompressionMode.Decompress);
            var output = new byte[size];
            int count = 0;
            while (count < output.Length)
            {
                int read = gzip.Read(output, count, output.Length - count);
                if (read == 0)
                    throw new InvalidDataException("Truncated weather grid data.");
                count += read;
            }
            if (gzip.ReadByte() != -1)
                throw new InvalidDataException("Unexpected trailing weather grid data.");
            return output;
        }

        // These fields are populated by JsonUtility.
#pragma warning disable CS0649
        [Serializable]
        private sealed class Manifest
        {
            public string format;
            public Grid grid;
            public SeaMask seaMask;
            public Field[] fields;
            public Month[] months;
        }

        [Serializable]
        internal sealed class Grid
        {
            public double west;
            public double south;
            public double stepDegrees;
            public int width;
            public int height;
            public int[] seaIndices;
        }

        [Serializable]
        internal sealed class SeaMask
        {
            public string file;
            public double stepDegrees;
            public int width;
            public int height;
        }

        [Serializable]
        private sealed class Field
        {
            public string name;
            public float scale;
        }

        [Serializable]
        internal sealed class Month
        {
            public string month;
            public string startKst;
            public string file;
            public int hours;
            public int bytes;
            public Chunk[] chunks;
            [NonSerialized] public DateTimeOffset StartTime;
        }

        [Serializable]
        internal sealed class Chunk
        {
            public int firstHour;
            public int hours;
            public int offset;
            public int bytes;
            public int rawBytes;
        }
#pragma warning restore CS0649
    }
}
