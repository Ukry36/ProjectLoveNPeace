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
        private Vector2 portScroll;
        private Vector2 cargoScroll;
        private static VoyageInterface active;
        private static readonly Color Ink = new Color(.94f, .9f, .8f);
        private static readonly Color Muted = new Color(.68f, .61f, .48f);
        private static readonly Color Accent = new Color(.91f, .68f, .24f);
        public static Rect HudRect => new Rect(16, 16, 360, 316);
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
            bool harbor = operation.Screen == VoyageScreen.Harbor;
            float height = harbor ? 1020 : 780;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / height);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) * .5f, (Screen.height - height * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
            Box(new Rect(20, 16, 920, height - 32));
            if (operation.Finished && !harbor) DrawResult();
            else if (operation.Screen == VoyageScreen.Mission) DrawMission();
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
            float portTemperature = operation.TemperatureAt(operation.PortPosition(operation.SelectedPort), out bool portObserved);
            Row(270, "적정 / 출항지 수온", new[] {"12~20°C", "22~28°C", "15~22°C", "4~12°C"}[(int)operation.Season] + " / " + portTemperature.ToString("0.0") + "°C" + (portObserved ? " 관측" : " 예시"));
            Row(313, "주 활동 / 작전 마감", new[] {"밤", "낮", "해질녘", "오전"}[(int)operation.Season] + " / 7일차 자정");
            Row(356, "납품 / 기본 어창", operation.Target + "마리 / " + operation.Capacity + "마리");
            Row(399, "완수 보상", "자원 " + operation.ContractReward + " + 위판 수입");
            GUI.Label(new Rect(48, 451, 864, 50), "커서로 그물을 놓을 곳을 고르고 좌클릭을 길게 누르면 범위가 커집니다. 위판장에서 목표 어종을 납품하고 나머지는 판매하세요.", muted);
            GUI.Label(new Rect(48, 515, 864, 34), "출항할 항구", heading);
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
            GUI.Label(new Rect(48, 95, 864, 28), operation.Day + "일차 " + operation.ClockLabel + " · 시세는 항구와 날짜마다 달라요", muted);
            GUI.Label(new Rect(48, 143, 300, 28), "어종", muted);
            GUI.Label(new Rect(375, 143, 130, 28), "수량", muted);
            GUI.Label(new Rect(530, 143, 100, 28), "단가", muted);
            GUI.Label(new Rect(640, 143, 110, 28), "금액", muted);
            int row = 0;
            int occupied = 0;
            for (int i = 0; i < FishSpawnRules.All.Length; i++) if (operation.CargoOf((FishKind)i) > 0) occupied++;
            cargoScroll = GUI.BeginScrollView(new Rect(40, 179, 888, 176), cargoScroll, new Rect(0, 0, 864, Mathf.Max(160, occupied * 42 + 8)));
            for (int i = 0; i < FishSpawnRules.All.Length; i++)
            {
                var species = (FishKind)i; int count = operation.CargoOf(species);
                if (count == 0) continue;
                float y = 6 + row++ * 42;
                bool delivery = species == (FishKind)(int)operation.Season && operation.Delivered < operation.Target;
                GUI.Label(new Rect(8, y, 310, 32), FleetRules.FishName(species) + (species == (FishKind)(int)operation.Season ? " · 목표" : ""), text);
                GUI.Label(new Rect(335, y, 130, 32), count + "마리", text);
                GUI.Label(new Rect(490, y, 100, 32), delivery ? "—" : operation.UnitPrice(species).ToString(), text);
                GUI.Label(new Rect(600, y, 110, 32), delivery ? "—" : (count * operation.UnitPrice(species)).ToString(), text);
                if (Action(new Rect(740, y, 132, 34), delivery ? "납품" : "판매"))
                { if (delivery) operation.DeliverCatch(); else operation.SellCatch(species); }
            }
            GUI.EndScrollView();
            if (row == 0) GUI.Label(new Rect(48, 190, 864, 36), "어창이 비어 있어요.", muted);
            if (Action(new Rect(48, 365, 864, 46), "전부 납품·판매", operation.Cargo > 0)) operation.SettleAllCatch();
            GUI.Label(new Rect(48, 417, 864, 28), "이번 방문 · 납품 " + operation.LastDelivery + "마리 / 판매 수입 " + operation.LastIncome + "자원", muted);
            Row(457, "목표 납품", operation.Delivered + " / " + operation.Target + "마리");
            Row(496, "선체 / 보유 자원", Mathf.CeilToInt(player.Health) + " / " + player.MaximumHealth + "   ·   자원 " + operation.Resources);
            if (Action(new Rect(48, 541, 864, 46), "선체 수리 · 자원 " + operation.RepairCost, !operation.Finished && operation.RepairCost > 0 && operation.Resources >= operation.RepairCost)) operation.BuyRepair();
            GUI.Label(new Rect(48, 598, 864, 30), "배 업그레이드 · 장비 효과는 1개 장착 / 그물 강화는 항상 적용", muted);
            DrawUpgrade(0, BoatGear.Engine, "엔진", "속도 증가 · 바람에 덜 밀림");
            DrawUpgrade(1, BoatGear.None, "어망", "사거리·포획 범위·보급량 증가");
            DrawUpgrade(2, BoatGear.Hold, "어창", "실을 수 있는 양 증가 · 선체 흔들림 감소");
            DrawUpgrade(3, BoatGear.Harpoon, "작살", "작살 피해 증가 · 발사 반동");
            DrawUpgrade(4, BoatGear.Lamp, "등불", "조명 범위·밝기 증가 · 등불 흔들림");
            if (Action(new Rect(48, 945, 864, 42), operation.Completed ? "작전 결과 보기" : operation.NearestPortName + "에서 출항", true, true)) operation.Depart();
        }
        private void DrawUpgrade(int index, BoatGear gear, string label, string description)
        {
            float x = 48 + index % 3 * 292, y = 638 + index / 3 * 153;
            Box(new Rect(x, y, 280, 142));
            bool net = gear == BoatGear.None;
            int level = net ? operation.NetUpgradeLevel : equipment.Level(gear);
            int cost = net ? operation.NetUpgradeCost : equipment.UpgradeCost(gear);
            GUI.Label(new Rect(x + 12, y + 9, 256, 28), label + " Lv" + level + (!net && equipment.Equipped == gear ? " · 장착 중" : ""), text);
            GUI.Label(new Rect(x + 12, y + 39, 256, 42), description, muted);
            bool previous = GUI.enabled; GUI.enabled = !operation.Finished && level < 3 && operation.Resources >= cost;
            if (GUI.Button(new Rect(x + 12, y + 85, 256, 28), level >= 3 ? "최대 강화" : "강화 · 자원 " + cost, smallButton))
            { if (net) operation.BuyNetUpgrade(); else equipment.BuyUpgrade(gear); }
            GUI.enabled = previous;
            if (!net && GUI.Button(new Rect(x + 12, y + 115, 256, 22), equipment.Equipped == gear ? "장착 중" : "이 장비 장착", smallButton)) equipment.Equip(gear);
        }
        private void DrawResult()
        {
            GUI.Label(new Rect(48, 110, 864, 65), operation.Completed ? operation.CampaignComplete ? "4계절 작전 완료" : "작전 성공" : "작전 실패", fishTitle);
            GUI.Label(new Rect(48, 205, 864, 100), operation.Completed ? "납품 목표를 달성했습니다.\n완수 보상 자원 " + operation.ContractReward + " 지급" : player.IsSunk ? player.SinkingReason : "7일 안에 목표 납품량을 달성하지 못했습니다.", heading);
            Row(345, "누적 납품", operation.Delivered + " / " + operation.Target + "마리");
            Row(399, "보유 자원", operation.Resources.ToString());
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
            GUI.Label(new Rect(28, 56, 336, 24), operation.Day + "/7일차 " + operation.ClockLabel + (operation.IsNight ? " 밤" : " 낮") + " · 남은 " + seconds / 60 + ":" + (seconds % 60).ToString("00"), small);
            GUI.Label(new Rect(28, 85, 336, 24), "납품 " + operation.Delivered + "/" + operation.Target + "   어창 " + operation.Cargo + "/" + operation.Capacity + "   그물 " + operation.Nets + "/" + operation.MaximumNets, normal);
            GUI.Label(new Rect(28, 116, 336, 24), "선체 " + Mathf.CeilToInt(player.Health) + " / " + player.MaximumHealth, normal);
            var fleet = operation.GetComponent<IllegalFishingBoatSpawner>();
            GUI.Label(new Rect(28, 147, 336, 24), fleet != null ? fleet.Status + " · " + fleet.ActiveCount + "척" : "항해 중", normal);
            GUI.Label(new Rect(28, 178, 336, 24), "추격 위험 " + FleetRules.ChasePercent(FleetRules.CargoBracket(operation.Cargo, operation.Capacity)) + "% · 오늘 출현 " + FleetRules.SpawnPercent(operation.Season, operation.Day) + "%", small);
            GUI.Label(new Rect(28, 209, 336, 24), operation.NearestPortName + " " + Mathf.RoundToInt(operation.NearestPortDistance) + "m" + (operation.InSafePort ? " · 안전 구역 [E]" : ""), small);
            bool automaticRain = GUI.Toggle(new Rect(28, 240, 130, 22), voyage.AutomaticRain, "습도 자동 비");
            if(automaticRain!=voyage.AutomaticRain)voyage.SetAutomaticRain(automaticRain);
            if(voyage.AutomaticRain)
                GUI.Label(new Rect(165,240,200,22), "습도 " + (voyage.CurrentHumidity.HasValue?voyage.CurrentHumidity.Value.ToString("0")+"%":"자료 없음") + (voyage.IsRaining?" · 비":" · 맑음"), small);
            else {bool rain=GUI.Toggle(new Rect(170,240,180,22),voyage.IsRaining,"비 내리기");if(rain!=voyage.IsRaining)voyage.SetRain(rain);}
            float waterTemperature = operation.TemperatureAt(player.transform.position, out bool observed);
            float suitability = FishSpawnRules.TemperatureWeight((FishKind)(int)operation.Season, waterTemperature);
            GUI.Label(new Rect(28, 267, 336, 24), "수온 " + waterTemperature.ToString("0.0") + "°C · " + (observed ? "관측" : "기획 예시") + " · 목표 적합 " + Mathf.RoundToInt(suitability * 100) + "%", small);
            if (operation.Specials != null) GUI.Label(new Rect(28, 297, 336, 24),
                operation.Specials.WeatherLabel + " · 다음 예보 " + operation.Specials.ForecastLabel + " · 발견 " + operation.Specials.DiscoveryCount + "/4", small);
            Box(LoadoutRect);
            GUI.Label(new Rect(LoadoutRect.x + 12, 27, 226, 24), equipment.GearName(equipment.Equipped) + " 장착 · 자원 " + operation.Resources, normal);
            GUI.Label(new Rect(LoadoutRect.x + 12, 57, 226, 46), weapon != null && weapon.IsAiming ? "그물 " + Mathf.RoundToInt(weapon.Charge * 100) + "% · 반경 " + weapon.PreviewRadius.ToString("0.0") + "m\n" + (weapon.AimIsValid ? "놓아서 설치 · 우클릭 취소" : "설치 불가 · 커서를 옮기세요") : "커서 조준 · 홀드로 그물 확대\n우클릭 작살 / E 입항", small);
            GUI.Box(new Rect(Screen.width / 2f - 270, Screen.height - 48, 540, 32), "WASD 이동   ·   좌클릭 홀드 후 놓기: 그물   ·   우클릭: 작살", smallButton);
            if (operation.ShowingNotice) GUI.Box(new Rect(Screen.width / 2f - 290, Screen.height - 96, 580, 34), operation.Notice, smallButton);
        }
        public void Dispose()
        {
            foreach (var texture in new[] {background, card, border, gold, goldHover}) if (texture != null) UnityEngine.Object.Destroy(texture);
            if (active == this) active = null;
        }
    }
}
