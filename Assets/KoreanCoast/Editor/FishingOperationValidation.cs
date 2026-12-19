using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class FishingOperationValidation
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        private static void Property(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value, null);
        private static void Update(object target) => target.GetType().GetMethod("Update", Private).Invoke(target, null);
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void ClearEnemies()
        { foreach (var b in UnityEngine.Object.FindObjectsByType<IllegalFishingBoat>()) UnityEngine.Object.DestroyImmediate(b.gameObject); }
        private static void Begin(FishingOperation op, int index) {
            op.BeginOperation(index); op.Depart();
            if (op.Special != null) UnityEngine.Object.DestroyImmediate(op.Special.gameObject);
        }

        [MenuItem("Tools/Love and Peace/Validate Fishing Operation (Play Mode)")]
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
            var op = UnityEngine.Object.FindAnyObjectByType<FishingOperation>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var area = UnityEngine.Object.FindAnyObjectByType<KoreaSailingArea>();
            var fleet = UnityEngine.Object.FindAnyObjectByType<IllegalFishingBoatSpawner>();
            var gear = player.GetComponent<BoatEquipment>();
            using var profile = new VoyageValidationProfile(op, player);
            int savedSalvage = player.Salvage;
            var savedRandom = UnityEngine.Random.state;
            Vector3 savedPosition = player.transform.position;
            bool paused = EditorApplication.isPaused;
            EditorApplication.isPaused = true;
            var results = new List<string>();
            try
            {
                Begin(op, 0);
                Require(op.Season == VoyageSeason.Summer && op.Day == 1 && op.Remaining > 839, "Summer/day clock bootstrap failed");
                Require(!op.CanSpawn && !fleet.RollSpawn(), "Summer first 60s spawn protection failed");
                int[] thresholds = {0, 7, 8, 11, 12, 16, 17, 21, 22, 24};
                int[] brackets = {0, 0, 1, 1, 2, 2, 3, 3, 4, 4};
                for (int i = 0; i < thresholds.Length; i++) Require(FleetRules.CargoBracket(thresholds[i], 24) == brackets[i], "Cargo threshold mismatch");
                Require(FleetRules.CargoBracket(22, 36) == 2 && FleetRules.CargoBracket(33, 36) == 4, "Expanded hold ratio failed");
                Require(FleetRules.SpawnPercent(VoyageSeason.Summer, 1) == 30 && FleetRules.SpawnPercent(VoyageSeason.Autumn, 4) == 65 &&
                    FleetRules.SpawnPercent(VoyageSeason.Winter, 7) == 22 && FleetRules.SpawnPercent(VoyageSeason.Spring, 3) == 52, "Monthly probability table mismatch");
                Require(!op.IsPlayableWater(area.SailingBounds.max + Vector3.right * 5, 5), "Map edge spawning allowed");
                results.Add("PASS summer bootstrap, 60s protection, cargo thresholds/capacity, monthly risks");

                Vector3 open = savedPosition;
                bool found = false;
                for (int x = -100; x <= 100 && !found; x += 10)
                    for (int z = -100; z <= 100 && !found; z += 10)
                    {
                        Vector3 candidate = savedPosition + new Vector3(x, 0, z);
                        if (!area.IsDangerous(candidate) && area.IsSeaPath(candidate, candidate, 30) && !op.IsPortSafe(candidate)) { open = candidate; found = true; }
                    }
                Require(found, "No open sea fixture"); player.transform.position = open;
                int nets = op.Nets;
                Require(!op.TryThrowNet(open + Vector3.right * 100) && op.Nets == nets, "Out-of-range net consumed supply");
                var schools = Read<List<FishingSchool>>(op, "schools");
                Require(schools.Count >= 2, "Fish generation failed");
                for (int i = 0; i < schools.Count; i++) schools[i].transform.position = open + Vector3.right * (i < 2 ? i * 2 : 100);
                int available = schools[0].Count + schools[1].Count;
                Require(op.TryThrowNet(open) && op.Nets == 3 && !op.TryThrowNet(open), "Net use/one active net failed");
                Field(op, "netUntil", Time.time - 1); Update(op);
                Require(!op.NetActive && op.Cargo == available, "Net did not collect actual fish");
                gear.Equip(BoatGear.Hold); op.AddCargo(100);
                Require(op.Cargo == 36, "Hold overflow"); gear.Equip(BoatGear.Engine);
                Require(gear.Equipped == BoatGear.Hold && op.Cargo == 36, "Gear swap lost cargo");
                results.Add("PASS net range, supply, exclusive deployment, recovery, cargo capacity and safe gear swap");

                Field(player, "health", 50f);
                player.transform.position = op.NearestPort;
                Require(op.TryDock() && op.Delivered == 36 && op.Cargo == 0 && op.Nets == 4, "Dock unload/resupply failed");
                Require(player.Health == 75 && !op.TryDock() && player.Health == 75, "Repeat harbor visit should not repair again");
                gear.Equip(BoatGear.Engine);
                op.Depart(); player.transform.position = open; Update(op); op.AddCargo(19);
                player.transform.position = op.NearestPort;
                Require(op.TryDock() && op.Completed && op.Delivered == 55 && player.OperationStopped, "Delivery win failed");
                Require(op.NextOperation() && op.Season == VoyageSeason.Autumn && !op.Finished && op.Cargo == 0, "Autumn progression failed");
                results.Add("PASS port delivery/resupply, one repair per visit, victory, summer-to-autumn progression");

                Begin(op, 0); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 70); Property(op, "Elapsed", 70f);
                op.AddCargo(24);
                Require(fleet.RollSpawn() && fleet.ActiveCount == 1, "Summer fleet composition failed");
                Require(!fleet.RollSpawn(), "Overlapping fleets spawned");
                Property(op, "Cargo", 0); Field(fleet, "highestRolledBracket", 0); Update(fleet);
                Require(!fleet.Warning && !fleet.Engaged, "Same cargo bracket rerolled");
                op.AddCargo(8); Update(fleet);
                Require(fleet.Warning, "Higher cargo bracket should permit a new warning/roll");
                op.AddCargo(16);
                Update(fleet);
                Require(fleet.Warning && fleet.WarningRemaining > 4, "Five second alarm failed");
                Field(fleet, "warningUntil", Time.time - 1); Update(fleet);
                Require(fleet.Engaged, "Full hold should guarantee chase");
                var enemy = UnityEngine.Object.FindObjectsByType<IllegalFishingBoat>().First(b => !b.IsDefeated);
                Require(Mathf.Abs(enemy.Health - 56) < .1f, "Summer durability scaling failed");
                enemy.transform.position = open + Vector3.right * 15; enemy.Tick(0);
                Field(enemy, "nextAttack", Time.time - 1);
                int projectileCount = UnityEngine.Object.FindObjectsByType<BoatHarpoonProjectile>().Length;
                enemy.Tick(0);
                Require(UnityEngine.Object.FindObjectsByType<BoatHarpoonProjectile>().Length == projectileCount + 1, "Enemy harpoon attack failed");
                foreach (var shot in UnityEngine.Object.FindObjectsByType<BoatHarpoonProjectile>()) UnityEngine.Object.DestroyImmediate(shot.gameObject);
                float near = enemy.CollisionRadius + player.CollisionRadius + 1;
                enemy.transform.position = open + Vector3.right * near;
                enemy.Tick(1);
                Require(enemy.ProximityRemaining < 2.1f, "Proximity timer did not advance");
                enemy.transform.position = open + Vector3.right * 22; enemy.Tick(.1f);
                Require(enemy.ProximityRemaining == 3, "Broken proximity did not reset timer");
                enemy.transform.position = open + Vector3.right * near; enemy.Tick(1.6f);
                enemy.transform.position = open + Vector3.right * near; enemy.Tick(1.5f);
                Require(op.Cargo == 21 && !fleet.Engaged && enemy.State == IllegalBoatState.Flee, "Summer fleet loot/withdraw failed");
                fleet.ReportProximity(enemy); Require(op.Cargo == 21, "Fleet double loot occurred");
                int salvage = player.Salvage; enemy.TakeDamage(1000); enemy.TakeDamage(1000);
                Require(enemy.IsDefeated && player.Salvage == salvage + 5, "Capture reward repeated/missing");
                results.Add("PASS one summer fleet, alarm, guaranteed full-cargo chase, proximity reset, fleet-wide loot cap, retreat, one capture reward");

                Begin(op, 1); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 70); Property(op, "Elapsed", 70f);
                Require(fleet.RollSpawn() && fleet.ActiveCount >= 1 && fleet.ActiveCount <= 2, "Autumn composition failed");
                Begin(op, 2); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 70); Property(op, "Elapsed", 70f);
                Require(fleet.RollSpawn(), "Winter spawn failed");
                Require(UnityEngine.Object.FindObjectsByType<IllegalFishingBoat>().All(b => Mathf.Abs(b.Health - 104) < .1f), "Winter health failed");
                Begin(op, 3); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 70); Property(op, "Elapsed", 70f);
                Require(fleet.RollSpawn() && fleet.ActiveCount >= 2 && fleet.ActiveCount <= 3, "Spring fleet failed");
                results.Add("PASS autumn/winter/spring fleet compositions and winter durability");

                Begin(op, 0); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 700); Property(op, "Elapsed", 600f); Update(fleet);
                Require(fleet.ActiveCount == 1, "Summer day-six practice encounter failed");
                fleet.Withdraw("test"); ClearEnemies(); Update(fleet);
                Require(!fleet.RollSpawn(), "45 second encounter cooldown failed");
                Begin(op, 0); ClearEnemies(); player.transform.position = open;
                Field(op, "departureTime", Time.time - 70); Property(op, "Elapsed", 70f);
                op.ExternalDanger = true; Update(fleet);
                Require(!fleet.RollSpawn(), "External danger deferral failed"); op.ExternalDanger = false;
                Field(fleet, "pending", true); Field(fleet, "rolledDay", 1); op.ExternalDanger = true;
                Property(op, "Elapsed", 121f);
                int seed = 0;
                for (; seed < 100; seed++) { UnityEngine.Random.InitState(seed); if (UnityEngine.Random.value > .3f) break; }
                UnityEngine.Random.InitState(seed); Update(fleet);
                Require(!Read<bool>(fleet, "pending"), "Deferred encounter survived its day"); op.ExternalDanger = false;
                Property(op, "Elapsed", 840f); Update(op);
                Require(op.Failed && player.OperationStopped && !fleet.RollSpawn(), "Deadline/gameover freeze failed");
                results.Add("PASS day-six fallback, encounter cooldown, external-danger deferral, deadline failure/freeze");
            }
            finally
            {
                op.ExternalDanger = false; player.transform.position = savedPosition;
                op.BeginOperation(0); ClearEnemies(); gear.Equip(BoatGear.Engine);
                Field(player, "<Salvage>k__BackingField", savedSalvage);
                UnityEngine.Random.state = savedRandom; EditorApplication.isPaused = paused;
            }
            Directory.CreateDirectory("Logs");
            string report = string.Join("\n", results);
            File.WriteAllText("Logs/FishingOperationValidation.txt", report);
            Debug.Log(report); return report;
        }
    }
}
