using System;
using UnityEngine;

namespace KoreanCoast
{
    public sealed class MarineVisualCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public GameObject prefab; }
        public Entry[] entries;
        public static GameObject Find(string id)
        {
            var catalog = Resources.Load<MarineVisualCatalog>("KoreanCoast/MarineVisualCatalog");
            if (catalog != null && catalog.entries != null)
                foreach (var entry in catalog.entries) if (entry.id == id) return entry.prefab;
            return null;
        }

        // Only replace the decorative hull. Equipment mounts and gameplay components stay intact.
        public static void ReplaceHull(Transform parent, string id)
        {
            var prefab = Find(id);
            if (parent == null || prefab == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                if (child.name.StartsWith("Equipment - ") || child.name == "Illegal Boat Red Marker") continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            Instantiate(prefab, parent, false).name = "Asset Hull - " + id;
        }

        public static GameObject Create(string id, Transform parent)
        {
            var prefab = Find(id);
            return prefab != null ? Instantiate(prefab, parent, false) : null;
        }
    }
}
