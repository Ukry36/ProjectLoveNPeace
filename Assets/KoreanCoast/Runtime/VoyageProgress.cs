using System;
using UnityEngine;

namespace KoreanCoast
{
    [Serializable]
    public sealed class VoyageProgress
    {
        internal const string Key = "KoreanCoast.Voyage.v1";
        public int resources, netLevel, unlockedIndex;
        public int hullTier = 1;
        public int gearMask = 1 << (int)BoatGear.Engine;
        public int[] gearLevels = new int[5];
        public float[] bestSeconds = new float[4];
        public string[] firstRegions = new string[FishSpecies.All.Length];

        [NonSerialized] private string storageKey = Key;
        public static VoyageProgress Load(string storageKey = Key)
        {
            var p = new VoyageProgress();
            if (PlayerPrefs.HasKey(storageKey))
            {
                try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(storageKey), p); }
                catch (ArgumentException) { Debug.LogWarning("항해 기록을 읽을 수 없습니다."); p = new VoyageProgress(); }
            }
            Array.Resize(ref p.gearLevels, 5);
            Array.Resize(ref p.bestSeconds, 4);
            Array.Resize(ref p.firstRegions, FishSpecies.All.Length);
            p.hullTier = Mathf.Clamp(p.hullTier, 1, 3);
            p.unlockedIndex = Mathf.Clamp(p.unlockedIndex, 0, 3);
            p.storageKey = storageKey;
            return p;
        }
        public void Save()
        {
            PlayerPrefs.SetString(storageKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }
}
