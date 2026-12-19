using System.Collections.Generic;
using UnityEngine;

namespace KoreanCoast
{
    public sealed class IllegalFishingBoatSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private KoreanCoastBoatPlayer player;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private Camera voyageCamera;
        [SerializeField, Min(1)] private float minimumDistance = 38;
        [SerializeField, Min(1)] private float maximumDistance = 55;
        [SerializeField, Min(.1f)] private float spawnClearance = 6;
        private readonly List<IllegalFishingBoat> active = new List<IllegalFishingBoat>();
        private FishingOperation operation;
        private readonly Queue<float> encounterTimes = new Queue<float>();
        private int totalEncounters, highestRolledBracket = -1;
        private bool engaged, withdrawing, encounterOpen;
        private float warningUntil, nextSpawnCheck;
        public int ActiveCount { get { active.RemoveAll(b => b == null || b.IsDefeated); return active.Count; } }
        public bool Engaged => engaged && !withdrawing;
        public bool Warning => warningUntil > 0 && !engaged && !withdrawing;
        public float WarningRemaining => Mathf.Max(0, warningUntil - Time.time);
        public string Status => withdrawing ? "선단 퇴각" : Engaged ? "선단 추격 중" : Warning ? "접근 경보 " + WarningRemaining.ToString("0") + "초" : ActiveCount > 0 ? "선단 순찰" : "주변 선단 없음";

        public void Initialize(GameObject prefab, KoreanCoastBoatPlayer target, KoreaSailingArea area, Camera camera)
        { enemyPrefab = prefab; player = target; sailingArea = area; voyageCamera = camera; }

        public void ResetOperation()
        {
            foreach (var boat in active) if (boat != null) Destroy(boat.gameObject);
            active.Clear(); encounterTimes.Clear(); totalEncounters = 0; highestRolledBracket = -1;
            engaged = withdrawing = encounterOpen = false;
            warningUntil = nextSpawnCheck = 0;
            operation = GetComponent<FishingOperation>();
        }

        private void Update()
        {
            if (operation == null) operation = GetComponent<FishingOperation>();
            if (operation == null || operation.Finished || operation.MenuOpen || player == null) return;
            if (ActiveCount > 0) { if (!withdrawing) UpdateEncounter(); return; }
            if (encounterOpen) FinishEncounter();
            float now = operation.Elapsed;
            if (now < nextSpawnCheck || !operation.CanSpawn) return;

            while (encounterTimes.Count > 0 && now - encounterTimes.Peek() >= 60)
                encounterTimes.Dequeue();
            if (Random.value * 100 < FleetRules.SpawnPercent(operation.Season, totalEncounters, encounterTimes.Count))
                RollSpawn();
            nextSpawnCheck = now + 2;
        }

        private void UpdateEncounter()
        {
            if (Engaged)
            {
                bool far = active.TrueForAll(b => b == null || b.IsDefeated || Vector3.Distance(b.transform.position, player.transform.position) > 85);
                if (operation.InSafePort || far) Withdraw(operation.InSafePort ? "항구 안전 구역 · 추격 해제" : "거리를 벌려 추격에서 벗어났어요");
                return;
            }
            bool detected = operation.CanChase && active.Exists(b => b != null && !b.IsDefeated && b.State != IllegalBoatState.Flee &&
                Vector3.Distance(b.transform.position, player.transform.position) < 62 && sailingArea.IsSeaPath(b.transform.position, player.transform.position, .2f));
            if (!detected) { warningUntil = 0; SetMembersWarning(false); return; }
            int bracket = FleetRules.CargoBracket(operation.Cargo, operation.Capacity);
            if (bracket <= highestRolledBracket) return;
            if (warningUntil == 0)
            {
                warningUntil = Time.time + 5;
                operation.Notify("불법어선 접근! 화물이 많을수록 추격 위험이 커집니다", 5);
                SetMembersWarning(true); return;
            }
            if (Time.time < warningUntil) return;
            highestRolledBracket = bracket; warningUntil = 0;
            engaged = Random.value * 100 < FleetRules.ChasePercent(bracket);
            foreach (var boat in active) if (boat != null) boat.SetFleetEngaged(engaged);
            operation.Notify(engaged ? "불법어선 선단이 추격을 시작합니다!" : "선단이 추격하지 않았어요 · 적재율 상승 시 다시 판단", 4);
        }

        private void SetMembersWarning(bool value)
        { foreach (var boat in active) if (boat != null) boat.SetFleetWarning(value); }

        public bool RollSpawn()
        {
            if (operation == null) operation = GetComponent<FishingOperation>();
            if (enemyPrefab == null || player == null || sailingArea == null || operation == null ||
                !operation.CanSpawn || ActiveCount > 0 || encounterOpen || operation.Elapsed < nextSpawnCheck) return false;
            int count = operation.Season == VoyageSeason.Summer ? 1 : operation.Season == VoyageSeason.Spring ? Random.Range(2, 4) : Random.Range(1, 3);
            var positions = new List<Vector3>(count);
            // Widen the default 38–55 range in both directions, staying within detection range.
            float inner = Mathf.Max(32, minimumDistance);
            float outer = Mathf.Max(inner + 1, maximumDistance);
            for (int expansion = 0; expansion <= 6 && positions.Count < count; expansion += 3)
            {
                float min = Mathf.Max(32, inner - expansion);
                float max = outer + expansion;
                for (int attempt = 0; attempt < 180 && positions.Count < count; attempt++)
                {
                    float angle = Random.value * Mathf.PI * 2;
                    float distance = Random.Range(min, max);
                    Vector3 position = player.transform.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                    if (!operation.IsPlayableWater(position, spawnClearance) || operation.IsPortSafe(position) ||
                        !sailingArea.IsSeaPath(position, player.transform.position, .2f) || positions.Exists(p => Vector3.Distance(p, position) < 14)) continue;
                    positions.Add(position);
                }
            }
            if (positions.Count != count) return false;
            foreach (Vector3 position in positions)
            {
                var instance = Instantiate(enemyPrefab, position, Quaternion.identity);
                var enemy = instance.GetComponent<IllegalFishingBoat>();
                enemy.Initialize(sailingArea, player);
                bool mother = operation.Season == VoyageSeason.Spring && active.Count == 0;
                enemy.JoinFleet(this, operation, mother); active.Add(enemy);
            }
            totalEncounters++;
            encounterTimes.Enqueue(operation.Elapsed);
            encounterOpen = true; engaged = withdrawing = false; warningUntil = 0; highestRolledBracket = -1;
            operation.Notify("불법어선 선단 " + count + "척 출현", 4);
            return true;
        }

        public void ReportProximity(IllegalFishingBoat boat)
        {
            if (!Engaged || operation.Finished || !operation.CanChase || !active.Contains(boat)) return;
            operation.StealCargo(FleetRules.LootLimit(operation.Season)); Withdraw(null);
        }
        public void ReportCapture()
        {
            if (ActiveCount == 0) { operation.Notify("선단 전원 나포 · 추격 종료"); FinishEncounter(); }
        }
        public void Withdraw(string message)
        {
            if (withdrawing) return;
            engaged = false; withdrawing = true; warningUntil = 0;
            foreach (var boat in active) if (boat != null && !boat.IsDefeated) boat.Retreat();
            if (!string.IsNullOrEmpty(message)) operation.Notify(message, 4);
        }
        private void FinishEncounter()
        {
            nextSpawnCheck = operation.Elapsed + 5;
            active.Clear(); engaged = withdrawing = encounterOpen = false; warningUntil = 0;
        }

        public IReadOnlyList<IllegalFishingBoat> Boats => active;
    }
}
