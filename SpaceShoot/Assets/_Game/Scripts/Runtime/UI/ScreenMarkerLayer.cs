using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravityZero
{
    /// <summary>
    /// ワールド上の対象を画面座標へ投影してマーカーを出す層。
    /// ロックオンした敵に枠を付けて「いま何を捕捉しているか」を分かるようにする。
    /// </summary>
    public sealed class ScreenMarkerLayer : MonoBehaviour
    {
        private RectTransform _root;
        private Sprite _sprite;
        private readonly List<Image> _markers = new List<Image>();
        private int _used;

        public void Build(RectTransform root, Sprite sprite)
        {
            _root = root;
            _sprite = sprite;
        }

        public void Begin() => _used = 0;

        /// <summary>使わなかったマーカーを隠す。</summary>
        public void End()
        {
            for (int i = _used; i < _markers.Count; i++) _markers[i].enabled = false;
        }

        /// <summary>いま表示しているマーカーの数(テスト用)。</summary>
        public int VisibleCount => _used;

        /// <summary>
        /// 対象にマーカーを付ける。画面外なら何もしない。
        /// </summary>
        public bool Plot(Camera camera, Vector3 worldPosition, Color color, float worldSize = 20f)
        {
            if (_root == null || camera == null) return false;

            // ビューポート座標(0〜1)で扱うと、解像度に依存せず配置できる
            Vector3 vp = camera.WorldToViewportPoint(worldPosition);
            if (vp.z <= 0f) return false;
            if (vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return false;

            // 距離が近いほど大きく見せる(視野角から見かけの大きさを求める)
            float distance = Mathf.Max(1f, vp.z);
            float apparent = worldSize / distance / (2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float size = Mathf.Clamp(apparent * ReferenceHeight * 2.4f, 26f, 140f);

            var marker = GetMarker();
            var rt = marker.rectTransform;
            rt.anchorMin = new Vector2(vp.x, vp.y);
            rt.anchorMax = new Vector2(vp.x, vp.y);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            marker.color = color;
            marker.enabled = true;
            return true;
        }

        /// <summary>CanvasScaler の基準解像度(高さ)。マーカーの大きさの基準に使う。</summary>
        private const float ReferenceHeight = 1080f;

        private Image GetMarker()
        {
            if (_used < _markers.Count) return _markers[_used++];

            var rt = UiFactory.CreatePanel("LockMarker", _root, Vector2.zero, Vector2.zero,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), Color.white);
            var img = rt.GetComponent<Image>();
            img.sprite = _sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            _markers.Add(img);
            _used++;
            return img;
        }
    }
}
