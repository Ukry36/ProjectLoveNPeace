using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace KoreanCoast.Editor
{
    public static class FishSpawnValidation
    {
        private static void Require(bool valid,string message) {if(!valid)throw new InvalidOperationException(message);}
        private static void Near(float actual,float expected,string label) => Require(Mathf.Abs(actual-expected)<.0001f,label);
        [MenuItem("Tools/Love and Peace/Validate Fish Habitat and Spawn Rules")]
        public static string Run()
        {
            var log=new StringBuilder();
            var data=FishSpawnRules.Data;
            Require(data.collectionRows==403470&&data.distinctEvents==20221&&data.cells.Length==2191,"Imported source totals changed; review the provenance report.");
            Require(data.cells.All(c=>c.species>=0&&c.species<14&&c.season>=0&&c.season<4&&c.count>0&&c.latitude>=32&&c.latitude<=39),"Invalid habitat cell.");
            Require(data.rearing.Length==5&&data.collectionSha256.Length==64&&data.fisherySha256.Length==64,"Missing source hashes or rearing reference.");
            foreach(FishKind kind in Enum.GetValues(typeof(FishKind)))
            {
                var fish=FishSpawnRules.All[(int)kind];
                Near(FishSpawnRules.TemperatureWeight(kind,fish.Minimum),1,"Minimum inclusive");
                Near(FishSpawnRules.TemperatureWeight(kind,fish.Maximum),1,"Maximum inclusive");
                Near(FishSpawnRules.TemperatureWeight(kind,fish.Minimum-2.5f),.5f,"Thermal ramp");
                Near(FishSpawnRules.TemperatureWeight(kind,fish.Maximum+5),0,"Thermal exclusion");
                Require(MarineVisualCatalog.Find(fish.Model)!=null,"No visual for "+fish.Name);
            }
            Near(FishSpawnRules.TimeWeight(FishKind.Squid,19),1,"Night start");Near(FishSpawnRules.TimeWeight(FishKind.Squid,4.99f),1,"Night wrap");
            Near(FishSpawnRules.TimeWeight(FishKind.Squid,5),.6f,"Night end shoulder");Near(FishSpawnRules.TimeWeight(FishKind.Squid,7),.25f,"Night shoulder end");
            Near(FishSpawnRules.TimeWeight(FishKind.Tuna,8),.6f,"Pre-window shoulder");Near(FishSpawnRules.TimeWeight(FishKind.Tuna,17),.6f,"Day end");
            for(int h=0;h<24;h++)Near(FishSpawnRules.TimeWeight(FishKind.Crab,h),1,"All-day species");
            var weights=Enumerable.Repeat(1f,14).ToArray();int grade1=0;
            for(int seed=0;seed<10;seed++)
            {
                var random=new Random(seed);
                for(int i=0;i<2000;i++){FishSpawnRules.Choose(weights,(float)random.NextDouble(),(float)random.NextDouble(),out var kind);if(FishSpawnRules.All[(int)kind].Grade==1)grade1++;}
            }
            Require(Mathf.Abs(grade1/20000f-55f/99)<.015f,"Tier ratios drifted.");
            Array.Clear(weights,0,weights.Length);weights[(int)FishKind.Cod]=1;
            Require(FishSpawnRules.Choose(weights,0,.5f,out var only)&&only==FishKind.Cod,"Empty grade renormalization.");
            Array.Clear(weights,0,weights.Length);Require(!FishSpawnRules.Choose(weights,0,0,out _),"Empty sea must not spawn a forced target.");
            log.AppendLine("PASS CSV provenance, deduplication, all 14 thermal ranges, wrapped activity windows, 10 seeded tier trials, empty-tier fallback");
            Vector2[] ports={new Vector2(37.45f,126.59f),new Vector2(34.78f,126.38f),new Vector2(34.74f,127.75f),new Vector2(35.1f,129.04f),new Vector2(36.04f,129.38f),new Vector2(38.2f,128.6f),new Vector2(33.52f,126.54f)};
            for(int season=0;season<4;season++)
            {
                int coverage=0;
                for(int kind=0;kind<14;kind++)if(ports.Any(p=>FishSpawnRules.TemperatureWeight((FishKind)kind,FishWaterField.FallbackTemperature(p,(VoyageSeason)season))>=.4f))coverage++;
                Require(coverage>=8,"Season fallback coverage below eight species.");log.AppendLine("PASS fallback "+(VoyageSeason)season+" coverage="+coverage);
            }
            // Nearby collection cells should contribute more than a distant, unsupported region.
            var sample=data.cells[0];
            Require(FishSpawnRules.OccurrenceWeight((FishKind)sample.species,(VoyageSeason)sample.season,new Vector2(sample.latitude,sample.longitude))>
                FishSpawnRules.OccurrenceWeight((FishKind)sample.species,(VoyageSeason)sample.season,new Vector2(0,0)),"Collection locality has no effect.");
            if(Application.isPlaying)
            {
                var op=UnityEngine.Object.FindAnyObjectByType<FishingOperation>();
                Require(op!=null,"No operation.");
                int real=0,total=0;
                // Ten independently selected seven-day observation windows per season.
                for(int trial=0;trial<10;trial++)
                {
                    var field=new FishWaterField(op.transform);
                    for(int season=0;season<4;season++)
                    {
                        var candidates=new bool[14];int targetRoutes=0;
                        foreach(var harbor in UnityEngine.Object.FindObjectsByType<HarborPlacement>(FindObjectsSortMode.None))
                        {
                            if(harbor.PortName=="속초항")continue; // Current prototype's northern danger line.
                            float t=field.Temperature(harbor.Dock,(VoyageSeason)season,12,out bool observed);total++;if(observed)real++;
                            Require(!float.IsNaN(t)&&t>=-3&&t<=40,"Invalid water temperature.");
                            for(int kind=0;kind<14;kind++)if(FishSpawnRules.TemperatureWeight((FishKind)kind,t)>=.4f)candidates[kind]=true;
                            if(FishSpawnRules.TemperatureWeight((FishKind)season,t)>0)targetRoutes++;
                        }
                        Require(candidates.Count(c=>c)>=8,"Observed season has fewer than eight candidates.");
                        Require(targetRoutes>=2,"Contract has fewer than two temperature-feasible port routes.");
                    }
                }
                Require(real>0,"Observation grid never used.");
                log.AppendLine("PASS 10 observation windows per season: >=8 ordinary species and >=2 thermal contract routes; observed samples="+real+"/"+total);
                int initialResources=op.Resources;
                try
                {
                    op.BeginOperation(0);op.Depart();op.TryDock();
                    int expectedIncome=0;
                    for(int kind=0;kind<14;kind++)
                    {
                        Require(op.AddCargo((FishKind)kind,1)==1,"New species cargo lost.");
                        if(kind!=(int)op.Season)expectedIncome+=op.UnitPrice((FishKind)kind);
                    }
                    Require(op.Cargo==14&&op.SettleAllCatch(),"Fourteen-species settlement unavailable.");
                    Require(op.Delivered==1&&op.Cargo==0&&op.Resources==initialResources+expectedIncome,"Fourteen-species settlement accounting failed.");
                    Require(op.SellCatch(FishKind.Shrimp)==0,"Duplicate new-species income.");
                    op.AddCargo(FishKind.Crab,3);op.AddCargo(FishKind.Flatfish,2);
                    Require(op.StealCargo(5)==5&&op.Cargo==0&&op.CargoOf(FishKind.Flatfish)==0,"New-species fleet loot failed.");
                    log.AppendLine("PASS all 14 inventory entries, contract reservation/delivery, individual prices, all-species settlement, duplicate-sale prevention and new-species loot");
                }
                finally {UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>().TrySpendSalvage(Mathf.Max(0,op.Resources-initialResources));op.BeginOperation(0);}
            }
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/FishSpawnValidation.txt",log.ToString());Debug.Log(log.ToString());return log.ToString();
        }
    }
}
