using System;
using System.Collections.Generic;
using LoveNPeace.Weather;
using UnityEngine;

namespace KoreanCoast
{
    // Shared by spawning and UI. Converts the actual compressed map using seven port control points.
    public sealed class FishWaterField
    {
        private readonly WeatherGridPlayback[] weather=new WeatherGridPlayback[4];
        private readonly bool[] attempted=new bool[4];
        private readonly double[] latitude,longitude;
        private static readonly string[] Ids={"KRINC","KRMOK","KRYOS","KRPUS","KRKPO","KRSHO","WPI_60350"};
        private static readonly Vector2[] Coordinates={new Vector2(37.45f,126.59f),new Vector2(34.78f,126.38f),new Vector2(34.74f,127.75f),new Vector2(35.10f,129.04f),new Vector2(36.04f,129.38f),new Vector2(38.20f,128.60f),new Vector2(33.52f,126.54f)};
        private static readonly float[,] Baselines={{11,21,16,6},{14,24,19,9},{15,24,20,12},{17,25,21,13},{16,24,20,12},{12,21,16,7},{19,26,23,16}};
        public FishWaterField(Transform map)
        {
            var points=new List<Vector3>();var geo=new List<Vector2>();
            foreach(var t in map.GetComponentsInChildren<Transform>(true))
                for(int i=0;i<Ids.Length;i++)if(t.name==Ids[i]&&t.parent!=null&&t.parent.name.StartsWith("Port ")){points.Add(t.position);geo.Add(Coordinates[i]);}
            if(points.Count<3)throw new InvalidOperationException("Fish water field needs at least three geographic port anchors.");
            latitude=Fit(points,geo,true);longitude=Fit(points,geo,false);
        }
        private static double[] Fit(List<Vector3> points,List<Vector2> geo,bool north)
        {
            var a=new double[3,4];
            for(int n=0;n<points.Count;n++)
            {double[] p={points[n].x,points[n].z,1};for(int i=0;i<3;i++){for(int j=0;j<3;j++)a[i,j]+=p[i]*p[j];a[i,3]+=p[i]*(north?geo[n].x:geo[n].y);}}
            for(int i=0;i<3;i++)
            {
                int pivot=i;for(int j=i+1;j<3;j++)if(Math.Abs(a[j,i])>Math.Abs(a[pivot,i]))pivot=j;
                if(Math.Abs(a[pivot,i])<1e-9)throw new InvalidOperationException("Degenerate geographic anchors.");
                for(int k=i;k<4;k++){double swap=a[i,k];a[i,k]=a[pivot,k];a[pivot,k]=swap;}
                double divisor=a[i,i];for(int k=i;k<4;k++)a[i,k]/=divisor;
                for(int j=0;j<3;j++)if(j!=i){double factor=a[j,i];for(int k=i;k<4;k++)a[j,k]-=factor*a[i,k];}
            }
            return new[]{a[0,3],a[1,3],a[2,3]};
        }
        public Vector2 Geographic(Vector3 point) => new Vector2((float)(latitude[0]*point.x+latitude[1]*point.z+latitude[2]),(float)(longitude[0]*point.x+longitude[1]*point.z+longitude[2]));
        public float Temperature(Vector3 point,VoyageSeason season,float absoluteHour,out bool observed)
            => TemperatureAtGeo(Geographic(point),season,absoluteHour,out observed);

        public float TemperatureAtGeo(Vector2 geo,VoyageSeason season,float absoluteHour,out bool observed)
        {
            if(TryWeatherAtGeo(geo,season,absoluteHour,out var sample)&&!float.IsNaN(sample.WaterTemperature)&&sample.WaterTemperature>=-3&&sample.WaterTemperature<=40)
            {observed=true;return sample.WaterTemperature;}
            observed=false;return FallbackTemperature(geo,season);
        }

        public bool TryWeather(Vector3 point,VoyageSeason season,float absoluteHour,out WeatherGridSample sample)
            => TryWeatherAtGeo(Geographic(point),season,absoluteHour,out sample);

        private bool TryWeatherAtGeo(Vector2 geo,VoyageSeason season,float absoluteHour,out WeatherGridSample sample)
        {
            int index=(int)season;
            if(!attempted[index])
            {
                attempted[index]=true;
                // A separate playback preserves the existing wind/wave component and uses the operation's season/clock.
                WeatherGridDatabase.Instance.TryCreatePlayback(35,130,2025,new[]{4,7,10,1}[index],out weather[index]);
            }
            var playback=weather[index];
            if(playback!=null)
            {
                float time=Mathf.Clamp(absoluteHour,0,StageWeatherStream.HourCount-1);int hour=Mathf.FloorToInt(time);
                return playback.TrySample(geo.x,geo.y,hour,time-hour,out sample);
            }
            sample=default;return false;
        }
        public static float FallbackTemperature(Vector2 geo,VoyageSeason season)
        {
            float value=0,total=0;
            for(int i=0;i<Coordinates.Length;i++){float d=(Coordinates[i]-geo).sqrMagnitude;if(d<.000001f)return Baselines[i,(int)season];float weight=1/Mathf.Max(.0001f,d*d);value+=Baselines[i,(int)season]*weight;total+=weight;}
            return value/total;
        }
    }
}
