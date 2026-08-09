using UnityEngine;
using UnityEngine.UI;

namespace GravityZero
{
    /// <summary>
    /// uGUI の部品をコードで組み立てるヘルパー。
    /// プレハブを持たずに HUD を再現できるようにしている。
    /// </summary>
    public static class UiFactory
    {
        private static Font _font;

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _font;
            }
        }

        public static readonly Color Cyan = new Color(0.45f, 0.9f, 1f);
        public static readonly Color Dim = new Color(0.6f, 0.72f, 0.85f);
        public static readonly Color Warn = new Color(1f, 0.42f, 0.35f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.33f);

        public static Canvas CreateCanvas(string name, Transform parent, int sortOrder = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color? background = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            if (background.HasValue)
            {
                var img = go.AddComponent<Image>();
                img.color = background.Value;
                img.raycastTarget = false;
            }
            return rt;
        }

        public static Text CreateText(string name, Transform parent, string content, int fontSize,
            TextAnchor anchor, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var text = go.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>左詰めのシンプルなゲージ。fill の localScale.x で量を表す。</summary>
        public static Image CreateBar(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color fillColor, out Image fill)
        {
            var back = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size,
                new Color(0.05f, 0.08f, 0.14f, 0.75f));
            var backImg = back.GetComponent<Image>();

            var fillRt = CreatePanel(name + "_Fill", back, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, fillColor);
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fill = fillRt.GetComponent<Image>();
            return backImg;
        }

        /// <summary>ゲージの量(0〜1)を反映する。</summary>
        public static void SetBar(Image fill, float ratio)
        {
            if (fill == null) return;
            var rt = fill.rectTransform;
            rt.localScale = new Vector3(Mathf.Clamp01(ratio), 1f, 1f);
        }

        /// <summary>
        /// 押せるボタン。タイトルやリザルトはキー操作だけでなくクリックでも進めるようにする。
        /// </summary>
        public static Button CreateButton(string name, Transform parent, string label, int fontSize,
            Vector2 anchoredPos, Vector2 size, System.Action onClick, Color? accent = null)
        {
            Color tint = accent ?? Cyan;
            var c = new Vector2(0.5f, 0.5f);

            var rt = CreatePanel(name, parent, c, c, c, anchoredPos, size,
                new Color(0.05f, 0.11f, 0.19f, 0.92f));
            var image = rt.GetComponent<Image>();
            image.raycastTarget = true;

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.7f, 1.9f, 1f);
            colors.pressedColor = new Color(0.7f, 0.8f, 0.9f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var text = CreateText(name + "_Label", rt, label, fontSize, TextAnchor.MiddleCenter, tint,
                Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero);
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            return button;
        }

        /// <summary>ボタンの表示文字を差し替える。</summary>
        public static void SetButtonLabel(Button button, string label)
        {
            if (button == null) return;
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.text = label;
        }

        private static Sprite _ring;

        /// <summary>
        /// 細い円のスプライトをコードで生成する(ロックオンのマーカー用)。
        /// 鍵アイコンより主張が少なく、機体に重ねても形が見える。
        /// </summary>
        public static Sprite RingSprite()
        {
            if (_ring != null) return _ring;

            const int size = 128;
            const float radius = 0.44f;     // テクスチャ幅に対する半径
            const float thickness = 0.022f; // 線の太さ
            const float feather = 0.012f;   // 縁のぼかし

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LockRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Abs(d - radius);
                    float a = 1f - Mathf.Clamp01((edge - thickness * 0.5f) / feather);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            _ring = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            _ring.name = "LockRing";
            return _ring;
        }

        public static Image CreateIcon(string name, Transform parent, Sprite sprite, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var rt = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size, color);
            var img = rt.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.enabled = sprite != null;
            return img;
        }
    }
}
