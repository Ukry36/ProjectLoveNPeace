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
        [SerializeField, Min(1)] private float checkInterval = 8f;
        [SerializeField, Range(0, 1)] private float spawnChance = 0.35f;
        [SerializeField, Min(1)] private int maxActive = 3;
        [SerializeField, Min(1)] private float minimumDistance = 24f;
        [SerializeField, Min(1)] private float maximumDistance = 40f;
        [SerializeField, Min(0.1f)] private float spawnClearance = 6f;
        private readonly List<IllegalFishingBoat> active = new List<IllegalFishingBoat>();
        private float nextCheck;
        public int ActiveCount { get { active.RemoveAll(boat => boat == null); return active.Count; } }

        public void Initialize(GameObject prefab, KoreanCoastBoatPlayer target, KoreaSailingArea area, Camera camera)
        {
            enemyPrefab = prefab;
            player = target;
            sailingArea = area;
            voyageCamera = camera;
        }

        private void OnEnable() => nextCheck = Time.time + checkInterval;
        private void Update()
        {
            if (player == null || player.IsSunk || Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;
            RollSpawn();
        }

        public bool RollSpawn()
        {
            if (enemyPrefab == null || player == null || player.IsSunk || sailingArea == null || ActiveCount >= maxActive) return false;
            if (spawnChance <= 0 || (spawnChance < 1 && Random.value >= spawnChance)) return false;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2;
                float distance = Random.Range(minimumDistance, Mathf.Max(minimumDistance, maximumDistance));
                Vector3 position = player.transform.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                Bounds bounds = sailingArea.SailingBounds;
                if (position.x < bounds.min.x + spawnClearance || position.x > bounds.max.x - spawnClearance ||
                    position.z < bounds.min.z + spawnClearance || position.z > bounds.max.z - spawnClearance ||
                    sailingArea.IsDangerous(position) || !sailingArea.IsSeaPath(position, position, spawnClearance)) continue;
                if (voyageCamera != null)
                {
                    Vector3 view = voyageCamera.WorldToViewportPoint(position);
                    if (view.z <= 0 || view.x < 0.08f || view.x > 0.92f || view.y < 0.12f || view.y > 0.88f) continue;
                }
                bool crowded = false;
                foreach (var boat in active)
                    if ((boat.transform.position - position).sqrMagnitude < spawnClearance * spawnClearance * 4) crowded = true;
                if (crowded) continue;
                var instance = Instantiate(enemyPrefab, position, Quaternion.identity);
                var enemy = instance.GetComponent<IllegalFishingBoat>();
                if (enemy == null) { Destroy(instance); return false; }
                enemy.Initialize(sailingArea, player);
                active.Add(enemy);
                return true;
            }
            return false;
        }
    }
}
