// 사랑과 평화 1호 UI 조립기. 폴더를 Assets 안에 넣고 메뉴 Tools > 사랑과 평화 UI > 전부 만들기 를 누른다.
// manifest.json대로 스프라이트(9슬라이스 포함)를 설정하고, layouts.json대로 화면 프리팹 17개를 만든다.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class LovePeaceUIBuilder
{
    [Serializable] class Manifest { public List<SpriteInfo> sprites; }
    [Serializable] class SpriteInfo { public string name; public string file; public int[] border; public string type; }
    [Serializable] class Layouts { public List<ScreenInfo> screens; }
    [Serializable] class ScreenInfo { public string id; public string title; public List<Node> nodes; }
    [Serializable] class Node
    {
        public int parent; public string name; public float x, y, w, h, rot, alpha, size, line;
        public string anchor, sprite, color, text, align, font; public bool fade, hidden;
    }

    static string Root
    {
        get
        {
            foreach (var g in AssetDatabase.FindAssets("LovePeaceUIBuilder t:MonoScript"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/LovePeaceUIBuilder.cs")) return Path.GetDirectoryName(Path.GetDirectoryName(p)).Replace('\\', '/');
            }
            throw new Exception("LovePeaceUIBuilder.cs 위치를 찾지 못했습니다.");
        }
    }

    [MenuItem("Tools/사랑과 평화 UI/전부 만들기")]
    public static void BuildAll() { ImportSprites(); BuildPrefabs(); }

    [MenuItem("Tools/사랑과 평화 UI/1. 스프라이트 설정")]
    public static void ImportSprites()
    {
        var root = Root;
        var info = new Dictionary<string, SpriteInfo>();
        foreach (var s in JsonUtility.FromJson<Manifest>(File.ReadAllText(root + "/manifest.json")).sprites) info[root + "/" + s.file] = s;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { root + "/assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var t = AssetImporter.GetAtPath(path) as TextureImporter;
                if (t == null) continue;
                var set = new TextureImporterSettings();
                t.ReadTextureSettings(set);
                set.textureType = TextureImporterType.Sprite;
                set.spriteMode = (int)SpriteImportMode.Single;
                set.npotScale = TextureImporterNPOTScale.None;
                set.spriteMeshType = SpriteMeshType.FullRect;
                set.spritePixelsPerUnit = 200;   // 2배 크기로 그린 그림이라 테두리가 절반으로 보인다
                set.mipmapEnabled = path.Contains("/sticker/") || path.Contains("/illust/") || path.Contains("/unknown/") || path.Contains("/icon/");
                set.alphaIsTransparency = true;
                set.wrapMode = TextureWrapMode.Clamp;
                set.spriteBorder = Vector4.zero;
                if (info.TryGetValue(path, out var s))
                {
                    set.spriteBorder = new Vector4(s.border[3], s.border[2], s.border[1], s.border[0]);
                    if (s.type == "repeat") set.wrapMode = TextureWrapMode.Repeat;
                }
                t.SetTextureSettings(set);
                t.maxTextureSize = 2048;
                t.textureCompression = path.Contains("/map/") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                EditorUtility.SetDirty(t);
                t.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
    }

    [MenuItem("Tools/사랑과 평화 UI/2. 화면 프리팹 만들기")]
    public static void BuildPrefabs()
    {
        var root = Root;
        if (!AssetDatabase.IsValidFolder(root + "/Prefabs")) AssetDatabase.CreateFolder(root, "Prefabs");
        var repeat = new HashSet<string>(); var sliced = new HashSet<string>();
        foreach (var s in JsonUtility.FromJson<Manifest>(File.ReadAllText(root + "/manifest.json")).sprites)
        {
            if (s.type == "repeat") repeat.Add("sprite/" + s.name);
            if (s.type == "sliced") sliced.Add("sprite/" + s.name);
        }
        var fonts = new Dictionary<string, Font>
        {
            { "title", AssetDatabase.LoadAssetAtPath<Font>(root + "/font/Hakgyoansim_EohangkkumigiB.ttf") },
            { "body", AssetDatabase.LoadAssetAtPath<Font>(root + "/font/Pretendard-SemiBold.otf") },
            { "bold", AssetDatabase.LoadAssetAtPath<Font>(root + "/font/Pretendard-ExtraBold.otf") }
        };
        Sprite Load(string n)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(root + "/assets/" + n + ".png");
            if (sp == null) Debug.LogError("스프라이트 없음: " + n);
            return sp;
        }
        foreach (var screen in JsonUtility.FromJson<Layouts>(File.ReadAllText(root + "/layouts.json")).screens)
        {
            var top = new GameObject(screen.id, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            top.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = top.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 1;
            var made = new List<RectTransform>();
            foreach (var n in screen.nodes)
            {
                var parent = n.parent < 0 ? null : screen.nodes[n.parent];
                var go = new GameObject(n.name, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                made.Add(rt);
                rt.SetParent(parent == null ? top.transform : made[n.parent], false);
                Place(rt, n, parent);
                if (n.fade) { go.AddComponent<CanvasGroup>().alpha = n.hidden ? 0 : 1; go.AddComponent<LovePeaceFadeNotice>(); }
                else if (n.hidden) go.SetActive(false);
                if (!string.IsNullOrEmpty(n.sprite))
                {
                    var im = go.AddComponent<Image>();
                    im.sprite = Load(n.sprite);
                    im.type = repeat.Contains(n.sprite) ? Image.Type.Tiled : sliced.Contains(n.sprite) ? Image.Type.Sliced : Image.Type.Simple;
                    im.color = Hex(n.color, n.alpha);
                    im.raycastTarget = n.name == "Dim";
                    if (n.sprite.StartsWith("sprite/button_")) MakeButton(go, im, n.sprite, Load);
                }
                if (!string.IsNullOrEmpty(n.text))
                {
                    var t = go.AddComponent<Text>();
                    t.font = fonts[n.font]; t.text = n.text; t.fontSize = Mathf.RoundToInt(n.size); t.color = Hex(n.color, 1);
                    t.alignment = n.align == "center" ? TextAnchor.MiddleCenter : n.align == "right" ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.lineSpacing = n.line / 1.19f; t.raycastTarget = false;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(top, root + "/Prefabs/" + screen.id + ".prefab");
            UnityEngine.Object.DestroyImmediate(top);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("사랑과 평화 UI 프리팹을 만들었습니다: " + root + "/Prefabs");
    }

    static void Place(RectTransform rt, Node n, Node parent)
    {
        rt.localEulerAngles = new Vector3(0, 0, -n.rot);
        if (n.anchor == "full")
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return;
        }
        float pw = parent == null ? 1920 : parent.w, ph = parent == null ? 1080 : parent.h;
        // 게이지 채움: anchorMax.x에 0~1 값을 넣으면 길이가 바뀐다
        if (parent != null && parent.sprite == "sprite/gauge_track" && n.name.StartsWith("Fill"))
        {
            float v = n.w / (pw - 6);
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(v, 1);
            rt.offsetMin = new Vector2(3, 3); rt.offsetMax = new Vector2(3 + n.w - v * pw, -3);
            return;
        }
        float ax = 0, ay = 1;
        if (!string.IsNullOrEmpty(n.anchor))
        {
            ax = n.anchor[1] == 'l' ? 0 : n.anchor[1] == 'c' ? .5f : 1;
            ay = n.anchor[0] == 't' ? 1 : n.anchor[0] == 'm' ? .5f : 0;
        }
        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(n.w, n.h);
        rt.anchoredPosition = new Vector2(n.x + n.w / 2 - ax * pw, (1 - ay) * ph - n.y - n.h / 2);
    }

    static void MakeButton(GameObject go, Image im, string sprite, Func<string, Sprite> load)
    {
        var kind = sprite.Substring(0, sprite.LastIndexOf('_') + 1);
        var b = go.AddComponent<Button>();
        im.raycastTarget = true;
        b.targetGraphic = im;
        b.transition = Selectable.Transition.SpriteSwap;
        b.spriteState = new SpriteState { highlightedSprite = load(kind + "hover"), selectedSprite = load(kind + "hover"), pressedSprite = load(kind + "pressed"), disabledSprite = load(kind + "disabled") };
        if (sprite.EndsWith("disabled")) b.interactable = false;
        im.sprite = load(kind + "normal");
    }

    static Color Hex(string s, float a)
    {
        var c = Color.white;
        if (!string.IsNullOrEmpty(s)) ColorUtility.TryParseHtmlString(s, out c);
        c.a = a;
        return c;
    }
}
