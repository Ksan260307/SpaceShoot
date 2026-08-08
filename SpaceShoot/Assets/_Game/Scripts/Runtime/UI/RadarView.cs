using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravityZero
{
    /// <summary>
    /// 3Dレーダー。フィールド型になって「敵がどこにいるか分からない」問題を解決するための追加要素。
    /// 機体を中心に、前方を上とした円形レーダーへ敵を投影する。
    /// 上下の位置関係は点の色と大きさで表す(上=明るい・大きい)。
    /// </summary>
    public sealed class RadarView : MonoBehaviour
    {
        public float Range = 1400f;
        public float Radius = 90f;

        private RectTransform _root;
        private readonly List<Image> _blips = new List<Image>();
        private int _used;

        public void Build(RectTransform root)
        {
            _root = root;
        }

        public void Begin()
        {
            _used = 0;
        }

        /// <summary>1つの対象をレーダーに描く。</summary>
        public void Plot(Vector3 worldPosition, Vector3 playerPosition, Quaternion playerRotation, Color color, float size = 8f)
        {
            if (_root == null) return;

            Vector3 local = Quaternion.Inverse(playerRotation) * (worldPosition - playerPosition);
            float dist = local.magnitude;
            if (dist > Range) return;

            // 前方=上、右=右 の平面に落とす
            Vector2 plane = new Vector2(local.x, local.z);
            float planeDist = plane.magnitude;
            Vector2 dir = planeDist > 1e-3f ? plane / planeDist : Vector2.zero;
            float r = Mathf.Clamp01(dist / Range) * Radius;
            Vector2 pos = dir * r;

            var blip = GetBlip();
            blip.rectTransform.anchoredPosition = pos;

            // 上下差を色と大きさで表す
            float height = Mathf.Clamp(local.y / 400f, -1f, 1f);
            float scale = size * (1f + height * 0.35f);
            blip.rectTransform.sizeDelta = new Vector2(scale, scale);
            blip.color = Color.Lerp(color * 0.55f, color, (height + 1f) * 0.5f);
            blip.enabled = true;
        }

        /// <summary>使わなかった点を隠す。</summary>
        public void End()
        {
            for (int i = _used; i < _blips.Count; i++) _blips[i].enabled = false;
        }

        private Image GetBlip()
        {
            if (_used < _blips.Count)
            {
                var existing = _blips[_used++];
                return existing;
            }

            var rt = UiFactory.CreatePanel("Blip", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), Color.white);
            var img = rt.GetComponent<Image>();
            _blips.Add(img);
            _used++;
            return img;
        }
    }
}
