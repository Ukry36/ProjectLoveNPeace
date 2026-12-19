using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KoreanCoast
{
    public enum VoyageScreen { Mission, Sailing, Harbor, Result }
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
        private float departureTime;
        private bool firstDeparture, wasInSafePort;
        private float portExitProtectionUntil;
        private float resumeTimeScale = 1;
        private bool ownsPause;
        public VoyageScreen Screen { get; private set; } = VoyageScreen.Mission;
        public VoyageAudio Sound { get; internal set; }
        public bool OverlayOpen { get; private set; }
        public bool MenuOpen => OverlayOpen || Screen != VoyageScreen.Sailing;
        public bool CanDock => NearestPortDistance <= dockRadius;
        public int ArrivalHealth { get; private set; }
        public int PendingSales { get; private set; }
        public IReadOnlyList<FishingSchool> Schools => schools;
        public event System.Action<FishKind, int> Caught;
        public event System.Action<string> Message;
        public void SetOverlay(bool open)
        {
            if (OverlayOpen == open) return;
            OverlayOpen = open;
            if (open) PauseWorld();
            else if (Screen == VoyageScreen.Sailing && !Finished) ResumeWorld();
        }
        public int SelectedPort { get; private set; }
        public int PortCount => ports.Count;
        public int MissionNumber => campaignIndex + 1;
        public int LastDelivery { get; private set; }
        public int LastIncome { get; private set; }
        public int NetUpgradeLevel { get; private set; }
        internal void RestoreNetLevel(int level) { NetUpgradeLevel = Mathf.Clamp(level, 0, 3); Nets = MaximumNets; }
        public int MaximumNets => 4 + NetUpgradeLevel;
        public float NetRadius => 9 * (1 + NetUpgradeLevel * .1f);
        public float NetRange => 28 + NetUpgradeLevel * 4;
        public int ContractReward => new[] {60, 80, 100, 120}[(int)Season];
        public int Resources => player != null ? player.Salvage : 0;
        public int FishCount { get { int count = 0; foreach (var school in schools) if (school != null) count += school.Count; return count; } }
        private Material fishMaterial, ringMaterial;
        private readonly int[] cargoBySpecies = new int[14];
        private FishWaterField fishWater;
        public SpecialEncounterDirector Specials { get; private set; }
        public bool TryWeatherAt(Vector3 point, float hour, out LoveNPeace.Weather.WeatherGridSample sample)
        { sample = default; return fishWater != null && fishWater.TryWeather(point, Season, hour, out sample); }
        public bool IsWaterPath(Vector3 from, Vector3 to, float radius) => area.IsSeaPath(from, to, radius);
        public float AbsoluteHour => 6 + Elapsed / secondsPerDay * 24;
        public Vector2 Geographic(Vector3 point) => fishWater.Geographic(point);
        public float MapTemperature(Vector2 geo) => fishWater.TemperatureAtGeo(geo, Season, AbsoluteHour, out _);
        public float TemperatureAt(Vector3 point, out bool observed) => fishWater.Temperature(point, Season, AbsoluteHour, out observed);
        internal bool TryWeatherAt(Vector3 point, out LoveNPeace.Weather.WeatherGridSample sample)
        {
            sample = default;
            return fishWater != null && fishWater.TryWeather(point, Season, AbsoluteHour, out sample);
        }
        public bool TryHumidityAt(Vector3 point, out float humidity)
        {
            humidity=0;
            if (!TryWeatherAt(point, out var sample)) return false;
            humidity=sample.Humidity;
            return !float.IsNaN(humidity)&&humidity>=0&&humidity<=100;
        }
        public Vector3 PortPosition(int index) => ports[Mathf.Clamp(index, 0, ports.Count - 1)];
        private float deployedNetRadius;
        public float Elapsed { get; private set; }
        public float HourOfDay => Mathf.Repeat(6 + Elapsed / secondsPerDay * 24, 24);
        public bool IsNight => HourOfDay < 6 || HourOfDay >= 18;
        public string ClockLabel => Mathf.FloorToInt(HourOfDay).ToString("00") + ":" + Mathf.FloorToInt(HourOfDay % 1 * 60).ToString("00");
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
        public bool ExternalDanger { get; set; }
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
        public bool CanSpawn => !MenuOpen && !Finished && Elapsed >= 20 && !wasInSafePort && !InSafePort &&
            Elapsed >= portExitProtectionUntil && (Specials == null || !Specials.CrisisActive);

        public void Initialize(KoreaVoyage controller, KoreanCoastBoatPlayer boat, KoreaSailingArea sailing)
        {
            voyage = controller; player = boat; area = sailing; equipment = boat.GetComponent<BoatEquipment>();
            BuildPorts();
            fishWater = new FishWaterField(transform);
            fishMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            fishMaterial.color = new Color(.2f, .85f, .72f);
            ringMaterial = new Material(UnityEngine.Resources.Load<Shader>("KoreanCoast/NetOverlay"));
            ringMaterial.color = new Color(.95f, .8f, .25f);
            Specials = GetComponent<SpecialEncounterDirector>();
            if (Specials == null) Specials = gameObject.AddComponent<SpecialEncounterDirector>();
            Specials.Initialize(this, player, voyage);
            BeginOperation(0);
        }

        public void BeginOperation(int index)
        {
            Sound?.ResetTrip();
            campaignIndex = Mathf.Clamp(index, 0, 3);
            if (Specials != null) Specials.ResetOperation();
            OverlayOpen = false; PendingSales = 0;
            Cargo = Delivered = 0; Nets = MaximumNets; Elapsed = 0; Completed = Failed = false;
            System.Array.Clear(cargoBySpecies, 0, cargoBySpecies.Length);
            LastDelivery = LastIncome = 0; firstDeparture = true;
            departureTime = Time.time; dockedThisVisit = false;
            portExitProtectionUntil = 0;
            if (netRing != null) Destroy(netRing.gameObject);
            netRing = null;
            foreach (var school in schools) if (school != null) Destroy(school.gameObject);
            schools.Clear();
            if (player != null) { player.SetOperationStopped(true); player.RestoreHull(); }
            Screen = VoyageScreen.Mission; SelectedPort = NearestPortIndex; PauseWorld();
            voyage.SetSeason(Season);
            var spawner = GetComponent<IllegalFishingBoatSpawner>();
            if (spawner != null) spawner.ResetOperation();
            Notify(FleetRules.FishName(Season) + " " + Target + "마리 납품", 6);
            SpawnSchools(); nextSchools = Time.time + 4;
        }

        private void Update()
        {
            if (player == null) return;
            if (Finished) { PauseWorld(); return; }
            if (MenuOpen) return;
            Elapsed += Time.deltaTime;
            if (Remaining <= 0) { Failed = true; player.SetOperationStopped(true); PauseWorld(); Notify("계약 실패 · 7일 내 납품량 부족", 10); return; }
            bool inSafePort = InSafePort;
            if (!inSafePort)
            {
                dockedThisVisit = false;
                if (wasInSafePort) portExitProtectionUntil = Elapsed + 8;
            }
            wasInSafePort = inSafePort;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) TryDock();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.E)) TryDock();
#endif
            if (NetActive && Specials != null && Specials.TearsNet(netPosition, deployedNetRadius))
            { Destroy(netRing.gameObject); netRing = null; Notify("특별종이 그물을 찢었습니다 · 그물 소모"); }
            if (NetActive && Time.time >= netUntil) RecoverNet();
            if (Time.time >= nextSchools) { nextSchools = Time.time + 4; SpawnSchools(); }
        }

        public bool TryDock()
        {
            if (Finished || MenuOpen || NearestPortDistance > dockRadius) { Notify("항구 표식 가까이에서 E로 입항"); return false; }
            ArrivalHealth = Mathf.CeilToInt(player.Health);
            Screen = VoyageScreen.Harbor; player.SetOperationStopped(true); PauseWorld();
            if (dockedThisVisit) { LastDelivery = LastIncome = 0; Notify("보급 완료 · 항구 안전 반경 밖으로 출항하세요"); return false; }
            if (NetActive) RecoverNet();
            Nets = MaximumNets;
            LastDelivery = LastIncome = 0;
            player.RepairHull(player.MaximumHealth * .25f); dockedThisVisit = true;
            Notify(NearestPortName + " 입항 · 위판장에서 납품·판매하세요", 5);
            return true;
        }

        public int CargoOf(VoyageSeason species) => CargoOf((FishKind)(int)species);
        public int CargoOf(FishKind species) => cargoBySpecies[(int)species];
        public int UnitPrice(VoyageSeason species) => UnitPrice((FishKind)(int)species);
        public int UnitPrice(FishKind species) => 2 + ((int)species * 3 + NearestPortIndex + Day) % 4;
        public bool CanTrade => Screen == VoyageScreen.Harbor && !Failed && !player.IsSunk;
        public int DeliverCatch()
        {
            if (!CanTrade) return 0;
            int count = Mathf.Min(CargoOf(Season), Mathf.Max(0, Target - Delivered));
            RemoveCargo(Season, count); Delivered += count; LastDelivery += count;
            if (Delivered >= Target && !Completed) { Completed = true; player.AddSalvage(ContractReward); }
            return count;
        }
        public int SellCatch(VoyageSeason species)
            => SellCatch((FishKind)(int)species);
        public int SellCatch(FishKind species, bool deferPayment = false)
        {
            if (!CanTrade) return 0;
            int reserved = species == (FishKind)(int)Season ? Mathf.Max(0, Target - Delivered) : 0;
            int count = Mathf.Max(0, CargoOf(species) - reserved);
            int income = count * UnitPrice(species);
            RemoveCargo(species, count);
            if (deferPayment) PendingSales += income;
            else player.AddSalvage(income);
            LastIncome += income;
            return income;
        }
        public int PaySales()
        {
            if (!Finished) return 0;
            int paid = Completed ? PendingSales : PendingSales / 4;
            PendingSales = 0;
            player.AddSalvage(paid);
            return paid;
        }
        public bool SettleAllCatch(bool deferPayment = false)
        {
            if (!CanTrade || Cargo <= 0) return false;
            DeliverCatch();
            for (int i = 0; i < cargoBySpecies.Length; i++) SellCatch((FishKind)i, deferPayment);
            return true;
        }
        private void RemoveCargo(VoyageSeason species, int count)
            => RemoveCargo((FishKind)(int)species, count);
        private void RemoveCargo(FishKind species, int count)
        { count = Mathf.Clamp(count, 0, CargoOf(species)); cargoBySpecies[(int)species] -= count; Cargo -= count; }

        public string PortName(int index) => portNames[Mathf.Clamp(index, 0, ports.Count - 1)];
        public void SelectPort(int index) { if (Screen == VoyageScreen.Mission) SelectedPort = Mathf.Clamp(index, 0, ports.Count - 1); }
        public bool Depart()
        {
            if (Completed && Screen == VoyageScreen.Harbor) { Screen = VoyageScreen.Result; return true; }
            if (OverlayOpen || !MenuOpen || Finished) return false;
            if (Screen == VoyageScreen.Mission) player.transform.position = ports[SelectedPort];
            if (firstDeparture) { departureTime = Time.time; firstDeparture = false; }
            wasInSafePort = InSafePort;
            Screen = VoyageScreen.Sailing; ResumeWorld(); player.SetOperationStopped(false);
            SpawnSchools(); Notify("출항 · 좌클릭 홀드로 그물 크기 조절 / 우클릭 작살", 5);
            return true;
        }
        public int RepairCost => Mathf.CeilToInt((player.MaximumHealth - player.Health) * .5f);
        public bool BuyRepair()
        {
            int cost = RepairCost;
            if (Screen != VoyageScreen.Harbor || Finished || cost <= 0 || !player.TrySpendSalvage(cost)) return false;
            player.RepairHull(player.MaximumHealth); Sound?.Upgrade(); Notify("선체 수리 완료"); return true;
        }
        public int NetUpgradeCost => 35 + NetUpgradeLevel * 20;
        public bool BuyNetUpgrade()
        {
            if (!MenuOpen || Finished || NetUpgradeLevel >= 3 || !player.TrySpendSalvage(NetUpgradeCost)) return false;
            NetUpgradeLevel++; Nets = MaximumNets; Sound?.Upgrade(); Notify("어망 강화 · 사거리·범위·보급량 증가"); return true;
        }
        private void PauseWorld()
        {
            if (!ownsPause) { resumeTimeScale = Time.timeScale; ownsPause = true; }
            Time.timeScale = 0;
        }
        private void ResumeWorld() { if (ownsPause) { Time.timeScale = resumeTimeScale; ownsPause = false; } }

        public int AddCargo(int amount) => AddCargo(Season, amount);
        public int AddCargo(VoyageSeason species, int amount)
            => AddCargo((FishKind)(int)species, amount);
        public int AddCargo(FishKind species, int amount)
        { int added = Mathf.Clamp(amount, 0, Mathf.Max(0, Capacity - Cargo)); cargoBySpecies[(int)species] += added; Cargo += added; if (added > 0) Caught?.Invoke(species, added); return added; }
        public int StealCargo(int maximum)
        {
            int stolen = Mathf.Min(Cargo, Mathf.Max(0, maximum)), remaining = stolen;
            for (int i = 0; i < cargoBySpecies.Length && remaining > 0; i++) { int take = Mathf.Min(cargoBySpecies[i], remaining); RemoveCargo((FishKind)i, take); remaining -= take; }
            Notify("불법어선이 " + stolen + "마리를 약탈하고 퇴각합니다", 5); return stolen;
        }
        public void Notify(string message, float seconds = 3) { Notice = message; noticeUntil = Time.time + seconds; Message?.Invoke(message); }

        public bool TryThrowNet(Vector3 point) => TryThrowNet(point, NetRadius);
        public bool TryThrowNet(Vector3 point, float radius)
        {
            if (Finished || MenuOpen || NetActive || Nets <= 0) return false;
            point.y = 0;
            radius = Mathf.Clamp(radius, 2.5f, NetRadius);
            if (!CanThrowNetAt(point, radius)) { Notify("붉은 범위에는 그물을 던질 수 없어요"); return false; }
            Nets--; netPosition = point; netUntil = Time.time + 3;
            deployedNetRadius = radius;
            if (MarineVisualCatalog.Find("proj_net") != null)
            {
                netRing = CreateRing("Fishing Net", point, radius, ringMaterial, .07f);
                netRing.enabled = false;
                var visual = new GameObject("Asset Net Deployment");
                visual.transform.SetParent(netRing.transform, false);
                visual.AddComponent<DeployedNetVisual>().Initialize(player.transform.position, point, radius, Sound);
            }
            else
            {
                netRing = CreateNet("Fishing Net", point, radius, ringMaterial);
                Sound?.Splash();
            }
            Notify("어망 전개 · 3초 뒤 회수");
            return true;
        }
        public bool CanThrowNetAt(Vector3 point) => CanThrowNetAt(point, NetRadius);
        public bool CanThrowNetAt(Vector3 point, float radius)
        {
            point.y = 0;
            return !MenuOpen && !Finished && !NetActive && Nets > 0 &&
                (point - player.transform.position).sqrMagnitude <= NetRange * NetRange + .01f &&
                radius >= 2.5f && radius <= NetRadius + .01f && area.IsSeaPath(player.transform.position, point, .2f) && IsPlayableWater(point, radius);
        }

        private void RecoverNet()
        {
            if (!NetActive) return;
            if (Specials != null && Specials.TearsNet(netPosition, deployedNetRadius))
            { Destroy(netRing.gameObject); netRing = null; Notify("특별종이 그물을 찢었습니다 · 그물 소모"); return; }
            int caught = 0;
            foreach (var school in schools)
                if (school != null && Vector3.Distance(school.transform.position, netPosition) <= deployedNetRadius)
                    caught += school.Take(AddCargo(school.Species, school.Count));
            Destroy(netRing.gameObject); netRing = null;
            if (caught > 0) Sound?.Caught();
            string special = Specials != null ? Specials.Capture(netPosition, deployedNetRadius) : "";
            Notify("어망 회수 · " + caught + "마리 적재" + special + (Cargo >= Capacity ? " · 만선, 귀항하세요" : ""), 5);
        }

        private void SpawnSchools()
        {
            schools.RemoveAll(s => s == null);
            for (int i = schools.Count - 1; i >= 0; i--)
                if (Vector3.Distance(schools[i].transform.position, player.transform.position) > 150)
                { Destroy(schools[i].gameObject); schools.RemoveAt(i); }
            for (int attempt = 0; schools.Count + (Specials != null ? Specials.ActiveCount : 0) < 14 && attempt < 160; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * 65;
                if (offset.magnitude < 18) continue;
                Vector3 point = player.transform.position + new Vector3(offset.x, 0, offset.y);
                if (!IsPlayableWater(point, 7) || IsPortSafe(point)) continue;
                bool crowded = schools.Exists(s => Vector3.Distance(s.transform.position, point) < 13);
                if (crowded) continue;
                if (Specials != null && Specials.Active != null && Vector3.Distance(Specials.Active.transform.position, point) < 13) continue;
                float tierRoll = Random.value;
                if (Specials != null && Specials.TryRoll(point, tierRoll, Random.value)) continue;
                // A blocked 3rd grade is redistributed at 55:44, as specified in the GDD.
                float ordinaryRoll = SpecialEncounterDirector.IsSpecialRoll(tierRoll) ? Random.value : tierRoll / .99f;
                float temperature = TemperatureAt(point, out _);
                if (!FishSpawnRules.TryChoose(temperature, HourOfDay, Season, Geographic(point), ordinaryRoll, Random.value, out var species)) continue;
                var node = new GameObject("Fish School - " + FleetRules.FishName(species));
                node.transform.SetParent(transform, false); node.transform.position = point;
                var school = node.AddComponent<FishingSchool>(); school.Initialize(Random.Range(6, 11), fishMaterial, area, player, this, species);
                schools.Add(school);
            }
        }

        public bool IsPortSafe(Vector3 point) => ports.Exists(p => Vector3.Distance(point, p) <= portSafeRadius);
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
                if (node.parent == null || !node.parent.name.StartsWith("Port ") || !labels.ContainsKey(node.name)) continue;
                Vector3 point;
                bool dangerous = area.IsDangerous(node.position);
                if (TryFindWater(node.position, out point, dangerous))
                {
                    var dock = HarborPlacement.Place(labels[node.name], node.position, point, area, transform);
                    if (!dangerous) AddPort(labels[node.name], dock);
                }
            }
            if (ports.Count == 0 || ports.TrueForAll(p => Vector3.Distance(p, player.transform.position) > 60))
                AddPort("출항항", player.transform.position);
        }

        private bool TryFindWater(Vector3 origin, out Vector3 result, bool allowDanger = false)
        {
            origin.y = 0;
            for (float radius = 0; radius <= 70; radius += 5)
                for (int i = 0; i < 32; i++)
                {
                    Vector3 p = origin + new Vector3(Mathf.Cos(i * Mathf.PI / 16), 0, Mathf.Sin(i * Mathf.PI / 16)) * radius;
                    if (allowDanger ? area.SailingBounds.Contains(p) && area.IsSeaPath(p, p, 8) : IsPlayableWater(p, 8)) { result = p; return true; }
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
        public static LineRenderer CreateNet(string label, Vector3 point, float radius, Material material)
        {
            var outline = CreateRing(label, point, 1, material, .1f);
            for (int axis = 0; axis < 2; axis++)
                for (int i = -4; i <= 4; i++)
                {
                    float offset = i / 5f, length = Mathf.Sqrt(1 - offset * offset);
                    var rope = new GameObject("Net Rope").AddComponent<LineRenderer>();
                    rope.transform.SetParent(outline.transform, false); rope.useWorldSpace = false;
                    rope.sharedMaterial = material; rope.widthMultiplier = .055f; rope.positionCount = 2;
                    rope.SetPosition(0, axis == 0 ? new Vector3(offset, .01f, -length) : new Vector3(-length, .01f, offset));
                    rope.SetPosition(1, axis == 0 ? new Vector3(offset, .01f, length) : new Vector3(length, .01f, offset));
                }
            outline.transform.localScale = Vector3.one * radius; return outline;
        }

        public bool NextOperation()
        { if (!Completed || campaignIndex >= 3) return false; BeginOperation(campaignIndex + 1); return true; }
        public bool CampaignComplete => Completed && campaignIndex == 3;

        private void OnDestroy()
        {
            ResumeWorld();
            if (netRing != null) Destroy(netRing.gameObject);
            netRing = null;
            if (fishMaterial != null) Destroy(fishMaterial);
            if (ringMaterial != null) Destroy(ringMaterial);
            foreach (var visual in portVisuals) if (visual != null) Destroy(visual.GetComponent<LineRenderer>().sharedMaterial);
        }
    }
}
