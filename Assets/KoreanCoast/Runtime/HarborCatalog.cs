using System;
using UnityEngine;

namespace KoreanCoast
{
    public sealed class HarborCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public string portName; public GameObject prefab; }
        public Entry[] entries;
        public Material foundationMaterial;
        public GameObject Find(string label)
        {
            if (entries != null) foreach (var entry in entries) if (entry.portName == label) return entry.prefab;
            return null;
        }
    }
}
