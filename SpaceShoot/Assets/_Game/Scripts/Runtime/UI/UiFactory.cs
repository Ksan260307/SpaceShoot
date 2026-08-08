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
