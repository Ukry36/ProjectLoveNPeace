using UnityEngine;
using UnityEngine.SceneManagement;

namespace KoreanCoast
{
    public enum VoyageSeason { Spring, Summer, Autumn, Winter }

    [ExecuteAlways, DefaultExecutionOrder(100)]
    public sealed class KoreaVoyage : MonoBehaviour
    {
        [SerializeField] private VoyageSeason season;
        [SerializeField] private bool raining;
        [SerializeField] private Renderer[] landRenderers;
        [SerializeField] private Texture2D[] seasonPalettes;
        [SerializeField] private KoreanCoastBoatPlayer player;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private ParticleSystem rain;
        [SerializeField] private ParticleSystem hitEffect;
        [SerializeField] private Light sunlight;
        [SerializeField] private Camera voyageCamera;
        private MaterialPropertyBlock properties;
        private VoyageSeason appliedSeason = (VoyageSeason)(-1);
        private bool appliedRain;
        private float hitTime;
        private Font hudFont;
        private IllegalFishingBoatSpawner boatSpawner;
        private static readonly string[] SeasonNames = { "봄", "여름", "가을", "겨울" };
        public bool IsGameOver => player != null && player.IsSunk;
        public VoyageSeason Season => season;
        public bool IsRaining => raining;

        public void Initialize(Renderer[] land, Texture2D[] palettes, KoreanCoastBoatPlayer boat,
            KoreaSailingArea area, ParticleSystem rainParticles, ParticleSystem impact, Light light, Camera camera)
        {
            landRenderers = land;
            seasonPalettes = palettes;
            player = boat;
            sailingArea = area;
            rain = rainParticles;
            hitEffect = impact;
            sunlight = light;
            voyageCamera = camera;
            ApplyEnvironment();
        }

        private void OnEnable() => ApplyEnvironment();
        private void OnValidate() { appliedSeason = (VoyageSeason)(-1); }
        public void SetSeason(VoyageSeason next) { season = next; ApplyEnvironment(); }
        public void SetRain(bool enabled) { raining = enabled; ApplyEnvironment(); }

        private void Update()
        {
            if (season != appliedSeason || raining != appliedRain) ApplyEnvironment();
            if (!Application.isPlaying || player == null) return;
            if (!IsGameOver)
            {
                player.SetWind(raining ? new Vector3(1.2f, 0, -0.5f) : Vector3.zero);
                if (rain != null) rain.transform.position = player.transform.position + Vector3.up * 70;
                if (sailingArea != null && sailingArea.IsDangerous(player.transform.position)) TriggerNorthernHit();
            }
        }

        private void ApplyEnvironment()
        {
            appliedSeason = season;
            appliedRain = raining;
            int index = Mathf.Clamp((int)season, 0, 3) * 2 + (raining ? 1 : 0);
            if (seasonPalettes != null && seasonPalettes.Length > index && seasonPalettes[index] != null)
            {
                properties ??= new MaterialPropertyBlock();
                properties.SetTexture("_BaseMap", seasonPalettes[index]);
                if (landRenderers != null)
                    foreach (var renderer in landRenderers)
                        if (renderer != null) renderer.SetPropertyBlock(properties);
            }
            if (sunlight != null) sunlight.intensity = raining ? 0.75f : 1.25f;
            if (voyageCamera != null) voyageCamera.backgroundColor = raining
                ? new Color(0.12f, 0.23f, 0.3f) : new Color(0.16f, 0.4f, 0.51f);
            if (rain != null && Application.isPlaying)
            {
                if (raining && !rain.isPlaying) rain.Play();
                if (!raining) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void TriggerNorthernHit()
        {
            if (!Application.isPlaying || player == null || IsGameOver) return;
            hitTime = Time.unscaledTime;
            if (hitEffect != null)
            {
                hitEffect.transform.position = player.transform.position + Vector3.up * 3;
                hitEffect.Play();
            }
            player.Sink();
        }

        private void OnGUI()
        {
            if (!Application.isPlaying) return;
            if (hudFont == null) hudFont = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 16);
            var previousFont = GUI.skin.font;
            GUI.skin.font = hudFont;
            GUILayout.BeginArea(new Rect(16, 16, 380, 200), GUI.skin.box);
            GUILayout.Label("사랑과 평화 1호  ·  " + SeasonNames[(int)season] + " / " + (raining ? "비" : "맑음"));
            GUI.enabled = !IsGameOver;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++)
                if (GUILayout.Button(SeasonNames[i], GUILayout.Height(28))) SetSeason((VoyageSeason)i);
            GUILayout.EndHorizontal();
            bool nextRain = GUILayout.Toggle(raining, "비 내리기");
            if (nextRain != raining) SetRain(nextRain);
            GUILayout.Label("WASD / 방향키로 이동");
            GUILayout.Label("붉은 북쪽 경계 진입 시 피격됩니다.");
            if (boatSpawner == null) boatSpawner = GetComponent<IllegalFishingBoatSpawner>();
            if (boatSpawner != null && boatSpawner.ActiveCount > 0)
                GUILayout.Label("불법어선 출현 · 주변 " + boatSpawner.ActiveCount + "척");
            GUI.enabled = true;
            GUILayout.EndArea();
            if (IsGameOver)
            {
                GUI.color = new Color(0.45f, 0, 0, Mathf.Lerp(0.75f, 0.35f, Mathf.Clamp01(Time.unscaledTime - hitTime)));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(Screen.width / 2f - 210, Screen.height / 2f - 85, 420, 170), GUI.skin.box);
                GUILayout.Label("게임 오버");
                GUILayout.Label("북한 해역에 진입해 피격되었습니다.");
                GUILayout.Space(20);
                if (GUILayout.Button("다시 출항", GUILayout.Height(38))) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                GUILayout.EndArea();
            }
            GUI.skin.font = previousFont;
        }

        private void OnDestroy()
        {
            if (hudFont != null)
            {
                if (Application.isPlaying) Destroy(hudFont);
                else DestroyImmediate(hudFont);
            }
        }
    }
}
