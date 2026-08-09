using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ゼロシフトの移動軌跡。飛んだ区間を細長い光の帯でつなぎ、
    /// 「どこからどこへ跳んだか」が一目で分かるようにする。
    ///
    /// 加算合成なので、消えるときは太さを絞って自然に散らす。
    /// </summary>
    public sealed class BlinkTrailView : MonoBehaviour
    {
        /// <summary>残る時間。</summary>
        public float Duration = 0.5f;
        /// <summary>帯の太さ。</summary>
        public float Thickness = 10f;

        private Transform _streak;
        private float _life;

        public bool IsShowing => _life > 0f;

        public static BlinkTrailView Create(Transform parent, Color color)
        {
            var root = new GameObject("BlinkTrail");
            if (parent != null) root.transform.SetParent(parent, false);
            var view = root.AddComponent<BlinkTrailView>();

            var streak = ActorFactory.MakeMeshObject("Streak", ProcMesh.Box(Vector3.one),
                MaterialFactory.Additive(color, 2.4f), root.transform);
            view._streak = streak.transform;
            root.SetActive(false);
            return view;
        }

        /// <summary>from から to までの軌跡を出す。</summary>
        public void Show(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1f || _streak == null) return;

            transform.position = (from + to) * 0.5f;
            transform.rotation = Quaternion.LookRotation(delta / length, Vector3.up);
            _streak.localScale = new Vector3(Thickness, Thickness, length);
            _life = Duration;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (_life <= 0f) return;

            _life -= Time.deltaTime;
            float t = Mathf.Clamp01(_life / Mathf.Max(0.0001f, Duration));
            if (_streak != null)
            {
                var scale = _streak.localScale;
                // 長さは保ったまま細く絞って消す
                _streak.localScale = new Vector3(Thickness * t, Thickness * t, scale.z);
            }

            if (_life <= 0f) gameObject.SetActive(false);
        }
    }
}
