using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LoveNPeace.Weather;

namespace KoreanCoast
{
    public sealed partial class VoyageInterface
    {
        const int W = 160, H = 154;
        readonly Color32[] sea = new Color32[W*H], hatch = new Color32[W*H];
        readonly bool[] suitable = new bool[W*H];
        Sprite temperature, range;
        int mapHour = -1;
        int CurrentMapHour => 1000*(int)op.Season + Mathf.FloorToInt(op.AbsoluteHour);
        StageWeatherPlayer weather;
        bool showRange;
        int selectedMapPort;
        static Vector2 Geo(Vector2 uv) => new(32.6f + uv.y * 6.4f, 124 + uv.x * 8.2f);
        static Vector2 UV(Vector2 geo) => new(Mathf.InverseLerp(124,132.2f,geo.y), Mathf.InverseLerp(32.6f,39,geo.x));
        string Water(Vector3 position) => op.TemperatureAt(position, out _).ToString("0.0") + "°C";

        static void Paint(ref Sprite sprite, Color32[] pixels)
        {
            if (!sprite)
            {
                var texture = new Texture2D(W,H,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
                sprite = Sprite.Create(texture,new Rect(0,0,W,H),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            sprite.texture.SetPixels32(pixels);
            sprite.texture.Apply(false);
        }
        void DisposeMaps()
        {
            foreach (var sprite in new[]{temperature,range})
                if (sprite) { Destroy(sprite.texture); Destroy(sprite); }
        }
        void Heatmap(Transform map)
        {
            int hour = CurrentMapHour;
            if (mapHour != hour)
            {
                mapHour = hour;
                var fish = FishSpawnRules.All[(int)op.Season];
                for (int i=0; i<sea.Length; i++)
                {
                    float c = op.MapTemperature(Geo(new Vector2((i%W+.5f)/W,(i/W+.5f)/H)));
                    sea[i] = assets.ramp[Mathf.RoundToInt(Mathf.InverseLerp(2,30,c)*255)];
                    suitable[i] = c >= fish.Minimum && c <= fish.Maximum;
                }
                for (int i=0; i<hatch.Length; i++)
                {
                    bool edge = (i%W>0 && !suitable[i-1]) || (i%W<W-1 && !suitable[i+1]) ||
                                (i>=W && !suitable[i-W]) || (i<hatch.Length-W && !suitable[i+W]);
                    hatch[i] = new Color32(255,255,255,(byte)(!suitable[i]?0:edge?225:(i%W-i/W)%3==0?85:0));
                }
                Paint(ref temperature,sea);
                Paint(ref range,hatch);
            }
            map.Find("Temperature").GetComponent<Image>().sprite = temperature;
            if (map.Find("TargetRange")) map.Find("TargetRange").GetComponent<Image>().sprite = range;
        }

        void Mark(Transform map, string path, Vector3 point, bool player = false)
        {
            var mark = R(map,path);
            var land = R(map,"Land");
            mark.anchorMin = mark.anchorMax = land.anchorMin;
            mark.anchoredPosition = land.anchoredPosition + Vector2.Scale(UV(op.Geographic(point)) - Vector2.one*.5f,land.rect.size);
            if (player)
            {
                var d = op.Geographic(point + boat.Heading*10) - op.Geographic(point);
                Rotate(mark,new Vector2(d.y,d.x));
            }
        }
        int PortIndex(Port p)
        {
            for (int i=0;i<op.PortCount;i++) if (op.PortName(i)==p.name) return i;
            return -1;
        }
        Port PortFor(int index) => Array.Find(data.ports,p=>p.name==op.PortName(index));
        int RecommendedPort()
        {
            var stats = FishSpawnRules.All[(int)op.Season];
            float mid = (stats.Minimum + stats.Maximum)/2;
            return Enumerable.Range(0,op.PortCount).Where(i=>PortFor(i)!=null)
                .OrderBy(i=>Mathf.Abs(op.TemperatureAt(op.PortPosition(i),out _)-mid)).FirstOrDefault();
        }

        void Ports(bool departure)
        {
            var panel = departure ? root : R(root,"MapPanel");
            var map = R(panel,"Map");
            var info = R(panel,"PortInfo");
            int selected = departure ? op.SelectedPort : selectedMapPort;
            var port = PortFor(selected);
            Label(info,"PortName",op.PortName(selected));
            Label(info,"Sea",port?.sea ?? "");
            Visible(info,"Marker",port!=null);
            if (port!=null) Pic(info,"Marker",port.marker);
            foreach (var p in data.ports)
            {
                int index = PortIndex(p);
                string label = "Label_"+p.key, marker = "Port_"+p.key;
                Visible(map,label,index>=0);
                Visible(map,marker,index>=0);
                if (index<0) continue;
                bool active = index==selected;
                // Keep the ship readable when it sits directly over the berth.
                if (!departure && op.CanDock && index==op.NearestPortIndex)
                    Visible(map,marker,false);
                var mark = R(map,marker);
                var oldPosition = mark.anchoredPosition;
                Mark(map,marker,op.PortPosition(index));
                R(map,label).anchoredPosition += mark.anchoredPosition-oldPosition;
                Pic(map,label,active?"chip_orange":"port_label");
                var text = R(map,label+"/Text");
                text.GetComponent<Text>().color = active?White:Ink;
                text.anchoredPosition = new Vector2(R(map,label).sizeDelta.x/2,text.anchoredPosition.y);
                void Select()
                {
                    if (departure) op.SelectPort(index);
                    else selectedMapPort=index;
                    Ports(departure);
                }
                Click(map,label,Select);
                Click(map,marker,Select);
            }
            var position=op.PortPosition(selected);
            if (departure)
            {
                int rec = RecommendedPort();
                Visible(info,"Recommend",rec==selected);
                var preferred=PortFor(rec);
                Visible(map,"Recommended",preferred!=null);
                if (preferred!=null)
                    R(map,"Recommended").anchoredPosition = R(map,"Port_"+preferred.key).anchoredPosition + Vector2.left*38;
                Forecast(info,position);
            }
            else
            {
                int seconds = Mathf.CeilToInt(Vector3.Distance(position,boat.transform.position)/boat.CruisingSpeed);
                Label(info,"Distance",op.CanDock && selected==op.NearestPortIndex?"입항 가능":"직선 약 "+seconds+"초");
                Label(info,"NowWeather",voyage.IsRaining?"지금 비":"지금 맑음");
                WeatherIcon(info,"NowIcon");
                Visible(info,"NextIcon",false);
                Visible(info,"NextWeather",false);
                Conditions(info,position,false);
            }
        }
        void WeatherIcon(Transform row,string path)
        {
            Pic(row,path,voyage.IsRaining?"icon_weather_rain":"icon_weather_sunny");
            row.Find(path).GetComponent<Image>().color = voyage.IsRaining?White:Yellow;
        }
        void Forecast(Transform panel,Vector3 position)
        {
            var now=R(panel,"Forecast1");
            WeatherIcon(now,"Icon");
            Label(now,"Weather",voyage.IsRaining?"비":"맑음");
            // The stage has current observations, but no predicted weather states.
            Visible(panel,"Forecast2",false);
            Visible(panel,"Forecast3",false);
            if (panel.name=="InfoPanel")
            {
                foreach (var t in panel.GetComponentsInChildren<Text>())
                    if (t.text=="날씨 예보") t.text="현재 날씨";
                return;
            }
            if (panel.name=="PortInfo")
            {
                var water = R(panel,"Forecast2");
                water.gameObject.SetActive(true);
                Label(water,"Time","수온");
                Label(water,"Weather",Water(position));
                Pic(water,"Icon","icon_temperature");
                var wind = R(panel,"Forecast3");
                if (TryWeather(position,out var sample))
                {
                    wind.gameObject.SetActive(true);
                    Label(wind,"Time","바람");
                    Label(wind,"Weather",sample.WindSpeed.ToString("0.0")+"m/s");
                    Pic(wind,"Icon","icon_wind");
                }
            }
        }
        bool TryWeather(Vector3 position,out WeatherGridSample sample)
        {
            sample=default;
            if (!weather) weather = FindAnyObjectByType<StageWeatherPlayer>();
            return weather && weather.TrySampleWorld(new Vector2(position.x,position.z),out sample);
        }
        void Conditions(Transform panel, Vector3 position, bool info)
        {
            bool valid=TryWeather(position,out var sample);
            string suffix=info?"/Value":"";
            Label(panel,"Wind"+suffix,valid?sample.WindSpeed.ToString("0.0")+"m/s":"");
            Label(panel,"Wave"+suffix,valid?sample.SignificantWaveHeight.ToString("0.0")+"m":"");
            if (info)
            {
                Visible(panel,"Visibility",false);
                Visible(panel,"Wind",valid);
                Visible(panel,"Wave",valid);
            }
            else
            {
                Label(panel,"Visibility",Water(position));
                foreach (var t in panel.GetComponentsInChildren<Text>(true))
                    if (t.text=="시정") t.text="수온";
            }
        }
        void OpenMap()
        {
            var panel=R(root,"MapPanel");
            var map=R(panel,"Map");
            Heatmap(map);
            Mark(map,"Player",boat.transform.position,true);
            Visible(map,"Storm",false);
            Visible(map,"Fog",false);
            Visible(map,"CursorTemp",false);
            var enemy = Threat();
            Visible(map,"Enemy",enemy);
            if (enemy) Mark(map,"Enemy",enemy.transform.position);
            selectedMapPort=op.NearestPortIndex;
            Ports(false);
            Progress(R(panel,"Target"));
            ShowRange();
            Click(panel,"Target/RangeHelp",ToggleRange);
            Click(panel,"Close",()=>Show(Page.Hud));
        }
        void ToggleRange() { showRange=!showRange; ShowRange(); }
        void ShowRange()
        {
            Visible(root,"MapPanel/Map/TargetRange",showRange);
            Pic(root,"MapPanel/Target/RangeHelp/RangeToggle",showRange?"checkbox_on":"checkbox_off");
        }
        void CursorTemperature()
        {
            var map=R(root,"MapPanel/Map");
            if (Mouse.current==null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(map,Mouse.current.position.ReadValue(),null,out var pos);
            var uv=Rect.PointToNormalized(map.rect,pos);
            int i=Mathf.Clamp((int)(uv.y*H),0,H-1)*W + Mathf.Clamp((int)(uv.x*W),0,W-1);
            bool water=map.rect.Contains(pos) && assets.land[i]<128;
            Visible(map,"CursorTemp",water);
            if (!water) return;
            Label(map,"CursorTemp/Value",op.MapTemperature(Geo(uv)).ToString("0.0")+"°C");
            R(map,"CursorTemp").anchoredPosition = new Vector2(Mathf.Clamp(pos.x+map.rect.width/2+74,60,map.rect.width-60),
                Mathf.Clamp(pos.y-map.rect.height/2-30,-map.rect.height+24,-24));
        }
    }
}
