using UnityEngine;

namespace KoreanCoast
{
    public static class FishingWaters
    {
        // Korea.fbx port landmarks in X/Z, including the east coast beyond the northern play boundary.
        private static readonly Vector2[] Ports = { new(-121,-59), new(-142,-358), new(-22,-363),
            new(91,-322), new(121,-217), new(53,22), new(-128,-499) };
        public static readonly string[] Names = { "서해 북부","서해 남부","남해 서부","남해 동부","동해 남부","동해 북부","제주 주변" };
        private static readonly int[,] Temperatures = {
            {11,21,16,6},{14,24,19,9},{15,24,20,12},{17,25,21,13},{16,24,20,12},{12,21,16,7},{19,26,23,16}
        };
        public static int Region(Vector3 point)
        {
            Vector2 p = new(point.x,point.z);
            int best = 0;
            for (int i = 1; i < Ports.Length; i++)
                if ((p - Ports[i]).sqrMagnitude < (p - Ports[best]).sqrMagnitude) best = i;
            return best;
        }
        public static float SampleTemperature(Vector3 point, VoyageSeason season)
        {
            Vector2 p = new(point.x, point.z);
            float sum = 0, weights = 0;
            for (int i = 0; i < Ports.Length; i++)
            {
                float w = 1f / Mathf.Max(1, (p - Ports[i]).sqrMagnitude);
                sum += Temperatures[i,(int)season] * w; weights += w;
            }
            return sum / weights;
        }

        // Coast Guard 2025 regional counts (vessels), https://www.data.go.kr/data/15063392/fileData.do
        // Incheon/Pyeongtaek/Taean 2+0+1, Gunsan/Mokpo 0+14, no separate Yeosu office,
        // Tongyeong/Busan/Ulsan 0+0+0, Pohang 0, Donghae 0, Jeju/Seogwipo 2+2.
        private static readonly int[] Captures = {3,14,-1,0,0,0,4};
        // Latest monthly row (2024), https://www.data.go.kr/data/15063382/fileData.do
        private static readonly int[] Months = {9,0,4,3,1,0,0,0,6,5,6,12};
        public static int PatrolPercent(Vector3 point, VoyageSeason season, int day)
        {
            int region = Captures[Region(point)];
            int month = VoyageWeather.MonthForSeason(season);
            float areaWeight = region < 0 ? 1f : Mathf.Lerp(.65f, 1.5f, region / 14f);
            float monthWeight = Mathf.Lerp(.75f, 1.3f, Months[month-1] / 12f);
            return Mathf.Clamp(Mathf.RoundToInt(FleetRules.SpawnPercent(season, day) * areaWeight * monthWeight), 1, 90);
        }
    }
}
