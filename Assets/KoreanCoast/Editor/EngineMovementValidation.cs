using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KoreanCoast.Editor
{
    public static class EngineMovementValidation
    {
        [MenuItem("Tools/Love and Peace/Validate Engine Movement (Play Mode)")]
        public static string Run()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play mode first.");
            var node=new GameObject("Engine Validation Boat");
            try
            {
                var gear=node.AddComponent<BoatEquipment>();var player=node.AddComponent<KoreanCoastBoatPlayer>();
                gear.Equip(BoatGear.None);player.TickMovement(Vector2.up,1);Near(node.transform.position.magnitude,16,"Base speed");
                Reset(player);gear.Equip(BoatGear.Engine);player.TickMovement(Vector2.up,1);Near(node.transform.position.magnitude,18.4f,"Engine speed +15%");
                Reset(player);player.SetWind(Vector3.right*10);gear.Equip(BoatGear.None);player.TickMovement(Vector2.zero,1);Near(node.transform.position.x,10,"Base drift");
                Reset(player);gear.Equip(BoatGear.Engine);player.TickMovement(Vector2.zero,1);Near(node.transform.position.x,7.5f,"Engine drift -25%");
                var levels=(int[])typeof(BoatEquipment).GetField("upgradeLevels",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(gear);levels[(int)BoatGear.Engine]=2;
                Reset(player);player.TickMovement(Vector2.zero,1);Near(node.transform.position.x,5.5f,"Upgraded drift");
                Reset(player);player.SetWind(Vector3.zero);player.TickMovement(Vector2.up,1);Near(node.transform.position.magnitude,21.6f,"Upgraded speed");
                Reset(player);player.SetOperationStopped(true);player.TickMovement(Vector2.up,1);Near(node.transform.position.magnitude,0,"Stopped input");
                const string result="PASS actual movement: 16 -> 18.4 engine speed, 10 -> 7.5 drift, Lv2 21.6 speed/5.5 drift, stop freeze";
                Directory.CreateDirectory("Logs");File.WriteAllText("Logs/EngineMovementValidation.txt",result);Debug.Log(result);return result;
            }
            finally{UnityEngine.Object.DestroyImmediate(node);}
        }
        private static void Reset(KoreanCoastBoatPlayer player){player.SetOperationStopped(true);player.SetOperationStopped(false);player.transform.position=Vector3.zero;}
        private static void Near(float actual,float expected,string label){if(Mathf.Abs(actual-expected)>.001f)throw new InvalidOperationException(label+": "+actual+" != "+expected);}
    }
}
