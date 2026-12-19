using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KoreanCoast.Editor
{
    public static class SpecialEncounterValidation
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static void Require(bool value, string label) { if (!value) throw new InvalidOperationException(label); }
        private static void ResetDamage(KoreanCoastBoatPlayer player) { Field(player, "protectionUntil", Time.time - 1); Field(player, "lastDamageTime", -100f); player.RestoreHull(); }

        [MenuItem("Tools/Love and Peace/Validate Special Encounters (Play Mode)")]
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
            var op = Object.FindAnyObjectByType<FishingOperation>();
            var player = Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var director = op.Specials;
            bool paused = EditorApplication.isPaused;
            bool save = director.SaveDiscoveries;
            var weather = director.WeatherOverride;
            Vector3 original = player.transform.position;
            int originalResources = player.Salvage;
            var random = UnityEngine.Random.state;
            // Test discoveries stay in memory, and the original journal is restored in finally.
            var journalField = typeof(SpecialEncounterDirector).GetField("journal", Private);
            var originalJournal = journalField.GetValue(director);
            journalField.SetValue(director, Activator.CreateInstance(originalJournal.GetType(), true));
            EditorApplication.isPaused = true; director.SaveDiscoveries = false;
            try
            {
                Require(SpecialEncounterDirector.Classify(79.9f, 5, 1) == EncounterWeather.Clear, "Clear threshold");
                Require(SpecialEncounterDirector.Classify(80, 5, 1) == EncounterWeather.Rain, "Rain threshold");
                Require(SpecialEncounterDirector.Classify(95, 4, 1) == EncounterWeather.Fog, "Fog threshold");
                Require(SpecialEncounterDirector.Classify(95, 17, 1) == EncounterWeather.Typhoon, "Wind storm threshold");
                Require(SpecialEncounterDirector.Classify(50, 2, 4) == EncounterWeather.Typhoon, "Wave storm threshold");
                int specialRolls = 0;
                for (int i = 0; i < 10000; i++) if (SpecialEncounterDirector.IsSpecialRoll((i + .5f) / 10000)) specialRolls++;
                Require(specialRolls == 100, "Global special rate must be 1%");
                Require(!SpecialEncounterDirector.Eligible(SpecialSpecies.Turtle, EncounterWeather.Rain, true) &&
                    SpecialEncounterDirector.Eligible(SpecialSpecies.Turtle, EncounterWeather.Clear, false), "Turtle weather");
                Require(SpecialEncounterDirector.Eligible(SpecialSpecies.Sunfish, EncounterWeather.Fog, false) &&
                    SpecialEncounterDirector.Eligible(SpecialSpecies.Sunfish, EncounterWeather.Typhoon, false) &&
                    !SpecialEncounterDirector.Eligible(SpecialSpecies.Sunfish, EncounterWeather.Clear, true), "Sunfish weather");
                foreach (string id in new[] { "fish_shark", "fish_octopus", "fish_turtle", "fish_sunfish" })
                    Require(MarineVisualCatalog.Find(id) != null, "Missing model: " + id);

                op.BeginOperation(0); op.Depart();
                Vector3 open = original; bool found = false;
                for (int x = -150; x <= 150 && !found; x += 10)
                    for (int z = -150; z <= 150 && !found; z += 10)
                    {
                        Vector3 point = original + new Vector3(x, 0, z);
                        if (op.IsPlayableWater(point, 36) && !op.IsPortSafe(point) && !op.IsPortSafe(point + Vector3.right * 24))
                        { open = point; found = true; }
                    }
                Require(found, "No open water for special tests");
                player.transform.position = open; Vector3 spawn = open + Vector3.right * 24;
                director.WeatherOverride = EncounterWeather.Clear;
                Require(!director.TrySpawn(SpecialSpecies.Shark, spawn), "Summer first 60s protection");
                Field(op, "departureTime", Time.time - 70); ResetDamage(player);
                op.ExternalDanger = true;
                Require(!director.TrySpawn(SpecialSpecies.Shark, spawn), "External crisis overlap"); op.ExternalDanger = false;
                Require(director.TrySpawn(SpecialSpecies.Shark, spawn), "Shark spawn");
                Require(!op.CanSpawn && !director.TrySpawn(SpecialSpecies.Kraken, spawn), "Crisis/duplicate arbitration");
                var shark = director.Active;
                Require(shark.GetComponentsInChildren<Renderer>().Length > 0, "Actual shark mesh");
                float health = player.Health;
                shark.Tick(.01f); Require(shark.Phase == SpecialPhase.Warning, "Shark warning");
                shark.Tick(.9f); Require(player.Health == health && shark.Phase == SpecialPhase.Warning, "Shark early hit");
                shark.Tick(.11f); Require(shark.Phase == SpecialPhase.Attack, "Shark warning duration");
                shark.Tick(1); Require(Mathf.Abs(player.Health - (health - 18)) < .01f, "Swept shark dash hit");
                var shot = new GameObject("Special Harpoon Test"); shot.transform.position = shark.transform.position;
                var projectile = shot.AddComponent<BoatHarpoonProjectile>();
                projectile.Launch(Object.FindAnyObjectByType<KoreaSailingArea>(), player, Vector3.right, 30, true, 65, 50);
                typeof(BoatHarpoonProjectile).GetMethod("Update", Private).Invoke(projectile, null);
                Require(shark.Health == 30, "Actual harpoon did not hit hostile special");
                Object.DestroyImmediate(shot);
                shark.TakeDamage(30); Require(director.Active == null && director.HasDiscovered(SpecialSpecies.Shark), "Shark defeat/discovery");

                ResetDamage(player); player.transform.position = open;
                Require(director.TrySpawn(SpecialSpecies.Shark, spawn), "Second shark"); shark = director.Active;
                shark.Tick(.01f); shark.Tick(1.01f);
                player.transform.position = open + Vector3.forward * 20; shark.Tick(1);
                Require(player.Health == player.MaximumHealth, "Dodged locked dash hit player");
                director.Release(shark); player.transform.position = open;

                Require(director.TrySpawn(SpecialSpecies.Kraken, spawn), "Kraken spawn");
                var kraken = director.Active; kraken.Tick(.01f); kraken.Tick(1.4f);
                Require(player.Health == player.MaximumHealth && kraken.Phase == SpecialPhase.Warning, "Kraken early hit");
                kraken.Tick(.11f); kraken.Tick(.01f);
                Require(player.Health == player.MaximumHealth - 12, "Kraken strike");
                kraken.transform.position = open;
                Require(op.TryThrowNet(open), "Net fixture");
                typeof(FishingOperation).GetMethod("Update", Private).Invoke(op, null);
                Require(!op.NetActive && op.Nets == 3, "Hostile did not tear actual net");
                kraken.TakeDamage(100); Require(director.HasDiscovered(SpecialSpecies.Kraken), "Kraken discovery");

                int cargo = op.Cargo;
                player.AddSalvage(40);
                for (int capture = 0; capture < 2; capture++)
                {
                    Require(director.TrySpawn(SpecialSpecies.Turtle, spawn), "Turtle spawn");
                    int before = player.Salvage;
                    string message = director.Capture(spawn, 3);
                    Require(message.Contains("벌금") && player.Salvage == before - 20 && director.Active == null, "Repeated turtle fine");
                    Require(director.Capture(spawn, 3) == "", "Double capture");
                }
                Require(op.Cargo == cargo && director.HasDiscovered(SpecialSpecies.Turtle), "Protected species sold as ordinary cargo");
                director.WeatherOverride = EncounterWeather.Fog; director.RefreshWeather();
                Require(Mathf.Abs(director.HarpoonRangeMultiplier - .65f) < .001f, "Fog range");
                Require(director.TrySpawn(SpecialSpecies.Sunfish, spawn), "Sunfish fog spawn");
                var sunfish = director.Active; Vector3 stationary = sunfish.transform.position;
                op.BeginOperation(0); Require(director.Active == null, "Operation reset cleanup");
                op.Depart(); player.transform.position = open; director.WeatherOverride = EncounterWeather.Typhoon;
                Require(director.TrySpawn(SpecialSpecies.Sunfish, spawn), "Sunfish typhoon spawn");
                director.Capture(spawn, 3); Require(director.DiscoveryCount == 4, "Four unique discoveries");
                foreach (var d in director.Discoveries) Require(!string.IsNullOrEmpty(d.sea) && d.latitude > 30 && d.longitude > 120, "Discovery geographic record");
                director.WeatherOverride = EncounterWeather.Clear;
                Require(director.TrySpawn(SpecialSpecies.Turtle, spawn), "Pause fixture spawn");
                var turtle = director.Active; stationary = turtle.transform.position;
                player.transform.position = op.NearestPort; op.TryDock(); turtle.Tick(10);
                Require(turtle.transform.position == stationary, "Menu must freeze encounters");

                const string result = "PASS 1% roll, weather eligibility, 4 actual models, departure protection, crisis arbitration, shark warning/swept hit/dodge, kraken warning/strike, net tear, repeat turtle fine, release/no cargo, 4 discovery records, operation reset, menu freeze, fog range";
                Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/SpecialEncounterValidation.txt", result); Debug.Log(result); return result;
            }
            finally
            {
                director.SaveDiscoveries = save; director.WeatherOverride = weather;
                journalField.SetValue(director, originalJournal); op.ExternalDanger = false;
                Field(player, "<Salvage>k__BackingField", originalResources);
                player.transform.position = original; ResetDamage(player); op.BeginOperation(0);
                UnityEngine.Random.state = random; EditorApplication.isPaused = paused;
            }
        }
    }
}
