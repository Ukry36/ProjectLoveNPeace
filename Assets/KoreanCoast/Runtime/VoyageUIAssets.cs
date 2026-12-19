using UnityEngine;

namespace KoreanCoast
{
    public sealed class VoyageUIAssets : ScriptableObject
    {
        public GameObject[] screens;
        public Sprite[] sprites, silhouettes;
        public Color32[] ramp;
        public byte[] land;
        public TextAsset gameData, messages;
    }
}
