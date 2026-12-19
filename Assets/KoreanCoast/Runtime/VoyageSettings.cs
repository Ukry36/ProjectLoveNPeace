using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KoreanCoast
{
    public sealed partial class VoyageInterface
    {
        bool shake, largeText, alwaysRange, fullscreen, controls;
        float volume, musicVolume, effectsVolume;
        string confirm;
        void PauseMenu()
        {
            confirm=null;
            bool title=page==Page.Settings && settingsReturn==Page.Title;
            Visible(root,"Menu",!title);
            if (title) return;
            Click(root,"Menu/Resume",()=>Show(Page.Hud));
            Click(root,"Menu/Info",()=>Show(Page.Info));
            Click(root,"Menu/Settings",OpenSettings);
            Click(root,"Menu/Codex",OpenCodex);
            Label(root,"Menu/Restart/Label","다시 시작");
            Label(root,"Menu/GiveUp/Label","작전 포기");
            Click(root,"Menu/Restart",()=>Confirm("Restart"));
            Click(root,"Menu/GiveUp",()=>Confirm("GiveUp"));
        }
        void Confirm(string action)
        {
            if (confirm!=action)
            {
                confirm=action;
                Label(root,"Menu/Restart/Label",action=="Restart"?"다시 시작할까요?":"다시 시작");
                Label(root,"Menu/GiveUp/Label",action=="GiveUp"?"포기할까요?":"작전 포기");
                return;
            }
            Prepare((int)op.Season);
            if (action=="GiveUp") Show(Page.Title);
        }
        void LoadSettings()
        {
            shake=PlayerPrefs.GetInt(Pref+"shake",1)!=0;
            alwaysRange=PlayerPrefs.GetInt(Pref+"range",0)!=0;
            largeText=PlayerPrefs.GetInt(Pref+"subtitle",0)!=0;
            fullscreen=Screen.fullScreen;
            volume=PlayerPrefs.GetFloat(Pref+"volume",1);
            musicVolume=PlayerPrefs.GetFloat(Pref+"music",1);
            effectsVolume=PlayerPrefs.GetFloat(Pref+"effects",1);
            ApplyVolumes();
        }
        void OpenSettings()
        {
            if (page==Page.Settings) return;
            settingsReturn=page;
            controls=false;
            LoadSettings();
            Show(Page.Settings);
        }
        void CancelSettings() => Show(settingsReturn);
        void SaveSettings()
        {
            PlayerPrefs.SetFloat(Pref+"volume",volume);
            PlayerPrefs.SetFloat(Pref+"music",musicVolume);
            PlayerPrefs.SetFloat(Pref+"effects",effectsVolume);
            PlayerPrefs.SetInt(Pref+"shake",shake?1:0);
            PlayerPrefs.SetInt(Pref+"range",alwaysRange?1:0);
            PlayerPrefs.SetInt(Pref+"subtitle",largeText?1:0);
            PlayerPrefs.Save();
            ApplyVolumes();
            showRange=alwaysRange;
            if (Screen.fullScreen!=fullscreen) Screen.fullScreen=fullscreen;
            Show(settingsReturn);
        }
        void Settings()
        {
            var panel=R(root,"SettingsPanel");
            bool title=settingsReturn==Page.Title;
            panel.anchoredPosition=new Vector2(title?0:170,0);
            R(root,"Tab1").anchoredPosition=new Vector2(title?-420:-250,412);
            R(root,"Tab2").anchoredPosition=new Vector2(title?-252:-82,412);
            Pic(root,"Tab1",controls?"tab_off":"tab_on");
            Pic(root,"Tab2",controls?"tab_on":"tab_off");
            Label(root,"Tab1/Text","소리와 화면").color=controls?White:Ink;
            Label(root,"Tab2/Text","조작").color=controls?Ink:White;
            Click(root,"Tab1",()=>{controls=false; Settings();});
            Click(root,"Tab2",()=>{controls=true; Settings();});
            if (!panel.Find("Controls"))
            {
                var guide=Copy(panel.Find("Text"),panel,"Controls");
                guide.anchoredPosition=new Vector2(520,-328);
                guide.sizeDelta=new Vector2(866,596);
                var t=guide.GetComponent<Text>();
                t.fontSize=30;
                t.text="항해와 조업\n\nW A S D  /  방향키       배 이동\n마우스 이동                  조준\nSpace  /  왼쪽 버튼     길게 누른 뒤 놓아서 어망 던지기\n오른쪽 버튼                  작살 발사 또는 어망 조준 취소\nE                                  가까운 항구에 입항\n\nM                                 수온 지도 열기와 닫기\nT                                  지도에서 적정 수온 표시\nI                                   도감 열기와 닫기\nEsc                              조업 정보 또는 돌아가기";
            }
            foreach (Transform child in panel)
                child.gameObject.SetActive(child.name=="Save" || (child.name=="Controls"?controls:!controls));
            void Check(string key,bool value,System.Action toggle)
            {
                var path="Toggle_"+key;
                Pic(panel,path,value?"checkbox_on":"checkbox_off");
                Click(panel,path,()=>{ toggle(); Settings(); });
            }
            Check("shake",shake,()=>shake=!shake);
            Check("range",alwaysRange,()=>alwaysRange=!alwaysRange);
            Check("subtitle",largeText,()=>largeText=!largeText);
            void Mode(string path,bool full)
            {
                var b=Click(panel,path,()=>{fullscreen=full; Settings();});
                b.transition=Selectable.Transition.ColorTint;
                b.image.overrideSprite=null;
                Pic(panel,path,fullscreen==full?"button_primary_normal":"button_paper_normal");
                b.transform.Find("Label").GetComponent<Text>().color=fullscreen==full?White:Ink;
            }
            Mode("Windowed",false); Mode("Fullscreen",true);
            Click(panel,"Reset",()=>{volume=musicVolume=effectsVolume=1; ApplyVolumes(); shake=true; alwaysRange=largeText=false; fullscreen=Screen.fullScreen; Settings();});
            Click(panel,"Save",SaveSettings);
            Volume(panel);
        }
        void Volume(Transform panel)
        {
            void Slider(string key, float value)
            {
                Label(panel,"Value_"+key,Mathf.RoundToInt(value*100));
                var track=R(panel,"Track_"+key);
                R(panel,"Knob_"+key).anchoredPosition=track.anchoredPosition+Vector2.right*((value-.5f)*track.rect.width);
            }
            Slider("sound",volume);
            Slider("music",musicVolume);
            Slider("wave",effectsVolume);
        }
        void ApplyVolumes()
        {
            AudioListener.volume=volume;
            op.Sound?.SetVolumes(musicVolume,effectsVolume);
        }
        void SoundInput()
        {
            if (controls || Mouse.current?.leftButton.isPressed!=true) return;
            var panel=R(root,"SettingsPanel");
            bool Drag(string key, ref float value)
            {
                var track=R(panel,"Track_"+key);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track,Mouse.current.position.ReadValue(),null,out var pos)) return false;
                var rect=track.rect;
                if (Mathf.Abs(pos.y-rect.center.y)>24 || pos.x<rect.xMin-20 || pos.x>rect.xMax+20) return false;
                value=Mathf.InverseLerp(rect.xMin,rect.xMax,pos.x);
                return true;
            }
            if (Drag("sound",ref volume) || Drag("music",ref musicVolume) || Drag("wave",ref effectsVolume))
            {
                ApplyVolumes();
                Volume(panel);
            }
        }
    }
}
