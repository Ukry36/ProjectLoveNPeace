using UnityEngine;

namespace KoreanCoast
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Immutable design table.
    public sealed class FishSpecies
    {
        public readonly string Name, BaseName, Activity, Behavior;
        public readonly int Grade, MinTemp, MaxTemp;
        private readonly int start, duration;

        private FishSpecies(string name, string baseName, int grade, int min, int max, string activity, int start, int duration)
        {
            Name = name; BaseName = baseName; Grade = grade; MinTemp = min; MaxTemp = max;
            Activity = activity; this.start = start; this.duration = duration;
        }
        private FishSpecies(string name, string condition, string behavior)
        {
            Name = BaseName = name; Grade = 3; Activity = condition; Behavior = behavior;
        }

        public static readonly FishSpecies[] All = {
            new("새벽새우","새우",1,8,24,"새벽 05~08시",5,3), new("갯바람게","게",1,8,24,"온종일",0,24),
            new("볕멸치","멸치",1,11,26,"낮 10~17시",10,7), new("온물전갱이","전갱이",1,17,27,"해질녘 16~20시",16,4),
            new("노을고등어","고등어",2,15,22,"해질녘 16~20시",16,4), new("등불오징어","오징어",2,12,20,"밤 19~05시",19,10),
            new("볕참치","참치",2,22,28,"낮 10~17시",10,7), new("서늘광어","광어",2,8,19,"오전 08~12시",8,4),
            new("볕복어","복어",2,16,26,"낮 10~17시",10,7), new("찬물아귀","아귀",2,6,17,"밤 19~05시",19,10),
            new("서리대구","대구",2,4,12,"오전 08~12시",8,4), new("따숨조기","조기",2,16,25,"새벽 05~08시",5,3),
            new("밤우럭","우럭",2,10,22,"밤 19~05시",19,10), new("찬모래가자미","가자미",2,6,16,"해질녘 16~20시",16,4),
            new("상어","모든 날씨","그물을 찢고 1초 뒤 돌진한다. 옆으로 피하거나 작살로 쫓아낸다."),
            new("대왕문어","모든 날씨","그물을 찢고 촉수로 경고 원을 공격한다. 원 밖으로 피하거나 작살로 퇴치한다."),
            new("거북이","맑음","포획할 때마다 보호종 벌금이 부과된다."), new("개복치","안개 또는 태풍","악천후에 나타나며 그물로 포획할 수 있다.")
        };
        public float ActivityWeight(float hour)
        {
            float offset = Mathf.Repeat(hour - start, 24);
            if (offset < duration) return 1;
            return offset < duration + 2 || offset >= 22 ? .6f : .25f;
        }
        public float Weight(float temperature, float hour)
        {
            float outside = Mathf.Max(0, Mathf.Max(MinTemp - temperature, temperature - MaxTemp));
            return Mathf.Clamp01(1 - outside / 5f) * ActivityWeight(hour);
        }
        public const int Shark = 14, Octopus = 15, Turtle = 16, Sunfish = 17;
        public static int Roll(float temperature, float hour, bool clear, bool rough, bool allowSpecial)
        {
            int gradeRoll = Random.Range(0, 100);
            if (gradeRoll == 99 && allowSpecial)
            {
                int pick = Random.Range(0, 2 + (clear ? 1 : 0) + (rough ? 1 : 0));
                return pick < 2 ? Shark + pick : clear && pick == 2 ? Turtle : Sunfish;
            }
            if (gradeRoll == 99) gradeRoll = Random.Range(0, 99);
            int grade = gradeRoll < 55 ? 1 : 2;
            for (int attempt = 0; attempt < 2; attempt++, grade = 3 - grade)
            {
                float total = 0;
                int selected = -1;
                for (int i = 0; i < Shark; i++)
                {
                    if (All[i].Grade != grade) continue;
                    float w = All[i].Weight(temperature, hour);
                    if (w <= 0) continue;
                    total += w;
                    if (Random.value * total <= w) selected = i;
                }
                if (selected >= 0) return selected;
            }
            return -1;
        }
    }
}
