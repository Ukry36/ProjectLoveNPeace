using System.Collections.Generic;
using UnityEngine;

namespace KoreanCoast
{
    public enum IllegalBoatState { Patrol, Warning, Chase, Attack, Flee, Defeated }

    public sealed class IllegalFishingBoat : MonoBehaviour
    {
        [SerializeField, Min(0)] private float patrolSpeed = 4f;
        [SerializeField, Min(0.1f)] private float collisionRadius = 5f;
        [SerializeField, Min(1)] private float lifetime = 75f;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(1)] private float maximumHealth = 80;
        [SerializeField, Min(0)] private float chaseSpeed = 12;
        [SerializeField, Min(0)] private float fleeSpeed = 19;
        [SerializeField, Min(1)] private float detectionRange = 48;
        [SerializeField, Min(1)] private float attackRange = 18;
        [SerializeField, Min(0.2f)] private float attackInterval = 2.4f;
        public static IEnumerable<IllegalFishingBoat> Active => Object.FindObjectsByType<IllegalFishingBoat>();
        public IllegalBoatState State { get; private set; }
        public bool IsDefeated => State == IllegalBoatState.Defeated;
        public float Health { get; private set; }
        public float CollisionRadius => collisionRadius;
        private KoreaSailingArea area;
        private KoreanCoastBoatPlayer player;
        private Vector3 center, destination;
        private float expiry, nextDestination, warningUntil, nextAttack, engagementUntil, fleeUntil, nextAggro;
        private bool rewarded;
        private Renderer marker;
        private MaterialPropertyBlock markerColor;
        private IllegalFishingBoatSpawner fleet;
        private FishingOperation operation;
        private float proximityTime, collisionAt;
        private bool fleetEngaged;
        private bool motherShip;
        public float ProximityRemaining => Mathf.Max(0, 3 - proximityTime);
        private static readonly float[] SteeringAngles = { 0, 30, -30, 60, -60, 90, -90, 135, -135, 180 };

        public void ConfigureWeapon(GameObject prefab) => projectilePrefab = prefab;

        public void Initialize(KoreaSailingArea sailingArea, KoreanCoastBoatPlayer target)
        {
            MarineVisualCatalog.ReplaceHull(transform, "boat_enemy");
            area = sailingArea;
            player = target;
            center = destination = transform.position;
            expiry = Time.time + lifetime;
            Health = maximumHealth;
            rewarded = false;
            var node = transform.Find("Illegal Boat Red Marker");
            if (node != null) marker = node.GetComponent<Renderer>();
            SetState(IllegalBoatState.Patrol);
        }

        private void Update() => Tick(Time.deltaTime);

        public void JoinFleet(IllegalFishingBoatSpawner owner, FishingOperation mission, bool mother)
        {
            MarineVisualCatalog.ReplaceHull(transform, mother ? "boat_enemy_lv3" :
                mission.Season == VoyageSeason.Summer ? "boat_enemy" : "boat_enemy_lv2");
            fleet = owner; operation = mission; motherShip = mother;
            maximumHealth *= FleetRules.HealthMultiplier(mission.Season); Health = maximumHealth;
            patrolSpeed *= FleetRules.SpeedMultiplier(mission.Season);
            chaseSpeed *= FleetRules.SpeedMultiplier(mission.Season);
            fleeSpeed *= FleetRules.SpeedMultiplier(mission.Season);
            if (mother) { transform.localScale *= 1.2f; collisionRadius *= 1.2f; }
        }
        public void SetFleetWarning(bool warning)
        { if (!IsDefeated && State != IllegalBoatState.Flee && !fleetEngaged) SetState(warning ? IllegalBoatState.Warning : IllegalBoatState.Patrol); }
        public void SetFleetEngaged(bool value)
        { fleetEngaged = value; if (!IsDefeated && State != IllegalBoatState.Flee) SetState(value ? IllegalBoatState.Chase : IllegalBoatState.Patrol); }
        public void Retreat() => BeginFlee();

        public void Tick(float deltaTime)
        {
            if (area == null || player == null || player.IsSunk || player.OperationStopped) return;
            if (IsDefeated) return;
            if ((fleet == null && Time.time >= expiry) || (transform.position - player.transform.position).sqrMagnitude > 180f * 180f)
            { Destroy(gameObject); return; }
            float distance = Vector3.Distance(transform.position, player.transform.position);
            bool clearShot = area.IsSeaPath(transform.position, player.transform.position, 0.2f);
            if (State == IllegalBoatState.Flee)
            {
                var away = transform.position - player.transform.position;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                Steer(transform.position + away.normalized * 30, fleeSpeed, deltaTime);
                if (distance > 85) { Destroy(gameObject); return; }
                if (Time.time >= fleeUntil)
                { if (fleet != null) Destroy(gameObject); else { center = destination = transform.position; SetState(IllegalBoatState.Patrol); } }
                return;
            }
            if (fleet != null) { TickFleet(distance, clearShot, deltaTime); return; }
            if (!player.CanBeAttacked)
            {
                SetState(IllegalBoatState.Patrol);
                Patrol(deltaTime);
                return;
            }
            if (State == IllegalBoatState.Patrol)
            {
                if (Time.time >= nextAggro && distance < detectionRange && clearShot)
                {
                    warningUntil = Time.time + 1.2f;
                    engagementUntil = Time.time + 22;
                    expiry = Time.time + lifetime;
                    SetState(IllegalBoatState.Warning);
                }
                else Patrol(deltaTime);
                return;
            }
            if (State == IllegalBoatState.Warning)
            {
                if (Time.time >= warningUntil) SetState(IllegalBoatState.Chase);
                return;
            }
            if (distance > 80 || Time.time >= engagementUntil) { BeginFlee(); return; }
            if (distance <= attackRange && clearShot)
            {
                if (State != IllegalBoatState.Attack)
                { nextAttack = Mathf.Max(nextAttack, Time.time + 0.6f); SetState(IllegalBoatState.Attack); }
                if (Time.time >= nextAttack && projectilePrefab != null)
                {
                    Fire();
                    nextAttack = Time.time + attackInterval;
                }
                // Keep space for readable shots instead of pinning the player's hull.
                if (distance < 12) Steer(transform.position + (transform.position - player.transform.position).normalized * 8, 4, deltaTime);
            }
            else
            {
                SetState(IllegalBoatState.Chase);
                Steer(player.transform.position, chaseSpeed, deltaTime);
            }
        }

        private void TickFleet(float distance, bool clearShot, float deltaTime)
        {
            if (!fleetEngaged || !fleet.Engaged || !operation.CanChase || !player.CanBeAttacked)
            { proximityTime = 0; Patrol(deltaTime); return; }
            float near = collisionRadius + player.CollisionRadius + 3;
            bool touching = distance <= near && clearShot;
            proximityTime = touching ? proximityTime + deltaTime : 0;
            if (touching && distance <= collisionRadius + player.CollisionRadius && Time.time >= collisionAt)
            { player.TakeDamage(8); collisionAt = Time.time + 1; }
            if (proximityTime >= 3) { fleet.ReportProximity(this); proximityTime = 0; return; }
            if (distance <= attackRange && clearShot)
            {
                if (State != IllegalBoatState.Attack) { nextAttack = Time.time + .6f; SetState(IllegalBoatState.Attack); }
                if (Time.time >= nextAttack && projectilePrefab != null) { Fire(); nextAttack = Time.time + attackInterval; }
                if (distance > collisionRadius + player.CollisionRadius + .7f) Steer(player.transform.position, chaseSpeed * .7f, deltaTime);
            }
            else { SetState(IllegalBoatState.Chase); Steer(player.transform.position, chaseSpeed, deltaTime); }
        }

        private void Patrol(float deltaTime)
        {
            if (Time.time >= nextDestination && (destination - transform.position).sqrMagnitude < 4)
            {
                nextDestination = Time.time + 2;
                Vector2 offset = Random.insideUnitCircle * 12;
                var candidate = center + new Vector3(offset.x, 0, offset.y);
                if (!area.IsDangerous(candidate) && area.IsSeaPath(transform.position, candidate, collisionRadius)) destination = candidate;
            }
            Steer(destination, patrolSpeed, deltaTime);
        }

        private void Steer(Vector3 goal, float speed, float deltaTime)
        {
            var direction = goal - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude < 0.05f) return;
            float remaining = direction.magnitude;
            direction.Normalize();
            foreach (float angle in SteeringAngles)
            {
                var heading = Quaternion.Euler(0, angle, 0) * direction;
                var probe = transform.position + heading * Mathf.Min(remaining, 6);
                if (area.IsDangerous(probe) || !area.IsSeaPath(transform.position, probe, collisionRadius)) continue;
                var next = area.Move(transform.position, heading * Mathf.Min(remaining, speed * deltaTime), collisionRadius);
                if (area.IsDangerous(next)) continue;
                transform.position = next;
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(heading) * Quaternion.Euler(0, -90, 0), 130 * deltaTime);
                return;
            }
            if (State == IllegalBoatState.Patrol) destination = transform.position;
        }

        private void Fire()
        {
            var direction = player.transform.position - transform.position;
            direction.y = 0;
            direction.Normalize();
            var origin = transform.position + direction * (collisionRadius + 0.6f) + Vector3.up * 1.5f;
            var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.GetComponent<BoatHarpoonProjectile>().Launch(area, player, direction, 14, false, 40, 40);
        }

        public void TakeDamage(float damage)
        {
            if (IsDefeated || damage <= 0) return;
            Health = Mathf.Max(0, Health - damage);
            if (Health <= 0)
            {
                SetState(IllegalBoatState.Defeated);
                if (!rewarded && player != null) { player.AddSalvage(5); rewarded = true; }
                if (operation != null) operation.Notify((motherShip ? "모선" : "불법어선") + " 나포 · 회수 자원 +5");
                if (fleet != null) fleet.ReportCapture();
                Destroy(gameObject, 2);
            }
            else if (Health <= maximumHealth * 0.4f || (player != null && !player.CanBeAttacked)) BeginFlee();
        }

        private void BeginFlee()
        {
            fleeUntil = Time.time + 10;
            nextAggro = Time.time + 24;
            SetState(IllegalBoatState.Flee);
        }

        private void SetState(IllegalBoatState next)
        {
            State = next;
            if (marker == null) return;
            markerColor ??= new MaterialPropertyBlock();
            var color = next == IllegalBoatState.Flee ? Color.cyan : next == IllegalBoatState.Warning ? Color.yellow : next == IllegalBoatState.Defeated ? Color.gray : Color.red;
            markerColor.SetColor("_BaseColor", color);
            marker.SetPropertyBlock(markerColor);
        }

        public void DrawIndicator(Camera camera)
        {
            if (camera == null) return;
            var point = camera.WorldToScreenPoint(transform.position + Vector3.up * 8);
            if (point.z <= 0 || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height) return;
            string[] states = { "순찰", "접근 경보", "추격", "공격", "도주", "나포" };
            var rect = new Rect(point.x - 45, Screen.height - point.y - 30, 90, 24);
            if (rect.Overlaps(KoreaVoyage.HudRect) || rect.Overlaps(VoyageInterface.LoadoutRect)) return;
            GUI.Label(rect, (motherShip ? "모선 " : "") + states[(int)State]);
            if (proximityTime > 0) GUI.Label(new Rect(rect.x - 10, rect.y - 22, 160, 24), "약탈까지 " + ProximityRemaining.ToString("0.0") + "초");
            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(rect.x, rect.y + 22, 80, 5), Texture2D.whiteTexture);
            GUI.color = State == IllegalBoatState.Flee ? Color.cyan : Color.red;
            GUI.DrawTexture(new Rect(rect.x, rect.y + 22, 80 * Health / maximumHealth, 5), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
