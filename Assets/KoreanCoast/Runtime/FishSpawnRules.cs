using System;
using UnityEngine;

namespace KoreanCoast
{
    // First four IDs retain the prototype's contract/inventory mapping.
    public enum FishKind { Squid, Tuna, Mackerel, Cod, Shrimp, Crab, Anchovy, Scad, Flounder, Puffer, Angler, Croaker, Rockfish, Flatfish }
    public static class FishSpawnRules
    {
        public sealed class Species
        {
            public readonly string Name, Model;
            public readonly int Grade;
            public readonly float Minimum, Maximum, Start, End;
            public Species(string name, string model, int grade, float min, float max, float start, float end)
            { Name=name;Model=model;Grade=grade;Minimum=min;Maximum=max;Start=start;End=end; }
        }
        public static readonly Species[] All = {
            new Species("등불오징어","fish_squid",2,12,20,19,5), new Species("볕참치","fish_tuna",2,22,28,10,17),
            new Species("노을고등어","fish_mackerel",2,15,22,16,20),new Species("서리대구","fish_mackerel",2,4,12,8,12),
            new Species("새벽새우","fish_shrimp",1,8,24,5,8),new Species("갯바람게","fish_crab",1,8,24,0,24),
            new Species("볕멸치","fish_anchovy",1,11,26,10,17),new Species("온물전갱이","fish_mackerel",1,17,27,16,20),
            new Species("서늘광어","fish_mackerel",2,8,19,8,12),new Species("볕복어","fish_mackerel",2,16,26,10,17),
            new Species("찬물아귀","fish_mackerel",2,6,17,19,5),new Species("따숨조기","fish_mackerel",2,16,25,5,8),
            new Species("밤우럭","fish_mackerel",2,10,22,19,5),new Species("찬모래가자미","fish_mackerel",2,6,16,16,20)
        };
        [Serializable] public sealed class Cell { public int species, season, count; public float latitude, longitude; }
        [Serializable] public sealed class RearingReference { public int species, samples; public float minimum, median, maximum; }
        [Serializable] public sealed class HabitatData
        {
            public string version, collectionSource, fisherySource, collectionSha256, fisherySha256;
            public int collectionRows, mappedRows, distinctEvents, invalidMappedRows, fisheryRows;
            public Cell[] cells; public RearingReference[] rearing;
        }
        private static HabitatData data;
        public static HabitatData Data
        {
            get
            {
                if (data == null)
                {
                    var asset=Resources.Load<TextAsset>("KoreanCoast/FishHabitat");
                    data=asset!=null?JsonUtility.FromJson<HabitatData>(asset.text):new HabitatData();
                }
                return data;
            }
        }
        public static float TemperatureWeight(FishKind kind, float temperature)
        {
            var s=All[(int)kind]; float distance=Mathf.Max(s.Minimum-temperature,temperature-s.Maximum);
            return Mathf.Clamp01(1-distance/5);
        }
        private static bool InWindow(float hour, float start, float length) => Mathf.Repeat(hour-start,24)<length;
        public static float TimeWeight(FishKind kind, float hour)
        {
            var s=All[(int)kind];if(s.End-s.Start==24)return 1;
            float duration=Mathf.Repeat(s.End-s.Start,24);
            if(InWindow(hour,s.Start,duration))return 1;
            return InWindow(hour,s.Start-2,2)||InWindow(hour,s.End,2)?.6f:.25f;
        }
        // Sampling effort is unknown: collection records are a bounded, soft occurrence prior, never an abundance estimate.
        public static float OccurrenceWeight(FishKind kind, VoyageSeason season, Vector2 latitudeLongitude)
        {
            var cells=Data.cells;if(cells==null)return 1;
            int maximum=0;foreach(var c in cells)if(c.species==(int)kind&&c.season==(int)season)maximum=Mathf.Max(maximum,c.count);
            if(maximum==0)return 1; // Missing records are unknown, not biological absence.
            float support=0;
            foreach(var c in cells)
                if(c.species==(int)kind&&c.season==(int)season)
                {
                    float north=c.latitude-latitudeLongitude.x,east=(c.longitude-latitudeLongitude.y)*.82f;
                    float local=Mathf.Exp(-(north*north+east*east)/(.6f*.6f));
                    support=Mathf.Max(support,local*Mathf.Log(1+c.count)/Mathf.Log(1+maximum));
                }
            return .5f+.5f*support;
        }
        public static float Weight(FishKind kind,float temperature,float hour,VoyageSeason season,Vector2 coordinates) =>
            TemperatureWeight(kind,temperature)*TimeWeight(kind,hour)*OccurrenceWeight(kind,season,coordinates);
        public static bool TryChoose(float temperature,float hour,VoyageSeason season,Vector2 coordinates,float tierRoll,float speciesRoll,out FishKind chosen)
        {
            var weights=new float[All.Length];
            for(int i=0;i<weights.Length;i++)weights[i]=Weight((FishKind)i,temperature,hour,season,coordinates);
            return Choose(weights,tierRoll,speciesRoll,out chosen);
        }
        public static bool Choose(float[] weights,float tierRoll,float speciesRoll,out FishKind chosen)
        {
            if(weights==null||weights.Length!=All.Length)throw new ArgumentException("One weight per fish species is required.");
            float first=0,second=0;
            for(int i=0;i<weights.Length;i++)if(All[i].Grade==1)first+=weights[i];else second+=weights[i];
            chosen=FishKind.Squid;if(first+second<=0)return false;
            // Special encounter behaviour is not implemented yet; its 1% is returned to ordinary grades 55:44.
            int grade=first<=0?2:second<=0?1:tierRoll<55f/99?1:2;
            float roll=Mathf.Clamp(speciesRoll,0,.999999f)*(grade==1?first:second);
            for(int i=0;i<weights.Length;i++)if(All[i].Grade==grade&&weights[i]>0){chosen=(FishKind)i;roll-=weights[i];if(roll<0)return true;}
            return true;
        }
    }
}
