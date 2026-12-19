using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class VoyageInterfaceValidation
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static void Update(object target) => target.GetType().GetMethod("Update", Private).Invoke(target, null);

        [MenuItem("Tools/Love and Peace/Validate Menus and Charged Net (Play Mode)")]
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Enter Play mode first.");
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var op = player.Operation;
            var weapon = player.GetComponent<BoatHarpoon>();
            var gear = player.GetComponent<BoatEquipment>();
            var fleet = op.GetComponent<IllegalFishingBoatSpawner>();
            int resources = player.Salvage;
            Vector3 start = player.transform.position;
            var levels = (int[])typeof(BoatEquipment).GetField("upgradeLevels", Private).GetValue(gear);
            var savedLevels = (int[])levels.Clone();
            int savedNetLevel = op.NetUpgradeLevel;
            bool paused = EditorApplication.isPaused;
            EditorApplication.isPaused = true;
            try
            {
                Array.Clear(levels, 0, levels.Length);
                typeof(FishingOperation).GetProperty("NetUpgradeLevel").SetValue(op, 0, null);
                Field(player, "<Salvage>k__BackingField", 0);
                op.BeginOperation(0);
                typeof(FishingOperation).GetProperty("Elapsed").SetValue(op, 30f, null);
                Require(!op.IsNight && op.ClockLabel == "12:00", "Day clock incorrect");
                typeof(FishingOperation).GetProperty("Elapsed").SetValue(op, 60f, null);
                Require(op.IsNight && op.ClockLabel == "18:00", "Night should begin after 60 seconds");
                typeof(FishingOperation).GetProperty("Elapsed").SetValue(op, 120f, null);
                Require(!op.IsNight && op.ClockLabel == "06:00", "Day should return after 120 seconds");
                typeof(FishingOperation).GetProperty("Elapsed").SetValue(op, 0f, null);
                float elapsed = op.Elapsed; Update(op);
                Require(op.Screen == VoyageScreen.Mission && Time.timeScale == 0 && player.OperationStopped && op.Elapsed == elapsed, "Mission pause failed");
                Require(!weapon.FireTowards(start + Vector3.right * 10) && !weapon.BeginNetAim() && !fleet.RollSpawn(), "Mission input leaked into gameplay");
                op.SelectPort(0);
                Require(op.Depart() && Time.timeScale > 0 && !player.OperationStopped && op.NearestPortDistance < 1, "Selected harbor departure failed");
                Require(!op.BuyNetUpgrade() && !gear.BuyUpgrade(BoatGear.Engine), "Sea purchases should be blocked");

                bool found = false; Vector3 open = player.transform.position;
                for (int x = -90; x <= 90 && !found; x += 15)
                    for (int z = -90; z <= 90 && !found; z += 15)
                    {
                        Vector3 p = start + new Vector3(x, 0, z);
                        if (op.IsPlayableWater(p, 40) && !op.IsPortSafe(p)) { open = p; found = true; }
                    }
                Require(found, "No safe net fixture"); player.transform.position = open;
                int nets = op.Nets;
                weapon.PreviewNet(open + Vector3.right * 12);
                Require(!weapon.IsAiming && weapon.AimIsValid && weapon.AimPosition == open + Vector3.right * 12 && op.Nets == nets, "Idle cursor preview failed");
                Require(weapon.BeginNetAim(), "Net charge did not start");
                weapon.UpdateNetAim(open + Vector3.right * 12, 0);
                float shortRange = weapon.PreviewRadius;
                Require(weapon.IsAiming && op.Nets == nets && weapon.AimIsValid && shortRange == 2.5f, "Initial preview or early supply consumption");
                Require(!weapon.FireTowards(open + Vector3.right * 20), "Harpoon fired while net charging");
                weapon.UpdateNetAim(open + Vector3.right * 12, .625f);
                Require(weapon.PreviewRadius > shortRange && weapon.PreviewRadius < op.NetRadius, "Hold did not increase radius");
                weapon.UpdateNetAim(open + Vector3.right * 12, 20);
                Require(Mathf.Abs(weapon.PreviewRadius - op.NetRadius) < .01f && Mathf.Abs(Vector3.Distance(open, weapon.AimPosition) - 12) < .01f, "Net maximum range clamp failed");
                weapon.CancelNetAim(); Require(!weapon.IsAiming && op.Nets == nets, "Cancel consumed a net");
                weapon.BeginNetAim(); weapon.UpdateNetAim(open + Vector3.right * 1000, .4f);
                Require(!weapon.AimIsValid && !weapon.ReleaseNet() && op.Nets == nets, "Invalid release consumed a net");
                weapon.BeginNetAim(); weapon.UpdateNetAim(open + Vector3.right * 12, .625f);
                Require(weapon.ReleaseNet() && !weapon.IsAiming && op.Nets == nets - 1 && op.NetActive, "Release did not throw exactly one net");
                Require(!weapon.BeginNetAim(), "Multiple active nets allowed");
                Require(weapon.FireTowards(open + Vector3.right * 20), "Harpoon cannot fire independently of deployed net");
                foreach (var shot in UnityEngine.Object.FindObjectsByType<BoatHarpoonProjectile>()) UnityEngine.Object.DestroyImmediate(shot.gameObject);

                Field(op, "netUntil", Time.time - 1); Update(op);
                op.StealCargo(op.Cargo); op.AddCargo(10); op.AddCargo(VoyageSeason.Spring, 3); Field(player, "health", 40f);
                player.transform.position = op.NearestPort;
                int load = op.Cargo;
                Require(op.TryDock() && op.Screen == VoyageScreen.Harbor && Time.timeScale == 0 && player.OperationStopped, "Harbor modal failed");
                Require(op.LastDelivery == 0 && op.Resources == 0 && op.Cargo == load && op.Nets == op.MaximumNets && player.Health == 65, "Dock should retain inventory until explicit settlement");
                Require(op.DeliverCatch() == 10 && op.Resources == 0 && op.Delivered == 10, "Goal delivery should not sell reserved fish");
                int income = 3 * op.UnitPrice(VoyageSeason.Spring);
                Require(op.SellCatch(VoyageSeason.Spring) == income && op.Resources == income && op.Cargo == 0 && op.SellCatch(VoyageSeason.Spring) == 0, "Explicit species sale or duplicate sale failed");
                elapsed = op.Elapsed; Update(op); Require(op.Elapsed == elapsed, "Harbor clock kept running");
                Require(!op.BuyRepair(), "Insufficient funds repair succeeded");
                player.AddSalvage(300);
                int before = op.Resources, cost = op.RepairCost;
                Require(op.BuyRepair() && op.Resources == before - cost && player.Health == player.MaximumHealth && !op.BuyRepair(), "Repair debit or full-health repeat failed");
                before = op.Resources; cost = gear.UpgradeCost(BoatGear.Engine);
                Require(gear.BuyUpgrade(BoatGear.Engine) && gear.Level(BoatGear.Engine) == 1 && gear.Equipped == BoatGear.Engine && gear.SpeedMultiplier > 1.15f && op.Resources == before - cost, "Gear upgrade transaction failed");
                before = op.Resources; cost = op.NetUpgradeCost;
                Require(op.BuyNetUpgrade() && op.Resources == before - cost && op.NetRange > 28 && op.NetRadius > 9 && op.Nets == 5, "Net upgrade transaction failed");
                Require(op.Depart() && Time.timeScale > 0, "Harbor departure did not resume time");
                before = op.Resources;
                Require(!op.TryDock() && op.Screen == VoyageScreen.Harbor && op.Resources == before && player.Health == 100, "Repeated same visit paid/serviced twice");
            }
            finally
            {
                weapon.CancelNetAim(); Array.Copy(savedLevels, levels, levels.Length);
                typeof(FishingOperation).GetProperty("NetUpgradeLevel").SetValue(op, savedNetLevel, null);
                Field(player, "<Salvage>k__BackingField", resources);
                player.transform.position = start; op.BeginOperation(0); gear.Equip(BoatGear.Engine);
                EditorApplication.isPaused = paused;
            }
            const string result = "PASS mission and harbor pause/input blocking, selected port departure\nPASS cursor-follow net small/medium/max size, preview, cancel/invalid release, single deployment, independent harpoon\nPASS dock settlement, supply, resources, one-time free repair, paid repair, gear/net upgrades, no duplicate same-visit income";
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/VoyageInterfaceValidation.txt", result); Debug.Log(result); return result;
        }
    }
}
