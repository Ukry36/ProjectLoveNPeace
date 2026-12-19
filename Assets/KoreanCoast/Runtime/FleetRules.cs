using UnityEngine;

namespace KoreanCoast
{
    // Enemy design values are independent of fish/weather generation.
    public static class FleetRules
    {
        public static readonly VoyageSeason[] Campaign = { VoyageSeason.Summer, VoyageSeason.Autumn, VoyageSeason.Winter, VoyageSeason.Spring };
        private static readonly int[,] Chances = { {39, 52, 33}, {30, 24, 20}, {50, 65, 64}, {59, 45, 22} };
        public static int SpawnPercent(VoyageSeason season, int day) => Chances[(int)season, day <= 2 ? 0 : day <= 5 ? 1 : 2];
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
        public static Vector2Int TargetWaterRange(VoyageSeason season) => season switch
        {
            VoyageSeason.Spring => new Vector2Int(12, 20),
            VoyageSeason.Summer => new Vector2Int(22, 28),
            VoyageSeason.Autumn => new Vector2Int(15, 22),
            _ => new Vector2Int(4, 12)
        };
        public static string FishName(VoyageSeason season) => new[] {"등불오징어", "볕참치", "노을고등어", "서리대구"}[(int)season];
    }
}
