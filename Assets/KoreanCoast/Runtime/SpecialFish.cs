using UnityEngine;

namespace KoreanCoast
{
    public sealed class SpecialFish : MonoBehaviour
    {
        private FishingOperation mission;
        private KoreanCoastBoatPlayer boat;
        private KoreaSailingArea area;
        private Vector3 destination;
        private LineRenderer warning;
        private float deadline, expires;
        private bool attacking, hit;
        private Material skin;
        public int Species { get; private set; }
        public bool Resolved { get; private set; }
        public bool Hostile => Species == FishSpecies.Shark || Species == FishSpecies.Octopus;

        public void Initialize(int species, FishingOperation op, KoreanCoastBoatPlayer player, KoreaSailingArea sea, SpecialFishModels assets)
        {
            Species = species; mission = op; boat = player; area = sea;
            expires = Time.time + 90;
            int index = species - FishSpecies.Shark;
            var model = Instantiate(assets.models[index], transform);
            var renderers = model.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            skin = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            skin.mainTexture = assets.textures[index];
            foreach (var renderer in renderers) { renderer.sharedMaterial = skin; bounds.Encapsulate(renderer.bounds); }
            float scale = (Hostile ? 7f : 4f) / Mathf.Max(.01f, bounds.size.magnitude);
            Vector3 offset = (bounds.center - model.transform.position) * scale;
            model.transform.localScale *= scale;
            model.transform.position = transform.position + Vector3.up * .6f - offset;
        }

        private void Update()
        {
            if (Resolved || mission == null || mission.MenuOpen || mission.Finished) return;
            float distance = Vector3.Distance(transform.position, boat.transform.position);
            if (distance > 140 || Time.time >= expires) { Leave(attacking && !hit); return; }
            if (!Hostile) return;
            if (mission.NetActive && Vector3.Distance(transform.position, mission.NetPosition) <= mission.NetRadius)
                mission.TearNet();
            if (mission.InSafePort) { if (warning != null) Leave(false); return; }
            if (warning == null)
            {
                if (distance > (Species == FishSpecies.Shark ? 24 : 15)) return;
                Vector3 direction = (boat.transform.position - transform.position).normalized;
                destination = Species == FishSpecies.Shark ? boat.transform.position + direction * 6 : transform.position;
                if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(direction);
                float radius = Species == FishSpecies.Shark ? 4 : 16;
                Vector3 center = Species == FishSpecies.Shark ? boat.transform.position : transform.position;
                warning = FishingOperation.CreateRing("특별종 공격 범위", center, radius, mission.WarningRingMaterial, .4f);
                deadline = Time.time + 1;
                mission.Notify(Species == FishSpecies.Shark ? "상어 돌진! 옆으로 피하세요" : "대왕문어 촉수! 원 밖으로 피하세요");
                return;
            }
            if (Time.time < deadline) return;
            if (Species == FishSpecies.Octopus)
            {
                if (distance <= 16) HitBoat();
                Leave(!hit); return;
            }
            if (!attacking) { attacking = true; expires = Time.time + 2; }
            Vector3 next = Vector3.MoveTowards(transform.position, destination, 32 * Time.deltaTime);
            if (!area.IsSeaPath(transform.position, next, 1)) { Leave(!hit); return; }
            float along;
            if (!hit && BoatHarpoonProjectile.Intersects(transform.position, next, boat.transform.position, boat.CollisionRadius + 1.5f, out along))
                HitBoat();
            transform.position = next;
            if ((next - destination).sqrMagnitude < .1f) Leave(!hit);
        }
        private void HitBoat()
        {
            hit = true;
            boat.TakeDamage(15, FishSpecies.All[Species].Name + "의 공격으로 침몰했습니다.");
        }
        public void Harpooned() { if (Hostile) Leave(true); }
        public void Capture()
        {
            if (Hostile || Resolved) return;
            if (Species == FishSpecies.Turtle) mission.FineTurtle();
            mission.PlayCue("19_rare_fish");
            Leave(true);
        }
        private void Leave(bool discovered)
        {
            if (Resolved) return;
            Resolved = true;
            if (discovered) mission.RecordDiscovery(Species, transform.position);
            Destroy(gameObject);
        }
        private void OnDestroy()
        {
            if (warning != null) Destroy(warning.gameObject);
            if (skin != null) Destroy(skin);
        }
    }
}
