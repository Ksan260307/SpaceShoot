using UnityEngine;

namespace GravityZero
{
    /// <summary>サブ武器の発動結果。実際の弾の生成は呼び出し側が行う。</summary>
    public struct SubWeaponEvent
    {
        public bool BeamStarted;
        public bool BeamStopped;
        public bool FiredComet;
        public bool FiredMissiles;
        public bool FiredWell;

        public bool AnyFired => FiredComet || FiredMissiles || FiredWell;
    }

    /// <summary>
    /// サブ武器の状態管理(装備・クールタイム・照射ビームの継続)。
    ///
    ///   ハルバード … 押している間だけ照射。5秒で自動停止し、
    ///                 クールタイムは使った時間に比例(最短1秒〜最長5秒)
    ///   コメット   … 単発の誘導弾。1秒
    ///   ミサイル   … 10発の一斉射。10秒
    ///   グラビティ … 停留する重力球(同時1個)。8秒
    /// </summary>
    public sealed class SubWeaponController
    {
        public SubWeaponType Equipped { get; private set; } = SubWeaponType.None;
        public float Cooldown { get; private set; }
        public bool BeamActive { get; private set; }
        public float BeamTime { get; private set; }

        /// <summary>重力球が出ている間は再射出できない。呼び出し側から設定する。</summary>
        public bool WellActive { get; set; }

        public bool HasWeapon => Equipped != SubWeaponType.None;

        /// <summary>クールタイクの残量比(0〜1)。HUDのゲージ用。照射中は残り時間を示す。</summary>
        public float GaugeRatio
        {
            get
            {
                if (Equipped == SubWeaponType.None) return 0f;
                if (BeamActive) return Mathf.Clamp01(1f - BeamTime / Tuning.BeamMaxDuration);
                var def = SubWeapons.Get(Equipped);
                if (def == null || def.Cooldown <= 0f) return 1f;
                return Mathf.Clamp01(1f - Cooldown / def.Cooldown);
            }
        }

        public void Reset()
        {
            Equipped = SubWeaponType.None;
            Cooldown = 0f;
            BeamActive = false;
            BeamTime = 0f;
            WellActive = false;
        }

        /// <summary>アイテム取得で装備する(即入れ替え)。</summary>
        public void Equip(SubWeaponType type)
        {
            if (BeamActive) BeamActive = false;
            Equipped = type;
            Cooldown = 0f;
            BeamTime = 0f;
        }

        /// <summary>1フレーム進める。</summary>
        /// <param name="dt">経過時間</param>
        /// <param name="pressed">サブ武器ボタンが押されているか</param>
        /// <param name="frozen">硬直中(発動不可)か</param>
        public SubWeaponEvent Step(float dt, bool pressed, bool frozen)
        {
            var ev = new SubWeaponEvent();
            if (Cooldown > 0f) Cooldown = Mathf.Max(0f, Cooldown - dt);

            bool active = pressed && Equipped != SubWeaponType.None && !frozen;

            if (Equipped == SubWeaponType.Halberd)
            {
                if (active && !BeamActive && Cooldown <= 0f)
                {
                    BeamActive = true;
                    BeamTime = 0f;
                    ev.BeamStarted = true;
                }
                else if (BeamActive)
                {
                    BeamTime += dt;
                    bool expired = BeamTime >= Tuning.BeamMaxDuration;
                    if (!active || expired)
                    {
                        BeamActive = false;
                        float full = SubWeapons.Get(SubWeaponType.Halberd).Cooldown;
                        Cooldown = Mathf.Min(full, Mathf.Max(1f, full * (BeamTime / Tuning.BeamMaxDuration)));
                        ev.BeamStopped = true;
                    }
                }
                return ev;
            }

            if (!active || Cooldown > 0f) return ev;

            switch (Equipped)
            {
                case SubWeaponType.Comet:
                    ev.FiredComet = true;
                    Cooldown = SubWeapons.Get(SubWeaponType.Comet).Cooldown;
                    break;
                case SubWeaponType.Missile:
                    ev.FiredMissiles = true;
                    Cooldown = SubWeapons.Get(SubWeaponType.Missile).Cooldown;
                    break;
                case SubWeaponType.Gravity:
                    if (!WellActive)
                    {
                        ev.FiredWell = true;
                        WellActive = true;
                        Cooldown = SubWeapons.Get(SubWeaponType.Gravity).Cooldown;
                    }
                    break;
            }
            return ev;
        }

        /// <summary>ゲームオーバーなどで強制的に照射を止める。</summary>
        public void StopBeam()
        {
            if (!BeamActive) return;
            BeamActive = false;
            float full = SubWeapons.Get(SubWeaponType.Halberd).Cooldown;
            Cooldown = Mathf.Min(full, Mathf.Max(1f, full * (BeamTime / Tuning.BeamMaxDuration)));
        }
    }
}
