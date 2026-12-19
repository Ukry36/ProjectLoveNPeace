using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KoreanCoast
{
    public sealed partial class VoyageInterface
    {
        readonly List<(string label,int value)> sales=new();
        float receiptStart;
        Vector2 receiptRest, stampRest;
        int saleOffset;
        void Harbor()
        {
            tutorial=false;
            var paper=R(root,"Receipt");
            if (op.LastDelivery==0 && op.LastIncome==0)
            {
                sales.Clear();
                saleOffset=0;
                for (int i=0;i<FishSpawnRules.All.Length;i++)
                {
                    var kind=(FishKind)i;
                    int count=op.CargoOf(kind);
                    if (i==(int)op.Season) count-=Mathf.Max(0,op.Target-op.Delivered);
                    if (count>0) sales.Add((FleetRules.FishName(kind)+" "+count+"마리",count*op.UnitPrice(kind)));
                }
                op.SettleAllCatch(true);
            }
            Label(paper,"PortName",op.NearestPortName+" 위판장");
            Label(paper,"Arrival",op.Day+"일차 "+op.ClockLabel+" 입항");
            Label(paper,"Label_Target",target.name);
            Label(paper,"Value_Target",op.LastDelivery+"마리");
            Label(paper,"Delivered",op.Delivered+" / "+op.Target);
            Gauge(paper,"Delivery/Fill",(float)op.Delivered/op.Target);
            Label(paper,"Sale","+"+op.LastIncome);
            Fit(Label(paper,"TotalSale","모은 판매 자원 "+op.PendingSales+"은 작전이 끝나면 정산됩니다."));
            Label(paper,"Value_NetRefill",op.Nets+" / "+op.MaximumNets+"회");
            int health=Mathf.CeilToInt(boat.Health);
            Fit(Label(paper,"Value_Repair",health==op.ArrivalHealth?"변동 없음":op.ArrivalHealth+"에서 "+health+"으로"));
            Captain(op.Completed?"좋아, 계약을 마쳤다!":(op.Target-op.Delivered)+"마리만 더 납품하면\n이번 주는 성공이다!");
            if (!paper.Find("Service"))
            {
                var service=Copy(views[Page.Departure].Find("Ship/ChangeGear"),paper,"Service");
                service.sizeDelta=new Vector2(222,72);
                service.anchoredPosition=new Vector2(151,-754);
                R(service,"Label").sizeDelta=new Vector2(140,38);
                R(service,"Label").anchoredPosition=new Vector2(134,-36);
                Label(service,"Label","수리와 장비");
                var more=Copy(views[Page.Departure].Find("Contract/FishInfo"),paper,"More");
                more.sizeDelta=new Vector2(176,42);
                more.anchoredPosition=new Vector2(432,-356);
                Visible(more,"Icon",false);
                R(more,"Label").anchoredPosition=new Vector2(88,-21);
                Label(more,"Label","다음 판매 내역").fontSize=20;
            }
            Visible(paper,"Service",!op.Completed);
            Click(paper,"Service",OpenUpgrades);
            var sail=R(paper,"Sail");
            float width=op.Completed?480:244;
            sail.sizeDelta=new Vector2(width,88);
            sail.anchoredPosition=new Vector2(520-width/2,-754);
            R(sail,"Label").anchoredPosition=new Vector2(width/2+16,-44);
            Label(sail,"Label",op.Completed?"작전 결과 보기":"다시 출항");
            Click(paper,"Sail",()=>{
                if (op.Completed) { op.Depart(); Show(Page.Success); }
                else Sail();
            });
            Visible(paper,"More",sales.Count>2);
            Click(paper,"More",()=>{saleOffset=saleOffset+2<sales.Count?saleOffset+2:0; SaleRows(paper);});
            SaleRows(paper);
            StartReceipt();
        }
        void SaleRows(Transform paper)
        {
            for (int i=0;i<2;i++)
            {
                int row=saleOffset+i;
                Label(paper,"Label_Sale"+(i+1),row<sales.Count?sales[row].label:i==0?"판매 없음":"");
                Label(paper,"Value_Sale"+(i+1),row<sales.Count?"+"+sales[row].value:"");
            }
        }
        void Result()
        {
            var paper=R(root,"Receipt");
            int season=(int)op.Season;
            bool success=op.Completed;
            int paid=op.PaySales();
            continueSeason=success?(season+1)%4:season;
            SaveProgress();
            Label(paper,"Operation",Seasons[season]+" 작전 결과");
            Label(paper,"Title",success?"납품 완료!":boat.IsSunk?"침몰했습니다":"기한이 지났습니다");
            Pic(paper,"PictureSlot/Picture",success?target.sticker:"boat_player_1");
            Label(paper,"Value_Delivered",op.Delivered+" / "+op.Target+"마리");
            int hours=Mathf.FloorToInt(op.AbsoluteHour-6);
            Label(paper,"Value_Time",hours/24+"일 "+hours%24+"시간");
            if (success)
            {
                Label(paper,"Value_Contract","+"+op.ContractReward);
                Label(paper,"Primary/Label",Seasons[continueSeason]+" 작전으로");
                Captain(season==3?lines["ENDING_CAPTAIN"].text:"좋아. 돈방석의\n첫 바늘땀이다.");
            }
            else
            {
                Fit(Label(paper,"Value_Cause",boat.IsSunk?(boat.SinkingReason.Contains("북한")?"북한 해역 진입":"선체 파손"):"기한 초과"));
                Captain(boat.IsSunk?lines["SHIP_SUNK"].text:"다음엔 시간을 잘 보자!");
            }
            Label(paper,"Value_SaleResource","+"+paid);
            Label(paper,"Reward","+"+(paid+(success?op.ContractReward:0)));
            Click(paper,"Primary",()=>Prepare(continueSeason));
            Click(paper,"Prepare",()=>Prepare(season));
            Click(paper,"Home",()=>Show(Page.Title));
            StartReceipt();
        }
        void Captain(string line)
        {
            var t=Label(root,"CaptainLine/Line",line);
            t.fontSize=largeText?31:26;
            Fit(t);
        }
        void StartReceipt()
        {
            receiptStart=Time.unscaledTime;
            var template=System.Array.Find(assets.screens,p=>p.name==root.name);
            receiptRest=R(template.transform,"Receipt").anchoredPosition;
            stampRest=R(template.transform,"Stamp").anchoredPosition;
            AnimateReceipt();
        }
        void AnimateReceipt()
        {
            float age=Time.unscaledTime-receiptStart;
            var shift=Vector2.up*(1100*Mathf.Pow(1-Mathf.Clamp01(age/.35f),3));
            R(root,"Receipt").anchoredPosition=receiptRest+shift;
            var stamp=R(root,"Stamp");
            stamp.gameObject.SetActive(age>=.35f);
            stamp.anchoredPosition=stampRest;
            stamp.localScale=Vector3.one*Mathf.Lerp(1.6f,1,(age-.35f)/.12f);
        }
    }
}
