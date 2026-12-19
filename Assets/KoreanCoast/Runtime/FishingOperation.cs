using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KoreanCoast
{
    public enum VoyageScreen { Mission, Sailing, Harbor, TemperatureMap, Journal }
    [DefaultExecutionOrder(-50), DisallowMultipleComponent]
    public sealed class FishingOperation : MonoBehaviour
    {
        [SerializeField, Min(1)] private float secondsPerDay = 120;
        [SerializeField, Min(1)] private float portSafeRadius = 24;
        [SerializeField, Min(1)] private float dockRadius = 14;
        private readonly List<Vector3> ports = new List<Vector3>();
        private readonly List<string> portNames = new List<string>();
        private readonly List<FishingSchool> schools = new List<FishingSchool>();
        private readonly List<GameObject> portVisuals = new List<GameObject>();
        private KoreanCoastBoatPlayer player;
        private BoatEquipment equipment;
        private KoreaVoyage voyage;
        private KoreaSailingArea area;
        private float noticeUntil, netUntil, nextSchools;
        private Vector3 netPosition;
        private LineRenderer netRing;
        private bool dockedThisVisit;
        private int campaignIndex;
        private AudioSource cues;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private SpecialFishModels rareModels;
        private IllegalFishingBoatSpawner fleet;
        private bool resultSaved;
        public VoyageProgress Progress { get; private set; }
        public SpecialFish Special { get; private set; }
        public bool PredatorActive => Special != null && Special.Hostile && !Special.Resolved;
        public Vector3 NetPosition => netPosition;
        public int PatrolPercent => FishingWaters.PatrolPercent(player.transform.position, Season, Day);
        public string Discoveries { get; private set; }
        public int HullCost => Progress.hullTier == 1 ? 80 : 160;
        private float departureTime;
        private bool firstDeparture;
        private float resumeTimeScale = 1;
        private bool ownsPause;
        public VoyageScreen Screen { get; private set; } = VoyageScreen.Mission;
        public bool MenuOpen => Screen != VoyageScreen.Sailing;
        public int SelectedPort { get; private set; }
        public int PortCount => ports.Count;
        public int MissionNumber => campaignIndex + 1;
        public int LastDelivery { get; private set; }
        public int LastIncome { get; private set; }
        public int NetUpgradeLevel { get; private set; }
        public int MaximumNets => 4 + NetUpgradeLevel;
        public float NetRadius => 9 * (1 + NetUpgradeLevel * .1f);
        public float NetRange => 28 + NetUpgradeLevel * 4;
        public int ContractReward => new[] {60, 80, 100, 120}[(int)Season];
        public int Resources => player != null ? player.Salvage : 0;
        public int FishCount { get { int count = 0; foreach (var school in schools) if (school != null) count += school.Count; return count; } }
        private Material fishMaterial, ringMaterial;
        public float Elapsed { get; private set; }
        public float HourOfDay => Mathf.Repeat(Elapsed, secondsPerDay) * 24f / secondsPerDay;
        public string TimeOfDayName => HourOfDay < 5 || HourOfDay >= 19 ? "밤" :
            HourOfDay < 7 ? "새벽" : HourOfDay >= 17 ? "해질녘" : "낮";
        public float NightAmount
        {
            get
            {
                float hour = HourOfDay;
                float daylight = Mathf.InverseLerp(5, 7, hour) * (1f - Mathf.InverseLerp(17, 19, hour));
                return Mathf.SmoothStep(1f, 0f, daylight);
            }
        }
        public int Day => Mathf.Min(7, Mathf.FloorToInt(Elapsed / secondsPerDay) + 1);
        public float Remaining => Mathf.Max(0, secondsPerDay * 7 - Elapsed);
        public int Cargo { get; private set; }
        public int Capacity => equipment != null ? equipment.CargoCapacity : 24;
        public int Delivered { get; private set; }
        public int Nets { get; private set; } = 4;
        public int Target => FleetRules.DeliveryTarget(Season);
        public VoyageSeason Season => FleetRules.Campaign[campaignIndex];
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }
        public bool Finished => Completed || Failed || (player != null && player.IsSunk);
        public bool ExternalDanger { get; set; } // Boss/typhoon systems can defer the daily encounter here.
        public bool InSafePort => player != null && NearestPortDistance <= portSafeRadius;
        public float NearestPortDistance => ports.Count == 0 ? float.PositiveInfinity : Vector3.Distance(player.transform.position, ports[NearestPortIndex]);
        public int NearestPortIndex
        {
            get
            {
                int best = 0; float distance = float.PositiveInfinity;
                for (int i = 0; i < ports.Count; i++)
                { float d = (ports[i] - player.transform.position).sqrMagnitude; if (d < distance) { distance = d; best = i; } }
                return best;
            }
        }
        public Vector3 NearestPort => ports[NearestPortIndex];
        public string NearestPortName => portNames[NearestPortIndex];
        public string Notice { get; private set; }
        public bool ShowingNotice => Time.time < noticeUntil;
        public float NetRemaining => Mathf.Max(0, netUntil - Time.time);
        public bool NetActive => netRing != null;
        public bool CanChase => !MenuOpen && !Finished && !InSafePort && Time.time - departureTime >= (Season == VoyageSeason.Summer ? 60 : 30);
        public bool CanSpawn => !MenuOpen && !Finished && !InSafePort && !ExternalDanger && !PredatorActive && (Season != VoyageSeason.Summer || Time.time - departureTime >= 60);

        public void Initialize(KoreaVoyage controller, KoreanCoastBoatPlayer boat, KoreaSailingArea sailing)
        {
            voyage = controller; player = boat; area = sailing; equipment = boat.GetComponent<BoatEquipment>();
            Progress = VoyageProgress.Load();
            player.AddSalvage(Progress.resources);
            player.SetHullTier(Progress.hullTier);
            equipment.Restore(Progress);
            NetUpgradeLevel = Mathf.Clamp(Progress.netLevel, 0, 3);
            fleet = GetComponent<IllegalFishingBoatSpawner>();
            rareModels = UnityEngine.Resources.Load<SpecialFishModels>("SpecialFishModels");
            cues = gameObject.AddComponent<AudioSource>(); cues.playOnAwake = false;
            foreach (var clip in UnityEngine.Resources.LoadAll<AudioClip>("VoyageCues")) clips[clip.name] = clip;
            BuildPorts();
            fishMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            fishMaterial.color = new Color(.2f, .85f, .72f);
            ringMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ringMaterial.color = new Color(.95f, .8f, .25f);
            BeginOperation(0);
        }

        public void BeginOperation(int index)
        {
            campaignIndex = Mathf.Clamp(index, 0, 3);
            resultSaved = false; Discoveries = "";
            if (Special != null) Destroy(Special.gameObject);
            Special = null;
            Cargo = Delivered = 0; Nets = MaximumNets; Elapsed = 0; Completed = Failed = false;
            LastDelivery = LastIncome = 0; firstDeparture = true;
            departureTime = Time.time; dockedThisVisit = false;
            if (netRing != null) Destroy(netRing.gameObject);
            foreach (var school in schools) if (school != null) Destroy(school.gameObject);
            schools.Clear();
            if (player != null) { player.SetOperationStopped(true); player.RestoreHull(); }
            Screen = VoyageScreen.Mission; SelectedPort = NearestPortIndex; PauseWorld();
            voyage.SetSeason(Season);
            if (voyage.Weather != null) voyage.Weather.StartSeason(Season, secondsPerDay);
            var spawner = GetComponent<IllegalFishingBoatSpawner>();
            if (spawner != null) spawner.ResetOperation();
            Notify("여름 → 가을 → 겨울 → 봄 · " + FleetRules.FishName(Season) + " " + Target + "마리 납품", 6);
            SpawnSchools(); nextSchools = Time.time + 4;
        }

        private void Update()
        {
            if (player == null) return;
            if (Finished) { SaveResult(); PauseWorld(); return; }
#if ENABLE_INPUT_SYSTEM
            bool journalKey = Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame;
            bool mapKey = Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool journalKey = Input.GetKeyDown(KeyCode.I);
            bool mapKey = Input.GetKeyDown(KeyCode.M);
#else
            bool journalKey = false, mapKey = false;
#endif
            if (journalKey && ToggleJournal()) return;
            if (mapKey && ToggleMap()) return;
            if (MenuOpen) return;
            Elapsed += Time.deltaTime;
            if (Remaining <= 0) { Failed = true; SaveResult(); player.SetOperationStopped(true); PauseWorld(); Notify("계약 실패 · 7일 내 납품량 부족", 10); return; }
            if (!InSafePort) dockedThisVisit = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) TryDock();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.E)) TryDock();
#endif
            if (NetActive && Time.time >= netUntil) RecoverNet();
            if (Time.time >= nextSchools) { nextSchools = Time.time + 4; SpawnSchools(); }
        }

        public bool TryDock()
        {
            if (Finished || MenuOpen || NearestPortDistance > dockRadius) { Notify("항구 표식 가까이에서 E로 입항"); return false; }
            Screen = VoyageScreen.Harbor; player.SetOperationStopped(true); PauseWorld();
            if (dockedThisVisit) { LastDelivery = LastIncome = 0; Notify("보급 완료 · 항구 안전 반경 밖으로 출항하세요"); return false; }
            if (NetActive) RecoverNet();
            int load = Cargo; Delivered += load; Cargo = 0; Nets = MaximumNets;
            LastDelivery = load; LastIncome = load; player.AddSalvage(load);
            if (load > 0) PlayCue("13_market_delivery");
            player.RepairHull(player.MaximumHealth * .25f); dockedThisVisit = true;
            Notify(NearestPortName + " 입항 · " + load + "마리 납품 / 어망 보급 / 선체 수리", 5);
            if (Delivered >= Target) { Completed = true; player.AddSalvage(ContractReward); SaveResult(); }
            return true;
        }

        public string PortName(int index) => portNames[Mathf.Clamp(index, 0, ports.Count - 1)];
        public Vector3 PortPosition(int index) => ports[index];
        public bool ToggleJournal() => TogglePanel(VoyageScreen.Journal);
        public bool ToggleMap() => voyage.Weather != null && TogglePanel(VoyageScreen.TemperatureMap);
        private bool TogglePanel(VoyageScreen panel)
        {
            if (Finished) return false;
            if (Screen == VoyageScreen.Sailing)
            {
                Screen = panel;
                PauseWorld();
                return true;
            }
            if (Screen != panel) return false;
            Screen = VoyageScreen.Sailing;
            ResumeWorld();
            return true;
        }
        public void SelectPort(int index) { if (Screen == VoyageScreen.Mission) SelectedPort = Mathf.Clamp(index, 0, ports.Count - 1); }
        public bool Depart()
        {
            if ((Screen != VoyageScreen.Mission && Screen != VoyageScreen.Harbor) || Finished) return false;
            if (Screen == VoyageScreen.Mission) player.transform.position = ports[SelectedPort];
            if (firstDeparture) { departureTime = Time.time; firstDeparture = false; }
            Screen = VoyageScreen.Sailing; ResumeWorld(); player.SetOperationStopped(false);
            SpawnSchools(); Notify("출항 · 좌클릭 홀드로 그물 거리 조절 / 우클릭 작살", 5);
            return true;
        }
        public int RepairCost => Mathf.CeilToInt((player.MaximumHealth - player.Health) * .5f);
        public bool BuyRepair()
        {
            int cost = RepairCost;
            if (Screen != VoyageScreen.Harbor || Finished || cost <= 0 || !player.TrySpendSalvage(cost)) return false;
            player.RepairHull(player.MaximumHealth); Notify("선체 수리 완료"); return true;
        }
        public int NetUpgradeCost => 35 + NetUpgradeLevel * 20;
        public bool BuyNetUpgrade()
        {
            if (!MenuOpen || Finished || NetUpgradeLevel >= 3 || !player.TrySpendSalvage(NetUpgradeCost)) return false;
            NetUpgradeLevel++; SaveEquipment(); Nets = MaximumNets; Notify("어망 강화 · 사거리·범위·보급량 증가"); return true;
        }
        public void SaveEquipment()
        {
            Progress.resources = player.Salvage;
            Progress.netLevel = NetUpgradeLevel;
            equipment.Export(Progress);
            Progress.Save();
        }
        public bool BuyHull()
        {
            if (Finished || (Screen != VoyageScreen.Harbor && Screen != VoyageScreen.Mission) ||
                Progress.hullTier >= 3 || !player.TrySpendSalvage(HullCost)) return false;
            Progress.hullTier++;
            player.SetHullTier(Progress.hullTier); equipment.SetSlots(Progress.hullTier);
            SaveEquipment();
            return true;
        }
        public void SaveResult()
        {
            if (resultSaved || !Finished) return;
            resultSaved = true;
            if (Completed)
            {
                Progress.unlockedIndex = Mathf.Max(Progress.unlockedIndex, Mathf.Min(3, campaignIndex + 1));
                int s = (int)Season;
                if (Progress.bestSeconds[s] <= 0 || Elapsed < Progress.bestSeconds[s]) Progress.bestSeconds[s] = Mathf.Max(.001f, Elapsed);
            }
            SaveEquipment();
        }
        public void RecordDiscovery(int species, Vector3 location)
        {
            if (!string.IsNullOrEmpty(Progress.firstRegions[species])) return;
            Progress.firstRegions[species] = FishingWaters.Names[FishingWaters.Region(location)];
            Progress.Save();
            string name = FishSpecies.All[species].Name;
            Discoveries += (Discoveries.Length == 0 ? "" : ", ") + name;
            Notify("도감 첫 발견 · " + name, 4);
        }
        public void FineTurtle()
        {
            int fine = Mathf.Min(Resources, 5);
            player.TrySpendSalvage(fine);
            Notify("거북이 보호 벌금 · 자원 -" + fine, 4);
        }
        public void PlayCue(string name)
        {
            if (clips.TryGetValue(name, out var clip)) cues.PlayOneShot(clip, .65f);
        }
        public void TearNet()
        {
            if (!NetActive) return;
            Destroy(netRing.gameObject); netRing = null;
            Notify("특별종이 그물을 찢었습니다");
        }
        private void PauseWorld()
        {
            if (!ownsPause) { resumeTimeScale = Time.timeScale; ownsPause = true; }
            Time.timeScale = 0;
        }
        private void ResumeWorld() { if (ownsPause) { Time.timeScale = resumeTimeScale; ownsPause = false; } }

        public int AddCargo(int amount)
        { int added = Mathf.Clamp(amount, 0, Mathf.Max(0, Capacity - Cargo)); Cargo += added; return added; }
        public int StealCargo(int maximum)
        { int stolen = Mathf.Min(Cargo, Mathf.Max(0, maximum)); Cargo -= stolen; Notify("불법어선이 " + stolen + "마리를 약탈하고 퇴각합니다", 5); return stolen; }
        public void Notify(string message, float seconds = 3) { Notice = message; noticeUntil = Time.time + seconds; }

        public bool TryThrowNet(Vector3 point)
        {
            if (Finished || MenuOpen || NetActive || Nets <= 0) return false;
            point.y = 0;
            if (!CanThrowNetAt(point)) { Notify("붉은 범위에는 그물을 던질 수 없어요"); return false; }
            Nets--; netPosition = point; netUntil = Time.time + 3;
            netRing = CreateRing("Fishing Net", point, NetRadius, ringMaterial, .24f);
            PlayCue("04_cast_net");
            Notify("어망 전개 · 3초 뒤 회수");
            return true;
        }
        public bool CanThrowNetAt(Vector3 point)
        {
            point.y = 0;
            return !MenuOpen && !Finished && !NetActive && Nets > 0 &&
                (point - player.transform.position).sqrMagnitude <= NetRange * NetRange + .01f &&
                area.IsSeaPath(player.transform.position, point, .2f) && IsPlayableWater(point, NetRadius);
        }

        private void RecoverNet()
        {
            bool specialInNet = Special != null && !Special.Resolved && Vector3.Distance(Special.transform.position, netPosition) <= NetRadius;
            if (specialInNet && Special.Hostile) { TearNet(); return; }
            int caught = 0;
            string before = Discoveries;
            foreach (var school in schools)
                if (school != null && Vector3.Distance(school.transform.position, netPosition) <= NetRadius)
                {
                    int taken = school.Take(AddCargo(school.Count));
                    if (taken > 0) RecordDiscovery(school.Species, school.transform.position);
                    caught += taken;
                }
            bool turtle = specialInNet && Special.Species == FishSpecies.Turtle;
            string specialName = specialInNet ? FishSpecies.All[Special.Species].Name : "";
            if (specialInNet) Special.Capture();
            PlayCue(caught > 0 || specialInNet ? "08_catch_success" : "09_empty_net");
            Destroy(netRing.gameObject); netRing = null;
            Notify("어망 회수 · " + caught + "마리 적재" + (specialInNet ? " · " + specialName + " 발견" : "") + (turtle ? " · 보호종 벌금" : "") +
                (Discoveries != before ? " · 새 도감: " + Discoveries.Substring(before.Length).TrimStart(',', ' ') : "") +
                (Cargo >= Capacity ? " · 만선, 귀항하세요" : ""));
        }

        private void SpawnSchools()
        {
            schools.RemoveAll(s => s == null);
            for (int i = schools.Count - 1; i >= 0; i--)
                if (Vector3.Distance(schools[i].transform.position, player.transform.position) > 150)
                { Destroy(schools[i].gameObject); schools.RemoveAt(i); }
            for (int attempt = 0; schools.Count < 14 && attempt < 160; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * 65;
                if (offset.magnitude < 18) continue;
                Vector3 point = player.transform.position + new Vector3(offset.x, 0, offset.y);
                if (!IsPlayableWater(point, 7) || IsPortSafe(point)) continue;
                bool crowded = schools.Exists(s => Vector3.Distance(s.transform.position, point) < 13);
                if (crowded) continue;
                float temperature = FishingWaters.SampleTemperature(point, Season);
                string condition = "맑음";
                if (voyage.Weather != null)
                {
                    if (!voyage.Weather.TrySample(new Vector2(point.x, point.z), out var sample)) continue;
                    temperature = sample.WaterTemperature;
                    condition = voyage.Weather.Classify(sample);
                }
                bool allowSpecial = Special == null && rareModels != null && !ExternalDanger && (fleet == null || fleet.ActiveCount == 0);
                int species = FishSpecies.Roll(temperature, HourOfDay, condition == "맑음", condition == "태풍" || condition == "안개", allowSpecial);
                if (species < 0) continue;
                var node = new GameObject("Fish School - " + FishSpecies.All[species].Name);
                node.transform.SetParent(transform, false); node.transform.position = point;
                if (species >= FishSpecies.Shark)
                {
                    Special = node.AddComponent<SpecialFish>(); Special.Initialize(species, this, player, area, rareModels);
                    continue;
                }
                var school = node.AddComponent<FishingSchool>(); school.Initialize(Random.Range(6, 11), fishMaterial, area, player, this, species);
                schools.Add(school);
            }
        }

        internal Material WarningRingMaterial => ringMaterial;
        public bool IsPortSafe(Vector3 point, float margin = 0) => ports.Exists(p => Vector3.Distance(point, p) <= portSafeRadius + margin);
        public bool IsPlayableWater(Vector3 point, float radius)
        {
            Bounds bounds = area.SailingBounds;
            return point.x >= bounds.min.x + radius && point.x <= bounds.max.x - radius &&
                point.z >= bounds.min.z + radius && point.z <= bounds.max.z - radius &&
                !area.IsDangerous(point + Vector3.forward * radius) && area.IsSeaPath(point, point, radius);
        }

        private void BuildPorts()
        {
            // Keep model markers intact; shift interaction buoys to navigable sea.
            var labels = new Dictionary<string, string> { {"KRINC", "인천항"}, {"KRMOK", "목포항"}, {"KRYOS", "여수항"},
                {"KRPUS", "부산항"}, {"KRKPO", "포항항"}, {"KRSHO", "속초항"}, {"WPI_60350", "제주항"} };
            foreach (var node in GetComponentsInChildren<Transform>())
            {
                if (node.parent == null || !node.parent.name.StartsWith("Port ") || !labels.ContainsKey(node.name) || area.IsDangerous(node.position)) continue;
                Vector3 point;
                if (TryFindWater(node.position, out point)) AddPort(labels[node.name], point);
            }
            if (ports.Count == 0 || ports.TrueForAll(p => Vector3.Distance(p, player.transform.position) > 60))
                AddPort("출항항", player.transform.position);
        }

        private bool TryFindWater(Vector3 origin, out Vector3 result)
        {
            origin.y = 0;
            for (float radius = 0; radius <= 70; radius += 5)
                for (int i = 0; i < 32; i++)
                {
                    Vector3 p = origin + new Vector3(Mathf.Cos(i * Mathf.PI / 16), 0, Mathf.Sin(i * Mathf.PI / 16)) * radius;
                    if (IsPlayableWater(p, 8)) { result = p; return true; }
                }
            result = origin; return false;
        }

        private void AddPort(string label, Vector3 point)
        {
            ports.Add(point); portNames.Add(label);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")); material.color = new Color(.25f, .65f, 1);
            var ring = CreateRing("Harbor - " + label, point, dockRadius, material, .3f);
            ring.transform.SetParent(transform, true); portVisuals.Add(ring.gameObject);
        }

        public static LineRenderer CreateRing(string label, Vector3 point, float radius, Material material, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.useWorldSpace = false; line.transform.position = point + Vector3.up * .3f;
            line.loop = true; line.positionCount = 64; line.widthMultiplier = width; line.sharedMaterial = material;
            for (int i = 0; i < 64; i++) line.SetPosition(i, new Vector3(Mathf.Cos(i * Mathf.PI / 32), 0, Mathf.Sin(i * Mathf.PI / 32)) * radius);
            return line;
        }

        public void DrawWorldLabels(Camera camera)
        {
            if (camera == null) return;
            foreach (var school in schools) if (school != null) DrawLabel(camera, school.transform.position, "어군 " + school.Count);
            for (int i = 0; i < ports.Count; i++) DrawLabel(camera, ports[i], portNames[i] + " [E]");
            if (Special != null && !Special.Resolved) DrawLabel(camera, Special.transform.position, "특별종 · " + FishSpecies.All[Special.Species].Name);
            if (NetActive) DrawLabel(camera, netPosition, "회수 " + NetRemaining.ToString("0.0") + "초");
        }
        private static void DrawLabel(Camera camera, Vector3 position, string label)
        {
            Vector3 p = camera.WorldToScreenPoint(position + Vector3.up * 2);
            if (p.z > 0 && p.x > 0 && p.x < UnityEngine.Screen.width && p.y > 0 && p.y < UnityEngine.Screen.height)
            {
                var rect = new Rect(p.x - 70, UnityEngine.Screen.height - p.y, 160, 25);
                if (!rect.Overlaps(KoreaVoyage.HudRect) && !rect.Overlaps(VoyageInterface.LoadoutRect)) GUI.Label(rect, label);
            }
        }
        public bool NextOperation()
        { if (!Completed || campaignIndex >= 3) return false; BeginOperation(campaignIndex + 1); return true; }
        public bool CampaignComplete => Completed && campaignIndex == 3;

        private void OnDestroy()
        {
            ResumeWorld();
            if (netRing != null) Destroy(netRing.gameObject);
            if (fishMaterial != null) Destroy(fishMaterial);
            if (ringMaterial != null) Destroy(ringMaterial);
            foreach (var visual in portVisuals) if (visual != null) Destroy(visual.GetComponent<LineRenderer>().sharedMaterial);
        }
    }
}
