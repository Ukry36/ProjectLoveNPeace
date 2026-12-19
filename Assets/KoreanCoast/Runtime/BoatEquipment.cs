using UnityEngine;

namespace KoreanCoast
{
    public enum BoatGear { None, Engine, Harpoon, Hold, Lamp }

    public sealed class BoatEquipment : MonoBehaviour
    {
        [SerializeField] private BoatGear equipped = BoatGear.Engine;
        [SerializeField] private Transform hullMotion;
        [SerializeField] private GameObject[] gearVisuals;
        [SerializeField] private Light deckLamp;
        private KoreanCoastBoatPlayer player;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private float recoil, impact;
        private BoatGear applied = (BoatGear)(-1);
        private readonly int[] upgradeLevels = new int[5];
        private static readonly string[] Names = { "없음", "엔진", "작살 강화", "어창", "등불" };
        public BoatGear Equipped => equipped;
        private int extraGear;
        public int Slots { get; private set; } = 1;
        public int Mask => extraGear | (equipped == BoatGear.None ? 0 : 1 << (int)equipped);
        public bool Has(BoatGear gear) => (Mask & (1 << (int)gear)) != 0;
        public string LoadoutName => Mask == 0 ? Names[0] : string.Join("·", System.Array.FindAll(Names, n => Has((BoatGear)System.Array.IndexOf(Names, n))));
        public void SetSlots(int count) => Slots = Mathf.Clamp(count, 1, 3);
        public void Export(VoyageProgress p)
        {
            p.gearMask = Mask;
            System.Array.Copy(upgradeLevels, p.gearLevels, upgradeLevels.Length);
        }
        public void Restore(VoyageProgress p)
        {
            SetSlots(p.hullTier);
            System.Array.Copy(p.gearLevels, upgradeLevels, upgradeLevels.Length);
            equipped = BoatGear.None; extraGear = 0;
            for (int i = 1; i <= 4; i++) if ((p.gearMask & (1 << i)) != 0) Equip((BoatGear)i);
            ApplyGear();
        }
        public float SpeedMultiplier => Has(BoatGear.Engine) ? 1.15f + Level(BoatGear.Engine) * .1f : 1;
        public float WindMultiplier => Has(BoatGear.Engine) ? .75f - Level(BoatGear.Engine) * .1f : 1;
        public float HarpoonDamageMultiplier => Has(BoatGear.Harpoon) ? 1.3f + Level(BoatGear.Harpoon) * .2f : 1;
        public int CargoCapacityFor(BoatGear gear) => gear == BoatGear.Hold ? 36 + Level(BoatGear.Hold) * 6 : 24;
        public int CargoCapacity => Has(BoatGear.Hold) ? CargoCapacityFor(BoatGear.Hold) : 24;
        public int Level(BoatGear gear) => upgradeLevels[Mathf.Clamp((int)gear, 0, 4)];
        public int UpgradeCost(BoatGear gear) => (gear == BoatGear.Hold || gear == BoatGear.Lamp ? 35 : 40) + Level(gear) * 20;
        public string GearName(BoatGear gear) => Names[(int)gear];
        public bool BuyUpgrade(BoatGear gear)
        {
            if (player == null || player.Operation == null || !player.Operation.MenuOpen || player.Operation.Finished ||
                gear == BoatGear.None || (int)gear < 0 || (int)gear > 4 || Level(gear) >= 3 || !player.TrySpendSalvage(UpgradeCost(gear))) return false;
            upgradeLevels[(int)gear]++; Equip(gear);
            player.Operation.SaveEquipment();
            player.Operation.Notify(Names[(int)gear] + " 강화 및 장착 완료"); return true;
        }
        public float MotionAmplitude => Has(BoatGear.Hold) ? 0.035f : Has(BoatGear.Engine) ? 0.11f : 0.07f;

        public void Initialize(Transform pivot, GameObject[] visuals, Light lamp)
        {
            hullMotion = pivot;
            gearVisuals = visuals;
            deckLamp = lamp;
            ApplyGear();
        }

        private void Awake()
        {
            player = GetComponent<KoreanCoastBoatPlayer>();
            if (hullMotion != null) { restPosition = hullMotion.localPosition; restRotation = hullMotion.localRotation; }
            ApplyGear();
        }

        public void Equip(BoatGear next)
        {
            if (player != null && player.IsSunk) return;
            if ((int)next < 0 || (int)next > 4) return;
            if (next != BoatGear.None && Has(next)) return;
            int retained = next == BoatGear.None ? 0 : extraGear;
            if (next != BoatGear.None && CountEquipped() < Slots) retained = Mask;
            if (!CanRemoveHold(retained | (1 << (int)next))) return;
            extraGear = retained; equipped = next;
            ApplyGear();
        }

        public void Unequip(BoatGear gear)
        {
            int remaining = Mask & ~(1 << (int)gear);
            if (!Has(gear) || !CanRemoveHold(remaining)) return;
            extraGear = remaining; equipped = BoatGear.None;
            for (int i = 1; i <= 4; i++)
                if ((remaining & (1 << i)) != 0) { equipped = (BoatGear)i; extraGear &= ~(1 << i); break; }
            ApplyGear();
        }
        private bool CanRemoveHold(int mask)
        {
            if ((mask & (1 << (int)BoatGear.Hold)) != 0 || player == null || player.Operation == null || player.Operation.Cargo <= 24) return true;
            player.Operation.Notify("화물이 24마리 이하일 때 어창 장비를 교체할 수 있어요"); return false;
        }
        private int CountEquipped()
        {
            int total = 0;
            for (int i = 1; i <= 4; i++) if (Has((BoatGear)i)) total++;
            return total;
        }
        private void ApplyGear()
        {
            applied = equipped;
            if (gearVisuals != null)
                for (int i = 0; i < gearVisuals.Length; i++)
                    if (gearVisuals[i] != null) gearVisuals[i].SetActive(Has((BoatGear)(i + 1)));
            if (deckLamp != null) { deckLamp.enabled = Has(BoatGear.Lamp); deckLamp.range = 32 + Level(BoatGear.Lamp) * 6; deckLamp.intensity = 8 + Level(BoatGear.Lamp) * 2; }
        }

        public void ReactToShot() => recoil = 1;
        public void ReactToHit() => impact = 1;

        private void LateUpdate()
        {
            if (applied != equipped) ApplyGear();
            if (player == null || player.IsSunk || player.OperationStopped || hullMotion == null) return;
            float speed = Mathf.Clamp01(player.CurrentSpeed / 16f);
            float phase = Time.time * (Has(BoatGear.Engine) ? 5 : 2.6f);
            float draft = Has(BoatGear.Hold) ? -0.18f : 0;
            hullMotion.localPosition = restPosition + Vector3.up * (Mathf.Sin(phase) * MotionAmplitude + draft);
            float pitch = Mathf.Sin(phase * 0.8f) * 1.3f + (Has(BoatGear.Engine) ? speed * 3.2f : 0) - recoil * 5;
            float roll = Mathf.Sin(phase * 0.6f) * (Has(BoatGear.Hold) ? 0.5f : 1.8f) + impact * Mathf.Sin(Time.time * 45) * 6;
            hullMotion.localRotation = restRotation * Quaternion.Euler(roll, 0, pitch);
            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 7);
            impact = Mathf.MoveTowards(impact, 0, Time.deltaTime * 3);
            if (Has(BoatGear.Lamp) && gearVisuals != null && gearVisuals.Length >= 4 && gearVisuals[3] != null)
                gearVisuals[3].transform.localRotation = Quaternion.Euler(Mathf.Sin(phase) * 3, 0, 0);
        }

        public static Rect PanelRect => new Rect(Mathf.Max(16, Screen.width - 300), 16, 284, 285);

        public void DrawPanel()
        {
            GUILayout.BeginArea(PanelRect, GUI.skin.box);
            GUILayout.Label("장비 · 1칸  [현재: " + Names[(int)equipped] + "]");
            GUILayout.Label("시험 장착 · 무료 교체");
            string[] details = { "장착 해제", "엔진: 속도 +15% / 표류 -25%", "작살: 피해 +30% / 발사 반동", "어창: 24→36 / 흔들림 감소", "등불: 조명 / 등불 흔들림" };
            for (int i = 0; i < details.Length; i++)
                if (GUILayout.Button((i == (int)equipped ? "● " : "") + details[i], GUILayout.Height(30))) Equip((BoatGear)i);
            GUILayout.Label("우클릭 작살 · 좌클릭 홀드 후 그물 투척");
            GUILayout.EndArea();
        }
    }
}
