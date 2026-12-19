using UnityEngine;

namespace KoreanCoast
{
    // Enemy design values are independent of fish/weather generation.
    public static class FleetRules
    {
        public static readonly VoyageSeason[] Campaign = { VoyageSeason.Summer, VoyageSeason.Autumn, VoyageSeason.Winter, VoyageSeason.Spring };
        public static float SpawnPercent(VoyageSeason season, int totalEncounters, int recentEncounters)
        {
            float chance = season switch
            {
                VoyageSeason.Summer => 25,
                VoyageSeason.Autumn => 35,
                VoyageSeason.Winter => 45,
                VoyageSeason.Spring => 55,
                _ => throw new System.ArgumentOutOfRangeException(nameof(season))
            };
            float multiplier = totalEncounters < 2 ? .5f : 1f;
            if (recentEncounters >= 3) multiplier = Mathf.Min(multiplier, .3f);
            return chance * multiplier;
        }

        public static int CargoBracket(int count, int capacity)
        {
            float ratio = count / (float)Mathf.Max(1, capacity);
            return ratio < .3f ? 0 : ratio < .5f ? 1 : ratio < .7f ? 2 : ratio < .9f ? 3 : 4;
        }
        public static int ChasePercent(int bracket) => new[] {20, 40, 60, 85, 100}[Mathf.Clamp(bracket, 0, 4)];
        public static int LootLimit(VoyageSeason season) => new[] {8, 3, 5, 6}[(int)season];
        public static float HealthMultiplier(VoyageSeason season) => new[] {1.5f, .7f, 1f, 1.3f}[(int)season];
        public static float SpeedMultiplier(VoyageSeason season) => season == VoyageSeason.Summer ? .8f : season == VoyageSeason.Spring ? 1.1f : 1;
        public static int DeliveryTarget(VoyageSeason season) => new[] {40, 55, 65, 75}[(int)season];
        public static string FishName(VoyageSeason season) => new[] {"등불오징어", "볕참치", "노을고등어", "서리대구"}[(int)season];
        public static string FishName(FishKind kind) => FishSpawnRules.All[(int)kind].Name;
    }
}
