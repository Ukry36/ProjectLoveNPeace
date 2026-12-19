using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KoreanCoast.Editor
{
    public static class MarineAssetSetup
    {
        private const string Output = "Assets/KoreanCoast/Generated/Marine";
        private const string CatalogPath = "Assets/Resources/KoreanCoast/MarineVisualCatalog.asset";
        [InitializeOnLoadMethod] private static void Schedule() { EditorApplication.delayCall += Ensure; }
        private static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Ensure; return; }
            if (AssetDatabase.LoadAssetAtPath<MarineVisualCatalog>(CatalogPath) == null) Build();
        }
        [MenuItem("Tools/Love and Peace/Build Marine Assets")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before building marine assets.");
            Directory.CreateDirectory(Output); Directory.CreateDirectory("Assets/Resources/KoreanCoast"); AssetDatabase.Refresh();
            var entries = new List<MarineVisualCatalog.Entry>();
            string boats = "Assets/Assets/배_6종/배_6종/boat/";
            foreach (string id in new[] { "boat_lv1_light", "boat_lv2", "boat_lv3", "boat_enemy", "boat_enemy_lv2", "boat_enemy_lv3" })
                entries.Add(BuildModel(id, boats, 8, true));
            string fish = "Assets/Assets/물고기_10종/물고기_10종/fish/";
            foreach (string id in new[] { "fish_squid", "fish_tuna", "fish_mackerel", "fish_anchovy", "fish_octopus", "fish_crab", "fish_shrimp", "fish_turtle", "fish_shark", "fish_sunfish" })
                entries.Add(BuildModel(id, fish, id == "fish_tuna" ? 2.2f : 1.8f, false));
            string projectiles = "Assets/Assets/작살과_어망/작살과_어망/projectile/";
            entries.Add(BuildModel("proj_harpoon", projectiles, 1.8f, false));
            entries.Add(BuildModel("proj_net_ball", projectiles, .8f, false));
            entries.Add(BuildModel("proj_net", projectiles, 2, false));
            var catalog = AssetDatabase.LoadAssetAtPath<MarineVisualCatalog>(CatalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<MarineVisualCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            catalog.entries = entries.ToArray(); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            Debug.Log("Marine asset catalog built: " + entries.Count + " models.");
        }
        private static MarineVisualCatalog.Entry BuildModel(string id, string folder, float length, bool hull)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + id + ".fbx");
            if (source == null) throw new InvalidOperationException("Missing marine asset: " + folder + id);
            var root = new GameObject(id);
            try
            {
                var facing = new GameObject("Model Axis"); facing.transform.SetParent(root.transform, false);
                // After FBX axis conversion, bows, fish heads and harpoon tips point along +X.
                facing.transform.localRotation = Quaternion.identity;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.transform.SetParent(facing.transform, false); // Preserve the FBX importer's Z-up conversion.
                Bounds bounds = BoundsOf(root);
                float size = id == "proj_net" ? Mathf.Max(bounds.size.x, bounds.size.z) : Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                facing.transform.localScale = Vector3.one * length / Mathf.Max(.001f, size);
                bounds = BoundsOf(root);
                facing.transform.localPosition -= new Vector3(bounds.center.x, hull ? bounds.min.y - .1f : bounds.center.y, bounds.center.z);
                string materialPath = Output + "/" + id + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, materialPath); }
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + id + "_color.png"));
                material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", .2f);
                foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                EditorUtility.SetDirty(material);
                return new MarineVisualCatalog.Entry { id = id, prefab = PrefabUtility.SaveAsPrefabAsset(root, Output + "/" + id + ".prefab") };
            }
            finally { Object.DestroyImmediate(root); }
        }
        private static Bounds BoundsOf(GameObject node)
        {
            var renderers = node.GetComponentsInChildren<Renderer>(); var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
