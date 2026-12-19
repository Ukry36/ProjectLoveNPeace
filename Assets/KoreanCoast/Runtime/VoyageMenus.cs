using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KoreanCoast
{
    public sealed partial class VoyageInterface
    {
        Page upgradeReturn;
        string Temp(Fish f)
        {
            var s=Array.Find(FishSpawnRules.All,x=>x.Name==f.name);
            return $"{s.Minimum}~{s.Maximum}°C";
        }
        string Hours(Fish f)
        {
            var s=Array.Find(FishSpawnRules.All,x=>x.Name==f.name);
            return s.End-s.Start==24?f.time:$"{f.time} {s.Start:00}~{s.End:00}시";
        }
        void Progress(Transform panel)
        {
            Label(panel,"FishName",target.name);
            Pic(panel,"FishSlot/Picture",target.sticker);
            Label(panel,"Temp","적정 수온 "+Temp(target));
            Label(panel,"Hours","활동 시간 "+Hours(target));
            Label(panel,"Delivered",op.Delivered+" / "+op.Target);
            Gauge(panel,"Delivery/Fill",(float)(op.Delivered+op.CargoOf(op.Season))/op.Target);
            Gauge(panel,"Delivery/Fill1",(float)op.Delivered/op.Target);
        }
        void Departure()
        {
            Label(root,"Header/Title",Seasons[(int)op.Season]+" 작전");
            Pic(root,"Header/SeasonIcon","icon_season_"+op.Season.ToString().ToLowerInvariant());
            Label(root,"Header/Resource",op.Resources);
            var contract=R(root,"Contract");
            Label(contract,"FishName",target.name);
            Pic(contract,"FishSlot/Picture",target.sticker);
            Label(contract,"Goal",op.Target+"마리 납품");
            Label(contract,"Temp",Temp(target));
            Label(contract,"Hours",Hours(target));
            Pic(contract,"icon_time_night",target.timeIcon);
            Label(contract,"Deadline","출항 후 7일");
            Label(contract,"Reward",op.ContractReward);
            Fit(Label(contract,"Hint/Text_Hint",new[]{"밤에 물이 알맞은 곳에서\n어군을 찾아보자.","낮에 따뜻한 바다로 가자.\n어창이 차면 귀항해!","해 질 무렵을 노리자.\n항구도 미리 봐 두고!","아침에 찬 바다를 찾아봐.\n귀항할 시간도 남겨 둬!"}[(int)op.Season]));
            Click(contract,"FishInfo",OpenCodex);
            Heatmap(R(root,"Map"));
            Ports(true);
            var ship=R(root,"Ship");
            Label(ship,"Hp","선체 "+Mathf.CeilToInt(boat.Health));
            Label(ship,"Hold","어창 "+op.Capacity);
            bool equipped=gear.Equipped!=BoatGear.None;
            Label(ship,"SlotCount","장비 슬롯 "+(equipped?1:0)+" / 1");
            var mapping=Array.IndexOf(Gears,gear.Equipped);
            Visible(ship,"Slot1/Picture",equipped);
            if (equipped) Pic(ship,"Slot1/Picture",Icons[mapping]);
            Label(ship,"GearName",gear.GearName(gear.Equipped));
            Fit(Label(ship,"GearInfo",equipped?Effect(gear.Equipped):""));
            Click(ship,"ChangeGear",OpenUpgrades);
            Click(root,"Depart",Sail);
        }

        static readonly BoatGear[] Gears={BoatGear.None,BoatGear.Hold,BoatGear.Engine,BoatGear.Lamp,BoatGear.Harpoon};
        static readonly string[] Icons={"gear_net_count","gear_hold","gear_engine","gear_lamp","gear_harpoon_damage"};
        string Effect(BoatGear g) => g switch
        {
            BoatGear.Engine => $"속도 +{15+10*gear.Level(g)}%, 표류 -{25+10*gear.Level(g)}%",
            BoatGear.Hold => $"어창 {gear.CargoCapacityFor(g)}마리, 흔들림 감소",
            BoatGear.Lamp => $"야간 조명 범위 {32+6*gear.Level(g)}m",
            BoatGear.Harpoon => $"작살 피해 +{30+20*gear.Level(g)}%",
            _ => $"어망 {op.MaximumNets}회, 반경 {op.NetRadius:0.#}m"
        };
        void OpenUpgrades() { upgradeReturn=page; Show(Page.Upgrade); }
        void Upgrades()
        {
            Label(root,"Header/Resource",op.Resources);
            var hull=R(root,"Hull");
            Label(hull,"HullLevel","선체 1단계");
            Pic(hull,"Ship","boat_player_1");
            for (int i=1;i<=3;i++)
            {
                Pic(hull,"Level"+i,i==1?"slot_selected":"slot_filled");
                Pic(hull,"SlotPip"+i,i==1?"hold_cell_target":"hold_cell_empty");
                Visible(hull,"Level"+i,i==1);
            }
            R(hull,"Level1").anchoredPosition=new Vector2(248,-440);
            Label(hull,"MaxHp",boat.MaximumHealth);
            Gauge(hull,"HpGauge/Fill",boat.MaximumHealth/160);
            bool harbor=upgradeReturn==Page.Harbor;
            Visible(hull,"UpgradeHull",harbor);
            Visible(hull,"Lack",harbor && op.RepairCost>op.Resources);
            Label(hull,"NextInfo",harbor?"선체 수리   "+Mathf.CeilToInt(boat.Health)+" / "+boat.MaximumHealth:"현재 선체로 장비 한 종류를 장착할 수 있습니다.");
            Fit(hull.Find("NextInfo").GetComponent<Text>());
            if (harbor)
            {
                Label(hull,"UpgradeHull/Label",op.RepairCost);
                Label(hull,"Lack",lines["FUNDS_LOW"].text.Replace("{부족량}",(op.RepairCost-op.Resources).ToString()));
                Click(hull,"UpgradeHull",()=>{op.BuyRepair(); SaveProgress(); Upgrades();},op.RepairCost>0 && op.RepairCost<=op.Resources);
            }
            var list=R(root,"Gears");
            Label(list,"Equipped","장착 "+(gear.Equipped==BoatGear.None?0:1)+" / 1");
            if (!list.Find("Gear4/Buy")) Copy(list.Find("Gear1/Buy"),list.Find("Gear4"),"Buy");
            for (int i=0;i<Gears.Length;i++)
            {
                var g=Gears[i];
                var row=R(list,"Gear"+(i+1));
                bool net=i==0, equipped=!net && g==gear.Equipped;
                int cost=net?op.NetUpgradeCost:gear.UpgradeCost(g);
                int level=net?op.NetUpgradeLevel:gear.Level(g);
                Pic(list,row.name,equipped?"slot_paper_selected":"panel_paper_inset");
                Pic(row,"Picture",Icons[i]);
                Label(row,"Name",(net?"어망":gear.GearName(g))+(level==0?"":" +"+level));
                Fit(Label(row,"Effect",Effect(g)));
                if (!row.Find("Chip")) Copy(list.Find("Gear4/Chip"),row,"Chip");
                var chip=R(row,"Chip");
                chip.gameObject.SetActive(equipped);
                chip.anchoredPosition=new Vector2(324,-126);
                Visible(row,"Buy",level<3);
                Label(row,"Buy/Label",cost);
                Click(row,"Buy",()=>{if(net) op.BuyNetUpgrade(); else gear.BuyUpgrade(g); SaveProgress(); Upgrades();},level<3 && op.Resources>=cost);
                if (!net) Click(list,row.name,()=>{gear.Equip(equipped?BoatGear.None:g); SaveProgress(); Upgrades();});
            }
            var last=R(list,"Gear5");
            last.anchoredPosition=new Vector2(220,-555);
            R(list,"Back").anchoredPosition=new Vector2(624,-555);
            Visible(list,"Gear6",false);
            Visible(list,"Gear7",false);
            if (!list.Find("Instructions"))
            {
                var tip=Copy(list.Find("Gear1/Effect"),list,"Instructions");
                tip.sizeDelta=new Vector2(740,96);
                tip.GetComponent<Text>().resizeTextForBestFit=false;
                tip.anchoredPosition=new Vector2(422,-750);
                var text=tip.GetComponent<Text>();
                text.fontSize=24;
                text.alignment=TextAnchor.MiddleCenter;
                text.text="장비 그림을 누르면 장착하거나 해제합니다.\n가격을 누르면 장비를 강화합니다. 어망 강화는 항상 적용됩니다.";
            }
            Label(list,"Back/Label",harbor?"정산서로":"준비 화면으로");
            Click(list,"Back",()=>Show(upgradeReturn));
        }

        void Info()
        {
            var panel=R(root,"InfoPanel");
            Progress(panel);
            int held=op.CargoOf(op.Season);
            Label(panel,"InHold","어창에 "+held+"마리 더 있음");
            Label(panel,"HoldCount",op.Cargo+" / "+op.Capacity);
            int columns=op.Capacity/2;
            float pitch=456f/columns;
            for (int i=0;i<54;i++)
            {
                string path="Cell"+(i+1);
                var cell=R(panel,path);
                if (i>=op.Capacity) { if (cell) cell.gameObject.SetActive(false); continue; }
                if (!cell) cell=Copy(panel.Find("Cell1"),panel,path);
                cell.gameObject.SetActive(true);
                cell.anchoredPosition=new Vector2(28+(i%columns+.5f)*pitch,-312-(i/columns+.5f)*pitch);
                cell.sizeDelta=Vector2.one*(pitch-3);
                Pic(panel,path,i<held?"hold_cell_target":i<op.Cargo?"hold_cell_fish":"hold_cell_empty");
            }
            Label(panel,"NetCount",op.Nets+" / "+op.MaximumNets);
            pitch=460f/op.MaximumNets;
            for (int i=0;i<7;i++)
            {
                string path="Net"+(i+1);
                var slot=R(panel,path);
                if (!slot) slot=Copy(panel.Find("Net1"),panel,path);
                slot.gameObject.SetActive(i<op.MaximumNets);
                slot.sizeDelta=new Vector2(pitch-8,84);
                slot.anchoredPosition=new Vector2(556+(i+.5f)*pitch,-348);
                bool full=i<op.Nets;
                Pic(panel,path,full?"slot_paper_selected":"slot_paper");
                var icon=(RectTransform)slot.GetChild(0);
                icon.GetComponent<Image>().sprite=art[full?"gear_net_count":"icon_net_empty"];
                icon.GetComponent<Image>().color=full?Color.white:new Color32(185,163,119,255);
                icon.anchoredPosition=new Vector2((pitch-8)/2,-42);
                icon.sizeDelta=Vector2.one*(full?Mathf.Min(75,pitch-12):36);
            }
            Label(panel,"WaterTemp/Value",Water(boat.transform.position));
            Conditions(panel,boat.transform.position,true);
            Forecast(panel,boat.transform.position);

        }

        Fish selectedFish;
        void OpenCodex()
        {
            codexReturn=page;
            selectedFish=page==Page.Title ? data.fish.FirstOrDefault(f=>Known(f)) ?? data.fish[0] : target;
            Show(Page.Codex);
        }
        bool Known(Fish fish) => PlayerPrefs.GetInt(Pref+fish.sticker)>0;
        void Codex()
        {
            Label(root,"List/Found","발견 "+data.fish.Count(Known)+" / "+data.fish.Length);
            foreach (var fish in data.fish)
            {
                string path="List/Fish_"+fish.sticker.Substring(5);
                bool known=Known(fish);
                Pic(root,path,fish==selectedFish?"slot_paper_selected":"slot_paper");
                Pic(root,path+"/Picture",(known?"":"unknown/")+fish.sticker);
                Label(root,path+"/Name",known?fish.name:"???");
                Click(root,path,()=>{selectedFish=fish; Codex();});
            }
            var detail=R(root,"Detail");
            var f=selectedFish;
            bool found=Known(f), reveal=found || (codexReturn!=Page.Title && f==target);
            Pic(detail,"FishSlot/Picture",(reveal?"":"unknown/")+f.sticker);
            Label(detail,"Name",reveal?f.name:"???");
            Visible(detail,"Grade",reveal);
            Label(detail,"Base",reveal?"바탕 어종 "+f.@base:"");
            Label(detail,"Temp",reveal?Temp(f):"???");
            Label(detail,"Hours",reveal?Hours(f):"???");
            Label(detail,"Weather",reveal?"모든 날씨":"???");
            Label(detail,"FirstFound",PlayerPrefs.GetString(Pref+f.sticker+".sea","미발견"));
            Label(detail,"TotalCaught",PlayerPrefs.GetInt(Pref+f.sticker)+"마리");
            Pic(detail,"icon_time_night",reveal?f.timeIcon:"icon_time_all");
            if (reveal) Label(detail,"Grade/Label",Array.Find(FishSpawnRules.All,x=>x.Name==f.name).Grade+"등급");
            Label(detail,"panel_paper_inset/Tip",reveal?"적정 수온과 활동 시간에 맞춰 어군을 찾아보세요.":"어종을 발견하면 정보가 기록됩니다.");
            Click(detail,"Close",()=>Show(codexReturn));
        }
    }
}
