using UnityEngine;

namespace KoreanCoast
{
    public sealed class IllegalFishingBoat : MonoBehaviour
    {
        [SerializeField, Min(0)] private float patrolSpeed = 4f;
        [SerializeField, Min(0.1f)] private float collisionRadius = 5f;
        [SerializeField, Min(1)] private float lifetime = 75f;
        private KoreaSailingArea area;
        private KoreanCoastBoatPlayer player;
        private Vector3 center, destination;
        private float expiry, nextDestination;

        public void Initialize(KoreaSailingArea sailingArea, KoreanCoastBoatPlayer target)
        {
            area = sailingArea;
            player = target;
            center = destination = transform.position;
            expiry = Time.time + lifetime;
        }

        private void Update()
        {
            if (area == null || player == null || player.IsSunk) return;
            if (Time.time >= expiry || (transform.position - player.transform.position).sqrMagnitude > 180f * 180f)
            { Destroy(gameObject); return; }
            if (Time.time >= nextDestination && (destination - transform.position).sqrMagnitude < 4)
            {
                nextDestination = Time.time + 2;
                Vector2 offset = Random.insideUnitCircle * 12;
                var candidate = center + new Vector3(offset.x, 0, offset.y);
                if (!area.IsDangerous(candidate) && area.IsSeaPath(transform.position, candidate, collisionRadius)) destination = candidate;
            }
            var direction = destination - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude < 0.01f) return;
            Vector3 before = transform.position;
            var step = Vector3.ClampMagnitude(direction, patrolSpeed * Time.deltaTime);
            var next = area.Move(before, step, collisionRadius);
            if (area.IsDangerous(next)) { destination = before; return; }
            transform.position = next;
            if ((next - before).sqrMagnitude < 0.00001f) destination = before;
            else transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction) * Quaternion.Euler(0, -90, 0), 100 * Time.deltaTime);
        }
    }
}
