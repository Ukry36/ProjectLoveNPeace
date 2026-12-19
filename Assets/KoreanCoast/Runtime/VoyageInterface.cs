using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;


namespace KoreanCoast
{
    [DefaultExecutionOrder(-100)]
    public sealed partial class VoyageInterface : MonoBehaviour
    {
        enum Page { Title=1, Departure, Upgrade, Hud, Map=7, Harbor, Success, Failure, Codex, Settings, Intro, Info=15 }
        [Serializable] class Data { public Fish[] fish; public Port[] ports; }
        [Serializable] class Fish { public string name, @base, sticker, time, timeIcon; }
        [Serializable] class Port { public string key, name, sea, marker; }
        [Serializable] class Messages { public Line[] strings; }
        [Serializable] class Line { public string id, text, speaker, icon; }

        VoyageUIAssets assets;
        Data data;
        Dictionary<string, Line> lines;
        readonly Dictionary<string, Sprite> art = new();
        readonly Dictionary<Page, RectTransform> views = new();
        FishingOperation op;
        KoreanCoastBoatPlayer boat;
        BoatEquipment gear;
        BoatGear startingGear;
        BoatHarpoon weapon;
        KoreaVoyage voyage;
        Camera cam;
        Page page, codexReturn, settingsReturn;
        RectTransform root => views[page];
        RectTransform hud => views[Page.Hud];
        Fish target => FishFor((FishKind)op.Season);
        Fish FishFor(FishKind kind) => Array.Find(data.fish, f => f.name == FleetRules.FishName(kind));
        static readonly string[] Seasons = { "봄", "여름", "가을", "겨울" };
        static readonly Color Ink = new Color32(18,32,58,255), White = new Color32(251,247,236,255), Yellow = new Color32(247,190,43,255);
        const string Pref = "LovePeace.UI.";
        float introTime;
        bool tutorial;
        int tutorialStep;
        int lastInputFrame;
        bool Overlay => page == Page.Map || page == Page.Info || page == Page.Settings || page == Page.Codex;

        public void Initialize(FishingOperation mission, KoreanCoastBoatPlayer player, KoreaVoyage owner, Camera camera)
        {
            op = mission; boat = player; voyage = owner; cam = camera;
            gear = boat.GetComponent<BoatEquipment>();
            startingGear = gear.Equipped;
            weapon = boat.GetComponent<BoatHarpoon>();
            assets = Resources.Load<VoyageUIAssets>("KoreanCoast/VoyageUI");
            data = JsonUtility.FromJson<Data>(assets.gameData.text);
            lines = JsonUtility.FromJson<Messages>(assets.messages.text).strings.ToDictionary(l => l.id);
            foreach (var s in assets.sprites) art[s.name] = s;
            foreach (var s in assets.silhouettes) art["unknown/" + s.name] = s;
            if (!EventSystem.current)
                new GameObject("Voyage EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform);
            foreach (var prefab in assets.screens)
            {
                var id = (Page)int.Parse(prefab.name.Substring(0,2));
                var view = (RectTransform)Instantiate(prefab, transform, false).transform;
                view.name = prefab.name;
                views.Add(id, view);
                view.GetComponent<Canvas>().sortingOrder = id == Page.Hud ? 0 : 10;
                view.gameObject.SetActive(false);
            }
            LoadSettings();
            RestoreProgress();
            SetupHud();
            op.Caught += Catch;
            op.Message += Notice;
            Show(Page.Title);
        }

        static RectTransform R(Transform parent, string path) => (RectTransform)parent.Find(path);
        static void Visible(Transform parent, string path, bool show) => parent.Find(path).gameObject.SetActive(show);
        static Text Label(Transform parent, string path, object value)
        {
            var t = parent.Find(path).GetComponent<Text>();
            t.text = value.ToString();
            return t;
        }
        static void Fit(Text t)
        {
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = 18;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
        }
        void Pic(Transform parent, string path, string name) => parent.Find(path).GetComponent<Image>().sprite = art[name];
        static Button Click(Transform parent, string path, Action action, bool enabled = true)
        {
            var go = parent.Find(path).gameObject;
            var b = go.GetComponent<Button>();
            if (!b)
            {
                b = go.AddComponent<Button>();
                b.targetGraphic = go.GetComponent<Image>();
                b.targetGraphic.raycastTarget = true;
            }
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.interactable = enabled;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => action());
            return b;
        }
        static RectTransform Copy(Transform template, Transform parent, string name)
        {
            var copy = (RectTransform)Instantiate(template, parent, false);
            copy.name = name;
            return copy;
        }
        static void Gauge(Transform parent, string path, float value)
        {
            var fill = R(parent, path);
            float v = Mathf.Clamp01(value);
            fill.anchorMax = new Vector2(v, 1);
            fill.offsetMax = new Vector2(3 - 6 * v, -3);
            fill.gameObject.SetActive(v > .02f);
        }

        void Show(Page next)
        {
            if (page==Page.Settings && next!=Page.Settings && next!=Page.Codex) LoadSettings();
            var previous = page;
            bool wasOverlay = Overlay;
            page = next;
            if (previous != next && (wasOverlay || Overlay))
            {
                bool returning = (previous == Page.Codex && next == codexReturn) ||
                                 (previous == Page.Settings && next == settingsReturn);
                op.Sound?.Panel(Overlay && !returning);
            }
            lastInputFrame = Time.frameCount;
            bool atSea = op.Screen == VoyageScreen.Sailing && !op.Finished;
            op.SetOverlay(atSea && Overlay);
            foreach (var pair in views)
                pair.Value.gameObject.SetActive(pair.Key == next || (pair.Key == Page.Hud && atSea && Overlay));
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (next!=Page.Hud) card.gameObject.SetActive(false);
            switch (page)
            {
                case Page.Title:
                    Click(root,"Menu/Continue", () => Prepare(continueSeason), continueSeason >= 0);
                    Click(root,"Menu/NewGame", NewGame);
                    Click(root,"Menu/Codex", OpenCodex);
                    Click(root,"Menu/Settings", OpenSettings);
                    Click(root,"Menu/Quit", () => Application.Quit());
                    break;
                case Page.Intro:
                    introTime = Time.unscaledTime;
                    Visible(root,"TutorialCard",false);
                    Click(root,"Skip", EndIntro);
                    Subtitle("INTRO_SEA");
                    break;
                case Page.Departure: Departure(); break;
                case Page.Upgrade: Upgrades(); break;
                case Page.Hud: UpdateHud(); break;
                case Page.Map: OpenMap(); break;
                case Page.Info: PauseMenu(); Info(); break;
                case Page.Codex: Codex(); break;
                case Page.Settings: PauseMenu(); Settings(); break;
                case Page.Harbor: Harbor(); break;
                case Page.Success: case Page.Failure: Result(); break;
            }
        }

        // The prototype stores its campaign indices in summer-first order.
        int continueSeason = -1;

        // Checkpoints return to preparation. Cargo and the clock belong to the current trip only.
        void RestoreProgress()
        {
            continueSeason=PlayerPrefs.GetInt(Pref+"season",-1);
            if (continueSeason<0 || continueSeason>=Seasons.Length) { continueSeason=-1; return; }
            boat.RestoreSalvage(PlayerPrefs.GetInt(Pref+"resources"));
            op.RestoreNetLevel(PlayerPrefs.GetInt(Pref+"nets"));
            foreach (var g in Gears)
                if (g!=BoatGear.None) gear.RestoreLevel(g,PlayerPrefs.GetInt(Pref+"level."+g));
            gear.Equip((BoatGear)PlayerPrefs.GetInt(Pref+"equipped",(int)gear.Equipped));
        }
        void SaveProgress()
        {
            PlayerPrefs.SetInt(Pref+"season",continueSeason);
            PlayerPrefs.SetInt(Pref+"resources",op.Resources);
            PlayerPrefs.SetInt(Pref+"nets",op.NetUpgradeLevel);
            PlayerPrefs.SetInt(Pref+"equipped",(int)gear.Equipped);
            foreach (var g in Gears)
                if (g!=BoatGear.None) PlayerPrefs.SetInt(Pref+"level."+g,gear.Level(g));
            PlayerPrefs.Save();
        }
        void NewGame()
        {
            tutorial = PlayerPrefs.GetInt(Pref+"Intro") == 0;
            tutorialStep = 0;
            if (tutorial) Show(Page.Intro);
            else Prepare((int)VoyageSeason.Spring, newGame: true);
        }
        void Prepare(int season, bool newGame = false)
        {
            continueSeason = season;
            op.BeginOperation(Array.IndexOf(FleetRules.Campaign, (VoyageSeason)season));
            if (newGame)
            {
                // BeginOperation clears cargo and restores the hull before Equip checks them.
                boat.RestoreSalvage(0);
                op.RestoreNetLevel(0);
                foreach (var g in Gears)
                    if (g != BoatGear.None) gear.RestoreLevel(g, 0);
                gear.Equip(startingGear);
                SaveProgress();
            }
            op.SelectPort(RecommendedPort());
            ClearHud();
            Show(Page.Departure);
        }
        void Sail()
        {
            if (!op.Depart()) return;
            SaveProgress();
            Show(Page.Hud);
            Toast("SAIL_START");
        }
        void Subtitle(string id)
        {
            Label(root,"Subtitle/Speaker/SpeakerName",lines[id].speaker);
            Label(root,"Subtitle/Line",lines[id].text).fontSize = largeText ? 41 : 34;
        }
        void EndIntro()
        {
            PlayerPrefs.SetInt(Pref+"Intro",1);
            Prepare((int)VoyageSeason.Spring, newGame: true);
        }
        void Update()
        {
            if (!op || lastInputFrame == Time.frameCount) return;
            var keys = Keyboard.current;
            bool esc = keys != null && keys.escapeKey.wasPressedThisFrame;
            bool map = keys != null && keys.mKey.wasPressedThisFrame;
            bool book = keys != null && keys.iKey.wasPressedThisFrame;
            switch (page)
            {
                case Page.Intro:
                    float age = Time.unscaledTime - introTime;
                    if (esc || age >= 6) EndIntro();
                    else if (age > 2.7f) Subtitle("INTRO_CAPTAIN");
                    break;
                case Page.Hud:
                    if (op.Finished || op.Screen != VoyageScreen.Sailing) break;
                    if (esc) Show(Page.Info);
                    else if (map) { if (tutorial && tutorialStep==0) tutorialStep=1; Show(Page.Map); }
                    else if (book) OpenCodex();
                    break;
                case Page.Map:
                    if (esc || map) Show(Page.Hud);
                    else if (keys != null && keys.tKey.wasPressedThisFrame) ToggleRange();
                    else CursorTemperature();
                    break;
                case Page.Info: if (esc) Show(Page.Hud); break;
                case Page.Codex: if (esc || book) Show(codexReturn); break;
                case Page.Settings: if (esc) CancelSettings(); else SoundInput(); break;
                case Page.Upgrade: if (esc) Show(upgradeReturn); break;
                case Page.Departure: if (esc) Show(Page.Title); break;
            }
        }
        void LateUpdate()
        {
            if (!op) return;
            if (page == Page.Hud)
            {
                if (op.Screen == VoyageScreen.Harbor) Show(Page.Harbor);
                else if (op.Finished) Show(op.Completed ? Page.Success : Page.Failure);
                else UpdateHud();
            }
            if (page == Page.Harbor || page == Page.Success || page == Page.Failure) AnimateReceipt();
        }
        void OnDestroy()
        {
            if (op) { op.Caught -= Catch; op.Message -= Notice; op.SetOverlay(false); }
            DisposeMaps();
        }
    }
}
