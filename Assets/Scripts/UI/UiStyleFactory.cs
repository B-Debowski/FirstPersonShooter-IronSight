using System;
using UnityEngine;
using UnityEngine.UI;

namespace IronSight.UI
{
    /// <summary>
    /// Procedural high-contrast 9-slice sprites and modern tactical UI component builders
    /// (rounded/beveled cards, hairline borders, accented buttons, pills, and clean scroll lists).
    /// </summary>
    public static class UiStyleFactory
    {
        private static Sprite _cardSprite;
        private static Sprite _pillSprite;
        private static Sprite _softBarSprite;

        public static Sprite CardSprite
        {
            get
            {
                if (_cardSprite == null)
                    _cardSprite = BuildRoundedSprite(64, 12, true, 0.16f);
                return _cardSprite;
            }
        }

        public static Sprite PillSprite
        {
            get
            {
                if (_pillSprite == null)
                    _pillSprite = BuildRoundedSprite(64, 10, true, 0.24f);
                return _pillSprite;
            }
        }

        public static Sprite SoftBarSprite
        {
            get
            {
                if (_softBarSprite == null)
                    _softBarSprite = BuildRoundedSprite(48, 6, false, 0.12f);
                return _softBarSprite;
            }
        }

        private static Sprite BuildRoundedSprite(int size, int radius, bool withRimAndSheen, float rimStrength)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = 0f;
                    if (x < radius) dx = radius - x;
                    else if (x >= size - radius) dx = x - (size - 1 - radius);

                    float dy = 0f;
                    if (y < radius) dy = radius - y;
                    else if (y >= size - radius) dy = y - (size - 1 - radius);

                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius + 0.5f - dist);
                    if (dx == 0f || dy == 0f)
                    {
                        float edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                        alpha = Mathf.Clamp01(edge + 1f);
                    }

                    // Subtle vertical depth + top rim highlight
                    float sheen = Mathf.Lerp(0.86f, 1.08f, v);
                    bool isRim = withRimAndSheen && (
                        x == 1 || x == size - 2 || y == 1 || y == size - 2 ||
                        (dist >= radius - 2.0f && dist <= radius - 0.3f));
                    float lum = isRim ? Mathf.Min(1.25f, sheen + rimStrength) : sheen;

                    px[y * size + x] = new Color(lum, lum, lum, alpha);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static GameObject CreateCard(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color bgColor,
            Color borderColor,
            bool raycastTarget = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.AddComponent<Image>();
            img.sprite = CardSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = raycastTarget;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            outline.useGraphicAlpha = true;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -4f);

            return go;
        }

        public static GameObject CreateFlatPanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color,
            bool rounded = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.AddComponent<Image>();
            if (rounded)
            {
                img.sprite = SoftBarSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = color.a > 0.01f;
            return go;
        }

        public static Text CreateText(
            Transform parent,
            Font font,
            string name,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            TextAnchor align,
            bool withShadow = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.supportRichText = true;
            txt.raycastTarget = false;

            if (withShadow)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
                sh.effectDistance = new Vector2(1f, -1.5f);
            }
            return txt;
        }

        public static Button CreateModernButton(
            Transform parent,
            Font font,
            string name,
            string label,
            Color bgColor,
            Color accentBarColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Action onClick,
            int fontSize = 16,
            bool fullAccentStyle = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.AddComponent<Image>();
            img.sprite = PillSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = true;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = fullAccentStyle
                ? new Color(1f, 1f, 1f, 0.24f)
                : new Color(accentBarColor.r, accentBarColor.g, accentBarColor.b, 0.45f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.40f);
            shadow.effectDistance = new Vector2(0f, -2.5f);

            if (!fullAccentStyle)
            {
                // Sleek left accent stripe inside tactical dark button
                GameObject stripe = CreateFlatPanel(go.transform, "AccentBar",
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f),
                    new Vector2(4f, 0f), new Vector2(8.5f, 0f), accentBarColor, true);
                stripe.GetComponent<Image>().raycastTarget = false;
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.58f, 0.65f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(go.transform, font, "Label", label, fontSize, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one,
                new Vector2(fullAccentStyle ? 10f : 14f, 4f),
                new Vector2(-10f, -4f),
                TextAnchor.MiddleCenter);
            return btn;
        }

        public static void SetButtonTheme(Button btn, Color bgColor, Color borderOrAccent)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = bgColor;
            Outline ol = btn.GetComponent<Outline>();
            if (ol != null) ol.effectColor = new Color(borderOrAccent.r, borderOrAccent.g, borderOrAccent.b, 0.65f);
            Transform bar = btn.transform.Find("AccentBar");
            if (bar != null) bar.GetComponent<Image>().color = borderOrAccent;
        }

        public static InputField CreateModernInput(
            Transform parent,
            Font font,
            string name,
            string initialText,
            string placeholderText,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = CreateCard(parent, name, anchorMin, anchorMax, offsetMin, offsetMax,
                new Color(0.04f, 0.06f, 0.09f, 0.98f), new Color(0.24f, 0.58f, 0.80f, 0.42f), true);

            Text ph = CreateText(go.transform, font, "Placeholder", placeholderText, 16, FontStyle.Italic,
                new Color(0.45f, 0.52f, 0.62f, 0.8f), Vector2.zero, Vector2.one,
                new Vector2(12f, 4f), new Vector2(-12f, -4f), TextAnchor.MiddleLeft, false);

            Text txt = CreateText(go.transform, font, "Text", initialText, 17, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f), TextAnchor.MiddleLeft, false);
            txt.supportRichText = false;

            var input = go.AddComponent<InputField>();
            input.targetGraphic = go.GetComponent<Image>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.text = initialText;
            return input;
        }
    }
}
