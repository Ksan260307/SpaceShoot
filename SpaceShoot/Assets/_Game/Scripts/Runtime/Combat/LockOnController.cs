using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>ロックオンの対象になれるもの(敵・ボス)。</summary>
    public interface ILockTarget
    {
        Vector3 TargetPosition { get; }
        bool IsAlive { get; }
        bool IsLocked { get; set; }
    }

    /// <summary>一斉発射1本ぶんの指示。</summary>
    public struct VolleyShot
    {
        /// <summary>円周上のどこから飛び出すか(ラジアン)。</summary>
        public float Angle;
        public ILockTarget Target;
    }

    /// <summary>
    /// 一斉ロックオン。押している間に前方の敵を最大18機まで捕捉し、
    /// 離すとロック数に関わらず固定24本のレーザーを真円状に放って収束させる。
    /// </summary>
    public sealed class LockOnController
    {
        private readonly List<ILockTarget> _locked = new List<ILockTarget>();

        public float LockRange { get; private set; }
        public bool WasLocking { get; private set; }
        public IReadOnlyList<ILockTarget> Locked => _locked;
        public int LockedCount => _locked.Count;

        public void Reset()
        {
            ClearLocks();
            LockRange = 0f;
            WasLocking = false;
        }

        public void ClearLocks()
        {
            for (int i = 0; i < _locked.Count; i++)
            {
                if (_locked[i] != null) _locked[i].IsLocked = false;
            }
            _locked.Clear();
        }

        public void Remove(ILockTarget target)
        {
            if (target == null) return;
            if (_locked.Remove(target)) target.IsLocked = false;
        }

        /// <summary>
        /// ボタンを押している間の捕捉処理。前方円錐内・射程内の敵をロックする。
        /// </summary>
        public void Acquire(float dt, Vector3 origin, Vector3 forward, IEnumerable<ILockTarget> candidates)
        {
            LockRange = Mathf.Min(LockRange + dt * Tuning.LockRangeGrow, Tuning.LockRangeMax);
            if (candidates == null) return;

            foreach (var t in candidates)
            {
                if (t == null || !t.IsAlive || t.IsLocked) continue;
                if (_locked.Count >= Tuning.MaxLocks) break;

                Vector3 delta = t.TargetPosition - origin;
                float dist = delta.magnitude;
                if (dist > LockRange || dist < 1f) continue;

                float forwardDot = Vector3.Dot(delta / dist, forward);
                if (forwardDot >= Tuning.LockConeCos)
                {
                    t.IsLocked = true;
                    _locked.Add(t);
                }
            }
        }

        /// <summary>
        /// ボタンを離したときの一斉発射。固定24本を等間隔の角度で、対象へ順繰りに割り当てる。
        /// ロックが無ければ空配列を返す。
        /// </summary>
        public VolleyShot[] Release()
        {
            _locked.RemoveAll(t => t == null || !t.IsAlive);
            if (_locked.Count == 0)
            {
                ClearLocks();
                LockRange = 0f;
                return System.Array.Empty<VolleyShot>();
            }

            var shots = new VolleyShot[Tuning.VolleyCount];
            for (int i = 0; i < Tuning.VolleyCount; i++)
            {
                shots[i] = new VolleyShot
                {
                    Angle = (i / (float)Tuning.VolleyCount) * Mathf.PI * 2f,
                    Target = _locked[i % _locked.Count],
                };
            }

            ClearLocks();
            LockRange = 0f;
            return shots;
        }

        /// <summary>
        /// 1フレーム分の更新。押している間は捕捉、離した瞬間に発射指示を返す。
        /// </summary>
        public VolleyShot[] Step(float dt, bool pressed, Vector3 origin, Vector3 forward, IEnumerable<ILockTarget> candidates)
        {
            VolleyShot[] result = System.Array.Empty<VolleyShot>();
            if (pressed)
            {
                Acquire(dt, origin, forward, candidates);
            }
            else if (WasLocking)
            {
                result = Release();
            }
            WasLocking = pressed;
            return result;
        }

        /// <summary>
        /// 一斉発射レーザーの初速。真円状に広がってから対象へ収束する。
        /// </summary>
        public static Vector3 VolleyLaunchVelocity(Quaternion shipRotation, Vector3 shipVelocity, float angle)
        {
            float phi = Tuning.LaserRingPhi;
            float speed = Tuning.LaserInitialSpeed;
            Vector3 local = new Vector3(
                Mathf.Sin(phi) * Mathf.Cos(angle) * speed,
                Mathf.Sin(phi) * Mathf.Sin(angle) * speed,
                Mathf.Cos(phi) * speed);
            return shipRotation * local + shipVelocity * 0.35f;
        }
    }
}
