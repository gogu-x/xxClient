using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>Composable portrait UI for the approved colored ink artwork.</summary>
    public static class QuietInkUI
    {
        public static XiuXian.Config.Rows.GameTextCfgRow Labels => XiuXian.Config.GameConfig.GameTextCfg.Get(1);
        private static XiuXian.Config.Rows.UiMetricsCfgRow Metrics => XiuXian.Config.GameConfig.UiMetricsCfg.Get(2);
        public const float Width = 941, Height = 1672;
        public static float BackFooterHeight => Metrics.FooterHeight;
        public const string ResourceRoot = "UI/QuietInkV2/";
        public static Color Paper => ThemeColor(Theme.Paper);
        public static Color Ink => ThemeColor(Theme.Ink);
        public static Color Muted => ThemeColor(Theme.Muted);
        public static Color Jade => ThemeColor(Theme.Jade);
        public static Color Blue => ThemeColor(Theme.Blue);
        public static Color Gold => ThemeColor(Theme.Gold);
        public static Color Cinnabar => ThemeColor(Theme.Cinnabar);
        public static Color LineColor => ThemeColor(Theme.LineColor);
        private static XiuXian.Config.Rows.UiPaletteCfgRow Theme => XiuXian.Config.GameConfig.UiPaletteCfg.Get(1);
        private static Color ThemeColor(string value)
        {
            if (ColorUtility.TryParseHtmlString(value, out var color)) return color;
            throw new System.FormatException("无效的主题色 " + value);
        }
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static void ClearCache() { Cache.Clear(); }
        public static Sprite Sprite(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Cache.TryGetValue(id, out var cached) && cached != null) return cached;
            foreach (var root in new[] { ResourceRoot, "UI/QuietInkV1/" })
            {
                var direct = Resources.Load<Sprite>(root + id);
                if (direct != null) { Cache[id] = direct; return direct; }
                foreach (var sprite in Resources.LoadAll<Sprite>(root + id))
                    if(sprite.name==id){Cache[id]=sprite;return sprite;}
                foreach (var atlas in new[] { "icons-navigation", "icons-items", "ui-controls", "icons-extra", "illustrations", "icons-settings" })
                    foreach (var sprite in Resources.LoadAll<Sprite>(root + atlas))
                        if (sprite.name == id) { Cache[id] = sprite; return sprite; }
            }
            return null;
        }
        public static Sprite Sprite(string atlas, string name) { return Sprite(name); }
        public static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false); r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(w,h); return r;
        }
        public static RectTransform Design(Transform parent,string name="Design",bool fullHeight=false)
        {
            var d=Rect(parent,name,0,0,Width,Height);
            d.anchorMin=d.anchorMax=d.pivot=new Vector2(.5f,.5f);d.anchoredPosition=Vector2.zero;
            var layout=d.gameObject.AddComponent<LobbyPortraitLayout>();
            layout.FullHeight=fullHeight;layout.ApplyLayout();return d;
        }
        public static RectTransform Page(Transform parent,string name,string title,UnityAction close,out GameObject page,string background="bg-paper",bool showHeader=true)
        {
            var r=Rect(parent,name,0,0,0,0);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            page=r.gameObject; var blocker=page.AddComponent<Image>();blocker.color=Paper;
            CoverBackground(Art(r,background,0,0,Width,Height));
            var d=Design(r,fullHeight:true);
            if(showHeader)Header(d,title,close);return d;
        }
        public static void CoverBackground(Image image)
        {
            if(image==null)return;
            var rect=image.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=Vector2.zero;
            var fit=image.GetComponent<AspectRatioFitter>()??image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio=image.sprite!=null?image.sprite.rect.width/image.sprite.rect.height:Width/Height;
            image.raycastTarget=false;rect.SetAsFirstSibling();
        }
        public static void PinBottom(RectTransform rect,float bottom)
        {
            var position=rect.anchoredPosition;
            rect.anchorMin=new Vector2(rect.anchorMin.x,0);
            rect.anchorMax=new Vector2(rect.anchorMax.x,0);
            rect.pivot=new Vector2(rect.pivot.x,0);
            rect.anchoredPosition=new Vector2(position.x,bottom);
        }
        public static void StretchHeight(RectTransform rect,float top,float bottom)
        {
            rect.anchorMin=new Vector2(rect.anchorMin.x,0);
            rect.anchorMax=new Vector2(rect.anchorMax.x,1);
            rect.offsetMin=new Vector2(rect.offsetMin.x,bottom);
            rect.offsetMax=new Vector2(rect.offsetMax.x,-top);
        }
        public static void DockBackButton(Button button)
        {
            if(button==null)return;
            var layout=button.GetComponent<MobileBackButtonLayout>()??button.gameObject.AddComponent<MobileBackButtonLayout>();
            layout.ApplyLayout();
        }
        public static Image Art(Transform p,string id,float x,float y,float w,float h,bool fit=false)
        {
            var image=Rect(p,id.Replace('/','_'),x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite=Sprite(id);image.color=Color.white;image.raycastTarget=false;image.preserveAspect=fit;
            if(!fit && image.sprite!=null && image.sprite.border.sqrMagnitude>0)image.type=Image.Type.Sliced;
            return image;
        }
        public static Image Icon(Transform p,string id,float x,float y,float w,float h) { return Art(p,id,x,y,w,h,true); }
        public static Image Panel(Transform p,string name,float x,float y,float w,float h,string style="info_card")
        { var im=Art(p,style,x,y,w,h);im.name=name;return im; }
        public static Image Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
        public static RawImage RawArt(Transform p,string id,float x,float y,float w,float h,bool fit=false)
        {
            var sprite=Sprite(id);var uv=new Rect(0,0,1,1);
            if(sprite!=null){var b=sprite.rect;uv=new Rect(b.x/sprite.texture.width,b.y/sprite.texture.height,b.width/sprite.texture.width,b.height/sprite.texture.height);
                if(fit){float a=b.width/b.height;float rw=Mathf.Min(w,h*a),rh=rw/a;x+=(w-rw)/2;y+=(h-rh)/2;w=rw;h=rh;}}
            var raw=Rect(p,id.Replace('/','_'),x,y,w,h).gameObject.AddComponent<RawImage>();raw.texture=sprite==null?null:sprite.texture;raw.uvRect=uv;raw.raycastTarget=false;return raw;
        }
        public static TMP_Text Text(Transform p,string name,string value,float x,float y,float w,float h,int size=28,Color? color=null,TextAlignmentOptions alignment=TextAlignmentOptions.Center)
        {
            var text=Rect(p,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.text=value;text.fontSize=size*Metrics.TextScale;text.color=color??Ink;text.alignment=alignment;text.raycastTarget=false;
            text.enableWordWrapping=true;text.overflowMode=TextOverflowModes.Ellipsis;return text;
        }
        public static Button Button(Transform p,string name,string label,float x,float y,float w,float h,UnityAction action,string style="button_primary",int size=30)
        {
            Image image;
            if(string.IsNullOrEmpty(style)){image=Rect(p,name,x,y,w,h).gameObject.AddComponent<Image>();image.color=Color.clear;}
            else {image=Art(p,style,x,y,w,h);image.name=name;}
            image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var colors=b.colors;colors.highlightedColor=new Color(1,.98f,.91f);colors.pressedColor=new Color(.78f,.85f,.8f);colors.disabledColor=new Color(.62f,.65f,.62f);b.colors=colors;
            var t=Text(image.transform,"Label",label,14,4,w-28,h-8,size,style=="button_primary"?Paper:Ink);
            t.enableWordWrapping=false;t.enableAutoSizing=true;t.fontSizeMin=Mathf.Min(size,Metrics.MinButtonSize)*Metrics.TextScale;t.fontSizeMax=size*Metrics.TextScale;
            if(action!=null)b.onClick.AddListener(action);else b.interactable=false;return b;
        }
        public static Button BackButton(Transform parent,string name,float x,float y,UnityAction action)
        {
            var rect = Rect(parent, name, x, y, 160, 104);
            rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            StyleBackButton(button);
            if (action != null) button.onClick.AddListener(action);
            else button.interactable = false;
            return button;
        }
        private static Sprite backArt;
        public static void StyleBackButton(Button button)
        {
            if(button==null)return;
            DockBackButton(button);
            var rect=(RectTransform)button.transform;
            rect.sizeDelta=new Vector2(160,104);
            var plate=rect.Find("BackArt")?.GetComponent<Image>();
            for (int i = rect.childCount - 1; i >= 0; i--)
            {
                var child = rect.GetChild(i);
                if (plate != null && child == plate.transform) continue;
                child.gameObject.SetActive(false);
                child.name+="-Replaced";
                if(Application.isPlaying)Object.Destroy(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }
            var hit=button.GetComponent<Image>()??button.gameObject.AddComponent<Image>();
            hit.sprite=null;hit.color=Color.clear;hit.raycastTarget=true;
            if(plate==null)plate=Rect(rect,"BackArt",24,16,112,72).gameObject.AddComponent<Image>();
            if(backArt==null)backArt=Resources.Load<Sprite>("UI/JadeBack");
            plate.sprite=backArt;plate.type=Image.Type.Simple;plate.preserveAspect=true;
            plate.color=Color.white;plate.raycastTarget=false;
            button.targetGraphic=plate;button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;
            colors.normalColor=Color.white;
            colors.highlightedColor=new Color(.93f,1f,.97f);
            colors.pressedColor=new Color(.72f,.80f,.77f);
            colors.selectedColor=Color.white;
            colors.disabledColor=new Color(.68f,.68f,.68f);
            colors.fadeDuration=.08f;button.colors=colors;
        }
        public static void Header(Transform p,string title,UnityAction back)
        { BackButton(p,"Back",24,24,back);Text(p,"Title",title,210,35,521,88,44); }
        public static Image Divider(Transform p,float x,float y,float w)
        {var im=Rect(p,"Divider",x,y,w,1.5f).gameObject.AddComponent<Image>();im.color=LineColor;im.raycastTarget=false;return im;}
        public static Button Tab(Transform p,string name,string label,float x,float y,float w,bool selected,UnityAction action)
        {var b=Button(p,name,label,x,y,w,75,action,null,30);b.GetComponentInChildren<TMP_Text>().color=selected?Jade:Muted;if(selected){var line=Divider(b.transform,20,72,w-40);line.color=Jade;line.rectTransform.sizeDelta=new Vector2(w-40,3);}return b;}
        public static RectTransform Scroll(Transform p,string name,float x,float y,float w,float h,float contentHeight=0)
        {var v=Rect(p,name,x,y,w,h);v.gameObject.AddComponent<Image>().color=new Color(0,0,0,.001f);v.gameObject.AddComponent<RectMask2D>();var scroll=v.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=45;var c=Rect(v,"Content",0,0,w,Mathf.Max(h,contentHeight));scroll.viewport=v;scroll.content=c;return c;}
    }
}
