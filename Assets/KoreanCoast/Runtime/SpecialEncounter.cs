using UnityEngine;

namespace KoreanCoast
{
    public enum SpecialPhase { Roaming, Warning, Attack, Recovery }

    public sealed class SpecialEncounter : MonoBehaviour
    {
        private SpecialEncounterDirector director;
        private FishingOperation operation;
        private KoreanCoastBoatPlayer player;
        private Transform visual;
        private Material warningMaterial;
        private GameObject warningRoot;
        private readonly Vector3[] strikes = new Vector3[3];
        private Vector3 heading, dashStart;
        private float age, phaseTime, roamTurn, health;
        private bool dashHit, threatened, strikeResolved;
        public SpecialSpecies Species { get; private set; }
        public SpecialPhase Phase { get; private set; }
        public bool Hostile => Species == SpecialSpecies.Shark || Species == SpecialSpecies.Kraken;
        public float Radius => Species == SpecialSpecies.Kraken ? 5 : Species == SpecialSpecies.Shark ? 3 : 1.6f;
        public float Health => health;
        public float WarningDuration => Species == SpecialSpecies.Shark ? 1 : 1.5f;

        public void Initialize(SpecialEncounterDirector owner, FishingOperation op, KoreanCoastBoatPlayer boat, SpecialSpecies kind)
        {
            director = owner; operation = op; player = boat; Species = kind;
            health = kind == SpecialSpecies.Shark ? 60 : 100;
            string id = new[] { "fish_shark", "fish_octopus", "fish_turtle", "fish_sunfish" }[(int)kind];
            var model = MarineVisualCatalog.Create(id, transform);
            if (model != null) { visual = model.transform; visual.localScale *= kind == SpecialSpecies.Kraken ? 6 : kind == SpecialSpecies.Shark ? 3.5f : 1.7f; }
            heading = (player.transform.position - transform.position).normalized;
            SetPhase(SpecialPhase.Roaming);
        }
        private void Update() => Tick(Time.deltaTime);
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0 || operation == null || operation.MenuOpen || operation.Finished) return;
            age += deltaTime; phaseTime += deltaTime;
            float distance = Vector3.Distance(player.transform.position, transform.position);
            if (age > 90 || distance > 160) { director.Release(this); return; }
            if (Hostile && operation.InSafePort)
            { if (threatened) director.Register(this); director.Release(this); return; }
            if (visual != null) visual.localPosition = Vector3.up * (.45f + Mathf.Sin(age * 2) * .2f);
            if (!Hostile) { Roam(deltaTime); return; }
            // No attack during departure protection, docking, or any other protected state.
            if (!operation.CanChase || !player.CanBeAttacked) { ClearWarning(); SetPhase(SpecialPhase.Roaming); return; }
            if (Phase == SpecialPhase.Roaming)
            {
                heading = (player.transform.position - transform.position).normalized;
                if (distance > 32) Move(heading * 5 * deltaTime);
                else BeginWarning();
            }
            else if (Phase == SpecialPhase.Warning && phaseTime >= WarningDuration)
            { ClearWarning(); SetPhase(SpecialPhase.Attack); dashHit = strikeResolved = false; }
            else if (Phase == SpecialPhase.Attack)
            {
                if (Species == SpecialSpecies.Shark)
                {
                    Vector3 from = transform.position;
                    bool moved = Move(heading * 32 * Mathf.Min(deltaTime, Mathf.Max(0, .9f - (phaseTime - deltaTime))));
                    if (!dashHit && SegmentHit(from, transform.position, player.transform.position, Radius + player.CollisionRadius))
                    { dashHit = player.TakeDamage(18, "상어의 돌진으로 침몰했습니다."); }
                    if (!moved) { EndAttack(!dashHit); return; }
                    if (phaseTime >= .9f) EndAttack(!dashHit);
                }
                else
                {
                    if (!strikeResolved)
                    {
                        strikeResolved = true; bool inside = false;
                        foreach (var strike in strikes) if (Vector3.Distance(strike, player.transform.position) <= 3 + player.CollisionRadius) inside = true;
                        if (inside) player.TakeDamage(12, "크라켄의 촉수 공격으로 침몰했습니다.");
                        else director.Register(this);
                        ShowStrikes(true);
                    }
                    if (phaseTime >= .5f) EndAttack(false);
                }
            }
            else if (Phase == SpecialPhase.Recovery && phaseTime >= 3) SetPhase(SpecialPhase.Roaming);
            Face();
        }
        private void Roam(float deltaTime)
        {
            roamTurn -= deltaTime;
            if (roamTurn <= 0) { roamTurn = 3; float angle = Random.value * Mathf.PI * 2; heading = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)); }
            Move(heading * 1.2f * deltaTime); Face();
        }
        private bool Move(Vector3 offset)
        {
            Vector3 next = transform.position + offset; next.y = 0;
            if (operation.IsPlayableWater(next, Radius) && !operation.IsPortSafe(next) &&
                operation.IsWaterPath(transform.position, next, Radius)) { transform.position = next; return true; }
            // A telegraphed dash must stop at land instead of turning onto an unannounced path.
            if (Phase != SpecialPhase.Attack) heading = -heading;
            return false;
        }
        private void Face() { if (heading.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(0, -90, 0); }
        private void BeginWarning()
        {
            threatened = true; dashStart = transform.position;
            heading = (player.transform.position - dashStart).normalized;
            SetPhase(SpecialPhase.Warning); Face();
            if (Species == SpecialSpecies.Shark)
            {
                NewWarning();
                var line = warningRoot.AddComponent<LineRenderer>(); line.sharedMaterial = warningMaterial;
                line.positionCount = 2; line.widthMultiplier = Radius * 2;
                line.SetPosition(0, dashStart + Vector3.up * .5f);
                line.SetPosition(1, dashStart + heading * 29 + Vector3.up * .5f);
            }
            else
            {
                strikes[0] = player.transform.position;
                strikes[1] = strikes[0] + Vector3.Cross(Vector3.up, heading) * 10;
                strikes[2] = strikes[0] - Vector3.Cross(Vector3.up, heading) * 10;
                ShowStrikes(false);
            }
        }
        private void NewWarning()
        {
            ClearWarning();
            if (warningMaterial == null) { warningMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")); warningMaterial.color = new Color(1, .12f, .08f); }
            warningRoot = new GameObject("Attack Warning - " + Species); warningRoot.transform.SetParent(transform, true);
        }
        private void ShowStrikes(bool impact)
        {
            NewWarning();
            foreach (var point in strikes)
            {
                var ring = FishingOperation.CreateRing(impact ? "Tentacle Impact" : "Tentacle Warning", point, 3, warningMaterial, impact ? 1 : .25f);
                ring.transform.SetParent(warningRoot.transform, true);
            }
        }
        private void EndAttack(bool avoided)
        { ClearWarning(); if (avoided) director.Register(this); SetPhase(SpecialPhase.Recovery); }
        private void SetPhase(SpecialPhase phase) { Phase = phase; phaseTime = 0; }
        private void ClearWarning() { if (warningRoot != null) { warningRoot.SetActive(false); Destroy(warningRoot); warningRoot = null; } }
        public void TakeDamage(float damage)
        {
            if (!Hostile || damage <= 0 || operation.MenuOpen || operation.Finished || !gameObject.activeSelf) return;
            health = Mathf.Max(0, health - damage);
            if (health > 0) return;
            director.Register(this); operation.Notify(SpecialEncounterDirector.Name(Species) + " 퇴치 · 발견 기록"); director.Release(this);
        }
        public static bool SegmentHit(Vector3 from, Vector3 to, Vector3 target, float radius)
        {
            from.y = to.y = target.y = 0; Vector3 segment = to - from;
            float t = segment.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(target - from, segment) / segment.sqrMagnitude) : 0;
            return (target - from - segment * t).sqrMagnitude <= radius * radius;
        }
        private void OnDestroy() { ClearWarning(); if (warningMaterial != null) Destroy(warningMaterial); }
    }
}
