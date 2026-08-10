using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravityZero
{
    /// <summary>
    /// 撃破した位置から数字が浮かび上がる表示。
    /// 「当てた・倒した・何点入った」がその場で分かるようにするための手応え。
    /// </summary>
    public sealed class ScorePopupLayer : MonoBehaviour
    {
        private sealed class Popup
        {
            public Text Label;
            public Vector3 World;
            public float Life;
        }

        /// <summary>表示し続ける時間。</summary>
        public float Duration = 0.9f;
        /// <summary>1秒あたりに浮き上がるワールド距離。</summary>
        public float RiseSpeed = 55f;

        private RectTransform _root;
        private readonly List<Popup> _popups = new List<Popup>();
        private const int Capacity = 12;

        public void Build(RectTransform root) => _root = root;

        /// <summary>表示中の数(テスト用)。</summary>
        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _popups.Count; i++) if (_popups[i].Life > 0f) n++;
                return n;
            }
        }

        /// <summary>ワールド座標に数字を出す。</summary>
        public void Show(Vector3 worldPosition, string text, Color color)
        {
            if (_root == null) return;

            var popup = Take();
            if (popup == null) return;
            popup.World = worldPosition;
            popup.Life = Duration;
            popup.Label.text = text;
            popup.Label.color = color;
            popup.Label.enabled = true;
        }

        /// <summary>1フレーム進める。カメラの外に出たものは隠す。</summary>
        public void Step(float dt, Camera camera)
        {
            for (int i = 0; i < _popups.Count; i++)
            {
                var popup = _popups[i];
                if (popup.Life <= 0f) continue;

                popup.Life -= dt;
                popup.World += Vector3.up * (RiseSpeed * dt);

                if (popup.Life <= 0f || camera == null)
                {
                    popup.Label.enabled = false;
                    continue;
                }

                Vector3 vp = camera.WorldToViewportPoint(popup.World);
                bool visible = vp.z > 0f && vp.x > -0.05f && vp.x < 1.05f && vp.y > -0.05f && vp.y < 1.05f;
                popup.Label.enabled = visible;
                if (!visible) continue;

                var rt = popup.Label.rectTransform;
                rt.anchorMin = new Vector2(vp.x, vp.y);
                rt.anchorMax = rt.anchorMin;
                rt.anchoredPosition = Vector2.zero;

                // 終わりぎわは薄くする
                float fade = Mathf.Clamp01(popup.Life / (Duration * 0.5f));
                var c = popup.Label.color;
                popup.Label.color = new Color(c.r, c.g, c.b, fade);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _popups.Count; i++)
            {
                _popups[i].Life = 0f;
                _popups[i].Label.enabled = false;
            }
        }

        private Popup Take()
        {
            for (int i = 0; i < _popups.Count; i++)
            {
                if (_popups[i].Life <= 0f) return _popups[i];
            }
            if (_popups.Count >= Capacity) return null;

            var label = UiFactory.CreateText("ScorePopup", _root, "", 26, TextAnchor.MiddleCenter,
                UiFactory.Gold, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(200f, 40f));
            label.enabled = false;
            var popup = new Popup { Label = label };
            _popups.Add(popup);
            return popup;
        }
    }
}
