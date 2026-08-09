using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 編隊1機ぶんの配置。
    /// Offset は「自機の正面を基準にした上下左右のずれ」で、飛び方に関係なく同じ形になる。
    /// </summary>
    public struct PatternSlot
    {
        /// <summary>正面基準のずれ(x=右, y=上)。</summary>
        public Vector2 Offset;
        /// <summary>出現までの待ち時間。0なら同時に出る。</summary>
        public float Delay;
        /// <summary>この枠の敵の種類。</summary>
        public EnemyKind Kind;
        /// <summary>種類を抽選で決めるか(単機出現などで使う)。</summary>
        public bool RandomKind;
        /// <summary>大きさの倍率。隊長機を大きくするときに使う。</summary>
        public float SizeScale;

        public PatternSlot(float x, float y, EnemyKind kind, float delay = 0f, float sizeScale = 1f)
        {
            Offset = new Vector2(x, y);
            Delay = delay;
            Kind = kind;
            RandomKind = false;
            SizeScale = sizeScale;
        }
    }

    /// <summary>雑魚敵の出現パターン(編隊)。</summary>
    public sealed class EnemyPattern
    {
        public string Name;
        /// <summary>このレベル以上で出現する。</summary>
        public int MinLevel = 1;
        /// <summary>抽選の重み。</summary>
        public float Weight = 1f;
        public PatternSlot[] Slots;

        public int Count => Slots != null ? Slots.Length : 0;

        /// <summary>編隊が大きいほど次の出現までの間隔を空ける。</summary>
        public float IntervalScale => Mathf.Max(0.8f, 0.8f * Count);
    }

    /// <summary>
    /// 出現パターン一覧。シューティングらしく「編隊で来る」ようにするための型紙。
    ///
    /// 座標は自機の移動範囲(±200 × ±120)に収まる範囲で置いてあり、
    /// 壁パターンだけは抜け道を作るために意図的に隙間を空けている。
    /// </summary>
    public static class PatternLibrary
    {
        public static readonly EnemyPattern[] All =
        {
            // 1. 単機。従来どおりの散発的な出現
            new EnemyPattern
            {
                Name = "SINGLE", MinLevel = 1, Weight = 1.4f,
                Slots = new[] { new PatternSlot(0f, 0f, EnemyKind.Rush) { RandomKind = true } },
            },

            // 2. 横一列。まとめて薙ぎ払える気持ちよさ
            new EnemyPattern
            {
                Name = "LINE", MinLevel = 1, Weight = 1.1f,
                Slots = new[]
                {
                    new PatternSlot(-160f, 20f, EnemyKind.Rush),
                    new PatternSlot(-80f, 20f, EnemyKind.Rush, 0.08f),
                    new PatternSlot(0f, 20f, EnemyKind.Rush, 0.16f),
                    new PatternSlot(80f, 20f, EnemyKind.Rush, 0.24f),
                    new PatternSlot(160f, 20f, EnemyKind.Rush, 0.32f),
                },
            },

            // 3. 縦一列。同じ場所へ次々と突っ込んでくる
            new EnemyPattern
            {
                Name = "COLUMN", MinLevel = 1, Weight = 1.0f,
                Slots = new[]
                {
                    new PatternSlot(0f, 0f, EnemyKind.Rush),
                    new PatternSlot(0f, 0f, EnemyKind.Rush, 0.35f),
                    new PatternSlot(0f, 0f, EnemyKind.Rush, 0.70f),
                    new PatternSlot(0f, 0f, EnemyKind.Rush, 1.05f),
                },
            },

            // 4. V字編隊
            new EnemyPattern
            {
                Name = "VEE", MinLevel = 1, Weight = 1.0f,
                Slots = new[]
                {
                    new PatternSlot(0f, 60f, EnemyKind.Rush),
                    new PatternSlot(-70f, 20f, EnemyKind.Rush, 0.05f),
                    new PatternSlot(70f, 20f, EnemyKind.Rush, 0.05f),
                    new PatternSlot(-140f, -20f, EnemyKind.Rush, 0.10f),
                    new PatternSlot(140f, -20f, EnemyKind.Rush, 0.10f),
                },
            },

            // 5. 壁。中央が空いているので、そこを抜けるか撃ち崩すか
            new EnemyPattern
            {
                Name = "WALL", MinLevel = 2, Weight = 0.85f,
                Slots = new[]
                {
                    new PatternSlot(-150f, 70f, EnemyKind.Weave),
                    new PatternSlot(0f, 70f, EnemyKind.Weave),
                    new PatternSlot(150f, 70f, EnemyKind.Weave),
                    new PatternSlot(-150f, -70f, EnemyKind.Weave),
                    new PatternSlot(0f, -70f, EnemyKind.Weave),
                    new PatternSlot(150f, -70f, EnemyKind.Weave),
                },
            },

            // 6. 挟み撃ち。左右の端から寄ってくる
            new EnemyPattern
            {
                Name = "PINCER", MinLevel = 2, Weight = 0.9f,
                Slots = new[]
                {
                    new PatternSlot(-190f, 50f, EnemyKind.Weave),
                    new PatternSlot(190f, 50f, EnemyKind.Weave),
                    new PatternSlot(-190f, -50f, EnemyKind.Weave, 0.25f),
                    new PatternSlot(190f, -50f, EnemyKind.Weave, 0.25f),
                },
            },

            // 7. 斜めの流れ。順に横切っていく
            new EnemyPattern
            {
                Name = "DIAGONAL", MinLevel = 1, Weight = 0.95f,
                Slots = new[]
                {
                    new PatternSlot(-180f, 100f, EnemyKind.Rush),
                    new PatternSlot(-110f, 60f, EnemyKind.Rush, 0.22f),
                    new PatternSlot(-40f, 20f, EnemyKind.Rush, 0.44f),
                    new PatternSlot(40f, -20f, EnemyKind.Rush, 0.66f),
                    new PatternSlot(110f, -60f, EnemyKind.Rush, 0.88f),
                    new PatternSlot(180f, -100f, EnemyKind.Rush, 1.10f),
                },
            },

            // 8. 円陣。中心を抜けると全方位から撃たれる
            new EnemyPattern
            {
                Name = "RING", MinLevel = 3, Weight = 0.7f,
                Slots = BuildRing(6, 110f, EnemyKind.Weave),
            },

            // 9. 砲台陣。距離を取って撃ってくる砲撃型だけの編隊
            new EnemyPattern
            {
                Name = "GUN NEST", MinLevel = 2, Weight = 0.8f,
                Slots = new[]
                {
                    new PatternSlot(-130f, 70f, EnemyKind.Gunner),
                    new PatternSlot(130f, 70f, EnemyKind.Gunner, 0.3f),
                    new PatternSlot(0f, -80f, EnemyKind.Gunner, 0.6f),
                },
            },

            // 10. 隊長機と護衛。大きい1機を護衛が固める
            new EnemyPattern
            {
                Name = "ACE", MinLevel = 4, Weight = 0.6f,
                Slots = new[]
                {
                    new PatternSlot(0f, 0f, EnemyKind.Gunner, 0f, 1.7f),
                    new PatternSlot(-90f, 55f, EnemyKind.Weave, 0.25f),
                    new PatternSlot(90f, 55f, EnemyKind.Weave, 0.25f),
                    new PatternSlot(-90f, -55f, EnemyKind.Rush, 0.5f),
                    new PatternSlot(90f, -55f, EnemyKind.Rush, 0.5f),
                },
            },
        };

        private static PatternSlot[] BuildRing(int count, float radius, EnemyKind kind)
        {
            var slots = new PatternSlot[count];
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f;
                slots[i] = new PatternSlot(
                    Mathf.Cos(a) * radius * 1.5f,
                    Mathf.Sin(a) * radius,
                    kind,
                    i * 0.06f);
            }
            return slots;
        }

        /// <summary>そのレベルで出現しうるパターンか。</summary>
        public static bool IsAvailable(EnemyPattern pattern, int level)
            => pattern != null && level >= pattern.MinLevel;

        /// <summary>名前から探す(デバッグ・テスト用)。</summary>
        public static EnemyPattern Find(string name)
        {
            foreach (var p in All)
            {
                if (p.Name == name) return p;
            }
            return null;
        }
    }
}
