using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace XiuXian.Core
{
    // Compatibility facade for the live login and server-selection flow.
    public static class LoginCelestialSkin
    {
        public const string Primary = "button_primary";
        public const string Row = "selector_row";
        public const string Panel = "dialog_panel";
        public static readonly Color Silver = new Color32(243, 240, 232, 255);
        public static readonly Color Jade = new Color32(52, 127, 120, 255);
        public static readonly Color Muted = new Color32(112, 123, 117, 255);
        public static readonly Color DialogShade = new Color(39f / 255f, 51f / 255f, 48f / 255f, .42f);

        public static Sprite SpriteFor(string name) => Resources.Load<Sprite>("UI/Login/Flame_" + name);

        public static RectTransform Rect(Transform p, string name, float x, float y, float w, float h)
            => QuietInkUI.Rect(p, name, x, y, w, h);

        public static Image Art(Transform p, string id, float x, float y, float w, float h, bool fit = false)
            {
            var image = Rect(p, id, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = SpriteFor(id == Panel ? "panel" : id);
            image.preserveAspect = fit;
            image.raycastTarget = false;
            return image;
        }

        public static TMP_Text Text(Transform p, string name, string value, float x, float y,
            float w, float h, int size = 28, bool dark = false)
            => QuietInkUI.Text(p, name, value, x, y, w, h, size, Color.white);

        public static Image Divider(Transform parent, float x, float y, float width, float height = 1.5f)
        {
            var line = Rect(parent, "Divider", x, y, width, height).gameObject.AddComponent<Image>();
            line.color = QuietInkUI.LineColor;
            line.raycastTarget = false;
            return line;
        }

        public static void ServerTab(Transform parent, string name, string label, float x, bool selected, UnityAction action)
        {
            var button = QuietInkUI.Button(parent, name, label, x, 90, 384, 75, action, null, 30);
            button.GetComponentInChildren<TMP_Text>().color = selected ? Jade : Muted;
            if (selected)
                Divider(button.transform, 20, 72, 344, 3).color = Jade;
        }

        public static Button Button(Transform p, string name, string label, float x, float y,
            float w, float h, UnityAction action, string art = Row, int size = 32)
            {
            var button = QuietInkUI.Button(p, name, label, x, y, w, h, action, null, size);
            button.image.sprite = SpriteFor(art == Primary ? "primary" : "secondary");
            button.image.color = Color.white;
            button.GetComponentInChildren<TMP_Text>().color = Color.white;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = SpriteFor("pressed"), disabledSprite = SpriteFor("disabled") };
            return button;
        }

        public static Button HomeAction(Transform parent, string name, string label, string sprite,
            float x, float y, float width, float height, UnityAction action)
        {
            var button = QuietInkUI.Button(parent, name, label, x, y, width, height, action, null, 32);
            button.image.sprite = SpriteFor(sprite);
            button.image.color = Color.white;
            var caption = button.GetComponentInChildren<TMP_Text>();
            caption.color = new Color32(255, 242, 218, 255);
            caption.characterSpacing = 5;
            return button;
        }

        public static Button HomeIcon(Transform parent, string name, string sprite,
            float x, float y, float width, float height, UnityAction action)
        {
            var root = Rect(parent, name, x, y, width, height);
            var hitArea = root.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            const float size = 68f;
            var icon = Rect(root, "Icon", (width - size) / 2f, (height - size) / 2f, size, size)
                .gameObject.AddComponent<RawImage>();
            var art = SpriteFor(sprite);
            if (art != null) icon.texture = art.texture;
            // 三张原图共用 340×168 布局，左侧方形区域包含完整图标。
            icon.uvRect = new Rect(28f / 340f, 44f / 168f, 80f / 340f, 80f / 168f);
            icon.raycastTarget = false;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            button.onClick.AddListener(action);
            return button;
        }

        public static Button BackButton(Transform parent, string name, float x, float y, UnityAction action)
        {
            var button = QuietInkUI.BackButton(parent, name, x, y, action);
            ((Image)button.targetGraphic).sprite = SpriteFor("back");
            return button;
        }

        public static Button PrimaryAction(Transform parent, string name, string label,
            float x, float y, float width, float height, UnityAction action)
        {
            var button = Button(parent, name, label, x, y, width, height, action, Primary, 40);
            button.GetComponentInChildren<TMP_Text>().characterSpacing = 5;
            return button;
        }

        public static RectTransform Scroll(Transform p, string name, float x, float y, float w, float h)
            => QuietInkUI.Scroll(p, name, x, y, w, h);
    }
}
