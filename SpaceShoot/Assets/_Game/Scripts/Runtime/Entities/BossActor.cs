using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ボス機。逆回転する二重リングと発光する核で構成する。
    /// 撃破後は約1.5秒の断末魔(連鎖爆発)を経て消える。
    /// </summary>
    public sealed class BossActor : MonoBehaviour, ILockTarget
    {
        public float Hp;
        public float MaxHp = 100f;
        public bool Active;
        public bool Dying;
        public float DyingTime;
        public float Size = Tuning.BossSize;

        public Transform Core;
        public Transform Ring;
        public Transform Ring2;

        private readonly BossBrain _brain = new BossBrain();

        public BossBrain Brain => _brain;
        public Vector3 TargetPosition => transform.position;
        public bool IsAlive => Active;
        public bool IsLocked { get; set; }
        public float HpRatio => MaxHp > 0f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public float HitRadius => Size + 8f;

        public void Spawn(Vector3 position, int level)
        {
            Active = true;
            Dying = false;
            DyingTime = 0f;
            IsLocked = false;
            MaxHp = DifficultyCurve.BossMaxHp(level);
            Hp = MaxHp;
            transform.position = position;
            _brain.Reset();
            gameObject.SetActive(true);
        }

        public void Deactivate()
        {
            Active = false;
            Dying = false;
            IsLocked = false;
            gameObject.SetActive(false);
        }

        /// <summary>ダメージを与える。倒したら true。</summary>
        public bool TakeDamage(float amount)
        {
            if (!Active) return false;
            Hp -= amount;
            return Hp <= 0f;
        }

        /// <summary>行動を1フレーム進める。</summary>
        public BossAction Step(float dt, Vector3 playerPosition, int level,
            FlightStyle style = FlightStyle.Field)
        {
            Vector3 pos = transform.position;
            var action = _brain.Step(dt, ref pos, playerPosition, level, style);
            transform.position = pos;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation((playerPosition - pos).normalized, Vector3.up),
                Mathf.Min(1f, dt * 2f));
            SpinDecorations(dt, 1f);
            return action;
        }

        /// <summary>断末魔。完了したら true(最後の大爆発を出すタイミング)。</summary>
        public bool StepDying(float dt)
        {
            DyingTime += dt;
            SpinDecorations(dt, 5f);
            transform.position += new Vector3(
                Random.Range(-2.5f, 2.5f), Random.Range(-2.5f, 2.5f), Random.Range(-2.5f, 2.5f));
            return DyingTime >= Tuning.BossDyingTime;
        }

        private void SpinDecorations(float dt, float speed)
        {
            if (Core != null) Core.Rotate(new Vector3(34f, 52f, 0f) * (dt * speed), Space.Self);
            if (Ring != null) Ring.Rotate(new Vector3(80f, 0f, 46f) * (dt * speed), Space.Self);
            if (Ring2 != null) Ring2.Rotate(new Vector3(0f, 63f, -34f) * (dt * speed), Space.Self);
        }
    }
}
