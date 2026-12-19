using System.IO;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class HarborAssetSetup
    {
        [InitializeOnLoadMethod] private static void Schedule() => EditorApplication.delayCall += Ensure;
        private static void Ensure()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Ensure; return; }
            if (Application.isPlaying || AssetDatabase.LoadAssetAtPath<HarborCatalog>("Assets/Resources/KoreanCoast/HarborCatalog.asset") != null) return;
            Build();
        }
        [MenuItem("Tools/Love and Peace/Build Harbor Assets")]
        public static void Build()
        {
            const string output = "Assets/KoreanCoast/Generated/Harbors";
            Directory.CreateDirectory(output); Directory.CreateDirectory("Assets/Resources/KoreanCoast"); AssetDatabase.Refresh();
            string[] ids = {"incheon", "mokpo", "yeosu", "busan", "pohang", "sokcho", "jeju"};
            string[] names = {"인천", "목포", "여수", "부산", "포항", "속초", "제주"};
            var catalog = AssetDatabase.LoadAssetAtPath<HarborCatalog>("Assets/Resources/KoreanCoast/HarborCatalog.asset");
            bool create = catalog == null;
            if (create) catalog = ScriptableObject.CreateInstance<HarborCatalog>();
            catalog.foundationMaterial = AssetDatabase.LoadAssetAtPath<Material>(output + "/Concrete.mat");
            if (catalog.foundationMaterial == null)
            {
                catalog.foundationMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(catalog.foundationMaterial, output + "/Concrete.mat");
            }
            catalog.foundationMaterial.SetColor("_BaseColor", new Color(.35f, .34f, .3f));
            catalog.entries = new HarborCatalog.Entry[7];
            for (int i = 0; i < ids.Length; i++)
            {
                string path = "Assets/Assets/항구_7종/항구_7종/" + (i + 1) + "_" + names[i] + "/port_" + ids[i];
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx");
                if (model == null) { Debug.LogError("Missing harbor asset: " + path); continue; }
                var node = new GameObject("Port " + ids[i]);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                visual.transform.SetParent(node.transform, false);
                // Preserve the importer's axis conversion under the yaw-only placement root.
                try
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(output + "/" + ids[i] + ".mat");
                    if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, output + "/" + ids[i] + ".mat"); }
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path + "_color.png")); material.SetColor("_BaseColor", Color.white);
                    foreach (var renderer in node.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
                    catalog.entries[i] = new HarborCatalog.Entry {portName = names[i] + "항", prefab = PrefabUtility.SaveAsPrefabAsset(node, output + "/" + ids[i] + ".prefab")};
                    EditorUtility.SetDirty(material);
                }
                finally { Object.DestroyImmediate(node); }
            }
            if (create) AssetDatabase.CreateAsset(catalog, "Assets/Resources/KoreanCoast/HarborCatalog.asset");
            EditorUtility.SetDirty(catalog.foundationMaterial);
            EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
        }
    }
}
