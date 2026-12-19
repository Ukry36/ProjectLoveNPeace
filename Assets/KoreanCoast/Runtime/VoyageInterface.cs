using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KoreanCoast
{
    // Uses a fixed design canvas for the two menus, scaled to fit the Game view.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // The owner calls Dispose on scene teardown.
    public sealed class VoyageInterface : IDisposable
    {
        private readonly FishingOperation operation;
        private readonly KoreanCoastBoatPlayer player;
        private readonly BoatEquipment equipment;
        private readonly BoatHarpoon weapon;
        private readonly KoreaVoyage voyage;
        private GUIStyle text, muted, heading, title, fishTitle, button, goldButton, smallButton, right;
        private Texture2D background, card, border, gold, goldHover;
        private Vector2 portScroll, journalScroll;
        private int forecastPort = -1;
        private Texture2D temperatureGrid;
        private float gridElapsed = -1;
        private bool showTargetWater;
        private static readonly Color Cold = new Color(.10f, .28f, .66f);
        private static readonly Color Mild = new Color(.16f, .74f, .70f);
        private static readonly Color Warm = new Color(.99f, .54f, .19f);
        private static VoyageInterface active;
        private static readonly Color Ink = new Color(.94f, .9f, .8f);
        private static readonly Color Muted = new Color(.68f, .61f, .48f);
        private static readonly Color Accent = new Color(.91f, .68f, .24f);
        public static Rect HudRect => new Rect(16, 16, 360, 292);
        public static Rect LoadoutRect => new Rect(Mathf.Max(390, Screen.width - 266), 16, 250, 106);

        public VoyageInterface(FishingOperation mission, KoreanCoastBoatPlayer boat, KoreaVoyage controller)
        { operation = mission; player = boat; voyage = controller; equipment = boat.GetComponent<BoatEquipment>(); weapon = boat.GetComponent<BoatHarpoon>(); active = this; }
        public static bool BlocksPointer(Vector2 point) => (active != null && (active.operation.MenuOpen || active.operation.Finished)) || HudRect.Contains(point) || LoadoutRect.Contains(point) || new Rect(Screen.width / 2f - 270, Screen.height - 48, 540, 32).Contains(point);

        private static Texture2D Texture(Color color)
        { var texture = new Texture2D(1, 1); texture.SetPixel(0, 0, color); texture.Apply(); return texture; }
        private GUIStyle Label(int size, Color color, bool bold = false)
        { return new GUIStyle(GUI.skin.label) { font = GUI.skin.font, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, normal = {textColor = color}, wordWrap = true, padding = new RectOffset(0, 0, 0, 0) }; }
        private void EnsureStyles()
        {
            if (text != null) return;
            background = Texture(new Color(.115f, .098f, .072f, .98f)); card = Texture(new Color(.165f, .136f, .09f));
            border = Texture(new Color(.36f, .28f, .14f)); gold = Texture(Accent); goldHover = Texture(new Color(1, .78f, .35f));
            text = Label(20, Ink); muted = Label(17, Muted); heading = Label(24, Ink, true); title = Label(32, Ink, true); fishTitle = Label(46, Accent, true);
            right = Label(22, Ink, true); right.alignment = TextAnchor.MiddleRight;
            button = new GUIStyle(GUI.skin.button) { font = GUI.skin.font, fontSize = 20, fontStyle = FontStyle.Bold, wordWrap = true,
                normal = {background = card, textColor = Ink}, hover = {background = border, textColor = Ink}, active = {background = border, textColor = Accent},
                onNormal = {background = border, textColor = Accent}, onHover = {background = border, textColor = Accent} };
            goldButton = new GUIStyle(button) { normal = {background = gold, textColor = new Color(.12f, .09f, .03f)}, hover = {background = goldHover, textColor = Color.black}, active = {background = goldHover, textColor = Color.black} };
            smallButton = new GUIStyle(button) {fontSize = 16};
        }
        private void Box(Rect rect)
        {
            GUI.DrawTexture(rect, border);
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), background);
        }
        private void Row(float y, string label, string value)
        { GUI.Label(new Rect(48, y, 380, 34), label, heading); GUI.Label(new Rect(430, y, 482, 34), value, right); }
        private bool Action(Rect rect, string label, bool enabled = true, bool primary = false)
        {
            bool previous = GUI.enabled; GUI.enabled = previous && enabled;
            bool clicked = GUI.Button(rect, label, primary ? goldButton : button); GUI.enabled = previous; return clicked;
        }

        public void Draw()
        {
            EnsureStyles();
            if (operation.Finished || operation.MenuOpen) DrawMenu();
            else DrawHud();
        }
        private void DrawMenu()
        {
            GUI.color = new Color(0, 0, 0, .65f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 780f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) * .5f, (Screen.height - 780 * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
            Box(new Rect(20, 16, 920, 748));
            if (operation.Finished) DrawResult();
            else if (operation.Screen == VoyageScreen.Mission) DrawMission();
            else if (operation.Screen == VoyageScreen.TemperatureMap) DrawTemperatureMap();
            else if (operation.Screen == VoyageScreen.Journal) DrawJournal();
            else DrawHarbor();
            GUI.matrix = previous;
        }
        private void DrawMission()
        {
            string[] names = {"봄", "여름", "가을", "겨울"};
            GUI.Label(new Rect(48, 42, 864, 28), "미션 " + operation.MissionNumber + " · " + names[(int)operation.Season] + " 작전 · 게임 속 하루 = 실제 2분", muted);
            GUI.Label(new Rect(48, 85, 864, 38), "이번 주 목표 · " + operation.Target + "마리 납품", heading);
            GUI.Label(new Rect(48, 128, 864, 66), FleetRules.FishName(operation.Season), fishTitle);
            string[] descriptions = {"밤바다를 밝히는 오징어. 어군을 찾아 그물을 펼치고 안전하게 귀항하세요.", "여름 바다를 누비는 참치. 어창이 찰수록 불법어선의 표적이 되기 쉬워요.", "가을 연안을 따라 이동하는 고등어. 잦은 불법어선 출현에 대비하세요.", "차가운 바다의 대구. 강화된 불법어선을 피해 납품량을 지켜내세요."};
            GUI.Label(new Rect(48, 200, 864, 52), descriptions[(int)operation.Season], muted);
            var range = FleetRules.TargetWaterRange(operation.Season);
            Row(270, "어종 권장 수온", $"{range.x}~{range.y}°C");
            Row(313, "작전 마감", "7일차 자정 · 최대 14분");
            Row(356, "납품 / 기본 어창", operation.Target + "마리 / " + operation.Capacity + "마리");
            Row(399, "완수 보상", "자원 " + operation.ContractReward + " + 위판 수입");
            if (voyage.Weather != null) Row(450, operation.PortName(operation.SelectedPort) + " 예보", voyage.Weather.ForecastAt(operation.PortPosition(operation.SelectedPort)));
            if (operation.Progress.unlockedIndex > operation.MissionNumber - 1 &&
                Action(new Rect(608, 26, 304, 48), "해금 작전 이어하기")) operation.BeginOperation(operation.Progress.unlockedIndex);
            GUI.Label(new Rect(48, 515, 380, 34), "출항할 항구", heading);
            if (operation.Progress.hullTier < 3 && Action(new Rect(508, 500, 404, 44),
                $"선체 {operation.Progress.hullTier + 1}단계 · {operation.HullCost} 자원", operation.Resources >= operation.HullCost)) operation.BuyHull();
            portScroll = GUI.BeginScrollView(new Rect(48, 558, 864, 118), portScroll, new Rect(0, 0, 840, Mathf.CeilToInt(operation.PortCount / 3f) * 50));
            for (int i = 0; i < operation.PortCount; i++)
            {
                var rect = new Rect(i % 3 * 280, i / 3 * 50, 268, 42);
                if (GUI.Toggle(rect, operation.SelectedPort == i, operation.PortName(i), button)) operation.SelectPort(i);
            }
            GUI.EndScrollView();
            if (Action(new Rect(48, 690, 864, 48), operation.PortName(operation.SelectedPort) + "에서 출항", true, true)) operation.Depart();
        }
        private void DrawHarbor()
        {
            GUI.Label(new Rect(48, 42, 864, 46), operation.NearestPortName + " 위판장", title);
            GUI.Label(new Rect(48, 95, 864, 28), operation.Day + "일차 · 입항 중에는 시간이 멈춥니다", muted);
            GUI.Label(new Rect(48, 133, 864, 30), operation.LastDelivery > 0 ? "이번 입항 " + operation.LastDelivery + "마리 납품 · 위판 수입 +" + operation.LastIncome + " · 어망 보급 완료" : "어창이 비어 있어요. 장비를 정비하고 다시 출항하세요.", muted);
            Row(183, "목표 납품", operation.Delivered + " / " + operation.Target + "마리");
            Row(222, "선체 / 보유 자원", Mathf.CeilToInt(player.Health) + " / " + player.MaximumHealth + "   ·   자원 " + operation.Resources);
            if (Action(new Rect(48, 270, 416, 46), "선체 수리 · 자원 " + operation.RepairCost, operation.RepairCost > 0 && operation.Resources >= operation.RepairCost)) operation.BuyRepair();
            int tier = operation.Progress.hullTier;
            string hull = tier >= 3 ? "선체 3단계 · 최대" : $"선체 {tier + 1}단계 구매 · {operation.HullCost} 자원";
            if (Action(new Rect(480, 270, 432, 46), hull, tier < 3 && operation.Resources >= operation.HullCost)) operation.BuyHull();
            GUI.Label(new Rect(48, 329, 864, 30), $"선체 {tier}단계 · 장비 {equipment.Slots}칸 · 그물 강화는 항상 적용", muted);
            DrawUpgrade(0, BoatGear.Engine, "엔진", "속도 증가 · 바람에 덜 밀림");
            DrawUpgrade(1, BoatGear.None, "어망", "사거리·포획 범위·보급량 증가");
            DrawUpgrade(2, BoatGear.Hold, "어창", "실을 수 있는 양 증가 · 선체 흔들림 감소");
            DrawUpgrade(3, BoatGear.Harpoon, "작살", "작살 피해 증가 · 발사 반동");
            DrawUpgrade(4, BoatGear.Lamp, "등불", "조명 범위·밝기 증가 · 등불 흔들림");
            if (Action(new Rect(48, 690, 864, 48), operation.NearestPortName + "에서 출항", true, true)) operation.Depart();
        }
        private void DrawUpgrade(int index, BoatGear gear, string label, string description)
        {
            float x = 48 + index % 3 * 292, y = 371 + index / 3 * 153;
            Box(new Rect(x, y, 280, 142));
            bool net = gear == BoatGear.None;
            int level = net ? operation.NetUpgradeLevel : equipment.Level(gear);
            int cost = net ? operation.NetUpgradeCost : equipment.UpgradeCost(gear);
            GUI.Label(new Rect(x + 12, y + 9, 256, 28), label + " Lv" + level + (!net && equipment.Has(gear) ? " · 장착 중" : ""), text);
            GUI.Label(new Rect(x + 12, y + 39, 256, 42), description, muted);
            bool previous = GUI.enabled; GUI.enabled = level < 3 && operation.Resources >= cost;
            if (GUI.Button(new Rect(x + 12, y + 85, 256, 28), level >= 3 ? "최대 강화" : "강화 · 자원 " + cost, smallButton))
            { if (net) operation.BuyNetUpgrade(); else equipment.BuyUpgrade(gear); }
            GUI.enabled = previous;
            if (!net && GUI.Button(new Rect(x + 12, y + 115, 256, 22), equipment.Has(gear) ? "장착 해제" : "이 장비 장착", smallButton))
            {
                if (equipment.Has(gear)) equipment.Unequip(gear); else equipment.Equip(gear);
                operation.SaveEquipment();
            }
        }
        private void DrawResult()
        {
            GUI.Label(new Rect(48, 110, 864, 65), operation.Completed ? operation.CampaignComplete ? "4계절 작전 완료" : "작전 성공" : "작전 실패", fishTitle);
            GUI.Label(new Rect(48, 205, 864, 100), operation.Completed ? "납품 목표를 달성했습니다.\n완수 보상 자원 " + operation.ContractReward + " 지급" : player.IsSunk ? player.SinkingReason : "7일 안에 목표 납품량을 달성하지 못했습니다.", heading);
            Row(345, "누적 납품", operation.Delivered + " / " + operation.Target + "마리");
            Row(399, "보유 자원", operation.Resources.ToString());
            float best = operation.Progress.bestSeconds[(int)operation.Season];
            if (best > 0) Row(450, "이 계절 최고 기록", $"{(int)best / 60}분 {(int)best % 60}초");
            if (!string.IsNullOrEmpty(operation.Discoveries)) GUI.Label(new Rect(48, 495, 864, 52), "새 도감 · " + operation.Discoveries, muted);
            if (operation.Completed && !operation.CampaignComplete && Action(new Rect(48, 560, 864, 58), "다음 계절 미션 확인", true, true)) operation.NextOperation();
            if (Action(new Rect(48, 635, 864, 58), "여름부터 다시 시작")) SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }
        private void DrawHud()
        {
            Box(HudRect);
            var small = new GUIStyle(muted) {fontSize = 15};
            var normal = new GUIStyle(text) {fontSize = 17};
            GUI.Label(new Rect(28, 25, 336, 28), "사랑과 평화 1호 · " + FleetRules.FishName(operation.Season), normal);
            int seconds = Mathf.CeilToInt(operation.Remaining);
            int minutes = Mathf.FloorToInt(operation.HourOfDay * 60f);
            GUI.Label(new Rect(28, 56, 336, 24), $"{operation.Day}/7일차 {minutes / 60:00}:{minutes % 60:00} {operation.TimeOfDayName} · 남은 시간 {seconds / 60}:{seconds % 60:00}", small);
            GUI.Label(new Rect(28, 85, 336, 24), "납품 " + operation.Delivered + "/" + operation.Target + "   어창 " + operation.Cargo + "/" + operation.Capacity + "   그물 " + operation.Nets + "/" + operation.MaximumNets, normal);
            GUI.Label(new Rect(28, 116, 336, 24), "선체 " + Mathf.CeilToInt(player.Health) + " / " + player.MaximumHealth, normal);
            var fleet = operation.GetComponent<IllegalFishingBoatSpawner>();
            GUI.Label(new Rect(28, 147, 336, 24), fleet != null ? fleet.Status + " · " + fleet.ActiveCount + "척" : "항해 중", normal);
            GUI.Label(new Rect(28, 178, 336, 24), "추격 위험 " + FleetRules.ChasePercent(FleetRules.CargoBracket(operation.Cargo, operation.Capacity)) + "% · 오늘 출현 " + operation.PatrolPercent + "%", small);
            GUI.Label(new Rect(28, 209, 336, 24), operation.NearestPortName + " " + Mathf.RoundToInt(operation.NearestPortDistance) + "m" + (operation.InSafePort ? " · 안전 구역 [E]" : ""), small);
            var weather = voyage.Weather;
            if (weather != null)
            {
                string reading = weather.HasSample ? $"{weather.Condition}  {weather.Local.WaterTemperature:F1}°C   습도 {weather.Local.Humidity:F0}%" : "기상 관측 없음";
                GUI.Label(new Rect(28, 240, 230, 24), reading, small);
                if (GUI.Button(new Rect(255, 236, 110, 29), "수온 지도 M", smallButton)) operation.ToggleMap();
            }
            GUI.Label(new Rect(28, 274, 235, 22), weather != null ? weather.LocalForecast : "", small);
            if (GUI.Button(new Rect(255, 271, 110, 27), "도감 I", smallButton)) operation.ToggleJournal();
            Box(LoadoutRect);
            GUI.Label(new Rect(LoadoutRect.x + 12, 27, 226, 24), equipment.LoadoutName + " 장착 · 자원 " + operation.Resources, normal);
            GUI.Label(new Rect(LoadoutRect.x + 12, 57, 226, 46), weapon != null && weapon.IsAiming ? "그물 " + Mathf.RoundToInt(weapon.Charge * 100) + "% · " + weapon.ChargedRange.ToString("0.0") + "m\n" + (weapon.AimIsValid ? "놓아서 투척 · 우클릭 취소" : "투척 불가 · 방향을 바꾸세요") : "좌클릭 홀드로 그물 조준\n우클릭 작살 / E 입항", small);
            GUI.Box(new Rect(Screen.width / 2f - 270, Screen.height - 48, 540, 32), "WASD 이동   ·   좌클릭 홀드 후 놓기: 그물   ·   우클릭: 작살", smallButton);
            if (operation.ShowingNotice) GUI.Box(new Rect(Screen.width / 2f - 290, Screen.height - 96, 580, 34), operation.Notice, smallButton);
        }
        private void DrawJournal()
        {
            GUI.Label(new Rect(48, 42, 864, 50), "어종 도감", title);
            string target = FleetRules.FishName(operation.Season);
            var goal = Array.Find(FishSpecies.All, f => f.Name == target);
            string activity = goal.ActivityWeight(operation.HourOfDay) == 1f ? "활동 중" : "주 활동 시간 밖";
            GUI.Label(new Rect(48, 101, 864, 72), $"계약 · {target} ({goal.BaseName})   {goal.MinTemp}~{goal.MaxTemp}°C   {goal.Activity} · {activity}", heading);
            var entries = FishSpecies.All;
            journalScroll = GUI.BeginScrollView(new Rect(48, 177, 864, 480), journalScroll, new Rect(0, 0, 820, entries.Length * 69));
            for (int i = 0; i < entries.Length; i++)
            {
                var f = entries[i]; string region = operation.Progress.firstRegions[i];
                float y = i * 69;
                GUI.Label(new Rect(8, y, 807, 32), string.IsNullOrEmpty(region) ? $"{f.Grade}등급 · 미발견" : $"{f.Name} ({f.BaseName}) · 최초 발견 {region}", text);
                if (string.IsNullOrEmpty(region)) continue;
                string detail = f.Grade == 3 ? $"{f.Activity} · {f.Behavior}" :
                    $"{f.MinTemp}~{f.MaxTemp}°C · {f.Activity} · {(f.ActivityWeight(operation.HourOfDay) == 1f ? "활동 중" : "주 활동 시간 밖")}";
                GUI.Label(new Rect(8, y + 32, 807, 30), detail, muted);
            }
            GUI.EndScrollView();
            if (Action(new Rect(48, 690, 864, 48), "항해로 돌아가기  [I]", true, true)) operation.ToggleJournal();
        }

        private static Color TemperatureColor(float celsius) => celsius < 15f
            ? Color.Lerp(Cold, Mild, Mathf.InverseLerp(0, 15, celsius))
            : Color.Lerp(Mild, Warm, Mathf.InverseLerp(15, 30, celsius));

        private void DrawTemperatureMap()
        {
            var weather = voyage.Weather;
            var bounds = weather.MapBounds;
            float south = bounds.min.z, north = weather.NorthLimit;
            const int columns = 144;
            int rows = Mathf.Max(1, Mathf.RoundToInt(columns * (north - south) / bounds.size.x));
            var range = FleetRules.TargetWaterRange(operation.Season);
            var evt = Event.current;
            bool toggleKey = evt.type == EventType.KeyDown && evt.keyCode == KeyCode.T;
            if (GUI.Button(new Rect(590, 53, 320, 47), $"목표 {range.x}~{range.y}°C  {(showTargetWater ? "표시 중" : "표시")} [T]", button) || toggleKey)
            {
                showTargetWater = !showTargetWater;
                gridElapsed = -1;
                if (toggleKey) evt.Use();
            }
            if (temperatureGrid == null)
                temperatureGrid = new Texture2D(columns, rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            if (gridElapsed != operation.Elapsed)
            {
                var pixels = new Color32[rows * columns];
                var targetCells = showTargetWater ? new bool[pixels.Length] : null;
                for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    var point = new Vector2(Mathf.Lerp(bounds.min.x, bounds.max.x, (col + .5f) / columns),
                        Mathf.Lerp(south, north, (row + .5f) / rows));
                    int cell = row * columns + col;
                    bool hasWater = weather.TrySample(point, out var sample);
                    pixels[cell] = hasWater ? TemperatureColor(sample.WaterTemperature) : new Color(.22f, .24f, .23f);
                    if (showTargetWater) targetCells[cell] = hasWater && sample.WaterTemperature >= range.x && sample.WaterTemperature <= range.y;
                }
                if (showTargetWater)
                {
                    for (int row = 0; row < rows; row++)
                    for (int col = 0; col < columns; col++)
                    {
                        int cell = row * columns + col;
                        if (!targetCells[cell]) continue;
                        bool edge = col == 0 || row == 0 || col == columns - 1 || row == rows - 1 ||
                            !targetCells[cell - 1] || !targetCells[cell + 1] ||
                            !targetCells[cell - columns] || !targetCells[cell + columns];
                        if (edge || (row + col) % 6 == 0) pixels[cell] = Color.Lerp(pixels[cell], Color.white, edge ? .88f : .6f);
                    }
                }
                temperatureGrid.SetPixels32(pixels);
                temperatureGrid.Apply(false);
                gridElapsed = operation.Elapsed;
            }
            GUI.Label(new Rect(48, 44, 840, 50), "해역 수온 지도", title);
            GUI.Label(new Rect(48, 100, 864, 34), "해상 관측 격자 · 회색은 육지 또는 관측 범위 밖", muted);
            var map = new Rect(48, 160, 864, Mathf.Min(430, 864 * (north - south) / bounds.size.x));
            GUI.DrawTexture(map, temperatureGrid);
            Vector2 ChartPosition(Vector3 p) => new Vector2(
                map.x + (p.x - bounds.min.x) / bounds.size.x * map.width,
                map.yMax - (p.z - south) / (north - south) * map.height);
            void Mark(Vector3 p, string label, Color color)
            {
                Vector2 at = ChartPosition(p);
                if (!map.Contains(at)) return;
                Color old = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(new Rect(at.x - 3, at.y - 3, 7, 7), Texture2D.whiteTexture);
                GUI.color = old;
                var nameRect = new Rect(at.x + 5, at.y - (color == Color.white ? 20 : 0), 68, 20);
                GUI.color = new Color(.05f, .09f, .12f, .85f);
                GUI.DrawTexture(nameRect, Texture2D.whiteTexture);
                GUI.color = old;
                GUI.Label(nameRect, label);
            }
            for (int i = 0; i < operation.PortCount; i++)
            {
                var pos = operation.PortPosition(i);
                Mark(pos, operation.PortName(i), Color.white);
                var at = ChartPosition(pos);
                var click = new Rect(at.x - 5, at.y - 21, 76, 27);
                if (Event.current.type == EventType.MouseDown && click.Contains(Event.current.mousePosition))
                { forecastPort = i; Event.current.Use(); }
            }
            var fleet = operation.GetComponent<IllegalFishingBoatSpawner>();
            if (fleet != null && (fleet.Warning || fleet.Engaged))
                foreach (var enemy in IllegalFishingBoat.Active)
                    if (enemy != null && !enemy.IsDefeated) Mark(enemy.transform.position, "접근 경보", Color.red);
            Mark(player.transform.position, "현재 위치", Color.yellow);
            if (weather.SpoutPosition is Vector3 hazard) Mark(hazard, "용오름", Color.red);
            float legendY = map.yMax + 20;
            for (int i = 0; i < 32; i++)
            {
                GUI.color = TemperatureColor(30f * i / 31);
                GUI.DrawTexture(new Rect(48 + i * 8, legendY, 8, 12), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(48, legendY + 15, 280, 26), "0°C                 15°C                30°C", muted);
            Vector2 mouse = Event.current.mousePosition;
            string reading = "커서를 바다 위에 놓아 수온을 확인하세요";
            if (map.Contains(mouse))
            {
                var world = new Vector2(Mathf.Lerp(bounds.min.x, bounds.max.x, (mouse.x - map.x) / map.width),
                    Mathf.Lerp(north, south, (mouse.y - map.y) / map.height));
                reading = weather.TrySample(world, out var sample) ? $"커서 수온   {sample.WaterTemperature:F1} °C" : "커서 위치   관측 없음";
            }
            GUI.Label(new Rect(390, legendY, 522, 38), reading, right);
            int port = forecastPort >= 0 && forecastPort < operation.PortCount ? forecastPort : operation.NearestPortIndex;
            GUI.Label(new Rect(48, 625, 864, 42), operation.PortName(port) + " · " + weather.ForecastAt(operation.PortPosition(port)), text);
            if (Action(new Rect(48, 690, 864, 48), "항해로 돌아가기  [M]", true, true)) operation.ToggleMap();
        }

        public void Dispose()
        {
            if (temperatureGrid != null) UnityEngine.Object.Destroy(temperatureGrid);
            foreach (var texture in new[] {background, card, border, gold, goldHover}) if (texture != null) UnityEngine.Object.Destroy(texture);
            if (active == this) active = null;
        }
    }
}
