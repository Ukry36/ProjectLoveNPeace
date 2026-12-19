using UnityEngine;

namespace KoreanCoast
{
    public sealed class BoatHarpoonProjectile : MonoBehaviour
    {
        private KoreaSailingArea area;
        private KoreanCoastBoatPlayer player;
        private Vector3 direction;
        private float damage, speed, remaining;
        private bool targetsEnemies, launched;

        public void Launch(KoreaSailingArea sailingArea, KoreanCoastBoatPlayer target, Vector3 heading,
            float hitDamage, bool enemyTargets, float travelSpeed, float range)
        {
            MarineVisualCatalog.ReplaceHull(transform, "proj_harpoon");
            area = sailingArea; player = target; direction = heading.normalized;
            damage = hitDamage; targetsEnemies = enemyTargets; speed = travelSpeed; remaining = range; launched = true;
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0, -90, 0);
        }

        private void Update()
        {
            if (player?.Operation?.OverlayOpen == true) return;
            if (!launched || player == null || player.IsSunk || player.OperationStopped) { Destroy(gameObject); return; }
            float travel = Mathf.Min(speed * Time.deltaTime, remaining);
            Vector3 from = transform.position, to = from + direction * travel;
            if (area == null || !area.IsSeaPath(from, to, 0.1f)) { Destroy(gameObject); return; }
            if (targetsEnemies)
            {
                IllegalFishingBoat closest = null;
                float nearest = float.PositiveInfinity;
                foreach (var enemy in IllegalFishingBoat.Active)
                {
                    if (enemy == null || enemy.IsDefeated) continue;
                    if (Intersects(from, to, enemy.transform.position, enemy.CollisionRadius, out float along) && along < nearest)
                    { closest = enemy; nearest = along; }
                }
                var special = player.Operation != null && player.Operation.Specials != null ? player.Operation.Specials.Active : null;
                if (special != null && special.Hostile && Intersects(from, to, special.transform.position, special.Radius, out float specialAlong) && specialAlong < nearest)
                { special.TakeDamage(damage); Destroy(gameObject); return; }
                if (closest != null) { closest.TakeDamage(damage); Destroy(gameObject); return; }
            }
            else if (Intersects(from, to, player.transform.position, player.CollisionRadius, out _))
            { player.TakeDamage(damage); Destroy(gameObject); return; }
            transform.position = to;
            remaining -= travel;
            if (remaining <= 0) Destroy(gameObject);
        }

        private static bool Intersects(Vector3 from, Vector3 to, Vector3 target, float radius, out float along)
        {
            from.y = to.y = target.y = 0;
            var segment = to - from;
            along = segment.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(target - from, segment) / segment.sqrMagnitude) : 0;
            return (target - from - segment * along).sqrMagnitude <= radius * radius;
        }
    }
}
