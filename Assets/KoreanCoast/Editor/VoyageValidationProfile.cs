using System;
using System.Reflection;
using UnityEngine;

namespace KoreanCoast.Editor
{
    // The editor's play-mode checks buy equipment and settle missions. Keep their writes off the player's profile.
    internal sealed class VoyageValidationProfile : IDisposable
    {
        private readonly FishingOperation op;
        private readonly KoreanCoastBoatPlayer boat;
        private readonly BoatEquipment gear;
        private readonly VoyageProgress original, loadout = new VoyageProgress();
        private readonly string key = "KoreanCoast.Validation." + Guid.NewGuid().ToString("N");
        private readonly int wallet, net;
        private readonly PropertyInfo profile = typeof(FishingOperation).GetProperty(nameof(FishingOperation.Progress));
        private readonly PropertyInfo netLevel = typeof(FishingOperation).GetProperty(nameof(FishingOperation.NetUpgradeLevel));

        internal VoyageValidationProfile(FishingOperation op, KoreanCoastBoatPlayer boat)
        {
            this.op = op; this.boat = boat; original = op.Progress; gear = boat.GetComponent<BoatEquipment>();
            wallet = boat.Salvage; net = op.NetUpgradeLevel; loadout.hullTier = gear.Slots; gear.Export(loadout);
            var isolated = VoyageProgress.Load(key);
            profile.SetValue(op, isolated);
            boat.TrySpendSalvage(wallet); boat.SetHullTier(1); gear.Restore(isolated); netLevel.SetValue(op, 0);
        }
        public void Dispose()
        {
            profile.SetValue(op, original);
            boat.TrySpendSalvage(boat.Salvage); boat.AddSalvage(wallet); boat.SetHullTier(original.hullTier);
            gear.Restore(loadout); netLevel.SetValue(op, net);
            op.BeginOperation(0);
            PlayerPrefs.DeleteKey(key); PlayerPrefs.Save();
        }
    }
}
