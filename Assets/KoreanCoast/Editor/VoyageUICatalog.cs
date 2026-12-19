using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class VoyageUICatalog
    {
        private const string Root = "Assets/LovePeaceUI/";
        private const string Path = "Assets/Resources/KoreanCoast/VoyageUI.asset";

        [MenuItem("Tools/사랑과 평화 UI/3. 게임 연결 목록 갱신")]
        public static void Build()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<VoyageUIAssets>(Path);
            if (!catalog) catalog = ScriptableObject.CreateInstance<VoyageUIAssets>();
            catalog.screens = Directory.GetFiles(Root + "Prefabs", "*.prefab")
                .Where(p => !System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetFileName(p), "^(05|06|14|16|17)_"))
                .OrderBy(p => p).Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToArray();
            Sprite[] Sprites(params string[] dirs) => dirs.SelectMany(d =>
                Directory.GetFiles(Root + "assets/" + d, "*.png")).OrderBy(p => p)
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s).ToArray();
            catalog.sprites = Sprites("sprite", "icon", "sticker");
            catalog.silhouettes = Sprites("unknown");
            catalog.gameData = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "game_data.json");
            catalog.messages = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "strings.json");

            // Bake only the lookup data. No readable texture copies are needed in the player.
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes(Root + "assets/sprite/temp_ramp.png"));
            catalog.ramp = Enumerable.Range(0, 256).Select(x => (Color32)source.GetPixelBilinear(x / 255f, .5f)).ToArray();
            source.LoadImage(File.ReadAllBytes(Root + "assets/map/map_land.png"));
            catalog.land = Enumerable.Range(0, 160 * 154).Select(i =>
                (byte)(source.GetPixelBilinear((i % 160 + .5f) / 160, (i / 160 + .5f) / 154).a * 255)).ToArray();
            Object.DestroyImmediate(source);
            if (!AssetDatabase.Contains(catalog)) AssetDatabase.CreateAsset(catalog, Path);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"UI: {catalog.screens.Length} screens, {catalog.sprites.Length} sprites.");
        }
    }
}
