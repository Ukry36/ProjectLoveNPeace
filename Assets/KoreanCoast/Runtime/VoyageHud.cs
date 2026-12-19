using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KoreanCoast
{
    public sealed partial class VoyageInterface
    {
        IllegalFishingBoatSpawner fleet;
        CanvasGroup danger;
        RectTransform card;
        float hullFill, enemyFill;
        IllegalFishingBoat taggedEnemy;
        int recommended, day, netCount, maxNets;
        readonly List<Text> worldLabels = new();
        bool deadlineShown, miniReady;
        Text encounterStatus;

        static float Scale => Screen.height / 1080f;
        public static bool BlocksPointer(Vector2 point)
        {
            var p=point/Scale;
            float w=Screen.width/Scale;
            return new Rect(40,932,400,108).Contains(p) || new Rect(w-320,654,280,386).Contains(p) ||
                new Rect(w/2-150,40,300,92).Contains(p);
        }
        void SetupHud()
        {
            fleet=GetComponent<IllegalFishingBoatSpawner>();
            danger=R(hud,"DangerEdge").gameObject.AddComponent<CanvasGroup>();
            card=Copy(R(views[Page.Intro],"TutorialCard"),hud,"Tutorial");
            card.anchoredPosition=new Vector2(0,-344);
            card.gameObject.SetActive(false);
            var net=R(hud,"NetReticle/Net");
            net.anchorMin=Vector2.zero; net.anchorMax=Vector2.one;
            net.offsetMin=net.offsetMax=Vector2.zero;
            var seventh=Copy(R(hud,"ShipStatus/Net6"),R(hud,"ShipStatus"),"Net7");
            seventh.gameObject.SetActive(false);
            encounterStatus=Copy(R(hud,"Prompt/Label"),hud,"EncounterStatus").GetComponent<Text>();
            encounterStatus.rectTransform.anchorMin=encounterStatus.rectTransform.anchorMax=new Vector2(.5f,1);
            encounterStatus.rectTransform.anchoredPosition=new Vector2(0,-154);
            encounterStatus.rectTransform.sizeDelta=new Vector2(760,30);
            encounterStatus.alignment=TextAnchor.MiddleCenter;
            encounterStatus.fontSize=20;
            encounterStatus.raycastTarget=false;
            encounterStatus.gameObject.AddComponent<Shadow>().effectColor=Ink;
        }
        void ClearHud()
        {
            day=netCount=maxNets=-1;
            hullFill=1;
            recommended=RecommendedPort();
            showRange=alwaysRange;
            deadlineShown=false;
            foreach (string path in new[]{"Toast","Goal"}) R(hud,path).GetComponent<LovePeaceFadeNotice>().Hide();
        }
        void Catch(FishKind kind,int count)
        {
            if (page!=Page.Hud || count<=0) return;
            var fish=FishFor(kind);
            string key=Pref+fish.sticker;
            int before=PlayerPrefs.GetInt(key);
            if (before==0) PlayerPrefs.SetString(key+".sea",PortFor(op.NearestPortIndex)?.sea ?? op.NearestPortName);
            PlayerPrefs.SetInt(key,before+count);
            PlayerPrefs.Save();
            if (kind!=(FishKind)op.Season)
            {
                Toast("CATCH_TARGET",lines["CATCH_TARGET"].text.Replace("{어종명}",fish.name).Replace("{수량}",count.ToString()));
                return;
            }
            var goal=R(hud,"Goal");
            Pic(goal,"Picture",fish.sticker);
            Fit(Label(goal,"FishName",fish.name));
            Label(goal,"Caught","+"+count);
            Label(goal,"Progress",(op.Delivered+op.CargoOf(op.Season))+" / "+op.Target);
            goal.GetComponent<LovePeaceFadeNotice>().Show();
        }
        void Toast(string key,string message=null)
        {
            var line=lines[key];
            var toast=R(hud,"Toast");
            Pic(toast,"Icon",line.icon);
            var t=Label(toast,"Label",message ?? line.text);
            float width=Mathf.Clamp(t.preferredWidth+100,300,540);
            float height=t.preferredWidth>440?98:68;
            toast.sizeDelta=new Vector2(width,height);
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            t.rectTransform.sizeDelta=new Vector2(width-96,height-10);
            t.rectTransform.anchoredPosition=new Vector2(width/2+28,-height/2);
            R(toast,"Icon").anchoredPosition=new Vector2(40,-height/2);
            toast.GetComponent<LovePeaceFadeNotice>().Show();
        }
        void Notice(string message)
        {
            if (page!=Page.Hud || op.MenuOpen || op.Finished) return;
            if (message.Contains("조우") || message.Contains("발견") || message.Contains("그물을 찢") || message.Contains("퇴치"))
            { Toast("RETURN_READY",message); return; }
            if (message.Contains("약탈")) Toast("CARGO_STOLEN");
            else if (message.Contains("나포") && message.Contains("+")) Toast("ENEMY_CAPTURED",lines["ENEMY_CAPTURED"].text.Replace("{보상량}","5"));
            else if (message.StartsWith("어망 회수"))
            {
                if (message.Contains(" 0마리")) Toast("NET_EMPTY");
                else if (op.Cargo==op.Capacity) Toast("HOLD_FULL");
            }
            else if (message.StartsWith("항구 표식")) Toast("RETURN_READY",message);
        }
        void UpdateHud()
        {
            if (op.Specials!=null) encounterStatus.text=op.Specials.WeatherLabel+" · 다음 예보 "+op.Specials.ForecastLabel+" · 특별종 발견 "+op.Specials.DiscoveryCount+"/4";
            var time=R(hud,"TimeBar");
            float hour=op.HourOfDay;
            Label(time,"Clock",op.ClockLabel);
            Pic(time,"TimeIcon",hour>=5 && hour<7?"icon_time_dawn":hour>=17 && hour<19?"icon_time_dusk":op.IsNight?"icon_time_night":"icon_time_day");
            if (day!=op.Day)
            {
                day=op.Day; Label(time,"Day",day+"일차");
                for (int i=1;i<=7;i++) Pic(time,"Day"+i,i<day?"gauge_fill_orange":i==day?"gauge_fill_yellow":"gauge_track");
            }
            if (!deadlineShown && op.Remaining<=60)
            {
                deadlineShown=true;
                Toast("DEADLINE_NEAR",lines["DEADLINE_NEAR"].text.Replace("{남은시간}",Mathf.CeilToInt(op.Remaining)+"초"));
            }
            var ship=R(hud,"ShipStatus");
            Label(ship,"Hull",Mathf.CeilToInt(boat.Health));
            bool critical=boat.Health<=30;
            float hp=boat.Health/boat.MaximumHealth;
            hullFill=Mathf.MoveTowards(hullFill,hp,4*Time.deltaTime);
            Gauge(ship,"HullGauge/Fill",hullFill);
            Pic(ship,"HullGauge/Fill",critical?"gauge_fill_red":hp>.5f?"gauge_fill_green":"gauge_fill_yellow");
            danger.gameObject.SetActive(critical);
            danger.alpha=shake ? .7f+.3f*Mathf.Cos(Time.time*Mathf.PI*2/.8f) : 1;
            if (netCount!=op.Nets || maxNets!=op.MaximumNets)
            {
                if (netCount>0 && op.Nets==0) Toast("NET_DEPLETED");
                netCount=op.Nets; maxNets=op.MaximumNets;
                Label(ship,"NetCount",op.Nets).color=op.Nets==0?Yellow:White;
                float spacing=Mathf.Min(34,204f/maxNets);
                for (int i=1;i<=7;i++)
                {
                    var slot=R(ship,"Net"+i);
                    slot.gameObject.SetActive(i<=maxNets);
                    slot.sizeDelta=Vector2.one*spacing;
                    slot.anchoredPosition=new Vector2(116+(i-.5f)*spacing,-74);
                    Pic(ship,slot.name,i<=netCount?"gear_net_count":"icon_net_empty");
                    slot.GetComponent<Image>().color=i<=netCount?Color.white:new Color(1,1,1,.36f);
                }
            }
            var mini=R(hud,"MiniMapGroup");
            var pos=boat.transform.position;
            if (mapHour!=CurrentMapHour || !miniReady)
            {
                Heatmap(mini);
                miniReady=true;
            }
            Mark(mini,"Player",pos,true);
            Label(mini,"TempBar/WaterTemp",Water(pos));
            var port=PortFor(recommended);
            Visible(mini,"Port",port!=null);
            if (port!=null)
            {
                Pic(mini,"Port",port.marker);
                Mark(mini,"Port",op.PortPosition(recommended));
            }
            Arrow("PortArrow",op.PortPosition(recommended),false);
            Visible(hud,"Prompt",op.CanDock);
            if (op.CanDock) Label(hud,"Prompt/Label",op.NearestPortName+"에 입항");
            Combat();
            Tutorial();
            WorldLabels();
        }
        void Tutorial()
        {
            if (tutorial && tutorialStep==0 && op.Elapsed>18) tutorialStep=1;
            if (op.Elapsed>45) tutorial=false;
            card.gameObject.SetActive(tutorial);
            if (!tutorial) return;

            if (weapon.IsAiming) tutorialStep=2;
            if (op.Cargo>0 || op.Nets<op.MaximumNets) tutorialStep=3;
            Label(card,"StepCount","지금 할 일 "+(tutorialStep+1)+" / 4");
            if (tutorialStep==0) return;
            Visible(card,"Key2",false); Visible(card,"Hint2",false);
            Label(card,"StepTitle",tutorialStep==1?"어군에 어망 조준하기":tutorialStep==2?"키를 놓아 어망 던지기":"항구에 돌아가 정산하기");
            R(card,"Key1").sizeDelta=new Vector2(90,34);
            R(card,"Key1").anchoredPosition=new Vector2(69,-127);
            R(card,"Key1/Label").anchoredPosition=new Vector2(45,-14);
            Label(card,"Key1/Label",tutorialStep==3?"E":"Space");
            R(card,"Hint1").anchoredPosition=new Vector2(206,-128);
            Label(card,"Hint1",tutorialStep==1?"길게 누르기":tutorialStep==2?"놓기":"입항");
        }
        static void Rotate(Transform t,Vector2 d) => t.localEulerAngles=new Vector3(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg-90);
        static bool OnScreen(Vector3 p) => p.z>0 && p.x>0 && p.y>0 && p.x<Screen.width && p.y<Screen.height;
        void Arrow(string path,Vector3 point,bool enemy)
        {
            var arrow=R(hud,path);
            var screen=cam.WorldToScreenPoint(point);
            arrow.gameObject.SetActive(!OnScreen(screen));
            if (OnScreen(screen)) return;
            var half=new Vector2(Screen.width,Screen.height)*.5f/Scale;
            var dir=((Vector2)screen/Scale-half).normalized*(screen.z<0?-1:1);
            Rotate(arrow,dir);
            arrow.anchorMin=arrow.anchorMax=Vector2.one*.5f;
            float distance=Mathf.Min((half.x-100)/Mathf.Max(.001f,Mathf.Abs(dir.x)),(half.y-100)/Mathf.Max(.001f,Mathf.Abs(dir.y)));
            var offset=dir*(enemy?distance+(shake?8*Mathf.Sin(Time.time*2*Mathf.PI/.6f):0):distance*.68f);
            if (offset.x>half.x-330 && offset.y< -100) offset.x=half.x-380;
            if (offset.x< -half.x+460 && offset.y< -345) offset.y=-345;
            if (Mathf.Abs(offset.x)<205 && offset.y>340) offset.y=340;
            arrow.anchoredPosition=offset;
        }
        IllegalFishingBoat Threat()
        {
            IllegalFishingBoat nearest=null;
            float best=float.PositiveInfinity;
            if (fleet) foreach (var b in fleet.Boats)
            {
                if (!b || b.IsDefeated || b.State==IllegalBoatState.Flee || b.State==IllegalBoatState.Patrol) continue;
                float d=(b.transform.position-boat.transform.position).sqrMagnitude;
                if (d<best) { nearest=b; best=d; }
            }
            return nearest;
        }
        void Combat()
        {
            var enemy=Threat();
            bool visible=enemy && OnScreen(cam.WorldToScreenPoint(enemy.transform.position));
            Visible(hud,"EnemyTag",visible);
            if (visible && taggedEnemy!=enemy) enemyFill=enemy.HealthRatio;
            taggedEnemy=visible?enemy:null;
            op.Sound?.EnemyArrow(visible ? null : enemy);
            if (enemy) Arrow("EnemyArrow",enemy.transform.position,true);
            else Visible(hud,"EnemyArrow",false);
            if (visible)
            {
                var tag=R(hud,"EnemyTag");
                Vector2 position=cam.WorldToScreenPoint(enemy.transform.position);
                position.x=Mathf.Clamp(position.x,140*Scale,Screen.width-140*Scale);
                position.y=Mathf.Clamp(position.y-90*Scale,45*Scale,Screen.height-45*Scale);
                tag.position=position;
                Label(tag,"EnemyName",enemy.DisplayName);
                enemyFill=Mathf.MoveTowards(enemyFill,enemy.HealthRatio,Time.deltaTime*4);
                Gauge(tag,"EnemyHp/Fill",enemyFill);
            }
            var mouse=Mouse.current;
            bool blocked=(op.Nets==0 || op.NetActive) && (Keyboard.current?.spaceKey.isPressed==true || mouse?.leftButton.isPressed==true);
            bool net=weapon.IsAiming || blocked;
            Visible(hud,"NetReticle",net);
            Visible(hud,"HarpoonReticle",!net && mouse?.rightButton.isPressed==true);
            if (mouse!=null) R(hud,"HarpoonReticle").position=mouse.position.ReadValue();
            if (!net) return;
            var rect=R(hud,"NetReticle");
            Vector3 center=weapon.AimPosition;
            var right=cam.transform.right*weapon.PreviewRadius;
            var forward=Vector3.Cross(right,Vector3.up);
            var a=cam.WorldToScreenPoint(center+forward);
            var b=cam.WorldToScreenPoint(center-forward);
            rect.position=(a+b)*.5f;
            rect.sizeDelta=new Vector2(Mathf.Abs(cam.WorldToScreenPoint(center+right).x-cam.WorldToScreenPoint(center-right).x),Mathf.Abs(a.y-b.y))/Scale;
            Pic(rect,"Net",weapon.AimIsValid && !blocked?"reticle_net_ok":"reticle_net_blocked");
        }
        void WorldLabels()
        {
            int used=0;
            foreach (var school in op.Schools)
            {
                if (!school || school.Count<=0) continue;
                WorldLabel(school.transform.position,FleetRules.FishName(school.Species)+" "+school.Count,ref used);
            }
            var special=op.Specials!=null?op.Specials.Active:null;
            if (special!=null) WorldLabel(special.transform.position,SpecialEncounterDirector.Name(special.Species)+
                (special.Hostile?" · "+special.Health.ToString("0"):" · 특별종"),ref used);
            for (int i=used;i<worldLabels.Count;i++) worldLabels[i].gameObject.SetActive(false);
        }
        void WorldLabel(Vector3 position,string caption,ref int used)
        {
                var p=cam.WorldToScreenPoint(position+Vector3.up*2);
                if (p.x<86*Scale || p.x>Screen.width-86*Scale || p.y<18*Scale || p.y>Screen.height-18*Scale) return;
                if (!OnScreen(p) || BlocksPointer(new Vector2(p.x,Screen.height-p.y))) return;
                if (used==worldLabels.Count)
                {
                    var label=Copy(R(hud,"Prompt/Label"),hud,"School").GetComponent<Text>();
                    label.alignment=TextAnchor.MiddleCenter;
                    label.gameObject.AddComponent<Shadow>().effectColor=Ink;
                    label.transform.SetAsFirstSibling();
                    worldLabels.Add(label);
                }
                var text=worldLabels[used++];
                text.gameObject.SetActive(true);
                text.transform.position=p;
                text.text=caption;
        }
    }
}
