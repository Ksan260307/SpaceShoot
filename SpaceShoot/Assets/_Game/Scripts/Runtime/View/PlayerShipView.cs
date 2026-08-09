using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 自機の見た目。飛行モデルの状態を受け取って、姿勢・噴射炎・翼端灯・点滅を反映する。
    /// ロジックは持たない(FlightModel が持つ)。
    /// </summary>
    public sealed class PlayerShipView : MonoBehaviour
    {
        public Transform Body;
        public Transform Flame;
        public Transform EngineGlow;
        public Transform NoseGlow;
        public Transform[] TipGlows = new Transform[0];
        public Transform VernierLeft;
        public Transform VernierRight;
        public Renderer[] AccentRenderers = new Renderer[0];

        private float _time;

        /// <summary>撃墜されて機体が消えている状態。点滅処理で勝手に復活しないようにする。</summary>
        public bool Hidden { get; private set; }

        /// <summary>モード切替時の配色更新。</summary>
        public void ApplyModeColor(Color color)
        {
            var mat = MaterialFactory.Emissive(color, 4f);
            for (int i = 0; i < AccentRenderers.Length; i++)
            {
                if (AccentRenderers[i] != null) AccentRenderers[i].sharedMaterial = mat;
            }
        }

        /// <summary>飛行モデルの状態を見た目へ反映する。</summary>
        public void Apply(FlightModel model, FlightInput input, float dt)
        {
            _time += dt;

            transform.position = model.Position;
            // 見た目の傾きは実際の姿勢に足し込まず、モデル空間の回転として重ねる
            transform.rotation = model.Rotation *
                                 Quaternion.Euler(model.VisualPitchDeg, 0f, model.VisualBankDeg);

            // 被弾直後は点滅させて無敵時間を可視化する(撃墜後は消えたまま)
            bool visible = !Hidden &&
                (model.HitInvincible <= 0f || Mathf.FloorToInt(model.HitInvincible * 12f) % 2 == 0);
            if (Body != null && Body.gameObject.activeSelf != visible) Body.gameObject.SetActive(visible);

            // 噴射炎:入力量とブーストに応じて伸縮させ、揺らぎを加える
            float inputMag = input.ThrustMagnitude;
            float thrust = 0.5f + inputMag * 0.8f + (model.IsBoosting ? 1.6f : 0f);
            if (Flame != null)
            {
                float flick = 0.85f + Random.value * 0.3f;
                Flame.localScale = new Vector3(1f, 1f, thrust * flick);
            }
            if (EngineGlow != null)
            {
                float glow = 2.6f + thrust * 2.2f + Random.value * 0.4f;
                EngineGlow.localScale = Vector3.one * glow;
            }

            // 翼端灯はゆっくり明滅する
            float pulse = 0.75f + Mathf.Sin(_time * 6f) * 0.25f;
            for (int i = 0; i < TipGlows.Length; i++)
            {
                if (TipGlows[i] != null) TipGlows[i].localScale = Vector3.one * (1.2f * pulse);
            }
            if (NoseGlow != null) NoseGlow.localScale = Vector3.one * (1.5f * pulse);

            // バーニアは横移動の反対側が噴く
            if (VernierLeft != null) VernierLeft.localScale = Vector3.one * (0.35f + Mathf.Max(0f, input.Strafe) * 1.3f);
            if (VernierRight != null) VernierRight.localScale = Vector3.one * (0.35f + Mathf.Max(0f, -input.Strafe) * 1.3f);
        }

        public void SetVisible(bool visible)
        {
            Hidden = !visible;
            if (Body != null) Body.gameObject.SetActive(visible);
        }
    }
}
