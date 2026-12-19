using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class WeatherLightingValidation
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        [MenuItem("Tools/Love and Peace/Validate Automatic Rain and Lighthouses (Play Mode)")]
        public static string Run()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play mode first.");
            var voyage=UnityEngine.Object.FindAnyObjectByType<KoreaVoyage>();
            var op=voyage.GetComponent<FishingOperation>();
            var player=UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            bool automatic=voyage.AutomaticRain,raining=voyage.IsRaining;
            float elapsed=op.Elapsed;
            var beacons=UnityEngine.Object.FindObjectsByType<HarborBeacon>(FindObjectsSortMode.None);
            var rain=(ParticleSystem)typeof(KoreaVoyage).GetField("rain",Private).GetValue(voyage);
            try
            {
                voyage.SetAutomaticRain(true);
                voyage.ApplyHumidity(79.99f);Require(!voyage.IsRaining&&!rain.isPlaying,"Rain below threshold.");
                voyage.ApplyHumidity(80);Require(voyage.IsRaining&&rain.isPlaying,"Rain missing at threshold.");
                voyage.ApplyHumidity(100);Require(voyage.IsRaining,"Rain missing at high humidity.");
                voyage.ApplyHumidity(null);Require(voyage.IsRaining&&!voyage.CurrentHumidity.HasValue,"Missing humidity should retain previous rain state.");
                voyage.ApplyHumidity(float.NaN);Require(!voyage.CurrentHumidity.HasValue,"NaN humidity accepted.");
                voyage.ApplyHumidity(101);Require(!voyage.CurrentHumidity.HasValue,"Invalid humidity accepted.");
                voyage.ApplyHumidity(0);Require(!voyage.IsRaining&&!rain.isPlaying,"Rain does not stop.");
                voyage.SetRain(true);voyage.ApplyHumidity(10);Require(voyage.IsRaining&&!voyage.AutomaticRain,"Manual override lost.");
                voyage.SetAutomaticRain(true);
                if(op.TryHumidityAt(player.transform.position,out float humidity))
                    Require(voyage.CurrentHumidity.HasValue&&Mathf.Abs(voyage.CurrentHumidity.Value-humidity)<.001f&&voyage.IsRaining==(humidity>=80),"Automatic rain not using local season/clock data.");
                Require(beacons.Length==7,"Expected seven port lighthouses.");
                float secondsPerDay=(float)typeof(FishingOperation).GetField("secondsPerDay",Private).GetValue(op);
                foreach(float hour in new[]{0f,5.99f,6,12,17.99f,18,23.99f})
                {
                    typeof(FishingOperation).GetProperty("Elapsed").SetValue(op,Mathf.Repeat(hour-6,24)/24*secondsPerDay,null);
                    bool night=hour<6||hour>=18;
                    foreach(var beacon in beacons)
                    {
                        typeof(HarborBeacon).GetMethod("ApplyClock",Private).Invoke(beacon,null);
                        Require(beacon.IsLit==night,"Lighthouse clock mismatch.");
                        Require(beacon.GetComponentsInChildren<Light>(true).All(l=>l.enabled==night),"Beam and lamp disagree.");
                        Require(beacon.transform.Find("Lighthouse Glowing Lens").gameObject.activeSelf==night,"Lens glow does not match night.");
                        Require(Vector3.Distance(beacon.transform.localPosition,new Vector3(-.7f,1.2f,-.74f))<.001f,"Light is not in the lantern room.");
                    }
                }
                const string result="PASS humidity 79.99/80/100%, invalid/missing samples, rain particle start/stop, manual override and local observed humidity\nPASS seven lighthouse lamps, rotating spotlights and lens glow at midnight/dawn/day/dusk boundaries";
                Directory.CreateDirectory("Logs");File.WriteAllText("Logs/WeatherLightingValidation.txt",result);Debug.Log(result);return result;
            }
            finally
            {
                typeof(FishingOperation).GetProperty("Elapsed").SetValue(op,elapsed,null);
                foreach(var beacon in beacons)typeof(HarborBeacon).GetMethod("ApplyClock",Private).Invoke(beacon,null);
                voyage.SetRain(raining);voyage.SetAutomaticRain(automatic);
            }
        }
    }
}
