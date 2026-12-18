using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Threading.Tasks;
#endif
using UnityEngine;

namespace LoveNPeace.Weather
{
    public sealed class StageWeatherStream
    {
        public const int HourCount = 7 * 24;

        public double Latitude { get; }
        public double Longitude { get; }
        public DateTime StartTime { get; }
        public DateTime EndTimeExclusive => StartTime.AddHours(HourCount);
        public IReadOnlyList<BuoyWeatherObservation> Observations { get; }

        internal StageWeatherStream(double latitude, double longitude, DateTime startTime,
            IReadOnlyList<BuoyWeatherObservation> observations)
        {
            Latitude = latitude;
            Longitude = longitude;
            StartTime = startTime;
            Observations = observations;
        }
    }

    public readonly struct WeatherGridSample
    {
        public Vector2 WindEastNorth { get; }
        public float WindSpeed => WindEastNorth.magnitude;
        public float? WindDirection => Bearing(-WindEastNorth);
        public float GustSpeed { get; }
        public float LocalPressure { get; }
        public float Humidity { get; }
        public float AirTemperature { get; }
        public float WaterTemperature { get; }
        public float MaximumWaveHeight { get; }
        public float SignificantWaveHeight { get; }
        public float AverageWaveHeight { get; }
        public float WavePeriod { get; }
        public Vector2 WaveDirectionComponents { get; }
        public float? WaveDirection => Bearing(WaveDirectionComponents);

        internal WeatherGridSample(ReadOnlySpan<float> fields)
        {
            WindEastNorth = new Vector2(fields[0], fields[1]);
            GustSpeed = fields[2];
            LocalPressure = fields[3];
            Humidity = fields[4];
            AirTemperature = fields[5];
            WaterTemperature = fields[6];
            MaximumWaveHeight = fields[7];
            SignificantWaveHeight = fields[8];
            AverageWaveHeight = fields[9];
            WavePeriod = fields[10];
            WaveDirectionComponents = new Vector2(fields[11], fields[12]);
        }

        private static float? Bearing(Vector2 components)
        {
            if (components.sqrMagnitude < 0.000001f)
                return null;

            return Mathf.Repeat(Mathf.Atan2(components.x, components.y) * Mathf.Rad2Deg, 360f);
        }
    }

    internal sealed class WeatherGridPlayback
    {
        private const int HoursPerChunk = 24;
        private readonly WeatherGridMap map;
        private readonly WeatherGridDatabase.Month month;
        private readonly byte[] archive;
        private readonly int startHour;
        private (int Index, short[] Values) recent = (-1, null);
        private (int Index, short[] Values) previous = (-1, null);
#if !UNITY_WEBGL || UNITY_EDITOR
        private int pendingIndex = -1;
        private Task<short[]> pending;
#endif

        internal StageWeatherStream Stream { get; }
        internal DateTimeOffset StartTime => month.StartTime.AddHours(startHour);

        internal WeatherGridPlayback(WeatherGridMap map, WeatherGridDatabase.Month month, byte[] archive,
            int startHour, double latitude, double longitude)
        {
            this.map = map;
            this.month = month;
            this.archive = archive;
            this.startHour = startHour;
            Stream = new StageWeatherStream(latitude, longitude, StartTime.DateTime, new StageObservations(this));
        }

        internal bool TrySample(double latitude, double longitude, int hour, float blend, out WeatherGridSample sample)
        {
            int first = startHour + hour;
            int second = blend > 0f && hour < StageWeatherStream.HourCount - 1 ? first + 1 : first;
            var firstFrame = GetFrame(first);
            var secondFrame = first == second ? firstFrame : GetFrame(second);
            return map.TrySample(latitude, longitude, firstFrame, secondFrame, blend, out sample);
        }

        internal void PrefetchNextChunk(int hour)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            int next = (startHour + hour) / HoursPerChunk + 1;
            if (pending != null || recent.Index == next || previous.Index == next ||
                next > (startHour + StageWeatherStream.HourCount - 1) / HoursPerChunk)
                return;

            short[] reusable = previous.Values;
            previous = (-1, null);
            pendingIndex = next;
            pending = Task.Run(() => ReadChunk(next, reusable));
#endif
        }

        private ReadOnlySpan<short> GetFrame(int hour)
        {
            int index = hour / HoursPerChunk;
            if (recent.Index != index)
            {
                if (previous.Index == index)
                    (recent, previous) = (previous, recent);
                else
                {
                    var decoded = LoadChunk(index);
                    previous = recent;
                    recent = (index, decoded);
                }
            }

            int frameSize = map.FieldCount * map.SeaNodeCount;
            return recent.Values.AsSpan(hour % HoursPerChunk * frameSize, frameSize);
        }

        private short[] LoadChunk(int index)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (pendingIndex == index)
            {
                var requested = pending;
                pending = null;
                pendingIndex = -1;
                return requested.GetAwaiter().GetResult();
            }
#endif
            short[] reusable = previous.Values;
            previous = (-1, null);
            return ReadChunk(index, reusable);
        }

        private short[] ReadChunk(int index, short[] reusable)
        {
            var chunk = month.chunks[index];
            var raw = WeatherGridDatabase.Inflate(archive, chunk.offset, chunk.bytes, chunk.rawBytes);
            return Decode(raw, chunk.hours, map.FieldCount, map.SeaNodeCount, reusable);
        }

        private static short[] Decode(byte[] raw, int hours, int fields, int seaNodes, short[] buffer)
        {
            int frameSize = fields * seaNodes;
            var values = buffer ?? new short[hours * frameSize];
            int offset = 0;
            for (int hour = 0; hour < hours; hour++)
            {
                int index = hour * frameSize;
                for (int field = 0; field < fields; field++)
                {
                    int delta = 0;
                    for (int node = 0; node < seaNodes; node++, index++)
                    {
                        int packed = 0;
                        for (int shift = 0; ; shift += 7)
                        {
                            if (shift == 21 || offset >= raw.Length)
                                throw new InvalidDataException("Invalid weather grid integer.");
                            byte octet = raw[offset++];
                            packed |= (octet & 127) << shift;
                            if ((octet & 128) == 0)
                                break;
                        }

                        delta += (packed >> 1) ^ -(packed & 1);
                        int value = delta + (hour == 0 ? 0 : values[index - frameSize]);
                        if (value < short.MinValue || value > short.MaxValue)
                            throw new InvalidDataException("Weather grid sample is out of range.");
                        values[index] = (short)value;
                    }
                }
            }

            if (offset != raw.Length)
                throw new InvalidDataException("Unexpected trailing weather grid samples.");
            return values;
        }

        private sealed class StageObservations : IReadOnlyList<BuoyWeatherObservation>
        {
            private readonly WeatherGridPlayback playback;

            public int Count => StageWeatherStream.HourCount;

            public StageObservations(WeatherGridPlayback playback) => this.playback = playback;

            public BuoyWeatherObservation this[int index]
            {
                get
                {
                    if ((uint)index >= Count)
                        throw new ArgumentOutOfRangeException(nameof(index));
                    var stream = playback.Stream;
                    if (!playback.TrySample(stream.Latitude, stream.Longitude, index, 0f, out var sample))
                        throw new InvalidDataException("The stage coordinates are outside the weather grid sea mask.");
                    return new BuoyWeatherObservation(stream.StartTime.AddHours(index), sample);
                }
            }

            public IEnumerator<BuoyWeatherObservation> GetEnumerator()
            {
                for (int i = 0; i < Count; i++)
                    yield return this[i];
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
