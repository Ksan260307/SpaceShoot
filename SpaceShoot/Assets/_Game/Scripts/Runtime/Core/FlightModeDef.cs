using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 機体モードの定義。「出力制限」ではなく質量そのものを変えることで、
    /// 同じ入力でも手応えが変わるようにしている(元作と同じ考え方)。
    /// フィールド型になったため、旋回速度もモードの個性として追加した。
    /// </summary>
    public sealed class FlightModeDef
    {
        public string Id;
        /// <summary>日本語名(ヘルプ用)。</summary>
        public string Name;
        /// <summary>英語名(HUD用)。</summary>
        public string EnName;
        public string Description;
        public Color Color;

        public float Mass;
        public float Drag;
        public float Force;

        /// <summary>被弾ダメージの倍率(小さいほど頑丈)。</summary>
        public float DamageMult;
        /// <summary>通常ショットの発射間隔(秒)。</summary>
        public float FireInterval;
        /// <summary>通常ショット1発の威力。</summary>
        public float BulletDamage;

        /// <summary>ピッチ(機首上下)の最大角速度[度/秒]。</summary>
        public float PitchRate;
        /// <summary>ヨー(左右旋回)の最大角速度[度/秒]。</summary>
        public float YawRate;
        /// <summary>ロール(横転)の最大角速度[度/秒]。</summary>
        public float RollRate;
        /// <summary>角速度の追従の鋭さ。大きいほどキビキビ動く。</summary>
        public float TurnSharpness;

        public string TraitDef;
        public string TraitFire;
        public string TraitPower;
    }

    /// <summary>3つの機体モード。切り替えで立ち回りそのものが変わる。</summary>
    public static class FlightModes
    {
        public static readonly FlightModeDef[] All =
        {
            new FlightModeDef
            {
                Id = "A", Name = "軽量", EnName = "LIGHT",
                Description = "俊敏で慣性が残らない。連射は速いが装甲が薄く、被弾に弱い。",
                Color = new Color(1f, 0.2f, 0.4f),
                Mass = 0.4f, Drag = 0.15f, Force = 400f,
                DamageMult = 1.6f, FireInterval = 0.070f, BulletDamage = 1f,
                PitchRate = 115f, YawRate = 95f, RollRate = 210f, TurnSharpness = 9f,
                TraitDef = "LOW", TraitFire = "FAST", TraitPower = "MID",
            },
            new FlightModeDef
            {
                Id = "B", Name = "標準", EnName = "STANDARD",
                Description = "操作性・防御・火力のバランスが取れた標準状態。",
                Color = new Color(0f, 0.67f, 1f),
                Mass = 1.0f, Drag = 0.05f, Force = 325f,
                DamageMult = 1.0f, FireInterval = 0.095f, BulletDamage = 1f,
                PitchRate = 88f, YawRate = 72f, RollRate = 165f, TurnSharpness = 7f,
                TraitDef = "MID", TraitFire = "MID", TraitPower = "MID",
            },
            new FlightModeDef
            {
                Id = "C", Name = "重装", EnName = "HEAVY",
                Description = "重く粘る慣性。装甲が厚く被弾に強いが、連射は遅め(一撃は重い)。",
                Color = new Color(0.2f, 1f, 0.67f),
                Mass = 2.5f, Drag = 0.015f, Force = 240f,
                DamageMult = 0.5f, FireInterval = 0.140f, BulletDamage = 2f,
                PitchRate = 62f, YawRate = 52f, RollRate = 125f, TurnSharpness = 5f,
                TraitDef = "HIGH", TraitFire = "SLOW", TraitPower = "HIGH",
            },
        };

        public static int Count => All.Length;

        public static FlightModeDef Get(int index)
        {
            if (All.Length == 0) return null;
            int i = ((index % All.Length) + All.Length) % All.Length;
            return All[i];
        }

        /// <summary>次のモードへ循環する。</summary>
        public static int Next(int index) => (index + 1) % All.Length;
    }

    /// <summary>サブ武器の定義(名前・クールタイム・色)。</summary>
    public sealed class SubWeaponDef
    {
        public SubWeaponType Type;
        public string Name;
        public float Cooldown;
        public Color Color;
    }

    public static class SubWeapons
    {
        public static readonly SubWeaponDef[] All =
        {
            new SubWeaponDef { Type = SubWeaponType.Halberd, Name = "HALBERD", Cooldown = 5f, Color = new Color(0.4f, 1f, 1f) },
            new SubWeaponDef { Type = SubWeaponType.Comet,   Name = "COMET",   Cooldown = 1f, Color = new Color(1f, 0.4f, 1f) },
            new SubWeaponDef { Type = SubWeaponType.Missile, Name = "HOMING MISSILE", Cooldown = 10f, Color = new Color(1f, 0.67f, 0.2f) },
            new SubWeaponDef { Type = SubWeaponType.Gravity, Name = "GRAVITY WELL",   Cooldown = 8f,  Color = new Color(0.8f, 0.53f, 1f) },
        };

        public static SubWeaponDef Get(SubWeaponType type)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Type == type) return All[i];
            }
            return null;
        }

        /// <summary>アイテム種別から対応するサブ武器を得る(修理アイテムは None)。</summary>
        public static SubWeaponType FromItem(ItemType item)
        {
            switch (item)
            {
                case ItemType.Halberd: return SubWeaponType.Halberd;
                case ItemType.Comet: return SubWeaponType.Comet;
                case ItemType.Missile: return SubWeaponType.Missile;
                case ItemType.Gravity: return SubWeaponType.Gravity;
                default: return SubWeaponType.None;
            }
        }
    }
}
