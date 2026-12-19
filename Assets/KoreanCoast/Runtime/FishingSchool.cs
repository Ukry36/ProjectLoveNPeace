using UnityEngine;

namespace KoreanCoast
{
    public sealed class FishingSchool : MonoBehaviour
    {
        public int Count { get; private set; }
        public VoyageSeason Species { get; private set; }
        private KoreaSailingArea area;
        private KoreanCoastBoatPlayer player;
        private FishingOperation operation;
        private Vector3 anchor;
        private Transform[] fish;
        private float phase;
        public void Initialize(int count, Material material, KoreaSailingArea sailing, KoreanCoastBoatPlayer boat, FishingOperation mission, VoyageSeason? species = null)
        {
            Count = count; area = sailing; player = boat; operation = mission; anchor = transform.position; phase = Random.value * 6;
            Species = species ?? mission.Season;
            fish = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                string id = Species == VoyageSeason.Spring ? "fish_squid" : Species == VoyageSeason.Summer ? "fish_tuna" : "fish_mackerel";
                var node = MarineVisualCatalog.Create(id, transform);
                if (node == null)
                {
                    node = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Destroy(node.GetComponent<Collider>());
                    node.transform.SetParent(transform, false);
                    node.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    node.transform.localScale = new Vector3(.45f, 1, .25f);
                    node.GetComponent<Renderer>().sharedMaterial = material;
                }
                fish[i] = node.transform;
            }
        }
        private void Update()
        {
            if (player == null || operation.Finished || operation.MenuOpen) return;
            Vector3 away = transform.position - player.transform.position; away.y = 0;
            Vector3 goal = away.magnitude < 8 ? transform.position + away.normalized * 3 : anchor;
            Vector3 next = Vector3.MoveTowards(transform.position, goal, Time.deltaTime * 1.8f);
            if (operation.IsPlayableWater(next, 4) && area.IsSeaPath(transform.position, next, 4)) transform.position = next;
            for (int i = 0; i < fish.Length; i++)
                if (fish[i] != null)
                {
                    float angle = i * 2.4f + phase + Time.time * .6f;
                    fish[i].localPosition = new Vector3(Mathf.Sin(i * 2.4f + phase + Time.time * .6f) * 3,
                        .25f, Mathf.Cos(i * 2.4f + phase + Time.time * .6f) * 3);
                    fish[i].localRotation = Quaternion.Euler(0, angle * Mathf.Rad2Deg, 0);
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
