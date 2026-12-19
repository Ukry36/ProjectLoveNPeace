using UnityEngine;

namespace KoreanCoast
{
    public sealed class FishingSchool : MonoBehaviour
    {
        public int Count { get; private set; }
        public FishKind Species { get; private set; }
        private KoreaSailingArea area;
        private KoreanCoastBoatPlayer player;
        private FishingOperation operation;
        private Vector3 anchor;
        private Transform[] fish;
        private Vector3[] formation;
        private bool[] fallback;
        private Vector3 heading, destination;
        private float nextWander;
        private const float Clearance = 6;
        private float phase;
        public void Initialize(int count, Material material, KoreaSailingArea sailing, KoreanCoastBoatPlayer boat, FishingOperation mission, VoyageSeason? species = null)
            => Initialize(count, material, sailing, boat, mission, (FishKind)(int)(species ?? mission.Season));
        public void Initialize(int count, Material material, KoreaSailingArea sailing, KoreanCoastBoatPlayer boat, FishingOperation mission, FishKind species)
        {
            Count = count; area = sailing; player = boat; operation = mission; anchor = transform.position; phase = Random.value * 6;
            Species = species;
            fish = new Transform[count];
            formation = new Vector3[count]; fallback = new bool[count];
            heading = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.right;
            destination = anchor;
            for (int i = 0; i < count; i++)
            {
                string id = FishSpawnRules.All[(int)Species].Model;
                var node = MarineVisualCatalog.Create(id, transform);
                if (node == null)
                {
                    fallback[i] = true;
                    node = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Destroy(node.GetComponent<Collider>());
                    node.transform.SetParent(transform, false);
                    node.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    node.transform.localScale = new Vector3(.45f, 1, .25f);
                    node.GetComponent<Renderer>().sharedMaterial = material;
                }
                fish[i] = node.transform;
                // Filled, irregular cluster: different depths and spacing, no ring orbit.
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    Vector2 scatter = Random.insideUnitCircle;
                    var offset = new Vector3(scatter.x * 3.4f, Random.Range(.3f, .6f), scatter.y * 2.4f);
                    bool separated = true;
                    for (int j = 0; j < i; j++)
                        if ((offset - formation[j]).sqrMagnitude < 1.3f) { separated = false; break; }
                    formation[i] = offset;
                    if (separated) break;
                }
            }
            PoseFish(0);
        }
        private void Update()
        {
            if (player == null || operation.Finished || operation.MenuOpen) return;
            Vector3 away = transform.position - player.transform.position; away.y = 0;
            bool fleeing = away.sqrMagnitude < 12 * 12;
            if (!fleeing && (Time.time >= nextWander || (destination - transform.position).sqrMagnitude < 4))
            {
                nextWander = Time.time + Random.Range(5f, 9f);
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    Vector2 offset = Random.insideUnitCircle * 14;
                    Vector3 candidate = anchor + new Vector3(offset.x, 0, offset.y);
                    if (operation.IsPlayableWater(candidate, Clearance) && area.IsSeaPath(transform.position, candidate, Clearance))
                    { destination = candidate; break; }
                }
            }
            Vector3 desired = fleeing ? away : destination - transform.position;
            desired.y = 0;
            if (desired.sqrMagnitude > .01f)
                heading = Vector3.RotateTowards(heading, desired.normalized, Time.deltaTime * (fleeing ? 1.8f : .65f), 0).normalized;
            Vector3 next = transform.position + heading * (Time.deltaTime * (fleeing ? 3.6f : 1.8f));
            if (operation.IsPlayableWater(next, Clearance) && area.IsSeaPath(transform.position, next, Clearance)) transform.position = next;
            else { destination = anchor; nextWander = 0; }
            PoseFish(Time.time);
        }

        private void PoseFish(float time)
        {
            Quaternion facing = Quaternion.FromToRotation(Vector3.right, heading);
            for (int i = 0; i < fish.Length; i++)
                if (fish[i] != null)
                {
                    float swim = time * 2.4f + phase + i * 1.7f;
                    var offset = formation[i] + new Vector3(Mathf.Sin(swim * .7f) * .12f, Mathf.Sin(swim) * .04f, Mathf.Sin(swim) * .18f);
                    fish[i].localPosition = facing * offset;
                    fish[i].localRotation = facing * Quaternion.Euler(0, Mathf.Sin(swim) * 6, 0) *
                        (fallback[i] ? Quaternion.Euler(90, 0, 0) : Quaternion.identity);
                }
        }
        public int Take(int amount)
        {
            int taken = Mathf.Min(Count, Mathf.Max(0, amount)); Count -= taken;
            for (int i = Count; i < fish.Length; i++) if (fish[i] != null) { Destroy(fish[i].gameObject); fish[i] = null; }
            if (Count == 0) Destroy(gameObject);
            return taken;
        }
    }
}
