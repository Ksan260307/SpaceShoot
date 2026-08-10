using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 機体を追いかける三人称カメラ。
    /// 位置と回転をわずかに遅らせて追従し、加速・被弾に応じて画角と揺れを変える。
    /// 曲技飛行中はロールを部分的にしか追わない(酔いを防ぐ)。
    /// </summary>
    public sealed class ChaseCamera : MonoBehaviour
    {
        public Transform Target;
        public Vector3 LocalOffset = new Vector3(0f, 17f, -95f);
        public float PositionLag = 7f;
        public float RotationLag = 6f;
        public float BaseFov = 66f;
        public float BoostFovAdd = 16f;
        public float SpeedFovAdd = 10f;

        /// <summary>被弾や爆発で加える揺れ(0〜1.6程度)。</summary>
        public float ShakeIntensity;

        private Camera _camera;
        private Quaternion _smoothRotation = Quaternion.identity;
        private float _fov;

        public Camera Camera => _camera != null ? _camera : (_camera = GetComponent<Camera>());

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _fov = BaseFov;
        }

        /// <summary>カメラを即座に目標位置へ合わせる(開始時・リスタート時)。</summary>
        public void SnapToTarget(FlightModel model)
        {
            if (model == null) return;
            _smoothRotation = model.Rotation;
            transform.position = model.Position + _smoothRotation * LocalOffset;
            transform.rotation = _smoothRotation;
        }

        /// <summary>1フレーム分の追従。</summary>
        public void Follow(FlightModel model, float dt, bool boosting, float maneuverBlend = 0f)
        {
            if (model == null || dt <= 0f) return;

            // 曲技中は機体のロールを完全には追わず、進行方向だけを見る
            Quaternion desired = model.Rotation;
            if (maneuverBlend > 0f)
            {
                Vector3 fwd = model.Forward;
                Quaternion levelled = Quaternion.LookRotation(fwd, Vector3.up);
                desired = Quaternion.Slerp(desired, levelled, Mathf.Clamp01(maneuverBlend));
            }

            _smoothRotation = Quaternion.Slerp(_smoothRotation, desired, Mathf.Clamp01(dt * RotationLag));

            Vector3 targetPos = model.Position + _smoothRotation * LocalOffset;
            transform.position = Vector3.Lerp(transform.position, targetPos, Mathf.Clamp01(dt * PositionLag));

            Vector3 lookAt = model.Position + model.Forward * 60f;
            Quaternion lookRot = Quaternion.LookRotation((lookAt - transform.position).normalized, _smoothRotation * Vector3.up);
            transform.rotation = lookRot;

            // 速度とブーストで画角を広げ、加速感を出す
            float speedRatio = Mathf.Clamp01(model.Speed / Tuning.MaxSpeed);
            float targetFov = BaseFov + speedRatio * SpeedFovAdd + (boosting ? BoostFovAdd : 0f);
            _fov = Mathf.Lerp(_fov, targetFov, Mathf.Clamp01(dt * 4f));

            if (ShakeIntensity > 0f)
            {
                ShakeIntensity = Mathf.Max(0f, ShakeIntensity - dt * 2.2f);
                float amp = ShakeIntensity * 1.6f;
                transform.position += new Vector3(
                    Random.Range(-amp, amp), Random.Range(-amp, amp), Random.Range(-amp, amp));
            }

            if (Camera != null) Camera.fieldOfView = _fov;
        }

        /// <summary>揺れの強さの倍率(設定で 0 にすると揺れなくなる)。</summary>
        public float ShakeScale = 1f;

        public void AddShake(float amount)
        {
            ShakeIntensity = Mathf.Min(1.6f, Mathf.Max(ShakeIntensity, amount * ShakeScale));
        }
    }
}
